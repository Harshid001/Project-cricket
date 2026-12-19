using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CricketArena.EditorTools
{
    /// <summary>Creates the materials and textures. Works with URP and the Built-in pipeline.</summary>
    internal sealed class StadiumMaterials
    {
        public readonly Material Grass, Pitch, Paint, Wood, Rope, Concrete, ConcreteShade, Boards, Sightscreen, Metal, Lamp;
        public readonly Material[] Crowd;

        private readonly string folder;
        private readonly Shader shader;

        public static Shader FindLitShader()
        {
            return GraphicsSettings.currentRenderPipeline == null
                ? Shader.Find("Standard")
                : Shader.Find("Universal Render Pipeline/Lit");
        }

        public StadiumMaterials(string outputFolder)
        {
            folder = outputFolder;
            shader = FindLitShader();

            Grass = Make("Grass", Color.white, GrassTexture());
            Pitch = Make("PitchClay", Color.white, PitchTexture());
            Paint = Make("CreasePaint", new Color(0.95f, 0.95f, 0.92f));
            Wood = Make("Wood", new Color(0.86f, 0.70f, 0.45f));
            Rope = Make("BoundaryRope", new Color(0.95f, 0.95f, 0.95f));
            Concrete = Make("Concrete", new Color(0.45f, 0.47f, 0.52f));
            ConcreteShade = Make("ConcreteShade", new Color(0.33f, 0.34f, 0.38f));
            Boards = Make("Boards", new Color(0.05f, 0.22f, 0.62f));
            Sightscreen = Make("Sightscreen", new Color(0.91f, 0.91f, 0.88f)); // crisp off-white, matte (covers the ball at both ends)
            Metal = Make("Metal", new Color(0.62f, 0.64f, 0.67f));

            Lamp = Make("Lamp", Color.white);
            Lamp.EnableKeyword("_EMISSION");
            Lamp.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            Lamp.SetColor("_EmissionColor", Color.white * 1.5f);

            Crowd = new[]
            {
                Make("CrowdBlue", new Color(0.12f, 0.35f, 0.80f)),
                Make("CrowdYellow", new Color(0.95f, 0.76f, 0.10f)),
                Make("CrowdRed", new Color(0.75f, 0.14f, 0.14f)),
                Make("CrowdWhite", new Color(0.88f, 0.88f, 0.88f)),
                Make("CrowdGreen", new Color(0.16f, 0.42f, 0.26f)),
                Make("CrowdOrange", new Color(0.88f, 0.42f, 0.10f)),
                Make("CrowdPurple", new Color(0.38f, 0.20f, 0.55f)),
                Make("CrowdTeal", new Color(0.10f, 0.52f, 0.55f))
            };
        }

        private Material Make(string name, Color color, Texture2D texture = null)
        {
            var material = new Material(shader) { name = name };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.1f);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0.1f);
            if (texture != null) material.mainTexture = texture;
            // Turf must never pick up grazing-angle sky reflections (bright white curves
            // across the outfield from wide cameras).
            if (name == "Grass" || name == "PitchClay")
            {
                if (material.HasProperty("_EnvReflections")) material.SetFloat("_EnvReflections", name == "Grass" ? 0f : 0.15f);
                if (material.HasProperty("_SpecularHighlights"))
                {
                    material.SetFloat("_SpecularHighlights", 0f);
                    material.DisableKeyword("_SPECULARHIGHLIGHTS_ENABLED");
                    material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                }
            }
            AssetDatabase.CreateAsset(material, folder + "/" + name + ".mat");
            return material;
        }

        // Two mowing stripes per tile with a little grain.
        private Texture2D GrassTexture()
        {
            const int size = 512;
            var random = new System.Random(1);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool light = x < size / 2;
                    float grain = 0.9f + 0.2f * (float)random.NextDouble();
                    pixels[y * size + x] = light
                        ? new Color(0.28f * grain, 0.55f * grain, 0.17f * grain)
                        : new Color(0.23f * grain, 0.47f * grain, 0.14f * grain);
                }
            }
            return SaveTexture("GrassTexture", size, size, pixels, TextureWrapMode.Repeat);
        }

        // Dry clay with wear near the creases and on a good length.
        private Texture2D PitchTexture()
        {
            const int width = 256, height = 1024;
            var random = new System.Random(2);
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float v = y / (float)(height - 1);
                for (int x = 0; x < width; x++)
                {
                    float u = x / (float)(width - 1);
                    float across = Bump(u - 0.5f, 0.22f);
                    float wear = across * (0.14f * (Bump(v - 0.15f, 0.05f) + Bump(v - 0.85f, 0.05f))
                                           + 0.08f * (Bump(v - 0.32f, 0.06f) + Bump(v - 0.68f, 0.06f)));
                    float shade = (0.93f + 0.14f * (float)random.NextDouble()) * (1f - wear);
                    pixels[y * width + x] = new Color(0.74f * shade, 0.63f * shade, 0.42f * shade);
                }
            }
            return SaveTexture("PitchTexture", width, height, pixels, TextureWrapMode.Clamp);
        }

        private static float Bump(float distance, float spread)
        {
            return Mathf.Exp(-(distance * distance) / (spread * spread));
        }

        private Texture2D SaveTexture(string name, int width, int height, Color[] pixels, TextureWrapMode wrap)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true)
            {
                name = name,
                wrapMode = wrap,
                anisoLevel = 8
            };
            texture.SetPixels(pixels);
            texture.Apply(true);
            AssetDatabase.CreateAsset(texture, folder + "/" + name + ".asset");
            return texture;
        }
    }
}
