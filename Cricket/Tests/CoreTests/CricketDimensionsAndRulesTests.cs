using CricketGame.Core;
using Xunit;

namespace CricketGame.Core.Tests
{
    /// <summary>
    /// Rule-helper coverage that does not touch the ball simulation: legality of deliveries,
    /// boundary values, innings-completion logic, and free-hit dismissal allowances.
    /// </summary>
    public class CricketDimensionsAndRulesTests
    {
        [Theory]
        [InlineData(ExtraType.None, true)]
        [InlineData(ExtraType.Bye, true)]
        [InlineData(ExtraType.LegBye, true)]
        [InlineData(ExtraType.Penalty, true)]
        [InlineData(ExtraType.Wide, false)]
        [InlineData(ExtraType.NoBall, false)]
        public void IsLegalDelivery_OnlyWidesAndNoBallsAreIllegal(ExtraType extra, bool expected)
        {
            Assert.Equal(expected, CricketRules.IsLegalDelivery(extra));
        }

        [Theory]
        [InlineData(true, 4)]
        [InlineData(false, 6)]
        public void BoundaryRuns_IsFourWhenBallTouchesGround(bool touchedGroundAfterBat, int expected)
        {
            Assert.Equal(expected, CricketRules.BoundaryRuns(touchedGroundAfterBat));
        }

        [Fact]
        public void IsInningsComplete_NullScorecard_IsComplete()
        {
            Assert.True(CricketRules.IsInningsComplete(null, 20, 10));
        }

        [Fact]
        public void IsInningsComplete_LiveInnings_IsNotComplete()
        {
            var scorecard = new InningsScorecard();
            scorecard.Record(new DeliveryOutcome(1));
            scorecard.Record(DeliveryOutcome.DotBall());

            Assert.False(CricketRules.IsInningsComplete(scorecard, 20, 10));
        }

        [Fact]
        public void IsInningsComplete_AllOut_IsComplete()
        {
            var scorecard = new InningsScorecard();
            scorecard.Record(new DeliveryOutcome(0, dismissal: DismissalType.Bowled));
            scorecard.Record(new DeliveryOutcome(0, dismissal: DismissalType.Bowled));

            Assert.True(CricketRules.IsInningsComplete(scorecard, 20, 2));
            Assert.False(CricketRules.IsInningsComplete(scorecard, 20, 3));
        }

        [Fact]
        public void IsInningsComplete_OversBowled_IsComplete()
        {
            var scorecard = new InningsScorecard();
            for (int i = 0; i < 6; i++)
                scorecard.Record(DeliveryOutcome.DotBall());

            Assert.True(CricketRules.IsInningsComplete(scorecard, 1, 10));
            Assert.False(CricketRules.IsInningsComplete(scorecard, 2, 10));
        }

        [Fact]
        public void IsInningsComplete_WidesAndNoBallsDoNotCompleteOvers()
        {
            var scorecard = new InningsScorecard();
            for (int i = 0; i < 6; i++)
                scorecard.Record(DeliveryOutcome.Wide());
            for (int i = 0; i < 6; i++)
                scorecard.Record(DeliveryOutcome.NoBall());

            Assert.False(CricketRules.IsInningsComplete(scorecard, 1, 10));
        }

        [Fact]
        public void IsInningsComplete_ZeroLimits_NeverComplete()
        {
            var scorecard = new InningsScorecard();
            for (int i = 0; i < 6; i++)
                scorecard.Record(DeliveryOutcome.DotBall());

            Assert.False(CricketRules.IsInningsComplete(scorecard, 0, 0));
        }

        [Theory]
        [InlineData(DismissalType.RunOut, true)]
        [InlineData(DismissalType.ObstructingTheField, true)]
        [InlineData(DismissalType.RetiredOut, true)]
        [InlineData(DismissalType.None, false)]
        [InlineData(DismissalType.Bowled, false)]
        [InlineData(DismissalType.Caught, false)]
        [InlineData(DismissalType.LegBeforeWicket, false)]
        [InlineData(DismissalType.Stumped, false)]
        [InlineData(DismissalType.HitWicket, false)]
        public void IsDismissalAllowedOnFreeHit_OnlyRunOutFamilyStands(DismissalType dismissal, bool expected)
        {
            Assert.Equal(expected, CricketRules.IsDismissalAllowedOnFreeHit(dismissal));
        }
    }
}
