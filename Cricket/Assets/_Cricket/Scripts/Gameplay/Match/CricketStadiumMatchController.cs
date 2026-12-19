using System;
using CricketGame.Core;
using CricketGame.Gameplay.Batting;
using CricketGame.Gameplay.Bowling;
using CricketGame.Gameplay.Fielding;
using CricketGame.Gameplay.Animation;
using CricketGame.Infrastructure;
using CricketGame.Presentation;
using UnityEngine;
using CricketArena.Core;

namespace CricketGame.Gameplay
{
    /// <summary>
    /// Phase 3 integration hub for the stadium scene: drives the eleven-state
    /// <see cref="DeliveryPhase"/> machine by routing commands from an
    /// <see cref="IMatchControlSource"/> into the landed phase components
    /// (bowler input, bowling, batting, crease movement, running, fielding),
    /// resolves each delivery into a <see cref="DeliveryOutcome"/>, and records
    /// it with the pure-C# <see cref="MatchController"/> rules engine.
    ///
    /// The component self-bootstraps: any landed phase component that is missing
    /// from the scene is added at runtime and configured, so dropping this script
    /// onto one object in <c>CricketPrototypeStadium.unity</c> is enough to play a
    /// full two-innings match. All rules logic, swing physics, fielding AI, HUD,
    /// camera direction and wicket physics are owned by the landed components —
    /// this coordinator duplicates none of it.
    ///
    /// Coordinate frame: bowler end -Z (Wicket_Bowler at z = -10.06), striker end
    /// +Z (Wicket_Striker at z = +10.06), popping creases z = ±8.84, off side -X,
    /// leg side +X for the right-handed batter.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CricketStadiumMatchController : MonoBehaviour
    {
        public const float StrikerStumpZ = 10.06f;
        public const float PoppingCreaseZ = 8.84f;

        /// <summary>
        /// Crease line the run-up drives toward (just behind the bowling crease so the
        /// release point sits past it). Kept at y = 0.9, the bowler rig's rest height.
        /// </summary>
        public const float BowlerCreaseTargetZ = -9.2f;

        // ------------------------------------------------------------------
        // Inspector wiring
        // ------------------------------------------------------------------

        [Header("Scene references")]
        [Tooltip("CricketBall prefab (must contain a Rigidbody; CricketBallActor is added automatically).")]
        public Rigidbody ballPrefab;
        [Tooltip("Optional live ball to reuse across deliveries. Populated automatically after the first release.")]
        public Rigidbody reusableBall;

        [Tooltip("Striker placeholder/rig (drives the bat and crease footwork).")]
        public Transform batter;
        [Tooltip("Bowler placeholder/rig (drives the run-up).")]
        public Transform bowler;
        [Tooltip("Bat transform used for swept blade contact (child of the batter rig).")]
        public Transform bat;
        [Tooltip("Non-striker transform. Created as a runtime placeholder when null.")]
        public Transform nonStriker;
        [Tooltip("Optional humanoid appearance for the runtime non-striker (e.g. Tomas_Vale). " +
            "The shared asset is never mutated: the batting team's kit is layered on as a read-only override. " +
            "When null, a capsule placeholder is created instead.")]
        public CricketPlayerAppearance nonStrikerAppearance;
        [Tooltip("World release position used when the bowler rig has no hand socket.")]
        public Transform ballReleasePoint;
        [Tooltip("Run-up mark the bowler walks back to between deliveries.")]
        public Transform bowlerRunUpMark;

        [Header("Match setup")]
        [Tooltip("Optional shared settings asset. When null, defaults are cloned into a runtime instance (shared assets are never mutated).")]
        public MatchSettings matchSettings;
        [Tooltip("Fielding placement preset used for both innings.")]
        public FieldPreset fieldPreset = FieldPreset.Balanced;

        [Header("Team kits (read-only uniforms; applied via MaterialPropertyBlock, never mutated)")]
        [Tooltip("Uniform worn by Player 1's team. Applied to batters/fielders of that side.")]
        public CricketTeamUniform teamKitPlayer1;
        [Tooltip("Uniform worn by Player 2's team. Applied to batters/fielders of that side.")]
        public CricketTeamUniform teamKitPlayer2;

        [Header("Input")]
        [Tooltip("Local two-player keyboard source (auto-created when missing).")]
        public LocalInputMatchControlSource localInput;
        [Tooltip("Optional loopback transport. When present it fronts the local input source.")]
        public LoopbackMatchControlSource loopback;

        [Header("Timing")]
        [Tooltip("Run-up duration in seconds; the release timing meter maps to this window.")]
        public float runUpDuration = 1.4f;
        [Tooltip("Seconds after release before an unresolved delivery is called dead.")]
        public float deliveryTimeoutSeconds = 8f;
        [Tooltip("Pause after the outcome before the scene resets for the next ball.")]
        public float outcomePauseSeconds = 1.8f;
        [Tooltip("Lateral distance (m) beyond the off/leg stump line that makes a delivery a wide.")]
        public float wideGuideOffset = 0.89f;

        [Header("Flow")]
        [Tooltip("Start the match automatically on Start(). Disable to start it manually via StartMatchNow().")]
        public bool autoStartMatch = true;
        [Tooltip("Show the start-of-match mode menu (Play vs AI / hotseat) instead of starting with the Inspector defaults.")]
        public bool showModeMenu = true;

        [Header("Opponent mode")]
        [Tooltip("PlayVsAi (default): the computer drives the non-human side. LocalHotseat: two players share the keyboard with F1/F2 perspective switching (legacy). Used directly when showModeMenu is off; the menu feeds these fields when on.")]
        public MatchOpponentMode opponentMode = MatchOpponentMode.PlayVsAi;
        [Tooltip("Play-vs-AI only: whether the human bats first (Player 1) or bowls first (Player 2).")]
        public bool playerBatsFirst = true;

        // ------------------------------------------------------------------
        // Runtime state
        // ------------------------------------------------------------------

        /// <summary>Current state of the eleven-state delivery machine.</summary>
        public DeliveryPhase Phase { get; private set; } = DeliveryPhase.BowlerPreparation;

        /// <summary>Raised whenever <see cref="Phase"/> changes.</summary>
        public event Action<DeliveryPhase> DeliveryPhaseChanged;

        /// <summary>The pure-C# rules engine (innings, scorecards, result).</summary>
        public MatchController Match { get; private set; }

        /// <summary>Live ball of the current (or most recent) delivery, when one exists.</summary>
        public CricketBallActor CurrentBall => ballActor;

        private BowlerInputController bowlerInput;
        private BowlingController bowling;
        private BattingController batting;
        private BatterPositionController batterPosition;
        private RunningBetweenWicketsController running;
        private FieldingManager fielding;
        private CricketMatchHud hud;
        private InningsSummaryPanel summaryPanel;
        private MatchResultPanel resultPanel;
        private CricketCameraDirector cameraDirector;
        private CricketMatchAudio matchAudio;
        private MatchModeMenu modeMenu;

        private CricketProceduralPlayer batterProcedural;
        private CricketProceduralPlayer bowlerProcedural;
        private CricketProceduralPlayer nonStrikerProcedural;

        private CricketBallActor ballActor;
        private Vector3 prevBallPosition;
        private bool prevBallValid;

        private float runUpElapsed;
        private bool runUpStarted;
        private float deliveryStartTime;
        private float outcomeTime;
        private bool pendingIsNoBall;
        private bool wideFlag;
        private bool outcomeResolved;
        private Vector3 hitExitVelocity;
        private CricketTeamUniform currentFieldingKit;

        // Deferred run-out evaluation: a fielder's throw is live until it reaches the stumps.
        private bool pendingRunOutCheck;
        private Transform pendingRunOutRunner;
        private string pendingRunOutRunnerName;
        private float restTimer;
        private int strikerIndexAtPreparation = -1;
        private float bowlerRestY = 0.9f;

        /// <summary>True when the locally-viewed perspective belongs to the batting side, so
        /// crease movement and other batting-side input paths are polled this frame.</summary>
        private bool LocalPlayerBats => controlSource != null && Match != null &&
            controlSource.LocalPerspectivePlayerIndex == Match.Players.BattingPlayerIndex;

        private IMatchControlSource controlSource;

        // ------------------------------------------------------------------
        // Play-vs-AI
        // ------------------------------------------------------------------

        private readonly AiMatchOpponent ai = new AiMatchOpponent();
        /// <summary>Which player index (1 or 2) the AI drives. 0 when no AI is active (hotseat).</summary>
        private int aiPlayerIndex;

        /// <summary>
        /// Remaining Update()-time retries for the animation wiring pass, covering players whose
        /// imported humanoid model is instantiated by their appearance applier after Start().
        /// </summary>
        private int animationWiringRetries;

        /// <summary>True when the AI side is currently bowling (its delivery plan is live).</summary>
        private bool AiBowls => aiPlayerIndex != 0 && Match != null &&
            aiPlayerIndex == Match.Players.BowlingPlayerIndex;

        /// <summary>True when the AI side is currently batting (shot/run synthesis is live).</summary>
        private bool AiBats => aiPlayerIndex != 0 && Match != null &&
            aiPlayerIndex == Match.Players.BattingPlayerIndex;

        // ------------------------------------------------------------------
        // Bootstrap
        // ------------------------------------------------------------------

        private void Awake()
        {
            LocateSceneAnchors();
            LocateOrCreateComponents();
            BuildMatchEngine();
        }

        private void Start()
        {
            ConfigureSubsystems();

            if (!autoStartMatch)
                return;

            if (showModeMenu && modeMenu != null)
            {
                // Park the engine in Ready until the player picks a mode; the menu
                // callback re-applies the opponent configuration and starts the match.
                modeMenu.ModeSelected += OnModeSelected;
                modeMenu.Show();
                return;
            }

            StartMatchNow();
        }

        private void OnModeSelected(MatchOpponentMode mode, bool batsFirst)
        {
            opponentMode = mode;
            playerBatsFirst = batsFirst;
            ApplyOpponentMode();
            StartMatchNow();
        }

        /// <summary>Starts the match (first innings) if it has not started yet.</summary>
        public void StartMatchNow()
        {
            if (Match == null || Match.Phase != MatchPhase.Ready)
                return;

            Match.StartMatch();
            ApplyRoleBindings();
            fielding.Setup(fieldPreset, currentFieldingKit);
            RefreshCameraSecondaryTargets();
            EnterPreparation();
        }

        private void LocateSceneAnchors()
        {
            if (batter == null) batter = GameObject.Find("Batter Placeholder")?.transform;
            if (bowler == null) bowler = GameObject.Find("Bowler Placeholder")?.transform;
            if (bowler != null) bowlerRestY = bowler.position.y;
            if (ballReleasePoint == null) ballReleasePoint = GameObject.Find("Ball Release Point")?.transform;
            if (ballReleasePoint == null) ballReleasePoint = GameObject.Find("BallReleasePoint")?.transform;
            if (bowlerRunUpMark == null)
            {
                Transform anchors = GameObject.Find("Anchors")?.transform;
                if (anchors != null) bowlerRunUpMark = anchors.Find("BowlerRunUpStart");
            }
            if (bat == null && batter != null)
            {
                Transform found = batter.Find("Bat Placeholder");
                if (found == null) found = FindDeep(batter, "Bat Placeholder");
                bat = found;
            }
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name)
                    return child;
            }
            return null;
        }

        private void LocateOrCreateComponents()
        {
            bowlerInput = LocateOrAdd<BowlerInputController>();
            bowling = LocateOrAdd<BowlingController>();
            batting = LocateOrAdd<BattingController>();
            batterPosition = LocateOrAdd<BatterPositionController>();
            running = LocateOrAdd<RunningBetweenWicketsController>();
            fielding = LocateOrAdd<FieldingManager>();
            hud = LocateOrAdd<CricketMatchHud>();
            summaryPanel = LocateOrAdd<InningsSummaryPanel>();
            resultPanel = LocateOrAdd<MatchResultPanel>();
            cameraDirector = LocateOrAdd<CricketCameraDirector>();
            matchAudio = LocateOrAdd<CricketMatchAudio>();
            modeMenu = LocateOrAdd<MatchModeMenu>();

            if (localInput == null)
                localInput = GetComponent<LocalInputMatchControlSource>() ?? gameObject.AddComponent<LocalInputMatchControlSource>();
            if (loopback == null)
                loopback = GetComponent<LoopbackMatchControlSource>() ?? gameObject.AddComponent<LoopbackMatchControlSource>();

            // The loopback transport fronts the local keyboard source; in
            // LocalSingleMachine mode its getters simply delegate to upstream.
            loopback.upstream = localInput;
            controlSource = loopback;

            batterProcedural = batter != null
                ? batter.GetComponent<CricketProceduralPlayer>() ?? batter.gameObject.AddComponent<CricketProceduralPlayer>()
                : null;
            bowlerProcedural = bowler != null
                ? bowler.GetComponent<CricketProceduralPlayer>() ?? bowler.gameObject.AddComponent<CricketProceduralPlayer>()
                : null;

            EnsureAppearancesLoadedInEditor();
            EnsureNonStriker();
            EnsureAnimationWiring();

            // The graybox loop owns the same keys and ball in CricketPrototype; in the
            // stadium scene the coordinator supersedes it (CricketPrototype.unity is
            // untouched, so the graybox scene keeps working exactly as before).
            // Scene-wide lookup: the coordinator may sit on a different object than the
            // graybox root, and both loops would fight over Space/the ball.
            CricketPrototypeGame graybox = GetComponent<CricketPrototypeGame>()
                ?? FindAnyObjectByType<CricketPrototypeGame>();
            if (graybox != null && graybox.enabled)
            {
                graybox.enabled = false;
                Debug.Log("[CricketStadiumMatchController] Disabled the graybox CricketPrototypeGame component in this scene; " +
                          "the stadium coordinator now drives the match. CricketPrototype.unity is unaffected.", this);
            }
        }

        private T LocateOrAdd<T>() where T : Component
        {
            T component = GetComponent<T>();
            return component != null ? component : gameObject.AddComponent<T>();
        }

        private void EnsureAppearancesLoadedInEditor()
        {
#if UNITY_EDITOR
            const string playersDir = "Assets/_Cricket/Config/Players/";
            if (nonStrikerAppearance == null)
                nonStrikerAppearance = UnityEditor.AssetDatabase.LoadAssetAtPath<CricketPlayerAppearance>(playersDir + "Tomas_Vale.asset");

            if (fielding != null)
            {
                if (fielding.keeperAppearance == null)
                    fielding.keeperAppearance = UnityEditor.AssetDatabase.LoadAssetAtPath<CricketPlayerAppearance>(playersDir + "Elias_Okoro.asset");

                if (fielding.fielderAppearances == null || fielding.fielderAppearances.Length == 0)
                {
                    CricketPlayerAppearance kofi = UnityEditor.AssetDatabase.LoadAssetAtPath<CricketPlayerAppearance>(playersDir + "Kofi_Mensah.asset");
                    CricketPlayerAppearance ravi = UnityEditor.AssetDatabase.LoadAssetAtPath<CricketPlayerAppearance>(playersDir + "Ravi_Sen.asset");
                    CricketPlayerAppearance mateo = UnityEditor.AssetDatabase.LoadAssetAtPath<CricketPlayerAppearance>(playersDir + "Mateo_Silva.asset");
                    if (kofi != null || ravi != null || mateo != null)
                    {
                        fielding.fielderAppearances = new[]
                        {
                            kofi, ravi, mateo, kofi, ravi, mateo, kofi, ravi, mateo
                        };
                    }
                }
            }
#endif
        }

        /// <summary>
        /// Binds batter/bowler/non-striker to the animation system at runtime: each player gets an
        /// Animator on its imported humanoid model driven by the retargeted controller plus a
        /// CricketAnimationAdapter. Edit-time wiring ("Tools/Cricket Animation/Setup Player
        /// Animators in Scene") does the same in-editor; this covers fresh scene loads in play mode.
        /// The animation integrator is also ensured here.
        /// </summary>
        private void EnsureAnimationWiring()
        {
            var integrator = GetComponent<CricketAnimationIntegrator>()
                ?? gameObject.AddComponent<CricketAnimationIntegrator>();

            CricketAnimationAdapter batterAdapter = null, bowlerAdapter = null, nonStrikerAdapter = null;
            if (batter != null)
                batterAdapter = CricketAnimationRuntimeWiring.ConfigurePlayerAnimation(batter.gameObject, PlayerRole.Batter);
            if (bowler != null)
                bowlerAdapter = CricketAnimationRuntimeWiring.ConfigurePlayerAnimation(bowler.gameObject, PlayerRole.Bowler);
            if (nonStriker != null)
                nonStrikerAdapter = CricketAnimationRuntimeWiring.ConfigurePlayerAnimation(nonStriker.gameObject, PlayerRole.Batter);

            integrator.SetPlayerAdapters(batterAdapter, bowlerAdapter, nonStrikerAdapter);
            integrator.SetGameplayReferences(
                GetComponent<BattingController>(), GetComponent<FieldingManager>());
        }

        private void EnsureNonStriker()
        {
            if (nonStriker != null)
            {
                nonStrikerProcedural = nonStriker.GetComponent<CricketProceduralPlayer>();
                return;
            }

            // Rig roots stand at -ModelWorldOffsetMeters.y (0.9) so the applier's model offset
            // (-0.9) lands the humanoid's feet on the ground; capsules stay on that plane too.
            GameObject instance = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            instance.name = "Non-Striker (Runtime)";
            Collider collider = instance.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            instance.transform.SetParent(transform, false);
            instance.transform.position = new Vector3(-0.35f, 0.9f, -8.25f);
            instance.transform.rotation = Quaternion.identity;

            if (nonStrikerAppearance != null && nonStrikerAppearance.HumanoidModelPrefab != null)
            {
                // Hide the capsule shell so it doesn't render under the humanoid rig.
                foreach (Renderer placeholderRenderer in instance.GetComponentsInChildren<Renderer>())
                    placeholderRenderer.enabled = false;

                CricketPlayerAppearanceApplier applier = instance.AddComponent<CricketPlayerAppearanceApplier>();
                applier.ApplyAppearance(nonStrikerAppearance);
            }
            else
            {
                instance.transform.localScale = new Vector3(0.55f, 0.9f, 0.55f);
            }

            nonStrikerProcedural = instance.AddComponent<CricketProceduralPlayer>();
            nonStrikerProcedural.Configure(false);
            nonStriker = instance.transform;
        }

        private void BuildMatchEngine()
        {
            ApplyOpponentMode();

            // Clone defaults into a runtime instance when no asset is assigned;
            // shared ScriptableObject assets are never mutated at runtime.
            MatchSettings settings = matchSettings;
            if (settings == null)
                settings = ScriptableObject.CreateInstance<MatchSettings>();

            Match = new MatchController(settings, new PlayerMatchState());
            Match.DeliveryRecorded += OnDeliveryRecorded;
            Match.OverCompleted += OnOverCompleted;
        }

        /// <summary>
        /// Applies the opponent-mode configuration before the rules engine is built: in
        /// Play-vs-AI the engine's default (player 1 bats first) is overridden when the
        /// human chose to bowl first, the human's perspective is locked (F1/F2 off), and
        /// the AI player index is recorded; in hotseat mode nothing changes (the engine's
        /// own StartSecondInnings flips batting to player 2 at the break).
        /// </summary>
        private void ApplyOpponentMode()
        {
            aiPlayerIndex = 0;

            if (opponentMode == MatchOpponentMode.LocalHotseat)
            {
                localInput.HotseatPerspectiveSwitching = true;
                return;
            }

            localInput.LockPerspective(playerBatsFirst ? 1 : 2);
            aiPlayerIndex = playerBatsFirst ? 2 : 1;
            ai.BeginDelivery(); // plan the first delivery in case the AI bowls first
        }

        private void ConfigureSubsystems()
        {
            if (bowlerProcedural != null) bowlerProcedural.Configure(false);
            if (batterProcedural != null) batterProcedural.Configure(true);

            batterPosition.Configure(batter, batting);
            running.Configure(batter, nonStriker, batterProcedural, nonStrikerProcedural);
            batting.Configure(null, bat, batterProcedural, batter);
            fielding.pitchCenter = Vector3.zero;

            hud.Configure(Match);
            hud.BindGuard(batterPosition);
            hud.BindLegendSources(FormatBowlerTypeLabel, FormatPowerModeLabel);
            summaryPanel.Configure(Match);
            summaryPanel.ContinueRequested += OnInningsBreakContinue;
            resultPanel.Configure(Match);
            resultPanel.PlayAgainRequested += OnPlayAgainRequested;

            // F1/F2 perspective switching: re-apply camera + role bindings when the local
            // viewer flips between the two players.
            localInput.SwitchPerspectiveRequested += OnPerspectiveSwitchRequested;

            // C (bowling role) cycles the fielding preset.
            bowlerInput.CyclePresetRequested += OnCycleFieldPreset;

            // Fielding events are subscribed in OnEnable (and unhooked in OnDisable);
            // subscribing here as well would fire every handler twice per event.

            if (cameraDirector != null)
            {
                cameraDirector.Configure(batter, bowler, null);
                RefreshCameraSecondaryTargets();
                cameraDirector.SetIdle(true);
            }
        }

        private void OnDestroy()
        {
            if (fielding != null)
            {
                fielding.CatchCompleted -= OnFieldingCatchCompleted;
                fielding.ThrowCompleted -= OnFieldingThrowCompleted;
                fielding.KeeperCollected -= OnFieldingKeeperCollected;
                fielding.BoundaryCrossed -= OnFieldingBoundaryCrossed;
            }

            if (summaryPanel != null)
                summaryPanel.ContinueRequested -= OnInningsBreakContinue;

            if (resultPanel != null)
                resultPanel.PlayAgainRequested -= OnPlayAgainRequested;

            if (localInput != null)
                localInput.SwitchPerspectiveRequested -= OnPerspectiveSwitchRequested;

            if (bowlerInput != null)
                bowlerInput.CyclePresetRequested -= OnCycleFieldPreset;

            if (Match != null)
            {
                Match.DeliveryRecorded -= OnDeliveryRecorded;
                Match.OverCompleted -= OnOverCompleted;
            }
        }

        private void OnPerspectiveSwitchRequested()
        {
            ApplyRoleBindings();

            if (cameraDirector != null && Match != null)
                cameraDirector.SetBattingPerspective(ResolveViewerPlayerIndex());
        }

        private void OnCycleFieldPreset()
        {
            fieldPreset = (FieldPreset)(((int)fieldPreset + 1) % Enum.GetValues(typeof(FieldPreset)).Length);
            if (fielding != null && fielding.IsSetup)
                fielding.Setup(fieldPreset, currentFieldingKit);
        }

        /// <summary>
        /// Camera preset keys (digits 1..6 direct, V cycle). Not role-gated: either
        /// player may reframe at any time, manual lock included.
        /// </summary>
        private void TickCameraInput()
        {
            if (controlSource == null || cameraDirector == null)
                return;

            CameraControlCommand cam = controlSource.GetCameraCommand();
            if (cam.CyclePresetPressed)
            {
                cameraDirector.CyclePreset();
                return;
            }

            int presetCount = Enum.GetValues(typeof(CricketCameraDirector.CricketCameraPreset)).Length;
            if (cam.presetIndex >= 0 && cam.presetIndex < presetCount)
                cameraDirector.SetPreset((CricketCameraDirector.CricketCameraPreset)cam.presetIndex);
        }

        private void ApplyRoleBindings()
        {
            if (Match == null) return;

            int battingPlayer = Match.Players.BattingPlayerIndex;
            localInput.BattingPlayerIndex = battingPlayer;
            localInput.BowlingPlayerIndex = Match.Players.BowlingPlayerIndex;

            // The fielding side wears the bowling player's team kit (flipped at the
            // innings break by the next ApplyRoleBindings call).
            currentFieldingKit = battingPlayer == 1 ? teamKitPlayer2 : teamKitPlayer1;

            // The two batters wear the batting player's team kit (read-only uniform,
            // applied via MaterialPropertyBlock — shared assets are never mutated).
            CricketTeamUniform battingKit = battingPlayer == 1 ? teamKitPlayer1 : teamKitPlayer2;
            ApplyKitTo(batter, battingKit);
            ApplyKitTo(nonStriker, battingKit);

            if (cameraDirector != null)
                cameraDirector.SetBattingPerspective(ResolveViewerPlayerIndex());
        }

        /// <summary>
        /// The role index (1 = batting view, 2 = bowling view) the camera director should
        /// treat as "local". Hotseat: follows the currently selected F1/F2 player's role
        /// (batting view when controlling the batting side, bowling view when controlling the
        /// bowling side). Play-vs-AI: batting view whenever the human bats, bowler view when they bowl.
        /// </summary>
        private int ResolveViewerPlayerIndex()
        {
            if (Match == null || Match.Players == null)
                return 1;
            if (aiPlayerIndex == 0)
            {
                bool hotseatBats = controlSource == null ||
                    controlSource.LocalPerspectivePlayerIndex == Match.Players.BattingPlayerIndex;
                return hotseatBats ? 1 : 2;
            }
            bool humanBats = Match.Players.BattingPlayerIndex != aiPlayerIndex;
            return humanBats ? 1 : 2;
        }

        private void RefreshCameraSecondaryTargets()
        {
            if (cameraDirector == null)
                return;
            Transform keeperTransform = fielding != null && fielding.Keeper != null
                ? fielding.Keeper.transform
                : null;
            cameraDirector.SetSecondaryPlayers(nonStriker, keeperTransform);
        }

        private static void ApplyKitTo(Transform rig, CricketTeamUniform kit)
        {
            if (rig == null)
                return;
            CricketPlayerAppearanceApplier applier = rig.GetComponent<CricketPlayerAppearanceApplier>();
            if (applier == null)
                applier = rig.gameObject.AddComponent<CricketPlayerAppearanceApplier>();
            if (kit != null) applier.ApplyTeamOverride(kit);
            else applier.ClearTeamOverride();
        }

        // ------------------------------------------------------------------
        // Frame loop
        // ------------------------------------------------------------------

        private void Update()
        {
            // The bowler's (and other players') imported humanoid model may only be
            // instantiated by its CricketPlayerAppearanceApplier a frame or two into play
            // mode — after the Start()-time wiring pass. Retry the wiring until every
            // scene player actually holds an Animator controller; it is a no-op once
            // everything is bound (ConfigurePlayerAnimation just re-assigns the same refs).
            if (animationWiringRetries < 10)
            {
                animationWiringRetries++;
                if (bowler != null && bowler.GetComponentInChildren<Animator>()?.runtimeAnimatorController == null)
                    EnsureAnimationWiring();
            }

            if (Match == null)
                return;

            // Mode menu is up: hold the delivery machine until the player picks a mode.
            if (modeMenu != null && modeMenu.IsVisible)
                return;

            SubmitSnapshot();
            TickCameraInput();
            TickSwingWindowBadge();

            switch (Phase)
            {
                case DeliveryPhase.BowlerPreparation:
                    TickPreparation();
                    break;
                case DeliveryPhase.BowlerRunUp:
                    TickRunUp();
                    break;
                case DeliveryPhase.BallRelease:
                case DeliveryPhase.BallInFlight:
                case DeliveryPhase.BatsmanReaction:
                    TickBallInFlight();
                    break;
                case DeliveryPhase.BatSwing:
                    TickBatSwing();
                    break;
                case DeliveryPhase.ContactResolved:
                    TickContactResolved();
                    break;
                case DeliveryPhase.FieldingAndRunning:
                    TickFieldingAndRunning();
                    break;
                case DeliveryPhase.DeliveryOutcomeEvaluated:
                    Phase = DeliveryPhase.ReplayOrCelebration;
                    if (cameraDirector != null) cameraDirector.NotifyPhase(DeliveryPhase.ReplayOrCelebration);
                    DeliveryPhaseChanged?.Invoke(Phase);
                    outcomeTime = Time.time;
                    break;
                case DeliveryPhase.ReplayOrCelebration:
                    if (Time.time - outcomeTime >= outcomePauseSeconds)
                        ResetForNextDelivery();
                    break;
                case DeliveryPhase.ResetForNextDelivery:
                    // Handled inside ResetForNextDelivery(); safety no-op.
                    break;
            }

            TrackBallPosition();
        }

        private void FixedUpdate()
        {
            // The batting controller has no FixedUpdate of its own: the coordinator
            // drives the swept blade/ball contact on the physics clock.
            batting?.SimulateSwing(Time.fixedDeltaTime);
        }

        /// <summary>
        /// Lights the HUD's SWING WINDOW badge while the local player bats and the
        /// incoming ball is inside the batter's trigger window.
        /// </summary>
        private void TickSwingWindowBadge()
        {
            if (hud == null)
                return;

            bool inWindow = LocalPlayerBats && Phase != DeliveryPhase.BowlerPreparation &&
                batting != null && !batting.SwingActive && batting.IsBallInTriggerWindow();
            hud.SetSwingWindowVisible(inWindow);
        }

        /// <summary>Track the ball for crease-crossing (wide/bowled) tests.</summary>
        private void TrackBallPosition()
        {
            if (ballActor != null)
            {
                prevBallPosition = ballActor.transform.position;
                prevBallValid = true;
            }
            else
            {
                prevBallValid = false;
            }
        }

        // ------------------------------------------------------------------
        // BowlerPreparation
        // ------------------------------------------------------------------

        private void TickPreparation()
        {
            if (Match.Phase != MatchPhase.FirstInnings && Match.Phase != MatchPhase.SecondInnings)
                return; // Innings break / completed: the summary panel drives the flow.

            bool aiBowling = AiBowls;
            BowlerPrepCommand prep;
            if (aiBowling)
            {
                // AI bowler: steer the live aim along its delivery plan; BeginRunUp fires
                // from the brain after a short preparation delay (no release key needed).
                ai.TickPreparation(bowlerInput, Time.deltaTime, out prep, out bool startRunUp);
                bowlerInput.TickPrep(prep);
                if (startRunUp)
                {
                    BeginRunUp();
                    return;
                }
            }
            else
            {
                prep = controlSource != null ? controlSource.GetBowlerPrepCommand() : default;
                bowlerInput.TickPrep(prep);
            }

            if (LocalPlayerBats)
            {
                BatterMoveCommand move = controlSource.GetBatterMoveCommand();
                batterPosition.Tick(move, true);
                if (batterProcedural != null)
                    batterProcedural.SetCreaseMoveInput(batterPosition.MoveInput);
            }

            // Pitch reticle: shown while a human bowler lines up his aim; hidden for the
            // AI (its plan would be spoiled — the human batter reads the bounce point).
            if (bowlerInput != null)
            {
                if (aiBowling) bowlerInput.HideReticle();
                else bowlerInput.ShowReticle();
                if (hud != null)
                {
                    if (aiBowling) hud.HideAim();
                    else hud.ShowAim(FormatAimLabel(bowlerInput.CurrentParameters));
                }
            }

            // Human bowler: the release key starts the run-up. (The AI path returns above.)
            if (!aiBowling)
            {
                BowlerReleaseCommand release = controlSource != null ? controlSource.GetBowlerReleaseCommand() : default;
                if (release.ReleasePressed)
                    BeginRunUp();
            }

            ParkBallInBowlerHand();
        }

        private void ParkBallInBowlerHand()
        {
            if (ballActor == null || ballActor.IsDelivered)
                return;

            if (bowlerProcedural != null && bowlerProcedural.TryGetRightHandPosition(out Vector3 hand))
                ballActor.transform.position = hand;
            else if (bowler != null)
                ballActor.transform.position = bowler.position + Vector3.up * 0.5f;
        }

        /// <summary>Human-readable aim label for the HUD: length band, line and speed.</summary>
        private static string FormatAimLabel(RuntimeDeliveryParameters parameters)
        {
            if (parameters == null)
                return string.Empty;

            string lengthBand;
            if (parameters.pitchLengthMeters <= 2.5f) lengthBand = "Full";
            else if (parameters.pitchLengthMeters >= 6.5f) lengthBand = "Short";
            else lengthBand = "Good";

            string line;
            if (parameters.pitchLineMeters <= -0.15f) line = "Off";
            else if (parameters.pitchLineMeters >= 0.15f) line = "Leg";
            else line = "Middle";

            return lengthBand + " " + parameters.pitchLengthMeters.ToString("F1",
                       System.Globalization.CultureInfo.InvariantCulture) + "m  |  "
                + line + "  |  " + Mathf.RoundToInt(parameters.SpeedKph) + " km/h";
        }

        private void BeginRunUp()
        {
            runUpStarted = false;
            runUpElapsed = 0f;
            Phase = DeliveryPhase.BowlerRunUp;
            if (cameraDirector != null) cameraDirector.NotifyPhase(DeliveryPhase.BowlerRunUp);
            DeliveryPhaseChanged?.Invoke(Phase);

            // Keep the reticle visible through the run-up (it tracks the live aim) — for a
            // human bowler only; an AI delivery keeps its plan hidden.
            if (bowlerInput != null)
            {
                if (AiBowls) bowlerInput.HideReticle();
                else bowlerInput.ShowReticle();
            }

            // Wire the live bowler rig into the foot-foul detector for this delivery.
            if (bowlerInput != null)
                bowlerInput.bowlerTransform = bowler;
        }

        // ------------------------------------------------------------------
        // BowlerRunUp
        // ------------------------------------------------------------------

        private void TickRunUp()
        {
            if (!runUpStarted)
            {
                runUpStarted = true;
                runUpElapsed = 0f;

                Vector3 fromMark = bowlerRunUpMark != null
                    ? bowlerRunUpMark.position
                    : bowler != null ? bowler.position : new Vector3(-0.8f, bowlerRestY, -25f);
                fromMark.y = bowlerRestY;

                // Fixed crease target every delivery. The bowler rig sits back at the
                // run-up mark by the time the next ball starts, so using bowler.position
                // as the destination turned ball 2+ into a run-up that went nowhere
                // (it "arrived" instantly at the mark and released from the wrong spot).
                Vector3 toCrease = new Vector3(0f, bowlerRestY, BowlerCreaseTargetZ);

                if (bowlerProcedural != null)
                    bowlerProcedural.BeginRunUp(fromMark, toCrease, runUpDuration);

                if (fielding != null)
                    fielding.NotifyDeliveryStarted(ballReleasePoint != null ? ballReleasePoint.position : fromMark);

                if (batterPosition != null) batterPosition.NotifyNewDelivery();
                if (running != null) running.NotifyNewDelivery();
            }

            runUpElapsed += Time.deltaTime;
            float progress = runUpDuration > 0.01f ? Mathf.Clamp01(runUpElapsed / runUpDuration) : 1f;
            ParkBallInBowlerHand();

            if (AiBowls)
            {
                // AI bowler: no on-screen release meter; the brain releases at its planned
                // point inside the green window. Foot-foul detection still applies via
                // TickRelease (a genuine overstep still produces a no-ball).
                bowlerInput.TickRelease(new BowlerReleaseCommand { releaseTiming01 = progress });
                if (hud != null)
                    hud.HideBowlerMeter();

                if (ai.ConsumeRunUpRelease(progress))
                {
                    // Force the release through ConsumeRelease with a synthetic press.
                    BowlerReleaseCommand aiRelease = new BowlerReleaseCommand { ReleasePressed = true, releaseTiming01 = progress };
                    if (bowlerInput.ConsumeRelease(aiRelease, out RuntimeDeliveryParameters aiParameters, out bool aiNoBall))
                    {
                        ExecuteRelease(aiParameters, aiNoBall);
                        return;
                    }
                }

                if (progress >= 1f)
                    ExecuteRelease(bowlerInput.CurrentParameters.Clone(), true);
                return;
            }

            BowlerReleaseCommand release = controlSource != null ? controlSource.GetBowlerReleaseCommand() : default;
            release.releaseTiming01 = progress;
            bowlerInput.TickRelease(release);

            if (hud != null)
                hud.ShowBowlerMeter(progress, bowlerInput.CurrentParameters.deliveryName,
                    BowlerInputController.IsRedZone(progress));

            if (bowlerInput.ConsumeRelease(release, out RuntimeDeliveryParameters parameters, out bool isNoBall))
            {
                ExecuteRelease(parameters, isNoBall);
                return;
            }

            // The run-up window closed without a release: deliver anyway as a no-ball
            // (release timing 1.0 is deep in the red zone).
            if (progress >= 1f)
                ExecuteRelease(bowlerInput.CurrentParameters.Clone(), true);
        }

        private void ExecuteRelease(RuntimeDeliveryParameters parameters, bool isNoBall)
        {
            if (hud != null) hud.HideBowlerMeter();
            if (hud != null) hud.HideAim();
            if (bowlerInput != null) bowlerInput.HideReticle();

            pendingIsNoBall = isNoBall;
            wideFlag = false;
            outcomeResolved = false;
            deliveryStartTime = Time.time;

            // Release from the bowler's live hand whenever the procedural rig reports it:
            // the static release point is only a fallback for rigs without a hand socket
            // (releasing from the static point while the hand is mid-run-up shows the
            // ball teleporting and leaves the hand empty through the delivery stride).
            Vector3 releasePosition = bowlerProcedural != null && bowlerProcedural.TryGetRightHandPosition(out Vector3 hand)
                ? hand
                : ballReleasePoint != null
                    ? ballReleasePoint.position
                    : new Vector3(-0.4f, 2.1f, BowlerCreaseTargetZ);

            if (bowling != null && ballPrefab != null)
            {
                ballActor = bowling.Deliver(ballPrefab, reusableBall, releasePosition, parameters, StrikerStumpZ);
                reusableBall = ballActor != null ? ballActor.GetComponent<Rigidbody>() : reusableBall;
            }

            if (batting != null)
                batting.Configure(ballActor, bat, batterProcedural, batter);

            // BallRelease is a one-frame transition state between the run-up and full
            // flight; cameras keyed on it get their release cut before BallInFlight.
            SetDeliveryPhase(DeliveryPhase.BallRelease);

            if (cameraDirector != null)
            {
                cameraDirector.Configure(batter, bowler, ballActor);
                cameraDirector.NotifyPhase(DeliveryPhase.BallRelease);
            }

            prevBallPosition = releasePosition;
            prevBallValid = true;

            Phase = DeliveryPhase.BallInFlight;
            DeliveryPhaseChanged?.Invoke(Phase);
        }

        // ------------------------------------------------------------------
        // BallInFlight / BatsmanReaction / BatSwing
        // ------------------------------------------------------------------

        private void TickBallInFlight()
        {
            if (ballActor == null)
            {
                ResolveDeadBall("no ball actor");
                return;
            }

            if (fielding != null)
            {
                // Keep run-out targeting current even while the ball is still live
                // (fielders can collect and throw before FieldingAndRunning begins).
                Transform atRisk = running != null ? running.RunnerAtRisk(fielding.LastThrowTarget) : null;
                fielding.vulnerableRunner = atRisk;
                fielding.otherRunner = atRisk == running.Striker ? running.NonStriker : running.Striker;
                fielding.Tick(ballActor);
            }

            if (LocalPlayerBats)
            {
                BatterMoveCommand move = controlSource != null ? controlSource.GetBatterMoveCommand() : default;
                batterPosition.Tick(move, !running.IsRunning);
            }
            else
            {
                batterPosition.Tick(default(BatterMoveCommand), false);
            }
            if (batterProcedural != null)
                batterProcedural.SetCreaseMoveInput(batterPosition.MoveInput);

            PollShotInput();

            // Entering the batter's trigger window promotes the state to BatsmanReaction.
            if (Phase == DeliveryPhase.BallInFlight && batting != null && batting.IsBallInTriggerWindow())
                SetDeliveryPhase(DeliveryPhase.BatsmanReaction);

            if (CheckBowled() || CheckWideCrossing())
                return;

            EvaluatePendingRunOut();

            if (ballActor.HasBeenHit)
            {
                OnBallHit();
                return;
            }

            if ((running == null || !running.IsRunning) &&
                (ballActor.transform.position.z > 15.5f ||
                 (Time.time - deliveryStartTime > 1.2f && IsBallStoppedInFlight())))
            {
                ResolveDeadBall("past keeper / at rest");
                return;
            }

            if (Time.time - deliveryStartTime > deliveryTimeoutSeconds)
                ResolveDeadBall("delivery timeout");
        }

        private bool IsBallStoppedInFlight()
        {
            if (ballActor == null) return false;
            Rigidbody body = ballActor.GetComponent<Rigidbody>();
            if (body == null || body.isKinematic) return false;
            return body.linearVelocity.sqrMagnitude < 0.16f && body.angularVelocity.sqrMagnitude < 0.8f;
        }

        private void PollShotInput()
        {
            if (batting == null || ballActor == null || ballActor.HasBeenHit || batting.SwingActive)
                return;

            BatterShotCommand shot;
            if (AiBats)
            {
                // AI batter: fire the planned shot when the ball's remaining time-to-crease
                // drops to the planned reaction time (graded across the timing bands).
                // Delivery context comes from the live (already released) aim.
                if (!ai.TryGetShotCommand(bowlerInput != null ? bowlerInput.CurrentParameters : null,
                        batting.IsBallInTriggerWindow(), batting.EstimatedTimeToCrease, Time.deltaTime, out shot))
                    return;
            }
            else
            {
                shot = controlSource != null ? controlSource.GetBatterShotCommand() : default;
            }

            if (!shot.ShotPressed || shot.shotTypeIndex < 0)
                return;

            if (batting.TryPlayShot(MapShotType(shot.shotTypeIndex), shot.aimOffsetX,
                    MapPowerMode(shot.powerModeIndex), out TimingQuality timing))
            {
                // Surface the timing verdict on the HUD: PERFECT/GOOD/EARLY/LATE/MISSED.
                if (hud != null && !AiBats)
                    hud.ShowTimingFeedback(timing);
            }
            else if (hud != null && !AiBats)
            {
                // The swing input was outside the trigger window entirely — a whiff.
                hud.ShowTimingFeedback(TimingQuality.Missed);
            }
        }

        private void TickBatSwing()
        {
            if (fielding != null)
                fielding.Tick(ballActor);

            // Movement locks while a swing is committed (the position controller also
            // self-locks via SwingActive); keep ticking so the pose stays in sync.
            batterPosition.Tick(default(BatterMoveCommand), false);

            if (CheckBowled())
                return;

            if (ballActor != null && ballActor.HasBeenHit)
            {
                OnBallHit();
                return;
            }

            // Swing wound down with no contact: the ball is still live.
            if (batting != null && !batting.SwingActive)
                SetDeliveryPhase(DeliveryPhase.BallInFlight);

            if (Time.time - deliveryStartTime > deliveryTimeoutSeconds)
                ResolveDeadBall("delivery timeout");
        }

        /// <summary>Swept bowled test: the ball crossed the striker stump line while low and central.</summary>
        private bool CheckBowled()
        {
            if (ballActor == null || ballActor.HasBeenHit || !prevBallValid)
                return false;

            Vector3 now = ballActor.transform.position;
            bool crossed = prevBallPosition.z < StrikerStumpZ && now.z >= StrikerStumpZ;
            if (!crossed)
                return false;

            bool central = Mathf.Abs(now.x) < 0.20f;
            bool height = now.y >= -0.05f && now.y <= 0.75f;
            if (!central || !height)
                return false;

            if (WicketActor.FindStriker() is WicketActor strikerWicket)
                strikerWicket.Break(now, 7f);

            // A bowled dismissal cannot stand on a no-ball: record the no-ball only.
            if (pendingIsNoBall)
                ResolveOutcome(DeliveryOutcome.NoBall(0, 1));
            else
                ResolveOutcome(new DeliveryOutcome(0, ExtraType.None, 0, DismissalType.Bowled));
            return true;
        }

        /// <summary>Lateral wide test at the popping-crease crossing.</summary>
        private bool CheckWideCrossing()
        {
            if (ballActor == null || ballActor.HasBeenHit || wideFlag || !prevBallValid)
                return false;

            Vector3 now = ballActor.transform.position;
            bool crossed = prevBallPosition.z < PoppingCreaseZ && now.z >= PoppingCreaseZ;
            if (crossed && Mathf.Abs(now.x) > wideGuideOffset)
                wideFlag = true;
            return false;
        }

        private void OnBallHit()
        {
            Rigidbody body = ballActor.GetComponent<Rigidbody>();
            hitExitVelocity = body != null ? body.linearVelocity : Vector3.zero;

            if (fielding != null)
                fielding.NotifyBallHit(ballActor, hitExitVelocity);

            if (AiBats)
                ai.NotifyContact();

            if (matchAudio != null)
                matchAudio.PlayBatHit();

            if (cameraDirector != null) cameraDirector.NotifyEvent(CricketCameraDirector.CricketCameraEvent.Shot);

            SetDeliveryPhase(DeliveryPhase.ContactResolved);
        }

        private void TickContactResolved()
        {
            if (fielding != null && ballActor != null)
                fielding.Tick(ballActor);

            if (batting == null || !batting.SwingActive)
            {
                SetDeliveryPhase(DeliveryPhase.FieldingAndRunning);
                if (cameraDirector != null)
                    cameraDirector.NotifyPhase(DeliveryPhase.FieldingAndRunning);
            }
        }

        // ------------------------------------------------------------------
        // FieldingAndRunning and outcome resolution
        // ------------------------------------------------------------------

        private void TickFieldingAndRunning()
        {
            if (ballActor == null)
            {
                ResolveDeadBall("no ball actor");
                return;
            }

            if (fielding != null)
            {
                // Before the first throw of this delivery: aim at the end whose batter
                // is not yet grounded, so a fielder's throw targets the actual run-out
                // risk rather than the geometrically nearer stump end.
                Transform atRisk = running != null ? running.RunnerAtRisk(fielding.LastThrowTarget) : null;
                fielding.vulnerableRunner = atRisk;
                fielding.otherRunner = atRisk == running.Striker ? running.NonStriker : running.Striker;
                fielding.Tick(ballActor);
            }

            // The human's run keys drive the toggle; the AI batsman synthesizes run
            // presses from its post-contact plan.
            BatterRunCommand run = AiBats
                ? ai.GetRunCommand(running)
                : controlSource != null ? controlSource.GetBatterRunCommand() : default;
            if (running != null)
                running.Tick(run, true);

            if (LocalPlayerBats)
            {
                BatterMoveCommand move = controlSource.GetBatterMoveCommand();
                batterPosition.Tick(move, !running.IsRunning);
            }
            else
            {
                batterPosition.Tick(default(BatterMoveCommand), false);
            }

            // Boundary: the rope resolves four or six by whether the ball bounced after the shot.
            if (CricketArena.Core.BoundaryRules.Resolve(ballActor.transform.position, Vector3.zero,
                    ballActor.HasTouchedGroundSinceHit) != BoundaryResult.InPlay)
            {
                ResolveBoundary();
                return;
            }

            EvaluatePendingRunOut();

            // Early resolution: once the ball has come to rest in play (and nobody is holding
            // or about to throw it), resolve immediately instead of burning the timeout.
            if (!pendingRunOutCheck && IsBallAtRest())
            {
                restTimer += Time.deltaTime;
                if (restTimer >= 0.5f)
                {
                    ResolveAtRest();
                    return;
                }
            }
            else
            {
                restTimer = 0f;
            }

            if (Time.time - deliveryStartTime > deliveryTimeoutSeconds)
            {
                ResolveAtRest();
                return;
            }
        }

        /// <summary>The ball is slow enough in play that no more action is possible.</summary>
        private bool IsBallAtRest()
        {
            if (ballActor == null || !ballActor.HasBeenHit)
                return false;
            // A fielder holding the ball is handled by KeeperCollected/Threw events; here we
            // only catch a loose ball that has dribbled to a stop inside the rope.
            Rigidbody body = ballActor.GetComponent<Rigidbody>();
            if (body == null || body.isKinematic)
                return false;
            return body.linearVelocity.sqrMagnitude < 0.09f && body.angularVelocity.sqrMagnitude < 0.6f;
        }

        private void ResolveBoundary()
        {
            int runs = ballActor.HasTouchedGroundSinceHit ? 4 : 6;

            if (matchAudio != null)
                matchAudio.PlayBoundaryCheer();

            if (pendingIsNoBall)
            {
                // Runs off the bat still count on a no-ball; the wicket-stripping and
                // free-hit bookkeeping stay with the rules engine.
                ResolveOutcome(DeliveryOutcome.NoBall(runs, 1, scorerName: Match.Players.Striker.Name));
                return;
            }

            ResolveOutcome(new DeliveryOutcome(runs, ExtraType.None, 0, DismissalType.None,
                scorerName: Match.Players.Striker.Name));
        }

        private void ResolveAtRest()
        {
            int completedRuns = running != null ? running.CompletedRunsThisDelivery : 0;

            if (wideFlag)
            {
                ResolveOutcome(DeliveryOutcome.Wide(completedRuns));
                return;
            }

            if (completedRuns <= 0)
            {
                ResolveDeadBall("no runs completed");
                return;
            }

            if (pendingIsNoBall)
                ResolveOutcome(DeliveryOutcome.NoBall(completedRuns, 1, scorerName: Match.Players.Striker.Name));
            else
                ResolveOutcome(new DeliveryOutcome(completedRuns, ExtraType.None, 0, DismissalType.None,
                    scorerName: Match.Players.Striker.Name));
        }

        private void ResolveDeadBall(string reason)
        {
            int completedRuns = running != null ? running.CompletedRunsThisDelivery : 0;

            if (wideFlag)
            {
                ResolveOutcome(DeliveryOutcome.Wide(completedRuns));
                return;
            }

            // Byes: the batter never touched it but the runners completed runs.
            if ((ballActor == null || !ballActor.HasBeenHit) && completedRuns > 0)
            {
                ResolveOutcome(DeliveryOutcome.Bye(completedRuns));
                return;
            }

            ResolveOutcome(DeliveryOutcome.DotBall());
        }

        // ------------------------------------------------------------------
        // Fielding events (wired in ConfigureSubsystems)
        // ------------------------------------------------------------------

        private void OnFieldingCatchCompleted(FielderActor fielder)
        {
            if (outcomeResolved || ballActor == null || !ballActor.HasBeenHit)
                return;

            if (matchAudio != null)
                matchAudio.PlayKeeperCatch();

            if (pendingIsNoBall)
            {
                ResolveOutcome(DeliveryOutcome.NoBall(0, 1));
                return;
            }

            ResolveOutcome(new DeliveryOutcome(0, ExtraType.None, 0, DismissalType.Caught));
        }

        private void OnFieldingThrowCompleted(FielderActor fielder)
        {
            if (outcomeResolved || running == null || fielding == null)
                return;

            // The throw is now in the air; the run-out is evaluated only when the ball
            // actually arrives at the targeted stump end (see EvaluatePendingRunOut).
            Transform atRisk = running.RunnerAtRisk(fielding.LastThrowTarget);
            if (atRisk == null)
                return;

            pendingRunOutCheck = true;
            pendingRunOutRunner = atRisk;
            pendingRunOutRunnerName = atRisk == running.Striker
                ? Match.Players.Striker.Name
                : Match.Players.NonStriker.Name;

            // Keep the next throw aim at the vulnerable end, not just the nearer one.
            fielding.vulnerableRunner = atRisk;
            fielding.otherRunner = atRisk == running.Striker ? running.NonStriker : running.Striker;
        }

        /// <summary>
        /// Evaluates the in-flight throw each frame: when the ball closes on the targeted
        /// stump end, the at-risk runner who is still out of their ground is run out.
        /// The wicket breaks only if a batter is actually dismissed.
        /// </summary>
        private void EvaluatePendingRunOut()
        {
            if (!pendingRunOutCheck || outcomeResolved || ballActor == null || running == null || fielding == null)
                return;

            Vector3 target = fielding.LastThrowTarget;
            Vector3 position = ballActor.transform.position;

            // Ball arrives at the stump end: flat distance to the target line + a low height.
            bool arrived =
                Mathf.Abs(position.z - target.z) <= 0.55f &&
                Mathf.Abs(position.x - target.x) <= 0.9f &&
                position.y <= 1.6f;

            if (!arrived)
            {
                // Throw missed everything or was cut off — drop the pending check once the
                // ball clearly passes the target plane or stops short.
                bool passedTarget = (position.z - target.z) * Mathf.Sign(target.z) > 1.2f;
                if (passedTarget || !ballActor.gameObject.activeInHierarchy)
                    pendingRunOutCheck = false;
                return;
            }

            pendingRunOutCheck = false;

            // Re-check grounding at the moment of arrival: the runner may still be short.
            Transform atRisk = pendingRunOutRunner;
            if (atRisk == null || RunningBetweenWicketsController.IsBatterBehindCrease(atRisk, target.z >= 0f
                    ? RunningBetweenWicketsController.StrikerEndCreaseZ
                    : RunningBetweenWicketsController.BowlerEndCreaseZ))
                return;

            WicketActor endWicket = target.z >= 0f ? WicketActor.FindStriker() : WicketActor.FindBowler();
            if (endWicket != null)
                endWicket.Break(atRisk.position, 5f);

            ResolveOutcome(new DeliveryOutcome(0, ExtraType.None, 0, DismissalType.RunOut,
                scorerName: pendingRunOutRunnerName));
        }

        private void OnFieldingKeeperCollected()
        {
            if (outcomeResolved || ballActor == null)
                return;

            int completedRuns = running != null ? running.CompletedRunsThisDelivery : 0;

            if (wideFlag)
            {
                ResolveOutcome(DeliveryOutcome.Wide(completedRuns));
                return;
            }

            if (!ballActor.HasBeenHit && completedRuns > 0)
            {
                ResolveOutcome(DeliveryOutcome.Bye(completedRuns));
                return;
            }

            ResolveDeadBall("keeper collected");
        }

        private void OnFieldingBoundaryCrossed(FielderActor fielder)
        {
            if (outcomeResolved)
                return;
            ResolveBoundary();
        }

        // ------------------------------------------------------------------
        // Outcome recording
        // ------------------------------------------------------------------

        private void ResolveOutcome(DeliveryOutcome outcome)
        {
            if (outcomeResolved)
                return;
            outcomeResolved = true;

            if (Match.Phase != MatchPhase.FirstInnings && Match.Phase != MatchPhase.SecondInnings)
            {
                // A stray resolution after the innings flipped (break/completed): the rules
                // engine would throw. Drop the delivery — the match flow has moved on.
                Debug.Log("[CricketStadiumMatchController] Delivery resolved after the innings ended; ignored.", this);
                return;
            }

            if (outcome.IsWicket && hud != null && hud.Banner != null)
                hud.Banner.ShowWicket();
            if (outcome.IsWicket && matchAudio != null)
                matchAudio.PlayWicketShatter();
            if (outcome.IsWicket && cameraDirector != null)
                cameraDirector.NotifyEvent(CricketCameraDirector.CricketCameraEvent.Wicket);

            Match.RecordDelivery(outcome);

            Phase = DeliveryPhase.DeliveryOutcomeEvaluated;
            if (cameraDirector != null)
                cameraDirector.NotifyPhase(Phase);
            DeliveryPhaseChanged?.Invoke(Phase);
        }

        private void OnDeliveryRecorded(InningsScorecard innings, DeliveryOutcome outcome)
        {
            if (innings.IsNextBallFreeHit && hud != null && hud.Banner != null)
                hud.Banner.ShowFreeHit();

            if (hud == null || hud.Banner == null)
                return;

            if (outcome.Extra == ExtraType.Wide)
                hud.Banner.ShowWide();
            else if (outcome.Extra == ExtraType.NoBall)
                hud.Banner.ShowNoBall();
            else if (outcome.BatterRuns >= 6)
                hud.Banner.ShowSix();
            else if (outcome.BatterRuns >= 4)
                hud.Banner.ShowFour();
            else if (outcome.BatterRuns == 0 && !outcome.IsWicket)
                hud.Banner.ShowDotBall();
        }

        private void OnOverCompleted(int completedOvers)
        {
            // Rotate to the next bowler in the squad for the new over.
            int bowlerCount = Match.Players.BowlingBowlers.Count;
            if (bowlerCount > 1)
            {
                int next = (Match.Players.CurrentBowlerIndex + 1) % bowlerCount;
                Match.Players.SetNextBowler(next);
            }

            if (hud != null && hud.Banner != null)
                hud.Banner.ShowOverComplete();
        }

        // ------------------------------------------------------------------
        // Reset / innings flow
        // ------------------------------------------------------------------

        private void ResetForNextDelivery()
        {
            WicketActor.ResetAll();

            if (ballActor != null)
                ballActor.ResetForDelivery();

            if (running != null) running.NotifyNewDelivery();
            if (fielding != null) fielding.ResetPositions();

            Phase = DeliveryPhase.ResetForNextDelivery;

            if (Match.Phase == MatchPhase.InningsBreak || Match.Phase == MatchPhase.Completed ||
                Match.Phase == MatchPhase.Abandoned)
            {
                // The InningsSummaryPanel shows itself on the phase change and raises
                // ContinueRequested when the player advances the match.
                Phase = DeliveryPhase.BowlerPreparation;
                if (cameraDirector != null)
                    cameraDirector.SetIdle(true);
                DeliveryPhaseChanged?.Invoke(Phase);
                return;
            }

            EnterPreparation();
        }

        private void OnInningsBreakContinue()
        {
            if (Match.Phase != MatchPhase.InningsBreak)
                return;

            Match.StartSecondInnings();
            ApplyRoleBindings();
            fielding.Setup(fieldPreset, currentFieldingKit);
            RefreshCameraSecondaryTargets();
            EnterPreparation();
        }

        /// <summary>
        /// "Play Again" from the match-result panel: the rules engine is one-shot, so a
        /// restart rebuilds the MatchController (with a fresh scorecard/player state) and
        /// rebinds every subscriber, then starts the first innings again.
        /// </summary>
        private void OnPlayAgainRequested()
        {
            if (Match == null || Match.Phase != MatchPhase.Completed)
                return;

            Match.DeliveryRecorded -= OnDeliveryRecorded;
            Match.OverCompleted -= OnOverCompleted;
            hud.UnbindEvents();
            summaryPanel.UnbindEvents();
            resultPanel.UnbindEvents();

            BuildMatchEngine();

            hud.Configure(Match);
            summaryPanel.Configure(Match);
            resultPanel.Configure(Match);
            StartMatchNow();
        }

        /// <summary>
        /// Ensures the two batting rigs stay anchored to their proper ends (+Z striker facing
        /// the bowler, -Z non-striker facing down the pitch) whenever strike changes on the
        /// scorecard — BattingController and BatterPositionController own the +Z batter rig,
        /// so rotating it 180 degrees would point the bat swing toward the wicketkeeper.
        /// </summary>
        private void SyncStrikeRotation()
        {
            if (batter == null || nonStriker == null)
                return;

            int currentStrikerIndex = Match != null && Match.Players != null ? Match.Players.StrikerIndex : -1;
            if (strikerIndexAtPreparation < 0)
            {
                strikerIndexAtPreparation = currentStrikerIndex;
                return;
            }
            if (currentStrikerIndex == strikerIndexAtPreparation)
                return;

            strikerIndexAtPreparation = currentStrikerIndex;

            batter.SetPositionAndRotation(
                new Vector3(0.25f, batter.position.y, RunningBetweenWicketsController.StrikerGuardZ),
                Quaternion.identity);
            nonStriker.SetPositionAndRotation(
                new Vector3(-0.35f, nonStriker.position.y, -RunningBetweenWicketsController.StrikerGuardZ),
                Quaternion.identity);
        }

        private void EnterPreparation()
        {
            wideFlag = false;
            outcomeResolved = false;
            pendingIsNoBall = false;
            prevBallValid = false;
            pendingRunOutCheck = false;
            pendingRunOutRunner = null;
            pendingRunOutRunnerName = null;
            restTimer = 0f;

            if (bowler != null)
            {
                Vector3 mark = bowlerRunUpMark != null
                    ? bowlerRunUpMark.position
                    : new Vector3(-0.8f, bowlerRestY, -25f);
                bowler.SetPositionAndRotation(
                    new Vector3(mark.x, bowlerRestY, mark.z),
                    Quaternion.identity);
            }

            SyncStrikeRotation();
            ParkBallInBowlerHand();

            // Fresh AI delivery plan (bowling line/length/timing + batting reaction).
            // Harmless in hotseat mode (the opponent is never consulted there).
            ai.BeginDelivery();

            if (cameraDirector != null)
                cameraDirector.NotifyPhase(DeliveryPhase.BowlerPreparation);
            Phase = DeliveryPhase.BowlerPreparation;
            DeliveryPhaseChanged?.Invoke(Phase);
        }

        private void SetDeliveryPhase(DeliveryPhase next)
        {
            if (Phase == next)
                return;
            Phase = next;
            DeliveryPhaseChanged?.Invoke(Phase);
        }

        // ------------------------------------------------------------------
        // Loopback snapshot
        // ------------------------------------------------------------------

        private void SubmitSnapshot()
        {
            if (loopback == null)
                return;

            SimulationStateSnapshot snapshot = SimulationStateSnapshot.Empty;
            snapshot.phaseIndex = (int)Phase;
            snapshot.frameId = Time.frameCount;
            snapshot.battingPlayerIndex = Match.Players.BattingPlayerIndex;
            snapshot.bowlerIndex = Match.Players.CurrentBowlerIndex;
            snapshot.strikerIndex = Match.Players.StrikerIndex;

            if (ballActor != null)
            {
                snapshot.ballPosition3 = SimulationStateSnapshot.FromVector3(ballActor.transform.position);
                Rigidbody body = ballActor.GetComponent<Rigidbody>();
                snapshot.ballVelocity3 = SimulationStateSnapshot.FromVector3(body != null ? body.linearVelocity : Vector3.zero);
            }
            if (batter != null)
                snapshot.strikerPosition3 = SimulationStateSnapshot.FromVector3(batter.position);
            if (nonStriker != null)
                snapshot.nonStrikerPosition3 = SimulationStateSnapshot.FromVector3(nonStriker.position);
            if (bowler != null)
                snapshot.bowlerPosition3 = SimulationStateSnapshot.FromVector3(bowler.position);

            Camera camera = cameraDirector != null ? cameraDirector.ActiveCamera : Camera.main;
            if (camera != null)
            {
                snapshot.cameraPosition3 = SimulationStateSnapshot.FromVector3(camera.transform.position);
                snapshot.cameraEulerAngles3 = SimulationStateSnapshot.FromVector3(camera.transform.eulerAngles);
            }

            loopback.SubmitSnapshot(snapshot);
        }

        // ------------------------------------------------------------------
        // Command mapping helpers
        // ------------------------------------------------------------------

        /// <summary>
        /// Maps the source's shot index onto a ShotType. The source resolves the full
        /// nine-value grid (shot family key + held direction), so a straight clamp keeps
        /// every ShotType reachable; the clamp only guards against bad indices.
        /// </summary>
        private static Batting.ShotType MapShotType(int shotTypeIndex)
        {
            // Gameplay ShotType (Batting namespace) — fully qualified because
            // CricketGame.Gameplay.Animation defines a same-named enum.
            return (Batting.ShotType)Mathf.Clamp(shotTypeIndex, 0, (int)Batting.ShotType.LateDefence);
        }

        /// <summary>Maps the source's power-mode index onto ShotPowerMode (enum order matches).</summary>
        private static ShotPowerMode MapPowerMode(int powerModeIndex)
        {
            return (ShotPowerMode)Mathf.Clamp(powerModeIndex, 0, 2);
        }

        /// <summary>Bowler-type line for the H-key Controls Legend.</summary>
        private string FormatBowlerTypeLabel()
        {
            if (Match == null)
                return "—";
            BowlerType type = bowlerInput != null ? bowlerInput.SelectedType : BowlerType.Fast;
            string name = type.ToString();
            bool humanBowls = localInput != null && Match.Players != null &&
                localInput.LocalPerspectivePlayerIndex == Match.Players.BowlingPlayerIndex;
            string cycleKey = localInput != null && localInput.HotseatPerspectiveSwitching &&
                localInput.LocalPerspectivePlayerIndex == 2 ? "U" : "T";
            string keyHint = humanBowls ? " (" + cycleKey + " to cycle)" : string.Empty;
            return name + keyHint;
        }

        /// <summary>Power-mode line for the H-key Controls Legend.</summary>
        private string FormatPowerModeLabel()
        {
            if (localInput == null || Match == null ||
                localInput.LocalPerspectivePlayerIndex != Match.Players.BattingPlayerIndex)
                return "—";
            int index = Mathf.Clamp(localInput.SelectedPowerModeIndex, 0, 2);
            string name = ((ShotPowerMode)index).ToString();
            bool p2Hotseat = localInput.HotseatPerspectiveSwitching && localInput.LocalPerspectivePlayerIndex == 2;
            return name + (p2Hotseat ? " (Comma to cycle, Right Shift for lofted)" : " (Shift tap to cycle, hold for lofted)");
        }

        // ------------------------------------------------------------------
        // Fielding event wiring (called from ConfigureSubsystems via FieldingManager)
        // ------------------------------------------------------------------

        private void OnEnable()
        {
            if (fielding != null)
            {
                fielding.CatchCompleted += OnFieldingCatchCompleted;
                fielding.ThrowCompleted += OnFieldingThrowCompleted;
                fielding.KeeperCollected += OnFieldingKeeperCollected;
                fielding.BoundaryCrossed += OnFieldingBoundaryCrossed;
            }
        }

        private void OnDisable()
        {
            if (fielding != null)
            {
                fielding.CatchCompleted -= OnFieldingCatchCompleted;
                fielding.ThrowCompleted -= OnFieldingThrowCompleted;
                fielding.KeeperCollected -= OnFieldingKeeperCollected;
                fielding.BoundaryCrossed -= OnFieldingBoundaryCrossed;
            }
        }
    }
}
