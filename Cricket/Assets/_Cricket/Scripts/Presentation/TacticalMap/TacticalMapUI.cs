using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CricketGame.Presentation.TacticalMap
{
    /// <summary>
    /// Broadcast-style tactical HUD built in code (no prefabs, no TMP — this project has no
    /// TextMeshPro package). Shows live ball speed, state, height, and coordinates with
    /// throttled refresh, plus toggle buttons for follow-ball bias, trajectory trail, and
    /// player labels. Only visible while tactical view is active. Auto-wires to the other
    /// tactical subsystems and finds its own overlay canvas or builds one, mirroring
    /// the existing CricketMatchHud pattern.
    /// </summary>
    public sealed class TacticalMapUI : MonoBehaviour
    {
        [Header("Core System References (auto-wired when null)")]
        [SerializeField] private CameraSwitcher cameraSwitcher;
        [SerializeField] private TacticalCameraController tacticalCamera;
        [SerializeField] private BallTrackingSystem ballTracker;
        [SerializeField] private PlayerPositionTracker playerTracker;

        [Header("Telemetry (auto-created when null)")]
        [SerializeField] private Text ballSpeedText;
        [SerializeField] private Text ballStateText;
        [SerializeField] private Text ballCoordsText;

        [Header("Controls (auto-created when null)")]
        [SerializeField] private Toggle followBallToggle;
        [SerializeField] private Toggle trailToggle;
        [SerializeField] private Toggle labelsToggle;

        [Header("Performance")]
        [SerializeField] private float telemetryUpdateInterval = 0.06f;

        private static readonly Color PanelBackground = new Color(0.045f, 0.075f, 0.12f, 0.9f);
        private static readonly Color MutedTextColor = new Color(0.72f, 0.82f, 0.95f, 1f);
        private static readonly Color AccentTextColor = new Color(1f, 0.85f, 0.1f, 1f);
        private static readonly Color ToggleOnColor = new Color(0.18f, 0.72f, 0.30f, 1f);
        private static readonly Color ToggleOffColor = new Color(0.25f, 0.3f, 0.38f, 1f);

        private float nextTelemetryTime;
        private GameObject ownedCanvasObject;
        private GameObject panelRoot;
        private static Font uiFont;
        private bool wired;
        private bool buildAttempted;

        private void Start()
        {
            AutoWire();
            BuildPanel();
            HookToggles();

            bool isTactical = cameraSwitcher != null && cameraSwitcher.IsTacticalViewActive;
            HandleViewModeChanged(isTactical);
        }

        private void OnEnable()
        {
            if (cameraSwitcher != null)
                cameraSwitcher.OnViewModeChanged += HandleViewModeChanged;
        }

        private void OnDisable()
        {
            if (cameraSwitcher != null)
                cameraSwitcher.OnViewModeChanged -= HandleViewModeChanged;
        }

        private void AutoWire()
        {
            if (wired) return;
            wired = true;

            if (cameraSwitcher == null) cameraSwitcher = FindAnyObjectByType<CameraSwitcher>();
            if (tacticalCamera == null) tacticalCamera = FindAnyObjectByType<TacticalCameraController>();
            if (ballTracker == null) ballTracker = FindAnyObjectByType<BallTrackingSystem>();
            if (playerTracker == null) playerTracker = FindAnyObjectByType<PlayerPositionTracker>();
        }

        // ---- Panel construction ---------------------------------------------------

        private void BuildPanel()
        {
            if (buildAttempted) return;
            buildAttempted = true;

            Canvas canvas = FindOverlayCanvas();
            if (canvas == null)
                canvas = CreateOwnedCanvas();
            if (canvas == null) return;

            panelRoot = new GameObject("TacticalPanel");
            panelRoot.transform.SetParent(canvas.transform, false);
            var rect = panelRoot.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(16f, -16f);
            rect.sizeDelta = new Vector2(340f, 210f);

            var bg = panelRoot.AddComponent<Image>();
            bg.color = PanelBackground;
            bg.raycastTarget = false;

            // Title.
            var title = CreateText(panelRoot.transform, "Title", "TACTICAL MAP  [Tab]", 22, AccentTextColor);
            Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -12f), new Vector2(-24f, 30f));
            title.alignment = TextAnchor.MiddleLeft;
            title.rectTransform.anchoredPosition = new Vector2(16f, -12f);

            // Telemetry lines.
            ballSpeedText = CreateText(panelRoot.transform, "Speed", "SPEED: 0.0 km/h", 18, Color.white);
            Anchor(ballSpeedText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -48f), new Vector2(-32f, 24f));
            ballSpeedText.alignment = TextAnchor.MiddleLeft;

            ballStateText = CreateText(panelRoot.transform, "State", "STATE: IDLE", 18, MutedTextColor);
            Anchor(ballStateText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -74f), new Vector2(-32f, 24f));
            ballStateText.alignment = TextAnchor.MiddleLeft;

            ballCoordsText = CreateText(panelRoot.transform, "Coords", "POS: (0.0, 0.0)  H: 0.0m", 16, MutedTextColor);
            Anchor(ballCoordsText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -100f), new Vector2(-32f, 22f));
            ballCoordsText.alignment = TextAnchor.MiddleLeft;

            // Bottom row of toggle buttons.
            followBallToggle = CreateToggle(panelRoot.transform, "FollowBall", "Follow", 0);
            trailToggle = CreateToggle(panelRoot.transform, "Trail", "Trail", 1);
            labelsToggle = CreateToggle(panelRoot.transform, "Labels", "Labels", 2);
        }

        private Toggle CreateToggle(Transform parent, string name, string label, int column)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.sizeDelta = new Vector2(96f, 34f);
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 0f);
            rect.pivot = new Vector2(0f, 0f);
            rect.anchoredPosition = new Vector2(16f + column * 104f, 12f);

            var image = go.AddComponent<Image>();
            image.color = ToggleOnColor;

            // Toggle is a Selectable, so it must be the only one on this object:
            // adding a Button as well fails ("Can't add 'Toggle' ... because a
            // 'Button' is already added") and AddComponent<Toggle>() returns null.
            var toggle = go.AddComponent<Toggle>();
            toggle.targetGraphic = image;
            toggle.graphic = null; // No checkmark graphic; the background color signals state.

            var text = CreateText(go.transform, "Label", label, 16, Color.white);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = Vector2.zero;
            text.rectTransform.offsetMax = Vector2.zero;
            text.alignment = TextAnchor.MiddleCenter;

            toggle.onValueChanged.AddListener(v =>
            {
                if (image != null)
                    image.color = v ? ToggleOnColor : ToggleOffColor;
            });

            return toggle;
        }

        private void HookToggles()
        {
            if (followBallToggle != null)
            {
                followBallToggle.onValueChanged.AddListener(v =>
                {
                    if (tacticalCamera != null) tacticalCamera.FollowBallBias = v;
                });
                followBallToggle.isOn = tacticalCamera == null || tacticalCamera.FollowBallBias;
            }

            if (trailToggle != null)
            {
                trailToggle.onValueChanged.AddListener(v => { if (ballTracker != null) ballTracker.SetTrailVisible(v); });
                trailToggle.isOn = ballTracker == null || ballTracker.TrailVisible;
            }

            if (labelsToggle != null)
            {
                labelsToggle.onValueChanged.AddListener(v => { if (playerTracker != null) playerTracker.SetLabelsVisible(v); });
                labelsToggle.isOn = true;
            }
        }

        // ---- Telemetry refresh ----------------------------------------------------

        private void Update()
        {
            if (cameraSwitcher == null || !cameraSwitcher.IsTacticalViewActive)
                return;

            if (Time.unscaledTime < nextTelemetryTime)
                return;

            nextTelemetryTime = Time.unscaledTime + telemetryUpdateInterval;
            RefreshTelemetry();
        }

        private void RefreshTelemetry()
        {
            if (ballTracker == null) return;

            if (ballSpeedText != null)
                ballSpeedText.text = $"SPEED: {ballTracker.CurrentSpeedKmh:0.0} km/h";

            if (ballStateText != null)
                ballStateText.text = $"STATE: {ballTracker.CurrentState.ToString().ToUpperInvariant()}";

            if (ballCoordsText != null)
            {
                Vector3 pos = ballTracker.CurrentWorldPosition;
                ballCoordsText.text = $"POS: ({pos.x:0.0}, {pos.z:0.0})  H: {ballTracker.CurrentHeightMeters:0.0}m";
            }
        }

        private void HandleViewModeChanged(bool isTactical)
        {
            if (panelRoot != null)
                panelRoot.SetActive(isTactical);
        }

        // ---- Helpers ---------------------------------------------------------------

        private static void Anchor(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
        }

        private static Text CreateText(Transform parent, string name, string content, int size, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.text = content;
            t.font = GetUiFont();
            t.fontSize = size;
            t.color = color;
            t.raycastTarget = false;
            return t;
        }

        private static Font GetUiFont()
        {
            if (uiFont != null) return uiFont;
            try
            {
                uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            catch
            {
                uiFont = null;
            }
            if (uiFont == null)
            {
                try
                {
                    uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
                }
                catch
                {
                    uiFont = null;
                }
            }
            return uiFont;
        }

        private static Canvas FindOverlayCanvas()
        {
            Canvas[] canvases = FindObjectsByType<Canvas>();
            foreach (Canvas canvas in canvases)
            {
                if (canvas != null && canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                    return canvas;
            }
            return null;
        }

        private Canvas CreateOwnedCanvas()
        {
            var canvasObject = new GameObject("TacticalMapCanvas");
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<GraphicRaycaster>();

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                canvasObject.AddComponent<EventSystem>();
                // This project uses the Input System package (activeInputHandler: 1).
                canvasObject.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            }

            ownedCanvasObject = canvasObject;
            return canvas;
        }
    }
}
