using UnityEngine;
using CricketGame.Core;
using CricketGame.Gameplay.Batting;
using CricketGame.Gameplay.Bowling;

namespace CricketGame.Gameplay
{
    /// <summary>Which opponent setup the match uses.</summary>
    public enum MatchOpponentMode
    {
        /// <summary>Single-player vs the computer (default): the human controls one side
        /// for the whole match; <see cref="AiMatchOpponent"/> drives the other.</summary>
        PlayVsAi,
        /// <summary>Two players share one keyboard; F1/F2 switch perspective (legacy behaviour).</summary>
        LocalHotseat,
    }

    /// <summary>
    /// The computer opponent for Play-vs-AI mode. A plain C# object (no MonoBehaviour)
    /// the match coordinator consults whenever the AI side's role is active: it
    /// synthesizes the same command structs a human input source would produce, so all
    /// existing plumbing — <c>BowlerInputController.TickPrep/TickRelease</c>,
    /// <c>BattingController.TryPlayShot</c>, <c>RunningBetweenWicketsController.Tick</c> —
    /// runs unchanged.
    ///
    /// <para>Bowling brain: each delivery rolls a plan (bowler type, pace band, pitch
    /// length/line), steers the live aim toward it at human-like rates after a short
    /// preparation delay, starts the run-up, then releases at a randomized point inside
    /// the green timing window (foot-foul detection still applies from the real rig).</para>
    ///
    /// <para>Batting brain: waits for the batter's trigger window, reacts after a small
    /// per-delivery delay (spread across the EARLY/PERFECT/LATE timing bands), and picks a
    /// shot from the delivery's line and length with a aggression-weighted chance of a
    /// lofted/attacking stroke. Planned runs are only attempted after actual bat contact.</para>
    /// </summary>
    public sealed class AiMatchOpponent
    {
        // Shot indices follow Batting.ShotType's enum order:
        // 0 Defence, 1 StraightDrive, 2 CoverDrive, 3 Pull, 4 Cut,
        // 5 LoftedDrive, 6 Hook, 7 Sweep, 8 LateDefence.
        private const int ShotDefence = 0;
        private const int ShotStraightDrive = 1;
        private const int ShotCoverDrive = 2;
        private const int ShotPull = 3;
        private const int ShotCut = 4;
        private const int ShotLoftedDrive = 5;
        private const int ShotHook = 6;
        private const int ShotSweep = 7;
        private const int ShotLateDefence = 8;

        [Header("Bowling tuning")]
        [Tooltip("Minimum seconds the AI spends lining up before starting the run-up.")]
        public float minPrepDelay = 1.1f;
        [Tooltip("Maximum seconds the AI spends lining up before starting the run-up.")]
        public float maxPrepDelay = 2.4f;
        [Tooltip("Earliest release point in the run-up window (0..1; below 0.15 is the red zone).")]
        public float minReleaseTiming = 0.45f;
        [Tooltip("Latest release point in the run-up window (0..1; above 0.9 is the red zone).")]
        public float maxReleaseTiming = 0.8f;

        [Header("Batting tuning")]
        [Tooltip("Chance (0..1) the AI plays an attacking shot rather than a clearing one.")]
        [Range(0f, 1f)] public float shotAggression = 0.35f;
        [Tooltip("Chance (0..1) the AI offers a shot at all; otherwise it leaves the ball.")]
        [Range(0f, 1f)] public float shotFrequency = 0.9f;

        // Aim rates mirror LocalInputMatchControlSource so the AI's reticle movement
        // looks human (metres of pitch length/line per second).
        private const float AimLengthRate = 4.0f;
        private const float AimLineRate = 2.0f;

        // ------------------------------------------------------------------
        // Per-delivery state (both brains reset together in BeginDelivery)
        // ------------------------------------------------------------------

        // Bowling
        private BowlerType plannedType = BowlerType.Fast;
        private float plannedSpeed = 36f;
        private float plannedLength = 6.5f;
        private float plannedLine = 0f;
        private float prepTimer;
        private bool prepReleaseFired;
        private bool runUpReleaseFired;
        private float plannedReleaseTiming;

        // Batting
        private bool willPlayShot;
        private float plannedReactionTime;
        private bool shotFired;
        private int plannedRuns;
        private bool ballContacted;

        /// <summary> Rolls a fresh delivery plan and clears both brains. Call once per
        /// delivery from the coordinator's preparation entry.</summary>
        public void BeginDelivery()
        {
            // --- bowling plan ---
            float typeRoll = Random.value;
            plannedType = typeRoll < 0.5f ? BowlerType.Fast : typeRoll < 0.8f ? BowlerType.Swing : BowlerType.Spin;

            float baseSpeed = plannedType == BowlerType.Fast ? 36f
                : plannedType == BowlerType.Swing ? 33f : 22f;
            plannedSpeed = baseSpeed * Random.Range(0.92f, 1.08f);

            // Two summed samples bias lengths toward the middle of the pitch.
            plannedLength = Mathf.Lerp(2.0f, 8.5f, (Random.value + Random.value) * 0.5f);
            plannedLine = Random.Range(-0.6f, 0.6f);

            prepTimer = Random.Range(minPrepDelay, maxPrepDelay);
            plannedReleaseTiming = Random.Range(minReleaseTiming, maxReleaseTiming);
            prepReleaseFired = false;
            runUpReleaseFired = false;

            // --- batting plan ---
            willPlayShot = Random.value < shotFrequency;
            // Planned remaining time-to-crease at the moment of the shot. The PERFECT
            // band is 0.06–0.21s; most deliveries land there, with a spread into the
            // GOOD bands (0.03–0.06 / 0.21–0.29) and occasional EARLY/LATE mistiming.
            float timingRoll = Random.value;
            plannedReactionTime = timingRoll switch
            {
                var r when r < 0.45f => Random.Range(0.09f, 0.19f),  // PERFECT
                var r when r < 0.70f => Random.Range(0.23f, 0.28f),  // GOOD (late side)
                var r when r < 0.90f => Random.Range(0.035f, 0.05f), // GOOD (early side)
                var r when r < 0.96f => Random.Range(0.31f, 0.38f),  // EARLY
                _ => Random.Range(0.015f, 0.028f),                   // LATE
            };
            shotFired = false;
            plannedRuns = 0;
            ballContacted = false;
        }

        // ------------------------------------------------------------------
        // Bowling brain
        // ------------------------------------------------------------------

        /// <summary>
        /// One preparation tick while the AI bowls. Steers the live aim toward the
        /// planned line/length (via the same delta-accumulating prep command a human
        /// produces) and reports <paramref name="startRunUp"/> once the prep delay has
        /// elapsed.
        /// </summary>
        public void TickPreparation(
            BowlerInputController bowlerInput, float deltaTime,
            out BowlerPrepCommand prep, out bool startRunUp)
        {
            prep = default;
            startRunUp = false;
            if (bowlerInput == null)
                return;

            // Cycle to the planned bowler type first (one press per frame; TickPrep
            // advances one step per press and resets that type's default pace).
            if (bowlerInput.SelectedType != plannedType)
            {
                prep.CycleTypePressed = true;
                return;
            }

            // Pace for this delivery sits in a small band around the type's base speed.
            bowlerInput.CurrentParameters.speedMetersPerSecond = plannedSpeed;

            // Steer the live aim toward the planned line/length at human-like rates.
            RuntimeDeliveryParameters aim = bowlerInput.CurrentParameters;
            prep.pitchLengthMeters = Mathf.Clamp(
                plannedLength - aim.pitchLengthMeters, -AimLengthRate * deltaTime, AimLengthRate * deltaTime);
            prep.pitchLineMeters = Mathf.Clamp(
                plannedLine - aim.pitchLineMeters, -AimLineRate * deltaTime, AimLineRate * deltaTime);
            prep.HasAim = true;

            prepTimer -= deltaTime;
            if (prepTimer <= 0f && !prepReleaseFired)
            {
                prepReleaseFired = true;
                startRunUp = true;
            }
        }

        /// <summary>
        /// Run-up tick while the AI bowls. Returns true exactly once, when the run-up
        /// progress crosses the planned release point (always inside the green window,
        /// so the delivery is only a no-ball if the rig genuinely oversteps).
        /// </summary>
        public bool ConsumeRunUpRelease(float runUpProgress01)
        {
            if (runUpReleaseFired || runUpProgress01 < plannedReleaseTiming)
                return false;
            runUpReleaseFired = true;
            return true;
        }

        // ------------------------------------------------------------------
        // Batting brain
        // ------------------------------------------------------------------

        /// <summary>
        /// One flight tick while the AI bats. Returns a shot command when the AI decides
        /// to swing: it fires when the batter's estimated remaining time-to-crease drops
        /// to the planned reaction time, grading across the EARLY/PERFECT/LATE bands
        /// exactly like a human's timing (PERFECT is 0.06–0.21s remaining). Returns false
        /// while thinking (or when it planned to leave the ball).
        /// </summary>
        public bool TryGetShotCommand(
            RuntimeDeliveryParameters delivery, bool inTriggerWindow, float timeToCrease, float deltaTime,
            out BatterShotCommand command)
        {
            command = default;
            if (shotFired || !willPlayShot || delivery == null || !inTriggerWindow)
                return false;

            if (timeToCrease > plannedReactionTime)
                return false;

            shotFired = true;
            bool attacking = Random.value < shotAggression;
            command.ShotPressed = true;
            command.shotTypeIndex = PickShot(delivery, attacking);
            command.powerModeIndex = attacking ? 2 : 1; // 2 Lofted, 1 Balanced
            command.aimOffsetX = Random.Range(-0.35f, 0.35f);

            // Running intent (only acted on after real bat contact — see NotifyContact).
            plannedRuns = IsDefensiveShot(command.shotTypeIndex) ? 0 : (Random.value < 0.6f ? 1 : 2);
            return true;
        }

        /// <summary>The coordinator calls this when the AI batter's shot made contact.</summary>
        public void NotifyContact() => ballContacted = true;

        /// <summary>
        /// Run-command synthesis while the AI bats: once the ball has been hit, start
        /// (and keep starting, after each completed run) runs until the planned count is
        /// reached. Never cancels a run — the risk of a run-out is accepted as realism.
        /// </summary>
        public BatterRunCommand GetRunCommand(RunningBetweenWicketsController running)
        {
            BatterRunCommand command = default;
            if (!ballContacted || plannedRuns <= 0 || running == null || !running.RunLogicEnabled)
                return command;

            if (running.CompletedRunsThisDelivery >= plannedRuns)
                return command;
            if (running.IsRunning)
                return command; // a RunPressed edge mid-run would cancel it

            command.RunPressed = true;
            return command;
        }

        // ------------------------------------------------------------------

        private static bool IsDefensiveShot(int shotTypeIndex) =>
            shotTypeIndex == ShotDefence || shotTypeIndex == ShotLateDefence;

        /// <summary>Line/length heuristics over the nine reachable shots.</summary>
        private static int PickShot(RuntimeDeliveryParameters delivery, bool attacking)
        {
            bool legLine = delivery.pitchLineMeters >= 0.15f;
            bool offLine = delivery.pitchLineMeters <= -0.15f;

            if (delivery.pitchLengthMeters < 4.0f)
            {
                // Full: drive. Lofted down the ground when attacking.
                if (attacking) return legLine ? ShotLoftedDrive : ShotStraightDrive;
                return offLine ? ShotCoverDrive : ShotStraightDrive;
            }

            if (delivery.pitchLengthMeters > 6.5f)
            {
                // Short: pull/hook on the leg side, cut off the off side.
                if (legLine) return attacking ? ShotHook : ShotPull;
                return ShotCut;
            }

            // Good length: mostly quiet; sweep on the leg side, hard pull when attacking.
            if (attacking && legLine) return ShotPull;
            return legLine ? ShotSweep : ShotDefence;
        }
    }
}
