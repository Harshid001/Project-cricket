using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CricketArena.EditorTools
{
    /// <summary>
    /// Generates high-resolution, compressed, mip-mapped PBR texture sets (Albedo, Normal, Roughness)
    /// for turf, pitch clay, willow wood, leather cricket ball, architectural concrete, brushed steel,
    /// sports pads/gloves, skin micro-pores, and stadium sponsor LED boards.
    /// </summary>
    public static class CricketPbrTextureGenerator
    {
        public const string TextureFolder = "Assets/CricketArena/Generated/Textures";

        [MenuItem("Tools/Cricket Arena/Generate AAA PBR Textures")]
        public static void GenerateAll(bool forceRegenerate = false)
        {
            EnsureFolder("Assets/CricketArena");
            EnsureFolder("Assets/CricketArena/Generated");
            EnsureFolder(TextureFolder);

            GenerateTurfTextures(forceRegenerate);
            GeneratePitchTextures(forceRegenerate);
            GenerateWillowTextures(forceRegenerate);
            GenerateGripTextures(forceRegenerate);
            GenerateBallLeatherTextures(forceRegenerate);
            GenerateConcreteTextures(forceRegenerate);
            GenerateSteelTextures(forceRegenerate);
            GenerateRoofCladdingTextures(forceRegenerate);
            GenerateSkinDetailNormal(forceRegenerate);
            GenerateLeatherPadTextures(forceRegenerate);
            GenerateHelmetNormal(forceRegenerate);
            GenerateBoundaryRopeTextures(forceRegenerate);
            GenerateWoodStumpTextures(forceRegenerate);
            GenerateSponsorAtlas(forceRegenerate);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        public static Texture2D Load(string fileName)
        {
            return AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + "/" + fileName);
        }

        // ------------------------------------------------------------------ Generators

        private static void GenerateTurfTextures(bool force)
        {
            const int w = 1024, h = 1024;
            float[] height = new float[w * h];
            Color[] albedo = new Color[w * h];

            for (int y = 0; y < h; y++)
            {
                float v = y / (float)h;
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w;
                    // Tileable periodic blade clumps + micro-fibers
                    float macro = TileFbm(u, v, 6f, 4, 11);
                    float clump = TileFbm(u, v, 24f, 4, 29);
                    float blade = TileFbm(u, v, 72f, 3, 53);
                    float micro = TileFbm(u, v, 144f, 2, 87);

                    float hVal = clump * 0.45f + blade * 0.40f + micro * 0.15f;
                    height[y * w + x] = hVal;

                    // Rich healthy ryegrass palette (avoiding neon green or dead olive)
                    float shade = 0.88f + macro * 0.14f + blade * 0.12f;
                    float dryTip = Mathf.Clamp01((blade - 0.55f) * 2.1f) * 0.14f;
                    Color lush = new Color(0.145f, 0.325f, 0.088f);
                    Color deep = new Color(0.095f, 0.245f, 0.062f);
                    Color baseCol = Color.Lerp(deep, lush, Mathf.Clamp01(clump * 0.7f + 0.35f));
                    baseCol = Color.Lerp(baseCol, new Color(0.28f, 0.36f, 0.13f), dryTip);
                    albedo[y * w + x] = new Color(baseCol.r * shade, baseCol.g * shade, baseCol.b * shade, 1f);
                }
            }

            WritePng("Grass_Albedo.png", w, h, albedo, false, false, false, TextureWrapMode.Repeat, force);
            WriteNormalFromHeight("Grass_Normal.png", w, h, height, 2.2f, true, TextureWrapMode.Repeat, force);
        }

        private static void GeneratePitchTextures(bool force)
        {
            const int w = 1024, h = 2048;
            float[] height = new float[w * h];
            Color[] albedo = new Color[w * h];
            Color[] mask = new Color[w * h];

            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1);
                    float clayGrain = Fbm(u * 26f, v * 52f, 4, 121);
                    float fineSilt = Fbm(u * 80f, v * 160f, 3, 17);
                    float macroPatch = Fbm(u * 6f, v * 12f, 4, 41);

                    // Centre corridor wear + bowler follow-through rough & batter crease footmarks
                    float centerBand = Mathf.Exp(-Mathf.Pow((u - 0.5f) / 0.22f, 2f));
                    float batterCrease = Mathf.Exp(-Mathf.Pow((v - 0.14f) / 0.035f, 2f)) + Mathf.Exp(-Mathf.Pow((v - 0.86f) / 0.035f, 2f));
                    float bowlerLanding = Mathf.Exp(-Mathf.Pow((v - 0.24f) / 0.055f, 2f)) * Mathf.Exp(-Mathf.Pow((u - 0.36f) / 0.12f, 2f))
                                        + Mathf.Exp(-Mathf.Pow((v - 0.76f) / 0.055f, 2f)) * Mathf.Exp(-Mathf.Pow((u - 0.64f) / 0.12f, 2f));
                    float goodLengthWear = Mathf.Exp(-Mathf.Pow((v - 0.33f) / 0.07f, 2f)) + Mathf.Exp(-Mathf.Pow((v - 0.67f) / 0.07f, 2f));

                    float scuff = Mathf.Clamp01(bowlerLanding * 0.75f + centerBand * batterCrease * 0.55f + centerBand * goodLengthWear * 0.22f);

                    // Hairline rolled-soil cracks
                    float crackNoise = Fbm(u * 10f, v * 20f, 5, 63);
                    float crack = Mathf.Clamp01(1f - Mathf.Abs(crackNoise - 0.5f) * 28f) * (0.45f + scuff * 0.55f);

                    // Sparse green grass stubble along the outer pitch margins
                    float edgeDist = Mathf.Min(u, 1f - u);
                    float apron = Mathf.Clamp01(1f - edgeDist / 0.10f);
                    float stubble = apron * Mathf.Clamp01((Fbm(u * 38f, v * 76f, 3, 99) - 0.25f) * 2.1f);

                    // Chalk dust tint around popping/bowling creases
                    float chalk = (Mathf.Exp(-Mathf.Pow((v - 0.142f) / 0.012f, 2f)) + Mathf.Exp(-Mathf.Pow((v - 0.858f) / 0.012f, 2f)))
                                * Mathf.Clamp01(1.1f - Mathf.Abs(u - 0.5f) * 1.4f) * 0.18f;

                    float hVal = clayGrain * 0.45f + fineSilt * 0.35f - crack * 0.65f - scuff * (fineSilt * 0.5f);
                    height[y * w + x] = hVal;

                    // Natural rolled buff clay + darker scuffed dusty soil + subtle rolled sheen
                    Color freshClay = new Color(0.56f, 0.45f, 0.31f);
                    Color rolledCentre = new Color(0.62f, 0.52f, 0.37f);
                    Color footmarkDust = new Color(0.41f, 0.32f, 0.22f);
                    Color grassEdge = new Color(0.24f, 0.35f, 0.16f);

                    Color col = Color.Lerp(freshClay, rolledCentre, centerBand * 0.55f);
                    col *= (0.90f + macroPatch * 0.14f + clayGrain * 0.10f);
                    col = Color.Lerp(col, footmarkDust, scuff * 0.68f);
                    col *= (1f - crack * 0.32f);
                    col = Color.Lerp(col, grassEdge, stubble * 0.78f);
                    col = Color.Lerp(col, new Color(0.86f, 0.85f, 0.80f), chalk);

                    albedo[y * w + x] = new Color(col.r, col.g, col.b, 1f);

                    // MaskMap (R=Metallic 0, G=AO, B=Detail, A=Smoothness)
                    float ao = Mathf.Clamp01(1f - crack * 0.45f - scuff * 0.22f);
                    float smooth = Mathf.Clamp01(0.24f + centerBand * 0.12f - scuff * 0.16f - stubble * 0.10f);
                    mask[y * w + x] = new Color(0f, ao, 0.5f, smooth);
                }
            }

            WritePng("Pitch_Albedo.png", w, h, albedo, false, false, false, TextureWrapMode.Clamp, force);
            WriteNormalFromHeight("Pitch_Normal.png", w, h, height, 1.8f, false, TextureWrapMode.Clamp, force);
            WritePng("Pitch_Mask.png", w, h, mask, true, false, false, TextureWrapMode.Clamp, force);
        }

        private static void GenerateWillowTextures(bool force)
        {
            const int w = 512, h = 512;
            float[] height = new float[w * h];
            Color[] albedo = new Color[w * h];

            for (int y = 0; y < h; y++)
            {
                float v = y / (float)h;
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w;
                    // Vertical straight English willow wood grain lines with slight organic wobble
                    float wobble = TileFbm(u, v, 3f, 3, 211) * 0.03f;
                    float grain = Mathf.Sin((u + wobble) * 90f) * 0.5f + 0.5f;
                    float fineGrain = TileFbm(u * 2f, v * 0.4f, 18f, 3, 223);
                    float heartwood = Mathf.SmoothStep(0.15f, 0.85f, Mathf.Abs(u - 0.5f) * 1.8f);

                    // Subtle red leather ball scuff around sweet spot (center-lower)
                    float dSweet = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.36f));
                    float sweetScuff = Mathf.Exp(-dSweet * dSweet * 45f) * TileFbm(u, v, 14f, 3, 239) * 0.25f;

                    height[y * w + x] = grain * 0.3f + fineGrain * 0.4f;

                    Color paleWillow = new Color(0.62f, 0.48f, 0.29f);
                    Color warmWillow = new Color(0.46f, 0.32f, 0.17f);
                    Color c = Color.Lerp(paleWillow, warmWillow, heartwood * 0.48f + grain * 0.28f);
                    c *= (0.93f + fineGrain * 0.14f);
                    c = Color.Lerp(c, new Color(0.52f, 0.14f, 0.11f), sweetScuff);
                    albedo[y * w + x] = new Color(c.r, c.g, c.b, 1f);
                }
            }

            WritePng("Willow_Albedo.png", w, h, albedo, false, false, false, TextureWrapMode.Repeat, force);
            WriteNormalFromHeight("Willow_Normal.png", w, h, height, 1.1f, true, TextureWrapMode.Repeat, force);
        }

        private static void GenerateGripTextures(bool force)
        {
            const int w = 512, h = 512;
            float[] height = new float[w * h];
            Color[] albedo = new Color[w * h];

            for (int y = 0; y < h; y++)
            {
                float v = y / (float)h;
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w;
                    // Chevron + diamond rubber grip dimples
                    float gx = Mathf.Abs((u * 18f) % 1f - 0.5f) * 2f;
                    float gy = Mathf.Abs((v * 28f) % 1f - 0.5f) * 2f;
                    float dimple = Mathf.Clamp01(1f - Mathf.Max(gx, gy));
                    float spiral = Mathf.Abs(Mathf.Sin((u * 6f + v * 10f) * Mathf.PI)) * 0.4f;
                    height[y * w + x] = dimple * 0.7f + spiral * 0.3f;

                    Color rubber = Color.Lerp(new Color(0.08f, 0.12f, 0.14f), new Color(0.14f, 0.22f, 0.24f), dimple);
                    albedo[y * w + x] = new Color(rubber.r, rubber.g, rubber.b, 1f);
                }
            }

            WritePng("BatGrip_Albedo.png", w, h, albedo, false, false, false, TextureWrapMode.Repeat, force);
            WriteNormalFromHeight("BatGrip_Normal.png", w, h, height, 2.4f, true, TextureWrapMode.Repeat, force);
        }

        private static void GenerateBallLeatherTextures(bool force)
        {
            const int w = 512, h = 512;
            float[] height = new float[w * h];
            Color[] albedo = new Color[w * h];

            for (int y = 0; y < h; y++)
            {
                float v = y / (float)h;
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w;
                    float pebble = TileFbm(u, v, 42f, 3, 311);
                    float fine = TileFbm(u, v, 96f, 2, 317);
                    // Equator quarter-seam groove at v = 0.5
                    float quarterSeam = Mathf.Exp(-Mathf.Pow((v - 0.5f) / 0.015f, 2f));
                    // Subtle wear gradient on one hemisphere (shine vs rough side)
                    float scuff = Mathf.Clamp01((u - 0.55f) * 2.5f) * (1f - pebble) * 0.28f;

                    height[y * w + x] = pebble * 0.65f + fine * 0.35f - quarterSeam * 0.9f;

                    Color baseLeather = Color.Lerp(new Color(0.46f, 0.045f, 0.055f), new Color(0.62f, 0.08f, 0.09f), pebble);
                    baseLeather = Color.Lerp(baseLeather, new Color(0.35f, 0.05f, 0.05f), quarterSeam * 0.6f);
                    baseLeather = Color.Lerp(baseLeather, new Color(0.55f, 0.24f, 0.18f), scuff);
                    albedo[y * w + x] = new Color(baseLeather.r, baseLeather.g, baseLeather.b, 1f);
                }
            }

            WritePng("BallLeather_Albedo.png", w, h, albedo, false, false, false, TextureWrapMode.Repeat, force);
            WriteNormalFromHeight("BallLeather_Normal.png", w, h, height, 1.9f, true, TextureWrapMode.Repeat, force);
        }

        private static void GenerateConcreteTextures(bool force)
        {
            const int w = 512, h = 512;
            float[] height = new float[w * h];
            Color[] albedo = new Color[w * h];

            for (int y = 0; y < h; y++)
            {
                float v = y / (float)h;
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w;
                    float blotch = TileFbm(u, v, 5f, 4, 401);
                    float aggregate = TileFbm(u, v, 28f, 4, 409);
                    float pits = Mathf.Clamp01((0.32f - TileFbm(u, v, 52f, 2, 419)) * 4f);

                    // Subtle architectural formwork panel joints
                    float jointX = Mathf.Min((u * 4f) % 1f, 1f - (u * 4f) % 1f);
                    float jointY = Mathf.Min((v * 2f) % 1f, 1f - (v * 2f) % 1f);
                    float seam = (jointX < 0.012f || jointY < 0.012f) ? 1f : 0f;

                    height[y * w + x] = aggregate * 0.6f - pits * 0.5f - seam * 0.7f;

                    float tone = 0.85f + blotch * 0.22f + aggregate * 0.12f - pits * 0.18f - seam * 0.25f;
                    albedo[y * w + x] = new Color(0.47f * tone, 0.485f * tone, 0.51f * tone, 1f);
                }
            }

            WritePng("Concrete_Albedo.png", w, h, albedo, false, false, false, TextureWrapMode.Repeat, force);
            WriteNormalFromHeight("Concrete_Normal.png", w, h, height, 1.4f, true, TextureWrapMode.Repeat, force);
        }

        private static void GenerateSteelTextures(bool force)
        {
            const int w = 512, h = 512;
            float[] height = new float[w * h];
            Color[] albedo = new Color[w * h];

            for (int y = 0; y < h; y++)
            {
                float v = y / (float)h;
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w;
                    float streak = TileFbm(u * 0.35f, v * 3f, 36f, 3, 503);
                    float smudge = TileFbm(u, v, 6f, 3, 509);
                    height[y * w + x] = streak * 0.5f + smudge * 0.2f;
                    float tone = 0.88f + streak * 0.16f + smudge * 0.08f;
                    albedo[y * w + x] = new Color(0.62f * tone, 0.65f * tone, 0.68f * tone, 1f);
                }
            }

            WritePng("BrushedSteel_Albedo.png", w, h, albedo, false, false, false, TextureWrapMode.Repeat, force);
            WriteNormalFromHeight("BrushedSteel_Normal.png", w, h, height, 0.9f, true, TextureWrapMode.Repeat, force);
        }

        private static void GenerateRoofCladdingTextures(bool force)
        {
            const int w = 512, h = 512;
            float[] height = new float[w * h];
            Color[] albedo = new Color[w * h];

            for (int y = 0; y < h; y++)
            {
                float v = y / (float)h;
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w;
                    // Corrugated architectural ribs + panel seam
                    float rib = Mathf.Clamp01(Mathf.Abs(Mathf.Sin(u * Mathf.PI * 16f)));
                    float panelGap = Mathf.Min((v * 4f) % 1f, 1f - (v * 4f) % 1f) < 0.015f ? 1f : 0f;
                    float grain = TileFbm(u, v, 16f, 2, 541);
                    height[y * w + x] = rib * 0.75f - panelGap * 0.6f + grain * 0.15f;

                    float shade = 0.84f + rib * 0.18f - panelGap * 0.25f;
                    albedo[y * w + x] = new Color(0.76f * shade, 0.79f * shade, 0.82f * shade, 1f);
                }
            }

            WritePng("RoofCladding_Albedo.png", w, h, albedo, false, false, false, TextureWrapMode.Repeat, force);
            WriteNormalFromHeight("RoofCladding_Normal.png", w, h, height, 2.0f, true, TextureWrapMode.Repeat, force);
        }

        private static void GenerateSkinDetailNormal(bool force)
        {
            const int w = 512, h = 512;
            float[] height = new float[w * h];

            for (int y = 0; y < h; y++)
            {
                float v = y / (float)h;
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w;
                    float pore = TileFbm(u, v, 48f, 3, 601);
                    float fineCrease = TileFbm(u * 1.4f, v * 0.8f, 20f, 3, 613);
                    height[y * w + x] = pore * 0.65f + fineCrease * 0.35f;
                }
            }

            WriteNormalFromHeight("SkinDetail_Normal.png", w, h, height, 0.65f, true, TextureWrapMode.Repeat, force);
        }

        private static void GenerateLeatherPadTextures(bool force)
        {
            const int w = 512, h = 512;
            float[] height = new float[w * h];
            Color[] albedo = new Color[w * h];

            for (int y = 0; y < h; y++)
            {
                float v = y / (float)h;
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w;
                    float pebble = TileFbm(u, v, 36f, 3, 701);
                    // Stitched edge seam along u=0.06 and u=0.94
                    float edgeDist = Mathf.Min(Mathf.Abs(u - 0.06f), Mathf.Abs(u - 0.94f));
                    float stitch = (edgeDist < 0.014f && ((v * 32f) % 1f < 0.55f)) ? 1f : 0f;
                    height[y * w + x] = pebble * 0.45f + stitch * 0.7f;

                    float shade = 0.92f + pebble * 0.10f + stitch * 0.08f;
                    albedo[y * w + x] = new Color(shade, shade * 0.98f, shade * 0.94f, 1f);
                }
            }

            WritePng("LeatherPad_Albedo.png", w, h, albedo, false, false, false, TextureWrapMode.Repeat, force);
            WriteNormalFromHeight("LeatherPad_Normal.png", w, h, height, 1.3f, true, TextureWrapMode.Repeat, force);
        }

        private static void GenerateHelmetNormal(bool force)
        {
            const int w = 512, h = 512;
            float[] height = new float[w * h];

            for (int y = 0; y < h; y++)
            {
                float v = y / (float)h;
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w;
                    // Subtle matte cloth/composite twill weave
                    float twill = Mathf.Sin((u * 48f + v * 48f) * Mathf.PI) * 0.5f + 0.5f;
                    float grain = TileFbm(u, v, 24f, 2, 751);
                    height[y * w + x] = twill * 0.55f + grain * 0.45f;
                }
            }

            WriteNormalFromHeight("HelmetShell_Normal.png", w, h, height, 0.85f, true, TextureWrapMode.Repeat, force);
        }

        private static void GenerateBoundaryRopeTextures(bool force)
        {
            const int w = 512, h = 128;
            float[] height = new float[w * h];
            Color[] albedo = new Color[w * h];

            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1);
                    // Braided cushion cover + subtle turf contact dirt at bottom
                    float braid = Mathf.Sin((u * 24f + v * 8f) * Mathf.PI) * 0.5f + 0.5f;
                    float block = (u * 4f) % 1f;
                    bool isAccent = block < 0.46f;
                    bool isTrim = block > 0.46f && block < 0.50f || block > 0.96f;
                    float grime = Mathf.Clamp01((0.28f - v) / 0.28f) * 0.35f;

                    height[y * w + x] = braid * 0.5f + TileFbm(u, v, 16f, 2, 809) * 0.3f;

                    Color navy = new Color(0.08f, 0.19f, 0.38f);
                    Color gold = new Color(0.86f, 0.65f, 0.14f);
                    Color cream = new Color(0.92f, 0.91f, 0.86f);
                    Color col = isTrim ? gold : (isAccent ? navy : cream);
                    col *= (0.90f + braid * 0.14f) * (1f - grime);
                    albedo[y * w + x] = new Color(col.r, col.g, col.b, 1f);
                }
            }

            WritePng("BoundaryRope_Albedo.png", w, h, albedo, false, false, false, TextureWrapMode.Repeat, force);
            WriteNormalFromHeight("BoundaryRope_Normal.png", w, h, height, 1.2f, true, TextureWrapMode.Repeat, force);
        }

        private static void GenerateWoodStumpTextures(bool force)
        {
            const int w = 512, h = 512;
            float[] height = new float[w * h];
            Color[] albedo = new Color[w * h];

            for (int y = 0; y < h; y++)
            {
                float v = y / (float)h;
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w;
                    float grain = Mathf.Sin((u * 32f + TileFbm(u, v, 4f, 3, 853) * 1.2f) * Mathf.PI) * 0.5f + 0.5f;
                    // Sponsor collar band near middle height of stump
                    bool band = v > 0.42f && v < 0.58f;
                    bool goldStripe = (v > 0.40f && v <= 0.42f) || (v >= 0.58f && v < 0.60f);

                    height[y * w + x] = grain * 0.5f;
                    Color wood = Color.Lerp(new Color(0.56f, 0.40f, 0.21f), new Color(0.69f, 0.53f, 0.30f), grain);
                    if (band) wood = new Color(0.08f, 0.20f, 0.30f);
                    else if (goldStripe) wood = new Color(0.76f, 0.56f, 0.12f);
                    albedo[y * w + x] = new Color(wood.r, wood.g, wood.b, 1f);
                }
            }

            WritePng("WoodStump_Albedo.png", w, h, albedo, false, false, false, TextureWrapMode.Repeat, force);
            WriteNormalFromHeight("WoodStump_Normal.png", w, h, height, 0.9f, true, TextureWrapMode.Repeat, force);
        }

        private static void GenerateSponsorAtlas(bool force)
        {
            // 4 crisp horizontal broadcast LED panels stacked vertically (or horizontal strip)
            const int w = 2048, h = 512;
            Color[] pixels = new Color[w * h];

            Color[] bgColors =
            {
                new Color(0.04f, 0.12f, 0.28f),
                new Color(0.38f, 0.05f, 0.08f),
                new Color(0.04f, 0.24f, 0.16f),
                new Color(0.08f, 0.09f, 0.13f)
            };
            Color[] accentColors =
            {
                new Color(0.95f, 0.72f, 0.12f),
                new Color(0.96f, 0.94f, 0.90f),
                new Color(0.24f, 0.86f, 0.56f),
                new Color(0.18f, 0.72f, 0.96f)
            };
            string[] words = { "MERIDIAN", "REDCLIFF", "PREMIER", "CRICKET" };

            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1);
                    float panelU = u * 4f;
                    int idx = Mathf.Clamp((int)panelU, 0, 3);
                    float lu = panelU - idx;

                    Color bg = bgColors[idx];
                    Color ac = accentColors[idx];

                    // Subtle diagonal speed stripes in background
                    float stripe = ((lu * 3f + v * 0.6f) % 1f) < 0.18f ? 0.12f : 0f;
                    Color col = Color.Lerp(bg, ac, stripe);

                    // Top & bottom LED trim borders
                    if (v < 0.08f || v > 0.92f)
                        col = ac;
                    // Panel divider seam
                    if (lu < 0.012f || lu > 0.988f)
                        col = new Color(0.02f, 0.02f, 0.03f);

                    // Crisp 5x7 pixel-font letters centered in each panel
                    if (v >= 0.24f && v <= 0.76f && lu >= 0.14f && lu <= 0.86f)
                    {
                        float tx = (lu - 0.14f) / 0.72f;
                        float ty = (v - 0.24f) / 0.52f;
                        if (SampleBitmapWord(words[idx], tx, ty))
                            col = new Color(0.97f, 0.97f, 0.98f);
                    }

                    // Emblem shield on left of panel
                    if (lu > 0.04f && lu < 0.11f && v > 0.26f && v < 0.74f)
                    {
                        float dx = (lu - 0.075f) / 0.035f;
                        float dy = (v - 0.50f) / 0.24f;
                        if (dx * dx + dy * dy < 0.75f)
                            col = ac;
                    }

                    pixels[y * w + x] = new Color(col.r, col.g, col.b, 1f);
                }
            }

            WritePng("SponsorAtlas_Albedo.png", w, h, pixels, false, false, true, TextureWrapMode.Repeat, force);
        }

        // ------------------------------------------------------------------ Bitmap 5x7 text helper

        private static bool SampleBitmapWord(string word, float u, float v)
        {
            if (string.IsNullOrEmpty(word)) return false;
            int len = word.Length;
            float charPos = u * len;
            int idx = Mathf.Clamp((int)charPos, 0, len - 1);
            float cu = charPos - idx;
            if (cu > 0.82f) return false; // letter spacing
            int gx = Mathf.Clamp(Mathf.FloorToInt((cu / 0.82f) * 5f), 0, 4);
            int gy = Mathf.Clamp(Mathf.FloorToInt((1f - v) * 7f), 0, 6);
            return GlyphPixel(word[idx], gx, gy);
        }

        private static bool GlyphPixel(char ch, int x, int y)
        {
            // Minimal 5x7 bitmap glyphs for crisp stadium LED banners
            string[] rows = ch switch
            {
                'M' => new[] { "10001", "11011", "10101", "10101", "10001", "10001", "10001" },
                'E' => new[] { "11111", "10000", "10000", "11110", "10000", "10000", "11111" },
                'R' => new[] { "11110", "10001", "10001", "11110", "10100", "10010", "10001" },
                'I' => new[] { "11111", "00100", "00100", "00100", "00100", "00100", "11111" },
                'D' => new[] { "11110", "10001", "10001", "10001", "10001", "10001", "11110" },
                'A' => new[] { "01110", "10001", "10001", "11111", "10001", "10001", "10001" },
                'N' => new[] { "10001", "11001", "10101", "10011", "10001", "10001", "10001" },
                'C' => new[] { "01111", "10000", "10000", "10000", "10000", "10000", "01111" },
                'L' => new[] { "10000", "10000", "10000", "10000", "10000", "10000", "11111" },
                'F' => new[] { "11111", "10000", "10000", "11110", "10000", "10000", "10000" },
                'P' => new[] { "11110", "10001", "10001", "11110", "10000", "10000", "10000" },
                'K' => new[] { "10001", "10010", "10100", "11000", "10100", "10010", "10001" },
                'T' => new[] { "11111", "00100", "00100", "00100", "00100", "00100", "00100" },
                _ => new[] { "00000", "00000", "00000", "00000", "00000", "00000", "00000" }
            };
            return rows[y][x] == '1';
        }

        // ------------------------------------------------------------------ Noise & File IO

        private static void WriteNormalFromHeight(string fileName, int w, int h, float[] height, float strength, bool tile, TextureWrapMode wrap, bool force)
        {
            string assetPath = TextureFolder + "/" + fileName;
            if (!force && File.Exists(assetPath))
                return;

            Color[] pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                int yD = tile ? (y + h - 1) % h : Mathf.Max(0, y - 1);
                int yU = tile ? (y + 1) % h : Mathf.Min(h - 1, y + 1);
                for (int x = 0; x < w; x++)
                {
                    int xL = tile ? (x + w - 1) % w : Mathf.Max(0, x - 1);
                    int xR = tile ? (x + 1) % w : Mathf.Min(w - 1, x + 1);
                    float dx = (height[y * w + xL] - height[y * w + xR]) * strength;
                    float dy = (height[yD * w + x] - height[yU * w + x]) * strength;
                    Vector3 n = new Vector3(dx, dy, 1f).normalized;
                    pixels[y * w + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }
            WritePng(fileName, w, h, pixels, true, true, false, wrap, force);
        }

        private static void WritePng(string fileName, int w, int h, Color[] pixels, bool isNormalOrLinear, bool isNormalMap, bool isPointLike, TextureWrapMode wrap, bool force)
        {
            string assetPath = TextureFolder + "/" + fileName;
            if (!force && File.Exists(assetPath))
            {
                ConfigureImporter(assetPath, isNormalOrLinear, isNormalMap, isPointLike, wrap);
                return;
            }

            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false, isNormalOrLinear);
            tex.SetPixels(pixels);
            tex.Apply(false, false);
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            ConfigureImporter(assetPath, isNormalOrLinear, isNormalMap, isPointLike, wrap);
        }

        private static void ConfigureImporter(string assetPath, bool linear, bool isNormal, bool crispFilter, TextureWrapMode wrap)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;

            bool dirty = false;
            TextureImporterType desiredType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.textureType != desiredType) { importer.textureType = desiredType; dirty = true; }
            bool desiredSrgb = !linear && !isNormal;
            if (importer.sRGBTexture != desiredSrgb) { importer.sRGBTexture = desiredSrgb; dirty = true; }
            if (importer.wrapMode != wrap) { importer.wrapMode = wrap; dirty = true; }
            FilterMode desiredFilter = crispFilter ? FilterMode.Bilinear : FilterMode.Trilinear;
            if (importer.filterMode != desiredFilter) { importer.filterMode = desiredFilter; dirty = true; }
            if (importer.anisoLevel != 8) { importer.anisoLevel = 8; dirty = true; }
            if (!importer.mipmapEnabled) { importer.mipmapEnabled = true; dirty = true; }
            if (!importer.streamingMipmaps) { importer.streamingMipmaps = true; dirty = true; }
            if (importer.textureCompression != TextureImporterCompression.CompressedHQ)
            {
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                dirty = true;
            }

            if (dirty) importer.SaveAndReimport();
        }

        private static float TileFbm(float u, float v, float freq, int octaves, int salt)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            int period = Mathf.Max(2, Mathf.RoundToInt(freq));
            for (int o = 0; o < octaves; o++)
            {
                sum += PeriodicNoise(u * period, v * period, period, salt + o * 131) * amp;
                norm += amp;
                amp *= 0.5f;
                period *= 2;
            }
            return sum / Mathf.Max(0.0001f, norm);
        }

        private static float PeriodicNoise(float x, float y, int period, int salt)
        {
            int ix = Mathf.FloorToInt(x);
            int iy = Mathf.FloorToInt(y);
            float tx = x - ix;
            float ty = y - iy;
            tx = tx * tx * tx * (tx * (tx * 6f - 15f) + 10f);
            ty = ty * ty * ty * (ty * (ty * 6f - 15f) + 10f);

            int x0 = ((ix % period) + period) % period;
            int x1 = (x0 + 1) % period;
            int y0 = ((iy % period) + period) % period;
            int y1 = (y0 + 1) % period;

            float n00 = Hash01(x0, y0, salt);
            float n10 = Hash01(x1, y0, salt);
            float n01 = Hash01(x0, y1, salt);
            float n11 = Hash01(x1, y1, salt);
            return Mathf.Lerp(Mathf.Lerp(n00, n10, tx), Mathf.Lerp(n01, n11, tx), ty);
        }

        private static float Fbm(float x, float y, int octaves, int salt)
        {
            float sum = 0f, amp = 0.5f, freq = 1f, norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                sum += LatticeNoise(x * freq, y * freq, salt + o * 137) * amp;
                norm += amp;
                amp *= 0.5f;
                freq *= 2.02f;
            }
            return sum / Mathf.Max(0.0001f, norm);
        }

        private static float LatticeNoise(float x, float y, int salt)
        {
            int ix = Mathf.FloorToInt(x);
            int iy = Mathf.FloorToInt(y);
            float tx = x - ix;
            float ty = y - iy;
            tx = tx * tx * tx * (tx * (tx * 6f - 15f) + 10f);
            ty = ty * ty * ty * (ty * (ty * 6f - 15f) + 10f);
            return Mathf.Lerp(
                Mathf.Lerp(Hash01(ix, iy, salt), Hash01(ix + 1, iy, salt), tx),
                Mathf.Lerp(Hash01(ix, iy + 1, salt), Hash01(ix + 1, iy + 1, salt), tx),
                ty);
        }

        private static float Hash01(int x, int y, int salt)
        {
            unchecked
            {
                uint n = (uint)(x * 374761393 + y * 668265263 + salt * 1442695041);
                n = (n ^ (n >> 13)) * 1274126177u;
                n ^= n >> 16;
                return (n & 0xffff) / 65535f;
            }
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string name = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            if (!string.IsNullOrEmpty(parent)) AssetDatabase.CreateFolder(parent, name);
        }
    }
}
