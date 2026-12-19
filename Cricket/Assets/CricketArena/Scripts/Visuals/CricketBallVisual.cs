using UnityEngine;

namespace CricketArena.Visuals
{
    public enum CricketBallVariant
    {
        RedTest = 0,
        WhiteOdi = 1,
        PinkDayNight = 2
    }

    /// <summary>
    /// Allows runtime or Inspector switching of authentic cricket ball variants
    /// (lacquered Red Test leather, White ODI leather, Pink Day/Night leather)
    /// while preserving ball collider, rotation, and trajectory physics.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CricketBallVisual : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

        [SerializeField] private CricketBallVariant variant = CricketBallVariant.RedTest;
        [SerializeField] private Renderer leatherRenderer;
        [SerializeField] private Renderer seamRenderer;

        private MaterialPropertyBlock leatherMpb;
        private MaterialPropertyBlock seamMpb;

        public CricketBallVariant Variant => variant;

        private void OnEnable()
        {
            ApplyVariant(variant);
        }

        public void ApplyVariant(CricketBallVariant v)
        {
            variant = v;
            if (leatherRenderer == null)
                leatherRenderer = GetComponent<Renderer>();
            if (seamRenderer == null)
            {
                Transform t = transform.Find("Stitched Seam");
                if (t != null) seamRenderer = t.GetComponent<Renderer>();
            }

            leatherMpb ??= new MaterialPropertyBlock();
            seamMpb ??= new MaterialPropertyBlock();

            Color leatherCol;
            Color seamCol;
            float smooth;

            switch (v)
            {
                case CricketBallVariant.WhiteOdi:
                    leatherCol = new Color(0.88f, 0.87f, 0.83f);
                    seamCol = new Color(0.14f, 0.28f, 0.16f);
                    smooth = 0.56f;
                    break;
                case CricketBallVariant.PinkDayNight:
                    leatherCol = new Color(0.86f, 0.28f, 0.44f);
                    seamCol = new Color(0.14f, 0.12f, 0.14f);
                    smooth = 0.64f;
                    break;
                default:
                    leatherCol = new Color(0.56f, 0.08f, 0.07f);
                    seamCol = new Color(0.88f, 0.85f, 0.76f);
                    smooth = 0.60f;
                    break;
            }

            if (leatherRenderer != null)
            {
                leatherMpb.SetColor(BaseColorId, leatherCol);
                leatherMpb.SetFloat(SmoothnessId, smooth);
                leatherRenderer.SetPropertyBlock(leatherMpb);
            }
            if (seamRenderer != null)
            {
                seamMpb.SetColor(BaseColorId, seamCol);
                seamRenderer.SetPropertyBlock(seamMpb);
            }
        }
    }
}
