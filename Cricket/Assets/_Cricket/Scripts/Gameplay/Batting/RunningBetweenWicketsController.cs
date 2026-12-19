using System;
using CricketArena.Core;
using CricketGame.Gameplay;
using UnityEngine;

namespace CricketGame.Gameplay.Batting
{
    /// <summary>
    /// Moves the striker and non-striker between the popping creases and reports run state.
    /// It does NOT resolve run-outs or dismissals — the match coordinator / FieldingManager
    /// own that and query <see cref="RunnerAtRisk"/> / <see cref="IsBatterBehindCrease"/>.
    ///
    /// Coordinate frame: bowler at -Z, striker stumps at +Z; popping creases at z = ±8.84
    /// (<see cref="CricketDimensions.HalfPitchLength"/> - <see cref="CricketDimensions.PoppingCreaseOffset"/>).
    /// Each batter keeps their own lane X and spawn height Y; only Z is driven here.
    ///
    /// Lifetimes: match start -> <see cref="Configure"/> (or inspector refs); every delivery
    /// -> <see cref="NotifyNewDelivery"/>; every frame -> <see cref="Tick"/>.
    /// </summary>
    public sealed class RunningBetweenWicketsController : MonoBehaviour
    {
        /// <summary>Distance past a popping crease that counts as "crossed" (metres).</summary>
        public const float CreaseCrossMargin = 0.10f;

        /// <summary>Safety grace around a crease line on the grounded side (metres).</summary>
        public const float CreaseSafeGrace = 0.35f;

        /// <summary>Default striker-end guard depth (matches BatterPositionController.defaultGuard.z).</summary>
        public const float StrikerGuardZ = 8.25f;

        [Header("Scene references (set via Configure or in the inspector)")]
        public Transform striker;
        public Transform nonStriker;
        public CricketProceduralPlayer strikerAnim;
        public CricketProceduralPlayer nonStrikerAnim;

        [Header("Running feel")]
        [Tooltip("Sprint speed between the wickets (m/s).")]
        [Min(1f)] public float runSpeed = 7.5f;

        [Tooltip("Speed factor used while heading back to the crease after a cancel.")]
        [Range(0.4f, 1f)] public float turnBackSpeedFactor = 0.8f;

        [Tooltip("Acceleration/deceleration toward the target speed (m/s²).")]
        [Min(1f)] public float runAcceleration = 26f;

        /// <summary>True while the batter pair is actively running between the wickets.</summary>
        public bool IsRunning { get; private set; }

        /// <summary>Runs completed so far this delivery (reset by <see cref="NotifyNewDelivery"/>).</summary>
        public int CompletedRunsThisDelivery { get; private set; }

        /// <summary>True when both batter transforms are present and run logic may execute.</summary>
        public bool RunLogicEnabled => striker != null && nonStriker != null;

        public Transform Striker => striker;
        public Transform NonStriker => nonStriker;

        /// <summary>Fires once per completed run with the running total for this delivery.</summary>
        public event Action<int> RunCompleted;

        /// <summary>Fires when the run key is pressed again mid-run (turn back requested).</summary>
        public event Action RunAttemptAborted;

        /// <summary>World Z of the striker-end (+Z) popping crease: +8.84.</summary>
        public static float StrikerEndCreaseZ =>
            CricketDimensions.HalfPitchLength - CricketDimensions.PoppingCreaseOffset;

        /// <summary>World Z of the bowler-end (-Z) popping crease: -8.84.</summary>
        public static float BowlerEndCreaseZ => -StrikerEndCreaseZ;

        private Runner strikerRunner;
        private Runner nonStrikerRunner;

        private struct Runner
        {
            public Transform Body;
            public CricketProceduralPlayer Anim;
            /// <summary>+1 = currently owns the striker-end (+Z) crease, -1 = bowler end.</summary>
            public int HomeEndSign;
            /// <summary>This runner has crossed the crease they were heading to.</summary>
            public bool CrossedTarget;
            /// <summary>A turn-back (cancel) was requested; head back to the home crease.</summary>
            public bool TurningBack;
            /// <summary>Decelerating to a stop before reversing direction.</summary>
            public bool TurnPaused;
            /// <summary>Back behind the home crease after a turn-back; run logic may stop.</summary>
            public bool Stopped;
            public float Speed;
        }

        /// <summary>
        /// Wire the batter references. Non-striker spawning happens in the match controller;
        /// if either transform is missing a warning is logged and run logic is disabled until
        /// a later Configure supplies it. Also resets positions to the two ends.
        /// </summary>
        public void Configure(Transform strikerTransform, Transform nonStrikerTransform,
            CricketProceduralPlayer strikerPlayer, CricketProceduralPlayer nonStrikerPlayer)
        {
            striker = strikerTransform;
            nonStriker = nonStrikerTransform;
            strikerAnim = strikerPlayer;
            nonStrikerAnim = nonStrikerPlayer;

            if (striker == null)
                Debug.LogWarning(
                    "RunningBetweenWicketsController: striker Transform is missing — run logic disabled.",
                    this);
            else if (nonStriker == null)
                Debug.LogWarning(
                    "RunningBetweenWicketsController: non-striker Transform is missing (spawning is handled " +
                    "by the match controller) — run logic disabled until Configure supplies one.",
                    this);

            NotifyNewDelivery();
        }

        /// <summary>
        /// Call once per frame from the game loop.
        /// <paramref name="runningAllowed"/> gates STARTING a run (e.g. ball must be live);
        /// an in-progress run is stopped by <paramref name="cmd"/>.<c>CancelPressed</c> or by
        /// <see cref="NotifyNewDelivery"/>.
        /// </summary>
        public void Tick(BatterRunCommand cmd, bool runningAllowed)
        {
            if (!RunLogicEnabled)
                return;

            // Lazy (re)build when the transforms were assigned in the inspector and no
            // Configure/NotifyNewDelivery call happened yet.
            if (strikerRunner.Body == null || nonStrikerRunner.Body == null)
            {
                strikerRunner = CreateRunner(striker, strikerAnim, +1);
                nonStrikerRunner = CreateRunner(nonStriker, nonStrikerAnim, -1);
            }

            if (!IsRunning)
            {
                if (cmd.RunPressed && runningAllowed)
                    StartRun();
                return;
            }

            if (cmd.CancelPressed)
                AbortRun();

            AdvanceRunners(Time.deltaTime);
        }

        /// <summary>
        /// Reset for a new delivery: run count to zero, both batters back at their ends
        /// (striker at the +Z guard, non-striker at the -Z end), standing pose restored.
        /// </summary>
        public void NotifyNewDelivery()
        {
            CompletedRunsThisDelivery = 0;
            IsRunning = false;

            strikerRunner = CreateRunner(striker, strikerAnim, +1);
            nonStrikerRunner = CreateRunner(nonStriker, nonStrikerAnim, -1);

            if (striker != null)
            {
                Vector3 p = striker.position;
                striker.position = new Vector3(p.x, p.y, StrikerGuardZ);
            }
            if (nonStriker != null)
            {
                Vector3 p = nonStriker.position;
                nonStriker.position = new Vector3(p.x, p.y, -StrikerGuardZ);
            }

            // Restore the standing pose only. PlayShot(0) must NOT be called here: it
            // swung the bat on every new delivery before the ball was even released.
            if (strikerAnim != null)
                strikerAnim.SetLocomotion(0f);
            if (nonStrikerAnim != null)
                nonStrikerAnim.SetLocomotion(0f);
        }

        /// <summary>
        /// Which batter is out of their ground toward the end the ball is being thrown at
        /// (the end whose stumps are nearest <paramref name="throwTargetStumpZ"/>.z).
        /// Returns null when both batters are safely behind that crease. When both are
        /// short of their ground, returns the one farther from safety (the relatable one).
        /// </summary>
        public Transform RunnerAtRisk(Vector3 throwTargetStumpZ)
        {
            if (striker == null || nonStriker == null)
                return null;

            int endSign = throwTargetStumpZ.z >= 0f ? 1 : -1;
            float creaseZ = StrikerEndCreaseZ * endSign;

            bool strikerSafe = IsBatterBehindCrease(striker, creaseZ);
            bool nonStrikerSafe = IsBatterBehindCrease(nonStriker, creaseZ);
            if (strikerSafe && nonStrikerSafe)
                return null;
            if (strikerSafe)
                return nonStriker;
            if (nonStrikerSafe)
                return striker;

            return SafetyDeficit(striker.position.z, creaseZ) >= SafetyDeficit(nonStriker.position.z, creaseZ)
                ? striker
                : nonStriker;
        }

        /// <summary>
        /// Crease safety helper: a batter is behind (safe at) the crease when their Z is on
        /// the grounded side of the line, with a <see cref="CreaseSafeGrace"/> tolerance so a
        /// toe on the line still counts as in. Works for either end (+8.84 or -8.84).
        /// </summary>
        public static bool IsBatterBehindCrease(Transform batter, float creaseZ)
        {
            if (batter == null)
                return true; // nothing to dismiss

            float sign = creaseZ >= 0f ? 1f : -1f;
            return batter.position.z * sign >= Mathf.Abs(creaseZ) - CreaseSafeGrace;
        }

        private static float SafetyDeficit(float z, float creaseZ)
        {
            float sign = creaseZ >= 0f ? 1f : -1f;
            return (Mathf.Abs(creaseZ) - CreaseSafeGrace) - z * sign;
        }

        private static Runner CreateRunner(Transform target, CricketProceduralPlayer anim, int homeEndSign)
        {
            Runner runner = default;
            runner.Body = target;
            runner.Anim = anim;
            runner.HomeEndSign = homeEndSign;
            runner.Speed = 0f;
            return runner;
        }

        private void StartRun()
        {
            IsRunning = true;
            // Batters start each delivery at their own end; re-seeding home signs is safe
            // because NotifyNewDelivery restores those positions.
            strikerRunner = CreateRunner(striker, strikerAnim, +1);
            nonStrikerRunner = CreateRunner(nonStriker, nonStrikerAnim, -1);
        }

        private void AbortRun()
        {
            if (!IsRunning)
                return;

            MarkTurnBack(ref strikerRunner);
            MarkTurnBack(ref nonStrikerRunner);
            RunAttemptAborted?.Invoke();
        }

        private static void MarkTurnBack(ref Runner runner)
        {
            if (runner.Body == null)
                return;
            runner.TurningBack = true;
            runner.TurnPaused = true; // decelerate first, then reverse
        }

        private void AdvanceRunners(float deltaTime)
        {
            if (strikerRunner.Body == null || nonStrikerRunner.Body == null)
            {
                IsRunning = false;
                return;
            }

            float crossZ = StrikerEndCreaseZ + CreaseCrossMargin;

            AdvanceRunner(ref strikerRunner, deltaTime, crossZ);
            AdvanceRunner(ref nonStrikerRunner, deltaTime, crossZ);

            // A run completes when BOTH batters are past the crease they were heading to.
            // Checked even if a same-frame cancel arrived: the ground was already made.
            if (strikerRunner.CrossedTarget && nonStrikerRunner.CrossedTarget)
            {
                CompletedRunsThisDelivery++;
                strikerRunner.HomeEndSign = -strikerRunner.HomeEndSign;
                nonStrikerRunner.HomeEndSign = -nonStrikerRunner.HomeEndSign;
                strikerRunner.CrossedTarget = false;
                nonStrikerRunner.CrossedTarget = false;
                RunCompleted?.Invoke(CompletedRunsThisDelivery);
            }

            // Turn-back finished: both batters are grounded behind the crease they came from.
            if (strikerRunner.Stopped && nonStrikerRunner.Stopped)
            {
                strikerRunner.Speed = 0f;
                nonStrikerRunner.Speed = 0f;
                IsRunning = false;
            }
        }

        private void AdvanceRunner(ref Runner runner, float deltaTime, float crossZ)
        {
            Transform t = runner.Body;
            if (t == null)
                return;

            // Normally head away from home (toward the far crease); after a turn-back
            // head toward home. While paused we still drift in the old direction as we stop.
            bool reversed = runner.TurningBack && !runner.TurnPaused;
            float direction = reversed ? runner.HomeEndSign : -runner.HomeEndSign;

            float targetSpeed = runner.TurnPaused
                ? 0f
                : reversed ? runSpeed * turnBackSpeedFactor : runSpeed;
            runner.Speed = Mathf.MoveTowards(runner.Speed, targetSpeed, runAcceleration * deltaTime);

            if (runner.TurnPaused && runner.Speed <= 0.05f)
                runner.TurnPaused = false;

            if (runner.Speed > 0f)
            {
                Vector3 p = t.position;
                p.z += direction * runner.Speed * deltaTime;
                t.position = p;
            }

            float z = t.position.z;

            if (!runner.TurningBack)
            {
                // Latch the crossing: z beyond the target crease by the margin.
                if ((direction > 0f && z >= crossZ) || (direction < 0f && z <= -crossZ))
                    runner.CrossedTarget = true;
            }
            else if (reversed)
            {
                // Grounded once back behind the crease they came from (with the margin).
                bool behindHome = runner.HomeEndSign > 0 ? z >= crossZ : z <= -crossZ;
                if (behindHome)
                {
                    runner.Speed = 0f;
                    runner.Stopped = true;
                }
            }

            if (runner.Anim != null)
                runner.Anim.SetLocomotion(
                    runner.Stopped ? 0f : Mathf.Clamp01(runner.Speed / Mathf.Max(0.1f, runSpeed)));
        }
    }
}
