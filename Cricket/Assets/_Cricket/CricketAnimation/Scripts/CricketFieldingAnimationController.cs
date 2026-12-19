using UnityEngine;

namespace CricketGame.Animation
{
    /// <summary>
    /// Drives fielder animation states: alert idle, movement, catch attempts,
    /// pickups and throws. Hand IK follows the ball so catches and pickups are
    /// synchronised with actual ball contact. Throws release the ball at the
    /// animation frame via CricketBallInteraction.
    /// </summary>
    [RequireComponent(typeof(CricketIKController))]
    [RequireComponent(typeof(CricketBallInteraction))]
    public sealed class CricketFieldingAnimationController : CricketPlayerAnimationController,
        IFieldingAnimationSource
    {
        [Header("State names (must match the fielding Animator Controller)")]
        [SerializeField] private string idleState = "FielderIdle";
        [SerializeField] private string alertState = "FielderAlert";
        [SerializeField] private string moveState = "FielderMove";
        [SerializeField] private string catchState = "FielderCatch";
        [SerializeField] private string pickupState = "FielderPickup";
        [SerializeField] private string throwState = "FielderThrow";
        [SerializeField] private string diveState = "FielderDive";

        [Header("References")]
        [SerializeField] private CricketBallActor trackedBall;
        [SerializeField] private Transform fielderHand;   // glove / catching hand
        [SerializeField] private Transform throwHand;     // throwing hand

        private CricketIKController ik;
        private CricketBallInteraction ballInteraction;
        private FieldingAnimationRequest pendingRequest;
        private bool requestPending;
        private bool catchCompleted;

        public FieldingAnimationRequest PendingRequest => pendingRequest;
        public bool IsFielding => requestPending;

        protected override void Awake()
        {
            base.Awake();
            ik = GetComponent<CricketIKController>();
            ballInteraction = GetComponent<CricketBallInteraction>();
            if (ballInteraction != null && trackedBall != null)
                ballInteraction.ball = trackedBall;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            OnAnimationEvent += HandleAnimationEvent;
        }

        protected override void OnDisable()
        {
            OnAnimationEvent -= HandleAnimationEvent;
            base.OnDisable();
        }

        // ------------------------------------------------------------------ IFieldingAnimationSource

        public bool TryGetFieldingRequest(out FieldingAnimationRequest request)
        {
            request = pendingRequest;
            return requestPending;
        }

        /// <summary>Called by FieldingManager when this fielder must intercept the ball.</summary>
        public void RequestIntercept(GameObject fielder, Vector3 interceptPoint,
            Vector3 ballPosition, Vector3 ballVelocity, bool isCatch, bool isDive)
        {
            pendingRequest = new FieldingAnimationRequest
            {
                Fielder = fielder,
                InterceptPoint = interceptPoint,
                BallPosition = ballPosition,
                BallVelocity = ballVelocity,
                IsCatch = isCatch,
                IsDive = isDive
            };
            requestPending = true;
            catchCompleted = false;
        }

        /// <summary>Called when the fielder should throw at a stump end.</summary>
        public void RequestThrow(Vector3 targetPosition, float speed = 24f)
        {
            pendingRequest = new FieldingAnimationRequest
            {
                Fielder = gameObject,
                InterceptPoint = targetPosition,
                BallPosition = throwHand != null ? throwHand.position : transform.position,
                IsCatch = false
            };
            requestPending = true;
            SetFloat("ThrowSpeed", speed);
            SetTrigger("Throw");
        }

        /// <summary>Reset to idle after the fielding action completes.</summary>
        public void ReturnToIdle()
        {
            requestPending = false;
            catchCompleted = false;
            CrossFade(idleState, fade: 0.15f);
            SetTrigger("ReturnToIdle");
        }

        // ------------------------------------------------------------------ Update

        protected override void Update()
        {
            base.Update();

            if (!requestPending) return;

            // While intercepting, keep the catching hand aimed at the predicted ball position.
            if (trackedBall != null && ik != null && fielderHand != null)
            {
                Vector3 target = pendingRequest.BallPosition;
                ik.UseLeftHandTarget = true;
                ik.LeftHandTarget = target;
                ik.UseHeadLookAt = true;
                ik.HeadLookTarget = target;
            }

            if (catchCompleted && IsInState(catchState))
            {
                GetNormalizedTime(overlayLayer);
            }
        }

        // ------------------------------------------------------------------ Animation event handling

        private void HandleAnimationEvent(AnimationEventPayload payload)
        {
            if (payload.Source != null && !ReferenceEquals(payload.Source.transform.root, transform.root))
                return;

            switch (payload.Kind)
            {
                case AnimationEventKind.BallContact:
                    OnBallContact(payload);
                    break;
                case AnimationEventKind.ThrowReleased:
                    OnThrowReleased(payload);
                    break;
                case AnimationEventKind.CatchSecured:
                    catchCompleted = true;
                    break;
            }
        }

        private void OnBallContact(AnimationEventPayload payload)
        {
            if (trackedBall == null) return;
            // Secure the ball in the hand at contact.
            if (ballInteraction != null)
                ballInteraction.HoldBall(trackedBall, fielderHand);

            AnimationEventBus.Fire(gameObject, AnimationEventKind.CatchSecured,
                trackedBall.transform, payload.WorldPosition, ReadBallVelocity(trackedBall),
                payload.NormalizedTime, payload.AnimatorTime,
                new { catchType = pendingRequest.IsCatch ? "catch" : "pickup" });

            catchCompleted = true;
            requestPending = false;
        }

        private void OnThrowReleased(AnimationEventPayload payload)
        {
            if (trackedBall == null) return;
            Vector3 releaseVel = payload.WorldVelocity != Vector3.zero
                ? payload.WorldVelocity
                : ((throwHand != null ? throwHand.forward : transform.forward) * 24f);

            ballInteraction?.ReleaseBall(payload.WorldPosition, releaseVel);

            AnimationEventBus.Fire(gameObject, AnimationEventKind.ThrowReleased,
                trackedBall.transform, payload.WorldPosition, releaseVel,
                payload.NormalizedTime, payload.AnimatorTime,
                new { target = pendingRequest.InterceptPoint });

            requestPending = false;
        }

        /// <summary>Helper extension-style read of ball velocity when BallActor exposes it.</summary>
        // (CricketBallActor exposes Velocity via CricketBallTracking; here we read the rigidbody directly.)
        private static Vector3 ReadBallVelocity(CricketBallActor actor)
        {
            if (actor == null) return Vector3.zero;
            var body = actor.GetComponent<Rigidbody>();
            return body != null ? body.linearVelocity : Vector3.zero;
        }
    }
}
