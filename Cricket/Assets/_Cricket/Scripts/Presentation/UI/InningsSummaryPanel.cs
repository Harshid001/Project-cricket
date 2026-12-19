using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using CricketGame.Core;

namespace CricketGame.Presentation
{
    /// <summary>
    /// Full-screen innings-break panel, built in code with uGUI. Listens for
    /// <see cref="MatchController.PhaseChanged"/> and presents the first-innings
    /// summary, the chase target and the role reversal ("Player 1 will now bowl").
    /// While visible it pauses gameplay via <see cref="Time.timeScale"/> (restored on
    /// hide) and waits for Enter; pressing it raises <see cref="ContinueRequested"/>
    /// so the match coordinator can call <c>StartSecondInnings()</c>.
    /// </summary>
    public sealed class InningsSummaryPanel : MonoBehaviour
    {
        [Header("Optional canvas")]
        [Tooltip("Canvas to attach the panel to. When null the panel finds an overlay canvas or builds its own.")]
        [SerializeField] private Canvas panelCanvas;

        [Header("Behaviour")]
        [Tooltip("Freeze the match (Time.timeScale = 0) while the panel is visible.")]
        [SerializeField] private bool pauseWhileVisible = true;

        [Header("Layout")]
        [SerializeField, Min(320f)] private float panelWidth = 980f;
        [SerializeField, Min(220f)] private float panelHeight = 600f;

        private static Font cachedFont;
        private static bool fontLoadAttempted;

        private MatchController match;
        private GameObject ownedCanvasObject;
        private GameObject rootObject;
        private Text titleText;
        private Text summaryText;
        private Text targetText;
        private Text rrrText;
        private Text roleText;
        private Text promptText;
        private bool built;
        private bool visible;
        private bool timeScaleCaptured;
        private float previousTimeScale = 1f;

        /// <summary>Raised when the player presses Enter on the innings-break panel.</summary>
        public event Action ContinueRequested;

        /// <summary>True while the panel is on screen.</summary>
        public bool IsVisible => visible;

        // Test-visible text references.
        public Text TitleText => titleText;
        public Text InningsSummaryText => summaryText;
        public Text TargetText => targetText;
        public Text RequiredRunRateText => rrrText;
        public Text RoleText => roleText;
        public Text ContinuePromptText => promptText;

        // ---- Public API -----------------------------------------------------------

        /// <summary>Binds the panel to a match and subscribes to phase changes.</summary>
        public void Configure(MatchController match)
        {
            UnbindEvents();
            this.match = match;
            if (match != null)
                match.PhaseChanged += OnPhaseChanged;

            EnsureBuilt();

            // Catch a match that is already at the break when the panel is wired up.
            if (match != null && match.Phase == MatchPhase.InningsBreak)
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
                Continue();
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

        private void Continue()
        {
            if (!visible)
                return;

            Hide();
            ContinueRequested?.Invoke();
        }

        private void OnPhaseChanged(MatchPhase phase)
        {
            if (phase == MatchPhase.InningsBreak)
            {
                Show();
                return;
            }

            // Any other phase means the break is over (or the match went away).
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
            string player1 = players != null ? players.Player1Name : "Player 1";
            string player2 = players != null ? players.Player2Name : "Player 2";
            string team1 = players != null ? players.Player1TeamName : "Meridian";
            string team2 = players != null ? players.Player2TeamName : "Redcliff";

            InningsScorecard first = match != null ? match.FirstInnings : null;

            if (titleText != null)
                titleText.text = "INNINGS BREAK";

            if (summaryText != null)
            {
                if (first != null)
                    summaryText.text = team1 + "  " + first.TotalRuns + "/" + first.Wickets
                        + "\n" + first.OversDisplay + " overs  •  CRR "
                        + first.CurrentRunRate.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)
                        + "\nExtras " + first.Extras
                        + " (wd " + first.WideRuns
                        + ", nb " + first.NoBallRuns
                        + ", b " + first.ByeRuns
                        + ", lb " + first.LegByeRuns + ")";
                else
                    summaryText.text = "First innings complete.";
            }

            if (targetText != null)
                targetText.text = match != null ? "Target: " + match.Target : "Target: —";

            if (rrrText != null)
            {
                // Chase pace: required runs over the second innings' full allocation.
                if (match != null && first != null && match.OversPerInnings > 0)
                {
                    int chaseBallsRemaining = Mathf.Max(0,
                        match.OversPerInnings * 6 - match.SecondInnings.LegalBalls);
                    double rrr = match.SecondInnings.CalculateRequiredRunRate(
                        match.Target, match.OversPerInnings);
                    rrrText.text = "Required: " + Mathf.Max(0, match.Target - match.SecondInnings.TotalRuns)
                        + " off " + chaseBallsRemaining + " balls  •  RRR "
                        + rrr.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
                }
                else
                {
                    rrrText.text = string.Empty;
                }
            }

            if (roleText != null)
            {
                roleText.text = player1 + " (" + team1 + ") will now bowl"
                    + "\n" + player2 + " (" + team2 + ") will now bat";
            }

            if (promptText != null)
                promptText.text = "Press Enter to continue";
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

                GameObject root = new GameObject("InningsSummaryRoot");
                root.transform.SetParent(canvas.transform, false);
                rootObject = root;

                RectTransform rootRect = root.AddComponent<RectTransform>();
                rootRect.anchorMin = Vector2.zero;
                rootRect.anchorMax = Vector2.one;
                rootRect.offsetMin = Vector2.zero;
                rootRect.offsetMax = Vector2.zero;

                Image dim = root.AddComponent<Image>();
                dim.color = new Color(0f, 0f, 0f, 0.85f);
                dim.raycastTarget = true;

                GameObject panel = new GameObject("InningsSummaryPanel");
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
                layout.padding = new RectOffset(56, 56, 44, 40);
                layout.spacing = 18f;
                layout.childAlignment = TextAnchor.MiddleCenter;
                layout.childControlWidth = true;
                layout.childControlHeight = true;
                layout.childForceExpandWidth = true;
                layout.childForceExpandHeight = false;

                titleText = CreateText(panel.transform, "TitleText", 64, TextAnchor.MiddleCenter,
                    new Color(0.96f, 0.88f, 0.18f, 1f));
                titleText.fontStyle = FontStyle.Bold;

                summaryText = CreateText(panel.transform, "InningsSummaryText", 34, TextAnchor.MiddleCenter, Color.white);
                targetText = CreateText(panel.transform, "TargetText", 46, TextAnchor.MiddleCenter,
                    new Color(0.85f, 0.93f, 1f, 1f));
                rrrText = CreateText(panel.transform, "RequiredRunRateText", 30, TextAnchor.MiddleCenter,
                    new Color(0.72f, 0.86f, 0.78f, 1f));
                roleText = CreateText(panel.transform, "RoleText", 30, TextAnchor.MiddleCenter,
                    new Color(0.78f, 0.86f, 0.95f, 1f));
                promptText = CreateText(panel.transform, "ContinuePromptText", 28, TextAnchor.MiddleCenter,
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
                Debug.LogWarning("InningsSummaryPanel could not resolve a builtin font; text '" + name + "' is hidden.");
            }

            // No LayoutElement: Text supplies its own preferred height for the vertical
            // layout group, so multi-line lines (summary, role reversal) size correctly.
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

            GameObject canvasObject = new GameObject("InningsSummaryCanvas");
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
                    Debug.LogWarning("InningsSummaryPanel could not create a fallback OS font: " + e.Message);
                    cachedFont = null;
                }
            }

            return cachedFont;
        }
    }
}
