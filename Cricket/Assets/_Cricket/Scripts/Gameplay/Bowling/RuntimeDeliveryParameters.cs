using UnityEngine;

namespace CricketGame.Gameplay.Bowling
{
    /// <summary>
    /// Plain mutable data carrier mirroring <see cref="DeliveryProfile"/>'s ballistic fields,
    /// so a delivery's parameters can be built once from a profile and then adjusted
    /// (aim, type, speed) without touching the ScriptableObject.
    /// </summary>
    public sealed class RuntimeDeliveryParameters
    {
        public string deliveryName;
        public BowlerType bowlerType;
        public float speedMetersPerSecond;
        public float pitchLengthMeters;
        public float bounceHeight;
        public float pitchLineMeters;
        public float swingStrength;
        public float spinStrength;
        public float lateralSwingSign;

        /// <summary>Copies the profile's fields into a fresh parameter set; the profile is never mutated.</summary>
        public static RuntimeDeliveryParameters FromProfile(DeliveryProfile profile)
        {
            return new RuntimeDeliveryParameters
            {
                deliveryName = profile.deliveryName,
                bowlerType = profile.bowlerType,
                speedMetersPerSecond = profile.speedMetersPerSecond,
                pitchLengthMeters = profile.pitchLengthMeters,
                bounceHeight = profile.bounceHeight,
                pitchLineMeters = profile.pitchLineMeters,
                swingStrength = profile.swingStrength,
                spinStrength = profile.spinStrength,
                lateralSwingSign = profile.lateralSwingSign,
            };
        }

        /// <summary>Clamps the aim fields to their legal ranges, in place.</summary>
        public RuntimeDeliveryParameters ClampToLegal()
        {
            pitchLengthMeters = Mathf.Clamp(pitchLengthMeters, 0.5f, 10.5f);
            pitchLineMeters = Mathf.Clamp(pitchLineMeters, -0.85f, 0.85f);
            return this;
        }

        /// <summary>World-space point on the pitch where this delivery is aimed to bounce.</summary>
        public Vector3 BouncePoint(float strikerStumpZ)
        {
            return new Vector3(pitchLineMeters, bounceHeight, strikerStumpZ - pitchLengthMeters);
        }

        /// <summary>
        /// Ballistic solve for the release velocity: pick the release angle such that, under
        /// gravity, the ball launched from <paramref name="release"/> bounces at the target
        /// point. Returns the flat direction plus the speed needed.
        /// Uses the flatter (low) arc; falls back to a 45-degree minimum-energy trajectory
        /// (with the speed scaled up) when the target is unreachable at the set speed.
        /// </summary>
        public Vector3 SolveReleaseVelocity(Vector3 release, float strikerStumpZ)
        {
            Vector3 target = BouncePoint(strikerStumpZ);
            Vector3 delta = target - release;

            float horizontal = new Vector2(delta.x, delta.z).magnitude;
            float vertical = delta.y;
            float g = Mathf.Abs(Physics.gravity.y);
            float speed = Mathf.Max(1f, speedMetersPerSecond);

            // tan(theta) = (v^2 - sqrt(v^4 - g * (g * d^2 + 2 * y * v^2))) / (g * d) - the flatter (low) arc.
            float v2 = speed * speed;
            float root = v2 * v2 - g * (g * horizontal * horizontal + 2f * vertical * v2);
            float theta;
            if (root >= 0f)
            {
                theta = Mathf.Atan2(v2 - Mathf.Sqrt(root), g * horizontal);
            }
            else
            {
                // Target unreachable at this speed: 45-degree minimum-energy trajectory, speed scaled up.
                theta = Mathf.PI * 0.25f;
                float required = Mathf.Sqrt(g * (horizontal + Mathf.Sqrt(horizontal * horizontal + vertical * vertical)));
                speed = Mathf.Max(speed, required);
            }

            Vector3 flatDirection = new Vector3(delta.x, 0f, delta.z).normalized;
            float cos = Mathf.Cos(theta);
            float sin = Mathf.Sin(theta);
            return new Vector3(flatDirection.x * cos, sin, flatDirection.z * cos) * speed;
        }

        /// <summary>km/h readout for the HUD.</summary>
        public float SpeedKph => speedMetersPerSecond * 3.6f;

        /// <summary>Point-in-time copy, for snapshotting the parameters at release.</summary>
        public RuntimeDeliveryParameters Clone()
        {
            return new RuntimeDeliveryParameters
            {
                deliveryName = deliveryName,
                bowlerType = bowlerType,
                speedMetersPerSecond = speedMetersPerSecond,
                pitchLengthMeters = pitchLengthMeters,
                bounceHeight = bounceHeight,
                pitchLineMeters = pitchLineMeters,
                swingStrength = swingStrength,
                spinStrength = spinStrength,
                lateralSwingSign = lateralSwingSign,
            };
        }
    }
}
