using System.Reflection;
using CricketGame.Core;
using CricketGame.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace CricketGame.Core.Tests
{
    /// <summary>
    /// EditMode verification for <see cref="CricketCameraDirector"/> and <see cref="CricketMatchCamera"/>:
    /// validates single active camera, single AudioListener, batting head-to-knee frustum framing,
    /// bowling full-body + distant striker framing, state transitions, and player/ground safety bounds.
    /// </summary>
    public class CricketCameraDirectorEditModeTests
    {
        private GameObject host;
        private GameObject mainCamGo;
        private GameObject batterGo;
        private GameObject bowlerGo;
        private GameObject ballGo;
        private CricketCameraDirector director;

        [SetUp]
        public void SetUp()
        {
            mainCamGo = new GameObject("Test Main Camera");
            mainCamGo.tag = "MainCamera";
            mainCamGo.AddComponent<Camera>();
            mainCamGo.AddComponent<AudioListener>();

            batterGo = new GameObject("Test Batter");
            batterGo.transform.position = new Vector3(0.25f, 0.9f, 8.25f);

            bowlerGo = new GameObject("Test Bowler");
            bowlerGo.transform.position = new Vector3(-0.8f, 0.9f, -25.0f);

            ballGo = new GameObject("Test Ball");
            ballGo.transform.position = new Vector3(-0.4f, 1.9f, -10.8f);
            ballGo.AddComponent<SphereCollider>();
            Rigidbody rb = ballGo.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            ballGo.AddComponent<CricketBallActor>();

            host = new GameObject("Test Camera Host");
            director = host.AddComponent<CricketCameraDirector>();
            director.Configure(batterGo.transform, bowlerGo.transform, ballGo.GetComponent<CricketBallActor>());
        }

        [TearDown]
        public void TearDown()
        {
            if (host != null) Object.DestroyImmediate(host);
            if (mainCamGo != null) Object.DestroyImmediate(mainCamGo);
            if (batterGo != null) Object.DestroyImmediate(batterGo);
            if (bowlerGo != null) Object.DestroyImmediate(bowlerGo);
            if (ballGo != null) Object.DestroyImmediate(ballGo);
        }

        [Test]
        public void Awake_BuildsRigs_DisablesForeignCamera_AndKeepsSingleAudioListener()
        {
            Assert.IsTrue(director.RigsBuilt);
            Assert.IsTrue(director.AssertSingleActive());
            Assert.IsFalse(mainCamGo.GetComponent<Camera>().enabled);
            Assert.IsNotNull(director.ActiveCamera);

            AudioListener[] listeners = host.GetComponentsInChildren<AudioListener>(true);
            Assert.AreEqual(0, listeners.Length, "Director rig cameras must never add AudioListeners.");
        }

        [Test]
        public void BattingCamera_FramesHeadToKnee_WithOffsetAndClearPitchView()
        {
            director.SetBattingPerspective(1);
            director.NotifyPhase(DeliveryPhase.BowlerPreparation);
            InvokePrivate(director, "ApplyPreset",
                CricketCameraDirector.CricketCameraPreset.BatsmanPrimary, false, true);

            Camera cam = director.ActiveCamera;
            Assert.IsNotNull(cam);
            cam.aspect = 16f / 9f;

            // Offset laterally from the batter's head, behind and above ground level.
            Assert.Greater(cam.transform.position.z, batterGo.transform.position.z + 2.0f);
            Assert.Greater(Mathf.Abs(cam.transform.position.x - batterGo.transform.position.x), 0.35f);
            Assert.That(cam.transform.position.y, Is.InRange(1.2f, 2.3f));

            // Head (y=1.78) and knee level (y=0.48) project cleanly inside the vertical viewport.
            Vector3 headVp = cam.WorldToViewportPoint(new Vector3(0.25f, 1.78f, 8.25f));
            Vector3 kneeVp = cam.WorldToViewportPoint(new Vector3(0.25f, 0.48f, 8.25f));
            Vector3 bowlerVp = cam.WorldToViewportPoint(new Vector3(-0.8f, 1.0f, -25.0f));

            Assert.Greater(headVp.z, 0f);
            Assert.That(headVp.y, Is.InRange(0.20f, 0.85f), $"Head viewport Y out of range: {headVp.y}");
            Assert.That(kneeVp.y, Is.InRange(0.01f, 0.30f), $"Knee viewport Y out of range: {kneeVp.y}");
            Assert.That(bowlerVp.x, Is.InRange(0.20f, 0.80f), $"Bowler X not framed forward: {bowlerVp.x}");
            Assert.That(bowlerVp.y, Is.InRange(0.20f, 0.75f), $"Bowler Y not framed forward: {bowlerVp.y}");

            Vector3 midBallVp = cam.WorldToViewportPoint(new Vector3(0f, 0.9f, 6.0f));
            Assert.Greater(Mathf.Abs(headVp.x - midBallVp.x), 0.03f, "Incoming ball line should stay visible past the batter.");
        }

        [Test]
        public void HorizonStability_ZeroRollAcross180DegreeTransition()
        {
            director.SetBattingPerspective(2);
            InvokePrivate(director, "ApplyPreset",
                CricketCameraDirector.CricketCameraPreset.BowlerPrimary, false, true);

            director.SetBattingPerspective(1);
            InvokePrivate(director, "ApplyPreset",
                CricketCameraDirector.CricketCameraPreset.BatsmanPrimary, false, false);

            for (int step = 0; step < 12; step++)
            {
                InvokePrivate(director, "SmoothHorizonLockedOrientation",
                    new Vector3(-0.06f, -0.07f, -0.995f), 0.25f);
                FieldInfo rotField = typeof(CricketCameraDirector).GetField("smoothedRotation",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Quaternion rot = (Quaternion)rotField.GetValue(director);
                float roll = Mathf.Abs(Mathf.DeltaAngle(rot.eulerAngles.z, 0f));
                Assert.Less(roll, 0.05f, $"Camera horizon tilted during 180-degree transition: roll={roll}");
            }
        }

        [Test]
        public void BowlingCamera_FramesFullBodyAndDistantBatsmanWithoutOcclusion()
        {
            director.SetBattingPerspective(2);
            director.NotifyPhase(DeliveryPhase.BowlerRunUp);
            InvokePrivate(director, "ApplyPreset",
                CricketCameraDirector.CricketCameraPreset.BowlerPrimary, false, true);

            Camera cam = director.ActiveCamera;
            Assert.IsNotNull(cam);
            cam.aspect = 16f / 9f;

            Assert.AreEqual(CricketCameraDirector.CameraState.Bowling, director.CurrentState);
            Assert.Less(cam.transform.position.z, bowlerGo.transform.position.z - 2.5f);
            Assert.Greater(Mathf.Abs(cam.transform.position.x - bowlerGo.transform.position.x), 0.8f);

            // Bowler shoes (y=0.02) and overhead bowling arm (y=2.2) both inside viewport.
            Vector3 feetVp = cam.WorldToViewportPoint(new Vector3(-0.8f, 0.02f, -25.0f));
            Vector3 armVp = cam.WorldToViewportPoint(new Vector3(-0.8f, 2.2f, -25.0f));
            Vector3 batterVp = cam.WorldToViewportPoint(new Vector3(0.25f, 1.0f, 8.25f));
            Vector3 stumpsVp = cam.WorldToViewportPoint(new Vector3(0f, 0.35f, 10.06f));

            Assert.That(feetVp.y, Is.InRange(0.01f, 0.35f), $"Bowler feet cut off: {feetVp.y}");
            Assert.That(armVp.y, Is.InRange(0.35f, 0.85f), $"Bowler overhead arm cut off: {armVp.y}");
            Assert.That(batterVp.x, Is.InRange(0.25f, 0.75f));
            Assert.That(stumpsVp.x, Is.InRange(0.25f, 0.75f));
            Assert.Greater(Mathf.Abs(batterVp.x - feetVp.x), 0.12f, "Bowler should not overlap the distant batsman horizontally.");
        }

        [Test]
        public void Transitions_CoverIdleBattingBowlingPreviewAndBallTracking()
        {
            director.SetIdle(true);
            Assert.AreEqual(CricketCameraDirector.CameraState.Idle, director.CurrentState);

            director.SetBattingPerspective(1);
            director.NotifyPhase(DeliveryPhase.BowlerPreparation);
            Assert.AreEqual(CricketCameraDirector.CameraState.Batting, director.CurrentState);
            Assert.AreEqual(CricketCameraDirector.CricketCameraPreset.BatsmanPrimary, director.ActivePreset);

            // Bowling preview activates BowlerPrimary during run-up, then returns to batting at release.
            director.SetBowlingPreview(true);
            director.NotifyPhase(DeliveryPhase.BowlerRunUp);
            Assert.AreEqual(CricketCameraDirector.CameraState.Bowling, director.CurrentState);
            Assert.AreEqual(CricketCameraDirector.CricketCameraPreset.BowlerPrimary, director.ActivePreset);

            director.NotifyPhase(DeliveryPhase.BallRelease);
            Assert.AreEqual(CricketCameraDirector.CameraState.Batting, director.CurrentState);

            // Shot transitions into BallTracking.
            CricketBallActor ball = ballGo.GetComponent<CricketBallActor>();
            ball.Hit(new Vector3(-6f, 4f, -24f));
            director.NotifyEvent(CricketCameraDirector.CricketCameraEvent.Shot);
            Assert.AreEqual(CricketCameraDirector.CameraState.BallTracking, director.CurrentState);
            Assert.AreEqual(CricketCameraDirector.CricketCameraPreset.BallTracking, director.ActivePreset);

            // Outcome completion returns to normal batting view.
            director.NotifyPhase(DeliveryPhase.DeliveryOutcomeEvaluated);
            Assert.AreEqual(CricketCameraDirector.CameraState.Batting, director.CurrentState);
            Assert.AreEqual(CricketCameraDirector.CricketCameraPreset.BatsmanPrimary, director.ActivePreset);

            // Bowler perspective transitions naturally to BallTracking on BallRelease.
            director.SetBowlingPreview(false);
            director.SetBattingPerspective(2);
            director.NotifyPhase(DeliveryPhase.BowlerRunUp);
            Assert.AreEqual(CricketCameraDirector.CameraState.Bowling, director.CurrentState);
            ball.ResetForDelivery();
            ball.BeginDelivery(Vector3.right, 0.2f, 0f);
            ball.Bowl(new Vector3(0.2f, -3f, 34f));
            director.NotifyPhase(DeliveryPhase.BallRelease);
            Assert.AreEqual(CricketCameraDirector.CameraState.BallTracking, director.CurrentState);
        }

        [Test]
        public void SafetyClamp_PreventsGroundPenetrationAndPlayerClipping()
        {
            object clamped = InvokePrivate(director, "EnforceSpatialSafety",
                new Vector3(0.25f, 0.1f, 8.25f));
            Vector3 safePos = (Vector3)clamped;

            Assert.GreaterOrEqual(safePos.y, director.minimumCameraHeight);
            float flatDistToBatter = Vector2.Distance(
                new Vector2(safePos.x, safePos.z),
                new Vector2(batterGo.transform.position.x, batterGo.transform.position.z));
            Assert.GreaterOrEqual(flatDistToBatter, director.playerSafetyRadius - 0.01f);
        }

        private static object InvokePrivate(object instance, string methodName, params object[] args)
        {
            MethodInfo method = instance.GetType().GetMethod(
                methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(method, $"Private method '{methodName}' not found.");
            return method.Invoke(instance, args);
        }
    }
}
