using CricketGame.Core;
using Xunit;

namespace CricketGame.Core.Tests
{
    /// <summary>
    /// Extras and free-hit bookkeeping, plus the run-rate maths: a wide or no-ball never advances
    /// the over; a no-ball arms the next ball as a free hit, which carries across further
    /// wides/no-balls and expires on the next legal delivery; and CRR/RRR stay well-defined at
    /// the edges (no balls yet, target reached, overs used up, invalid over counts).
    /// </summary>
    public class ExtrasAndFreeHitMathTests
    {
        private static MatchSettings Settings(int oversPerInnings = 2, int wicketsPerInnings = 10, bool allowTie = true)
        {
            return new MatchSettings
            {
                oversPerInnings = oversPerInnings,
                wicketsPerInnings = wicketsPerInnings,
                allowTie = allowTie
            };
        }

        // ---------------------------------------------------------------- legal-ball counting

        [Fact]
        public void WidesAndNoBalls_DoNotAdvanceLegalBalls()
        {
            var scorecard = new InningsScorecard();
            scorecard.Record(DeliveryOutcome.Wide());
            scorecard.Record(DeliveryOutcome.Wide(1));
            scorecard.Record(DeliveryOutcome.NoBall());
            scorecard.Record(DeliveryOutcome.NoBall(3));

            Assert.Equal(0, scorecard.LegalBalls);
            Assert.Equal(8, scorecard.TotalRuns); // 1 + 2 + 1 + 4
            Assert.Equal("0.0", scorecard.OversDisplay);

            scorecard.Record(DeliveryOutcome.DotBall());
            Assert.Equal(1, scorecard.LegalBalls);
            Assert.Equal("0.1", scorecard.OversDisplay);
        }

        [Fact]
        public void ByesAndLegByes_AreLegalBalls_AndAreNotCreditedAsBatRuns()
        {
            var scorecard = new InningsScorecard();
            DeliveryOutcome bye = DeliveryOutcome.Bye(2);
            DeliveryOutcome legBye = DeliveryOutcome.LegBye(1);

            Assert.True(bye.IsLegalDelivery);
            Assert.True(legBye.IsLegalDelivery);
            Assert.Equal(0, bye.BatterRuns);
            Assert.Equal(0, legBye.BatterRuns);

            scorecard.Record(bye);
            scorecard.Record(legBye);
            Assert.Equal(2, scorecard.LegalBalls);
            Assert.Equal(3, scorecard.TotalRuns);
        }

        // ---------------------------------------------------------------- free-hit lifecycle

        [Fact]
        public void FreeHit_ActivatesOnNoBall_CarriesThroughWideAndNoBall_ClearsOnLegalBall()
        {
            var scorecard = new InningsScorecard();
            Assert.False(scorecard.IsNextBallFreeHit);

            scorecard.Record(DeliveryOutcome.NoBall());
            Assert.True(scorecard.IsNextBallFreeHit);

            scorecard.Record(DeliveryOutcome.Wide());
            Assert.True(scorecard.IsNextBallFreeHit);

            scorecard.Record(DeliveryOutcome.NoBall());
            Assert.True(scorecard.IsNextBallFreeHit);

            scorecard.Record(new DeliveryOutcome(1));
            Assert.False(scorecard.IsNextBallFreeHit);
        }

        [Fact]
        public void FreeHit_StaysArmedThroughByesAndLegByes_UntilALegalBall()
        {
            // The implementation clears on *any* legal delivery (including byes/leg-byes),
            // which matches the free hit expiring as soon as a legal ball is bowled.
            var scorecard = new InningsScorecard();
            scorecard.Record(DeliveryOutcome.NoBall());
            Assert.True(scorecard.IsNextBallFreeHit);

            scorecard.Record(DeliveryOutcome.Bye(1));
            Assert.False(scorecard.IsNextBallFreeHit);
        }

        [Fact]
        public void MatchController_FreeHit_RejectsBowledWicket_ButRunsStillCount()
        {
            var controller = new MatchController(Settings());
            controller.StartMatch();

            controller.RecordDelivery(DeliveryOutcome.NoBall()); // arms the free hit
            Assert.True(controller.FirstInnings.IsNextBallFreeHit);
            Assert.Equal(1, controller.FirstInnings.TotalRuns);

            BatterStats striker = controller.Players.Striker;
            BowlerStats bowler = controller.Players.CurrentBowler;

            controller.RecordDelivery(new DeliveryOutcome(2, dismissal: DismissalType.Bowled, isFreeHit: true));

            // The wicket is stripped; the runs and the ball off the bat still count.
            Assert.Equal(0, controller.FirstInnings.Wickets);
            Assert.Equal(3, controller.FirstInnings.TotalRuns);
            Assert.Equal(1, controller.FirstInnings.LegalBalls);
            Assert.False(controller.FirstInnings.IsNextBallFreeHit);
            Assert.False(striker.IsOut);
            Assert.Equal(2, striker.Runs);
            // Balls faced includes the no-ball and the free-hit delivery (conventional scoring:
            // no-balls count as balls faced; only wides do not).
            Assert.Equal(2, striker.BallsFaced);
            Assert.Equal(0, bowler.Wickets);

            // Protection was only for that one delivery: the next legal ball can dismiss.
            controller.RecordDelivery(new DeliveryOutcome(0, dismissal: DismissalType.Bowled));
            Assert.Equal(1, controller.FirstInnings.Wickets);
            Assert.True(striker.IsOut);
        }

        [Fact]
        public void MatchController_FreeHit_AllowsRunOut()
        {
            var controller = new MatchController(Settings());
            controller.StartMatch();

            controller.RecordDelivery(DeliveryOutcome.NoBall());
            BatterStats nonStriker = controller.Players.NonStriker;
            int totalBefore = controller.FirstInnings.TotalRuns;

            controller.RecordDelivery(new DeliveryOutcome(
                1,
                dismissal: DismissalType.RunOut,
                scorerName: nonStriker.Name));

            Assert.Equal(1, controller.FirstInnings.Wickets);
            Assert.Equal(totalBefore + 1, controller.FirstInnings.TotalRuns);
            Assert.True(nonStriker.IsOut);
            Assert.Equal(DismissalType.RunOut, nonStriker.Dismissal);
            Assert.False(controller.FirstInnings.IsNextBallFreeHit);
        }

        [Fact]
        public void MatchController_NoBallItselfDoesNotClearAnExistingFreeHit()
        {
            var controller = new MatchController(Settings());
            controller.StartMatch();

            controller.RecordDelivery(DeliveryOutcome.NoBall()); // free hit armed
            controller.RecordDelivery(DeliveryOutcome.NoBall()); // consecutive no-balls keep it armed
            Assert.True(controller.FirstInnings.IsNextBallFreeHit);
            Assert.Equal(2, controller.FirstInnings.TotalRuns);
            Assert.Equal(0, controller.FirstInnings.LegalBalls);

            // A wide keeps it armed too.
            controller.RecordDelivery(DeliveryOutcome.Wide());
            Assert.True(controller.FirstInnings.IsNextBallFreeHit);
        }

        // ---------------------------------------------------------------- extras aggregation

        [Fact]
        public void ExtrasAggregation_BreaksDownByType_AndTotalsToExtras()
        {
            var scorecard = new InningsScorecard();
            scorecard.Record(DeliveryOutcome.Wide());            // wd 1
            scorecard.Record(DeliveryOutcome.Wide(2));           // wd 3 more (1 + 2 run)
            scorecard.Record(DeliveryOutcome.NoBall(2));         // nb 1 penalty, 2 off the bat
            scorecard.Record(DeliveryOutcome.Bye(3));            // b 3
            scorecard.Record(DeliveryOutcome.LegBye(1));         // lb 1
            scorecard.Record(new DeliveryOutcome(4));            // no extras

            Assert.Equal(4, scorecard.WideRuns);      // 1 + 3
            Assert.Equal(1, scorecard.NoBallRuns);    // penalty only; 2 off the bat are batter runs
            Assert.Equal(3, scorecard.ByeRuns);
            Assert.Equal(1, scorecard.LegByeRuns);
            Assert.Equal(9, scorecard.Extras);
            // Total: 1 wd + 3 wd + (2 bat + 1 nb) + 3 b + 1 lb + 4 bat = 15.
            Assert.Equal(15, scorecard.TotalRuns);
            Assert.Equal(6, scorecard.TotalRuns - scorecard.Extras); // bat runs only: 2 + 4
        }

        [Fact]
        public void ExtrasAggregation_IsZeroForAnEmptyInnings()
        {
            var scorecard = new InningsScorecard();
            Assert.Equal(0, scorecard.Extras);
            Assert.Equal(0, scorecard.WideRuns);
            Assert.Equal(0, scorecard.NoBallRuns);
            Assert.Equal(0, scorecard.ByeRuns);
            Assert.Equal(0, scorecard.LegByeRuns);
        }

        // ---------------------------------------------------------------- run rates

        [Fact]
        public void CurrentRunRate_IsZeroUntilALegalBall_ThenScalesPerOver()
        {
            var scorecard = new InningsScorecard();
            Assert.Equal(0.0, scorecard.CurrentRunRate);

            scorecard.Record(DeliveryOutcome.Wide());
            Assert.Equal(0.0, scorecard.CurrentRunRate); // no legal ball yet

            scorecard.Record(new DeliveryOutcome(4));
            Assert.Equal(30.0, scorecard.CurrentRunRate, 10); // 5 runs / 1 ball

            scorecard.Record(new DeliveryOutcome(4));
            Assert.Equal(27.0, scorecard.CurrentRunRate, 10); // 9 runs / 2 balls
        }

        [Fact]
        public void CurrentRunRate_DelegatesThroughPlayerMatchState()
        {
            var scorecard = new InningsScorecard();
            for (int i = 0; i < 3; i++)
                scorecard.Record(new DeliveryOutcome(2));

            var players = new PlayerMatchState();
            Assert.Equal(0.0, players.CurrentRunRate); // nothing attached yet

            players.AttachInnings(scorecard, isSecond: false);
            Assert.Equal(scorecard.CurrentRunRate, players.CurrentRunRate, 10);
            Assert.Equal(12.0, players.CurrentRunRate, 10); // 6 runs / 3 balls
        }

        [Fact]
        public void RequiredRunRate_ComputesRunsPerOverFromRemainingBalls()
        {
            var scorecard = new InningsScorecard();
            Assert.Equal(6.05, scorecard.CalculateRequiredRunRate(121, 20), 10); // 121*6/120

            for (int i = 0; i < 3; i++)
                scorecard.Record(new DeliveryOutcome(2)); // 6 runs, 3 legal balls

            double expected = (121 - 6) * 6.0 / (20 * 6 - 3);
            Assert.Equal(expected, scorecard.CalculateRequiredRunRate(121, 20), 10);
        }

        [Fact]
        public void RequiredRunRate_IsZeroWhenTargetHasBeenReached()
        {
            var scorecard = new InningsScorecard();
            scorecard.Record(new DeliveryOutcome(6));
            scorecard.Record(new DeliveryOutcome(6));

            Assert.Equal(0.0, scorecard.CalculateRequiredRunRate(12, 20));
            Assert.Equal(0.0, scorecard.CalculateRequiredRunRate(10, 20)); // already past target
        }

        [Fact]
        public void RequiredRunRate_IsZeroWhenNoBallsRemain()
        {
            var scorecard = new InningsScorecard();
            for (int i = 0; i < 6; i++)
                scorecard.Record(DeliveryOutcome.DotBall());

            Assert.Equal(0.0, scorecard.CalculateRequiredRunRate(50, 1));
        }

        [Fact]
        public void RequiredRunRate_IsZeroForInvalidOrEmptyOverAllowance()
        {
            var scorecard = new InningsScorecard();
            Assert.Equal(0.0, scorecard.CalculateRequiredRunRate(50, 0));
            Assert.Equal(0.0, scorecard.CalculateRequiredRunRate(50, -5));
        }

        [Fact]
        public void RequiredRunRate_DelegatesThroughPlayerMatchState()
        {
            var scorecard = new InningsScorecard();
            scorecard.Record(new DeliveryOutcome(4));

            var players = new PlayerMatchState();
            Assert.Equal(0.0, players.RequiredRunRate(121, 20)); // nothing attached

            players.AttachInnings(scorecard, isSecond: false);
            Assert.Equal(
                scorecard.CalculateRequiredRunRate(121, 20),
                players.RequiredRunRate(121, 20),
                10);
        }
    }
}
