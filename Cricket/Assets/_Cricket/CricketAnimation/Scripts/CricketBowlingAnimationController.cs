using UnityEngine;

namespace CricketGame.Animation
{
    /// <summary>
    /// Drives bowling animation states: idle, run-up, gather, jump, delivery stride,
    /// ball release and follow-through. The ball is released at the exact animation
    /// frame via an AnimationEvent (CricketBallInteraction.ReleaseBall) so gameplay
    /// velocity is applied with zero arbitrary delay.
    /// </summary>
    [RequireComponent(typeof(CricketIKController))]
    [RequireComponent(typeof(CricketBallInteraction))]
    public sealed class CricketBowlingAnimationController : CricketPlayerAnimationController,
        IBowlingAnimationSource
    {
        [Header("State names (must match the bowling Animator Controller)")]
        [SerializeField] private string idleState = "BowlerIdle";
        [SerializeField] private string runUpState = "BowlingRunUp";
        [SerializeField] private string deliveryState = "BowlingDelivery";
        [SerializeField] private string followThroughState = "BowlingFollowThrough";
        [SerializeField] private string returnState = "BowlerReturnToMark";

        [Header("Handedness / style")]
        [SerializeField] private BowlingStyleAnim style = BowlingStyleAnim.RightArmFast;

        [Header("References")]
        [SerializeField] private CricketBallActor trackedBall;
        [SerializeField] private Transform bowlerHand;      // release hand (right or left)
        [SerializeField] private Transform releasePoint;    // fallback release point
        [SerializeField] private Transform stumps;

        private CricketBallInteraction ballInteraction;
        private BowlingAnimationRequest pendingRequest;
        private bool requestPending;
        private bool releaseFired;
        private float runUpStartTime;
        private Vector3 runUpFromPosition;

        public BowlingStyleAnim Style => style;
        public bool BowlingInProgress => requestPending;

        protected override void Awake()
        {
            base.Awake();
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

        // ------------------------------------------------------------------ IBowlingAnimationSource

        public bool TryGetBowlingRequest(out BowlingAnimationRequest request)
        {
            request = pendingRequest;
            return requestPending;
        }

        /// <summary>Called by gameplay to start a synchronised run-up and delivery.</summary>
        public void RequestDelivery(BowlingStyleAnim bowlingStyle, Vector3 runUpStart,
            Vector3 runUpEnd, float duration, Vector3 releasePosition, float strikerStumpZ)
        {
            style = bowlingStyle;
            pendingRequest = new BowlingAnimationRequest
            {
                Style = bowlingStyle,
                RunUpStart = runUpStart,
                RunUpEnd = runUpEnd,
                Duration = duration,
                ReleasePosition = releasePosition,
                TargetStumpZ = strikerStumpZ
            };
            requestPending = true;
            releaseFired = false;
        }

        /// <summary>Cancel an in-progress delivery (e.g. no-ball abort).</summary>
        public void CancelDelivery()
        {
            requestPending = false;
            releaseFired = false;
            CrossFade(idleState, fade: 0.2f);
        }

        // ------------------------------------------------------------------ Public API

        /// <summary>Start the bowling animation sequence immediately.</summary>
        public void Bowl(BowlingStyleAnim bowlingStyle, Vector3 runUpStart, Vector3 runUpEnd,
            float duration = 1.4f)
        {
            // Striker's stump is the delivery target (+Z is the batter's end in this project).
            float stumpZ = 10.06f;
            RequestDelivery(bowlingStyle, runUpStart, runUpEnd, duration,
                releasePoint != null ? releasePoint.position : runUpEnd, stumpZ);
            ExecutePendingDelivery();
        }

        protected override void Update()
        {
            base.Update();
            if (!requestPending) return;

            // Translate the bowler along the run-up so the release happens at the crease
            // (actual player movement, not just in-place animation).
            if (IsInState(runUpState) && pendingRequest.Duration > 0.001f)
            {
                float t = Mathf.Clamp01((Time.time - runUpStartTime) / pendingRequest.Duration);
                transform.position = Vector3.Lerp(runUpFromPosition, pendingRequest.RunUpEnd, Mathf.SmoothStep(0f, 1f, t));
            }

            // Once the run-up is underway, wait for the animation to signal release.
            if (IsInState(deliveryState) || IsInState(followThroughState))
            {
                // Release is driven by AnimationEvent at the contact frame. If no event
                // arrives within a safe window, fall back to physics-based release.
                if (GetNormalizedTime(overlayLayer) > 0.9f && !releaseFired)
                    ForceRelease();
            }
        }

        private void ExecutePendingDelivery()
        {
            if (!requestPending) return;
            requestPending = false;
            releaseFired = false;
            runUpStartTime = Time.time;
            runUpFromPosition = transform.position;

            SetInteger("BowlingStyle", (int)pendingRequest.Style);
            SetTrigger("StartRunUp");

            // Run-up and delivery on the base layer; follow-through on overlay.
            CrossFade(runUpState, fade: 0.1f, layer: baseLayer);
            SetFloat("RunUpDuration", pendingRequest.Duration);
        }

        // ------------------------------------------------------------------ Animation event handling

        private void HandleAnimationEvent(AnimationEventPayload payload)
        {
            if (payload.Source != null && !ReferenceEquals(payload.Source.transform.root, transform.root))
                return;

            if (payload.Kind == AnimationEventKind.BallRelease)
            {
                FireRelease(payload);
            }
            else if (payload.Kind == AnimationEventKind.AnimationEnd &&
                     (IsInState(followThroughState) || IsInState(deliveryState)))
            {
                ReturnToMark();
            }
        }

        private void FireRelease(AnimationEventPayload payload)
        {
            if (releaseFired) return;
            releaseFired = true;

            Vector3 releasePos = payload.WorldPosition != Vector3.zero
                ? payload.WorldPosition
                : (bowlerHand != null ? bowlerHand.position : (releasePoint != null ? releasePoint.position : transform.position));

            // Solve the delivery velocity from the release position to the striker's stumps.
            Vector3 velocity = SolveReleaseVelocity(releasePos, pendingRequest.TargetStumpZ,
                pendingRequest.Style, defaultSpeed: 24f);

            ballInteraction?.ReleaseBall(releasePos, velocity);

            AnimationEventBus.Fire(gameObject, AnimationEventKind.BallRelease,
                trackedBall?.transform, releasePos, velocity, payload.NormalizedTime,
                payload.AnimatorTime, new { style = pendingRequest.Style });

            // Transition into follow-through.
            CrossFade(followThroughState, fade: 0.08f, layer: overlayLayer);
        }

        private void ForceRelease()
        {
            if (releaseFired) return;
            releaseFired = true;
            Vector3 handPos = bowlerHand != null ? bowlerHand.position :
                (releasePoint != null ? releasePoint.position : transform.position + Vector3.up * 1.8f);
            Vector3 velocity = SolveReleaseVelocity(handPos, pendingRequest.TargetStumpZ,
                pendingRequest.Style, defaultSpeed: 24f);
            ballInteraction?.ReleaseBall(handPos, velocity);
            CrossFade(followThroughState, fade: 0.08f, layer: overlayLayer);
        }

        private void ReturnToMark()
        {
            requestPending = false;
            releaseFired = false;
            CrossFade(returnState, fade: 0.2f, layer: baseLayer);
            SetTrigger("ReturnToMark");
            // After the return completes, the match controller sends the bowler back to idle.
        }

        /// <summary>Call when the bowler is back at the mark and ready for the next over/ball.</summary>
        public void ReturnToIdle()
        {
            CrossFade(idleState, fade: 0.2f, layer: baseLayer);
        }

        // ------------------------------------------------------------------ Velocity solving

        private static Vector3 SolveReleaseVelocity(Vector3 releasePosition, float targetStumpZ,
            BowlingStyleAnim style, float defaultSpeed)
        {
            Vector3 target = new Vector3(0f, 1.0f, targetStumpZ);
            Vector3 direction = (target - releasePosition).normalized;
            float speed = defaultSpeed * StyleSpeedMultiplier(style);
            return direction * speed;
        }

        private static float StyleSpeedMultiplier(BowlingStyleAnim style)
        {
            return style switch
            {
                BowlingStyleAnim.RightArmFast or BowlingStyleAnim.LeftArmFast => 1.05f,
                BowlingStyleAnim.Yorker or BowlingStyleAnim.Bouncer => 1.1f,
                BowlingStyleAnim.SlowerBall => 0.75f,
                BowlingStyleAnim.OffSpin or BowlingStyleAnim.LegSpin or BowlingStyleAnim.Googly or
                BowlingStyleAnim.Doosra or BowlingStyleAnim.TopSpinner or BowlingStyleAnim.ArmBall or
                BowlingStyleAnim.Flighted => 0.85f,
                _ => 1f
            };
        }
    }
}
