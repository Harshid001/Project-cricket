using UnityEngine;
using UnityEngine.InputSystem;

namespace CricketGame.Gameplay.Batting
{
    /// <summary>
    /// A/S/D (+W/C) crease positioning for the right-handed batter.
    /// A shuffles leg side (+X), D shuffles off side (-X), S steps back deep in the
    /// crease (+Z), W steps forward down the pitch (-Z), and C re-centers the stance
    /// depth to the default guard. Translation locks while a swing is committed so the
    /// bat path stays predictable. Y is preserved from the scene spawn height.
    /// Coordinate frame: bowler at -Z, stumps at +Z; off side -X, leg side +X.
    /// </summary>
    public sealed class BatterPositionController : MonoBehaviour
    {
        [Header("Scene references")]
        [SerializeField] private Transform batter;

        [Header("Movement feel")]
        [Tooltip("Lateral shuffle speed (m/s) for A/D.")]
        [SerializeField, Min(0.5f)] private float lateralSpeed = 3.2f;
        [Tooltip("Crease depth speed (m/s) for S/W.")]
        [SerializeField, Min(0.5f)] private float depthSpeed = 2.4f;
        [Tooltip("Acceleration toward the commanded velocity (m/s²) — crisp, never floaty.")]
        [SerializeField, Min(1f)] private float acceleration = 22f;

        [Header("Safe crease bounds (world axes)")]
        [Tooltip("Lateral X clamp — inside the return crease (1.32m), enough to reach -0.30 off-breaks and still pull leg-side.")]
        [SerializeField] private float minLateralX = -0.85f;
        [SerializeField] private float maxLateralX = 0.95f;
        [Tooltip("Depth Z clamp — clear of Wicket_Striker (z = 10.06) yet reaching the popping crease (8.84).")]
        [SerializeField] private float minDepthZ = 7.25f;
        [SerializeField] private float maxDepthZ = 8.88f;

        [Header("Default guard")]
        [SerializeField] private Vector3 defaultGuard = new Vector3(0.25f, 0.9f, 8.25f);

        [Header("New-ball resets")]
        [SerializeField] private bool resetLateralOnNewBall = false;
        [SerializeField] private bool resetDepthOnNewBall = true;

        [Header("Guard indicator thresholds")]
        [Tooltip("|X| beyond this reports Off/Leg Stump guard in the HUD.")]
        [SerializeField, Min(0.05f)] private float guardStumpHalfWidth = 0.115f;

        private BattingController battingController;
        private Vector3 velocity;
        private float lockedHeight;
        private bool recenterRequested;
        private bool recenterActive;

        /// <summary>Latest crease move input (x = lateral [-1..1], y = depth [-1..1]).</summary>
        public Vector2 MoveInput { get; private set; }

        /// <summary>Human-readable current guard relative to the stumps.</summary>
        public string GuardLabel
        {
            get
            {
                if (batter == null) return string.Empty;
                float x = batter.position.x;
                if (x < -guardStumpHalfWidth) return "Off Stump";
                if (x > guardStumpHalfWidth) return "Leg Stump";
                return "Middle";
            }
        }

        public void Configure(Transform batterTransform, BattingController controller)
        {
            batter = batterTransform;
            battingController = controller;
            if (batter != null)
                lockedHeight = batter.position.y;
        }

        /// <summary>
        /// Read crease input and integrate the batter transform. Call once per frame from
        /// the game loop. <paramref name="movementAllowed"/> gates movement to an active
        /// innings before the delivery is resolved; the swing lock is applied internally.
        /// </summary>
        public void Tick(Keyboard keyboard, bool movementAllowed)
        {
            if (batter == null)
                return;

            bool swingLocked = battingController != null && battingController.SwingActive;
            Vector2 input = Vector2.zero;
            if (keyboard != null && movementAllowed && !swingLocked)
            {
                if (keyboard.aKey.isPressed) input.x += 1f; // Leg side (+X)
                if (keyboard.dKey.isPressed) input.x -= 1f; // Off side (-X)
                if (keyboard.sKey.isPressed) input.y += 1f; // Step back / deep (+Z)
                if (keyboard.wKey.isPressed) input.y -= 1f; // Step forward (-Z)
                if (keyboard.cKey.wasPressedThisFrame) recenterRequested = true;
            }

            ApplyInput(input);
        }

        /// <summary>
        /// Transport-agnostic overload: integrates a <see cref="BatterMoveCommand"/> from the
        /// match control source (same semantics as the keyboard overload — x = lateral
        /// [-1..1] with +1 leg side, y = depth [-1..1] with +1 back in the crease,
        /// <see cref="BatterMoveCommand.ReCenterPressed"/> re-centers the guard).
        /// </summary>
        public void Tick(BatterMoveCommand moveCommand, bool movementAllowed)
        {
            if (batter == null)
                return;

            if (!movementAllowed)
            {
                ApplyInput(Vector2.zero);
                return;
            }

            Vector2 input = new Vector2(
                Mathf.Clamp(moveCommand.moveX, -1f, 1f),
                Mathf.Clamp(moveCommand.moveZ, -1f, 1f));
            if (moveCommand.ReCenterPressed)
                recenterRequested = true;

            ApplyInput(input);
        }

        private void ApplyInput(Vector2 input)
        {
            if (batter == null)
                return;

            bool swingLocked = battingController != null && battingController.SwingActive;
            if (swingLocked)
                input = Vector2.zero;

            if (recenterRequested)
            {
                recenterRequested = false;
                recenterActive = true;
            }

            // Explicit depth input cancels the re-center.
            if (recenterActive && Mathf.Abs(input.y) > 0.01f)
                recenterActive = false;

            if (recenterActive)
            {
                float depthDelta = defaultGuard.z - batter.position.z;
                if (Mathf.Abs(depthDelta) < 0.02f)
                {
                    recenterActive = false;
                    velocity.z = 0f;
                }
                else
                {
                    input.y = Mathf.Clamp(depthDelta, -1f, 1f);
                }
            }

            MoveInput = input;

            Vector3 position = batter.position;
            Vector3 targetVelocity = new Vector3(input.x * lateralSpeed, 0f, input.y * depthSpeed);
            velocity = Vector3.MoveTowards(velocity, targetVelocity, acceleration * Time.deltaTime);

            if (velocity.sqrMagnitude > 0.0001f)
            {
                position += velocity * Time.deltaTime;
                position.x = Mathf.Clamp(position.x, minLateralX, maxLateralX);
                position.z = Mathf.Clamp(position.z, minDepthZ, maxDepthZ);
                position.y = lockedHeight;
                batter.position = position;
            }
            else
            {
                velocity = Vector3.zero;
            }
        }

        /// <summary>
        /// Called when a new delivery begins. Optionally restores the default guard so a
        /// pure A/S/D player is never trapped deep or wide behind the crease.
        /// </summary>
        public void NotifyNewDelivery()
        {
            if (batter == null)
                return;

            if (resetLateralOnNewBall)
            {
                Vector3 position = batter.position;
                position.x = defaultGuard.x;
                position.y = lockedHeight;
                batter.position = position;
                velocity.x = 0f;
            }

            if (resetDepthOnNewBall)
            {
                recenterActive = Mathf.Abs(batter.position.z - defaultGuard.z) > 0.02f;
                velocity.z = 0f;
            }
        }
    }
}
