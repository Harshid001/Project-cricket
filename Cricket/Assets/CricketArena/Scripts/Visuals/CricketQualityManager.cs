using CricketArena.Stadium;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CricketArena.Visuals
{
    public enum CricketQualityTier
    {
        Low = 0,
        Medium = 1,
        High = 2,
        Ultra = 3
    }

    /// <summary>
    /// Runtime graphics quality controller tuned for RTX 4060 Laptop (8 GB VRAM / 16 GB RAM).
    /// Synchronizes Unity QualitySettings (Low, Medium, High, Ultra), mipmap streaming budget,
    /// GPU-instanced crowd density, 3D grass blade distance, VFX particle budget, and shadow detail.
    /// Press F6 during gameplay to cycle quality presets live.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CricketQualityManager : MonoBehaviour
    {
        [SerializeField] private CricketQualityTier defaultTier = CricketQualityTier.High;
        [SerializeField] private bool enableHotkeyCycle = true;

        private StadiumCrowdRenderer crowdRenderer;
        private CricketGrassRenderer grassRenderer;
        private CricketVfxManager vfxManager;
        private string toastText;
        private float toastTimer;

        public CricketQualityTier ActiveTier { get; private set; }

        private void Awake()
        {
            ResolveRefs();
            // Clamp initial default cleanly within project QualitySettings.names
            ApplyTier(defaultTier);
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            if (enableHotkeyCycle && Keyboard.current != null && Keyboard.current.f6Key.wasPressedThisFrame)
            {
                int next = ((int)ActiveTier + 1) % 4;
                ApplyTier((CricketQualityTier)next);
                toastText = $"Graphics Quality: {ActiveTier}";
                toastTimer = 2.4f;
            }
            if (toastTimer > 0f) toastTimer -= Time.deltaTime;
        }

        public void ApplyTier(CricketQualityTier tier)
        {
            ActiveTier = tier;
            ResolveRefs();

            string targetName = tier.ToString();
            string[] names = QualitySettings.names;
            int foundIdx = -1;
            for (int i = 0; i < names.Length; i++)
            {
                if (string.Equals(names[i], targetName, System.StringComparison.OrdinalIgnoreCase))
                {
                    foundIdx = i;
                    break;
                }
            }
            if (foundIdx >= 0 && QualitySettings.GetQualityLevel() != foundIdx)
                QualitySettings.SetQualityLevel(foundIdx, true);

            QualitySettings.streamingMipmapsActive = true;

            switch (tier)
            {
                case CricketQualityTier.Ultra:
                    QualitySettings.streamingMipmapsMemoryBudget = 1024f;
                    QualitySettings.lodBias = 1.6f;
                    crowdRenderer?.SetDensityMultiplier(1.0f);
                    grassRenderer?.SetQualityTuning(1.0f, 52f);
                    vfxManager?.SetQualityScale(1.0f);
                    break;

                case CricketQualityTier.High:
                    QualitySettings.streamingMipmapsMemoryBudget = 768f;
                    QualitySettings.lodBias = 1.25f;
                    crowdRenderer?.SetDensityMultiplier(0.85f);
                    grassRenderer?.SetQualityTuning(0.78f, 38f);
                    vfxManager?.SetQualityScale(0.85f);
                    break;

                case CricketQualityTier.Medium:
                    QualitySettings.streamingMipmapsMemoryBudget = 512f;
                    QualitySettings.lodBias = 0.95f;
                    crowdRenderer?.SetDensityMultiplier(0.60f);
                    grassRenderer?.SetQualityTuning(0.45f, 26f);
                    vfxManager?.SetQualityScale(0.60f);
                    break;

                case CricketQualityTier.Low:
                    QualitySettings.streamingMipmapsMemoryBudget = 384f;
                    QualitySettings.lodBias = 0.70f;
                    crowdRenderer?.SetDensityMultiplier(0.32f);
                    grassRenderer?.SetQualityTuning(0.0f, 12f);
                    vfxManager?.SetQualityScale(0.35f);
                    break;
            }
        }

        private void OnGUI()
        {
            if (toastTimer <= 0f || string.IsNullOrEmpty(toastText)) return;
            GUIStyle style = new GUIStyle(GUI.skin.box)
            {
                fontSize = 14,
                alignment = TextAnchor.MiddleCenter
            };
            style.normal.textColor = Color.white;
            GUI.Box(new Rect(Screen.width - 230f, 16f, 214f, 32f), toastText, style);
        }

        private void ResolveRefs()
        {
            if (crowdRenderer == null) crowdRenderer = FindAnyObjectByType<StadiumCrowdRenderer>();
            if (grassRenderer == null) grassRenderer = FindAnyObjectByType<CricketGrassRenderer>();
            if (vfxManager == null) vfxManager = FindAnyObjectByType<CricketVfxManager>();
        }
    }
}
