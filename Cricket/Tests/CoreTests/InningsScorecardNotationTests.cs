using System.Collections.Generic;
using CricketGame.Core;
using Xunit;

namespace CricketGame.Core.Tests
{
    /// <summary>
    /// Batting-card bookkeeping: runs/wickets/legal balls across normal deliveries and every
    /// extra type, the last-six-balls notation (most recent last), and the "3.2" overs display.
    /// </summary>
    public class InningsScorecardNotationTests
    {
        [Fact]
        public void NormalDeliveries_TallyRunsAndLegalBalls()
        {
            var scorecard = new InningsScorecard();
            scorecard.Record(new DeliveryOutcome(0));
            scorecard.Record(new DeliveryOutcome(1));
            scorecard.Record(new DeliveryOutcome(2));
            scorecard.Record(new DeliveryOutcome(3));
            scorecard.Record(new DeliveryOutcome(4));
            scorecard.Record(new DeliveryOutcome(6));

            Assert.Equal(16, scorecard.TotalRuns);
            Assert.Equal(0, scorecard.Wickets);
            Assert.Equal(6, scorecard.LegalBalls);
            Assert.Equal(1, scorecard.CompletedOvers);
            Assert.Equal(0, scorecard.BallsInCurrentOver);
            Assert.Equal("1.0", scorecard.OversDisplay);
            Assert.Equal(16.0, scorecard.CurrentRunRate, 10);
        }

        [Fact]
        public void Extras_AddRuns_ButOnlyByesAndLegByesCountAsLegalBalls()
        {
            var scorecard = new InningsScorecard();

            scorecard.Record(DeliveryOutcome.Wide());          // 1 run, not a legal ball
            scorecard.Record(DeliveryOutcome.Wide(2));         // 1 penalty + 2 run = 3 runs
            scorecard.Record(DeliveryOutcome.NoBall());        // 1 penalty
            scorecard.Record(DeliveryOutcome.NoBall(3));       // 3 off the bat + 1 penalty
            scorecard.Record(DeliveryOutcome.Bye(2));          // 2 byes, legal ball
            scorecard.Record(DeliveryOutcome.LegBye(1));       // 1 leg bye, legal ball

            Assert.Equal(12, scorecard.TotalRuns);   // 1 + 3 + 1 + 4 + 2 + 1
            Assert.Equal(2, scorecard.LegalBalls);   // only the bye and leg bye
            Assert.Equal(0, scorecard.CompletedOvers);
            Assert.Equal(2, scorecard.BallsInCurrentOver);
            Assert.Equal("0.2", scorecard.OversDisplay);
        }

        [Fact]
        public void Wickets_CountRegardlessOfExtraRuns()
        {
            var scorecard = new InningsScorecard();
            scorecard.Record(new DeliveryOutcome(0, dismissal: DismissalType.Bowled));
            scorecard.Record(new DeliveryOutcome(4, dismissal: DismissalType.Caught));
            scorecard.Record(DeliveryOutcome.Wide(1, DismissalType.RunOut));

            Assert.Equal(3, scorecard.Wickets);
            Assert.Equal(6, scorecard.TotalRuns); // 0 + 4 + (1 penalty + 1 run)
        }

        [Fact]
        public void DeliveryOutcome_TotalRunsCombinesBatAndExtras()
        {
            Assert.Equal(4, new DeliveryOutcome(4).TotalRuns);
            Assert.Equal(6, new DeliveryOutcome(6).TotalRuns);
            Assert.Equal(1, DeliveryOutcome.Wide().TotalRuns);
            Assert.Equal(3, DeliveryOutcome.Wide(2).TotalRuns);
            Assert.Equal(1, DeliveryOutcome.NoBall().TotalRuns);
            Assert.Equal(4, DeliveryOutcome.NoBall(3).TotalRuns);
            Assert.Equal(2, DeliveryOutcome.Bye(2).TotalRuns);
            Assert.Equal(1, DeliveryOutcome.LegBye(1).TotalRuns);
        }

        [Fact]
        public void LastDeliveries_ReturnsNewestLast_AndRespectsCount()
        {
            var scorecard = new InningsScorecard();
            int[] runs = { 0, 1, 2, 3, 4, 6, 1, 2 };
            foreach (int run in runs)
                scorecard.Record(new DeliveryOutcome(run));

            IReadOnlyList<DeliveryOutcome> lastThree = scorecard.LastDeliveries(3);
            Assert.Equal(3, lastThree.Count);
            Assert.Equal(new[] { 6, 1, 2 }, new[] { lastThree[0].BatterRuns, lastThree[1].BatterRuns, lastThree[2].BatterRuns });

            Assert.Equal(8, scorecard.LastDeliveries(100).Count);
            Assert.Empty(scorecard.LastDeliveries(0));
            Assert.Empty(scorecard.LastDeliveries(-1));
        }

        [Fact]
        public void LastDeliveries_EmptyScorecard_IsEmpty()
        {
            var scorecard = new InningsScorecard();
            Assert.Empty(scorecard.LastDeliveries(6));
            Assert.Empty(scorecard.LastSixBallNotations);
        }

        [Fact]
        public void LastSixBallNotations_UsesShortNotation_MostRecentLast()
        {
            var scorecard = new InningsScorecard();
            scorecard.Record(new DeliveryOutcome(0));                                  // 0
            scorecard.Record(new DeliveryOutcome(1));                                  // 1
            scorecard.Record(new DeliveryOutcome(4));                                  // 4
            scorecard.Record(new DeliveryOutcome(6));                                  // 6
            scorecard.Record(DeliveryOutcome.Wide());                                  // Wd
            scorecard.Record(DeliveryOutcome.NoBall(2));                               // Nb+2
            scorecard.Record(DeliveryOutcome.Bye(2));                                  // 2b
            scorecard.Record(new DeliveryOutcome(0, dismissal: DismissalType.Bowled)); // W

            Assert.Equal(new[] { "4", "6", "Wd", "Nb+2", "2b", "W" }, scorecard.LastSixBallNotations);
        }

        [Fact]
        public void LastSixBallNotations_WithFewerThanSixDeliveries_ReturnsAll()
        {
            var scorecard = new InningsScorecard();
            scorecard.Record(new DeliveryOutcome(4));
            scorecard.Record(DeliveryOutcome.Wide(1));

            Assert.Equal(new[] { "4", "Wd+1" }, scorecard.LastSixBallNotations);
        }

        [Theory]
        [InlineData(0, "0")]
        [InlineData(1, "1")]
        [InlineData(4, "4")]
        [InlineData(6, "6")]
        public void NotationFormatter_BatterRuns(int runs, string expected)
        {
            Assert.Equal(expected, DeliveryNotationFormatter.Format(new DeliveryOutcome(runs)));
        }

        [Fact]
        public void NotationFormatter_ExtrasAndWickets()
        {
            Assert.Equal("Wd", DeliveryNotationFormatter.Format(DeliveryOutcome.Wide()));
            Assert.Equal("Wd+2", DeliveryNotationFormatter.Format(DeliveryOutcome.Wide(2)));
            Assert.Equal("Nb", DeliveryNotationFormatter.Format(DeliveryOutcome.NoBall()));
            Assert.Equal("Nb+4", DeliveryNotationFormatter.Format(DeliveryOutcome.NoBall(4)));
            Assert.Equal("2b", DeliveryNotationFormatter.Format(DeliveryOutcome.Bye(2)));
            Assert.Equal("3lb", DeliveryNotationFormatter.Format(DeliveryOutcome.LegBye(3)));
            Assert.Equal("W", DeliveryNotationFormatter.Format(new DeliveryOutcome(0, dismissal: DismissalType.Bowled)));
            Assert.Equal("2+W", DeliveryNotationFormatter.Format(new DeliveryOutcome(2, dismissal: DismissalType.RunOut)));
            Assert.Equal(string.Empty, DeliveryNotationFormatter.Format(null));
        }

        [Fact]
        public void NotationFormatter_PrefersExplicitOutcomeNotation()
        {
            var outcome = DeliveryOutcome.NoBall(2, outcomeNotation: "custom");
            Assert.Equal("custom", DeliveryNotationFormatter.Format(outcome));
        }

        [Fact]
        public void OversDisplay_UsesCricketDecimalNotation()
        {
            var scorecard = new InningsScorecard();
            scorecard.Record(DeliveryOutcome.DotBall());
            Assert.Equal("0.1", scorecard.OversDisplay);

            for (int i = 0; i < 5; i++)
                scorecard.Record(DeliveryOutcome.DotBall());
            Assert.Equal("1.0", scorecard.OversDisplay);

            // Wides interleaved must not advance the over.
            scorecard.Record(DeliveryOutcome.Wide());
            Assert.Equal("1.0", scorecard.OversDisplay);

            for (int i = 0; i < 2; i++)
                scorecard.Record(DeliveryOutcome.DotBall());
            Assert.Equal("1.2", scorecard.OversDisplay);

            for (int i = 0; i < 12; i++)
                scorecard.Record(DeliveryOutcome.DotBall());
            Assert.Equal(20, scorecard.LegalBalls);
            Assert.Equal("3.2", scorecard.OversDisplay);
            Assert.Equal(3, scorecard.CompletedOvers);
            Assert.Equal(2, scorecard.BallsInCurrentOver);
        }
    }
}
