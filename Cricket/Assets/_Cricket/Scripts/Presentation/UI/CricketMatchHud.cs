using System;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using CricketGame.Core;
using CricketGame.Gameplay.Batting;

namespace CricketGame.Presentation
{
    /// <summary>
    /// Broadcast-style match HUD built entirely in code (no prefabs): a top scoreboard
    /// bar with the score, overs, target, run rates, the last six ball notations, the
    /// strike pair and the current bowler's figures, a free-hit call-out, and a bottom
    /// bowler timing meter. Binds to <see cref="MatchController"/> events, refreshes on
    /// a low-rate poll as a safety net, and is null-safe throughout so it never throws
    /// during play.
    /// </summary>
    public sealed class CricketMatchHud : MonoBehaviour
    {
        [Header("Optional canvas")]
        [Tooltip("Canvas to attach the HUD to. When null the HUD finds an overlay canvas in the scene or builds its own.")]
        [SerializeField] private Canvas hudCanvas;

        [Header("Layout")]
        [SerializeField, Min(72f)] private float topBarHeight = 200f;
        [SerializeField, Min(20f)] private float meterHeight = 44f;

        [Header("Refresh")]
        [Tooltip("Safety-net poll interval. Match events drive the primary refreshes.")]
        [SerializeField, Min(0.05f)] private float refreshInterval = 0.25f;

        private static readonly Color ScoreboardBackground = new Color(0.045f, 0.075f, 0.12f, 0.94f);
        private static readonly Color WicketColor = new Color(0.92f, 0.16f, 0.14f, 1f);
        private static readonly Color FreeHitColor = new Color(0.96f, 0.88f, 0.18f, 1f);
        private static readonly Color MutedTextColor = new Color(0.72f, 0.82f, 0.95f, 1f);
        private static readonly Color GuardTextColor = new Color(0.65f, 0.9f, 0.7f, 1f);
        private static readonly Color MeterGreen = new Color(0.18f, 0.72f, 0.30f, 1f);
        private static readonly Color MeterRed = new Color(0.82f, 0.16f, 0.14f, 1f);
        private static readonly Color TimingPerfectColor = new Color(1f, 0.82f, 0.15f, 1f);
        private static readonly Color TimingGoodColor = new Color(0.30f, 0.90f, 0.35f, 1f);
        private static readonly Color TimingMistimedColor = new Color(1f, 0.55f, 0.10f, 1f);
        private static readonly Color TimingMissedColor = new Color(0.92f, 0.20f, 0.16f, 1f);

        private static Font cachedFont;
        private static bool fontLoadAttempted;

        private MatchController match;
        private BatterPositionController guardSource;
        private string lastGuardLabel;
        private float refreshTimer;
        private float wicketFlashRemaining;
        private Coroutine wicketFlashRoutine;
        private float baseFreeHitY;

        private Transform contentRoot;
        private Canvas rootCanvas;
        private GameObject ownedCanvasObject;
        private Text teamScoreText;
        private Text versusText;
        private Text oversText;
        private Text targetText;
        private Text runRateText;
        private Text lastBallsText;
        private Text strikerText;
        private Text nonStrikerText;
        private Text bowlerText;
        private Text guardText;
        private Text freeHitText;
        private Text wicketFlashText;
        private Text aimText;
        private Image meterFill;
        private Text meterLabel;
        private Transform meterGroup;
        private Text timingFeedbackText;
        private float timingFeedbackRemaining;
        private Text swingWindowText;
        private Text controlsHintText;
        private GameObject controlsLegend;
        private Text controlsLegendText;
        private bool legendVisible;
        private bool legendBuildAttempted;
        private Func<string> bowlerTypeLabelSource;
        private Func<string> powerModeLabelSource;
        private bool buildAttempted;

        // ---- Public API -----------------------------------------------------------

        public Text TeamScoreText => teamScoreText;
        public Text VersusText => versusText;
        public Text OversText => oversText;
        public Text TargetText => targetText;
        public Text RunRateText => runRateText;
        public Text LastBallsText => lastBallsText;
        public Text StrikerText => strikerText;
        public Text NonStrikerText => nonStrikerText;
        public Text BowlerText => bowlerText;
        public Text GuardText => guardText;
        public Text FreeHitText => freeHitText;
        public Text WicketFlashText => wicketFlashText;
        public Text AimText => aimText;

        /// <summary>Event banner wired under the HUD canvas (null until the HUD builds).</summary>
        public CricketHudEventBanner Banner { get; private set; }

        /// <summary>
        /// Optional label sources for the H-key Controls Legend: the current bowler type
        /// ("Fast / Swing / Spin") and the selected power mode ("Defensive / Balanced /
        /// Lofted"). Pass null to show a dash instead.
        /// </summary>
        public void BindLegendSources(Func<string> bowlerTypeLabel, Func<string> powerModeLabel)
        {
            bowlerTypeLabelSource = bowlerTypeLabel;
            powerModeLabelSource = powerModeLabel;
        }

        /// <summary>True when the HUD has built its canvas/scoreboard.</summary>
        public bool IsBuilt => contentRoot != null;

        /// <summary>
        /// Binds the HUD to a match: subscribes to DeliveryRecorded / PhaseChanged /
        /// OverCompleted and builds the overlay canvas when none is assigned.
        /// </summary>
        public void Configure(MatchController match)
        {
            if (match == null)
                return;

            UnbindEvents();
            this.match = match;
            match.DeliveryRecorded += OnDeliveryRecorded;
            match.PhaseChanged += OnPhaseChanged;
            match.OverCompleted += OnOverCompleted;

            BuildHudIfNeeded();
            Refresh();
        }

        /// <summary>Unsubscribes from the bound match's events. Safe to call repeatedly.</summary>
        public void UnbindEvents()
        {
            if (match == null)
                return;

            match.DeliveryRecorded -= OnDeliveryRecorded;
            match.PhaseChanged -= OnPhaseChanged;
            match.OverCompleted -= OnOverCompleted;
        }

        /// <summary>
        /// Shows the bowler timing strip at the bottom of the screen. The horizontal
        /// fill is clamped to <paramref name="timing01"/>, tinted green-to-red with
        /// the fill (full red when <paramref name="redZone"/>), with
        /// <paramref name="deliveryName"/> as its label.
        /// </summary>
        public void ShowBowlerMeter(float timing01, string deliveryName, bool redZone)
        {
            BuildHudIfNeeded();
            if (meterGroup == null)
                return;

            meterGroup.gameObject.SetActive(true);
            float t = Mathf.Clamp01(timing01);
            if (meterFill != null)
            {
                meterFill.color = redZone ? WicketColor : Color.Lerp(MeterGreen, MeterRed, t);
                RectTransform fillRect = meterFill.rectTransform;
                fillRect.anchorMin = Vector2.zero;
                fillRect.anchorMax = new Vector2(t, 1f);
                fillRect.offsetMin = new Vector2(3f, 3f);
                fillRect.offsetMax = new Vector2(-3f, -3f);
            }
            if (meterLabel != null)
                meterLabel.text = string.IsNullOrEmpty(deliveryName) ? string.Empty : deliveryName;
        }

        /// <summary>Dismisses the bowler timing strip.</summary>
        public void HideBowlerMeter()
        {
            if (meterGroup != null)
                meterGroup.gameObject.SetActive(false);
        }

        /// <summary>
        /// Shows the delivery-aim readout (length / line / speed) while the bowler is
        /// choosing a delivery. Pass an empty label to hide.
        /// </summary>
        public void ShowAim(string label)
        {
            BuildHudIfNeeded();
            if (aimText == null)
                return;

            bool visible = !string.IsNullOrEmpty(label);
            aimText.text = visible ? label : string.Empty;
            if (aimText.gameObject.activeSelf != visible)
                aimText.gameObject.SetActive(visible);
        }

        /// <summary>Dismisses the delivery-aim readout.</summary>
        public void HideAim()
        {
            if (aimText != null && aimText.gameObject.activeSelf)
                aimText.gameObject.SetActive(false);
        }

        /// <summary>
        /// Floating timing feedback over the batter's end: PERFECT / GOOD / EARLY /
        /// LATE / MISSED, colour-coded, fading out over about a second.
        /// </summary>
        public void ShowTimingFeedback(TimingQuality timing)
        {
            BuildHudIfNeeded();
            if (timingFeedbackText == null)
                return;

            string label;
            Color color;
            switch (timing)
            {
                case TimingQuality.Perfect:
                    label = "PERFECT";
                    color = TimingPerfectColor;
                    break;
                case TimingQuality.Good:
                    label = "GOOD";
                    color = TimingGoodColor;
                    break;
                case TimingQuality.Early:
                    label = "EARLY";
                    color = TimingMistimedColor;
                    break;
                case TimingQuality.Late:
                    label = "LATE";
                    color = TimingMistimedColor;
                    break;
                default:
                    label = "MISSED";
                    color = TimingMissedColor;
                    break;
            }

            timingFeedbackText.text = label;
            timingFeedbackText.color = color;
            timingFeedbackText.gameObject.SetActive(true);
            timingFeedbackRemaining = 1.1f;
        }

        /// <summary>
        /// Shows or hides the SWING window indicator ("SWING WINDOW" while the incoming
        /// ball is inside the batter's trigger window, blank otherwise). Called every
        /// frame the HUD is bound to a live match.
        /// </summary>
        public void SetSwingWindowVisible(bool visible)
        {
            if (swingWindowText == null)
                return;
            if (visible && !swingWindowText.gameObject.activeSelf)
            {
                swingWindowText.gameObject.SetActive(true);
            }
            else if (!visible && swingWindowText.gameObject.activeSelf)
            {
                swingWindowText.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// Tracks a batter's crease guard ("Middle" / "Off Stump" / "Leg Stump").
        /// The label is re-read every frame while bound.
        /// </summary>
        public void BindGuard(BatterPositionController guard)
        {
            guardSource = guard;
            lastGuardLabel = null;
            RefreshGuardLabel();
        }

        /// <summary>Re-reads the whole match state into the HUD fields.</summary>
        public void Refresh()
        {
            BuildHudIfNeeded();
            if (contentRoot == null)
                return;

            InningsScorecard innings = match != null ? match.CurrentInnings : null;
            bool secondInnings = match != null && match.IsSecondInnings;

            if (innings == null)
            {
                SetText(teamScoreText, string.Empty);
                SetText(versusText, string.Empty);
                SetText(oversText, string.Empty);
                SetText(targetText, string.Empty);
                SetText(runRateText, string.Empty);
                SetText(lastBallsText, string.Empty);
                SetText(strikerText, string.Empty);
                SetText(nonStrikerText, string.Empty);
                SetText(bowlerText, string.Empty);
                if (freeHitText != null)
                    freeHitText.gameObject.SetActive(false);
                return;
            }

            SetText(teamScoreText, FormatTeamLine(innings, secondInnings));
            SetText(versusText, FormatVersusLine());
            SetText(oversText, "Overs " + innings.OversDisplay + " / " + TotalOvers());
            SetText(targetText, secondInnings && match != null ? "Target " + match.Target : string.Empty);
            SetText(runRateText, FormatRunRates(innings, secondInnings));
            SetText(lastBallsText, FormatLastBalls(innings));
            SetText(strikerText, FormatStrikerLine());
            SetText(nonStrikerText, FormatNonStrikerLine());
            SetText(bowlerText, FormatBowlerLine());

            if (freeHitText != null)
                freeHitText.gameObject.SetActive(innings.IsNextBallFreeHit);

            if (legendVisible)
                RefreshControlsLegendText();
        }

        // ---- Unity lifecycle ------------------------------------------------------

        private void Awake()
        {
            BuildHudIfNeeded();
        }

        private void Update()
        {
            if (guardSource != null)
                RefreshGuardLabel();

            TickControlsLegendToggle();

            if (match == null)
                return;

            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer <= 0f)
            {
                refreshTimer = refreshInterval;
                Refresh();
            }

            if (timingFeedbackRemaining > 0f)
            {
                timingFeedbackRemaining -= Time.unscaledDeltaTime;
                if (timingFeedbackRemaining <= 0f && timingFeedbackText != null)
                    timingFeedbackText.gameObject.SetActive(false);
            }

            if (wicketFlashRemaining > 0f)
            {
                wicketFlashRemaining -= Time.unscaledDeltaTime;
                if (wicketFlashRemaining <= 0f && wicketFlashText != null)
                    wicketFlashText.gameObject.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            UnbindEvents();
            if (wicketFlashRoutine != null)
            {
                StopCoroutine(wicketFlashRoutine);
                wicketFlashRoutine = null;
            }
            if (contentRoot != null)
                Destroy(contentRoot.gameObject);
            if (meterGroup != null)
                Destroy(meterGroup.gameObject);
            if (ownedCanvasObject != null)
            {
                Destroy(ownedCanvasObject);
                ownedCanvasObject = null;
            }
        }

        // ---- Event handlers --------------------------------------------------------

        private void OnDeliveryRecorded(InningsScorecard innings, DeliveryOutcome outcome)
        {
            if (outcome != null && outcome.IsWicket && wicketFlashText != null)
            {
                wicketFlashText.text = "WICKET";
                wicketFlashText.color = WicketColor;
                wicketFlashText.gameObject.SetActive(true);
                wicketFlashRemaining = 1.1f;
                if (wicketFlashRoutine == null && isActiveAndEnabled)
                    wicketFlashRoutine = StartCoroutine(ClearWicketFlashRoutine());
            }

            if (freeHitText != null && innings != null)
                freeHitText.gameObject.SetActive(innings.IsNextBallFreeHit);

            Refresh();
        }

        private void OnPhaseChanged(MatchPhase phase)
        {
            // Batting sides and which innings is "current" flip at phase boundaries;
            // a full refresh picks all of that up.
            if (freeHitText != null && match != null && match.CurrentInnings != null)
                freeHitText.gameObject.SetActive(match.CurrentInnings.IsNextBallFreeHit);
            Refresh();
        }

        private void OnOverCompleted(int completedOvers)
        {
            // The payload (over index) is not displayed directly; bowler figures and
            // overs come from the scorecard, so this is simply another refresh nudge.
            Refresh();
        }

        private System.Collections.IEnumerator ClearWicketFlashRoutine()
        {
            yield return new WaitForSecondsRealtime(1.2f);
            wicketFlashRemaining = 0f;
            if (wicketFlashText != null)
                wicketFlashText.gameObject.SetActive(false);
            wicketFlashRoutine = null;
        }

        // ---- Controls legend (H) ----------------------------------------------------

        private void TickControlsLegendToggle()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.hKey.wasPressedThisFrame)
            {
                legendVisible = !legendVisible;
                EnsureControlsLegendBuilt();
                if (controlsLegend != null)
                {
                    controlsLegend.SetActive(legendVisible);
                    if (legendVisible)
                        RefreshControlsLegendText();
                }
            }
        }

        private void EnsureControlsLegendBuilt()
        {
            if (legendBuildAttempted)
                return;
            legendBuildAttempted = true;

            try
            {
                rootCanvas = rootCanvas != null ? rootCanvas : FindSceneOverlayCanvasOrBuild();
                if (rootCanvas == null)
                    return;

                controlsLegend = new GameObject("ControlsLegend");
                controlsLegend.transform.SetParent(rootCanvas.transform, false);

                RectTransform legendRect = controlsLegend.AddComponent<RectTransform>();
                legendRect.anchorMin = new Vector2(0f, 0f);
                legendRect.anchorMax = new Vector2(0f, 0f);
                legendRect.pivot = new Vector2(0f, 0f);
                legendRect.anchoredPosition = new Vector2(18f, 18f);
                legendRect.sizeDelta = new Vector2(560f, 470f);

                Image background = controlsLegend.AddComponent<Image>();
                background.color = new Color(0.03f, 0.05f, 0.09f, 0.88f);
                background.raycastTarget = false;

                VerticalLayoutGroup layout = controlsLegend.AddComponent<VerticalLayoutGroup>();
                layout.padding = new RectOffset(18, 18, 14, 14);
                layout.spacing = 4f;
                layout.childAlignment = TextAnchor.UpperLeft;
                layout.childControlWidth = true;
                layout.childControlHeight = true;
                layout.childForceExpandWidth = true;
                layout.childForceExpandHeight = false;

                controlsLegendText = CreateLegendText(controlsLegend.transform, "LegendText");
                RefreshControlsLegendText();
                controlsLegend.SetActive(legendVisible);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                controlsLegend = null;
            }
        }

        private void RefreshControlsLegendText()
        {
            if (controlsLegendText == null)
                return;

            string bowlerType = bowlerTypeLabelSource != null ? bowlerTypeLabelSource.Invoke() : null;
            string powerMode = powerModeLabelSource != null ? powerModeLabelSource.Invoke() : null;

            StringBuilder sb = new StringBuilder(512);
            sb.AppendLine("CONTROLS  (H to hide)");
            sb.AppendLine("— Batting (P1 keys) —");
            sb.AppendLine("A/D strafe • W/S forward-back • C re-center");
            sb.AppendLine("J/K/L shot family + held direction picks variant");
            sb.AppendLine("Shift tap: cycle power • Shift hold: lofted shot");
            sb.AppendLine("R: start run • R again: cancel run");
            sb.AppendLine("— Bowling (P1 keys) —");
            sb.AppendLine("Arrows: pitch length/line • T: bowler type • C: field preset");
            sb.AppendLine("Space: start run-up, press again in the green zone to release");
            sb.AppendLine("— Other —");
            sb.AppendLine("1-6 camera preset • V cycle camera • H this legend");
            sb.Append("Bowler type: ").AppendLine(string.IsNullOrEmpty(bowlerType) ? "—" : bowlerType);
            sb.Append("Power mode: ").AppendLine(string.IsNullOrEmpty(powerMode) ? "—" : powerMode);
            sb.Append("SWING window: press a shot key while the SWING WINDOW badge is up");

            controlsLegendText.text = sb.ToString();
        }

        private Text CreateLegendText(Transform parent, string name)
        {
            GameObject textObject = new GameObject(name);
            textObject.transform.SetParent(parent, false);

            RectTransform rect = textObject.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            Text text = textObject.AddComponent<Text>();
            ConfigureText(text, textObject, 20, TextAnchor.UpperLeft, Color.white);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            return text;
        }

        // ---- Guard ------------------------------------------------------------------

        private void RefreshGuardLabel()
        {
            if (guardText == null)
                return;

            string label = guardSource != null ? guardSource.GuardLabel : string.Empty;
            if (string.Equals(label, lastGuardLabel, StringComparison.Ordinal))
                return;

            lastGuardLabel = label;
            guardText.text = string.IsNullOrEmpty(label) ? string.Empty : "Guard: " + label;
        }

        // ---- Format helpers ---------------------------------------------------------

        private string FormatTeamLine(InningsScorecard innings, bool secondInnings)
        {
            PlayerMatchState players = SafePlayers();
            string team = players == null ? string.Empty
                : secondInnings ? players.Player2TeamName : players.Player1TeamName;
            team = ShortTeamName(team);
            if (string.IsNullOrEmpty(team))
                team = secondInnings ? "Chasing" : "Batting";
            return team + " " + innings.TotalRuns + "/" + innings.Wickets;
        }

        /// <summary>"P1 Team v P2 Team" fixture line above the score, both innings.</summary>
        private string FormatVersusLine()
        {
            PlayerMatchState players = SafePlayers();
            if (players == null)
                return string.Empty;

            string t1 = ShortTeamName(players.Player1TeamName);
            string t2 = ShortTeamName(players.Player2TeamName);
            if (string.IsNullOrEmpty(t1) && string.IsNullOrEmpty(t2))
                return string.Empty;
            if (string.IsNullOrEmpty(t1)) t1 = "Player 1";
            if (string.IsNullOrEmpty(t2)) t2 = "Player 2";
            return t1 + " v " + t2;
        }

        /// <summary>Trims a club name to its first word for the compact scoreboard line.</summary>
        private static string ShortTeamName(string teamName)
        {
            if (string.IsNullOrEmpty(teamName))
                return string.Empty;
            int space = teamName.IndexOf(' ');
            return space > 0 ? teamName.Substring(0, space) : teamName;
        }

        private string FormatRunRates(InningsScorecard innings, bool secondInnings)
        {
            double crr = innings.CurrentRunRate;
            if (!secondInnings)
                return "CRR " + crr.ToString("F1", System.Globalization.CultureInfo.InvariantCulture);

            int totalBalls = innings.LegalBalls + (match != null ? Mathf.Max(0, match.BallsRemaining) : 0);
            int maxOvers = totalBalls > 0 ? Mathf.Max(1, Mathf.RoundToInt(totalBalls / 6f)) : 20;
            double rrr = match != null ? innings.CalculateRequiredRunRate(match.Target, maxOvers) : 0.0;
            return "CRR " + crr.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)
                + " | RRR " + rrr.ToString("F1", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>Total scheduled overs, derived from legal balls + balls remaining.</summary>
        private int TotalOvers()
        {
            if (match == null || match.CurrentInnings == null)
                return 0;

            int totalBalls = match.CurrentInnings.LegalBalls + Mathf.Max(0, match.BallsRemaining);
            return totalBalls > 0 ? Mathf.Max(1, Mathf.RoundToInt(totalBalls / 6f)) : 0;
        }

        private string FormatLastBalls(InningsScorecard innings)
        {
            string[] notations = innings.LastSixBallNotations;
            if (notations == null || notations.Length == 0)
                return string.Empty;

            StringBuilder sb = new StringBuilder(32);
            sb.Append('•');
            for (int i = 0; i < notations.Length; i++)
                sb.Append(' ').Append(notations[i]);
            return sb.ToString();
        }

        /// <summary>"S: name runs (balls)" for the on-strike batter, both innings.</summary>
        private string FormatStrikerLine()
        {
            PlayerMatchState players = SafePlayers();
            if (players == null)
                return string.Empty;

            BatterStats batter = players.Striker;
            if (batter == null)
                return string.Empty;

            return "S: " + batter.Name + " " + batter.Runs + " (" + batter.BallsFaced + ")";
        }

        /// <summary>
        /// "NS: name runs (balls)" for the off-strike batter, shown in both innings —
        /// the non-striker was previously hidden during the chase, losing their score.
        /// </summary>
        private string FormatNonStrikerLine()
        {
            PlayerMatchState players = SafePlayers();
            if (players == null)
                return string.Empty;

            BatterStats batter = players.NonStriker;
            if (batter == null)
                return string.Empty;

            return "NS: " + batter.Name + " " + batter.Runs + " (" + batter.BallsFaced + ")";
        }

        private string FormatBowlerLine()
        {
            PlayerMatchState players = SafePlayers();
            if (players == null)
                return string.Empty;

            BowlerStats bowler = players.CurrentBowler;
            if (bowler == null)
                return string.Empty;

            return "B: " + bowler.Name + " " + bowler.OversDisplay + "-"
                + bowler.Maidens + "-" + bowler.RunsConceded + "-" + bowler.Wickets;
        }

        private PlayerMatchState SafePlayers()
        {
            return match != null ? match.Players : null;
        }

        private static void SetText(Text target, string value)
        {
            if (target != null)
                target.text = value;
        }

        // ---- Canvas + UI construction ------------------------------------------------

        private void BuildHudIfNeeded()
        {
            if (buildAttempted)
                return;
            buildAttempted = true;

            try
            {
                rootCanvas = hudCanvas != null ? hudCanvas : FindSceneOverlayCanvasOrBuild();
                if (rootCanvas == null)
                    return;

                contentRoot = BuildScoreboard(rootCanvas.transform).transform;
                BuildBowlerMeter(rootCanvas.transform);
                BuildAimReadout(rootCanvas.transform);
                BuildTimingFeedback(rootCanvas.transform);
                BuildSwingWindowIndicator(rootCanvas.transform);
                BuildControlsHint(rootCanvas.transform);

                // Wire an event banner on top of the scoreboard for FOUR/SIX/WICKET etc.
                Banner = CricketHudEventBanner.CreateUnder(rootCanvas);
            }
            catch (Exception e)
            {
                // A HUD failure must never take the match down with it.
                Debug.LogException(e);
            }
        }

        private Canvas FindSceneOverlayCanvasOrBuild()
        {
            // Reuse a live overlay canvas from this scene when one exists (some scenes
            // ship a UICanvas); otherwise build an overlay canvas that we own.
            Canvas[] existing = Resources.FindObjectsOfTypeAll<Canvas>();
            foreach (Canvas candidate in existing)
            {
                if (candidate == null || !candidate.isActiveAndEnabled)
                    continue;
                if (candidate.renderMode != RenderMode.ScreenSpaceOverlay)
                    continue;
                if (!candidate.gameObject.scene.IsValid() || candidate.gameObject.scene != gameObject.scene)
                    continue;
                return candidate;
            }

            GameObject canvasObject = new GameObject("CricketMatchHudCanvas");
            ownedCanvasObject = canvasObject;

            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<GraphicRaycaster>();

            if (FindSceneEventSystem() == null)
                canvasObject.AddComponent<EventSystem>();

            return canvas;
        }

        private static EventSystem FindSceneEventSystem()
        {
            EventSystem[] systems = Resources.FindObjectsOfTypeAll<EventSystem>();
            foreach (EventSystem system in systems)
            {
                if (system != null && system.isActiveAndEnabled)
                    return system;
            }
            return null;
        }

        private GameObject BuildScoreboard(Transform canvasRoot)
        {
            GameObject bar = new GameObject("TopScoreboardBar");
            bar.transform.SetParent(canvasRoot, false);

            RectTransform barRect = bar.AddComponent<RectTransform>();
            barRect.anchorMin = new Vector2(0f, 1f);
            barRect.anchorMax = new Vector2(1f, 1f);
            barRect.pivot = new Vector2(0.5f, 1f);
            barRect.anchoredPosition = Vector2.zero;
            barRect.sizeDelta = new Vector2(0f, topBarHeight);

            Image background = bar.AddComponent<Image>();
            background.color = ScoreboardBackground;
            background.raycastTarget = false;

            HorizontalLayoutGroup horizontal = bar.AddComponent<HorizontalLayoutGroup>();
            horizontal.padding = new RectOffset(36, 36, 16, 14);
            horizontal.spacing = 28f;
            horizontal.childAlignment = TextAnchor.MiddleCenter;
            horizontal.childControlWidth = true;
            horizontal.childControlHeight = true;
            horizontal.childForceExpandWidth = true;
            horizontal.childForceExpandHeight = true;

            Transform left = BuildColumn(bar.transform, "LeftColumn", TextAnchor.UpperLeft, 1.35f);
            versusText = CreateColumnText(left, "VersusText", 24, TextAnchor.UpperLeft, MutedTextColor);
            teamScoreText = CreateColumnText(left, "TeamScoreText", 38, TextAnchor.UpperLeft, Color.white);
            lastBallsText = CreateColumnText(left, "LastBallsText", 26, TextAnchor.UpperLeft, MutedTextColor);
            strikerText = CreateColumnText(left, "StrikerText", 26, TextAnchor.UpperLeft, Color.white);
            nonStrikerText = CreateColumnText(left, "NonStrikerText", 26, TextAnchor.UpperLeft, MutedTextColor);

            Transform middle = BuildColumn(bar.transform, "MiddleColumn", TextAnchor.UpperCenter, 1f);
            oversText = CreateColumnText(middle, "OversText", 32, TextAnchor.UpperCenter, Color.white);
            targetText = CreateColumnText(middle, "TargetText", 32, TextAnchor.UpperCenter, Color.white);
            runRateText = CreateColumnText(middle, "RunRateText", 25, TextAnchor.UpperCenter, FreeHitColor);

            Transform right = BuildColumn(bar.transform, "RightColumn", TextAnchor.UpperRight, 1f);
            bowlerText = CreateColumnText(right, "BowlerText", 32, TextAnchor.UpperRight, Color.white);
            guardText = CreateColumnText(right, "GuardText", 25, TextAnchor.UpperRight, GuardTextColor);
            wicketFlashText = CreateColumnText(right, "WicketFlashText", 40, TextAnchor.UpperRight, WicketColor);
            wicketFlashText.text = "WICKET";
            wicketFlashText.gameObject.SetActive(false);

            // Free-hit call-out below the bar, centered.
            baseFreeHitY = -topBarHeight - 34f;
            freeHitText = CreateOverlayText(canvasRoot, "FreeHitText", 76, FreeHitColor, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, baseFreeHitY), new Vector2(1000f, 96f));
            if (freeHitText != null)
            {
                freeHitText.fontStyle = FontStyle.Bold;
                freeHitText.text = "FREE HIT";
                freeHitText.gameObject.SetActive(false);
            }

            return bar;
        }

        private Transform BuildColumn(Transform parent, string name, TextAnchor alignment, float flexibleWidth)
        {
            GameObject column = new GameObject(name);
            column.transform.SetParent(parent, false);

            RectTransform rect = column.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            VerticalLayoutGroup vertical = column.AddComponent<VerticalLayoutGroup>();
            vertical.spacing = 2f;
            vertical.padding = new RectOffset(0, 0, 0, 0);
            vertical.childAlignment = alignment;
            vertical.childControlWidth = true;
            vertical.childControlHeight = true;
            vertical.childForceExpandWidth = true;
            vertical.childForceExpandHeight = false;

            LayoutElement element = column.AddComponent<LayoutElement>();
            element.flexibleWidth = flexibleWidth;

            return column.transform;
        }

        private void BuildBowlerMeter(Transform canvasRoot)
        {
            GameObject group = new GameObject("BowlerMeterGroup");
            group.transform.SetParent(canvasRoot, false);

            RectTransform groupRect = group.AddComponent<RectTransform>();
            groupRect.anchorMin = new Vector2(0.5f, 0f);
            groupRect.anchorMax = new Vector2(0.5f, 0f);
            groupRect.pivot = new Vector2(0.5f, 0f);
            groupRect.anchoredPosition = new Vector2(0f, 34f);
            groupRect.sizeDelta = new Vector2(760f, meterHeight + 6f);

            Image frame = group.AddComponent<Image>();
            frame.color = new Color(0f, 0f, 0f, 0.62f);
            frame.raycastTarget = false;

            // Fill: a child Image stretched to a horizontal fraction of the frame.
            GameObject fillObject = new GameObject("MeterFill");
            fillObject.transform.SetParent(group.transform, false);
            RectTransform fillRect = fillObject.AddComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = new Vector2(3f, 3f);
            fillRect.offsetMax = new Vector2(-3f, -3f);
            meterFill = fillObject.AddComponent<Image>();
            meterFill.color = MeterGreen;
            meterFill.raycastTarget = false;

            // Delivery-name label above the bar.
            meterLabel = CreateOverlayText(group.transform, "MeterLabel", 26, Color.white, TextAnchor.LowerCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0f),
                new Vector2(0f, 26f), new Vector2(0f, 34f));
            if (meterLabel != null)
                meterLabel.fontStyle = FontStyle.Bold;

            meterGroup = group.transform;
            group.SetActive(false);
        }

        /// <summary>
        /// Delivery-aim readout, anchored just above the bowler meter: length, line and
        /// speed, so the aiming player can read the numbers the reticle visualizes.
        /// </summary>
        private void BuildAimReadout(Transform canvasRoot)
        {
            aimText = CreateOverlayText(canvasRoot, "AimReadout", 28, FreeHitColor, TextAnchor.LowerCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 34f + meterHeight + 18f), new Vector2(1200f, 40f));
            if (aimText != null)
            {
                aimText.fontStyle = FontStyle.Bold;
                aimText.text = string.Empty;
                aimText.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// Floating timing feedback, anchored above the middle of the scoreboard: shows
        /// PERFECT/GOOD/EARLY/LATE/MISSED for a second after each shot attempt.
        /// </summary>
        private void BuildTimingFeedback(Transform canvasRoot)
        {
            timingFeedbackText = CreateOverlayText(canvasRoot, "TimingFeedback", 64, TimingPerfectColor,
                TextAnchor.UpperCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -230f), new Vector2(800f, 90f));
            if (timingFeedbackText != null)
            {
                timingFeedbackText.text = string.Empty;
                timingFeedbackText.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// SWING window badge, anchored next to the timing feedback: lights up while the
        /// incoming ball is inside the batter's trigger window.
        /// </summary>
        private void BuildSwingWindowIndicator(Transform canvasRoot)
        {
            swingWindowText = CreateOverlayText(canvasRoot, "SwingWindowIndicator", 34, TimingGoodColor,
                TextAnchor.UpperCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -150f), new Vector2(700f, 44f));
            if (swingWindowText != null)
            {
                swingWindowText.text = "SWING WINDOW";
                swingWindowText.gameObject.SetActive(false);
            }
        }

        private void BuildControlsHint(Transform canvasRoot)
        {
            controlsHintText = CreateOverlayText(canvasRoot, "ControlsHint", 20, MutedTextColor,
                TextAnchor.LowerRight,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-24f, 18f), new Vector2(360f, 32f));
            if (controlsHintText != null)
                controlsHintText.text = "H: Controls  |  1-6 / V: Camera";
        }

        /// <summary>Text that lives inside a layout-group column (size controlled by the group).</summary>
        private Text CreateColumnText(Transform column, string name, int fontSize, TextAnchor alignment, Color color)
        {
            GameObject textObject = new GameObject(name);
            textObject.transform.SetParent(column, false);

            RectTransform rect = textObject.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            Text text = textObject.AddComponent<Text>();
            ConfigureText(text, textObject, fontSize, alignment, color);

            LayoutElement element = textObject.AddComponent<LayoutElement>();
            element.preferredHeight = fontSize + 8f;
            element.flexibleWidth = 1f;

            return text;
        }

        /// <summary>Free-floating text with explicit anchors (not governed by a layout group).</summary>
        private Text CreateOverlayText(Transform parent, string name, int fontSize, Color color, TextAnchor alignment,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition, Vector2 sizeDelta)
        {
            GameObject textObject = new GameObject(name);
            textObject.transform.SetParent(parent, false);

            RectTransform rect = textObject.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;

            Text text = textObject.AddComponent<Text>();
            ConfigureText(text, textObject, fontSize, alignment, color);
            return text;
        }

        private void ConfigureText(Text text, GameObject textObject, int fontSize, TextAnchor alignment, Color color)
        {
            Font font = LoadBuiltinFont();
            text.font = font;
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = alignment;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = false;
            text.raycastTarget = false;

            if (font == null)
            {
                // Null-tolerant fallback: keep the object and layout, render nothing.
                text.enabled = false;
                Debug.LogWarning("CricketMatchHud could not resolve a builtin font; text '" + textObject.name + "' is hidden.");
            }
        }

        private static Font LoadBuiltinFont()
        {
            if (fontLoadAttempted)
                return cachedFont;
            fontLoadAttempted = true;

            // Unity 2022.2+ ships the built-in font as LegacyRuntime.ttf; Arial.ttf
            // throws there, so try the modern name first and fall back silently.
            try
            {
                cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            catch (Exception)
            {
                cachedFont = null;
            }

            if (cachedFont == null)
            {
                try
                {
                    cachedFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
                }
                catch (Exception)
                {
                    cachedFont = null;
                }
            }

            if (cachedFont == null)
            {
                try
                {
                    cachedFont = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Segoe UI", "Liberation Sans" }, 16);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("CricketMatchHud could not create a fallback OS font: " + e.Message);
                    cachedFont = null;
                }
            }

            return cachedFont;
        }
    }
}
