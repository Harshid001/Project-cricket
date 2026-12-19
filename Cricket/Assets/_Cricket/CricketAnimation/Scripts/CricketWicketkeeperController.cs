using UnityEngine;

namespace CricketGame.Animation
{
    /// <summary>
    /// Drives wicketkeeper animation states: crouch, ready, lateral movement,
    /// diving left/right, catches behind the stumps, gathering and stumping.
    /// Stumping synchronises bails removal with the ball and wicket transforms
    /// via AnimationEvents.
    /// </summary>
    [RequireComponent(typeof(CricketIKController))]
    [RequireComponent(typeof(CricketBallInteraction))]
    public sealed class CricketWicketkeeperController : CricketPlayerAnimationController
    {
        [Header("State names (must match the wicketkeeper Animator Controller)")]
        [SerializeField] private string crouchState = "KeeperCrouch";
        [SerializeField] private string deepCrouchState = "KeeperDeepCrouch";
        [SerializeField] private string readyState = "KeeperReady";
        [SerializeField] private string moveLeftState = "KeeperMoveLeft";
        [SerializeField] private string moveRightState = "KeeperMoveRight";
        [SerializeField] private string diveLeftState = "KeeperDiveLeft";
        [SerializeField] private string diveRightState = "KeeperDiveRight";
        [SerializeField] private string diveForwardState = "KeeperDiveForward";
        [SerializeField] private string catchState = "KeeperCatch";
        [SerializeField] private string stumpState = "KeeperStump";
        [SerializeField] private string standUpState = "KeeperStandUp";

        [Header("References")]
        [SerializeField] private CricketBallActor trackedBall;
        [SerializeField] private Transform leftGlove;
        [SerializeField] private Transform rightGlove;
        [SerializeField] private Transform stumps;
        [SerializeField] private Transform bails;

        private CricketIKController ik;
        private CricketBallInteraction ballInteraction;
        private bool stumpingInProgress;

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

        // ------------------------------------------------------------------ Public API

        public void SetCrouch(bool deep)
        {
            SetBool("DeepCrouch", deep);
            CrossFade(deep ? deepCrouchState : crouchState, fade: 0.1f);
        }

        public void SetReady() => CrossFade(readyState, fade: 0.1f);

        public void MoveLateral(float direction) // -1 left, +1 right
        {
            SetFloat("KeeperDirection", direction);
            CrossFade(direction < 0f ? moveLeftState : moveRightState, fade: 0.05f);
        }

        public void StopMoving()
        {
            SetFloat("KeeperDirection", 0f);
            CrossFade(readyState, fade: 0.1f);
        }

        /// <summary>Dive to collect a ball.</summary>
        public void Dive(bool toLeft)
        {
            CrossFade(toLeft ? diveLeftState : diveRightState, fade: 0.05f);
            SetTrigger("Dive");
        }

        public void DiveForward()
        {
            CrossFade(diveForwardState, fade: 0.05f);
            SetTrigger("DiveForward");
        }

        /// <summary>Attempt a catch behind the stumps; gloves track the ball.</summary>
        public void CatchBehind()
        {
            CrossFade(catchState, fade: 0.08f);
            SetTrigger("Catch");
        }

        /// <summary>Attempt a stumping: remove bails in sync with the ball arriving at the stumps.</summary>
        public void Stump(Vector3 ballAtStumpsPosition)
        {
            if (stumpingInProgress) return;
            stumpingInProgress = true;
            SetBool("Stumping", true);
            CrossFade(stumpState, fade: 0.05f);
            SetTrigger("Stump");
            // Tell the ball interaction / animation event system where stumping occurs.
            AnimationEventBus.Fire(gameObject, AnimationEventKind.BallContact,
                stumps, ballAtStumpsPosition, Vector3.zero, 0f, 0f,
                new { action = "stump", stumps = stumps, bails = bails });
        }

        public void StandUp()
        {
            stumpingInProgress = false;
            SetBool("Stumping", false);
            CrossFade(standUpState, fade: 0.1f);
            SetTrigger("StandUp");
        }

        public void Appeal() => SetTrigger("Appeal");
        public void CelebrateDismissal() => SetTrigger("Celebrate");

        // ------------------------------------------------------------------ Animation event handling

        private void HandleAnimationEvent(AnimationEventPayload payload)
        {
            if (payload.Source != null && !ReferenceEquals(payload.Source.transform.root, transform.root))
                return;

            switch (payload.Kind)
            {
                case AnimationEventKind.BallContact:
                    OnBallCollected(payload);
                    break;
                case AnimationEventKind.BailsFall:
                    OnBailsFall(payload);
                    break;
            }
        }

        private void OnBallCollected(AnimationEventPayload payload)
        {
            if (trackedBall == null) return;
            // Glove IK tracks the ball at contact.
            if (ik != null)
            {
                ik.UseLeftHandTarget = true;
                ik.LeftHandTarget = payload.WorldPosition != Vector3.zero
                    ? payload.WorldPosition
                    : trackedBall.transform.position;
                ik.UseRightHandTarget = true;
                ik.RightHandTarget = payload.WorldPosition != Vector3.zero
                    ? payload.WorldPosition
                    : trackedBall.transform.position;
            }

            ballInteraction?.HoldBall(trackedBall, leftGlove != null ? leftGlove : rightGlove);

            AnimationEventBus.Fire(gameObject, AnimationEventKind.CatchSecured,
                trackedBall.transform, payload.WorldPosition, Vector3.zero,
                payload.NormalizedTime, payload.AnimatorTime, new { action = "keeper_collect" });
        }

        private void OnBailsFall(AnimationEventPayload payload)
        {
            // Animate / remove bails at the stumps.
            if (bails != null)
            {
                // Let the keeper animator / a bail physics component handle the visuals.
                bails.gameObject.SetActive(false);
                AnimationEventBus.Fire(gameObject, AnimationEventKind.StumpsHit,
                    stumps, payload.WorldPosition, Vector3.zero,
                    payload.NormalizedTime, payload.AnimatorTime, new { action = "bails_removed" });
            }
            StandUp();
        }
    }
}
