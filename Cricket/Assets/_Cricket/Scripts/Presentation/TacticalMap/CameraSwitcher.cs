using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CricketGame.Presentation.TacticalMap
{
    /// <summary>
    /// Renders the tactical map as a minimap pinned to the BOTTOM-LEFT of the screen,
    /// visible during normal gameplay. The isometric tactical camera draws into a small
    /// viewport that mirrors a UI rect; Tab / M animates that viewport to fullscreen.
    ///
    /// Gameplay cameras are never enabled/disabled. Instead, all map decorations
    /// (pitch lines, player discs, ball trail) live on the "TacticalMap" layer, the
    /// tactical camera renders everything, and every OTHER camera has that layer
    /// stripped from its culling mask — so the field view stays completely clean.
    /// </summary>
    public sealed class CameraSwitcher : MonoBehaviour
    {
        [Header("Cameras")]
        [Tooltip("The CricketCameraDirector managing gameplay cameras (kept untouched).")]
        [SerializeField] private CricketCameraDirector cameraDirector;

        [Tooltip("The TacticalCameraController driving the minimap/overview camera.")]
        [SerializeField] private TacticalCameraController tacticalCameraController;

        [Header("Tactical Subsystems")]
        [SerializeField] private BallTrackingSystem ballTracker;
        [SerializeField] private PlayerPositionTracker playerTracker;
        [SerializeField] private CricketPitchVisualizer pitchVisualizer;

        [Header("Minimap Settings")]
        [Tooltip("Collapsed minimap size in reference-canvas pixels (bottom-left).")]
        [SerializeField] private Vector2 minimapSize = new Vector2(470f, 330f);
        [Tooltip("Margin from the screen edges for the collapsed minimap.")]
        [SerializeField] private float screenMargin = 18f;
        [Header("Minimap Frame")]
        [Tooltip("Thickness of the visible border around the map viewport.")]
        [SerializeField] private float frameBorderThickness = 5f;
        [Tooltip("Height of the title bar above the map viewport.")]
        [SerializeField] private float frameHeaderHeight = 38f;
        [SerializeField] private string frameTitle = "TACTICAL MAP";
        [Tooltip("Border + title bar color.")]
        [SerializeField] private Color frameColor = new Color(0.05f, 0.35f, 0.16f, 0.96f);
        [Tooltip("Page backdrop behind the title text.")]
        [SerializeField] private Color frameHeaderColor = new Color(0.02f, 0.16f, 0.07f, 0.98f);
        [Tooltip("Expand/collapse animation duration in seconds.")]
        [SerializeField] private float transitionDuration = 0.35f;
        [SerializeField] private bool startExpanded = false;
        [Tooltip("Minimap camera clear color (panel backdrop).")]
        [SerializeField] private Color minimapBackground = new Color(0.03f, 0.10f, 0.05f, 0.88f);

        /// <summary>True while the map is expanded to fullscreen.</summary>
        public bool IsTacticalViewActive { get; private set; }
        public event Action<bool> OnViewModeChanged;

        // Layer index of "TacticalMap" in ProjectSettings/TagManager.asset.
        private const int TacticalLayer = 6;
        private const float CameraDepth = 100f;

        private Camera tacticalCam;
        private RectTransform mapFrame;
        private RectTransform mapViewport;   // the area the camera rect mirrors
        private Image frameBorderImage;
        private Image frameHeaderImage;
        private Text frameTitleText;
        private Text frameHintText;
        private Canvas mapCanvas;
        private Coroutine resizeRoutine;
        private float nextLayerSweepTime;
        private Vector3[] worldCorners = new Vector3[4];

        private static readonly Vector2 FrameAnchor = new Vector2(0f, 1f);   // top-left
        private static readonly Vector2 FramePivot = new Vector2(0f, 1f);    // top-left

        private void Awake()
        {
            if (tacticalCameraController == null)
                tacticalCameraController = FindAnyObjectByType<TacticalCameraController>();
            if (cameraDirector == null)
                cameraDirector = FindAnyObjectByType<CricketCameraDirector>();
        }

        private void Start()
        {
            if (tacticalCameraController == null)
                tacticalCameraController = FindAnyObjectByType<TacticalCameraController>();

            tacticalCam = tacticalCameraController != null ? tacticalCameraController.TacticalCamera : null;
            ConfigureCamera();
            CreateMapFrame();

            // Map decorations are always visible (inside the minimap viewport).
            SetTacticalOverlays(true);

            // Director's DisableForeignSceneCameras ran at its Awake (we start disabled),
            // so enabling here is safe and it will not fight us afterwards.
            if (tacticalCam != null)
                tacticalCam.enabled = true;

            ApplyExpandedImmediate(startExpanded);
        }

        private void Update()
        {
            // Keep the map camera alive even if another system disables it.
            if (tacticalCam != null && !tacticalCam.enabled)
                tacticalCam.enabled = true;

            // Late-spawned visuals need the TacticalMap layer; other cameras need the
            // layer stripped. Cheap periodic sweep (a few dozen objects).
            if (Time.unscaledTime >= nextLayerSweepTime)
            {
                nextLayerSweepTime = Time.unscaledTime + 0.5f;
                EnsureLayersAndCullingMasks();
            }

            bool togglePressed = false;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && (kb.tabKey.wasPressedThisFrame || kb.mKey.wasPressedThisFrame))
                togglePressed = true;
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.M))
                togglePressed = true;
#endif
            if (togglePressed)
                ToggleView();

            // Follow window resize while expanded.
            if (IsTacticalViewActive && resizeRoutine == null && mapFrame != null)
                mapFrame.sizeDelta = ScreenSizeToCanvasUnits();

            UpdateCameraViewport();
        }

        public void ToggleView() => SetExpanded(!IsTacticalViewActive);

        public void SwitchToTactical() => SetExpanded(true);
        public void SwitchToGameplay() => SetExpanded(false);

        /// <summary>Runtime wiring for the TacticalMapBootstrapper.</summary>
        public void Initialize(
            CricketCameraDirector director,
            TacticalCameraController tactical,
            BallTrackingSystem ball,
            PlayerPositionTracker players,
            CricketPitchVisualizer pitch,
            bool keepBallIndicator)
        {
            cameraDirector = director;
            tacticalCameraController = tactical;
            ballTracker = ball;
            playerTracker = players;
            pitchVisualizer = pitch;
            // keepBallIndicator is ignored in minimap mode: the map is always visible.

            // Initialize() can run after Start() (wickets spawn late), so make sure the
            // freshly-wired subsystems turn their visuals on for the always-visible map.
            SetTacticalOverlays(true);
        }

        // ---- Expand / collapse -----------------------------------------------------

        private void SetExpanded(bool expanded)
        {
            if (IsTacticalViewActive == expanded) return;

            if (resizeRoutine != null)
            {
                StopCoroutine(resizeRoutine);
                resizeRoutine = null;
            }

            IsTacticalViewActive = expanded;
            OnViewModeChanged?.Invoke(expanded);

            if (frameHintText != null)
                frameHintText.text = expanded ? "TAB / M: shrink" : "TAB / M: expand";

            if (tacticalCameraController != null)
                tacticalCameraController.InputEnabled = false; // enabled at animation end

            if (transitionDuration <= 0.01f || mapFrame == null)
            {
                ApplyExpandedImmediate(expanded);
                return;
            }

            resizeRoutine = StartCoroutine(ResizeRoutine(expanded));
        }

        private IEnumerator ResizeRoutine(bool expand)
        {
            Vector2 startPos = mapFrame.anchoredPosition;
            Vector2 startSize = mapFrame.sizeDelta;
            Vector2 endPos = expand ? new Vector2(0f, 0f) : new Vector2(screenMargin, -screenMargin);
            Vector2 endSize = expand ? ScreenSizeToCanvasUnits() : minimapSize;

            float elapsed = 0f;
            while (elapsed < transitionDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, elapsed / transitionDuration);
                mapFrame.anchoredPosition = Vector2.Lerp(startPos, endPos, t);
                mapFrame.sizeDelta = Vector2.Lerp(startSize, endSize, t);
                UpdateCameraViewport();
                yield return null;
            }

            mapFrame.anchoredPosition = endPos;
            mapFrame.sizeDelta = endSize;
            if (tacticalCameraController != null)
                tacticalCameraController.InputEnabled = expand;
            if (expand && tacticalCameraController != null)
                tacticalCameraController.ResetView();

            resizeRoutine = null;
        }

        private void ApplyExpandedImmediate(bool expanded)
        {
            IsTacticalViewActive = expanded;
            if (mapFrame != null)
            {
                mapFrame.anchoredPosition = expanded
                    ? new Vector2(0f, 0f)
                    : new Vector2(screenMargin, -screenMargin);
                mapFrame.sizeDelta = expanded
                    ? ScreenSizeToCanvasUnits()
                    : minimapSize;
            }
            if (tacticalCameraController != null)
                tacticalCameraController.InputEnabled = expanded;
            UpdateCameraViewport();
        }

        // ---- Camera / viewport -----------------------------------------------------

        private void ConfigureCamera()
        {
            if (tacticalCam == null) return;

            tacticalCam.enabled = true;
            tacticalCam.depth = CameraDepth; // draws over the gameplay camera view
            tacticalCam.clearFlags = CameraClearFlags.SolidColor;
            tacticalCam.backgroundColor = minimapBackground;
            tacticalCam.cullingMask = ~0;
        }

        private void UpdateCameraViewport()
        {
            if (tacticalCam == null || mapViewport == null) return;

            mapViewport.GetWorldCorners(worldCorners);
            float sw = Screen.width;
            float sh = Screen.height;
            if (sw <= 1 || sh <= 1) return;

            float xMin = worldCorners[0].x;
            float yMin = worldCorners[0].y;
            float xMax = worldCorners[2].x;
            float yMax = worldCorners[2].y;

            var viewport = new Rect(
                xMin / sw,
                yMin / sh,
                Mathf.Max(0.02f, (xMax - xMin) / sw),
                Mathf.Max(0.02f, (yMax - yMin) / sh));

            tacticalCam.rect = viewport;
        }

        // ---- Layers ----------------------------------------------------------------

        private void EnsureLayersAndCullingMasks()
        {
            if (ballTracker != null) SetLayerRecursive(ballTracker.transform);
            if (playerTracker != null) SetLayerRecursive(playerTracker.transform);
            if (pitchVisualizer != null) SetLayerRecursive(pitchVisualizer.transform);

            int stripMask = ~(1 << TacticalLayer);
            Camera[] all = Camera.allCameras;
            for (int i = 0; i < all.Length; i++)
            {
                Camera cam = all[i];
                if (cam == null || cam == tacticalCam) continue;
                if ((cam.cullingMask & (1 << TacticalLayer)) != 0)
                    cam.cullingMask &= stripMask;
            }
        }

        private static void SetLayerRecursive(Transform root)
        {
            root.gameObject.layer = TacticalLayer;
            for (int i = 0; i < root.childCount; i++)
                SetLayerRecursive(root.GetChild(i));
        }

        // ---- Map frame ---------------------------------------------------------------

        private void CreateMapFrame()
        {
            Canvas canvas = FindOverlayCanvas();
            if (canvas == null) canvas = CreateOwnedCanvas();
            if (canvas == null) return;

            // Outer frame: green border panel with a title bar. Sized to the
            // viewport plus border/header chrome so the camera rect only mirrors
            // the inner map area.
            var frameObject = new GameObject("TacticalMapFrame");
            frameObject.transform.SetParent(canvas.transform, false);
            mapFrame = frameObject.AddComponent<RectTransform>();
            mapFrame.anchorMin = FrameAnchor;
            mapFrame.anchorMax = FrameAnchor;
            mapFrame.pivot = FramePivot;
            mapFrame.anchoredPosition = new Vector2(screenMargin, -screenMargin);
            mapFrame.sizeDelta = minimapSize;

            // The camera draws into this inner rect only. Stretch-anchored with
            // offsets, so it follows the frame automatically during animation.
            var viewportObject = new GameObject("TacticalMapViewport");
            viewportObject.transform.SetParent(mapFrame, false);
            mapViewport = viewportObject.AddComponent<RectTransform>();
            mapViewport.anchorMin = Vector2.zero;
            mapViewport.anchorMax = Vector2.one;
            mapViewport.offsetMin = new Vector2(frameBorderThickness, frameBorderThickness);
            mapViewport.offsetMax = new Vector2(
                -frameBorderThickness, -frameBorderThickness - frameHeaderHeight);

            // Border drawn as 4 edge images around the viewport (a full-panel image
            // would tint the map itself, since the camera draws *under* UI).
            frameBorderImage = CreateEdgeImage(mapFrame, "BorderTop",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -frameBorderThickness), Vector2.zero, frameColor);
            CreateEdgeImage(mapFrame, "BorderBottom",
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                Vector2.zero, new Vector2(0f, frameBorderThickness), frameColor);
            CreateEdgeImage(mapFrame, "BorderLeft",
                new Vector2(0f, 0f), new Vector2(0f, 1f),
                Vector2.zero, new Vector2(frameBorderThickness, 0f), frameColor);
            CreateEdgeImage(mapFrame, "BorderRight",
                new Vector2(1f, 0f), new Vector2(1f, 1f),
                new Vector2(-frameBorderThickness, 0f), Vector2.zero, frameColor);

            // Title bar sits above the viewport, inside the frame's top border.
            var headerObject = new GameObject("TacticalMapHeader");
            headerObject.transform.SetParent(mapFrame, false);
            frameHeaderImage = headerObject.AddComponent<Image>();
            frameHeaderImage.color = frameHeaderColor;
            frameHeaderImage.raycastTarget = false;
            var headerRect = ((RectTransform)headerObject.transform);
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.pivot = new Vector2(0f, 1f);
            headerRect.offsetMin = new Vector2(frameBorderThickness, -frameBorderThickness - frameHeaderHeight);
            headerRect.offsetMax = new Vector2(-frameBorderThickness, -frameBorderThickness);

            var titleObject = new GameObject("TacticalMapTitle");
            titleObject.transform.SetParent(headerRect, false);
            frameTitleText = titleObject.AddComponent<Text>();
            frameTitleText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            frameTitleText.fontSize = 24;
            frameTitleText.fontStyle = FontStyle.Bold;
            frameTitleText.color = new Color(0.72f, 1f, 0.80f);
            frameTitleText.alignment = TextAnchor.MiddleLeft;
            frameTitleText.raycastTarget = false;
            frameTitleText.text = frameTitle;
            var titleRect = ((RectTransform)titleObject.transform);
            titleRect.anchorMin = new Vector2(0f, 0f);
            titleRect.anchorMax = new Vector2(0f, 1f);
            titleRect.pivot = new Vector2(0f, 0.5f);
            titleRect.offsetMin = new Vector2(16f, 3f);
            titleRect.offsetMax = new Vector2(256f, -3f);

            // Hint on the right of the header.
            var hintObject = new GameObject("TacticalMapHint");
            hintObject.transform.SetParent(headerRect, false);
            var hintText = hintObject.AddComponent<Text>();
            hintText.font = frameTitleText.font;
            hintText.fontSize = 17;
            hintText.color = new Color(0.55f, 0.85f, 0.65f, 0.9f);
            hintText.alignment = TextAnchor.MiddleRight;
            hintText.raycastTarget = false;
            hintText.text = IsTacticalViewActive ? "TAB / M: shrink" : "TAB / M: expand";
            frameHintText = hintText;
            var hintRect = ((RectTransform)hintObject.transform);
            hintRect.anchorMin = new Vector2(1f, 0f);
            hintRect.anchorMax = new Vector2(1f, 1f);
            hintRect.pivot = new Vector2(1f, 0.5f);
            hintRect.offsetMin = new Vector2(-186f, 3f);
            hintRect.offsetMax = new Vector2(-16f, -3f);
        }

        private static Image CreateEdgeImage(
            RectTransform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            Color color)
        {
            var edgeObject = new GameObject(name);
            edgeObject.transform.SetParent(parent, false);
            var image = edgeObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            var rect = (RectTransform)edgeObject.transform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            return image;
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

            mapCanvas = canvas;
            return canvas;
        }

        /// <summary>Converts current screen pixel size into this canvas' unit space.</summary>
        private Vector2 ScreenSizeToCanvasUnits()
        {
            Canvas canvas = mapCanvas != null ? mapCanvas : (mapFrame != null ? mapFrame.GetComponentInParent<Canvas>() : null);
            float scale = canvas != null && canvas.scaleFactor > 0.0001f ? canvas.scaleFactor : 1f;
            return new Vector2(Screen.width / scale, Screen.height / scale);
        }

        // ---- Overlay visibility ------------------------------------------------------

        private void SetTacticalOverlays(bool active)
        {
            playerTracker?.SetMarkersVisible(active);
            pitchVisualizer?.SetOverlayVisible(active);
            ballTracker?.SetTacticalVisualsActive(active);
        }
    }
}
