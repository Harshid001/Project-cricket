using System;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using CricketGame.Core;

namespace CricketGame.Presentation
{
    /// <summary>
    /// Full-screen match-result panel, built in code with uGUI. Listens for
    /// <see cref="MatchController.PhaseChanged"/> and, when the phase reaches
    /// <see cref="MatchPhase.Completed"/>, presents the winner, both innings summaries
    /// and each side's top batter and bowler. Pauses gameplay while visible (like
    /// <see cref="InningsSummaryPanel"/>) and waits for Enter; pressing it raises
    /// <see cref="PlayAgainRequested"/> so the match coordinator can restart the match.
    /// </summary>
    public sealed class MatchResultPanel : MonoBehaviour
    {
        [Header("Optional canvas")]
        [Tooltip("Canvas to attach the panel to. When null the panel finds an overlay canvas or builds its own.")]
        [SerializeField] private Canvas panelCanvas;

        [Header("Behaviour")]
        [Tooltip("Freeze the match (Time.timeScale = 0) while the panel is visible.")]
        [SerializeField] private bool pauseWhileVisible = true;

        [Header("Layout")]
        [SerializeField, Min(320f)] private float panelWidth = 1080f;
        [SerializeField, Min(240f)] private float panelHeight = 680f;

        private static Font cachedFont;
        private static bool fontLoadAttempted;

        private MatchController match;
        private GameObject ownedCanvasObject;
        private GameObject rootObject;
        private Text titleText;
        private Text resultText;
        private Text inningsText;
        private Text topBattersText;
        private Text topBowlersText;
        private Text promptText;
        private bool built;
        private bool visible;
        private bool timeScaleCaptured;
        private float previousTimeScale = 1f;

        /// <summary>Raised when the player presses Enter on the result panel ("Play Again").</summary>
        public event Action PlayAgainRequested;

        /// <summary>True while the panel is on screen.</summary>
        public bool IsVisible => visible;

        // Test-visible text references.
        public Text TitleText => titleText;
        public Text ResultText => resultText;
        public Text InningsSummaryText => inningsText;
        public Text TopBattersText => topBattersText;
        public Text TopBowlersText => topBowlersText;
        public Text PlayAgainPromptText => promptText;

        // ---- Public API -----------------------------------------------------------

        /// <summary>Binds the panel to a match and subscribes to phase changes.</summary>
        public void Configure(MatchController match)
        {
            UnbindEvents();
            this.match = match;
            if (match != null)
                match.PhaseChanged += OnPhaseChanged;

            EnsureBuilt();

            // Catch a match that is already completed when the panel is wired up.
            if (match != null && match.Phase == MatchPhase.Completed)
                Show();
        }

        /// <summary>Unsubscribes from the match's phase events.</summary>
        public void UnbindEvents()
        {
            if (match != null)
                match.PhaseChanged -= OnPhaseChanged;
        }

        /// <summary>Shows the panel, refreshing its contents from the match state.</summary>
        public void Show()
        {
            EnsureBuilt();
            if (rootObject == null)
                return;

            Populate();
            rootObject.SetActive(true);
            visible = true;
            PauseGameplay();
        }

        /// <summary>Hides the panel and restores the pre-panel time scale.</summary>
        public void Hide()
        {
            if (rootObject != null)
                rootObject.SetActive(false);
            visible = false;
            ResumeGameplay();
        }

        // ---- Unity lifecycle ------------------------------------------------------

        private void Awake()
        {
            EnsureBuilt();
        }

        private void Update()
        {
            if (!visible)
                return;

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            bool enterPressed =
                (keyboard.enterKey != null && keyboard.enterKey.wasPressedThisFrame) ||
                (keyboard.numpadEnterKey != null && keyboard.numpadEnterKey.wasPressedThisFrame);

            if (enterPressed)
                PlayAgain();
        }

        private void OnDisable()
        {
            if (visible)
                Hide();
            else
                ResumeGameplay();
        }

        private void OnDestroy()
        {
            UnbindEvents();
            ResumeGameplay();
            if (rootObject != null)
                Destroy(rootObject);
            if (ownedCanvasObject != null)
                Destroy(ownedCanvasObject);
        }

        // ---- Flow ------------------------------------------------------------------

        private void PlayAgain()
        {
            if (!visible)
                return;

            Hide();
            PlayAgainRequested?.Invoke();
        }

        private void OnPhaseChanged(MatchPhase phase)
        {
            if (phase == MatchPhase.Completed)
            {
                Show();
                return;
            }

            // Leaving Completed (a Play Again restart) dismisses the panel.
            if (visible)
                Hide();
        }

        private void PauseGameplay()
        {
            if (!pauseWhileVisible || timeScaleCaptured)
                return;

            previousTimeScale = Time.timeScale;
            timeScaleCaptured = true;
            Time.timeScale = 0f;
        }

        private void ResumeGameplay()
        {
            if (!timeScaleCaptured)
                return;

            // Only undo our own pause; another system may have taken over time scale.
            if (Mathf.Approximately(Time.timeScale, 0f))
                Time.timeScale = previousTimeScale > 0f ? previousTimeScale : 1f;
            timeScaleCaptured = false;
        }

        // ---- Content ---------------------------------------------------------------

        private void Populate()
        {
            PlayerMatchState players = match != null ? match.Players : null;
            string team1 = players != null ? players.Player1TeamName : "Meridian";
            string team2 = players != null ? players.Player2TeamName : "Redcliff";

            if (titleText != null)
                titleText.text = "MATCH COMPLETE";

            if (resultText != null)
            {
                string result = match != null && !string.IsNullOrEmpty(match.Result)
                    ? match.Result
                    : "Match over.";
                // The rules engine phrases results relative to batting order; prefix the
                // team names so the winner line reads cleanly on its own.
                resultText.text = result;
            }

            if (inningsText != null)
            {
                InningsScorecard first = match != null ? match.FirstInnings : null;
                InningsScorecard second = match != null ? match.SecondInnings : null;

                if (first != null && second != null && second.LegalBalls > 0)
                {
                    inningsText.text = team1 + "  " + first.TotalRuns + "/" + first.Wickets
                        + "  (" + first.OversDisplay + " ov)"
                        + "\n" + team2 + "  " + second.TotalRuns + "/" + second.Wickets
                        + "  (" + second.OversDisplay + " ov)";
                }
                else if (first != null)
                {
                    inningsText.text = team1 + "  " + first.TotalRuns + "/" + first.Wickets
                        + "  (" + first.OversDisplay + " ov)";
                }
                else
                {
                    inningsText.text = string.Empty;
                }
            }

            if (topBattersText != null)
                topBattersText.text = FormatTopBatters(players, team1, team2);

            if (topBowlersText != null)
                topBowlersText.text = FormatTopBowlers(players, team1, team2);

            if (promptText != null)
                promptText.text = "Press Enter to play again";
        }

        /// <summary>"name runs (balls, 4s/6s)" for each side's leading run scorer.</summary>
        private static string FormatTopBatters(PlayerMatchState players, string team1, string team2)
        {
            if (players == null)
                return string.Empty;

            StringBuilder sb = new StringBuilder(128);
            sb.Append("Top batter — ").AppendLine(team1);
            AppendTopBatter(sb, players.Team1Lineup.Batters);
            sb.Append("Top batter — ").AppendLine(team2);
            AppendTopBatter(sb, players.Team2Lineup.Batters);
            return sb.ToString().TrimEnd();
        }

        private static void AppendTopBatter(StringBuilder sb, System.Collections.Generic.IReadOnlyList<BatterStats> batters)
        {
            BatterStats top = null;
            for (int i = 0; i < batters.Count; i++)
            {
                if (batters[i].Runs > (top != null ? top.Runs : -1))
                    top = batters[i];
            }

            if (top == null || (top.Runs == 0 && top.BallsFaced == 0))
            {
                sb.AppendLine("  —");
                return;
            }

            sb.AppendLine("  " + top.Name + "  " + top.Runs + " (" + top.BallsFaced + "b, "
                + top.Fours + "x4, " + top.Sixes + "x6)");
        }

        /// <summary>"name overs-runs-wickets" for each side's leading wicket taker.</summary>
        private static string FormatTopBowlers(PlayerMatchState players, string team1, string team2)
        {
            if (players == null)
                return string.Empty;

            StringBuilder sb = new StringBuilder(128);
            sb.Append("Top bowler — ").AppendLine(team2);
            AppendTopBowler(sb, players.Team2Lineup.Bowlers);
            sb.Append("Top bowler — ").AppendLine(team1);
            AppendTopBowler(sb, players.Team1Lineup.Bowlers);
            return sb.ToString().TrimEnd();
        }

        private static void AppendTopBowler(StringBuilder sb, System.Collections.Generic.IReadOnlyList<BowlerStats> bowlers)
        {
            BowlerStats top = null;
            for (int i = 0; i < bowlers.Count; i++)
            {
                if (bowlers[i].Wickets > (top != null ? top.Wickets : -1))
                    top = bowlers[i];
            }

            if (top == null || (top.Wickets == 0 && top.LegalBalls == 0))
            {
                sb.AppendLine("  —");
                return;
            }

            sb.AppendLine("  " + top.Name + "  " + top.OversDisplay + "-"
                + top.Maidens + "-" + top.RunsConceded + "-" + top.Wickets);
        }

        // ---- Building --------------------------------------------------------------

        private void EnsureBuilt()
        {
            if (built)
                return;
            built = true;

            try
            {
                Canvas canvas = panelCanvas != null ? panelCanvas : FindSceneOverlayCanvasOrBuild();
                if (canvas == null)
                    return;

                GameObject root = new GameObject("MatchResultRoot");
                root.transform.SetParent(canvas.transform, false);
                rootObject = root;

                RectTransform rootRect = root.AddComponent<RectTransform>();
                rootRect.anchorMin = Vector2.zero;
                rootRect.anchorMax = Vector2.one;
                rootRect.offsetMin = Vector2.zero;
                rootRect.offsetMax = Vector2.zero;

                Image dim = root.AddComponent<Image>();
                dim.color = new Color(0f, 0f, 0f, 0.88f);
                dim.raycastTarget = true;

                GameObject panel = new GameObject("MatchResultPanel");
                panel.transform.SetParent(root.transform, false);
                RectTransform panelRect = panel.AddComponent<RectTransform>();
                panelRect.anchorMin = new Vector2(0.5f, 0.5f);
                panelRect.anchorMax = new Vector2(0.5f, 0.5f);
                panelRect.pivot = new Vector2(0.5f, 0.5f);
                panelRect.anchoredPosition = Vector2.zero;
                panelRect.sizeDelta = new Vector2(panelWidth, panelHeight);

                Image panelBackground = panel.AddComponent<Image>();
                panelBackground.color = new Color(0.05f, 0.08f, 0.13f, 0.97f);

                VerticalLayoutGroup layout = panel.AddComponent<VerticalLayoutGroup>();
                layout.padding = new RectOffset(56, 56, 40, 36);
                layout.spacing = 16f;
                layout.childAlignment = TextAnchor.UpperCenter;
                layout.childControlWidth = true;
                layout.childControlHeight = true;
                layout.childForceExpandWidth = true;
                layout.childForceExpandHeight = false;

                titleText = CreateText(panel.transform, "TitleText", 56, TextAnchor.MiddleCenter,
                    new Color(0.96f, 0.88f, 0.18f, 1f));
                titleText.fontStyle = FontStyle.Bold;

                resultText = CreateText(panel.transform, "ResultText", 42, TextAnchor.MiddleCenter, Color.white);

                inningsText = CreateText(panel.transform, "InningsSummaryText", 32, TextAnchor.MiddleCenter,
                    new Color(0.85f, 0.93f, 1f, 1f));

                topBattersText = CreateText(panel.transform, "TopBattersText", 26, TextAnchor.UpperLeft,
                    new Color(0.78f, 0.86f, 0.95f, 1f));

                topBowlersText = CreateText(panel.transform, "TopBowlersText", 26, TextAnchor.UpperLeft,
                    new Color(0.72f, 0.86f, 0.78f, 1f));

                promptText = CreateText(panel.transform, "PlayAgainPromptText", 30, TextAnchor.MiddleCenter,
                    new Color(0.96f, 0.88f, 0.18f, 1f));

                root.SetActive(false);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                rootObject = null;
            }
        }

        private Text CreateText(Transform parent, string name, int fontSize, TextAnchor alignment, Color color)
        {
            GameObject textObject = new GameObject(name);
            textObject.transform.SetParent(parent, false);

            RectTransform rect = textObject.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            Text text = textObject.AddComponent<Text>();
            Font font = LoadBuiltinFont();
            text.font = font;
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = alignment;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = false;
            text.raycastTarget = false;
            if (font == null)
            {
                text.enabled = false;
                Debug.LogWarning("MatchResultPanel could not resolve a builtin font; text '" + name + "' is hidden.");
            }

            // No LayoutElement: Text supplies its own preferred height for the vertical
            // layout group, so multi-line blocks size correctly.
            return text;
        }

        private Canvas FindSceneOverlayCanvasOrBuild()
        {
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

            GameObject canvasObject = new GameObject("MatchResultCanvas");
            ownedCanvasObject = canvasObject;

            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            return canvas;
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
                    Debug.LogWarning("MatchResultPanel could not create a fallback OS font: " + e.Message);
                    cachedFont = null;
                }
            }

            return cachedFont;
        }
    }
}
