using System.Collections.Generic;
using UnityEngine;
using CricketGame.Gameplay.Batting;
using CricketGame.Gameplay.Bowling;

namespace CricketGame.Gameplay.Animation
{
    public enum PlayerRole
    {
        Batter,
        Bowler,
        Fielder,
        Wicketkeeper,
        Umpire
    }

    public enum BattingStance
    {
        Normal = 0,
        Aggressive = 1,
        Defensive = 2,
        Open = 3,
        Closed = 4,
        HighBacklift = 5,
        LowBacklift = 6,
        ReadyPos = 7,
        NervousIdle = 8
    }

    public enum ShotType
    {
        Defence = 0,
        StraightDrive = 1,
        CoverDrive = 2,
        Pull = 3,
        Hook = 4,
        Cut = 5,
        LoftedDrive = 6,
        Sweep = 7,
        LateDefence = 8
    }

    [RequireComponent(typeof(Animator))]
    public sealed class CricketAnimationAdapter : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private CricketProceduralPlayer proceduralPlayer;

        [Header("Role Configuration")]
        [SerializeField] private PlayerRole currentRole = PlayerRole.Batter;
        [SerializeField] private bool isLeftHanded = false;

        [Header("Batting Parameters")]
        [SerializeField] private BattingStance currentStance = BattingStance.Normal;
        [SerializeField] private ShotType pendingShot = ShotType.Defence;

        [Header("Bowling Parameters")]
        [SerializeField] private int bowlingStyle = 0;
        [SerializeField] private float runUpDuration = 1.4f;

        [Header("Movement Parameters")]
        [SerializeField] private float moveSpeed = 0f;
        [SerializeField] private bool isSprinting = false;
        [SerializeField] private float moveX = 0f;
        [SerializeField] private float moveZ = 0f;

        [Header("Fielding Parameters")]
        [SerializeField] private bool isCrouching = false;
        [SerializeField] private bool isDiving = false;
        [SerializeField] private float catchHeight = 0f;

        [Header("Wicketkeeping Parameters")]
        [SerializeField] private bool isDeepCrouch = false;
        [SerializeField] private float keeperDirection = 0f;
        [SerializeField] private bool isStumping = false;

        [Header("General")]
        [SerializeField] private bool isReady = false;

        private Animator animator;
        private int speedParam;
        private int handednessParam;
        private int stanceIndexParam;
        private int isReadyParam;
        private int shotTriggerParam;
        private int shotStyleParam;
        private int shotAimParam;
        private int shotPowerParam;
        private int enterStanceTrigger;
        private int playShotTrigger;
        private int returnToStanceTrigger;
        private int batTapTrigger;
        private int guardTrigger;

        private int bowlingStyleParam;
        private int runUpDurationParam;
        private int startRunUpTrigger;
        private int returnToMarkTrigger;
        private int returnToIdleTrigger;

        private int runSpeedParam;
        private int throwSpeedParam;
        private int throwTrigger;
        private int catchTrigger;
        private int diveTrigger;

        private int deepCrouchParam;
        private int stumpingParam;
        private int keeperDirectionParam;
        private int diveTriggerKeeper;
        private int catchTriggerKeeper;
        private int stumpTrigger;
        private int standUpTrigger;

        private int celebrationTypeParam;
        private int groupIndexParam;
        private int celebrateTrigger;

        private int signalTypeParam;
        private int signalTrigger;

        private bool wasReady;

        // Names of parameters the attached AnimatorController actually defines.
        // Guards every Set* call below: writing an undefined parameter throws
        // "Parameter 'Hash X' does not exist." every frame it is used.
        private readonly HashSet<int> validParams = new HashSet<int>();
        private bool controllerParamsCached;
        private RuntimeAnimatorController cachedForController;

        private bool HasParam(int hash) => validParams.Contains(hash);

        private void Awake()
        {
            animator = GetComponent<Animator>();
            CacheParameterHashes();
            CacheControllerParameters();

            if (proceduralPlayer == null)
                proceduralPlayer = GetComponent<CricketProceduralPlayer>();
        }

        // Records the parameter hashes defined on the animator's controller.
        // Animator.parameters is only populated after the animator initializes,
        // so this retries lazily from LateUpdate until it succeeds once.
        private void CacheControllerParameters()
        {
            if (controllerParamsCached && animator != null &&
                ReferenceEquals(cachedForController, animator.runtimeAnimatorController))
                return;
            if (animator == null) return;

            var pars = animator.parameters;
            if (pars == null || pars.Length == 0) return;

            validParams.Clear();
            foreach (var p in pars)
                validParams.Add(Animator.StringToHash(p.name));
            cachedForController = animator.runtimeAnimatorController;
            controllerParamsCached = true;
        }

        private void CacheParameterHashes()
        {
            speedParam = Animator.StringToHash("Speed");
            handednessParam = Animator.StringToHash("Handedness");
            stanceIndexParam = Animator.StringToHash("StanceIndex");
            isReadyParam = Animator.StringToHash("IsReady");
            shotTriggerParam = Animator.StringToHash("ShotTrigger");
            shotStyleParam = Animator.StringToHash("ShotStyle");
            shotAimParam = Animator.StringToHash("ShotAim");
            shotPowerParam = Animator.StringToHash("ShotPower");
            enterStanceTrigger = Animator.StringToHash("EnterStance");
            playShotTrigger = Animator.StringToHash("PlayShot");
            returnToStanceTrigger = Animator.StringToHash("ReturnToStance");
            batTapTrigger = Animator.StringToHash("BatTap");
            guardTrigger = Animator.StringToHash("Guard");

            bowlingStyleParam = Animator.StringToHash("BowlingStyle");
            runUpDurationParam = Animator.StringToHash("RunUpDuration");
            startRunUpTrigger = Animator.StringToHash("StartRunUp");
            returnToMarkTrigger = Animator.StringToHash("ReturnToMark");
            returnToIdleTrigger = Animator.StringToHash("ReturnToIdle");

            runSpeedParam = Animator.StringToHash("RunSpeed");
            throwSpeedParam = Animator.StringToHash("ThrowSpeed");
            throwTrigger = Animator.StringToHash("Throw");
            catchTrigger = Animator.StringToHash("Catch");
            diveTrigger = Animator.StringToHash("Dive");

            deepCrouchParam = Animator.StringToHash("DeepCrouch");
            stumpingParam = Animator.StringToHash("Stumping");
            keeperDirectionParam = Animator.StringToHash("KeeperDirection");
            diveTriggerKeeper = Animator.StringToHash("Dive");
            catchTriggerKeeper = Animator.StringToHash("Catch");
            stumpTrigger = Animator.StringToHash("Stump");
            standUpTrigger = Animator.StringToHash("StandUp");

            celebrationTypeParam = Animator.StringToHash("CelebrationType");
            groupIndexParam = Animator.StringToHash("GroupIndex");
            celebrateTrigger = Animator.StringToHash("Celebrate");

            signalTypeParam = Animator.StringToHash("SignalType");
            signalTrigger = Animator.StringToHash("Signal");
        }

        private void LateUpdate()
        {
            if (animator == null || !animator.isInitialized) return;

            if (!controllerParamsCached)
                CacheControllerParameters();

            UpdateCommonParameters();
            
            switch (currentRole)
            {
                case PlayerRole.Batter:
                    UpdateBattingParameters();
                    break;
                case PlayerRole.Bowler:
                    UpdateBowlingParameters();
                    break;
                case PlayerRole.Fielder:
                    UpdateFieldingParameters();
                    break;
                case PlayerRole.Wicketkeeper:
                    UpdateWicketkeepingParameters();
                    break;
                case PlayerRole.Umpire:
                    UpdateUmpireParameters();
                    break;
            }
        }

        private void UpdateCommonParameters()
        {
            if (HasParam(speedParam))
                animator.SetFloat(speedParam, moveSpeed);
            if (HasParam(handednessParam))
                animator.SetFloat(handednessParam, isLeftHanded ? 1f : 0f);

            if (isReady != wasReady)
            {
                if (HasParam(isReadyParam))
                    animator.SetBool(isReadyParam, isReady);
                wasReady = isReady;
                if (isReady && HasParam(enterStanceTrigger))
                    animator.SetTrigger(enterStanceTrigger);
            }
        }

        private void UpdateBattingParameters()
        {
            if (HasParam(stanceIndexParam))
                animator.SetInteger(stanceIndexParam, (int)currentStance);

            if (proceduralPlayer != null && proceduralPlayer.IsBatter)
            {
                var battingController = FindObjectOfType<BattingController>();
                if (battingController != null && battingController.SwingActive)
                {
                    if (HasParam(shotStyleParam))
                        animator.SetInteger(shotStyleParam, StyleIndexFor(pendingShot));
                    if (HasParam(shotAimParam))
                        animator.SetFloat(shotAimParam, 0f);
                    if (HasParam(shotPowerParam))
                        animator.SetFloat(shotPowerParam, 1f);
                    if (HasParam(playShotTrigger))
                        animator.SetTrigger(playShotTrigger);
                }
            }
        }

        private void UpdateBowlingParameters()
        {
            if (HasParam(bowlingStyleParam))
                animator.SetInteger(bowlingStyleParam, bowlingStyle);
            if (HasParam(runUpDurationParam))
                animator.SetFloat(runUpDurationParam, runUpDuration);
        }

        private void UpdateFieldingParameters()
        {
            if (HasParam(runSpeedParam))
                animator.SetFloat(runSpeedParam, moveSpeed);
            if (HasParam(throwSpeedParam))
                animator.SetFloat(throwSpeedParam, moveSpeed);
        }

        private void UpdateWicketkeepingParameters()
        {
            if (HasParam(deepCrouchParam))
                animator.SetBool(deepCrouchParam, isDeepCrouch);
            if (HasParam(stumpingParam))
                animator.SetBool(stumpingParam, isStumping);
            if (HasParam(keeperDirectionParam))
                animator.SetFloat(keeperDirectionParam, keeperDirection);
        }

        private void UpdateUmpireParameters()
        {
        }

        public void SetRole(PlayerRole role)
        {
            currentRole = role;
        }

        public void SetHandedness(bool leftHanded)
        {
            isLeftHanded = leftHanded;
        }

        public void SetStance(BattingStance stance)
        {
            currentStance = stance;
        }

        public void SetPendingShot(ShotType shot)
        {
            pendingShot = shot;
        }

        public void SetBowlingStyle(int style, float duration)
        {
            bowlingStyle = style;
            runUpDuration = duration;
        }

        public void SetMovement(float speed, float x, float z, bool sprinting)
        {
            moveSpeed = speed;
            moveX = x;
            moveZ = z;
            isSprinting = sprinting;
        }

        public void SetReady(bool ready)
        {
            isReady = ready;
        }

        public void TriggerBowl()
        {
            if (animator != null && HasParam(startRunUpTrigger))
                animator.SetTrigger(startRunUpTrigger);
        }

        public void TriggerReturnToMark()
        {
            if (animator != null && HasParam(returnToMarkTrigger))
                animator.SetTrigger(returnToMarkTrigger);
        }

        public void TriggerReturnToIdle()
        {
            if (animator != null && HasParam(returnToIdleTrigger))
                animator.SetTrigger(returnToIdleTrigger);
        }

        public void TriggerThrow(float speed)
        {
            if (animator != null && HasParam(throwTrigger))
            {
                if (HasParam(throwSpeedParam))
                    animator.SetFloat(throwSpeedParam, speed);
                animator.SetTrigger(throwTrigger);
            }
        }

        public void TriggerCatch(float height)
        {
            if (animator != null && HasParam(catchTrigger))
            {
                catchHeight = height;
                animator.SetTrigger(catchTrigger);
            }
        }

        public void TriggerDive(Vector2 direction)
        {
            if (animator != null && HasParam(diveTrigger))
            {
                moveX = direction.x;
                moveZ = direction.y;
                animator.SetTrigger(diveTrigger);
            }
        }

        public void TriggerKeeperDive(float direction)
        {
            if (animator != null && HasParam(diveTriggerKeeper))
            {
                keeperDirection = direction;
                animator.SetTrigger(diveTriggerKeeper);
            }
        }

        public void TriggerKeeperCatch()
        {
            if (animator != null && HasParam(catchTriggerKeeper))
                animator.SetTrigger(catchTriggerKeeper);
        }

        public void TriggerStump()
        {
            if (animator != null && HasParam(stumpTrigger))
                animator.SetTrigger(stumpTrigger);
        }

        public void TriggerStandUp()
        {
            if (animator != null && HasParam(standUpTrigger))
                animator.SetTrigger(standUpTrigger);
        }

        public void TriggerCelebration(int type, int groupIndex = 0)
        {
            if (animator != null && HasParam(celebrateTrigger))
            {
                if (HasParam(celebrationTypeParam))
                    animator.SetInteger(celebrationTypeParam, type);
                if (HasParam(groupIndexParam))
                    animator.SetInteger(groupIndexParam, groupIndex);
                animator.SetTrigger(celebrateTrigger);
            }
        }

        public void TriggerUmpireSignal(int signalType)
        {
            if (animator != null && HasParam(signalTrigger))
            {
                if (HasParam(signalTypeParam))
                    animator.SetInteger(signalTypeParam, signalType);
                animator.SetTrigger(signalTrigger);
            }
        }

        public void TriggerBatTap()
        {
            if (animator != null && HasParam(batTapTrigger))
                animator.SetTrigger(batTapTrigger);
        }

        public void TriggerGuard()
        {
            if (animator != null && HasParam(guardTrigger))
                animator.SetTrigger(guardTrigger);
        }

        public void TriggerReturnToStance()
        {
            if (animator != null && HasParam(returnToStanceTrigger))
                animator.SetTrigger(returnToStanceTrigger);
        }

        private static int StyleIndexFor(ShotType shot)
        {
            return shot switch
            {
                ShotType.Defence => 0,
                ShotType.StraightDrive => 1,
                ShotType.CoverDrive => 2,
                ShotType.Pull => 3,
                ShotType.Hook => 4,
                ShotType.Cut => 5,
                ShotType.LoftedDrive => 6,
                ShotType.Sweep => 7,
                ShotType.LateDefence => 8,
                _ => 0,
            };
        }

        public bool IsPlayingShot => animator != null && animator.GetCurrentAnimatorStateInfo(0).IsTag("Shot");
        public bool IsInRunUp => animator != null && animator.GetCurrentAnimatorStateInfo(0).IsTag("RunUp");
        public float NormalizedTime => animator != null ? animator.GetCurrentAnimatorStateInfo(0).normalizedTime : 0f;
    }
}