using UnityEngine;
using CricketGame.Gameplay.Batting;
using CricketGame.Gameplay.Fielding;

namespace CricketGame.Gameplay.Animation
{
    /// <summary>
    /// Bridges gameplay controllers to <see cref="CricketAnimationAdapter"/>s. Batter shot input
    /// is polled here; bowler and fielder animation events are pushed in via the On* methods by
    /// the match coordinator (BowlingController exposes no delivery state to poll).
    /// </summary>
    public sealed class CricketAnimationIntegrator : MonoBehaviour
    {
        [Header("Player References")]
        [SerializeField] private CricketAnimationAdapter batterAdapter;
        [SerializeField] private CricketAnimationAdapter bowlerAdapter;
        [SerializeField] private CricketAnimationAdapter nonStrikerAdapter;
        [SerializeField] private CricketAnimationAdapter[] fielderAdapters;

        [Header("Gameplay Controllers")]
        [SerializeField] private BattingController battingController;
        [SerializeField] private FieldingManager fieldingManager;

        [Header("Ball Reference")]
        [SerializeField] private Transform ballTransform;

        private bool initialized;
        private FielderState[] lastFielderStates = new FielderState[0];

        private void Awake()
        {
            InitializeAdapters();
        }

        private void InitializeAdapters()
        {
            if (batterAdapter != null)
            {
                batterAdapter.SetRole(PlayerRole.Batter);
                batterAdapter.SetReady(true);
            }

            if (bowlerAdapter != null)
            {
                bowlerAdapter.SetRole(PlayerRole.Bowler);
                bowlerAdapter.SetReady(true);
            }

            if (nonStrikerAdapter != null)
            {
                nonStrikerAdapter.SetRole(PlayerRole.Batter);
                nonStrikerAdapter.SetReady(true);
            }

            if (fielderAdapters != null)
            {
                foreach (var adapter in fielderAdapters)
                {
                    if (adapter != null)
                    {
                        adapter.SetRole(PlayerRole.Fielder);
                        adapter.SetReady(true);
                    }
                }
            }

            initialized = true;
        }

        /// <summary>
        /// Runtime fallback for fielders/keeper spawned after Awake by FieldingManager: pairs each
        /// fielder with its adapter (searching the whole hierarchy, since the adapter sits on the
        /// imported model's Animator object) and assigns the keeper the Wicketkeeper role. Idempotent.
        /// </summary>
        public void RefreshFielderAdapters()
        {
            if (fieldingManager == null) return;

            var fielders = fieldingManager.Fielders;
            int count = fielders != null ? fielders.Count : 0;

            var discovered = new System.Collections.Generic.List<CricketAnimationAdapter>();
            for (int i = 0; i < count; i++)
            {
                var fielder = fielders[i];
                if (fielder == null) { discovered.Add(null); continue; }

                var adapter = fielder.GetComponent<CricketAnimationAdapter>();
                if (adapter == null)
                    adapter = fielder.GetComponentInChildren<CricketAnimationAdapter>(true);
                if (adapter == null && fieldingManager.Keeper == fielder)
                    adapter = CricketAnimationRuntimeWiring.ConfigurePlayerAnimation(fielder.gameObject, PlayerRole.Wicketkeeper);
                if (adapter == null)
                    adapter = CricketAnimationRuntimeWiring.ConfigurePlayerAnimation(fielder.gameObject, PlayerRole.Fielder);

                if (adapter != null)
                    adapter.SetRole(fieldingManager.Keeper == fielder ? PlayerRole.Wicketkeeper : PlayerRole.Fielder);
                discovered.Add(adapter);
            }

            fielderAdapters = discovered.ToArray();
            if (lastFielderStates.Length != fielderAdapters.Length)
                lastFielderStates = new FielderState[fielderAdapters.Length];

            foreach (var adapter in fielderAdapters)
            {
                if (adapter != null) adapter.SetReady(true);
            }
        }

        private void LateUpdate()
        {
            if (!initialized) return;

            // Fielders/keeper are spawned by FieldingManager after this Awake — pick them up
            // lazily once they exist (no-op once populated).
            if ((fielderAdapters == null || fielderAdapters.Length == 0) && fieldingManager != null && fieldingManager.Fielders.Count > 0)
                RefreshFielderAdapters();

            UpdateBatterAnimation();
            UpdateFieldersAnimation();
        }

        private void UpdateBatterAnimation()
        {
            if (batterAdapter == null || battingController == null) return;

            var ball = ballTransform != null ? ballTransform.GetComponent<CricketBallActor>() : null;

            if (ball != null)
            {
                bool inWindow = battingController.IsBallInTriggerWindow();
                batterAdapter.SetMovement(inWindow ? 0.5f : 0f, 0f, 0f, false);

                if (inWindow && Input.GetKeyDown(KeyCode.Space))
                {
                    var shotType = DetermineShotType();
                    if (battingController.TryPlayShot(shotType, out var timing))
                    {
                        batterAdapter.SetPendingShot(ToAnimationShot(shotType));
                    }
                }
            }
        }

        private Batting.ShotType DetermineShotType()
        {
            if (Input.GetKey(KeyCode.W)) return Batting.ShotType.StraightDrive;
            if (Input.GetKey(KeyCode.A)) return Batting.ShotType.CoverDrive;
            if (Input.GetKey(KeyCode.D)) return Batting.ShotType.Pull;
            if (Input.GetKey(KeyCode.S)) return Batting.ShotType.Defence;
            if (Input.GetKey(KeyCode.Q)) return Batting.ShotType.Cut;
            if (Input.GetKey(KeyCode.E)) return Batting.ShotType.Hook;
            if (Input.GetKey(KeyCode.LeftShift)) return Batting.ShotType.LoftedDrive;
            if (Input.GetKey(KeyCode.LeftControl)) return Batting.ShotType.Sweep;
            return Batting.ShotType.Defence;
        }

        /// <summary>
        /// Maps <see cref="Batting.ShotType"/> onto <see cref="Animation.ShotType"/>. The two enums
        /// share member names but differ in ordering (Hook and Cut are swapped), so a naive cast
        /// would play the wrong shot.
        /// </summary>
        private static ShotType ToAnimationShot(Batting.ShotType shot)
        {
            switch (shot)
            {
                case Batting.ShotType.StraightDrive: return ShotType.StraightDrive;
                case Batting.ShotType.CoverDrive: return ShotType.CoverDrive;
                case Batting.ShotType.Pull: return ShotType.Pull;
                case Batting.ShotType.Cut: return ShotType.Cut;
                case Batting.ShotType.LoftedDrive: return ShotType.LoftedDrive;
                case Batting.ShotType.Hook: return ShotType.Hook;
                case Batting.ShotType.Sweep: return ShotType.Sweep;
                case Batting.ShotType.LateDefence: return ShotType.LateDefence;
                default: return ShotType.Defence;
            }
        }

        private void UpdateFieldersAnimation()
        {
            if (fieldingManager == null) return;

            var fielders = fieldingManager.Fielders;
            int count = fielders != null ? fielders.Count : 0;
            if (count == 0) return;

            if (fielderAdapters == null || fielderAdapters.Length == 0) return;
            if (lastFielderStates.Length != fielderAdapters.Length)
                lastFielderStates = new FielderState[fielderAdapters.Length];

            for (int i = 0; i < Mathf.Min(fielderAdapters.Length, count); i++)
            {
                var fielder = fielders[i];
                var adapter = fielderAdapters[i];
                if (fielder == null || adapter == null) continue;

                // Edge-triggered mapping from the fielder state machine onto adapter triggers.
                FielderState state = fielder.State;
                bool changed = state != lastFielderStates[i];
                lastFielderStates[i] = state;

                switch (state)
                {
                    case FielderState.Intercept:
                    case FielderState.BoundarySave:
                        adapter.SetMovement(fielder.runSpeed, 0f, 0f, false);
                        break;
                    case FielderState.WalkIn:
                        adapter.SetMovement(fielder.walkSpeed, 0f, 0f, false);
                        break;
                    default:
                        adapter.SetMovement(0f, 0f, 0f, false);
                        break;
                }

                if (changed)
                {
                    if (state == FielderState.CatchAttempt)
                        adapter.TriggerCatch(0.5f);
                    else if (state == FielderState.PickupAndThrow)
                        adapter.TriggerThrow(fielder.throwSpeed);
                }
            }
        }

        /// <summary>
        /// Runtime wiring entry point (used by CricketStadiumMatchController when it ensures the
        /// animation system in play mode). Re-runs InitializeAdapters so roles are applied to the
        /// freshly assigned adapters.
        /// </summary>
        public void SetPlayerAdapters(CricketAnimationAdapter batter, CricketAnimationAdapter bowler, CricketAnimationAdapter nonStriker)
        {
            batterAdapter = batter;
            bowlerAdapter = bowler;
            nonStrikerAdapter = nonStriker;
            InitializeAdapters();
        }

        /// <summary>Runtime wiring entry point for the gameplay controller references.</summary>
        public void SetGameplayReferences(BattingController batting, FieldingManager fielding)
        {
            battingController = batting;
            fieldingManager = fielding;
        }

        public void SetBatterHandedness(bool leftHanded)        {
            if (batterAdapter != null)
                batterAdapter.SetHandedness(leftHanded);
            if (nonStrikerAdapter != null)
                nonStrikerAdapter.SetHandedness(leftHanded);
        }

        public void SetBatterStance(BattingStance stance)
        {
            if (batterAdapter != null)
                batterAdapter.SetStance(stance);
        }

        public void OnBatterShotPlayed(Animation.ShotType shot)
        {
            if (batterAdapter != null)
                batterAdapter.SetPendingShot(shot);
        }

        public void OnBowlerRunUpStart(int style, float duration)
        {
            if (bowlerAdapter != null)
                bowlerAdapter.SetBowlingStyle(style, duration);
        }

        public void OnBowlerRelease()
        {
            if (bowlerAdapter != null)
                bowlerAdapter.TriggerBowl();
        }

        public void OnBowlerReturnToMark()
        {
            if (bowlerAdapter != null)
                bowlerAdapter.TriggerReturnToMark();
        }

        public void OnFielderThrow(int fielderIndex, float speed)
        {
            if (fielderAdapters != null && fielderIndex < fielderAdapters.Length && fielderAdapters[fielderIndex] != null)
                fielderAdapters[fielderIndex].TriggerThrow(speed);
        }

        public void OnFielderCatch(int fielderIndex, float height)
        {
            if (fielderAdapters != null && fielderIndex < fielderAdapters.Length && fielderAdapters[fielderIndex] != null)
                fielderAdapters[fielderIndex].TriggerCatch(height);
        }

        public void OnFielderDive(int fielderIndex, Vector2 direction)
        {
            if (fielderAdapters != null && fielderIndex < fielderAdapters.Length && fielderAdapters[fielderIndex] != null)
                fielderAdapters[fielderIndex].TriggerDive(direction);
        }

        public void TriggerCelebration(int type, int groupIndex = 0)
        {
            if (batterAdapter != null) batterAdapter.TriggerCelebration(type, groupIndex);
            if (bowlerAdapter != null) bowlerAdapter.TriggerCelebration(type, groupIndex);
            if (nonStrikerAdapter != null) nonStrikerAdapter.TriggerCelebration(type, groupIndex);
            if (fielderAdapters != null)
            {
                foreach (var adapter in fielderAdapters)
                    if (adapter != null) adapter.TriggerCelebration(type, groupIndex);
            }
        }

        public void TriggerUmpireSignal(int signalType)
        {
        }
    }
}
