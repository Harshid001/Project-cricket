using CricketGame.Gameplay.Bowling;
using NUnit.Framework;
using UnityEngine;

namespace CricketGame.Core.Tests
{
    /// <summary>
    /// Unity EditMode coverage for the ball-delivery parameters. This file lives under Assets/
    /// because <see cref="RuntimeDeliveryParameters"/> needs UnityEngine, so it cannot be part of
    /// the standalone `dotnet test` project. Run it from Unity's Test Runner (EditMode).
    /// </summary>
    public class CricketCoreEditModeTests
    {
        [Test]
        public void ClampToLegal_ClampsPitchLengthIntoLegalRange()
        {
            var tooLong = new RuntimeDeliveryParameters { pitchLengthMeters = 25f, pitchLineMeters = 0f };
            tooLong.ClampToLegal();
            Assert.AreEqual(10.5f, tooLong.pitchLengthMeters, 1e-4f);

            var tooShort = new RuntimeDeliveryParameters { pitchLengthMeters = 0.1f, pitchLineMeters = 0f };
            tooShort.ClampToLegal();
            Assert.AreEqual(0.5f, tooShort.pitchLengthMeters, 1e-4f);
        }

        [Test]
        public void ClampToLegal_ClampsPitchLineIntoLegalRange()
        {
            var offSide = new RuntimeDeliveryParameters { pitchLengthMeters = 5f, pitchLineMeters = 3f };
            offSide.ClampToLegal();
            Assert.AreEqual(0.85f, offSide.pitchLineMeters, 1e-4f);

            var legSide = new RuntimeDeliveryParameters { pitchLengthMeters = 5f, pitchLineMeters = -3f };
            legSide.ClampToLegal();
            Assert.AreEqual(-0.85f, legSide.pitchLineMeters, 1e-4f);
        }

        [Test]
        public void ClampToLegal_LeavesLegalValuesUntouched_AndReturnsItself()
        {
            var parameters = new RuntimeDeliveryParameters
            {
                pitchLengthMeters = 7.25f,
                pitchLineMeters = -0.4f
            };

            RuntimeDeliveryParameters returned = parameters.ClampToLegal();

            Assert.AreSame(parameters, returned);
            Assert.AreEqual(7.25f, parameters.pitchLengthMeters, 1e-4f);
            Assert.AreEqual(-0.4f, parameters.pitchLineMeters, 1e-4f);
        }

        [Test]
        public void BouncePoint_ProjectsPitchLengthBackFromStrikerStumps()
        {
            var parameters = new RuntimeDeliveryParameters
            {
                pitchLengthMeters = 8f,
                pitchLineMeters = 0.35f,
                bounceHeight = 0.7f
            };

            Vector3 bounce = parameters.BouncePoint(strikerStumpZ: 10f);

            Assert.AreEqual(0.35f, bounce.x, 1e-4f);
            Assert.AreEqual(0.7f, bounce.y, 1e-4f);
            Assert.AreEqual(2f, bounce.z, 1e-4f); // 10 - 8
        }

        [Test]
        public void SpeedKph_ConvertsMetersPerSecond()
        {
            var parameters = new RuntimeDeliveryParameters { speedMetersPerSecond = 25f };
            Assert.AreEqual(90f, parameters.SpeedKph, 1e-3f);
        }

        [Test]
        public void SolveReleaseVelocity_UsesTheConfiguredSpeed_ForAReachableTarget()
        {
            var parameters = new RuntimeDeliveryParameters
            {
                speedMetersPerSecond = 20f,
                pitchLengthMeters = 8f,
                pitchLineMeters = 0f,
                bounceHeight = 1f
            };

            Vector3 velocity = parameters.SolveReleaseVelocity(new Vector3(0f, 2f, 0f), strikerStumpZ: 10f);

            // The flat/low-arc solution keeps the set speed and aims down the pitch towards the batter.
            Assert.AreEqual(20f, velocity.magnitude, 1e-2f);
            Assert.Greater(velocity.z, 0f);
            Assert.Less(velocity.y, 0f);
        }
    }
}
