using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using CricketGame.Core;

namespace CricketGame.Presentation
{
    /// <summary>
    /// Centralized multi-rig camera director for the match. Creates one child Camera per
    /// preset on <see cref="Awake"/> (all disabled except the active one) and drives smooth,
    /// broadcast-style transitions across <see cref="CameraState"/> modes (Idle, Batting,
    /// Bowling, BallTracking) and <see cref="CricketCameraPreset"/> views in
    /// <see cref="LateUpdate"/> so player and ball positions are always current.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class CricketCameraDirector : MonoBehaviour
    {
        // ------------------------------------------------------------------- Enums

        public enum CameraState
        {
            Idle,
            Batting,
            Bowling,
            BallTracking
        }

        public enum CricketCameraPreset
        {
            BatsmanPrimary,
            BowlerPrimary,
            WideStadium,
            SideView,
            BallTracking,
            Boundary,
            Replay,
            Broadcast
        }

        public enum CricketCameraEvent
        {
            BeforeDelivery,
            DuringRunUp,
            BallRelease,
            Shot,
            Impact,
            ApproachingBoundary,
            Wicket,
            BetweenDeliveries
        }

        // ------------------------------------------------------------------- Tuning

        [Header("Transitions")]
        [SerializeField, Min(0.1f), Tooltip("SmoothDamp/Slerp rate between preset poses. Higher = snappier hand-off.")]
        public float transitionSpeed = 4.2f;

        [Header("Camera settings")]
        [SerializeField, Range(20f, 90f)] public float defaultFieldOfView = 52f;
        [SerializeField, Min(0.01f)] public float nearClipPlane = 0.1f;
        [SerializeField, Min(40f)] public float farClipPlane = 400f;

        [Header("Batting camera framing (heights relative to player feet)")]
        [SerializeField, Min(0.5f), Tooltip("Camera height above the ground/feet level (m). Frames the batter from head to knee level.")]
        public float battingCamHeight = 1.82f;
        [SerializeField, Min(0.5f), Tooltip("Distance behind the striker along the pitch axis (m).")]
        public float battingCamBehind = 2.55f;
        [SerializeField, Tooltip("Lateral offset from the batter's line (m); + is leg side (+X). Keeps the batter slightly off-centre so the incoming ball line stays visible.")]
        public float battingCamSide = 0.75f;
        [SerializeField, Range(30f, 75f), Tooltip("Field of view for the batting view — frames head-to-knee while keeping pitch and bowler crisp.")]
        public float battingCamFov = 38f;
        [SerializeField, Range(0f, 1f), Tooltip("Fraction of the batter's lateral shuffle that blends into the camera offset (0 = locked, 1 = full follow).")]
        public float battingLateralFollow = 0.48f;
        [SerializeField, Range(0f, 1f), Tooltip("Fraction of the batter's crease depth movement that blends into the camera offset during a delivery.")]
        public float battingDepthFollow = 0.45f;
        [SerializeField, Range(0f, 1f), Tooltip("Max weight of the incoming ball in the batting camera's aim during flight toward the striker.")]
        public float battingBallAimWeight = 0.36f;

        [Header("Bowler camera framing (heights relative to player feet)")]
        [SerializeField, Min(0.5f), Tooltip("Camera height above ground/feet level (m) — frames the bowler's full body and distant batter.")]
        public float bowlerCamHeight = 1.95f;
        [SerializeField, Min(0.5f), Tooltip("Distance behind the bowler along the run-up direction (m).")]
        public float bowlerCamBehind = 3.65f;
        [SerializeField, Min(0f), Tooltip("Lateral offset from the run-up corridor (m); keeps the bowler from blocking the batter and ball.")]
        public float bowlerCamSide = 1.3f;
        [SerializeField, Range(30f, 80f), Tooltip("Field of view for the bowler follow cam — wide enough for full body plus clear distant batsman/wicket.")]
        public float bowlerCamFov = 44f;
        [SerializeField, Min(1f), Tooltip("Smoothing rate for the bowler follow cam during the run-up (higher trails less).")]
        public float bowlerFollowSpeed = 7.0f;
        [SerializeField, Tooltip("When true, batting perspective temporarily switches to the bowler camera during run-up before returning for delivery.")]
        public bool bowlingPreviewDuringRunUp;

        [Header("Ball tracking and safety")]
        [SerializeField, Min(0.5f), Tooltip("Minimum seconds the shot-follow chase cam holds before returning to the gameplay view.")]
        public float shotFollowDuration = 2.4f;
        [SerializeField, Min(0.5f), Tooltip("Maximum seconds the shot-follow cam can extend on long boundary hits.")]
        public float maxShotFollowDuration = 4.2f;
        [SerializeField, Min(1f), Tooltip("Responsive smoothing rate while actively tracking the ball.")]
        public float ballTrackingSpeed = 8.5f;
        [SerializeField, Min(0.1f), Tooltip("Floor for the smoothed camera height (m) — prevents dipping into the turf.")]
        public float minimumCameraHeight = 0.85f;
        [SerializeField, Min(0.4f), Tooltip("Horizontal collision clearance radius (m) kept around player models.")]
        public float playerSafetyRadius = 1.15f;
        [SerializeField, Min(20f), Tooltip("Maximum horizontal radius (m) from pitch center so the camera stays inside the stadium bowl.")]
        public float stadiumSafetyRadius = 72.5f;

        [Header("Invariants")]
        [SerializeField, Tooltip("When true (default), the single-active-camera invariant applies strictly to this " +
            "director's own rig set; foreign cameras (e.g. CricketMatchCamera) are never disabled after Awake. When false, the " +
            "director additionally disables other enabled cameras whenever it switches its active rig.")]
        public bool enforceExclusiveInRigsOnly = true;

        [SerializeField, Tooltip("When true (default), the director takes over rendering at Awake by disabling any " +
            "enabled scene camera it does not own (e.g. the template Main Camera), so exactly one camera renders " +
            "from the first frame. Cameras supplied via rigCameras count as owned.")]
        public bool takeoverSceneCamera = true;

        [Header("Boundary")]
        [SerializeField, Min(20f)] public float boundaryRadius = 68f;

        [Header("Optional rig overrides")]
        [Tooltip("Leave empty to auto-create one child Camera per preset. If supplied, order must match the " +
            "CricketCameraPreset enum and the array should hold one camera per preset.")]
        [SerializeField] public Camera[] rigCameras;

        // ------------------------------------------------------------------- Targets

        private Transform striker;
        private Transform bowler;
        private Transform nonStriker;
        private Transform wicketkeeper;
        private CricketBallActor ball;

        // ------------------------------------------------------------------- State

        private Camera[] rigByPreset;       // indexed by (int)CricketCameraPreset
        private int activePreset = (int)CricketCameraPreset.Broadcast;
        private CameraState currentState = CameraState.Idle;
        private bool manualOverrideActive;
        private bool isIdleMatchState;
        private bool rigsBuilt;

        /// <summary>Player index (1 or 2) treated as the local player. 1 bats first.</summary>
        private int localPlayerIndex = 1;

        // Temporary, event-driven beats.
        private float wicketReplayTimer;
        private CricketCameraPreset presetBeforeWicketFlash = CricketCameraPreset.Broadcast;
        private bool boundaryWatchActive;

        // Optional external celebration override (e.g. CricketCinematicCameraRig), smoothly blended.
        private bool hasCinematicOverride;
        private Vector3 cinematicOverridePosition;
        private Vector3 cinematicOverrideLookAt;
        private float cinematicOverrideFov;

        // Smoothed pose shared by the rigs (only the active rig renders).
        private Vector3 smoothedPosition;
        private Quaternion smoothedRotation = Quaternion.identity;
        private Quaternion smoothedYawRotation = Quaternion.identity;
        private float smoothedPitchDegrees;
        private float smoothedFieldOfView;
        private Vector3 positionVelocity;
        private bool smoothedPoseValid;
        private float presetEntryBlendTimer;

        // Ball velocity estimation fallback (ball without a Rigidbody) + smoothed horizontal travel direction.
        private Vector3 lastBallPosition;
        private bool hasLastBallPosition;
        private Vector3 smoothedBallTravelDir = Vector3.forward;
        private bool hasSmoothedTravelDir;

        // Replay orbit.
        private float replayOrbitAngle;

        // Shot-follow return timers.
        private float shotFollowTimer;
        private float shotFollowMaxTimer;

        // Stored anchor for batting lateral/depth follow (smoothly updated in prep, anchored during delivery).
        private Vector3 strikerAnchorAtDelivery;
        private bool hasStrikerAnchor;
        private bool deliveryInFlightOrRunUp;

        // ------------------------------------------------------------------- Public API

        /// <summary>High-level camera state (Idle, Batting, Bowling, BallTracking).</summary>
        public CameraState CurrentState => currentState;

        /// <summary>The preset the director is currently driving (manual override included).</summary>
        public CricketCameraPreset ActivePreset => (CricketCameraPreset)activePreset;

        /// <summary>Whether the bowling preview camera activates during the run-up when batting.</summary>
        public bool BowlingPreviewActive => bowlingPreviewDuringRunUp;

        /// <summary>True once <see cref="Awake"/> has built (or accepted overrides for) the rig set.</summary>
        public bool RigsBuilt => rigsBuilt;

        /// <summary>True while a manual <see cref="SetPreset"/> / <see cref="CyclePreset"/> lock is held.</summary>
        public bool ManualOverrideActive => manualOverrideActive;

        /// <summary>
        /// The single enabled camera of this director's rig set. If none is enabled
        /// (e.g. before Awake), falls back to the first enabled scene camera so callers
        /// always have something usable. Never null unless the scene has no camera.
        /// </summary>
        public Camera ActiveCamera
        {
            get
            {
                if (rigsBuilt && rigByPreset != null && activePreset >= 0 && activePreset < rigByPreset.Length)
                {
                    Camera active = rigByPreset[activePreset];
                    if (active != null && active.enabled)
                        return active;
                }

                Camera[] all = Camera.allCameras;
                for (int i = 0; i < all.Length; i++)
                {
                    Camera cam = all[i];
                    if (cam == null || !cam.enabled)
                        continue;
                    if (rigsBuilt && IsRigCamera(cam))
                        continue;
                    return cam;
                }
                return null;
            }
        }

        /// <summary>
        /// Wire the live targets. All parameters are optional / nullable; a null target
        /// leaves that preset on its static fallback pose (never throws).
        /// </summary>
        public void Configure(Transform striker, Transform bowler, CricketBallActor ball)
        {
            this.striker = striker;
            this.bowler = bowler;
            this.ball = ball;
            hasLastBallPosition = false;
            hasSmoothedTravelDir = false;
            if (ball != null && ball.transform != null)
                lastBallPosition = ball.transform.position;
            if (!hasStrikerAnchor && striker != null)
                CaptureStrikerAnchor();
        }

        /// <summary>
        /// Register secondary players near the pitch so transition and ball-tracking cameras
        /// also avoid clipping through the non-striker and wicketkeeper.
        /// </summary>
        public void SetSecondaryPlayers(Transform nonStriker, Transform wicketkeeper)
        {
            this.nonStriker = nonStriker;
            this.wicketkeeper = wicketkeeper;
        }

        /// <summary>Enable or disable showing the bowling run-up preview when batting.</summary>
        public void SetBowlingPreview(bool enabled)
        {
            bowlingPreviewDuringRunUp = enabled;
        }

        /// <summary>
        /// Transition into or out of Idle stadium framing (e.g. pre-match menu, innings break,
        /// or completed match). Ignored while manual preset override is held.
        /// </summary>
        public void SetIdle(bool idle)
        {
            isIdleMatchState = idle;
            if (manualOverrideActive)
                return;

            if (idle)
            {
                shotFollowTimer = 0f;
                shotFollowMaxTimer = 0f;
                deliveryInFlightOrRunUp = false;
                ApplyPreset(CricketCameraPreset.Broadcast, fromManual: false, snap: false);
                currentState = CameraState.Idle;
            }
            else
            {
                ApplyPreset(DefaultPresetForPerspective(), fromManual: false, snap: false);
            }
        }

        /// <summary>
        /// Feed an external celebration pose (used by <c>CricketCinematicCameraRig</c>) so it
        /// interpolates smoothly through the director's damp/slerp state without fighting it.
        /// </summary>
        public void SetCinematicOverride(Vector3 position, Vector3 lookAt, float fov)
        {
            hasCinematicOverride = true;
            cinematicOverridePosition = position;
            cinematicOverrideLookAt = lookAt;
            cinematicOverrideFov = fov;
        }

        /// <summary>Release any active external celebration pose override.</summary>
        public void ClearCinematicOverride()
        {
            hasCinematicOverride = false;
        }

        /// <summary>Lock a preset manually. Sticks until <see cref="ClearManualOverride"/>.</summary>
        public void SetPreset(CricketCameraPreset preset)
        {
            ApplyPreset(preset, fromManual: true, snap: false);
        }

        /// <summary>Release the manual lock; the default for the local perspective resumes.</summary>
        public void ClearManualOverride()
        {
            manualOverrideActive = false;
            if (isIdleMatchState)
            {
                ApplyPreset(CricketCameraPreset.Broadcast, fromManual: false, snap: false);
                currentState = CameraState.Idle;
            }
            else
            {
                ApplyPreset(DefaultPresetForPerspective(), fromManual: false, snap: false);
            }
        }

        /// <summary>
        /// Which role (1 or 2) is local. Player 1 is treated as the batting side;
        /// player 2 as the bowling side. Drives the default preset choice.
        /// </summary>
        public void SetBattingPerspective(int playerIndex)
        {
            localPlayerIndex = playerIndex == 1 ? 1 : 2;
            if (!manualOverrideActive && wicketReplayTimer <= 0f && !isIdleMatchState)
                ApplyPreset(DefaultPresetForPerspective(), fromManual: false, snap: false);
        }

        /// <summary>
        /// Automatic phase -> camera mapping. Ignored while a manual override is held or
        /// a wicket replay flash is running.
        /// </summary>
        public void NotifyPhase(DeliveryPhase phase)
        {
            if (phase == DeliveryPhase.BowlerPreparation)
            {
                isIdleMatchState = false;
                deliveryInFlightOrRunUp = false;
                boundaryWatchActive = false;
                shotFollowTimer = 0f;
                shotFollowMaxTimer = 0f;
                hasSmoothedTravelDir = false;
                CaptureStrikerAnchor();
            }
            else if (phase == DeliveryPhase.BowlerRunUp)
            {
                isIdleMatchState = false;
                deliveryInFlightOrRunUp = true;
                CaptureStrikerAnchor();
                shotFollowTimer = 0f;
                shotFollowMaxTimer = 0f;
            }
            else if (phase == DeliveryPhase.BallRelease)
            {
                isIdleMatchState = false;
                deliveryInFlightOrRunUp = true;
                hasSmoothedTravelDir = false;
                SeedBallTravelDirection();
            }
            else if (phase == DeliveryPhase.DeliveryOutcomeEvaluated ||
                     phase == DeliveryPhase.ResetForNextDelivery)
            {
                deliveryInFlightOrRunUp = false;
            }

            if (manualOverrideActive || wicketReplayTimer > 0f)
                return;

            // Keep the post-shot follow active across ContactResolved -> FieldingAndRunning
            // while the shot-follow window is still running (even if the ball slows on turf).
            if ((phase == DeliveryPhase.ContactResolved || phase == DeliveryPhase.FieldingAndRunning) &&
                (shotFollowTimer > 0f || (ball != null && ball.HasBeenHit)))
            {
                if (shotFollowTimer <= 0f)
                {
                    shotFollowTimer = shotFollowDuration;
                    shotFollowMaxTimer = maxShotFollowDuration;
                }
                if (activePreset != (int)CricketCameraPreset.BallTracking)
                    ApplyPreset(CricketCameraPreset.BallTracking, fromManual: false, snap: false);
                return;
            }

            CricketCameraPreset next = phase switch
            {
                DeliveryPhase.BowlerPreparation => DefaultPresetForPerspective(),
                DeliveryPhase.BowlerRunUp => DefaultDeliveryApproachPreset(),
                DeliveryPhase.BallRelease => DefaultBallFlightPreset(),
                DeliveryPhase.BallInFlight => DefaultBallFlightPreset(),
                DeliveryPhase.BatsmanReaction => DefaultBallFlightPreset(),
                DeliveryPhase.BatSwing => LocalPlayerBats ? CricketCameraPreset.BatsmanPrimary : DefaultBallFlightPreset(),
                DeliveryPhase.ContactResolved => CricketCameraPreset.BallTracking,
                DeliveryPhase.FieldingAndRunning => CricketCameraPreset.BallTracking,
                DeliveryPhase.DeliveryOutcomeEvaluated => DefaultPresetForPerspective(),
                DeliveryPhase.ReplayOrCelebration => DefaultPresetForPerspective(),
                DeliveryPhase.ResetForNextDelivery => DefaultPresetForPerspective(),
                _ => DefaultPresetForPerspective()
            };

            if ((int)next == activePreset)
                return;

            if (next == CricketCameraPreset.BallTracking && ball != null && ball.HasBeenHit)
            {
                shotFollowTimer = shotFollowDuration;
                shotFollowMaxTimer = maxShotFollowDuration;
            }

            // All transitions use smooth interpolation (no abrupt cut on ball release or shot).
            ApplyPreset(next, fromManual: false, snap: false);
        }

        /// <summary>
        /// Event-driven cuts. <paramref name="evt"/> is the <see cref="CricketCameraEvent"/>
        /// raised by the match coordinator. Wicket forces a short Replay flash; events
        /// during the flash are ignored except another Wicket (which restarts it).
        /// </summary>
        public void NotifyEvent(CricketCameraEvent evt)
        {
            if (wicketReplayTimer > 0f && evt != CricketCameraEvent.Wicket)
                return;

            switch (evt)
            {
                case CricketCameraEvent.BeforeDelivery:
                    isIdleMatchState = false;
                    deliveryInFlightOrRunUp = false;
                    boundaryWatchActive = false;
                    shotFollowTimer = 0f;
                    shotFollowMaxTimer = 0f;
                    hasSmoothedTravelDir = false;
                    CaptureStrikerAnchor();
                    if (!manualOverrideActive)
                        ApplyPreset(DefaultPresetForPerspective(), fromManual: false, snap: false);
                    break;

                case CricketCameraEvent.DuringRunUp:
                    isIdleMatchState = false;
                    deliveryInFlightOrRunUp = true;
                    if (!manualOverrideActive)
                        ApplyPreset(DefaultDeliveryApproachPreset(), fromManual: false, snap: false);
                    break;

                case CricketCameraEvent.BallRelease:
                    isIdleMatchState = false;
                    deliveryInFlightOrRunUp = true;
                    hasSmoothedTravelDir = false;
                    SeedBallTravelDirection();
                    if (!manualOverrideActive)
                        ApplyPreset(DefaultBallFlightPreset(), fromManual: false, snap: false);
                    break;

                case CricketCameraEvent.Shot:
                    deliveryInFlightOrRunUp = true;
                    if (!manualOverrideActive)
                    {
                        shotFollowTimer = shotFollowDuration;
                        shotFollowMaxTimer = maxShotFollowDuration;
                        SeedBallTravelDirection();
                        ApplyPreset(CricketCameraPreset.BallTracking, fromManual: false, snap: false);
                    }
                    break;

                case CricketCameraEvent.Impact:
                    boundaryWatchActive = false;
                    if (!manualOverrideActive)
                    {
                        shotFollowTimer = shotFollowDuration;
                        shotFollowMaxTimer = maxShotFollowDuration;
                        ApplyPreset(CricketCameraPreset.BallTracking, fromManual: false, snap: false);
                    }
                    break;

                case CricketCameraEvent.ApproachingBoundary:
                    if (!manualOverrideActive)
                    {
                        boundaryWatchActive = true;
                        ApplyPreset(CricketCameraPreset.Boundary, fromManual: false, snap: false);
                    }
                    break;

                case CricketCameraEvent.Wicket:
                    if (wicketReplayTimer <= 0f)
                        presetBeforeWicketFlash = DefaultPresetForPerspective();
                    // Keep the wicket flash within the match outcome pause (~1.8s) so
                    // the next ball's preparation always begins in the gameplay camera.
                    wicketReplayTimer = 1.65f;
                    shotFollowTimer = 0f;
                    shotFollowMaxTimer = 0f;
                    replayOrbitAngle = 0f;
                    ApplyPreset(CricketCameraPreset.Replay, fromManual: false, snap: false);
                    break;

                case CricketCameraEvent.BetweenDeliveries:
                    deliveryInFlightOrRunUp = false;
                    boundaryWatchActive = false;
                    shotFollowTimer = 0f;
                    shotFollowMaxTimer = 0f;
                    if (!manualOverrideActive)
                        ApplyPreset(DefaultPresetForPerspective(), fromManual: false, snap: false);
                    break;
            }
        }

        /// <summary>
        /// Advance to the next preset in enum order and lock it (manual override on).
        /// Wire 1..6 / V keys to this; the director never polls the keyboard itself.
        /// </summary>
        public void CyclePreset()
        {
            int count = System.Enum.GetValues(typeof(CricketCameraPreset)).Length;
            ApplyPreset((CricketCameraPreset)((activePreset + 1) % count), fromManual: true, snap: false);
        }

        /// <summary>
        /// Validation hook for tests/logs: true when exactly one of this director's own
        /// rig cameras is enabled and it is the active preset's camera. Logs on failure.
        /// </summary>
        public bool AssertSingleActive()
        {
            if (!rigsBuilt || rigByPreset == null)
                return true;

            int enabledCount = 0;
            int enabledIndex = -1;
            for (int i = 0; i < rigByPreset.Length; i++)
            {
                if (rigByPreset[i] == null || !rigByPreset[i].enabled)
                    continue;
                enabledCount++;
                enabledIndex = i;
            }

            bool valid = enabledCount == 1 && enabledIndex == activePreset;
            if (!valid)
            {
                Debug.LogErrorFormat(
                    "[CricketCameraDirector] Single-active invariant violated: {0} rig camera(s) enabled, " +
                    "expected exactly one at preset {1} (found {2}).",
                    enabledCount, activePreset,
                    enabledIndex < 0 ? "<none>" : ((CricketCameraPreset)enabledIndex).ToString());
            }
            return valid;
        }

        // ------------------------------------------------------------------- Lifecycle

        private void Awake()
        {
            BuildRigs();
            if (takeoverSceneCamera)
                DisableForeignSceneCameras();
            EnsureSingleAudioListener();
            ApplyPreset(DefaultPresetForPerspective(), fromManual: false, snap: true);
        }

        /// <summary>
        /// One-time takeover: any enabled camera that is not part of this director's rig
        /// set (the template Main Camera, for instance) is disabled so the rigs are the
        /// sole renderers from frame one.
        /// </summary>
        private void DisableForeignSceneCameras()
        {
            Camera[] all = Camera.allCameras;
            for (int i = 0; i < all.Length; i++)
            {
                Camera cam = all[i];
                if (cam == null || !cam.enabled || IsRigCamera(cam))
                    continue;
                cam.enabled = false;
                Debug.LogFormat("[CricketCameraDirector] Took over rendering: disabled scene camera '{0}'.", cam.name);
            }
        }

        /// <summary>
        /// Guarantees at most one enabled AudioListener exists in the scene so multi-rig
        /// camera setups never emit duplicate AudioListener warnings.
        /// </summary>
        private static void EnsureSingleAudioListener()
        {
            AudioListener[] listeners = FindObjectsByType<AudioListener>();
            bool keptOne = false;
            for (int i = 0; i < listeners.Length; i++)
            {
                AudioListener listener = listeners[i];
                if (listener == null || !listener.enabled)
                    continue;
                if (!keptOne)
                {
                    keptOne = true;
                    continue;
                }
                listener.enabled = false;
            }
        }

        private void LateUpdate()
        {
            if (!rigsBuilt)
                return;

            UpdateBallTravelDirection();
            UpdateStrikerPrepAnchor();
            TickWicketFlash();
            TickBoundaryWatch();
            TickShotFollow();
            MoveActiveRig();
        }

        private void UpdateStrikerPrepAnchor()
        {
            if (striker == null)
                return;

            // Before delivery starts, follow the batsman's guard adjustments smoothly so
            // stepping left/right/forward/back automatically keeps them cleanly framed.
            if (!deliveryInFlightOrRunUp)
            {
                if (!hasStrikerAnchor)
                {
                    strikerAnchorAtDelivery = striker.position;
                    hasStrikerAnchor = true;
                }
                else
                {
                    float alpha = 1f - Mathf.Exp(-7.5f * Time.deltaTime);
                    strikerAnchorAtDelivery = Vector3.Lerp(strikerAnchorAtDelivery, striker.position, alpha);
                }
            }
        }

        private void TickShotFollow()
        {
            if (shotFollowTimer <= 0f)
                return;

            float dt = Time.deltaTime;
            shotFollowTimer -= dt;
            shotFollowMaxTimer = Mathf.Max(0f, shotFollowMaxTimer - dt);

            // If a struck ball is still travelling quickly toward the outfield/boundary,
            // extend tracking briefly (within maxShotFollowDuration) so we never cut away mid-flight.
            if (shotFollowTimer <= 0f && shotFollowMaxTimer > 0f && ball != null && ball.HasBeenHit && IsBallFast())
            {
                shotFollowTimer = Mathf.Min(0.25f, shotFollowMaxTimer);
                return;
            }

            if (shotFollowTimer > 0f)
                return;

            shotFollowTimer = 0f;
            shotFollowMaxTimer = 0f;
            if (!manualOverrideActive && wicketReplayTimer <= 0f && !isIdleMatchState)
                ApplyPreset(DefaultPresetForPerspective(), fromManual: false, snap: false);
        }

        /// <summary>Store the striker's current position as the batting camera anchor.</summary>
        private void CaptureStrikerAnchor()
        {
            if (striker != null)
            {
                strikerAnchorAtDelivery = striker.position;
                hasStrikerAnchor = true;
            }
            else
            {
                hasStrikerAnchor = false;
            }
        }

        private void TickWicketFlash()
        {
            if (wicketReplayTimer <= 0f)
                return;

            wicketReplayTimer -= Time.deltaTime;
            if (wicketReplayTimer > 0f)
                return;

            wicketReplayTimer = 0f;
            if (!manualOverrideActive && !isIdleMatchState)
                ApplyPreset(DefaultPresetForPerspective(), fromManual: false, snap: false);
        }

        private void TickBoundaryWatch()
        {
            if (!boundaryWatchActive || manualOverrideActive || wicketReplayTimer > 0f)
                return;

            if (!IsBallFast())
            {
                boundaryWatchActive = false;
                ApplyPreset(CricketCameraPreset.BallTracking, fromManual: false, snap: false);
            }
        }

        // ------------------------------------------------------------------- Rig setup

        private void BuildRigs()
        {
            int presetCount = System.Enum.GetValues(typeof(CricketCameraPreset)).Length;
            rigByPreset = new Camera[presetCount];

            bool useOverrides = rigCameras != null && rigCameras.Length == presetCount;
            if (rigCameras != null && rigCameras.Length > 0 && !useOverrides)
            {
                Debug.LogWarningFormat(
                    "[CricketCameraDirector] rigCameras has {0} entries; expected {1}. Falling back to auto-created rigs.",
                    rigCameras.Length, presetCount);
            }

            for (int i = 0; i < presetCount; i++)
            {
                CricketCameraPreset preset = (CricketCameraPreset)i;

                if (useOverrides)
                {
                    rigByPreset[i] = rigCameras[i];
                    continue;
                }

                // One child GameObject per preset. No AudioListener is added: the scene's
                // existing listener stays the single audio listener.
                GameObject rigObject = new GameObject("CameraRig_" + preset);
                rigObject.transform.SetParent(transform, false);

                Camera cam = rigObject.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.backgroundColor = Color.black;
                cam.allowHDR = true;
                cam.nearClipPlane = nearClipPlane;
                cam.farClipPlane = farClipPlane;
                cam.fieldOfView = defaultFieldOfView;
                cam.enabled = false;
                rigObject.SetActive(true);

                UniversalAdditionalCameraData urp =
                    rigObject.GetComponent<UniversalAdditionalCameraData>()
                    ?? rigObject.AddComponent<UniversalAdditionalCameraData>();
                urp.renderPostProcessing = true;
                urp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                urp.requiresColorOption = CameraOverrideOption.Off;
                urp.requiresDepthOption = CameraOverrideOption.Off;

                rigByPreset[i] = cam;
            }

            rigsBuilt = true;
            smoothedPoseValid = false;
        }

        private bool IsRigCamera(Camera cam)
        {
            if (cam == null || rigByPreset == null)
                return false;
            for (int i = 0; i < rigByPreset.Length; i++)
            {
                if (rigByPreset[i] == cam)
                    return true;
            }
            return false;
        }

        // ------------------------------------------------------------------- Preset choice

        private bool LocalPlayerBats => localPlayerIndex == 1;

        /// <summary>Local player's primary viewpoint: batting cam if batting, else bowler cam.</summary>
        private CricketCameraPreset DefaultPresetForPerspective()
        {
            return LocalPlayerBats ? CricketCameraPreset.BatsmanPrimary : CricketCameraPreset.BowlerPrimary;
        }

        /// <summary>
        /// View for the bowler run-up: bowler cam when the local player is bowling OR when
        /// the bowling preview is activated; otherwise holds the steady batting perspective.
        /// </summary>
        private CricketCameraPreset DefaultDeliveryApproachPreset()
        {
            if (!LocalPlayerBats || bowlingPreviewDuringRunUp)
                return CricketCameraPreset.BowlerPrimary;
            return CricketCameraPreset.BatsmanPrimary;
        }

        /// <summary>
        /// View for the incoming delivery flight: batting perspective stays on BatsmanPrimary
        /// (smoothly tracking the incoming ball without jarring cuts), while bowling perspective
        /// transitions into BallTracking immediately after release.
        /// </summary>
        private CricketCameraPreset DefaultBallFlightPreset()
        {
            return LocalPlayerBats ? CricketCameraPreset.BatsmanPrimary : CricketCameraPreset.BallTracking;
        }

        private CameraState ResolveStateForPreset(CricketCameraPreset preset)
        {
            if (isIdleMatchState && !manualOverrideActive)
                return CameraState.Idle;

            return preset switch
            {
                CricketCameraPreset.BatsmanPrimary => CameraState.Batting,
                CricketCameraPreset.BowlerPrimary => CameraState.Bowling,
                CricketCameraPreset.BallTracking => CameraState.BallTracking,
                CricketCameraPreset.Boundary => CameraState.BallTracking,
                CricketCameraPreset.SideView => CameraState.BallTracking,
                _ => CameraState.Idle
            };
        }

        // ------------------------------------------------------------------- Transitions

        private void ApplyPreset(CricketCameraPreset preset, bool fromManual, bool snap)
        {
            int nextIndex = Mathf.Clamp((int)preset, 0,
                System.Enum.GetValues(typeof(CricketCameraPreset)).Length - 1);
            bool presetChanged = nextIndex != activePreset;
            activePreset = nextIndex;
            currentState = ResolveStateForPreset((CricketCameraPreset)activePreset);
            if (fromManual)
                manualOverrideActive = true;

            if (presetChanged && !snap)
                presetEntryBlendTimer = 0.45f;

            EnsureSingleActiveCamera();

            if (snap || !smoothedPoseValid)
            {
                ComputeDesiredPose((CricketCameraPreset)activePreset,
                    out Vector3 desiredPosition, out Vector3 lookAt, out float desiredFov);
                desiredPosition = EnforceSpatialSafety(desiredPosition);
                smoothedPosition = desiredPosition;
                Vector3 lookDirection = StabilizeLookDirection(lookAt - desiredPosition);
                SetSmoothedOrientationImmediate(lookDirection);
                smoothedFieldOfView = desiredFov;
                positionVelocity = Vector3.zero;
                smoothedPoseValid = true;
            }

            ApplySmoothedPoseToActiveRig();
        }

        private void EnsureSingleActiveCamera()
        {
            if (!rigsBuilt || rigByPreset == null)
                return;

            for (int i = 0; i < rigByPreset.Length; i++)
            {
                Camera cam = rigByPreset[i];
                if (cam == null)
                    continue;
                bool shouldEnable = i == activePreset;
                if (cam.enabled != shouldEnable)
                    cam.enabled = shouldEnable;
            }

            if (enforceExclusiveInRigsOnly)
                return;

            Camera[] all = Camera.allCameras;
            for (int i = 0; i < all.Length; i++)
            {
                Camera cam = all[i];
                if (cam == null || !cam.enabled || IsRigCamera(cam))
                    continue;
                cam.enabled = false;
                Debug.LogWarningFormat(
                    "[CricketCameraDirector] Disabled foreign camera '{0}' (enforceExclusiveInRigsOnly = false).",
                    cam.name);
            }
        }

        // ------------------------------------------------------------------- Per-frame pose

        private void MoveActiveRig()
        {
            if (rigByPreset == null || activePreset < 0 || activePreset >= rigByPreset.Length)
                return;
            Camera active = rigByPreset[activePreset];
            if (active == null)
                return;

            Vector3 desiredPosition;
            Vector3 lookAt;
            float desiredFov;

            if (hasCinematicOverride && !manualOverrideActive)
            {
                desiredPosition = cinematicOverridePosition;
                lookAt = cinematicOverrideLookAt;
                desiredFov = cinematicOverrideFov;
            }
            else
            {
                ComputeDesiredPose((CricketCameraPreset)activePreset,
                    out desiredPosition, out lookAt, out desiredFov);
            }

            desiredPosition = EnforceSpatialSafety(desiredPosition);

            if (!smoothedPoseValid)
            {
                smoothedPosition = desiredPosition;
                Vector3 initialLook = StabilizeLookDirection(lookAt - desiredPosition);
                SetSmoothedOrientationImmediate(initialLook);
                smoothedFieldOfView = desiredFov;
                positionVelocity = Vector3.zero;
                smoothedPoseValid = true;
            }
            else
            {
                if (Time.deltaTime <= 0f)
                {
                    ApplySmoothedPoseToActiveRig();
                    return;
                }

                float dt = Time.deltaTime;
                float rate = ResolveActiveFollowRate((CricketCameraPreset)activePreset);
                if (presetEntryBlendTimer > 0f)
                {
                    presetEntryBlendTimer = Mathf.Max(0f, presetEntryBlendTimer - dt);
                    float entryAlpha = presetEntryBlendTimer / 0.45f;
                    rate = Mathf.Lerp(rate, transitionSpeed, entryAlpha);
                }

                float smoothTime = 1f / Mathf.Max(rate, 0.1f);
                smoothedPosition = Vector3.SmoothDamp(smoothedPosition, desiredPosition,
                    ref positionVelocity, smoothTime, Mathf.Infinity, dt);
                smoothedPosition = EnforceSpatialSafety(smoothedPosition);

                Vector3 lookDirection = StabilizeLookDirection(lookAt - smoothedPosition);
                float rotAlpha = 1f - Mathf.Exp(-Mathf.Max(rate, transitionSpeed) * 1.35f * dt);
                SmoothHorizonLockedOrientation(lookDirection, rotAlpha);

                float fovAlpha = 1f - Mathf.Exp(-transitionSpeed * 1.25f * dt);
                smoothedFieldOfView = Mathf.Lerp(smoothedFieldOfView, desiredFov, fovAlpha);
            }

            ApplySmoothedPoseToActiveRig();
        }

        private float ResolveActiveFollowRate(CricketCameraPreset preset)
        {
            if (hasCinematicOverride)
                return Mathf.Max(transitionSpeed, 5.5f);

            return preset switch
            {
                CricketCameraPreset.BowlerPrimary => Mathf.Max(transitionSpeed, bowlerFollowSpeed),
                CricketCameraPreset.BallTracking => Mathf.Max(transitionSpeed, ballTrackingSpeed),
                CricketCameraPreset.BatsmanPrimary => deliveryInFlightOrRunUp
                    ? Mathf.Max(transitionSpeed, 5.5f)
                    : Mathf.Max(transitionSpeed, 6.2f),
                _ => transitionSpeed
            };
        }

        private void ApplySmoothedPoseToActiveRig()
        {
            if (rigByPreset == null || activePreset < 0 || activePreset >= rigByPreset.Length)
                return;
            Camera active = rigByPreset[activePreset];
            if (active == null)
                return;

            smoothedPosition = EnforceSpatialSafety(smoothedPosition);
            active.transform.SetPositionAndRotation(smoothedPosition, smoothedRotation);
            active.fieldOfView = smoothedFieldOfView;
        }

        private void ComputeDesiredPose(CricketCameraPreset preset,
            out Vector3 position, out Vector3 lookAt, out float fov)
        {
            Vector3 liveBallPos = ball != null && ball.transform != null
                ? ball.transform.position
                : Vector3.zero;

            switch (preset)
            {
                case CricketCameraPreset.BatsmanPrimary:
                {
                    Vector3 anchorRaw = hasStrikerAnchor
                        ? strikerAnchorAtDelivery
                        : striker != null
                            ? striker.position
                            : new Vector3(0.25f, 0.9f, 8.25f);
                    Vector3 batterRaw = striker != null ? striker.position : anchorRaw;

                    Vector3 anchorGround = ToGroundPosition(striker, anchorRaw);
                    Vector3 batterGround = ToGroundPosition(striker, batterRaw);

                    Vector3 delta = batterGround - anchorGround;
                    float lateralOffset = delta.x * battingLateralFollow;
                    float depthOffset = Mathf.Clamp(delta.z * battingDepthFollow, -1.0f, 0.6f);

                    // Slightly behind, above, and offset to leg side (+X) so the batsman stays
                    // primary (head to ~knee level) while the pitch, bowler, and ball stay clear.
                    position = anchorGround
                        + new Vector3(battingCamSide + lateralOffset, battingCamHeight, battingCamBehind + depthOffset);

                    // Look down the pitch toward the bowler's release end; keep gaze centered on
                    // the pitch corridor so the batsman sits comfortably right-of-center.
                    Vector3 pitchFocus = new Vector3(
                        anchorGround.x * 0.15f - 0.06f + lateralOffset * 0.25f,
                        anchorGround.y + 0.72f,
                        anchorGround.z - 14.25f);
                    Vector3 lookTarget = pitchFocus;

                    if (ball != null && ball.transform != null && IsBallIncomingTowardStriker())
                    {
                        float dzToStriker = Mathf.Max(0f, batterGround.z - liveBallPos.z);
                        // Gentle tracking from release through bounce, tapering cleanly near the
                        // crease so the camera never jerks right as the player times the shot.
                        float approachTaper = Mathf.SmoothStep(0.6f, 4.0f, dzToStriker);
                        float weight = Mathf.Clamp(battingBallAimWeight * approachTaper, 0.05f, battingBallAimWeight);

                        Vector3 clampedBallAim = liveBallPos;
                        clampedBallAim.y = Mathf.Max(anchorGround.y + 0.35f, clampedBallAim.y);
                        lookTarget = Vector3.Lerp(pitchFocus, clampedBallAim, weight);
                    }

                    lookAt = lookTarget;
                    fov = battingCamFov;
                    break;
                }

                case CricketCameraPreset.BowlerPrimary:
                {
                    Vector3 bowlerRaw = bowler != null
                        ? bowler.position
                        : new Vector3(-0.8f, 0.9f, -15f);
                    Vector3 bowlerGround = ToGroundPosition(bowler, bowlerRaw);

                    // Behind and slightly to the side (+X) of the bowler: frames the entire
                    // run-up and delivery stride on left-third without occluding the pitch or batsman.
                    position = bowlerGround + new Vector3(bowlerCamSide, bowlerCamHeight, -bowlerCamBehind);

                    Vector3 strikerRaw = striker != null
                        ? striker.position
                        : new Vector3(0.25f, 0.9f, 8.25f);
                    Vector3 strikerGround = ToGroundPosition(striker, strikerRaw);

                    Vector3 strikerFocus = strikerGround + new Vector3(0f, 0.85f, 0f);
                    Vector3 bowlerFocus = bowlerGround + new Vector3(0f, 0.95f, 0f);
                    lookAt = Vector3.Lerp(strikerFocus, bowlerFocus, 0.16f);
                    fov = bowlerCamFov;
                    break;
                }

                case CricketCameraPreset.WideStadium:
                {
                    position = new Vector3(-55f, 28f, 0f);
                    lookAt = new Vector3(0f, 1f, 0f);
                    fov = 50f;
                    break;
                }

                case CricketCameraPreset.SideView:
                {
                    position = new Vector3(-20f, 1.85f, Mathf.Clamp(liveBallPos.z, -24f, 24f));
                    lookAt = new Vector3(liveBallPos.x, Mathf.Max(0.45f, liveBallPos.y + 0.35f), liveBallPos.z);
                    fov = 52f;
                    break;
                }

                case CricketCameraPreset.BallTracking:
                {
                    Vector3 travelDir = hasSmoothedTravelDir ? smoothedBallTravelDir : Vector3.forward;
                    Vector3 sideDir = Vector3.Cross(Vector3.up, travelDir);
                    if (sideDir.sqrMagnitude < 1e-4f)
                        sideDir = Vector3.right;
                    sideDir.Normalize();

                    bool incoming = ball != null && !ball.HasBeenHit;
                    if (incoming)
                    {
                        // Bowler-view ball chase: trail smoothly behind/beside the flight path
                        // while keeping both the ball and the striker/stumps ahead in view.
                        const float followDistance = 4.15f;
                        const float followHeight = 1.75f;
                        const float sideAmount = 0.9f;

                        position = liveBallPos
                            + sideDir * sideAmount
                            + Vector3.up * followHeight
                            - travelDir * followDistance;
                        position.y = Mathf.Max(position.y, 1.45f);

                        Vector3 strikerGround = striker != null
                            ? ToGroundPosition(striker, striker.position)
                            : new Vector3(0.25f, 0f, 8.25f);
                        Vector3 strikerFocus = strikerGround + Vector3.up * 0.78f;
                        lookAt = Vector3.Lerp(liveBallPos, strikerFocus, 0.38f);
                        lookAt.y = Mathf.Max(0.45f, lookAt.y);
                        fov = 46f;
                    }
                    else
                    {
                        // Post-shot chase cam: pull slightly wider/higher for long or lofted hits
                        // while preserving a steady horizon even when rolling along the grass.
                        float radialDist = new Vector2(liveBallPos.x, liveBallPos.z).magnitude;
                        float speed = BallVelocity().magnitude;
                        float followDistance = Mathf.Clamp(4.2f + radialDist * 0.08f, 4.2f, 8.2f);
                        float followHeight = Mathf.Clamp(1.95f + Mathf.Max(0f, liveBallPos.y) * 0.38f, 1.95f, 5.6f);
                        const float sideAmount = 0.85f;

                        position = liveBallPos
                            + sideDir * sideAmount
                            + Vector3.up * followHeight
                            - travelDir * followDistance;

                        Vector3 lookLead = liveBallPos + travelDir * Mathf.Clamp(speed * 0.10f, 0f, 2.5f);
                        lookAt = new Vector3(lookLead.x, Mathf.Max(0.38f, liveBallPos.y * 0.9f + 0.18f), lookLead.z);
                        fov = Mathf.Clamp(48f + speed * 0.22f, 48f, 58f);
                    }
                    break;
                }

                case CricketCameraPreset.Boundary:
                {
                    Vector2 radial = new Vector2(liveBallPos.x, liveBallPos.z);
                    if (radial.sqrMagnitude < 1f)
                        radial = new Vector2(0f, boundaryRadius);
                    Vector3 radialDirection = new Vector3(radial.x, 0f, radial.y).normalized;
                    position = radialDirection * (boundaryRadius - 3.5f) + Vector3.up * 1.45f;
                    lookAt = new Vector3(liveBallPos.x, Mathf.Max(0.45f, liveBallPos.y + 0.35f), liveBallPos.z);
                    fov = 58f;
                    break;
                }

                case CricketCameraPreset.Replay:
                {
                    replayOrbitAngle += 22f * Time.deltaTime;
                    float radians = replayOrbitAngle * Mathf.Deg2Rad;
                    Vector3 pivot = new Vector3(0f, 0.9f, 8.25f);
                    if (striker != null)
                        pivot = ToGroundPosition(striker, striker.position) + Vector3.up * 0.9f;
                    position = pivot + new Vector3(Mathf.Cos(radians) * 8.5f, 3.2f, Mathf.Sin(radians) * 8.5f);
                    lookAt = pivot;
                    fov = 44f;
                    break;
                }

                case CricketCameraPreset.Broadcast:
                default:
                {
                    // Elevated broadcast telephoto behind the bowler's arm with clean player framing.
                    position = new Vector3(5.35f, 4.45f, -17.75f);
                    lookAt = new Vector3(0f, 0.95f, 4.2f);
                    fov = 40f;
                    break;
                }
            }
        }

        // ------------------------------------------------------------------- Safety & Framing Helpers

        /// <summary>
        /// Resolves a player transform's world position down to ground/feet Y so camera heights
        /// work consistently whether the rig root sits at hip height (0.9m) or ground level (0m).
        /// </summary>
        private static Vector3 ToGroundPosition(Transform player, Vector3 worldPos)
        {
            if (player != null)
            {
                CricketPlayerAppearanceApplier applier = player.GetComponent<CricketPlayerAppearanceApplier>();
                if (applier != null && applier.Appearance != null)
                {
                    worldPos.y += applier.Appearance.ModelWorldOffsetMeters.y;
                    return worldPos;
                }
            }

            if (worldPos.y > 0.45f && worldPos.y < 1.35f)
                worldPos.y -= 0.9f;

            return worldPos;
        }

        private Vector3 EnforceSpatialSafety(Vector3 pos)
        {
            // 1. Ground floor: never enter the pitch or outfield turf.
            pos.y = Mathf.Max(minimumCameraHeight, pos.y);

            // 2. Player model cylinders: push outward if a transition path crosses a player.
            PushOutOfPlayerCylinder(ref pos, striker);
            PushOutOfPlayerCylinder(ref pos, bowler);
            PushOutOfPlayerCylinder(ref pos, nonStriker);
            PushOutOfPlayerCylinder(ref pos, wicketkeeper);

            // 3. Sightscreen clearance (z = ±73.5m, |x| < 7.5m, y < 6.8m).
            if (Mathf.Abs(pos.z) > 70.5f && Mathf.Abs(pos.x) < 7.8f && pos.y < 7.0f)
                pos.y = 7.0f;

            // 4. Stadium bowl clearance (stands begin around radius 76m).
            Vector2 flat = new Vector2(pos.x, pos.z);
            float flatDist = flat.magnitude;
            if (flatDist > stadiumSafetyRadius)
            {
                Vector2 clamped = flat * (stadiumSafetyRadius / flatDist);
                pos.x = clamped.x;
                pos.z = clamped.y;
            }

            return pos;
        }

        private void PushOutOfPlayerCylinder(ref Vector3 camPos, Transform player)
        {
            if (player == null)
                return;

            Vector3 feet = ToGroundPosition(player, player.position);
            if (camPos.y < feet.y - 0.1f || camPos.y > feet.y + 2.25f)
                return;

            float dx = camPos.x - feet.x;
            float dz = camPos.z - feet.z;
            float distSq = dx * dx + dz * dz;
            float minDist = playerSafetyRadius;
            if (distSq >= minDist * minDist)
                return;

            if (distSq > 1e-5f)
            {
                float dist = Mathf.Sqrt(distSq);
                float scale = minDist / dist;
                camPos.x = feet.x + dx * scale;
                camPos.z = feet.z + dz * scale;
            }
            else
            {
                camPos.x = feet.x + minDist;
            }
        }

        private static Vector3 StabilizeLookDirection(Vector3 rawDirection)
        {
            if (rawDirection.sqrMagnitude < 1e-4f)
                return Vector3.forward;

            // Prevent near-vertical gimbal flip that would destabilize the horizon.
            Vector3 flat = new Vector3(rawDirection.x, 0f, rawDirection.z);
            if (flat.sqrMagnitude < 0.01f)
            {
                flat = Vector3.forward * 0.25f;
                return new Vector3(flat.x, rawDirection.y, flat.z).normalized;
            }

            return rawDirection.normalized;
        }

        private void SetSmoothedOrientationImmediate(Vector3 lookDirection)
        {
            DecomposeYawPitch(lookDirection, out float yawDeg, out float pitchDeg);
            smoothedYawRotation = Quaternion.Euler(0f, yawDeg, 0f);
            smoothedPitchDegrees = pitchDeg;
            smoothedRotation = smoothedYawRotation * Quaternion.Euler(smoothedPitchDegrees, 0f, 0f);
        }

        private void SmoothHorizonLockedOrientation(Vector3 lookDirection, float alpha)
        {
            DecomposeYawPitch(lookDirection, out float desiredYaw, out float desiredPitch);
            float currentYaw = smoothedYawRotation.eulerAngles.y;
            float yawDelta = Mathf.DeltaAngle(currentYaw, desiredYaw);

            // Prevent antipodal ambiguity on near-180-degree turns by nudging through the open
            // leg-side field before slerping horizontal yaw.
            if (Mathf.Abs(yawDelta) > 175f)
                smoothedYawRotation = Quaternion.Euler(0f, currentYaw + 5f, 0f);

            Quaternion desiredYawRot = Quaternion.Euler(0f, desiredYaw, 0f);
            smoothedYawRotation = Quaternion.Slerp(smoothedYawRotation, desiredYawRot, alpha);
            smoothedPitchDegrees = Mathf.Lerp(smoothedPitchDegrees, desiredPitch, alpha);
            smoothedRotation = smoothedYawRotation * Quaternion.Euler(smoothedPitchDegrees, 0f, 0f);
        }

        private static void DecomposeYawPitch(Vector3 normalizedDirection, out float yawDeg, out float pitchDeg)
        {
            yawDeg = Mathf.Atan2(normalizedDirection.x, normalizedDirection.z) * Mathf.Rad2Deg;
            pitchDeg = -Mathf.Asin(Mathf.Clamp(normalizedDirection.y, -0.92f, 0.92f)) * Mathf.Rad2Deg;
        }

        // ------------------------------------------------------------------- Ball queries

        private void SeedBallTravelDirection()
        {
            Vector3 vel = BallVelocity();
            Vector3 flat = Vector3.ProjectOnPlane(vel, Vector3.up);
            if (flat.sqrMagnitude > 0.25f)
            {
                smoothedBallTravelDir = flat.normalized;
                hasSmoothedTravelDir = true;
            }
            else if (ball != null && !ball.HasBeenHit)
            {
                smoothedBallTravelDir = Vector3.forward;
                hasSmoothedTravelDir = true;
            }
        }

        private void UpdateBallTravelDirection()
        {
            if (ball == null || ball.transform == null)
                return;

            Vector3 vel = BallVelocity();
            Vector3 flat = Vector3.ProjectOnPlane(vel, Vector3.up);
            if (flat.sqrMagnitude <= 2.25f)
                return;

            Vector3 dir = flat.normalized;
            if (!hasSmoothedTravelDir)
            {
                smoothedBallTravelDir = dir;
                hasSmoothedTravelDir = true;
            }
            else
            {
                float alpha = 1f - Mathf.Exp(-8.5f * Time.deltaTime);
                smoothedBallTravelDir = Vector3.Slerp(smoothedBallTravelDir, dir, alpha).normalized;
            }
        }

        private bool IsBallFast()
        {
            if (ball == null)
                return false;
            return BallVelocity().magnitude > 15f;
        }

        private bool IsBallIncomingTowardStriker()
        {
            if (ball == null || ball.transform == null || striker == null)
                return false;
            if (!ball.IsDelivered || ball.HasBeenHit)
                return false;

            Vector3 velocity = BallVelocity();
            return velocity.z > 2f &&
                ball.transform.position.z < striker.position.z + 0.35f;
        }

        /// <summary>Ball velocity from its Rigidbody, or a per-frame delta fallback.</summary>
        private Vector3 BallVelocity()
        {
            if (ball == null || ball.transform == null)
                return Vector3.zero;

            Rigidbody body = ball.GetComponent<Rigidbody>();
            if (body != null)
                return body.linearVelocity;

            Vector3 position = ball.transform.position;
            Vector3 velocity = Vector3.zero;
            if (hasLastBallPosition && Time.deltaTime > 1e-4f)
                velocity = (position - lastBallPosition) / Time.deltaTime;
            lastBallPosition = position;
            hasLastBallPosition = true;
            return velocity;
        }
    }
}
