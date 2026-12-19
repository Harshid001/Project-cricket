using System.Collections.Generic;
using UnityEngine;

namespace CricketGame.Animation
{
    /// <summary>
    /// Tracks a cricket ball in real time: estimates velocity, predicts where it will
    /// reach the batter / a fielder, and supplies interception data so the animation
    /// system can select the correct catch, pickup or shot animation.
    /// </summary>
    public sealed class CricketBallTracking : MonoBehaviour, IBallTrackingListener
    {
        [Header("Ball")]
        public CricketBallActor trackedBall;

        [Header("Prediction")]
        [Tooltip("Maximum seconds to predict ahead.")]
        public float maxPredictionTime = 2f;
        [Tooltip("Gravity used for the ballistic prediction (m/s^2).")]
        public float gravity = -9.81f;
        [Tooltip("Pitch / ground level used to detect bounce and crease arrival.")]
        public float groundY = 0f;

        [Header("Crease reference (striker's end, -Z is the bowler)")]
        public Transform strikerCrease;
        public float strikerCreaseZ = 8.25f;

        private Vector3 lastPosition;
        private Vector3 velocity;
        private bool hasValidVelocity;
        private float lastUpdateTime;

        public Vector3 Position => trackedBall != null ? trackedBall.transform.position : lastPosition;
        public Vector3 Velocity => velocity;
        public bool HasValidVelocity => hasValidVelocity;

        /// <summary>Broadcasts tracking updates to listeners (batting / fielding controllers).</summary>
        public event System.Action<Vector3, Vector3, float> OnTracked;

        private void Awake()
        {
            if (trackedBall == null)
            {
                var found = FindObjectOfType<CricketBallActor>();
                if (found != null) trackedBall = found;
            }
            lastPosition = Position;
            lastUpdateTime = Time.time;
        }

        private void FixedUpdate()
        {
            UpdateTracking(Time.fixedDeltaTime);
        }

        private void Update()
        {
            UpdateTracking(Time.deltaTime);
        }

        private void UpdateTracking(float deltaTime)
        {
            if (trackedBall == null) return;
            Vector3 current = trackedBall.transform.position;
            float now = Time.time;
            float dt = now - lastUpdateTime;
            if (dt > 0.0001f)
            {
                velocity = (current - lastPosition) / dt;
                hasValidVelocity = true;
            }
            lastPosition = current;
            lastUpdateTime = now;

            OnTracked?.Invoke(current, velocity, PredictTimeToCrease(current, velocity));
        }

        /// <summary>Estimated seconds until the ball reaches the striker's crease plane.</summary>
        public float PredictTimeToCrease(Vector3 ballPosition, Vector3 ballVelocity)
        {
            float targetZ = strikerCrease != null ? strikerCrease.position.z : strikerCreaseZ;
            float closing = ballVelocity.z;
            if (closing <= 0.5f) return float.MaxValue;
            float distance = Mathf.Max(0f, targetZ - ballPosition.z);
            return distance / closing;
        }

        /// <summary>Predicts where the ball will be at a future time (simple ballistic).</summary>
        public Vector3 PredictPosition(Vector3 startPosition, Vector3 startVelocity, float seconds)
        {
            seconds = Mathf.Clamp(seconds, 0f, maxPredictionTime);
            Vector3 p = startPosition;
            p += startVelocity * seconds;
            p.y += 0.5f * gravity * seconds * seconds;
            return p;
        }

        /// <summary>Predicts the interception point where the ball reaches a given height/plane.</summary>
        public bool PredictIntercept(Vector3 startPosition, Vector3 startVelocity, float targetY,
            out Vector3 interceptPoint, out float time)
        {
            interceptPoint = startPosition;
            time = 0f;
            if (startVelocity.sqrMagnitude < 0.0001f) return false;

            // Solve startPosition.y + vy*t + 0.5*g*t^2 = targetY
            float a = 0.5f * gravity;
            float b = startVelocity.y;
            float c = startPosition.y - targetY;
            float discriminant = b * b - 4f * a * c;
            if (discriminant < 0f) return false;

            float sqrtD = Mathf.Sqrt(discriminant);
            float t1 = (-b - sqrtD) / (2f * a);
            float t2 = (-b + sqrtD) / (2f * a);
            float chosen = -1f;
            if (t1 > 0.01f) chosen = t1;
            else if (t2 > 0.01f) chosen = t2;
            if (chosen < 0f || chosen > maxPredictionTime) return false;

            time = chosen;
            interceptPoint = PredictPosition(startPosition, startVelocity, chosen);
            return true;
        }

        /// <summary>Estimates the point on the ground where the ball will bounce.</summary>
        public bool PredictBouncePoint(out Vector3 bouncePoint, out float bounceTime)
        {
            return PredictIntercept(Position, velocity, groundY, out bouncePoint, out bounceTime);
        }

        void IBallTrackingListener.OnBallTracked(Vector3 position, Vector3 velocity, float predictedInterceptTime)
        {
            // Default: forward to any listeners registered directly on this instance.
        }
    }
}
