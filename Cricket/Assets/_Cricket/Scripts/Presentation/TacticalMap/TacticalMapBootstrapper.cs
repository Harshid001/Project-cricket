using CricketGame.Core;
using CricketGame.Gameplay;
using CricketGame.Gameplay.Fielding;
using CricketGame.Presentation;
using UnityEngine;

namespace CricketGame.Presentation.TacticalMap
{
    /// <summary>
    /// One-component installer for the whole tactical map system. Drop this on any object
    /// in the match scene (or let CricketStadiumMatchController add it at runtime) and it
    /// builds the TacticalMapSystem hierarchy, auto-wiring every reference from the
    /// existing setup: Wicket_Striker/Wicket_Bowler wickets, the CricketBallActor ball,
    /// the CricketCameraDirector gameplay cameras, batter/bowler/non-striker transforms,
    /// and the FieldingManager's keeper and fielders. No manual Inspector assignment.
    ///
    /// Player registration reconciles periodically so fielders spawned mid-match
    /// (e.g. at innings change) are picked up automatically.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class TacticalMapBootstrapper : MonoBehaviour
    {
        [Header("Optional overrides (leave null to auto-wire)")]
        [SerializeField] private CricketStadiumMatchController matchController;

        [Header("Behaviour")]
        [Tooltip("Keep the glowing ball indicator visible even in gameplay view.")]
        [SerializeField] private bool keepBallIndicatorInGameplayView = false;

        private Transform systemRoot;
        private TacticalCameraController tacticalCamera;
        private BallTrackingSystem ballTracker;
        private PlayerPositionTracker playerTracker;
        private CricketPitchVisualizer pitchVisualizer;
        private CameraSwitcher cameraSwitcher;

        private Transform pitchCenterAnchor;
        private Transform trackedBall;
        private Rigidbody trackedBallBody;
        private float nextReconcileTime;
        private bool wired;
        private bool referencesWired;

        private void Awake()
        {
            BuildSystem();
        }

        private void Update()
        {
            if (!wired) return;

            // The stadium (and its wickets) is built at runtime by the match controller,
            // possibly after this component's Awake — retry wiring until it lands.
            if (!referencesWired)
            {
                WireReferences();
            }

            // Ball may be (re)spawned lazily by the match controller; keep tracking the live one.
            ReconcileBall();

            // Reconcile player registration once a second (fielders spawn at innings setup).
            if (Time.unscaledTime >= nextReconcileTime)
            {
                nextReconcileTime = Time.unscaledTime + 1f;
                ReconcilePlayers();
            }
        }

        private void BuildSystem()
        {
            if (matchController == null)
                matchController = FindAnyObjectByType<CricketStadiumMatchController>();

            systemRoot = new GameObject("TacticalMapSystem").transform;

            // --- Tactical camera (starts disabled so CricketCameraDirector's
            //     DisableForeignSceneCameras at Awake ignores it).
            var cameraObject = new GameObject("TacticalOverviewCamera");
            cameraObject.transform.SetParent(systemRoot, false);
            var camera = cameraObject.AddComponent<Camera>();
            camera.enabled = false;
            tacticalCamera = cameraObject.AddComponent<TacticalCameraController>();

            // --- Ball tracker.
            var trackerObject = new GameObject("BallTracker");
            trackerObject.transform.SetParent(systemRoot, false);
            ballTracker = trackerObject.AddComponent<BallTrackingSystem>();

            // --- Player tracker.
            var playerTrackerObject = new GameObject("PlayerTracker");
            playerTrackerObject.transform.SetParent(systemRoot, false);
            playerTracker = playerTrackerObject.AddComponent<PlayerPositionTracker>();

            // --- Pitch visualizer.
            var pitchObject = new GameObject("PitchVisualizer");
            pitchObject.transform.SetParent(systemRoot, false);
            pitchVisualizer = pitchObject.AddComponent<CricketPitchVisualizer>();

            // --- Switcher.
            var switcherObject = new GameObject("CameraSwitcher");
            switcherObject.transform.SetParent(systemRoot, false);
            cameraSwitcher = switcherObject.AddComponent<CameraSwitcher>();

            // --- UI.
            var uiObject = new GameObject("TacticalHUD");
            uiObject.transform.SetParent(systemRoot, false);
            uiObject.AddComponent<TacticalMapUI>();

            WireReferences();
            wired = true;

            ReconcileBall();
            ReconcilePlayers();
        }

        private void WireReferences()
        {
            // Wickets: the generated stadium names them Wicket_Striker / Wicket_Bowler.
            Transform strikerWicket = FindWicket(WicketActor.StrikerObjectName);
            Transform bowlerWicket = FindWicket(WicketActor.BowlerObjectName);

            // Both wickets must exist (stadium built) before wiring can complete.
            if (strikerWicket == null || bowlerWicket == null)
                return;

            referencesWired = true;

            tacticalCamera.SetPitchBounds(strikerWicket, bowlerWicket);

            // Boundary radius follows the director's own setting so the drawn rope
            // matches the gameplay boundary rules.
            var director = FindAnyObjectByType<CricketCameraDirector>();
            float boundaryRadius = director != null ? director.boundaryRadius : 68f;

            // Pitch-center anchor for boundary distance checks.
            var anchorObject = new GameObject("PitchCenterAnchor");
            anchorObject.transform.SetParent(systemRoot, false);
            if (strikerWicket != null && bowlerWicket != null)
                anchorObject.transform.position = (strikerWicket.position + bowlerWicket.position) * 0.5f;
            pitchCenterAnchor = anchorObject.transform;

            pitchVisualizer.Initialize(strikerWicket, bowlerWicket, boundaryRadius);

            ballTracker.Initialize(tacticalCamera, pitchCenterAnchor, boundaryRadius);
            playerTracker.Initialize(tacticalCamera);

            cameraSwitcher.Initialize(
                director,
                tacticalCamera,
                ballTracker,
                playerTracker,
                pitchVisualizer,
                keepBallIndicatorInGameplayView);
        }

        private void ReconcileBall()
        {
            if (matchController == null) return;

            CricketBallActor actor = matchController.CurrentBall;
            if (actor == null) return;
            if (actor.transform == trackedBall && trackedBallBody != null) return;

            trackedBall = actor.transform;
            trackedBallBody = actor.GetComponent<Rigidbody>();
            tacticalCamera.SetBallTarget(trackedBall);
            ballTracker.BindBall(trackedBall, trackedBallBody);
        }

        private void ReconcilePlayers()
        {
            if (matchController == null || playerTracker == null) return;

            if (matchController.batter != null)
                playerTracker.RegisterPlayer("BAT", CricketPlayerRole.Striker, matchController.batter);
            if (matchController.bowler != null)
                playerTracker.RegisterPlayer("BWL", CricketPlayerRole.Bowler, matchController.bowler);
            if (matchController.nonStriker != null)
                playerTracker.RegisterPlayer("NS", CricketPlayerRole.NonStriker, matchController.nonStriker);

            var fielding = FindAnyObjectByType<FieldingManager>();
            if (fielding == null) return;

            if (fielding.Keeper != null)
                playerTracker.RegisterPlayer("WK", CricketPlayerRole.Wicketkeeper, fielding.Keeper.transform);

            var fielders = fielding.Fielders;
            for (int i = 0; i < fielders.Count; i++)
            {
                var fielder = fielders[i];
                if (fielder != null)
                    playerTracker.RegisterPlayer("FLD", CricketPlayerRole.Fielder, fielder.transform);
            }
        }

        private static Transform FindWicket(string objectName)
        {
            GameObject found = GameObject.Find(objectName);
            if (found != null) return found.transform;

            // Fall back to a WicketActor at either end (stadium may rename roots).
            var actors = FindObjectsByType<WicketActor>();
            foreach (var actor in actors)
            {
                if (actor != null && actor.name.Contains(objectName))
                    return actor.transform;
            }
            return null;
        }

        /// <summary>
        /// Auto-installs the tactical map in any scene that runs a match, so no manual
        /// scene setup is required. Skips scenes without a CricketStadiumMatchController
        /// and never duplicates an existing bootstrapper.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInstall()
        {
            if (FindAnyObjectByType<TacticalMapBootstrapper>() != null) return;
            if (FindAnyObjectByType<CricketStadiumMatchController>() == null) return;

            var installer = new GameObject("TacticalMapInstaller");
            installer.AddComponent<TacticalMapBootstrapper>();
        }
    }
}
