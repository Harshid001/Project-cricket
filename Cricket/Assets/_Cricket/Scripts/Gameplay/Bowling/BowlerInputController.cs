using System;
using UnityEngine;
using CricketGame.Gameplay;

namespace CricketGame.Gameplay.Bowling
{
    /// <summary>
    /// Bowler input controller: owns the live <see cref="RuntimeDeliveryParameters"/> for
    /// the current delivery, the selected <see cref="BowlerType"/>, and the release timing /
    /// foot-foul state. Transport-agnostic — all input flows in as command structs from the
    /// injected <see cref="IMatchControlSource"/> (no direct Keyboard polling here); the match
    /// coordinator drives <see cref="TickPrep"/> / <see cref="TickRelease"/> once per frame and
    /// calls <see cref="ConsumeRelease"/> when the ball is launched.
    /// </summary>
    public sealed class BowlerInputController : MonoBehaviour
    {
        [Header("Control Source")]
        [Tooltip("Frame-pollable source of bowler commands. Null in the editor until a match coordinator wires it up.")]
        public IMatchControlSource controlSource;

        [Header("Aim Limits")]
        public float minPitchLength = 0.5f;
        public float maxPitchLength = 10.5f;
        public float minPitchLine = -0.85f;
        public float maxPitchLine = 0.85f;

        [Header("Foot-foul detection")]
        [Tooltip("Bowler rig whose front foot is tested against the crease. Null disables overstep detection.")]
        public Transform bowlerTransform;
        [Tooltip("Bowler-end popping crease Z. Overstepping toward the striker (z beyond this line) is a no-ball.")]
        public float bowlerCreaseZ = -8.84f;
        [Tooltip("Tolerance (m) past the crease line before the front foot counts as overstepped.")]
        public float overstepTolerance = 0.02f;

        private static readonly float[] DefaultSpeedPerType = { 36f, 33f, 22f }; // Fast, Swing, Spin

        private readonly RuntimeDeliveryParameters currentParameters = new RuntimeDeliveryParameters
        {
            deliveryName = "Runtime",
            bowlerType = BowlerType.Fast,
            speedMetersPerSecond = 36f,
            pitchLengthMeters = 6.5f,
            pitchLineMeters = 0f,
            bounceHeight = 0.046f,
            lateralSwingSign = -1f,
        };

        private int selectedTypeIndex;
        private float releaseTiming01;
        private bool footFouled;

        /// <summary>Raised when the input source requested a field-preset cycle. Consumed by the match coordinator.</summary>
        public event Action CyclePresetRequested;

        /// <summary>Live delivery parameters (aim-adjusted each prep tick; snapshot via <see cref="ConsumeRelease"/>'s out).</summary>
        public RuntimeDeliveryParameters CurrentParameters => currentParameters;

        /// <summary>Bowler type last cycled by the input source.</summary>
        public BowlerType SelectedType => (BowlerType)selectedTypeIndex;

        /// <summary>Release timing meter, 0..1, driven by holding the release input (refreshed by <see cref="TickRelease"/>).</summary>
        public float ReleaseTiming01 { get; private set; }

        /// <summary>True when the last <see cref="TickRelease"/> reported an overstep foul.</summary>
        public bool FootFouled { get; private set; }

        /// <summary>
        /// Prep phase: cycle the bowler type (resetting that type's default pace), apply the
        /// command's aim <c>deltas</c> to the live aim (clamped to the legal ranges), and
        /// surface the preset-cycle key to the coordinator.
        /// </summary>
        public void TickPrep(BowlerPrepCommand cmd)
        {
            if (cmd.CycleTypePressed)
            {
                selectedTypeIndex = (selectedTypeIndex + 1) % DefaultSpeedPerType.Length;
                currentParameters.bowlerType = SelectedType;
                currentParameters.speedMetersPerSecond = DefaultSpeedPerType[selectedTypeIndex];
            }

            if (cmd.CyclePresetPressed)
                CyclePresetRequested?.Invoke();

            if (cmd.HasAim)
            {
                // The command carries per-frame aim deltas (documented in BowlerPrepCommand);
                // they accumulate onto the live aim, then clamp into the legal window.
                currentParameters.pitchLengthMeters += cmd.pitchLengthMeters;
                currentParameters.pitchLineMeters += cmd.pitchLineMeters;
                currentParameters.ClampToLegal();
            }

            UpdateReticle();
        }

        /// <summary>Release phase: track the held-release timing meter and the foul flag.</summary>
        public void TickRelease(BowlerReleaseCommand cmd)
        {
            ReleaseTiming01 = Mathf.Clamp01(cmd.releaseTiming01);
            FootFouled = cmd.footFouled || IsFrontFootOverstepped();
        }

        /// <summary>
        /// Genuine foot-overstep test: the bowler's front foot past the bowler-end popping
        /// crease (z beyond <see cref="bowlerCreaseZ"/> toward the striker) flags the delivery
        /// as a no-ball. Requires a wired <see cref="bowlerTransform"/>.
        /// </summary>
        public bool IsFrontFootOverstepped()
        {
            return bowlerTransform != null &&
                bowlerTransform.position.z > bowlerCreaseZ + overstepTolerance;
        }

        /// <summary>
        /// Consume the release: returns true exactly once, on the frame the release input
        /// reports <see cref="BowlerReleaseCommand.ReleasePressed"/>. <paramref name="parameters"/>
        /// is a point-in-time snapshot of the live aim; <paramref name="isNoBall"/> is true when
        /// the timing landed in the red zone or the run-up fouled. On consume the timing/foul
        /// state resets, ready for the next delivery.
        /// </summary>
        public bool ConsumeRelease(
            BowlerReleaseCommand cmd, out RuntimeDeliveryParameters parameters, out bool isNoBall)
        {
            isNoBall = FootFouled || IsRedZone(ReleaseTiming01);

            if (!cmd.ReleasePressed)
            {
                parameters = null;
                return false;
            }

            parameters = currentParameters.Clone();
            ReleaseTiming01 = 0f;
            FootFouled = false;
            return true;
        }

        /// <summary>True when the timing meter is in the red zone (outside the green [0.15, 0.9] window).</summary>
        public static bool IsRedZone(float timing01) => timing01 < 0.15f || timing01 > 0.9f;

        // ------------------------------------------------------------------
        // Pitch reticle (bounce-point marker)
        // ------------------------------------------------------------------

        private GameObject reticle;

        /// <summary>Shows the pitch reticle at the current bounce point. Call while the bowler is preparing or running in.</summary>
        public void ShowReticle()
        {
            EnsureReticle();
            if (reticle != null)
                reticle.SetActive(true);
            UpdateReticle();
        }

        /// <summary>Hides the pitch reticle.</summary>
        public void HideReticle()
        {
            if (reticle != null)
                reticle.SetActive(false);
        }

        private void EnsureReticle()
        {
            if (reticle != null)
                return;

            reticle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            reticle.name = "Bowler Pitch Reticle";
            Collider reticleCollider = reticle.GetComponent<Collider>();
            if (reticleCollider != null) Destroy(reticleCollider);

            reticle.transform.rotation = Quaternion.identity;
            reticle.transform.localScale = new Vector3(0.35f, 0.005f, 0.35f);

            Renderer reticleRenderer = reticle.GetComponent<Renderer>();
            if (reticleRenderer != null)
            {
                reticleRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                reticleRenderer.receiveShadows = false;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            if (shader != null && reticleRenderer != null)
            {
                Material material = new Material(shader);
                Color tint = new Color(1f, 0.55f, 0.1f, 1f);
                if (material.HasProperty("_BaseColor"))
                    material.SetColor("_BaseColor", tint);
                else if (material.HasProperty("_Color"))
                    material.SetColor("_Color", tint);
                reticleRenderer.sharedMaterial = material;
            }
        }

        private void UpdateReticle()
        {
            if (reticle == null || !reticle.activeSelf)
                return;

            Vector3 bounce = currentParameters.BouncePoint(10.06f); // striker stump line (HalfPitchLength)
            reticle.transform.position = new Vector3(bounce.x, 0.02f, bounce.z);
        }

        private void OnDestroy()
        {
            if (reticle != null)
                Destroy(reticle);
        }
    }
}
