using CricketGame.Core;
using CricketGame.Gameplay.Batting;
using UnityEngine;

namespace CricketGame.Animation
{
    /// <summary>
    /// Drives batting animation states: stances, shots, guard-taking, taps and reactions.
    /// Listens for shot requests and plays the matching right- or left-handed clip,
    /// cross-fading back to the batting stance on completion. Bat impact is signalled
    /// through an AnimationEvent at the contact frame so gameplay (bat/ball physics)
    /// stays synchronised without arbitrary delays.
    /// </summary>
    [RequireComponent(typeof(CricketIKController))]
    [RequireComponent(typeof(CricketBatIK))]
    [RequireComponent(typeof(CricketBallInteraction))]
    public sealed class CricketBattingAnimationController : CricketPlayerAnimationController,
        IBattingAnimationSource
    {
        [Header("State names (must match the batting Animator Controller)")]
        [SerializeField] private string stanceState = "BattingStance";
        [SerializeField] private string idleState = "BattingIdle";
        [SerializeField] private int shotLayer = 1;

        [Header("Handedness")]
        public BattingHand handedness = BattingHand.Right;

        [Header("References")]
        public CricketBallActor trackedBall;
        public Transform bat;
        [SerializeField] private Transform stumps;

        private CricketIKController ik;
        private CricketBatIK batIk;
        private CricketBallInteraction ballInteraction;
        private ShotAnimationRequest pendingShot;
        private bool shotPending;

        public BattingHand Handedness => handedness;
        public bool ShotInProgress => shotPending;

        protected override void Awake()
        {
            base.Awake();
            ik = GetComponent<CricketIKController>();
            batIk = GetComponent<CricketBatIK>();
            ballInteraction = GetComponent<CricketBallInteraction>();
            if (batIk != null && bat != null) batIk.bat = bat;
            if (ballInteraction != null)
            {
                ballInteraction.ball = trackedBall;
                ballInteraction.batTransform = bat;
            }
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

        // ------------------------------------------------------------------ IBattingAnimationSource

        public bool TryGetShotRequest(out ShotAnimationRequest request)
        {
            request = pendingShot;
            return shotPending;
        }

        /// <summary>Called by gameplay (BattingController) when the player commits to a shot.</summary>
        public void RequestShot(BattingShotAnim shot, BattingHand hand, float aimOffsetX,
            ShotPowerMode powerMode, Vector3 ballPosition, Vector3 ballVelocity, float timeToContact)
        {
            pendingShot = new ShotAnimationRequest
            {
                Shot = shot,
                Hand = hand,
                AimOffsetX = aimOffsetX,
                PowerMode = powerMode,
                BallPosition = ballPosition,
                BallVelocity = ballVelocity,
                TimeToContact = timeToContact
            };
            shotPending = true;
        }

        /// <summary>Clear a pending shot (e.g. the batter leaves the ball).</summary>
        public void ClearShot() => shotPending = false;

        // ------------------------------------------------------------------ Public API

        /// <summary>Play a batting stance (or return to the neutral stance).</summary>
        public void PlayStance(BattingStanceAnim stance = BattingStanceAnim.Normal)
        {
            shotPending = false;
            CrossFade(stanceState);
            SetInteger("Stance", (int)stance);
            SetTrigger("EnterStance");
        }

        /// <summary>Play a shot immediately. Used by the demo panel and AI.</summary>
        public void PlayShot(BattingShotAnim shot, BattingHand hand)
        {
            pendingShot = new ShotAnimationRequest { Shot = shot, Hand = hand };
            shotPending = true;
            ExecutePendingShot();
        }

        protected override void Update()
        {
            base.Update();
            if (!shotPending) return;

            // Gameplay supplies the request via IBattingAnimationSource; otherwise use the
            // pending request from PlayShot.
            var request = pendingShot;
            if (!TryGetShotRequest(out _)) request = pendingShot;

            ExecutePendingShot();
        }

        private void ExecutePendingShot()
        {
            if (!shotPending) return;
            shotPending = false;

            string stateName = StateNameForShot(pendingShot.Shot, pendingShot.Hand);
            if (string.IsNullOrEmpty(stateName))
            {
                Debug.LogWarning($"[CricketBatting] No animation state for shot {pendingShot.Shot} " +
                    $"(hand {pendingShot.Hand}); falling back to stance.", this);
                PlayStance();
                return;
            }

            // Aim / power influence a blend parameter the Animator uses to aim the shot.
            SetFloat("ShotAim", pendingShot.AimOffsetX);
            SetFloat("ShotPower", (float)pendingShot.PowerMode * 0.5f);
            SetInteger("ShotStyle", (int)pendingShot.Shot);
            SetTrigger("PlayShot");

            // Cross-fade into the shot on the overlay layer so lower-body stance is preserved.
            CrossFade(stateName, 0f, shotLayer);
        }

        // ------------------------------------------------------------------ Animation event handling

        private void HandleAnimationEvent(AnimationEventPayload payload)
        {
            if (payload.Source != null && !ReferenceEquals(payload.Source.transform.root, transform.root))
                return;

            switch (payload.Kind)
            {
                case AnimationEventKind.BatImpact:
                    OnBatImpact(payload);
                    break;
                case AnimationEventKind.AnimationEnd:
                    if (payload.WorldPosition == Vector3.zero) // generic end marker
                        ReturnToStance();
                    break;
            }
        }

        private void OnBatImpact(AnimationEventPayload payload)
        {
            // Confirm physical contact between the bat and ball at the impact frame.
            Vector3 contactPoint = Vector3.zero;
            bool contactMade = ballInteraction != null &&
                ballInteraction.TestBatContact(out contactPoint);

            if (contactMade && trackedBall != null)
            {
                Rigidbody body = trackedBall.GetComponent<Rigidbody>();
                Vector3 exitVelocity = body != null ? body.linearVelocity : Vector3.zero;
                AnimationEventBus.Fire(gameObject, AnimationEventKind.BatContact,
                    trackedBall.transform, contactPoint, exitVelocity,
                    payload.NormalizedTime, payload.AnimatorTime,
                    new { shot = pendingShot.Shot, contactPoint });
            }
            else
            {
                // Missed / beaten: still mark contact resolved so the swing ends cleanly.
                AnimationEventBus.Fire(gameObject, AnimationEventKind.BatContact,
                    trackedBall?.transform, payload.WorldPosition, Vector3.zero,
                    payload.NormalizedTime, payload.AnimatorTime,
                    new { shot = pendingShot.Shot, missed = true });
            }

            shotPending = false;
        }

        private void ReturnToStance()
        {
            if (shotPending) return;
            CrossFade(stanceState, fade: config != null ? config.defaultCrossFade : 0.15f, layer: baseLayer);
            SetTrigger("ReturnToStance");
        }

        // ------------------------------------------------------------------ State naming

        private static string StateNameForShot(BattingShotAnim shot, BattingHand hand)
        {
            string suffix = hand == BattingHand.Left ? "_L" : "_R";
            return shot switch
            {
                BattingShotAnim.DefensiveForward => "DefensiveForward" + suffix,
                BattingShotAnim.DefensiveBackFoot => "DefensiveBackFoot" + suffix,
                BattingShotAnim.StraightDriveFront => "StraightDriveFront" + suffix,
                BattingShotAnim.StraightDriveBack => "StraightDriveBack" + suffix,
                BattingShotAnim.CoverDrive => "CoverDrive" + suffix,
                BattingShotAnim.ExtraCoverDrive => "ExtraCoverDrive" + suffix,
                BattingShotAnim.OffDrive => "OffDrive" + suffix,
                BattingShotAnim.OnDrive => "OnDrive" + suffix,
                BattingShotAnim.Flick => "Flick" + suffix,
                BattingShotAnim.LegGlance => "LegGlance" + suffix,
                BattingShotAnim.SquareCut => "SquareCut" + suffix,
                BattingShotAnim.LateCut => "LateCut" + suffix,
                BattingShotAnim.Uppercut => "Uppercut" + suffix,
                BattingShotAnim.Pull => "Pull" + suffix,
                BattingShotAnim.Hook => "Hook" + suffix,
                BattingShotAnim.Sweep => "Sweep" + suffix,
                BattingShotAnim.ReverseSweep => "ReverseSweep" + suffix,
                BattingShotAnim.PaddleSweep => "PaddleSweep" + suffix,
                BattingShotAnim.SwitchHit => "SwitchHit" + suffix,
                BattingShotAnim.Scoop => "Scoop" + suffix,
                BattingShotAnim.Ramp => "Ramp" + suffix,
                BattingShotAnim.LeaveBall => "LeaveBall" + suffix,
                BattingShotAnim.Beaten => "Beaten" + suffix,
                BattingShotAnim.Edged => "Edged" + suffix,
                BattingShotAnim.Mistimed => "Mistimed" + suffix,
                BattingShotAnim.BigSix => "BigSix" + suffix,
                BattingShotAnim.RunningPush => "RunningPush" + suffix,
                BattingShotAnim.BatTap => "BatTap" + suffix,
                BattingShotAnim.Guard => "Guard" + suffix,
                _ => null
            };
        }
    }
}
