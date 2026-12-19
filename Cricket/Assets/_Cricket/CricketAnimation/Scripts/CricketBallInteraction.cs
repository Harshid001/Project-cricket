using UnityEngine;

namespace CricketGame.Animation
{
    /// <summary>
    /// Coordinates ball physics with animation synchronisation:
    /// * Releases the ball from a bowler/fielder hand at the exact animation frame
    ///   (via AnimationEvent), never using an arbitrary delay.
    /// * Detects bat-ball contact and hands impact data to the batting controller.
    /// </summary>
    public sealed class CricketBallInteraction : MonoBehaviour, IAnimationEventListener
    {
        [Header("Ball")]
        [Tooltip("The live cricket ball actor.")]
        public CricketBallActor ball;

        [Header("Release")]
        [Tooltip("When the bowler/fielder holds the ball parented to this transform, release it here.")]
        public Transform releaseSocket;
        [Tooltip("Default release speed (m/s) when the animation does not supply one.")]
        public float defaultReleaseSpeed = 24f;
        [Tooltip("Release direction override (defaults to forward of the thrower).")]
        public Vector3 releaseDirection = Vector3.forward;

        [Header("Bat contact")]
        [Tooltip("The bat transform whose swept blade is tested against the ball.")]
        public Transform batTransform;
        [Tooltip("Contact radius around the bat (metres).")]
        public float contactRadius = 0.08f;

        private bool ballHeld;
        private Vector3 heldLocalPosition;
        private Quaternion heldLocalRotation;

        public bool BallHeld => ballHeld;

        private void Awake()
        {
            if (ball == null)
            {
                var found = FindObjectOfType<CricketBallActor>();
                if (found != null) ball = found;
            }
        }

        /// <summary>Attach the ball to a hand socket (e.g. at the start of a bowling run-up).</summary>
        public void HoldBall(CricketBallActor ballActor, Transform socket)
        {
            if (ballActor == null) return;
            ball = ballActor;
            releaseSocket = socket;
            AttachToSocket();
        }

        private void AttachToSocket()
        {
            if (ball == null || releaseSocket == null) return;
            Rigidbody body = ball.GetComponent<Rigidbody>();
            if (body != null)
            {
                // Setting velocity on a kinematic body logs a warning and is ignored,
                // so zero it while still dynamic, then switch to kinematic.
                if (!body.isKinematic)
                {
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }
                body.isKinematic = true;
            }
            ball.transform.SetParent(releaseSocket, true);
            heldLocalPosition = ball.transform.localPosition;
            heldLocalRotation = ball.transform.localRotation;
            ballHeld = true;
        }

        /// <summary>Release the ball at the current animation frame. Call from an AnimationEvent.</summary>
        public void ReleaseBall(Vector3 releasePositionOverride, Vector3 velocityOverride)
        {
            if (ball == null) return;

            Rigidbody body = ball.GetComponent<Rigidbody>();
            ball.transform.SetParent(null, true);

            Vector3 releasePos = releasePositionOverride != Vector3.zero
                ? releasePositionOverride
                : (releaseSocket != null ? releaseSocket.position : ball.transform.position);
            ball.transform.position = releasePos;

            Vector3 velocity = velocityOverride.sqrMagnitude > 0.0001f
                ? velocityOverride
                : ((releaseSocket != null ? releaseSocket.forward : releaseDirection).normalized * defaultReleaseSpeed);

            if (body != null)
            {
                body.isKinematic = false;
                body.linearVelocity = velocity;
                body.angularVelocity = new Vector3(10f, 0f, 4f);
            }
            ballHeld = false;

            ball.Bowl(velocity);
        }

        /// <summary>Convenience release using the configured default speed and direction.</summary>
        public void ReleaseBall()
        {
            ReleaseBall(Vector3.zero, Vector3.zero);
        }

        /// <summary>Test bat-ball contact. Returns true if the ball is within the contact radius.</summary>
        public bool TestBatContact(out Vector3 contactPoint)
        {
            contactPoint = Vector3.zero;
            if (ball == null || batTransform == null) return false;
            Vector3 toBall = ball.transform.position - batTransform.position;
            if (toBall.sqrMagnitude <= contactRadius * contactRadius)
            {
                contactPoint = ball.transform.position;
                return true;
            }
            return false;
        }

        void IAnimationEventListener.OnAnimationEvent(AnimationEventPayload payload)
        {
            if (payload.Source == null || payload.Source != gameObject) return;

            switch (payload.Kind)
            {
                case AnimationEventKind.BallRelease:
                    ReleaseBall(payload.WorldPosition, payload.WorldVelocity);
                    break;
                case AnimationEventKind.BallContact:
                    // Contact already resolved by the sweeping test in BattingController;
                    // this event can be used to trigger impact VFX / sound.
                    break;
            }
        }
    }
}
