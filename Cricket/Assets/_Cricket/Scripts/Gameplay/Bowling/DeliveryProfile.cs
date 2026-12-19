using UnityEngine;

namespace CricketGame.Gameplay.Bowling
{
    public enum BowlerType
    {
        Fast,
        Swing,
        Spin,
    }

    [CreateAssetMenu(fileName = "DeliveryProfile", menuName = "Cricket/Delivery Profile")]
    public sealed class DeliveryProfile : ScriptableObject
    {
        [Header("Delivery")]
        public string deliveryName = "Good Length Ball";
        public BowlerType bowlerType = BowlerType.Fast;

        [Header("Ballistic Target")]
        [Tooltip("Speed at release, m/s (≈130-145 km/h for pace, 80-95 for spin).")]
        [Min(1f)] public float speedMetersPerSecond = 36f;
        [Tooltip("Pitch bounce target distance from the striker's stumps, metres (0 = at the crease).")]
        [Min(0f)] public float pitchLengthMeters = 6.5f;
        [Tooltip("Lateral offset of the bounce point from the stumps line; negative = off side (-X), positive = leg side (+X).")]
        public float pitchLineMeters;
        [Tooltip("Bounce point height above the pitch, metres.")]
        [Min(0f)] public float bounceHeight = 0.046f;

        [Header("Character")]
        [Range(0f, 1f)] public float swingStrength;
        [Range(0f, 1f)] public float spinStrength;
        [Tooltip("Direction of swing/deviation: -1 = into the off side (-X), +1 = into the leg side (+X).")]
        public float lateralSwingSign = -1f;

        /// <summary>World-space point on the pitch where this delivery is aimed to bounce.</summary>
        public Vector3 BouncePoint(float strikerStumpZ)
        {
            return new Vector3(pitchLineMeters, bounceHeight, strikerStumpZ - pitchLengthMeters);
        }

        /// <summary>
        /// Ballistic solve for the release velocity: choose a release angle so that, under
        /// gravity, the ball launched from <paramref name="release"/> bounces at the
        /// profile's target point. Returns the horizontal direction plus the speed needed.
        /// Uses the flat-trajectory solution (two possible arcs; we pick the flatter one
        /// for pace, the loopier one only when the speed cannot reach the target flat).
        /// </summary>
        public Vector3 SolveReleaseVelocity(Vector3 release, float strikerStumpZ)
        {
            Vector3 target = BouncePoint(strikerStumpZ);
            Vector3 delta = target - release;

            float horizontal = new Vector2(delta.x, delta.z).magnitude;
            float vertical = delta.y;
            float g = Mathf.Abs(Physics.gravity.y);
            float speed = Mathf.Max(1f, speedMetersPerSecond);

            // tanθ = (v² − √(v⁴ − g(g·d² + 2·y·v²))) / (g·d) — the flatter (low) arc.
            float v2 = speed * speed;
            float root = v2 * v2 - g * (g * horizontal * horizontal + 2f * vertical * v2);
            float theta;
            if (root >= 0f)
            {
                theta = Mathf.Atan2(v2 - Mathf.Sqrt(root), g * horizontal);
            }
            else
            {
                // Target unreachable at this speed: minimum-energy (45°) trajectory and scale speed up.
                theta = Mathf.PI * 0.25f;
                float required = Mathf.Sqrt(g * (horizontal + Mathf.Sqrt(horizontal * horizontal + vertical * vertical)));
                speed = Mathf.Max(speed, required);
            }

            Vector3 flatDirection = new Vector3(delta.x, 0f, delta.z).normalized;
            float cos = Mathf.Cos(theta);
            float sin = Mathf.Sin(theta);
            return new Vector3(flatDirection.x * cos, sin, flatDirection.z * cos) * speed;
        }

        /// <summary>Km/h readout for the HUD.</summary>
        public float SpeedKph => speedMetersPerSecond * 3.6f;
    }
}
