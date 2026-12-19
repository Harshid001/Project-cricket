using System;
using System.Collections.Generic;

namespace CricketGame.Core
{
    /// <summary>Tracks one innings. Overs are derived from legal balls, never stored separately.</summary>
    [Serializable]
    public sealed class InningsScorecard
    {
        private readonly List<DeliveryOutcome> deliveries = new List<DeliveryOutcome>();

        public int TotalRuns { get; private set; }
        public int Wickets { get; private set; }
        public int LegalBalls { get; private set; }
        public IReadOnlyList<DeliveryOutcome> Deliveries => deliveries;
        public int CompletedOvers => LegalBalls / 6;
        public int BallsInCurrentOver => LegalBalls % 6;
        public string OversDisplay => CompletedOvers + "." + BallsInCurrentOver;
        public bool IsNextBallFreeHit { get; private set; }
        public double CurrentRunRate => LegalBalls > 0 ? TotalRuns * 6.0 / LegalBalls : 0.0;

        /// <summary>Aggregate extras, by type (runs, not counts) and in total.
        /// Wides include runs run; no-balls count only the penalty (batter runs off a
        /// no-ball are credited to the batter, matching standard scorecard practice).</summary>
        public int WideRuns { get; private set; }
        public int NoBallRuns { get; private set; }
        public int ByeRuns { get; private set; }
        public int LegByeRuns { get; private set; }
        public int Extras => WideRuns + NoBallRuns + ByeRuns + LegByeRuns;

        /// <summary>Most recent deliveries, newest last.</summary>
        public IReadOnlyList<DeliveryOutcome> LastDeliveries(int count)
        {
            if (count <= 0 || deliveries.Count == 0)
                return Array.Empty<DeliveryOutcome>();

            int start = Math.Max(0, deliveries.Count - count);
            int length = deliveries.Count - start;
            DeliveryOutcome[] slice = new DeliveryOutcome[length];
            deliveries.CopyTo(start, slice, 0, length);
            return slice;
        }

        /// <summary>Short notations for up to the last six balls, newest last.</summary>
        public string[] LastSixBallNotations
        {
            get
            {
                IReadOnlyList<DeliveryOutcome> last = LastDeliveries(6);
                string[] result = new string[last.Count];
                for (int i = 0; i < last.Count; i++)
                    result[i] = DeliveryNotationFormatter.Format(last[i]);
                return result;
            }
        }

        public void Record(DeliveryOutcome outcome)
        {
            if (outcome == null)
                throw new ArgumentNullException(nameof(outcome));

            deliveries.Add(outcome);
            TotalRuns += outcome.TotalRuns;

            switch (outcome.Extra)
            {
                case ExtraType.Wide: WideRuns += outcome.ExtraRuns; break;
                case ExtraType.NoBall: NoBallRuns += outcome.ExtraRuns; break;
                case ExtraType.Bye: ByeRuns += outcome.ExtraRuns; break;
                case ExtraType.LegBye: LegByeRuns += outcome.ExtraRuns; break;
            }

            if (outcome.IsWicket)
                Wickets++;

            // Free-hit tracking: set when a no-ball occurs; carried over across wides/no-balls;
            // cleared once the next legal delivery is bowled.
            if (outcome.Extra == ExtraType.NoBall)
            {
                IsNextBallFreeHit = true;
            }
            else if (outcome.IsLegalDelivery)
            {
                IsNextBallFreeHit = false;
            }

            if (outcome.IsLegalDelivery)
                LegalBalls++;
        }

        /// <summary>Required run rate: remaining runs per remaining ball, scaled to runs per over.</summary>
        public double CalculateRequiredRunRate(int target, int maxOvers)
        {
            if (maxOvers <= 0)
                return 0.0;

            int ballsRemaining = maxOvers * 6 - LegalBalls;
            if (ballsRemaining <= 0 || TotalRuns >= target)
                return 0.0;

            int runsNeeded = target - TotalRuns;
            if (runsNeeded <= 0)
                return 0.0;

            return runsNeeded * 6.0 / ballsRemaining;
        }
    }
}
