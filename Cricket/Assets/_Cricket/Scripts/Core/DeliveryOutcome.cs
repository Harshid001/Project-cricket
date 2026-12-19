using System;

namespace CricketGame.Core
{
    /// <summary>Cricket result of one delivery, independent of the 3D ball simulation.</summary>
    [Serializable]
    public sealed class DeliveryOutcome
    {
        public int BatterRuns { get; }
        public ExtraType Extra { get; }
        public int ExtraRuns { get; }
        public DismissalType Dismissal { get; }
        public bool IsLegalDelivery { get; }
        public int TotalRuns => BatterRuns + ExtraRuns;
        public bool IsWicket => Dismissal != DismissalType.None;
        public bool IsFreeHit { get; }
        public string ScorerName { get; }
        public string OutcomeNotation { get; }

        private readonly int completedRuns;

        public DeliveryOutcome(
            int batterRuns,
            ExtraType extra = ExtraType.None,
            int extraRuns = 0,
            DismissalType dismissal = DismissalType.None,
            bool? isLegalDelivery = null,
            bool isFreeHit = false,
            string scorerName = null,
            string outcomeNotation = null,
            int completedRuns = -1)
        {
            if (batterRuns < 0 || extraRuns < 0)
                throw new ArgumentOutOfRangeException(nameof(batterRuns), "Runs cannot be negative.");

            if ((extra == ExtraType.Wide || extra == ExtraType.Bye || extra == ExtraType.LegBye) && batterRuns != 0)
                throw new ArgumentException("Wides, byes, and leg-byes cannot add batter runs.");

            BatterRuns = batterRuns;
            Extra = extra;
            ExtraRuns = extraRuns;
            Dismissal = dismissal;
            IsLegalDelivery = isLegalDelivery ?? CricketRules.IsLegalDelivery(extra);
            IsFreeHit = isFreeHit;
            ScorerName = scorerName;
            OutcomeNotation = outcomeNotation;
            this.completedRuns = completedRuns;
        }

        /// <summary>Runs completed off the bat plus any running on a wide: for a wide this is the
        /// runs run by the batters (may exceed the 1 extra run); for every other delivery it is
        /// just <see cref="BatterRuns"/>. Negative stored values fall back to <see cref="BatterRuns"/>.</summary>
        public int CompletedRuns =>
            Extra == ExtraType.Wide && completedRuns >= 0 ? completedRuns : BatterRuns;

        public static DeliveryOutcome DotBall()
        {
            return new DeliveryOutcome(0);
        }

        /// <summary>A wide: the extra run plus any runs the batters ran. Wides are not legal deliveries.</summary>
        public static DeliveryOutcome Wide(
            int runsRun = 0,
            DismissalType dismissal = DismissalType.None,
            bool isFreeHit = false)
        {
            if (runsRun < 0)
                throw new ArgumentOutOfRangeException(nameof(runsRun), "Runs cannot be negative.");

            return new DeliveryOutcome(
                0,
                ExtraType.Wide,
                1 + runsRun,
                dismissal,
                isLegalDelivery: false,
                isFreeHit: isFreeHit,
                completedRuns: runsRun);
        }

        /// <summary>A no-ball: the batter can score off it (and the free-hit flag carries forward).</summary>
        public static DeliveryOutcome NoBall(
            int batterRuns = 0,
            int extraPenaltyRuns = 1,
            DismissalType dismissal = DismissalType.None,
            bool isFreeHit = false,
            string scorerName = null,
            string outcomeNotation = null)
        {
            if (batterRuns < 0 || extraPenaltyRuns < 0)
                throw new ArgumentOutOfRangeException(nameof(batterRuns), "Runs cannot be negative.");

            return new DeliveryOutcome(
                batterRuns,
                ExtraType.NoBall,
                extraPenaltyRuns,
                dismissal,
                isLegalDelivery: false,
                isFreeHit: isFreeHit,
                scorerName: scorerName,
                outcomeNotation: outcomeNotation);
        }

        /// <summary>A bye: runs scored off the ball without bat contact; not credited to the bowler.</summary>
        public static DeliveryOutcome Bye(
            int runs,
            DismissalType dismissal = DismissalType.None,
            bool isFreeHit = false,
            string scorerName = null,
            string outcomeNotation = null)
        {
            if (runs < 0)
                throw new ArgumentOutOfRangeException(nameof(runs), "Runs cannot be negative.");

            return new DeliveryOutcome(
                0,
                ExtraType.Bye,
                runs,
                dismissal,
                isLegalDelivery: true,
                isFreeHit: isFreeHit,
                scorerName: scorerName,
                outcomeNotation: outcomeNotation);
        }

        /// <summary>A leg-bye: runs off the wicketkeeper/fielder without bat contact; not credited to the bowler.</summary>
        public static DeliveryOutcome LegBye(
            int runs,
            DismissalType dismissal = DismissalType.None,
            bool isFreeHit = false,
            string scorerName = null,
            string outcomeNotation = null)
        {
            if (runs < 0)
                throw new ArgumentOutOfRangeException(nameof(runs), "Runs cannot be negative.");

            return new DeliveryOutcome(
                0,
                ExtraType.LegBye,
                runs,
                dismissal,
                isLegalDelivery: true,
                isFreeHit: isFreeHit,
                scorerName: scorerName,
                outcomeNotation: outcomeNotation);
        }
    }
}
