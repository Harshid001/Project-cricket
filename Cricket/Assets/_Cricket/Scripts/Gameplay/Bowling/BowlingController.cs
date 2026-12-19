using UnityEngine;

namespace CricketGame.Gameplay.Bowling
{
    /// <summary>Owns creation/reuse and launch of a delivery ball.</summary>
    public sealed class BowlingController : MonoBehaviour
    {
        [Header("Fallback (used when no profile is supplied)")]
        public float fallbackSpeed = 22f;
        public float fallbackLift = 2.5f;
        [Range(-15f, 15f)] public float fallbackLateralDegrees;

        /// <summary>
        /// Profile-driven delivery: solves the release velocity so the ball bounces at the
        /// profile's target pitch length/line, then arms the ball's swing/spin character.
        /// The release position is the live bowler hand (or release point) world position.
        /// </summary>
        public global::CricketBallActor Deliver(
            Rigidbody ballPrefab, Rigidbody reusableBall, Vector3 releasePosition,
            DeliveryProfile profile, float strikerStumpZ)
        {
            if (profile == null)
                throw new System.ArgumentNullException(nameof(profile));

            Rigidbody body = reusableBall != null
                ? reusableBall
                : Instantiate(ballPrefab, releasePosition, Quaternion.identity);

            body.transform.position = releasePosition;
            global::CricketBallActor ball = body.GetComponent<global::CricketBallActor>();
            if (ball == null)
                ball = body.gameObject.AddComponent<global::CricketBallActor>();

            Vector3 velocity = profile.SolveReleaseVelocity(releasePosition, strikerStumpZ);

            // Lateral swing/deviation axis: -1 pushes toward off side (-X), +1 toward leg side (+X).
            Vector3 lateralAxis = Vector3.right * Mathf.Sign(profile.lateralSwingSign == 0f ? 1f : profile.lateralSwingSign);
            ball.BeginDelivery(lateralAxis,
                profile.swingStrength,
                profile.spinStrength);
            ball.Bowl(velocity);
            return ball;
        }

        /// <summary>
        /// Runtime-parameters delivery: identical to the profile overload, but the
        /// ballistic target and swing/spin character come from a mutable
        /// <see cref="RuntimeDeliveryParameters"/> (live aim, per-delivery tuning).
        /// </summary>
        public global::CricketBallActor Deliver(
            Rigidbody ballPrefab, Rigidbody reusableBall, Vector3 releasePosition,
            RuntimeDeliveryParameters parameters, float strikerStumpZ)
        {
            if (parameters == null)
                throw new System.ArgumentNullException(nameof(parameters));

            Rigidbody body = reusableBall != null
                ? reusableBall
                : Instantiate(ballPrefab, releasePosition, Quaternion.identity);

            body.transform.position = releasePosition;
            global::CricketBallActor ball = body.GetComponent<global::CricketBallActor>();
            if (ball == null)
                ball = body.gameObject.AddComponent<global::CricketBallActor>();

            Vector3 velocity = parameters.SolveReleaseVelocity(releasePosition, strikerStumpZ);

            // Lateral swing/deviation axis: -1 pushes toward off side (-X), +1 toward leg side (+X).
            Vector3 lateralAxis = Vector3.right * Mathf.Sign(parameters.lateralSwingSign == 0f ? 1f : parameters.lateralSwingSign);
            ball.BeginDelivery(lateralAxis,
                parameters.swingStrength,
                parameters.spinStrength);
            ball.Bowl(velocity);
            return ball;
        }

        /// <summary>Transform-overload convenience for the explicit-velocity fallback.</summary>
        public global::CricketBallActor Deliver(
            Rigidbody ballPrefab, Rigidbody reusableBall, Transform releasePoint, Vector3 velocity)
        {
            if (releasePoint == null)
                throw new System.ArgumentNullException(nameof(releasePoint));
            return Deliver(ballPrefab, reusableBall, releasePoint.position, velocity);
        }

        /// <summary>
        /// Explicit-velocity delivery (fallback when no profile is supplied).
        /// </summary>
        public global::CricketBallActor Deliver(
            Rigidbody ballPrefab, Rigidbody reusableBall, Vector3 releasePosition, Vector3 velocity)
        {
            Rigidbody body = reusableBall != null
                ? reusableBall
                : Instantiate(ballPrefab, releasePosition, Quaternion.identity);

            body.transform.position = releasePosition;
            global::CricketBallActor ball = body.GetComponent<global::CricketBallActor>();
            if (ball == null)
                ball = body.gameObject.AddComponent<global::CricketBallActor>();

            ball.BeginDelivery(
                Vector3.right * Mathf.Sign(FallbackLateralSign(velocity)),
                0f, 0f);
            ball.Bowl(velocity);
            return ball;
        }

        private static float FallbackLateralSign(Vector3 velocity)
        {
            return velocity.x >= 0f ? 1f : -1f;
        }
    }
}
