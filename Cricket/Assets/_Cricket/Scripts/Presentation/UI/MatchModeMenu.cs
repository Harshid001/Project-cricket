using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using CricketGame.Gameplay;

namespace CricketGame.Presentation
{
    /// <summary>
    /// Start-of-match mode selection menu, built in code with uGUI. Shown before the
    /// match starts so a Play Mode session can pick the opponent without editing the
    /// Inspector: 1 = Play vs AI (bat first), 2 = Play vs AI (bowl first),
    /// 3 = Local 2-Player Hotseat. Raises <see cref="ModeSelected"/> once; the match
    /// coordinator starts the match in response.
    /// </summary>
    public sealed class MatchModeMenu : MonoBehaviour
    {
        [Header("Optional canvas")]
        [Tooltip("Canvas to attach the menu to. When null the menu finds an overlay canvas or builds its own.")]
        [SerializeField] private Canvas menuCanvas;

        [Header("Layout")]
        [SerializeField, Min(320f)] private float panelWidth = 760f;
        [SerializeField, Min(200f)] private float panelHeight = 420f;

        private static Font cachedFont;
        private static bool fontLoadAttempted;

        private GameObject ownedCanvasObject;
        private GameObject rootObject;
        private Text titleText;
        private Text option1Text;
        private Text option2Text;
        private Text option3Text;
        private Text hintLine1Text;
        private Text hintLine2Text;
        private bool built;
        private bool visible;

        /// <summary>Raised once when the player picks a mode with 1, 2 or 3.</summary>
        public event Action<MatchOpponentMode, bool> ModeSelected;

        /// <summary>True while the menu is on screen.</summary>
        public bool IsVisible => visible;

        // ---- Public API -----------------------------------------------------------

        /// <summary>Shows the menu (built lazily on first show).</summary>
        public void Show()
        {
            EnsureBuilt();
            if (rootObject == null)
                return;

            rootObject.SetActive(true);
            visible = true;
        }

        /// <summary>Hides the menu.</summary>
        public void Hide()
        {
            if (rootObject != null)
                rootObject.SetActive(false);
            visible = false;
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

            if (keyboard.digit1Key != null && keyboard.digit1Key.wasPressedThisFrame)
                Select(MatchOpponentMode.PlayVsAi, true);
            else if (keyboard.digit2Key != null && keyboard.digit2Key.wasPressedThisFrame)
                Select(MatchOpponentMode.PlayVsAi, false);
            else if (keyboard.digit3Key != null && keyboard.digit3Key.wasPressedThisFrame)
                Select(MatchOpponentMode.LocalHotseat, true);
        }

        private void OnDestroy()
        {
            if (rootObject != null)
                Destroy(rootObject);
            if (ownedCanvasObject != null)
                Destroy(ownedCanvasObject);
        }

        // ---- Flow -------------------------------------------------------------------

        private void Select(MatchOpponentMode mode, bool playerBatsFirst)
        {
            if (!visible)
                return;

            Hide();
            ModeSelected?.Invoke(mode, playerBatsFirst);
        }

        // ---- Building ---------------------------------------------------------------

        private void EnsureBuilt()
        {
            if (built)
                return;
            built = true;

            try
            {
                Canvas canvas = menuCanvas != null ? menuCanvas : FindSceneOverlayCanvasOrBuild();
                if (canvas == null)
                    return;

                GameObject root = new GameObject("MatchModeMenuRoot");
                root.transform.SetParent(canvas.transform, false);
                rootObject = root;

                RectTransform rootRect = root.AddComponent<RectTransform>();
                rootRect.anchorMin = Vector2.zero;
                rootRect.anchorMax = Vector2.one;
                rootRect.offsetMin = Vector2.zero;
                rootRect.offsetMax = Vector2.zero;

                Image dim = root.AddComponent<Image>();
                dim.color = new Color(0f, 0f, 0f, 0.82f);
                dim.raycastTarget = true;

                GameObject panel = new GameObject("MatchModeMenuPanel");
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
                layout.padding = new RectOffset(48, 48, 36, 32);
                layout.spacing = 14f;
                layout.childAlignment = TextAnchor.UpperCenter;
                layout.childControlWidth = true;
                layout.childControlHeight = true;
                layout.childForceExpandWidth = true;
                layout.childForceExpandHeight = false;

                titleText = CreateText(panel.transform, "TitleText", 48, TextAnchor.MiddleCenter,
                    new Color(0.96f, 0.88f, 0.18f, 1f));
                titleText.text = "CRICKET MATCH";
                titleText.fontStyle = FontStyle.Bold;

                // Filler keeps the title block's height stable before the option lines
                // get their static labels below.
                CreateText(panel.transform, "SpacerText", 10, TextAnchor.MiddleCenter, Color.clear).text = " ";

                option1Text = CreateText(panel.transform, "Option1Text", 34, TextAnchor.MiddleLeft, Color.white);
                option1Text.text = "  [1]  Play vs AI — you bat first";

                option2Text = CreateText(panel.transform, "Option2Text", 34, TextAnchor.MiddleLeft, Color.white);
                option2Text.text = "  [2]  Play vs AI — you bowl first";

                option3Text = CreateText(panel.transform, "Option3Text", 34, TextAnchor.MiddleLeft, Color.white);
                option3Text.text = "  [3]  Local 2-Player Hotseat";

                CreateText(panel.transform, "SpacerText2", 10, TextAnchor.MiddleCenter, Color.clear).text = " ";

                hintLine1Text = CreateText(panel.transform, "HintText", 24, TextAnchor.MiddleCenter,
                    new Color(0.78f, 0.86f, 0.95f, 1f));
                hintLine1Text.text = "Press 1, 2 or 3 to choose.";

                hintLine2Text = CreateText(panel.transform, "Hint2Text", 22, TextAnchor.MiddleCenter,
                    new Color(0.6f, 0.68f, 0.78f, 1f));
                hintLine2Text.text = "In Hotseat, F1/F2 switch perspectives and both players share the keyboard.";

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
            text.alignment = alignment;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = false;
            text.raycastTarget = false;
            if (font == null)
            {
                text.enabled = false;
                Debug.LogWarning("MatchModeMenu could not resolve a builtin font; text '" + name + "' is hidden.");
            }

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

            GameObject canvasObject = new GameObject("MatchModeMenuCanvas");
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
                    Debug.LogWarning("MatchModeMenu could not create a fallback OS font: " + e.Message);
                    cachedFont = null;
                }
            }

            return cachedFont;
        }
    }
}
