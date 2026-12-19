using System;
using System.Collections.Generic;
using System.IO;
using CricketArena.Core;
using CricketArena.EditorTools;
using CricketArena.Stadium;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>Improves the arena and retains a compatibility player proxy until Humanoid art is assigned.</summary>
public static class CricketArenaVisualUpgrade
{
    private const string Generated = "Assets/CricketArena/Generated/";
    private const string StadiumPath = "Assets/CricketArena/Scenes/Stadium.unity";
    private const string MatchPath = "Assets/CricketArena/Scenes/CricketPrototypeStadium.unity";
    private const string BallPath = "Assets/_Cricket/Prefabs/CricketBall.prefab";
    private const float StandRadius = 76f;
    private const float RowDepth = 1f;
    private const float RowRise = 0.6f;
    private const int Rows = 12;

    [MenuItem("Tools/Cricket Arena/Apply Realistic Graphics")]
    public static void ApplyToProject()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Cricket Arena", "Stop Play mode before applying the graphics upgrade.", "OK");
            return;
        }

        if (!File.Exists(StadiumPath) || !File.Exists(MatchPath))
        {
            EditorUtility.DisplayDialog("Cricket Arena", "Build the stadium and merged scene first.", "OK");
            return;
        }

        EditorSceneManager.SaveOpenScenes();
        PrepareGeneratedAssets();
        UpgradeBallPrefab();
        for (int i = 0; i < 4; i++)
            AssetDatabase.DeleteAsset(Generated + "CrowdFigures_" + i + ".asset");

        foreach (string path in new[] { StadiumPath, MatchPath })
        {
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            ApplyToScene(scene);
            EditorSceneManager.SaveScene(scene, path);
        }

        EditorSceneManager.OpenScene(MatchPath, OpenSceneMode.Single);
        EditorUtility.DisplayDialog("Cricket Arena",
            "Realistic turf and pitch surfaces, stadium roof and crowd detail, cricket player models, ball seam, sky, and lighting have been applied.", "OK");
    }

    public static void PrepareGeneratedAssets()
    {
        CricketCharacterCatalogBuilder.EnsureCatalogAssets();
        BuildSurfaceAssets();
        ApplyMaterials();
        AssetDatabase.SaveAssets();
    }

    /// <summary>Called by the stadium generator so future rebuilds keep the visual upgrade.</summary>
    public static void ApplyToScene(Scene scene)
    {
        GameObject stadiumObject = null;
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == "Stadium") { stadiumObject = root; break; }
        if (stadiumObject == null) return;

        ApplyEnvironment(scene);
        ApplyMaterials();
        WireSurfacePhysics();
        UpgradeCrowd(stadiumObject.transform);
        BuildStadiumArchitecture(stadiumObject.transform);
        EnsureLightProbes(stadiumObject.transform);
        BuildPlayerModels(scene);
    }

    /// <summary>
    /// Adds a reflection probe over the pitch and a light-probe grid across the infield so
    /// dynamic SkinnedMeshRenderer characters, helmet shells and grilles pick up the sky,
    /// turf bounce and floodlights instead of reflecting an empty black ambient volume.
    /// </summary>
    private static void EnsureLightProbes(Transform stadium)
    {
        Transform existing = stadium.Find("Light Probes");
        if (existing == null)
        {
            Transform probes = new GameObject("Light Probes").transform;
            probes.SetParent(stadium, false);

            ReflectionProbe reflection = probes.gameObject.AddComponent<ReflectionProbe>();
            reflection.intensity = 1f;
            reflection.size = new Vector3(230f, 60f, 230f);
            reflection.center = new Vector3(0f, 20f, 0f);
            reflection.mode = ReflectionProbeMode.Realtime;
            reflection.refreshMode = ReflectionProbeRefreshMode.EveryFrame;
            reflection.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;

            var group = probes.gameObject.AddComponent<LightProbeGroup>();
            var positions = new List<Vector3>();
            for (int x = -4; x <= 4; x++)
                for (int z = -5; z <= 5; z++)
                {
                    positions.Add(new Vector3(x * 7f, 0.5f, z * 7f));
                    positions.Add(new Vector3(x * 7f, 3.5f, z * 7f));
                }
            group.probePositions = positions.ToArray();
        }
    }

    /// <summary>Assigns the surface physics materials (pitch bounce / outfield grass) to every scene collider.</summary>
    private static void WireSurfacePhysics()
    {
        PhysicsMaterial pitch = LoadPhysicsMaterial("710f1bbfaf7f98b4189f653e1ac38819");
        PhysicsMaterial grass = LoadPhysicsMaterial("a3c8d9e2f4b174508c2e6b7d93f0a511");

        GameObject pitchObject = GameObject.Find("Pitch");
        if (pitchObject != null)
        {
            foreach (Collider collider in pitchObject.GetComponentsInChildren<Collider>())
                collider.sharedMaterial = pitch;
        }

        GameObject ground = GameObject.Find("GroundCollider");
        if (ground != null)
        {
            foreach (Collider collider in ground.GetComponents<Collider>())
                collider.sharedMaterial = grass;
        }

        Debug.Log($"Cricket Arena: surface physics wired (pitch={(pitch != null)}, grass={(grass != null)}).");
    }

    private static PhysicsMaterial LoadPhysicsMaterial(string guid)
    {
        string path = AssetDatabase.GUIDToAssetPath(guid);
        return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
    }

    private static void BuildSurfaceAssets()
    {
        // Mowed stripes run across the tile (alternating with the pitch length) and use a
        // smooth cosine transition, not a hard 1-pixel step, so mips stay clean at distance.
        Texture2D grass = EnsureTexture("Grass_Detail.asset", 1024, 1024, false, (x, y) =>
        {
            float u = x / 1023f, v = y / 1023f;
            // Two stripe scales: broad mower bands plus a fainter cross-cut.
            float stripePhase = v * Mathf.PI * 4f;
            float stripe = 0.965f + 0.055f * Mathf.SmoothStep(-1f, 1f, Mathf.Cos(stripePhase));
            float crossPhase = u * Mathf.PI * 10f;
            float cross = 0.99f + 0.018f * Mathf.SmoothStep(-1f, 1f, Mathf.Cos(crossPhase));

            // Warm-emerald variation: low-frequency patchiness so the turf reads as a
            // living meadow instead of a flat muddy olive.
            float patch = Fbm(u * 3f, v * 3f, 5, 41) * 0.5f + 0.5f;
            Vector3 patchTint = Vector3.Lerp(new Vector3(0.94f, 1.0f, 0.90f), new Vector3(1.02f, 1.0f, 0.86f), patch);

            // Fine blade clumps.
            float blades = Fbm(u * 34f, v * 34f, 4, 8) * 0.055f;
            float flecks = Fbm(u * 80f, v * 80f, 2, 97) * 0.02f;

            float tone = stripe * cross;
            float r = (0.235f + blades + flecks) * patchTint.x * tone;
            float g = (0.415f + blades * 1.15f + flecks) * patchTint.y * tone;
            float b = (0.175f + blades * 0.72f + flecks * 0.8f) * patchTint.z * tone;
            return new Color(r, g, b, 1f);
        });
        EnsureTexture("Grass_Detail_Normal.asset", 1024, 1024, true, (x, y) =>
        {
            // Height field from smooth fBM, then central differences: mip-friendly and
            // shimmer-free, unlike per-pixel white noise.
            const float strength = 0.55f;
            float hL = GrassHeight(x - 1, y), hR = GrassHeight(x + 1, y);
            float hD = GrassHeight(x, y - 1), hU = GrassHeight(x, y + 1);
            return PackNormal((hL - hR) * strength, (hD - hU) * strength);
        });
        Texture2D pitch = EnsureTexture("Pitch_Worn.asset", 512, 1024, false, (x, y) =>
        {
            float u = x / 511f;
            float v = y / 1023f;
            float centreWear = Mathf.Exp(-Mathf.Pow((u - 0.5f) / 0.20f, 2f));
            float creaseWear = Mathf.Max(Mathf.Exp(-Mathf.Pow((v - 0.14f) / 0.035f, 2f)),
                Mathf.Exp(-Mathf.Pow((v - 0.86f) / 0.035f, 2f)));
            float footmarks = Mathf.Exp(-Mathf.Pow((v - 0.33f) / 0.065f, 2f))
                + Mathf.Exp(-Mathf.Pow((v - 0.67f) / 0.065f, 2f));
            float n = Fbm(u * 22f, v * 22f, 4, 121) * 0.085f + Fbm(u * 60f, v * 60f, 3, 17) * 0.03f;

            // Worn zones polish to a paler, slightly greyer rolled-clay tone.
            float worn = Mathf.Clamp01(centreWear * creaseWear * 0.34f + centreWear * footmarks * 0.075f);

            // Sparse green grass stubble near the return creases (texture edges).
            float edge = Mathf.Max(1f - u * 2.6f, 1f - (1f - u) * 2.6f);
            float stubble = Mathf.Clamp01(edge - 0.55f) * 2.2f * Mathf.Clamp01(Fbm(u * 40f, v * 40f, 3, 55) + 0.5f);

            // Hairline dry-soil cracks.
            float crackField = Fbm(u * 9f, v * 9f, 5, 63);
            float crack = Mathf.Clamp01(1f - Mathf.Abs(crackField) * 14f) * (1f - worn * 0.6f);

            float baseR = 0.585f, baseG = 0.455f, baseB = 0.315f;
            float tone = 0.96f + n - worn * 0.10f;
            float r = Mathf.Lerp(baseR * tone, 0.30f, stubble * 0.65f);
            float g = Mathf.Lerp(baseG * tone, 0.42f, stubble * 0.65f);
            float b = Mathf.Lerp(baseB * tone, 0.24f, stubble * 0.65f);
            r *= 1f - crack * 0.22f; g *= 1f - crack * 0.24f; b *= 1f - crack * 0.24f;
            return new Color(r, g, b, 1f);
        });
        EnsureTexture("Pitch_Worn_Normal.asset", 512, 1024, true, (x, y) =>
        {
            const float strength = 0.40f;
            float hL = PitchHeight(x - 1, y), hR = PitchHeight(x + 1, y);
            float hD = PitchHeight(x, y - 1), hU = PitchHeight(x, y + 1);
            return PackNormal((hL - hR) * strength, (hD - hU) * strength);
        }, TextureWrapMode.Clamp);
        // Pitch_Worn itself needs Clamp too — the texture was created as Repeat before this
        // parameter existed, so patch it up explicitly for existing installs.
        if (pitch != null) pitch.wrapMode = TextureWrapMode.Clamp;
        EnsureTexture("Concrete_Grain.asset", 512, 512, false, (x, y) =>
        {
            float u = x / 511f, v = y / 511f;
            float grain = Fbm(u * 26f, v * 26f, 5, 71) * 0.055f;
            float blotch = Fbm(u * 5f, v * 5f, 4, 72) * 0.045f;
            float tone = 0.97f + grain + blotch;
            return new Color(0.46f * tone, 0.48f * tone, 0.51f * tone, 1f);
        });
        EnsureTexture("Concrete_Grain_Normal.asset", 512, 512, true, (x, y) =>
        {
            const float strength = 0.35f;
            float hL = ConcreteHeight(x - 1, y), hR = ConcreteHeight(x + 1, y);
            float hD = ConcreteHeight(x, y - 1), hU = ConcreteHeight(x, y + 1);
            return PackNormal((hL - hR) * strength, (hD - hU) * strength);
        });
        EnsureTexture("Boards_Sponsor.asset", 1024, 128, false, (x, y) =>
        {
            // Repeating sponsor banner: panelled advertising boards with alternating sponsor
            // blocks separated by darker seams. Tiles circumferentially via CylinderWall UVs.
            float u = x / 1023f, v = y / 127f;
            const int panels = 4;   // sponsor blocks per texture tile
            float panelU = u * panels;
            int panelIndex = Mathf.Min((int)panelU, panels - 1);
            float within = panelU - panelIndex;

            // Panel seams.
            float seam = Mathf.Min(within, 1f - within);
            float seamDark = seam < 0.012f ? 0.55f : 1f;

            // Alternate sponsor palette per panel: deep navy / white text band / accent.
            Color[] panelBase =
            {
                new Color(0.06f, 0.13f, 0.34f), new Color(0.55f, 0.08f, 0.10f),
                new Color(0.04f, 0.30f, 0.16f), new Color(0.85f, 0.66f, 0.05f)
            };
            Color base_ = panelBase[panelIndex];

            // Fake sponsor wordmark: horizontal bars mimicking text on a lighter band.
            float band = v > 0.32f && v < 0.68f ? 1f : 0f;
            float textBar = band * (Mathf.Sin(within * Mathf.PI * 14f + panelIndex * 3.1f) * 0.5f + 0.5f);
            textBar = textBar > 0.55f ? 1f : 0f;
            Color bandColor = new Color(0.93f, 0.93f, 0.94f);
            Color result = Color.Lerp(base_, bandColor, textBar * 0.85f);

            // Soft vertical shading so panels aren't flat.
            float shade = 1f - Mathf.Abs(v - 0.5f) * 0.16f;
            result *= shade * seamDark;
            return result;
        });
        EnsureTexture("BoundaryRope_Stripe.asset", 256, 64, false, (x, y) =>
        {
            // Padded boundary rope: white foam tube with a repeating red sponge-rubber stripe
            // and slight grime near the base (v = 0) where it meets the turf.
            float u = x / 255f, v = y / 63f;
            float stripe = u * 8f % 1f < 0.45f ? 1f : 0f;
            float grime = Mathf.Clamp01(0.35f - v) / 0.35f * 0.5f;
            float speck = Fbm(u * 30f, v * 8f, 3, 209) * 0.04f;
            Color white = new Color(0.90f, 0.90f, 0.88f);
            Color red = new Color(0.62f, 0.10f, 0.12f);
            Color c = Color.Lerp(white, red, stripe);
            c *= (1f - grime) * (1f - speck);
            return new Color(c.r, c.g, c.b, 1f);
        });
    }

    private static float GrassHeight(int x, int y)
    {
        float u = x / 1023f, v = y / 1023f;
        // Same stripe phase as the albedo so shading tracks the mow bands.
        float stripe = Mathf.Cos(v * Mathf.PI * 4f) * 0.18f + Mathf.Cos(u * Mathf.PI * 10f) * 0.06f;
        return Fbm(u * 34f, v * 34f, 4, 8) * 0.6f + Fbm(u * 80f, v * 80f, 2, 97) * 0.2f + stripe;
    }

    private static float PitchHeight(int x, int y)
    {
        float u = x / 511f, v = y / 1023f;
        return Fbm(u * 22f, v * 22f, 4, 121) * 0.6f
            + Fbm(u * 60f, v * 60f, 3, 17) * 0.3f
            + Mathf.Clamp01(1f - Mathf.Abs(Fbm(u * 9f, v * 9f, 5, 63)) * 14f) * -0.5f;
    }

    private static float ConcreteHeight(int x, int y)
    {
        float u = x / 511f, v = y / 511f;
        return Fbm(u * 26f, v * 26f, 5, 71) * 0.7f + Fbm(u * 5f, v * 5f, 4, 72) * 0.5f;
    }

    /// <summary>Smooth multi-octave value noise (fBM). Coordinates are in texture units.</summary>
    private static float Fbm(float x, float y, int octaves, int salt)
    {
        float sum = 0f, amplitude = 0.5f, frequency = 1f, normaliser = 0f;
        for (int o = 0; o < octaves; o++)
        {
            sum += ValueNoise(x * frequency, y * frequency, salt + o * 131) * amplitude;
            normaliser += amplitude;
            amplitude *= 0.5f;
            frequency *= 2.03f;   // slight offset avoids axis-aligned patterns
        }
        return sum / Mathf.Max(0.0001f, normaliser);
    }

    /// <summary>Bilinear-interpolated value noise on a lattice, smooth (quintic) between cells.</summary>
    private static float ValueNoise(float x, float y, int salt)
    {
        float floorX = Mathf.Floor(x), floorY = Mathf.Floor(y);
        float tx = x - floorX, ty = y - floorY;
        tx = tx * tx * tx * (tx * (tx * 6f - 15f) + 10f);
        ty = ty * ty * ty * (ty * (ty * 6f - 15f) + 10f);
        int ix = (int)floorX, iy = (int)floorY;
        float n00 = Lattice(ix, iy, salt), n10 = Lattice(ix + 1, iy, salt);
        float n01 = Lattice(ix, iy + 1, salt), n11 = Lattice(ix + 1, iy + 1, salt);
        return Mathf.Lerp(Mathf.Lerp(n00, n10, tx), Mathf.Lerp(n01, n11, tx), ty) * 2f - 1f;
    }

    private static float Lattice(int x, int y, int salt)
    {
        unchecked
        {
            uint n = (uint)(x * 374761393 + y * 668265263 + salt * 1442695041);
            n = (n ^ (n >> 13)) * 1274126177u;
            n ^= n >> 16;
            return (n & 0xffff) / 65535f;
        }
    }

    private static void ApplyMaterials()
    {
        Texture2D grass = AssetDatabase.LoadAssetAtPath<Texture2D>(Generated + "Grass_Detail.asset");
        Texture2D grassNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(Generated + "Grass_Detail_Normal.asset");
        Texture2D pitch = AssetDatabase.LoadAssetAtPath<Texture2D>(Generated + "Pitch_Worn.asset");
        Texture2D pitchNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(Generated + "Pitch_Worn_Normal.asset");
        Texture2D concrete = AssetDatabase.LoadAssetAtPath<Texture2D>(Generated + "Concrete_Grain.asset");
        Texture2D concreteNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(Generated + "Concrete_Grain_Normal.asset");
        SetSurface("Grass.mat", grass, grassNormal, 0f, 0.08f, 0.25f);
        SetSurface("PitchClay.mat", pitch, pitchNormal, 0f, 0.11f, 0.30f);
        SetSurface("Concrete.mat", concrete, concreteNormal, 0f, 0.12f, 0.60f);
        SetSurface("ConcreteShade.mat", concrete, concreteNormal, 0f, 0.12f, 0.60f);
        SetSurface("Metal.mat", null, null, 0.62f, 0.38f, 0.78f);
        SetSurface("Wood.mat", null, null, 0f, 0.34f, 0.60f);
        SetSurface("Boards.mat", AssetDatabase.LoadAssetAtPath<Texture2D>(Generated + "Boards_Sponsor.asset"),
            null, 0f, 0.18f, 0.72f);
        SetSurface("BoundaryRope.mat", AssetDatabase.LoadAssetAtPath<Texture2D>(Generated + "BoundaryRope_Stripe.asset"),
            null, 0f, 0.20f, 0.38f);

        // Kill grazing-angle specular on turf: zero environment reflections keeps the
        // outfield matte from every camera angle (URP exposes this via _EnvReflections).
        Material grassMaterial = AssetDatabase.LoadAssetAtPath<Material>(Generated + "Grass.mat");
        if (grassMaterial != null && grassMaterial.HasProperty("_EnvReflections"))
            grassMaterial.SetFloat("_EnvReflections", 0f);
        if (grassMaterial != null && grassMaterial.HasProperty("_SpecularHighlights"))
        {
            // Half the sun specular response: turf blades scatter light, they do not glint.
            grassMaterial.SetFloat("_SpecularHighlights", 0f);
            grassMaterial.DisableKeyword("_SPECULARHIGHLIGHTS_ENABLED");
            grassMaterial.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        }
        Material pitchMaterial = AssetDatabase.LoadAssetAtPath<Material>(Generated + "PitchClay.mat");
        if (pitchMaterial != null && pitchMaterial.HasProperty("_EnvReflections"))
            pitchMaterial.SetFloat("_EnvReflections", 0.15f);

        Material[] crowd =
        {
            EnsureMaterial("CrowdBlue.mat", new Color(0.12f, 0.24f, 0.36f), 0.02f, 0.3f),
            EnsureMaterial("CrowdYellow.mat", new Color(0.55f, 0.38f, 0.12f), 0.02f, 0.3f),
            EnsureMaterial("CrowdRed.mat", new Color(0.43f, 0.15f, 0.15f), 0.02f, 0.3f),
            EnsureMaterial("CrowdWhite.mat", new Color(0.58f, 0.55f, 0.48f), 0f, 0.32f),
            EnsureMaterial("CrowdGreen.mat", new Color(0.16f, 0.32f, 0.20f), 0.02f, 0.3f),
            EnsureMaterial("CrowdOrange.mat", new Color(0.52f, 0.30f, 0.09f), 0.02f, 0.3f),
            EnsureMaterial("CrowdPurple.mat", new Color(0.28f, 0.16f, 0.36f), 0.02f, 0.3f),
            EnsureMaterial("CrowdTeal.mat", new Color(0.09f, 0.34f, 0.36f), 0.02f, 0.3f)
        };
        foreach (Material material in crowd) SetPbr(material, material.color, 0.02f, 0.30f);

        // Cricket kit PBR profiles: matte cotton, matte PU leather, painted shell.
        EnsureMaterial("PlayerWhites.mat", new Color(0.83f, 0.82f, 0.75f), 0f, 0.14f);
        EnsureMaterial("PlayerTrim.mat", new Color(0.09f, 0.20f, 0.23f), 0f, 0.18f);
        EnsureMaterial("PlayerPads.mat", new Color(0.72f, 0.69f, 0.61f), 0f, 0.26f);
        EnsureMaterial("PlayerSkin.mat", new Color(0.48f, 0.29f, 0.19f), 0f, 0.29f);
        EnsureMaterial("PlayerHelmet.mat", new Color(0.035f, 0.065f, 0.075f), 0.08f, 0.45f);
        EnsureMaterial("PlayerDetail.mat", new Color(0.69f, 0.72f, 0.67f), 0f, 0.22f);
        EnsureMaterial("PlayerAccent.mat", new Color(0.16f, 0.30f, 0.30f), 0f, 0.16f);
        EnsureMaterial("BatWillow.mat", new Color(0.60f, 0.40f, 0.20f), 0f, 0.22f);
        EnsureMaterial("BatGrip.mat", new Color(0.12f, 0.20f, 0.19f), 0f, 0.18f);
        EnsureMaterial("SeamRed.mat", new Color(0.48f, 0.035f, 0.045f), 0f, 0.12f);
        EnsureMaterial("RoofMetal.mat", new Color(0.28f, 0.34f, 0.37f), 0.72f, 0.42f);
        EnsureMaterial("RoofTruss.mat", new Color(0.20f, 0.25f, 0.27f), 0.72f, 0.36f);
        EnsureMaterial("SightscreenMat.mat", new Color(0.91f, 0.91f, 0.88f), 0f, 0.30f);
        AssetDatabase.SaveAssets();
    }

    private static void SetSurface(string name, Texture2D texture, Texture2D normal, float metallic, float smoothness, float bump)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(Generated + name);
        if (material == null) return;
        if (texture != null)
        {
            material.mainTexture = texture;
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
        }
        if (normal != null)
        {
            if (material.HasProperty("_BumpMap")) material.SetTexture("_BumpMap", normal);
            if (material.HasProperty("_NormalMap")) material.SetTexture("_NormalMap", normal);
            if (material.HasProperty("_BumpScale")) material.SetFloat("_BumpScale", bump);
            material.EnableKeyword("_NORMALMAP");
        }
        SetPbr(material, material.color, metallic, smoothness);
        EditorUtility.SetDirty(material);
    }

    private static void SetPbr(Material material, Color color, float metallic, float smoothness)
    {
        material.color = color;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
        if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
        material.enableInstancing = true;
        EditorUtility.SetDirty(material);
    }

    private static Material EnsureMaterial(string filename, Color color, float metallic, float smoothness)
    {
        string path = Generated + filename;
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Shader shader = StadiumMaterials.FindLitShader();
            if (shader == null) shader = Shader.Find("Standard");
            material = new Material(shader) { name = Path.GetFileNameWithoutExtension(filename) };
            AssetDatabase.CreateAsset(material, path);
        }
        SetPbr(material, color, metallic, smoothness);
        return material;
    }

    private static Texture2D EnsureTexture(string filename, int width, int height, bool linear, Func<int, int, Color> pixel,
        TextureWrapMode wrap = TextureWrapMode.Repeat)
    {
        string path = Generated + filename;
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture == null)
        {
            texture = new Texture2D(width, height, TextureFormat.RGBA32, true, linear)
            {
                name = Path.GetFileNameWithoutExtension(filename),
                wrapMode = wrap,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8
            };
            AssetDatabase.CreateAsset(texture, path);
        }
        var pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++) pixels[y * width + x] = pixel(x, y);
        texture.SetPixels(pixels);
        texture.Apply(true, false);
        EditorUtility.SetDirty(texture);
        return texture;
    }

    private static float Noise(int x, int y, int salt)
    {
        unchecked
        {
            uint n = (uint)(x * 374761393 + y * 668265263 + salt * 1442695041);
            n = (n ^ (n >> 13)) * 1274126177u;
            n ^= n >> 16;
            return (n & 0xffff) / 65535f - 0.5f;
        }
    }

    private static Color PackNormal(float x, float y)
    {
        Vector3 normal = new Vector3(x, y, 1f).normalized;
        return new Color(normal.x * 0.5f + 0.5f, normal.y * 0.5f + 0.5f, normal.z * 0.5f + 0.5f, 1f);
    }

    private static void ApplyEnvironment(Scene scene)
    {
        string skyPath = Generated + "CricketDaySky.mat";
        Material sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
        if (sky == null)
        {
            Shader skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                sky = new Material(skyShader) { name = "CricketDaySky" };
                AssetDatabase.CreateAsset(sky, skyPath);
            }
        }
        if (sky != null)
        {
            if (sky.HasProperty("_SunSize")) sky.SetFloat("_SunSize", 0.035f);
            if (sky.HasProperty("_SunSizeConvergence")) sky.SetFloat("_SunSizeConvergence", 6f);
            // Thinner atmosphere and azure tint: crisp blue dome instead of milky grey horizon.
            if (sky.HasProperty("_AtmosphereThickness")) sky.SetFloat("_AtmosphereThickness", 0.92f);
            if (sky.HasProperty("_SkyTint")) sky.SetColor("_SkyTint", new Color(0.62f, 0.76f, 0.93f));
            if (sky.HasProperty("_GroundColor")) sky.SetColor("_GroundColor", new Color(0.30f, 0.33f, 0.26f));
            if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", 1.05f);
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
        }

        RenderSettings.ambientMode = AmbientMode.Trilight;
        // Brighter sky bounce + warm turf/ground bounce keeps shadowed faces readable.
        RenderSettings.ambientSkyColor = new Color(0.50f, 0.65f, 0.85f);
        RenderSettings.ambientEquatorColor = new Color(0.36f, 0.43f, 0.30f);
        RenderSettings.ambientGroundColor = new Color(0.22f, 0.24f, 0.16f);
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.66f, 0.76f, 0.85f);
        // Fog starts well beyond the stands (76–105 m) and sightscreens (73.5 m) so those
        // stay crisp; only the far sky haze picks it up.
        RenderSettings.fogStartDistance = 150f;
        RenderSettings.fogEndDistance = 320f;

        GameObject cameraObject = GameObject.Find("Main Camera");
        if (cameraObject != null)
        {
            Camera camera = cameraObject.GetComponent<Camera>();
            if (camera != null)
            {
                camera.clearFlags = CameraClearFlags.Skybox;
                camera.backgroundColor = new Color(0.53f, 0.70f, 0.86f);
                camera.allowHDR = true;
                camera.allowMSAA = true;
                CricketMatchCamera cameraRig = cameraObject.GetComponent<CricketMatchCamera>();
                if (cameraRig == null) cameraRig = cameraObject.AddComponent<CricketMatchCamera>();
                Transform batter = GameObject.Find("Batter Placeholder")?.transform;
                Transform bowler = GameObject.Find("Bowler Placeholder")?.transform;
                Transform pitch = GameObject.Find("Pitch")?.transform;
                cameraRig.Configure(batter, bowler, pitch);
                EditorUtility.SetDirty(cameraRig);
                EditorUtility.SetDirty(camera.transform);

                UniversalAdditionalCameraData cameraData = cameraObject.GetComponent<UniversalAdditionalCameraData>();
                if (cameraData == null) cameraData = cameraObject.AddComponent<UniversalAdditionalCameraData>();
                cameraData.renderPostProcessing = true;
                cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                cameraData.antialiasingQuality = AntialiasingQuality.High;
                cameraData.volumeLayerMask = ~0;
                cameraData.volumeTrigger = camera.transform;
            }
        }

        var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
        foreach (Light light in lights)
        {
            if (light.type == LightType.Directional && light.gameObject.name == "Sun")
            {
                RenderSettings.sun = light;
                // Natural outdoor daylight for ACES tonemapping: warm, strong, angled so
                // players and stumps get crisp modelling without crushed shadowed faces.
                light.color = new Color(1f, 0.96f, 0.88f);
                light.intensity = 2.6f;
                light.shadows = LightShadows.Soft;
                light.shadowStrength = 0.78f;
                if (light.transform.eulerAngles.y < 0.5f && Mathf.Abs(light.transform.eulerAngles.x - 50f) < 0.5f)
                    light.transform.rotation = Quaternion.Euler(42f, -28f, 0f);
            }
        }
        ApplyPostProcessing();
        AssetDatabase.SaveAssets();
    }

    private static void ApplyPostProcessing()
    {
        const string profilePath = "Assets/Settings/CricketMatchVolume.asset";
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
        if (profile != null && profile.components.Exists(component => component == null))
        {
            foreach (GameObject root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                Volume oldVolume = root.GetComponent<Volume>();
                if (oldVolume != null) oldVolume.sharedProfile = null;
            }
            AssetDatabase.DeleteAsset(profilePath);
            profile = null;
        }
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "CricketMatchVolume";
            AssetDatabase.CreateAsset(profile, profilePath);
        }

        Tonemapping tone = GetOrAdd<Tonemapping>(profile);
        tone.mode.value = TonemappingMode.ACES;
        tone.mode.overrideState = true;

        ColorAdjustments color = GetOrAdd<ColorAdjustments>(profile);
        color.postExposure.value = 0f;
        color.postExposure.overrideState = true;
        color.contrast.value = 7f;
        color.contrast.overrideState = true;
        // Broadcast-sports look: rich natural greens and crisp reds. The old -6 dulled
        // every kit and the field into grey.
        color.saturation.value = 10f;
        color.saturation.overrideState = true;

        Bloom bloom = GetOrAdd<Bloom>(profile);
        // High threshold: white kits and pitch paint must never glow in daylight; only
        // sun glints and (at night) floodlight bulbs bloom.
        bloom.threshold.value = 1.25f;
        bloom.threshold.overrideState = true;
        bloom.intensity.value = 0.15f;
        bloom.intensity.overrideState = true;
        bloom.scatter.value = 0.60f;
        bloom.scatter.overrideState = true;

        Vignette vignette = GetOrAdd<Vignette>(profile);
        vignette.intensity.value = 0.08f;
        vignette.intensity.overrideState = true;
        vignette.smoothness.value = 0.50f;
        vignette.smoothness.overrideState = true;

        FilmGrain grain = GetOrAdd<FilmGrain>(profile);
        // Fine grass and face detail stay sharp.
        grain.intensity.value = 0.015f;
        grain.intensity.overrideState = true;

        GameObject volumeObject = GameObject.Find("Cricket Cinematic Post Process");
        if (volumeObject == null) volumeObject = new GameObject("Cricket Cinematic Post Process");
        Volume volume = volumeObject.GetComponent<Volume>();
        if (volume == null) volume = volumeObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 1f;
        volume.weight = 1f;
        volume.sharedProfile = profile;
        EditorUtility.SetDirty(profile);
        EditorUtility.SetDirty(volumeObject);
        AssetDatabase.SaveAssets();
    }

    private static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
    {
        if (!profile.TryGet<T>(out T component))
        {
            component = profile.Add<T>(true);
            if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(component)))
                AssetDatabase.AddObjectToAsset(component, profile);
        }
        component.active = true;
        EditorUtility.SetDirty(component);
        return component;
    }

    private static void UpgradeCrowd(Transform stadium)
    {
        Transform parent = stadium.Find("Crowd");
        if (parent == null) return;
        var placements = new List<Matrix4x4>[4];
        for (int i = 0; i < placements.Length; i++) placements[i] = new List<Matrix4x4>();
        var random = new System.Random(3);
        for (int row = 0; row < Rows; row++)
        {
            float radius = StandRadius + (row + 0.6f) * RowDepth;
            float height = 2f + row * RowRise + 0.4f;
            int seats = Mathf.FloorToInt(2f * Mathf.PI * radius);
            for (int seat = 0; seat < seats; seat++)
            {
                if (random.NextDouble() > 0.65) continue;
                float degrees = seat * 360f / seats;
                Quaternion rotation = Quaternion.Euler(0f, degrees, 0f);
                Vector3 position = rotation * new Vector3(0f, 0f, radius) + Vector3.up * height;
                int color = random.Next(placements.Length);
                placements[color].Add(Matrix4x4.TRS(position, rotation, new Vector3(0.45f, 0.8f, 0.3f)));
            }
        }

        for (int i = 0; i < placements.Length; i++)
        {
            Transform crowdRoot = parent.Find("Crowd_" + i);
            if (crowdRoot == null) continue;
            string path = Generated + "CrowdFigures_" + i + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = StadiumMeshes.CrowdFigures(placements[i]);
                AssetDatabase.CreateAsset(mesh, path);
            }
            crowdRoot.GetComponent<MeshFilter>().sharedMesh = mesh;
            Renderer renderer = crowdRoot.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Generated + "Crowd" + new[] { "Blue", "Yellow", "Red", "White" }[i] + ".mat");
        }
    }

    private static void BuildStadiumArchitecture(Transform stadium)
    {
        Transform old = stadium.Find("Realistic Architecture");
        if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
        Transform architecture = new GameObject("Realistic Architecture").transform;
        architecture.SetParent(stadium, false);
        Material roof = AssetDatabase.LoadAssetAtPath<Material>(Generated + "RoofMetal.mat");
        Material concrete = AssetDatabase.LoadAssetAtPath<Material>(Generated + "Concrete.mat");

        Mesh roofMesh = EnsureMesh(Generated + "StadiumRoof.asset", () => StadiumMeshes.Revolve(new[]
        {
            new Vector2(87.8f, 18f), new Vector2(105f, 22.5f),
            new Vector2(105.5f, 23.2f), new Vector2(87.3f, 18.7f),
            new Vector2(87.8f, 18f)
        }, 192, 14f));
        AddMeshObject(architecture, "Covered Stand Roof", roofMesh, roof);

        var beams = new List<Matrix4x4>();
        var aisles = new List<Matrix4x4>();
        for (int i = 0; i < 24; i++)
        {
            float angle = i * 15f;
            Quaternion around = Quaternion.Euler(0f, angle, 0f);
            Vector3 lower = around * new Vector3(0f, 10.4f, 88f);
            Vector3 upper = around * new Vector3(0f, 21.8f, 103f);
            beams.Add(Beam(lower, upper, 0.46f, 0.62f));

            float aisleRadius = StandRadius + 0.6f;
            for (int row = 0; row < Rows; row++)
            {
                float r = aisleRadius + row * RowDepth;
                float y = 2f + row * RowRise + 0.09f;
                Vector3 p = around * new Vector3(0f, y, r);
                aisles.Add(Matrix4x4.TRS(p, around, new Vector3(1.25f, 0.16f, 0.96f)));
            }
        }
        AddCombinedBoxes(architecture, "Roof Support Trusses", beams,
            EnsureMaterial("RoofTruss.mat", new Color(0.20f, 0.25f, 0.27f), 0.72f, 0.36f));
        AddCombinedBoxes(architecture, "Concrete Spectator Aisles", aisles, concrete);

        var columns = new List<Matrix4x4>();
        for (int i = 0; i < 24; i++)
        {
            Quaternion around = Quaternion.Euler(0f, i * 15f, 0f);
            Vector3 foot = around * new Vector3(0f, 0.35f, 89.2f);
            Vector3 head = around * new Vector3(0f, 18.1f, 89.2f);
            columns.Add(Beam(foot, head, 0.30f, 0.30f));
        }
        AddCombinedBoxes(architecture, "Stand Columns", columns, roof);
    }

    private static Matrix4x4 Beam(Vector3 start, Vector3 end, float width, float depth)
    {
        Vector3 delta = end - start;
        return Matrix4x4.TRS((start + end) * 0.5f, Quaternion.LookRotation(delta.normalized),
            new Vector3(width, depth, delta.magnitude));
    }

    private static void AddCombinedBoxes(Transform parent, string name, List<Matrix4x4> transforms, Material material)
    {
        string path = Generated + name.Replace(' ', '_') + ".asset";
        Mesh mesh = EnsureMesh(path, () => StadiumMeshes.Boxes(transforms));
        AddMeshObject(parent, name, mesh, material);
    }

    private static Mesh EnsureMesh(string path, Func<Mesh> create)
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh != null) return mesh;
        mesh = create();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    private static void AddMeshObject(Transform parent, string name, Mesh mesh, Material material)
    {
        var holder = new GameObject(name);
        holder.transform.SetParent(parent, false);
        holder.AddComponent<MeshFilter>().sharedMesh = mesh;
        holder.AddComponent<MeshRenderer>().sharedMaterial = material;
    }

    private static void BuildPlayerModels(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == "Batter Placeholder") BuildPlayer(root, true);
            else if (root.name == "Bowler Placeholder") BuildPlayer(root, false);
        }
    }

    public static void ApplyCharacterModels(Scene scene)
    {
        BuildPlayerModels(scene);
    }

    private static void BuildPlayer(GameObject player, bool batter)
    {
        if (batter)
        {
            if (Mathf.Abs(player.transform.position.x) < 0.05f)
            {
                Vector3 pos = player.transform.position;
                pos.x = 0.25f;
                player.transform.position = pos;
            }

            CapsuleCollider capsule = player.GetComponent<CapsuleCollider>();
            if (capsule != null && capsule.radius > 0.35f)
            {
                capsule.radius = 0.28f;
            }
        }

        CricketProceduralPlayer animator = player.GetComponent<CricketProceduralPlayer>();
        if (animator == null) animator = player.AddComponent<CricketProceduralPlayer>();
        animator.Configure(batter);
        foreach (Renderer renderer in player.GetComponents<Renderer>()) renderer.enabled = false;
        Transform visual = player.transform.Find("Cricket Player Model");
        Transform oldBat = player.transform.Find("Bat Placeholder");
        if (oldBat == null && visual != null)
            oldBat = visual.Find("Bat Grip Anchor/Bat Placeholder");

        // A previous import may have moved the gameplay bat into the imported rig socket.
        // Preserve that object while replacing the model instance so rebuilt prefab children
        // (helmet, gloves and pads) are refreshed in the active scene too.
        Transform importedModel = player.transform.Find("Imported Humanoid Model");
        if (oldBat == null && importedModel != null)
        {
            foreach (Transform descendant in importedModel.GetComponentsInChildren<Transform>(true))
            {
                if (descendant.name != "Bat Placeholder") continue;
                oldBat = descendant;
                break;
            }
        }
        if (oldBat != null && oldBat.parent != player.transform)
            oldBat.SetParent(player.transform, false);
        if (importedModel != null)
            UnityEngine.Object.DestroyImmediate(importedModel.gameObject);

        if (oldBat != null)
            oldBat.SetParent(player.transform, false);
        if (visual != null) UnityEngine.Object.DestroyImmediate(visual.gameObject);
        visual = new GameObject("Cricket Player Model").transform;
        visual.SetParent(player.transform, false);
        Vector3 scale = player.transform.localScale;
        visual.localScale = new Vector3(1f / Mathf.Max(0.01f, scale.x), 1f / Mathf.Max(0.01f, scale.y), 1f / Mathf.Max(0.01f, scale.z));
        visual.localRotation = Quaternion.Euler(0f, batter ? 180f : 0f, 0f);

        Material whites = AssetDatabase.LoadAssetAtPath<Material>(Generated + "PlayerWhites.mat");
        Material trim = AssetDatabase.LoadAssetAtPath<Material>(Generated + "PlayerTrim.mat");
        Material pads = AssetDatabase.LoadAssetAtPath<Material>(Generated + "PlayerPads.mat");
        Material skin = AssetDatabase.LoadAssetAtPath<Material>(Generated + "PlayerSkin.mat");
        Material helmet = AssetDatabase.LoadAssetAtPath<Material>(Generated + "PlayerHelmet.mat");
        Material detail = AssetDatabase.LoadAssetAtPath<Material>(Generated + "PlayerDetail.mat");
        Material accent = AssetDatabase.LoadAssetAtPath<Material>(Generated + "PlayerAccent.mat");

        AddPart(visual, "Shirt", PrimitiveType.Capsule, new Vector3(0f, 0.04f, 0f), new Vector3(0.48f, 0.62f, 0.30f), whites);
        // Tailored kit panels and collar break up the primitive torso silhouette.
        AddPart(visual, "Jersey Chest Panel", PrimitiveType.Cube, new Vector3(0f, 0.14f, 0.148f), new Vector3(0.28f, 0.35f, 0.018f), whites);
        AddPart(visual, "Jersey Collar Left", PrimitiveType.Capsule, new Vector3(-0.045f, 0.34f, 0.025f), new Vector3(0.035f, 0.055f, 0.035f), accent, new Vector3(0f, 0f, -35f));
        AddPart(visual, "Jersey Collar Right", PrimitiveType.Capsule, new Vector3(0.045f, 0.34f, 0.025f), new Vector3(0.035f, 0.055f, 0.035f), accent, new Vector3(0f, 0f, 35f));
        AddPart(visual, "Jersey Placket", PrimitiveType.Cube, new Vector3(0f, 0.22f, 0.165f), new Vector3(0.025f, 0.18f, 0.012f), accent);
        for (int button = 0; button < 3; button++)
            AddPart(visual, "Jersey Button " + button, PrimitiveType.Sphere,
                new Vector3(0f, 0.27f - button * 0.055f, 0.18f), Vector3.one * 0.018f, detail);
        AddPart(visual, "Waist Belt", PrimitiveType.Cylinder, new Vector3(0f, -0.34f, 0f), new Vector3(0.18f, 0.035f, 0.13f), detail);
        AddPart(visual, "Trousers", PrimitiveType.Capsule, new Vector3(0f, -0.43f, 0f), new Vector3(0.34f, 0.32f, 0.23f), trim);
        AddPart(visual, "Left Leg", PrimitiveType.Capsule, new Vector3(-0.13f, -0.67f, 0f), new Vector3(0.13f, 0.35f, 0.14f), trim);
        AddPart(visual, "Right Leg", PrimitiveType.Capsule, new Vector3(0.13f, -0.67f, 0f), new Vector3(0.13f, 0.35f, 0.14f), trim);
        AddPart(visual, "Left Shoe", PrimitiveType.Cube, new Vector3(-0.13f, -0.87f, 0.045f), new Vector3(0.19f, 0.09f, 0.30f), helmet);
        AddPart(visual, "Right Shoe", PrimitiveType.Cube, new Vector3(0.13f, -0.87f, 0.045f), new Vector3(0.19f, 0.09f, 0.30f), helmet);
        AddPart(visual, "Left Shoe Toe", PrimitiveType.Sphere, new Vector3(-0.13f, -0.855f, 0.16f), new Vector3(0.095f, 0.055f, 0.12f), detail);
        AddPart(visual, "Right Shoe Toe", PrimitiveType.Sphere, new Vector3(0.13f, -0.855f, 0.16f), new Vector3(0.095f, 0.055f, 0.12f), detail);
        AddPart(visual, "Neck", PrimitiveType.Cylinder, new Vector3(0f, 0.43f, 0f), new Vector3(0.11f, 0.12f, 0.11f), skin);
        AddPart(visual, "Face", PrimitiveType.Sphere, new Vector3(0f, 0.60f, 0f), new Vector3(0.20f, 0.23f, 0.19f), skin);
        AddPart(visual, "Left Sleeve", PrimitiveType.Capsule,
            new Vector3(batter ? -0.23f : -0.29f, 0.15f, 0f), new Vector3(0.12f, 0.27f, 0.13f), whites, new Vector3(0f, 0f, -18f));
        AddPart(visual, "Right Sleeve", PrimitiveType.Capsule,
            new Vector3(batter ? 0.23f : 0.29f, 0.15f, 0f), new Vector3(0.12f, 0.27f, 0.13f), whites, new Vector3(0f, 0f, 18f));
        AddPart(visual, "Left Forearm", PrimitiveType.Capsule,
            new Vector3(batter ? -0.13f : -0.35f, batter ? -0.02f : -0.08f, batter ? 0.10f : 0.02f),
            new Vector3(0.09f, 0.26f, 0.10f), whites, new Vector3(0f, 0f, -14f));
        AddPart(visual, "Right Forearm", PrimitiveType.Capsule,
            new Vector3(batter ? 0.13f : 0.35f, batter ? -0.02f : -0.08f, batter ? 0.10f : 0.02f),
            new Vector3(0.09f, 0.26f, 0.10f), whites, new Vector3(0f, 0f, 14f));
        AddPart(visual, "Glove Left", PrimitiveType.Sphere,
            batter ? new Vector3(0.07f, -0.18f, 0.15f) : new Vector3(-0.40f, -0.25f, 0.05f),
            new Vector3(0.12f, 0.12f, 0.12f), pads);
        AddPart(visual, "Glove Right", PrimitiveType.Sphere,
            batter ? new Vector3(0.17f, -0.18f, 0.15f) : new Vector3(0.40f, -0.25f, 0.05f),
            new Vector3(0.12f, 0.12f, 0.12f), pads);
        for (int finger = 0; finger < 3; finger++)
        {
            float spread = (finger - 1) * 0.055f;
            AddPart(visual, "Glove Finger L " + finger, PrimitiveType.Capsule,
                (batter ? new Vector3(0.07f + spread, -0.205f, 0.22f) : new Vector3(-0.43f + spread, -0.27f, 0.10f)),
                new Vector3(0.035f, 0.085f, 0.035f), pads, new Vector3(0f, 0f, -12f));
            AddPart(visual, "Glove Finger R " + finger, PrimitiveType.Capsule,
                (batter ? new Vector3(0.17f + spread, -0.205f, 0.22f) : new Vector3(0.37f + spread, -0.27f, 0.10f)),
                new Vector3(0.035f, 0.085f, 0.035f), pads, new Vector3(0f, 0f, 12f));
        }

        if (batter)
        {
            AddPart(visual, "Left Batting Pad", PrimitiveType.Capsule, new Vector3(-0.13f, -0.57f, 0.12f), new Vector3(0.16f, 0.37f, 0.11f), pads);
            AddPart(visual, "Right Batting Pad", PrimitiveType.Capsule, new Vector3(0.13f, -0.57f, 0.12f), new Vector3(0.16f, 0.37f, 0.11f), pads);
            for (int strap = 0; strap < 3; strap++)
            {
                float y = -0.40f - strap * 0.13f;
                AddPart(visual, "Pad Strap L " + strap, PrimitiveType.Cube,
                    new Vector3(-0.13f, y, 0.212f), new Vector3(0.20f, 0.025f, 0.014f), detail);
                AddPart(visual, "Pad Strap R " + strap, PrimitiveType.Cube,
                    new Vector3(0.13f, y, 0.212f), new Vector3(0.20f, 0.025f, 0.014f), detail);
            }
            AddPart(visual, "Helmet", PrimitiveType.Sphere, new Vector3(0f, 0.72f, 0f), new Vector3(0.25f, 0.18f, 0.24f), helmet);
            AddPart(visual, "Helmet Peak", PrimitiveType.Cube, new Vector3(0f, 0.64f, 0.13f), new Vector3(0.32f, 0.035f, 0.13f), helmet);
            // A compact metal face guard makes the helmet read as batting equipment.
            AddPart(visual, "Helmet Guard Crossbar", PrimitiveType.Cylinder,
                new Vector3(0f, 0.55f, 0.225f), new Vector3(0.012f, 0.16f, 0.012f), detail, new Vector3(0f, 0f, 90f));
            AddPart(visual, "Helmet Guard Left Upright", PrimitiveType.Cylinder,
                new Vector3(-0.12f, 0.56f, 0.22f), new Vector3(0.012f, 0.105f, 0.012f), detail, new Vector3(0f, 0f, -18f));
            AddPart(visual, "Helmet Guard Right Upright", PrimitiveType.Cylinder,
                new Vector3(0.12f, 0.56f, 0.22f), new Vector3(0.012f, 0.105f, 0.012f), detail, new Vector3(0f, 0f, 18f));
            Material grip = AssetDatabase.LoadAssetAtPath<Material>(Generated + "BatGrip.mat");
            Transform gripAnchor = new GameObject("Bat Grip Anchor").transform;
            gripAnchor.SetParent(visual, false);
            gripAnchor.localPosition = new Vector3(0.12f, -0.18f, 0.15f);
            if (oldBat != null)
            {
                foreach (Renderer renderer in oldBat.GetComponents<Renderer>()) renderer.enabled = false;
                Collider batCollider = oldBat.GetComponent<Collider>();
                if (batCollider != null) batCollider.enabled = false;
                oldBat.SetParent(gripAnchor, false);
                oldBat.localPosition = Vector3.zero;
                oldBat.localRotation = Quaternion.identity;
                oldBat.localScale = Vector3.one;
                Transform batVisual = oldBat.Find("Bat Graphics");
                if (batVisual != null) UnityEngine.Object.DestroyImmediate(batVisual.gameObject);
                batVisual = new GameObject("Bat Graphics").transform;
                batVisual.SetParent(oldBat, false);
                batVisual.localScale = Vector3.one;
                Material willow = AssetDatabase.LoadAssetAtPath<Material>(Generated + "BatWillow.mat");
                AddPart(batVisual, "Willow Blade", PrimitiveType.Cube, new Vector3(0f, -0.47f, 0f), new Vector3(0.19f, 0.88f, 0.055f), willow);
                AddPart(batVisual, "Handle", PrimitiveType.Cylinder, new Vector3(0f, 0.02f, 0f), new Vector3(0.035f, 0.22f, 0.035f), willow);
                AddPart(batVisual, "Grip", PrimitiveType.Cylinder, new Vector3(0f, 0.18f, 0f), new Vector3(0.041f, 0.12f, 0.041f), grip);
            }
        }

        // Keep the gameplay root and batting controller intact while allowing a team/player
        // profile to drive its appearance or supply a properly rigged Humanoid model prefab.
        CricketPlayerAppearance profile = CricketCharacterCatalogBuilder.GetProfile(
            batter ? CricketPlayerRole.OpeningBatsman : CricketPlayerRole.FastBowler);
        CricketPlayerAppearanceApplier appearance = player.GetComponent<CricketPlayerAppearanceApplier>();
        if (appearance == null) appearance = player.AddComponent<CricketPlayerAppearanceApplier>();
        appearance.ApplyAppearance(profile);
        animator.Configure(batter);
    }

    private static void AddPart(Transform parent, string name, PrimitiveType shape, Vector3 position,
        Vector3 scale, Material material, Vector3 euler = default)
    {
        GameObject part = GameObject.CreatePrimitive(shape);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localRotation = Quaternion.Euler(euler);
        part.transform.localScale = scale;
        part.GetComponent<Renderer>().sharedMaterial = material;
        UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
    }

    private static void UpgradeBallPrefab()
    {
        GameObject ball = PrefabUtility.LoadPrefabContents(BallPath);
        try
        {
            Transform old = ball.transform.Find("Stitched Seam");
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            Mesh seamMesh = EnsureMesh(Generated + "CricketBallSeam.asset", CreateBallSeam);
            Material seamMaterial = AssetDatabase.LoadAssetAtPath<Material>(Generated + "SeamRed.mat");
            var seam = new GameObject("Stitched Seam");
            seam.transform.SetParent(ball.transform, false);
            seam.AddComponent<MeshFilter>().sharedMesh = seamMesh;
            seam.AddComponent<MeshRenderer>().sharedMaterial = seamMaterial;
            PrefabUtility.SaveAsPrefabAsset(ball, BallPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(ball); }
    }

    private static Mesh CreateBallSeam()
    {
        const int segments = 96;
        const int sides = 5;
        const float radius = 0.512f;
        const float tube = 0.012f;
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        Quaternion tilt = Quaternion.Euler(32f, 0f, 22f);
        for (int i = 0; i <= segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            Vector3 centre = tilt * new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            Vector3 normal = centre.normalized;
            Vector3 tangent = (tilt * new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle))).normalized;
            Vector3 binormal = Vector3.Cross(normal, tangent).normalized;
            for (int s = 0; s < sides; s++)
            {
                float side = s * Mathf.PI * 2f / sides;
                vertices.Add(centre + (normal * Mathf.Cos(side) + binormal * Mathf.Sin(side)) * tube);
            }
        }
        for (int i = 0; i < segments; i++)
            for (int s = 0; s < sides; s++)
            {
                int a = i * sides + s;
                int b = i * sides + (s + 1) % sides;
                int c = (i + 1) * sides + (s + 1) % sides;
                int d = (i + 1) * sides + s;
                triangles.AddRange(new[] { a, b, c, a, c, d });
            }
        var mesh = new Mesh { name = "CricketBallStitchedSeam" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
