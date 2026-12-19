using CricketArena.Core;
using Xunit;

namespace CricketGame.Core.Tests
{
    /// <summary>
    /// Dimension-anchored bounds and the boundary rope rule: the wide guide, inner circle and
    /// boundary radii must keep their authored values (they are referenced by the bowler reticle,
    /// fielding placement radii and rope resolution), and BoundaryRules.Resolve must separate
    /// in-play positions from four/six by distance and by whether the ball bounced after the shot.
    /// </summary>
    public class DeliveryProfileBoundsTests
    {
        // ---------------------------------------------------------------- dimensions

        [Fact]
        public void CricketDimensions_KeepTheirAuthoredValues()
        {
            Assert.Equal(20.12f, CricketDimensions.PitchLength);
            Assert.Equal(10.06f, CricketDimensions.HalfPitchLength);
            Assert.Equal(1.22f, CricketDimensions.PoppingCreaseOffset);
            Assert.Equal(0.89f, CricketDimensions.WideGuideOffset);
            Assert.Equal(27.43f, CricketDimensions.InnerCircleRadius);
            Assert.Equal(68f, CricketDimensions.BoundaryRadius);
        }

        [Fact]
        public void CricketDimensions_CreaseAndBallConsistency()
        {
            // Popping creases sit inside the stumps on both ends.
            Assert.True(CricketDimensions.PoppingCreaseOffset < CricketDimensions.HalfPitchLength);
            // The wide guide is a plausible line call: wider than a stump, narrower than the pitch.
            Assert.True(CricketDimensions.WideGuideOffset > CricketDimensions.StumpDiameter);
            Assert.True(CricketDimensions.WideGuideOffset < CricketDimensions.PitchWidth);
            // The ball fits through the wicket gap: stump gap is wider than the ball.
            Assert.True(CricketDimensions.WicketWidth > 2 * CricketDimensions.BallRadius);
        }

        // ---------------------------------------------------------------- boundary rope

        [Fact]
        public void BoundaryResolve_AtThePitch_IsInPlay()
        {
            var result = BoundaryRules.Resolve(
                new UnityEngine.Vector3(0f, 0.2f, 0f), UnityEngine.Vector3.zero, touchedGroundAfterShot: true);
            Assert.Equal(BoundaryResult.InPlay, result);
        }

        [Theory]
        [InlineData(true, BoundaryResult.Four)]
        [InlineData(false, BoundaryResult.Six)]
        public void BoundaryResolve_PastTheRope_FourOrSixByBounce(bool touchedGround, BoundaryResult expected)
        {
            // Straight down +Z, well past the 68 m rope.
            var result = BoundaryRules.Resolve(
                new UnityEngine.Vector3(0f, 1f, 70f), UnityEngine.Vector3.zero, touchedGround);
            Assert.Equal(expected, result);
        }

        [Fact]
        public void BoundaryResolve_JustInsideTheRope_IsInPlay()
        {
            // Within the rope even accounting for the diagonal: distance < 68 m.
            var result = BoundaryRules.Resolve(
                new UnityEngine.Vector3(30f, 1f, 50f), UnityEngine.Vector3.zero, touchedGroundAfterShot: false);
            Assert.Equal(BoundaryResult.InPlay, result);
        }

        [Fact]
        public void BoundaryResolve_DistanceIsMeasuredFromThePitchCenter()
        {
            // The same world point is in play with a distant center but six with the ball
            // beyond the rope relative to a center behind it (67 − 30 = 37 m vs 67 + 2 = 69 m).
            var ball = new UnityEngine.Vector3(67f, 1f, 0f);
            Assert.Equal(
                BoundaryResult.InPlay,
                BoundaryRules.Resolve(ball, new UnityEngine.Vector3(30f, 0f, 0f), false));
            Assert.Equal(
                BoundaryResult.Six,
                BoundaryRules.Resolve(ball, new UnityEngine.Vector3(-2f, 0f, 0f), false));
        }
    }
}
