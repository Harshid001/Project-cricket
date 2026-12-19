using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CricketGame.Presentation
{
    /// <summary>
    /// Non-blocking centered event banner ("FOUR!", "WICKET!", "FREE HIT", ...).
    /// Big text pops in over 0.15s, holds, then fades over 0.4s. Banners raised while
    /// one is already showing are queued (max 3, oldest dropped). Attach it under an
    /// existing canvas with <see cref="Bind"/> or let it build its own overlay canvas.
    /// </summary>
    public sealed class CricketHudEventBanner : MonoBehaviour
    {
        private const float PopInDuration = 0.15f;
        private const float SettleDuration = 0.08f;
        private const float FadeDuration = 0.4f;
        private const int MaxQueuedBanners = 3;

        private struct BannerRequest
        {
            public string Message;
            public Color Color;
            public float Duration;
        }

        private static readonly Dictionary<string, Font> FontCache = new Dictionary<string, Font>();
        private static bool fontLoadAttempted;

        [Header("Presentation")]
        [SerializeField, Min(24f)] private int fontSize = 128;
        [SerializeField, Min(0f)] private float centerOffsetY = 70f;

        private readonly Queue<BannerRequest> queue = new Queue<BannerRequest>(MaxQueuedBanners);

        private Canvas bannerCanvas;
        private GameObject ownedCanvasObject;
        private GameObject rootObject;
        private Text bannerText;
        private Coroutine playRoutine;
        private bool built;
        private bool showing;

        /// <summary>True while a banner is visible or animating.</summary>
        public bool IsShowing => showing;

        /// <summary>Number of banners waiting behind the visible one (0-3).</summary>
        public int QueuedCount => queue.Count;

        /// <summary>Raised once the queue and the visible banner are empty again.</summary>
        public event Action QueueDrained;

        // ---- Public API -----------------------------------------------------------

        /// <summary>
        /// Attaches the banner to <paramref name="canvas"/>. Pass null to let the
        /// banner build its own overlay canvas.
        /// </summary>
        public void Bind(Canvas canvas)
        {
            if (bannerCanvas != null && canvas != null && bannerCanvas != canvas)
            {
                // Re-parenting the visual root to another canvas.
                if (rootObject != null)
                    rootObject.transform.SetParent(canvas.transform, false);
            }

            if (canvas != null)
                bannerCanvas = canvas;

            EnsureBuilt();
        }

        /// <summary>
        /// Shows a centered banner. Non-blocking: returns immediately and animates in
        /// the background. When a banner is already showing the request is queued.
        /// </summary>
        public void ShowBanner(string message, Color color, float duration = 1.6f)
        {
            if (string.IsNullOrEmpty(message))
                return;

            EnsureBuilt();
            if (rootObject == null || bannerText == null)
                return;

            var request = new BannerRequest
            {
                Message = message,
                Color = color,
                Duration = Mathf.Max(PopInDuration + SettleDuration + FadeDuration + 0.1f, duration)
            };

            if (showing)
            {
                // Drop the oldest queued banner before overflowing.
                while (queue.Count >= MaxQueuedBanners)
                    queue.Dequeue();
                queue.Enqueue(request);
                return;
            }

            if (!isActiveAndEnabled)
            {
                // Cannot run coroutines while inactive; leave it queued for OnEnable.
                while (queue.Count >= MaxQueuedBanners)
                    queue.Dequeue();
                queue.Enqueue(request);
                return;
            }

            playRoutine = StartCoroutine(PlayRoutine(request));
        }

        /// <summary>Clears any queued banners without interrupting the visible one.</summary>
        public void ClearQueue()
        {
            queue.Clear();
        }

        /// <summary>Immediately hides the banner and clears the queue.</summary>
        public void Hide()
        {
            queue.Clear();
            if (playRoutine != null)
            {
                StopCoroutine(playRoutine);
                playRoutine = null;
            }
            showing = false;
            if (rootObject != null)
                rootObject.SetActive(false);
        }

        // Convenience events -------------------------------------------------------

        public void ShowFour() => ShowBanner("FOUR!", new Color(0.25f, 0.85f, 0.38f, 1f));
        public void ShowSix() => ShowBanner("SIX!", new Color(0.2f, 0.85f, 0.95f, 1f));
        public void ShowWicket() => ShowBanner("WICKET!", new Color(0.95f, 0.18f, 0.16f, 1f));
        public void ShowNoBall() => ShowBanner("NO BALL", new Color(1f, 0.6f, 0.15f, 1f));
        public void ShowFreeHit() => ShowBanner("FREE HIT", new Color(0.96f, 0.88f, 0.18f, 1f));
        public void ShowWide() => ShowBanner("WIDE", new Color(1f, 0.72f, 0.2f, 1f));
        public void ShowDotBall() => ShowBanner("DOT BALL", new Color(0.78f, 0.84f, 0.9f, 1f), 1.1f);
        public void ShowOverComplete() => ShowBanner("OVER COMPLETE", new Color(0.4f, 0.75f, 1f, 1f), 1.4f);

        /// <summary>
        /// Creates a banner under an existing canvas (or as its own overlay canvas
        /// when <paramref name="canvas"/> is null) and returns the component.
        /// </summary>
        public static CricketHudEventBanner CreateUnder(Canvas canvas)
        {
            GameObject host = new GameObject("CricketHudEventBanner");
            if (canvas != null)
                host.transform.SetParent(canvas.transform, false);
            host.AddComponent<RectTransform>();
            CricketHudEventBanner banner = host.AddComponent<CricketHudEventBanner>();
            banner.Bind(canvas);
            return banner;
        }

        // ---- Unity lifecycle ------------------------------------------------------

        private void Awake()
        {
            EnsureBuilt();
        }

        private void OnEnable()
        {
            // Flush a request that was made while the banner was inactive.
            if (!showing && playRoutine == null && queue.Count > 0 && rootObject != null)
                playRoutine = StartCoroutine(PlayRoutine(queue.Dequeue()));
        }

        private void OnDestroy()
        {
            if (playRoutine != null)
            {
                StopCoroutine(playRoutine);
                playRoutine = null;
            }
            if (rootObject != null)
                Destroy(rootObject);
            if (ownedCanvasObject != null)
                Destroy(ownedCanvasObject);
        }

        // ---- Animation ------------------------------------------------------------

        private IEnumerator PlayRoutine(BannerRequest request)
        {
            showing = true;

            if (rootObject == null || bannerText == null)
            {
                showing = false;
                playRoutine = null;
                yield break;
            }

            rootObject.SetActive(true);
            bannerText.text = request.Message;
            bannerText.color = request.Color;

            RectTransform rootRect = rootObject.GetComponent<RectTransform>();
            float holdDuration = Mathf.Max(0.15f,
                request.Duration - PopInDuration - SettleDuration - FadeDuration);

            // Pop in: 0.55 -> 1.08 scale, alpha 0 -> 1.
            float elapsed = 0f;
            while (elapsed < PopInDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(elapsed / PopInDuration);
                float eased = 1f - (1f - k) * (1f - k); // ease-out quad
                SetScale(rootRect, Mathf.LerpUnclamped(0.55f, 1.08f, eased));
                SetAlpha(request.Color, eased);
                yield return null;
            }

            // Settle: 1.08 -> 1.0.
            elapsed = 0f;
            while (elapsed < SettleDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(elapsed / SettleDuration);
                SetScale(rootRect, Mathf.LerpUnclamped(1.08f, 1f, k));
                SetAlpha(request.Color, 1f);
                yield return null;
            }

            SetScale(rootRect, 1f);

            // Hold.
            yield return new WaitForSecondsRealtime(holdDuration);

            // Fade out while shrinking slightly.
            elapsed = 0f;
            while (elapsed < FadeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(elapsed / FadeDuration);
                SetAlpha(request.Color, 1f - k);
                SetScale(rootRect, Mathf.LerpUnclamped(1f, 0.92f, k));
                yield return null;
            }

            SetAlpha(request.Color, 0f);
            rootObject.SetActive(false);
            showing = false;
            playRoutine = null;

            if (queue.Count > 0)
            {
                playRoutine = StartCoroutine(PlayRoutine(queue.Dequeue()));
            }
            else
            {
                QueueDrained?.Invoke();
            }
        }

        private void SetScale(RectTransform rootRect, float scale)
        {
            if (rootRect != null)
                rootRect.localScale = new Vector3(scale, scale, 1f);
        }

        private void SetAlpha(Color baseColor, float alpha)
        {
            if (bannerText == null)
                return;
            bannerText.color = new Color(baseColor.r, baseColor.g, baseColor.b, Mathf.Clamp01(alpha));
        }

        // ---- Building -------------------------------------------------------------

        private void EnsureBuilt()
        {
            if (built)
                return;
            built = true;

            try
            {
                Canvas canvas = bannerCanvas != null ? bannerCanvas : FindSceneOverlayCanvasOrBuild();
                if (canvas == null)
                    return;
                bannerCanvas = canvas;

                GameObject root = new GameObject("EventBannerRoot");
                root.transform.SetParent(canvas.transform, false);
                rootObject = root;

                RectTransform rootRect = root.AddComponent<RectTransform>();
                rootRect.anchorMin = new Vector2(0.5f, 0.5f);
                rootRect.anchorMax = new Vector2(0.5f, 0.5f);
                rootRect.pivot = new Vector2(0.5f, 0.5f);
                rootRect.anchoredPosition = new Vector2(0f, centerOffsetY);
                rootRect.sizeDelta = new Vector2(1600f, 260f);

                GameObject textObject = new GameObject("EventBannerText");
                textObject.transform.SetParent(root.transform, false);
                RectTransform textRect = textObject.AddComponent<RectTransform>();
                textRect.anchorMin = Vector2.zero;
                textRect.anchorMax = Vector2.one;
                textRect.offsetMin = Vector2.zero;
                textRect.offsetMax = Vector2.zero;

                Text text = textObject.AddComponent<Text>();
                Font font = LoadBuiltinFont();
                text.font = font;
                text.fontSize = fontSize;
                text.fontStyle = FontStyle.Bold;
                text.alignment = TextAnchor.MiddleCenter;
                text.color = Color.white;
                text.horizontalOverflow = HorizontalWrapMode.Overflow;
                text.verticalOverflow = VerticalWrapMode.Overflow;
                text.supportRichText = false;
                text.raycastTarget = false;
                if (font == null)
                {
                    text.enabled = false;
                    Debug.LogWarning("CricketHudEventBanner could not resolve a builtin font; banner text is hidden.");
                }

                Shadow shadow = textObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
                shadow.effectDistance = new Vector2(4f, -4f);

                bannerText = text;
                root.SetActive(false);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                rootObject = null;
                bannerText = null;
            }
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

            GameObject canvasObject = new GameObject("CricketHudEventBannerCanvas");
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
            {
                Font cached;
                return FontCache.TryGetValue("builtin", out cached) ? cached : null;
            }
            fontLoadAttempted = true;

            Font font = null;
            // Unity 2022.2+ ships the built-in font as LegacyRuntime.ttf; Arial.ttf
            // throws there, so try the modern name first and fall back silently.
            try
            {
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            catch (Exception)
            {
                font = null;
            }

            if (font == null)
            {
                try
                {
                    font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                }
                catch (Exception)
                {
                    font = null;
                }
            }

            if (font == null)
            {
                try
                {
                    font = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Segoe UI", "Liberation Sans" }, 16);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("CricketHudEventBanner could not create a fallback OS font: " + e.Message);
                }
            }

            FontCache["builtin"] = font;
            return font;
        }
    }
}
