using UnityEngine;

namespace CricketGame.Animation
{
    /// <summary>
    /// Lightweight movement driver that translates animation states (running,
    /// bowling run-up, fielding intercept) into transform movement. Designed to
    /// sit alongside the existing CricketProceduralPlayer / FielderActor without
    /// replacing them: it only moves the transform when explicitly asked.
    /// </summary>
    public sealed class CricketPlayerMovement : MonoBehaviour
    {
        [Header("Movement")]
        [Tooltip("Whether this component drives the transform (false = animation only).")]
        public bool driveTransform = true;
        [Tooltip("Maximum movement speed (m/s).")]
        public float maxSpeed = 7f;
        [Tooltip("Rotation sharpness when facing the direction of travel.")]
        public float rotationSharpness = 10f;

        [Header("Running between wickets")]
        [Tooltip("Distance within which the player is considered at the crease.")]
        public float creaseThreshold = 0.15f;

        private Vector3 targetPosition;
        private bool moving;
        private float currentSpeed;
        private CricketRunningController runningController;

        public bool IsMoving => moving;
        public Vector3 TargetPosition => targetPosition;

        private void Awake() => runningController = GetComponent<CricketRunningController>();

        private void Update()
        {
            if (!driveTransform || !moving) return;

            Vector3 current = transform.position;
            Vector3 flatTarget = new Vector3(targetPosition.x, current.y, targetPosition.z);
            Vector3 delta = flatTarget - new Vector3(current.x, current.y, current.z);
            float distance = delta.magnitude;

            if (distance > creaseThreshold)
            {
                Vector3 direction = delta / distance;
                float step = currentSpeed * Time.deltaTime;
                transform.position += direction * Mathf.Min(distance, step);
                transform.position = new Vector3(transform.position.x, current.y, transform.position.z);

                Quaternion targetRot = Quaternion.LookRotation(direction, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSharpness * Time.deltaTime);
            }
            else
            {
                Stop();
            }
        }

        /// <summary>Begin moving toward a target at a given speed (0..maxSpeed).</summary>
        public void MoveTo(Vector3 target, float speed)
        {
            targetPosition = target;
            currentSpeed = Mathf.Clamp(speed, 0f, maxSpeed);
            moving = currentSpeed > 0.001f;
        }

        /// <summary>Stop movement and return to idle.</summary>
        public void Stop()
        {
            moving = false;
            currentSpeed = 0f;
            runningController?.ReturnToIdle();
        }

        /// <summary>Teleport to the bowling mark / crease (used between deliveries).</summary>
        public void SnapTo(Vector3 position, Quaternion rotation)
        {
            Stop();
            transform.position = position;
            transform.rotation = rotation;
        }
    }
}
