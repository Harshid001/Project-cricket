using CricketGame.Core;
using Xunit;

namespace CricketGame.Core.Tests
{
    /// <summary>
    /// Match flow: strike rotation, end-of-over behaviour, maidens, batting-order promotion,
    /// innings role reversal, ball countdowns, and result strings for chase / defence / tie.
    /// </summary>
    public class MatchControllerRosterAndRoleReversalTests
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

        private static PlayerMatchState CustomPlayers()
        {
            return new PlayerMatchState(
                new[] { "A. Sher", "B. Kumar", "R. Iqbal", "T. Marsh", "H. Devan" },
                new[] { "T. Marsh", "S. Ferris", "M. Castellan", "J. Whitmore", "D. Alvarez" },
                new[] { "C. Rowe", "N. Beckett", "Z. Halloran", "F. Okafor", "L. Vandermeer" },
                new[] { "Z. Halloran", "F. Okafor", "O. Petrov", "V. Rasmussen", "W. Aldridge" });
        }

        private static MatchController NewMatch(int overs = 2, int wickets = 10, bool allowTie = true)
        {
            return new MatchController(Settings(overs, wickets, allowTie), CustomPlayers());
        }

        private static void RecordDots(MatchController controller, int count)
        {
            for (int i = 0; i < count; i++)
                controller.RecordDelivery(DeliveryOutcome.DotBall());
        }

        // ---------------------------------------------------------------- setup

        [Fact]
        public void Constructor_ConfiguresFirstInningsRoster()
        {
            MatchController controller = NewMatch();

            Assert.Equal(MatchPhase.Ready, controller.Phase);
            Assert.False(controller.IsSecondInnings);
            Assert.Same(controller.FirstInnings, controller.CurrentInnings);
            Assert.Equal(1, controller.Target); // 0 first-innings runs + 1

            Assert.Equal(1, controller.Players.BattingPlayerIndex);
            Assert.Equal(2, controller.Players.BowlingPlayerIndex);
            Assert.Equal(0, controller.Players.StrikerIndex);
            Assert.Equal(1, controller.Players.NonStrikerIndex);
            Assert.Equal(2, controller.Players.NextBatterIndex);
            Assert.Equal(0, controller.Players.CurrentBowlerIndex);
            Assert.Equal("A. Sher", controller.Players.Striker.Name);
            Assert.Equal("B. Kumar", controller.Players.NonStriker.Name);
            // Player 1 bats first, so the bowler is taken from team 2's bowler lineup.
            Assert.Equal("Z. Halloran", controller.Players.CurrentBowler.Name);

            Assert.Equal(12, controller.BallsRemaining);
            Assert.False(controller.IsOverJustCompleted);
            Assert.Equal(string.Empty, controller.Result);
        }

        [Fact]
        public void DeliveriesBeforeStart_AndDoubleStart_Throw()
        {
            MatchController controller = NewMatch();

            Assert.Throws<System.InvalidOperationException>(
                () => controller.RecordDelivery(DeliveryOutcome.DotBall()));

            controller.StartMatch();
            Assert.Equal(MatchPhase.FirstInnings, controller.Phase);
            Assert.Throws<System.InvalidOperationException>(() => controller.StartMatch());
        }

        [Fact]
        public void StartSecondInnings_BeforeTheBreak_Throws()
        {
            MatchController controller = NewMatch();
            controller.StartMatch();

            Assert.Throws<System.InvalidOperationException>(() => controller.StartSecondInnings());
        }

        // ---------------------------------------------------------------- strike rotation

        [Fact]
        public void OddRunsSwapStrike_EvenRunsDoNot()
        {
            MatchController controller = NewMatch();
            controller.StartMatch();

            controller.RecordDelivery(new DeliveryOutcome(1)); // odd -> swap
            Assert.Equal(1, controller.Players.StrikerIndex);
            Assert.Equal(0, controller.Players.NonStrikerIndex);
            Assert.Equal("B. Kumar", controller.Players.Striker.Name);

            controller.RecordDelivery(new DeliveryOutcome(2)); // even -> no swap
            Assert.Equal(1, controller.Players.StrikerIndex);

            controller.RecordDelivery(new DeliveryOutcome(0)); // no runs -> no swap
            Assert.Equal(1, controller.Players.StrikerIndex);

            controller.RecordDelivery(new DeliveryOutcome(3)); // odd -> swap back
            Assert.Equal(0, controller.Players.StrikerIndex);
            Assert.Equal("A. Sher", controller.Players.Striker.Name);
        }

        [Fact]
        public void RunsRunOnAWide_AlsoRotateStrike()
        {
            MatchController controller = NewMatch();
            controller.StartMatch();

            controller.RecordDelivery(DeliveryOutcome.Wide(1)); // one run run -> odd -> swap
            Assert.Equal(1, controller.Players.StrikerIndex);

            controller.RecordDelivery(DeliveryOutcome.Wide(2)); // two run -> even -> no swap
            Assert.Equal(1, controller.Players.StrikerIndex);

            Assert.Equal(0, controller.FirstInnings.LegalBalls);
        }

        // ---------------------------------------------------------------- over completion

        [Fact]
        public void CompletingOver_DoubleSwapsStrike_RaisesEvent_AndFlagsJustCompleted()
        {
            MatchController controller = NewMatch();
            controller.StartMatch();

            int overEvents = 0;
            int lastOverNumber = -1;
            controller.OverCompleted += n =>
            {
                overEvents++;
                lastOverNumber = n;
            };

            RecordDots(controller, 5);
            Assert.False(controller.IsOverJustCompleted);
            Assert.Equal(0, overEvents);

            controller.RecordDelivery(new DeliveryOutcome(1)); // 6th ball, single

            // Odd run swaps once, the over end swaps again: the original striker is back on strike.
            Assert.Equal(0, controller.Players.StrikerIndex);
            Assert.Equal("A. Sher", controller.Players.Striker.Name);
            Assert.True(controller.IsOverJustCompleted);
            Assert.Equal(1, overEvents);
            Assert.Equal(1, lastOverNumber);

            // The flag describes only the completing delivery.
            controller.RecordDelivery(DeliveryOutcome.DotBall());
            Assert.False(controller.IsOverJustCompleted);
            Assert.Equal(1, overEvents);
        }

        [Fact]
        public void EvenRunsOnLastBall_NonStrikerTakesTheNextOver()
        {
            MatchController controller = NewMatch();
            controller.StartMatch();

            RecordDots(controller, 5);
            controller.RecordDelivery(new DeliveryOutcome(2)); // even -> only the over-end swap

            Assert.Equal(1, controller.Players.StrikerIndex);
            Assert.Equal("B. Kumar", controller.Players.Striker.Name);
            Assert.True(controller.IsOverJustCompleted);
        }

        [Fact]
        public void IllegalDeliveryNeverCompletesAnOver()
        {
            MatchController controller = NewMatch();
            controller.StartMatch();

            int overEvents = 0;
            controller.OverCompleted += _ => overEvents++;

            RecordDots(controller, 5);
            controller.RecordDelivery(DeliveryOutcome.Wide());
            controller.RecordDelivery(DeliveryOutcome.NoBall());

            Assert.Equal(5, controller.FirstInnings.LegalBalls);
            Assert.False(controller.IsOverJustCompleted);
            Assert.Equal(0, overEvents);
        }

        [Fact]
        public void OverCompleted_ReportsEachCompletedOverNumber()
        {
            MatchController controller = NewMatch(overs: 5);
            controller.StartMatch();

            var reported = new System.Collections.Generic.List<int>();
            controller.OverCompleted += reported.Add;

            RecordDots(controller, 12);

            Assert.Equal(new[] { 1, 2 }, reported);
        }

        // ---------------------------------------------------------------- bowler statistics

        [Fact]
        public void MaidenOver_CountsWhenTheOverConcedesNoRuns()
        {
            MatchController controller = NewMatch();
            controller.StartMatch();

            BowlerStats bowler = controller.Players.CurrentBowler;
            Assert.Equal("Z. Halloran", bowler.Name); // team 2 opens the bowling

            RecordDots(controller, 6);

            Assert.Equal(6, bowler.LegalBalls);
            Assert.Equal(0, bowler.RunsConceded);
            Assert.Equal(1, bowler.Maidens);
            Assert.Equal("1.0", bowler.OversDisplay);

            RecordDots(controller, 6);
            Assert.Equal(12, bowler.LegalBalls);
            Assert.Equal(2, bowler.Maidens);
            Assert.Equal("2.0", bowler.OversDisplay);
        }

        [Fact]
        public void OverWithRunsConceded_IsNotAMaiden()
        {
            MatchController controller = NewMatch();
            controller.StartMatch();

            BowlerStats bowler = controller.Players.CurrentBowler;
            controller.RecordDelivery(new DeliveryOutcome(1));
            RecordDots(controller, 5);

            Assert.Equal(6, bowler.LegalBalls);
            Assert.Equal(1, bowler.RunsConceded);
            Assert.Equal(0, bowler.Maidens);
        }

        [Fact]
        public void BowlerCreditedWithWicket_ExceptRunOut()
        {
            MatchController bowled = NewMatch();
            bowled.StartMatch();
            bowled.RecordDelivery(new DeliveryOutcome(0, dismissal: DismissalType.Bowled));
            Assert.Equal(1, bowled.Players.CurrentBowler.Wickets);

            MatchController runOut = NewMatch();
            runOut.StartMatch();
            runOut.RecordDelivery(new DeliveryOutcome(0, dismissal: DismissalType.RunOut));
            Assert.Equal(0, runOut.Players.CurrentBowler.Wickets);
            Assert.Equal(1, runOut.FirstInnings.Wickets);
        }

        // ---------------------------------------------------------------- batting order

        [Fact]
        public void Dismissal_PromotesNextBatterInRosterOrder()
        {
            MatchController controller = NewMatch();
            controller.StartMatch();

            controller.RecordDelivery(new DeliveryOutcome(0, dismissal: DismissalType.Bowled));

            var batters = controller.Players.BattingBatters;
            Assert.True(batters[0].IsOut);
            Assert.Equal(DismissalType.Bowled, batters[0].Dismissal);
            Assert.Equal("Bowled", batters[0].DismissalDescription);

            Assert.Equal(2, controller.Players.StrikerIndex);
            Assert.Equal("R. Iqbal", controller.Players.Striker.Name);
            Assert.False(controller.Players.Striker.IsOut);
            Assert.Equal(3, controller.Players.NextBatterIndex);

            controller.RecordDelivery(new DeliveryOutcome(0, dismissal: DismissalType.Caught));

            Assert.True(batters[2].IsOut);
            Assert.Equal("Caught", batters[2].DismissalDescription);
            Assert.Equal(3, controller.Players.StrikerIndex);
            Assert.Equal("T. Marsh", controller.Players.Striker.Name);
            Assert.Equal(4, controller.Players.NextBatterIndex);
        }

        [Fact]
        public void RunOut_WithNonStrikerAsScorer_DismissesTheNonStriker()
        {
            MatchController controller = NewMatch();
            controller.StartMatch();

            BatterStats nonStriker = controller.Players.NonStriker;
            controller.RecordDelivery(new DeliveryOutcome(
                0,
                dismissal: DismissalType.RunOut,
                scorerName: nonStriker.Name));

            Assert.True(nonStriker.IsOut);
            Assert.Equal(DismissalType.RunOut, nonStriker.Dismissal);
            Assert.False(controller.Players.Striker.IsOut);
            Assert.Equal(0, controller.Players.StrikerIndex);
            Assert.Equal(2, controller.Players.NonStrikerIndex); // promoted into the non-striker slot
            Assert.Equal("R. Iqbal", controller.Players.NonStriker.Name);
            Assert.Equal(1, controller.FirstInnings.Wickets);
        }

        // ---------------------------------------------------------------- innings transition

        [Fact]
        public void StartSecondInnings_FlipsRoles_AndResetsIndices()
        {
            MatchController controller = NewMatch(overs: 1);
            controller.StartMatch();
            RecordDots(controller, 6); // completes the one-over first innings

            Assert.Equal(MatchPhase.InningsBreak, controller.Phase);
            Assert.Equal(1, controller.Players.BattingPlayerIndex);

            controller.StartSecondInnings();

            Assert.True(controller.IsSecondInnings);
            Assert.Equal(MatchPhase.SecondInnings, controller.Phase);
            Assert.Same(controller.SecondInnings, controller.CurrentInnings);

            Assert.Equal(2, controller.Players.BattingPlayerIndex);
            Assert.Equal(1, controller.Players.BowlingPlayerIndex);
            Assert.Equal(0, controller.Players.StrikerIndex);
            Assert.Equal(1, controller.Players.NonStrikerIndex);
            Assert.Equal(2, controller.Players.NextBatterIndex);
            Assert.Equal(0, controller.Players.CurrentBowlerIndex);

            Assert.Equal("C. Rowe", controller.Players.Striker.Name);       // team 2 now bats
            Assert.Equal("T. Marsh", controller.Players.CurrentBowler.Name); // team 1 now bowls
            Assert.Equal(6, controller.BallsRemaining);
            Assert.Equal(0, controller.SecondInnings.LegalBalls);
            Assert.Equal(0, controller.SecondInnings.TotalRuns);
        }

        // ---------------------------------------------------------------- results

        [Fact]
        public void ChaseWin_ReportsWicketsInHand()
        {
            MatchController controller = NewMatch(overs: 1);
            controller.StartMatch();
            for (int i = 0; i < 6; i++)
                controller.RecordDelivery(new DeliveryOutcome(1)); // 6 first-innings runs

            Assert.Equal(MatchPhase.InningsBreak, controller.Phase);
            Assert.Equal(7, controller.Target);

            controller.StartSecondInnings();
            controller.RecordDelivery(new DeliveryOutcome(4));
            controller.RecordDelivery(new DeliveryOutcome(4));

            Assert.Equal(MatchPhase.Completed, controller.Phase);
            Assert.Equal("Chasing team won by 10 wickets.", controller.Result);
        }

        [Fact]
        public void ChaseWin_WithWicketsLost_ReportsRemainingWickets()
        {
            MatchController controller = NewMatch(overs: 1);
            controller.StartMatch();
            for (int i = 0; i < 6; i++)
                controller.RecordDelivery(new DeliveryOutcome(1));
            controller.StartSecondInnings();

            controller.RecordDelivery(new DeliveryOutcome(0, dismissal: DismissalType.Bowled));
            controller.RecordDelivery(new DeliveryOutcome(0, dismissal: DismissalType.Bowled));
            controller.RecordDelivery(new DeliveryOutcome(4));
            controller.RecordDelivery(new DeliveryOutcome(4));

            Assert.Equal(2, controller.SecondInnings.Wickets);
            Assert.Equal(MatchPhase.Completed, controller.Phase);
            Assert.Equal("Chasing team won by 8 wickets.", controller.Result);
        }

        [Fact]
        public void DefendingWin_ReportsMarginInRuns()
        {
            MatchController controller = NewMatch(overs: 1);
            controller.StartMatch();
            for (int i = 0; i < 6; i++)
                controller.RecordDelivery(new DeliveryOutcome(6)); // 36 first-innings runs

            Assert.Equal(MatchPhase.InningsBreak, controller.Phase);
            controller.StartSecondInnings();

            for (int i = 0; i < 5; i++)
                controller.RecordDelivery(new DeliveryOutcome(6)); // 30
            controller.RecordDelivery(DeliveryOutcome.DotBall());

            Assert.Equal(MatchPhase.Completed, controller.Phase);
            Assert.Equal("Defending team won by 6 runs.", controller.Result);
        }

        [Fact]
        public void Tie_ReportsTiedWhenAllowed()
        {
            MatchController controller = NewMatch(overs: 1, allowTie: true);
            controller.StartMatch();
            for (int i = 0; i < 3; i++)
                controller.RecordDelivery(new DeliveryOutcome(6));
            RecordDots(controller, 3); // 18 first-innings runs

            controller.StartSecondInnings();
            for (int i = 0; i < 3; i++)
                controller.RecordDelivery(new DeliveryOutcome(6));
            RecordDots(controller, 3); // 18 second-innings runs

            Assert.Equal(MatchPhase.Completed, controller.Phase);
            Assert.Equal("Match tied.", controller.Result);
        }

        [Fact]
        public void Tie_ReportsLevelWhenTiesAreDisallowed()
        {
            MatchController controller = NewMatch(overs: 1, allowTie: false);
            controller.StartMatch();
            for (int i = 0; i < 3; i++)
                controller.RecordDelivery(new DeliveryOutcome(6));
            RecordDots(controller, 3);

            controller.StartSecondInnings();
            for (int i = 0; i < 3; i++)
                controller.RecordDelivery(new DeliveryOutcome(6));
            RecordDots(controller, 3);

            Assert.Equal(MatchPhase.Completed, controller.Phase);
            Assert.Equal("Match level.", controller.Result);
        }

        // ---------------------------------------------------------------- ball countdown / abandon

        [Fact]
        public void BallsRemaining_CountsDownOnlyOnLegalDeliveries()
        {
            MatchController controller = NewMatch(overs: 2);
            controller.StartMatch();
            Assert.Equal(12, controller.BallsRemaining);

            controller.RecordDelivery(DeliveryOutcome.DotBall());
            Assert.Equal(11, controller.BallsRemaining);

            controller.RecordDelivery(DeliveryOutcome.Wide());
            Assert.Equal(11, controller.BallsRemaining);

            controller.RecordDelivery(DeliveryOutcome.NoBall());
            Assert.Equal(11, controller.BallsRemaining);

            controller.RecordDelivery(new DeliveryOutcome(1));
            Assert.Equal(10, controller.BallsRemaining);
        }

        [Fact]
        public void Abandon_SetsPhase_AndStopsAcceptingDeliveries()
        {
            MatchController controller = NewMatch();
            controller.StartMatch();

            controller.Abandon();

            Assert.Equal(MatchPhase.Abandoned, controller.Phase);
            Assert.Throws<System.InvalidOperationException>(
                () => controller.RecordDelivery(DeliveryOutcome.DotBall()));
        }

        [Fact]
        public void PhaseChanged_FiresForEachTransition()
        {
            MatchController controller = NewMatch(overs: 1);
            var phases = new System.Collections.Generic.List<MatchPhase>();
            controller.PhaseChanged += phases.Add;

            controller.StartMatch();
            RecordDots(controller, 6);

            Assert.Equal(new[] { MatchPhase.FirstInnings, MatchPhase.InningsBreak }, phases);
        }
    }
}
