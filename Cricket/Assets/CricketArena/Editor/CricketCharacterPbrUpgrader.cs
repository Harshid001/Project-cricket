using System;
using System.Collections.Generic;
using System.IO;
using CricketArena.Visuals;
using CricketGame.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CricketArena.EditorTools
{
    /// <summary>
    /// Phase 4 Character PBR, Facial, Eye Iris & Pose Upgrader.
    /// Generates UV-exact Eye Iris/Sclera textures & jersey mesh-knit normals,
    /// builds custom skin/eye/cloth/hide URP 17.7 materials cleanly per prefab & scene instance,
    /// removes puffy forearm arm-guards and overlapping soccer gloves via Cricket/SlotHide,
    /// attaches CricketFacialController & CricketPlayerPoseUpgrader, and ensures scene
    /// match appearances are persistently serialized.
    /// </summary>
    public static class CricketCharacterPbrUpgrader
    {
        public const string PlayerMatFolder = "Assets/_Cricket/Prefabs/Players/Materials";
        public const string GeneratedTexFolder = "Assets/CricketArena/Generated/Textures";

        private static readonly string[] PrefabPaths =
        {
            "Assets/_Cricket/Prefabs/Players/Ayaan_Roy.prefab",
            "Assets/_Cricket/Prefabs/Players/Kofi_Mensah.prefab",
            "Assets/_Cricket/Prefabs/Players/Elias_Okoro.prefab"
        };

        private static readonly string[] FbxPaths =
        {
            "Assets/_Cricket/Art/Characters/Players/Ayaan_Roy.fbx",
            "Assets/_Cricket/Art/Characters/Players/Kofi_Mensah.fbx",
            "Assets/_Cricket/Art/Characters/Players/Elias_Okoro.fbx"
        };

        [MenuItem("Tools/Cricket Arena/Phase 4 - Upgrade Players, Skin, Eyes & Poses")]
        public static void UpgradeAllCharacters()
        {
            EnsureFolder(PlayerMatFolder);
            EnsureFolder(GeneratedTexFolder);
            CricketPbrTextureGenerator.GenerateAll(false);

            Texture2D eyeIrisTex = GenerateExactEyeIrisTexture();
            Texture2D fabricWeaveNorm = GenerateFabricWeaveNormal();
            Texture2D skinDetailNorm = CricketPbrTextureGenerator.Load("SkinDetail_Normal.png");
            Material hiddenSlotMat = EnsureHiddenSlotMaterial();

            // 1. Upgrade all player prefabs cleanly
            for (int i = 0; i < PrefabPaths.Length; i++)
            {
                string prefabPath = PrefabPaths[i];
                if (!File.Exists(prefabPath)) continue;

                string charName = Path.GetFileNameWithoutExtension(prefabPath);
                GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Cricket/Art/Characters/Players/{charName}.fbx");

                GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
                try
                {
                    RestoreCleanFbxSkeletonPose(root, fbxAsset);
                    UpgradeCharacterInstanceMaterials(root, charName, eyeIrisTex, skinDetailNorm, fabricWeaveNorm, hiddenSlotMat, isKeeper: charName.Contains("Elias"));
                    GetOrAddComponent<CricketFacialController>(root);
                    GetOrAddComponent<CricketPlayerPoseUpgrader>(root);
                    PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            // 2. Apply material overrides & pose/facial controllers to scene players & match controller
            foreach (string scenePath in new[]
            {
                "Assets/CricketArena/Scenes/CricketPrototypeStadium.unity",
                "Assets/CricketArena/Scenes/Stadium.unity"
            })
            {
                if (!File.Exists(scenePath)) continue;
                Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                UpgradeScenePlayers(scene, eyeIrisTex, skinDetailNorm, fabricWeaveNorm, hiddenSlotMat);
                EditorSceneManager.SaveScene(scene, scenePath);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[CricketCharacterPbrUpgrader] Phase 4 character materials, UV-exact eye irises, facial tracking & poses upgraded.");
        }

        private static void UpgradeScenePlayers(Scene scene, Texture2D eyeTex, Texture2D skinNorm, Texture2D clothNorm, Material hideMat)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (SkinnedMeshRenderer smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    string goName = smr.gameObject.name;
                    Transform topPlayer = smr.transform.root;
                    bool isBowler = topPlayer.name.IndexOf("Bowler", StringComparison.OrdinalIgnoreCase) >= 0;
                    string charName = goName.Contains("Kofi") || isBowler ? "Kofi_Mensah"
                                    : (goName.Contains("Elias") ? "Elias_Okoro" : "Ayaan_Roy");

                    GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Cricket/Art/Characters/Players/{charName}.fbx");
                    Transform playerRoot = root.transform;
                    if (smr.transform.parent != null)
                        RestoreCleanFbxSkeletonPose(smr.transform.parent.gameObject, fbxAsset);

                    UpgradeSkinnedRenderer(smr, charName, eyeTex, skinNorm, clothNorm, hideMat, isKeeper: charName == "Elias_Okoro");

                    // Attach pose & facial controllers on player root (Batter Placeholder / Bowler Placeholder)
                    if (topPlayer.name.Contains("Batter") || topPlayer.name.Contains("Bowler"))
                    {
                        GetOrAddComponent<CricketFacialController>(topPlayer.gameObject);
                        GetOrAddComponent<CricketPlayerPoseUpgrader>(topPlayer.gameObject);
                    }
                    _ = playerRoot;
                }
            }

            // Ensure nonStrikerAppearance is persistently serialized on CricketStadiumMatchController
            CricketStadiumMatchController mc = UnityEngine.Object.FindAnyObjectByType<CricketStadiumMatchController>();
            if (mc != null)
            {
                var so = new SerializedObject(mc);
                SerializedProperty nsProp = so.FindProperty("nonStrikerAppearance");
                if (nsProp != null && nsProp.objectReferenceValue == null)
                {
                    UnityEngine.Object nsApp = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Cricket/Config/Players/Tomas_Vale.asset")
                                            ?? AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Cricket/Config/Players/Ayaan_Roy.asset");
                    if (nsApp != null)
                    {
                        nsProp.objectReferenceValue = nsApp;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
                EditorUtility.SetDirty(mc);
            }
        }

        private static void UpgradeCharacterInstanceMaterials(
            GameObject root, string charName, Texture2D eyeTex, Texture2D skinNorm, Texture2D clothNorm, Material hideMat, bool isKeeper)
        {
            foreach (SkinnedMeshRenderer smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                UpgradeSkinnedRenderer(smr, charName, eyeTex, skinNorm, clothNorm, hideMat, isKeeper);
        }

        private static void UpgradeSkinnedRenderer(
            SkinnedMeshRenderer smr, string charName, Texture2D eyeTex, Texture2D skinNorm, Texture2D clothNorm, Material hideMat, bool isKeeper)
        {
            Mesh m = smr.sharedMesh;
            Material[] orig = smr.sharedMaterials;
            Material[] updated = new Material[orig.Length];

            // Resolve canonical submesh slot names from pristine source FBX so rebuilds remain 100% idempotent
            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Cricket/Art/Characters/Players/{charName}.fbx");
            SkinnedMeshRenderer fbxSmr = fbxAsset != null ? fbxAsset.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
            Material[] fbxMats = fbxSmr != null ? fbxSmr.sharedMaterials : Array.Empty<Material>();

            Shader skinShader = Shader.Find("Cricket/CharacterSkin") ?? Shader.Find("Universal Render Pipeline/Lit");
            Shader eyeShader = Shader.Find("Cricket/CharacterEye") ?? Shader.Find("Universal Render Pipeline/Lit");
            Shader clothShader = Shader.Find("Cricket/CharacterCloth") ?? Shader.Find("Universal Render Pipeline/Lit");
            Shader armSleeveShader = Shader.Find("Cricket/ArmSleeve") ?? clothShader;
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");

            Color defaultSkin = charName == "Kofi_Mensah" || charName == "Elias_Okoro"
                ? new Color(0.36f, 0.22f, 0.15f)
                : new Color(0.56f, 0.37f, 0.25f);
            Color teamShirt = charName == "Kofi_Mensah"
                ? new Color(0.50f, 0.15f, 0.19f)
                : new Color(0.08f, 0.38f, 0.41f);
            Color teamCollar = charName == "Kofi_Mensah"
                ? new Color(0.36f, 0.12f, 0.15f)
                : new Color(0.06f, 0.28f, 0.31f);
            Color teamTrousers = charName == "Kofi_Mensah"
                ? new Color(0.18f, 0.17f, 0.20f)
                : new Color(0.12f, 0.19f, 0.20f);

            for (int s = 0; s < orig.Length; s++)
            {
                Material src = orig[s];
                string fbxName = (s < fbxMats.Length && fbxMats[s] != null) ? fbxMats[s].name : null;
                string rawName = !string.IsNullOrEmpty(fbxName) ? fbxName : (src != null ? src.name : $"Sub_{s}");
                string cleanName = rawName.Replace(" (Instance)", string.Empty).Trim();
                string low = cleanName.ToLowerInvariant();

                // Cleanly hide overlapping soccer fingerless gloves via Cricket/SlotHide;
                // arm guards become sleek MPB-immune compression forearm sleeves via Cricket/ArmSleeve.
                if (low.Contains("sport gloves") || low.Contains("hiddenslot"))
                {
                    updated[s] = hideMat;
                    continue;
                }

                string matAssetName = $"{charName}_{SanitizeFileName(cleanName)}_{s}.mat";
                string matPath = $"{PlayerMatFolder}/{matAssetName}";
                Material mat = LoadOrCreateMat(matPath, litShader);

                if (low == "eyes")
                {
                    mat.shader = eyeShader;
                    SetTex(mat, "_BaseMap", eyeTex);
                    SetColor(mat, "_BaseColor", new Color(0.84f, 0.81f, 0.78f));
                    SetFloat(mat, "_Smoothness", 0.50f);
                }
                else if (low.Contains("skin details") || low == "skin")
                {
                    mat.shader = skinShader;
                    Color baseSkin = src != null && src.HasProperty("_BaseColor") && src.GetColor("_BaseColor").maxColorComponent > 0.05f && src.GetColor("_BaseColor") != Color.white
                        ? src.GetColor("_BaseColor")
                        : defaultSkin;
                    if (low.Contains("details"))
                        baseSkin *= 0.88f; // Subtle beard/facial detail contrast
                    SetColor(mat, "_BaseColor", baseSkin);
                    SetTex(mat, "_DetailNormalMap", skinNorm);
                    SetFloat(mat, "_DetailNormalScale", low.Contains("details") ? 0.45f : 0.72f);
                    SetFloat(mat, "_DetailTiling", 18.0f);
                    SetFloat(mat, "_Smoothness", 0.27f);
                    SetFloat(mat, "_SubsurfaceWrap", 0.34f);
                }
                else if (low.Contains("teeth"))
                {
                    mat.shader = litShader;
                    SetColor(mat, "_BaseColor", new Color(0.46f, 0.43f, 0.38f)); // Naturally shaded inside mouth shadow
                    SetFloat(mat, "_Smoothness", 0.26f);
                    SetFloat(mat, "_Metallic", 0f);
                }
                else if (low.Contains("mouth") || low.Contains("tongue"))
                {
                    mat.shader = litShader;
                    SetColor(mat, "_BaseColor", new Color(0.32f, 0.13f, 0.12f));
                    SetFloat(mat, "_Smoothness", 0.16f);
                }
                else if (low.Contains("arm guard"))
                {
                    mat.shader = armSleeveShader;
                    Color sleeveCol = charName == "Kofi_Mensah"
                        ? new Color(0.11f, 0.10f, 0.12f)
                        : (charName == "Elias_Okoro" ? new Color(0.06f, 0.12f, 0.22f) : new Color(0.05f, 0.17f, 0.19f));
                    SetColor(mat, "_SleeveColor", sleeveCol);
                    SetTex(mat, "_BumpMap", clothNorm);
                    SetFloat(mat, "_BumpScale", 0.42f);
                    SetFloat(mat, "_WeaveTiling", 24f);
                    SetFloat(mat, "_Smoothness", 0.08f);
                    SetFloat(mat, "_SkinInset", 0f);
                }
                else if (low.Contains("hair") || low.Contains("buzz") || low.Contains("eyebrow") || low.Contains("eyelash"))
                {
                    mat.shader = litShader;
                    SetColor(mat, "_BaseColor", new Color(0.08f, 0.06f, 0.05f));
                    SetFloat(mat, "_Smoothness", 0.22f);
                    SetFloat(mat, "_Metallic", 0f);
                }
                else if (low.Contains("collar") || low.Contains("cuff"))
                {
                    mat.shader = clothShader;
                    SetTex(mat, "_BaseMap", null);
                    SetColor(mat, "_BaseColor", teamCollar);
                    SetTex(mat, "_BumpMap", clothNorm);
                    SetFloat(mat, "_BumpScale", 0.65f);
                    SetFloat(mat, "_WeaveTiling", 28f);
                    SetFloat(mat, "_Smoothness", 0.10f);
                }
                else if (low.Contains("shirt") && !low.Contains("number"))
                {
                    mat.shader = clothShader;
                    if (src != null && src.HasProperty("_BaseMap") && src.GetTexture("_BaseMap") != null)
                        SetTex(mat, "_BaseMap", src.GetTexture("_BaseMap"));
                    SetColor(mat, "_BaseColor", src != null && src.HasProperty("_BaseColor") ? ClampShirtWhite(src.GetColor("_BaseColor"), teamShirt) : teamShirt);
                    SetTex(mat, "_BumpMap", clothNorm);
                    SetFloat(mat, "_BumpScale", 0.72f);
                    SetFloat(mat, "_WeaveTiling", 24f);
                    SetFloat(mat, "_Smoothness", 0.13f);
                }
                else if (low.Contains("trousers"))
                {
                    mat.shader = clothShader;
                    SetColor(mat, "_BaseColor", teamTrousers);
                    SetTex(mat, "_BumpMap", clothNorm);
                    SetFloat(mat, "_BumpScale", 0.58f);
                    SetFloat(mat, "_WeaveTiling", 20f);
                    SetFloat(mat, "_Smoothness", 0.11f);
                }
                else if (low.Contains("jersey number"))
                {
                    mat.shader = litShader;
                    Color numCol = low.Contains("outline") ? new Color(0.10f, 0.14f, 0.18f) : new Color(0.86f, 0.70f, 0.28f);
                    SetColor(mat, "_BaseColor", numCol);
                    SetFloat(mat, "_Smoothness", 0.18f);
                }
                else if (low.Contains("goalkeeper gloves"))
                {
                    mat.shader = litShader;
                    SetColor(mat, "_BaseColor", low.Contains("strap") ? new Color(0.08f, 0.34f, 0.38f) : new Color(0.86f, 0.85f, 0.82f));
                    SetTex(mat, "_BumpMap", CricketPbrTextureGenerator.Load("LeatherPad_Normal.png"));
                    SetFloat(mat, "_BumpScale", 0.9f);
                    SetFloat(mat, "_Smoothness", 0.28f);
                }
                else if (low.Contains("sneaker"))
                {
                    mat.shader = litShader;
                    if (low.Contains("midsole")) SetColor(mat, "_BaseColor", new Color(0.84f, 0.84f, 0.82f));
                    else if (low.Contains("outsole")) SetColor(mat, "_BaseColor", new Color(0.12f, 0.13f, 0.15f));
                    else if (low.Contains("laces")) SetColor(mat, "_BaseColor", new Color(0.88f, 0.72f, 0.28f));
                    else SetColor(mat, "_BaseColor", charName == "Kofi_Mensah" ? new Color(0.18f, 0.15f, 0.17f) : new Color(0.10f, 0.20f, 0.22f));
                    SetTex(mat, "_BumpMap", CricketPbrTextureGenerator.Load("LeatherPad_Normal.png"));
                    SetFloat(mat, "_Smoothness", low.Contains("outsole") ? 0.18f : 0.34f);
                }

                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);
                updated[s] = mat;
            }

            smr.sharedMaterials = updated;
            _ = m;
            _ = isKeeper;
        }

        // ------------------------------------------------------------------ UV-Exact Eye Iris Generator

        private static Texture2D GenerateExactEyeIrisTexture()
        {
            const string outPath = GeneratedTexFolder + "/EyeIris_Albedo.png";
            const int size = 512;

            // Locate exact iris centers in UV space by finding forward-facing vertices on Eyes submesh
            var uvCenters = new List<Vector2>();
            float uvIrisRadius = 0.095f;

            GameObject ayaanFbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPaths[0]);
            if (ayaanFbx != null)
            {
                // Instantiate temporary instance so BakedMesh places vertices cleanly in character Y-up, +Z-forward space
                GameObject tempInst = UnityEngine.Object.Instantiate(ayaanFbx);
                try
                {
                    SkinnedMeshRenderer smr = tempInst.GetComponentInChildren<SkinnedMeshRenderer>(true);
                    Mesh srcMesh = smr != null ? smr.sharedMesh : null;
                    Material[] mats = smr != null ? smr.sharedMaterials : Array.Empty<Material>();
                    if (srcMesh != null)
                    {
                        var baked = new Mesh();
                        smr.BakeMesh(baked);
                        Vector3[] verts = baked.vertices;
                        Vector2[] uvs = srcMesh.uv;
                        for (int i = 0; i < verts.Length; i++)
                            verts[i] = tempInst.transform.InverseTransformPoint(smr.transform.TransformPoint(verts[i]));

                        for (int sub = 0; sub < srcMesh.subMeshCount && sub < mats.Length; sub++)
                        {
                            if (mats[sub] == null || !mats[sub].name.Equals("Eyes", StringComparison.OrdinalIgnoreCase))
                                continue;

                            int[] tris = srcMesh.GetTriangles(sub);
                            var eyeVerts = new HashSet<int>(tris);
                            Vector3 leftCenter = Vector3.zero, rightCenter = Vector3.zero;
                            int leftN = 0, rightN = 0;
                            foreach (int vi in eyeVerts)
                            {
                                Vector3 p = verts[vi];
                                if (p.x < 0f) { leftCenter += p; leftN++; }
                                else { rightCenter += p; rightN++; }
                            }
                            if (leftN > 0) leftCenter /= leftN;
                            if (rightN > 0) rightCenter /= rightN;

                            Vector2 leftAvgUv = Vector2.zero, rightAvgUv = Vector2.zero;
                            int leftPoleN = 0, rightPoleN = 0;
                            foreach (int vi in eyeVerts)
                            {
                                Vector3 p = verts[vi];
                                Vector3 c = p.x < 0f ? leftCenter : rightCenter;
                                Vector3 d = (p - c).normalized;
                                if (d.z > 0.94f)
                                {
                                    if (p.x < 0f) { leftAvgUv += uvs[vi]; leftPoleN++; }
                                    else { rightAvgUv += uvs[vi]; rightPoleN++; }
                                }
                            }
                            Vector2 leftBestUv = leftPoleN > 0 ? leftAvgUv / leftPoleN : new Vector2(0.295f, 0.305f);
                            Vector2 rightBestUv = rightPoleN > 0 ? rightAvgUv / rightPoleN : new Vector2(0.705f, 0.695f);

                            uvCenters.Add(leftBestUv);
                            if (Vector2.Distance(leftBestUv, rightBestUv) > 0.12f)
                                uvCenters.Add(rightBestUv);

                            uvIrisRadius = 0.230f;
                            Debug.Log($"[EyeIris] leftUv={leftBestUv} rightUv={rightBestUv} irisR={uvIrisRadius:F4}");
                        }
                        UnityEngine.Object.DestroyImmediate(baked);
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(tempInst);
                }
            }

            if (uvCenters.Count == 0)
            {
                uvCenters.Add(new Vector2(0.50f, 0.50f));
            }

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    Vector2 uv = new Vector2(u, v);

                    // Find closest eyeball forward UV pole
                    float bestD = float.MaxValue;
                    Vector2 bestC = uvCenters[0];
                    for (int c = 0; c < uvCenters.Count; c++)
                    {
                        float d = Vector2.Distance(uv, uvCenters[c]);
                        if (d < bestD) { bestD = d; bestC = uvCenters[c]; }
                    }

                    Vector2 rel = uv - bestC;
                    float dist = rel.magnitude;
                    float normR = dist / uvIrisRadius;
                    float angle = Mathf.Atan2(rel.y, rel.x);

                    // Sclera base with realistic soft socket shadow (never blinding white under floodlights)
                    Color sclera = new Color(0.60f, 0.56f, 0.54f, 1f);
                    float edgeVein = Mathf.Clamp01((normR - 1.25f) * 0.65f) * (0.5f + 0.5f * Mathf.Sin(angle * 19f + dist * 60f));
                    sclera = Color.Lerp(sclera, new Color(0.65f, 0.50f, 0.46f, 1f), edgeVein * 0.25f);
                    // Subtle upper eyelid socket ambient shadow
                    float upperLidAo = Mathf.SmoothStep(-0.14f, 0.10f, rel.y);
                    sclera *= Mathf.Lerp(1.0f, 0.72f, upperLidAo);

                    Color col = sclera;
                    if (normR < 1.12f)
                    {
                        // Soft limbal sclera->iris blend
                        float fiber = Mathf.Sin(angle * 48f) * 0.35f + Mathf.Sin(angle * 117f + normR * 9f) * 0.25f + 0.5f;
                        Color deepBrown = new Color(0.11f, 0.065f, 0.035f, 1f);
                        Color warmHazel = new Color(0.32f, 0.19f, 0.09f, 1f);
                        Color limbalDark = new Color(0.05f, 0.035f, 0.025f, 1f);

                        Color iris = Color.Lerp(deepBrown, warmHazel, Mathf.Clamp01(fiber * 0.85f) * (1f - Mathf.Abs(normR - 0.55f)));
                        float limbalRing = Mathf.SmoothStep(0.74f, 0.96f, normR);
                        iris = Color.Lerp(iris, limbalDark, limbalRing * 0.82f);

                        // Crisp dark pupil at center (0..0.34 radius)
                        float pupilMask = 1f - Mathf.SmoothStep(0.28f, 0.36f, normR);
                        iris = Color.Lerp(iris, new Color(0.015f, 0.015f, 0.02f, 1f), pupilMask);

                        float outerAlpha = 1f - Mathf.SmoothStep(0.92f, 1.08f, normR);
                        col = Color.Lerp(sclera, iris, outerAlpha);
                    }

                    pixels[y * size + x] = col;
                }
            }

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
            tex.SetPixels(pixels);
            tex.Apply(false, false);
            File.WriteAllBytes(outPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceSynchronousImport);
            var imp = AssetImporter.GetAtPath(outPath) as TextureImporter;
            if (imp != null)
            {
                imp.sRGBTexture = true;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.filterMode = FilterMode.Bilinear;
                imp.mipmapEnabled = true;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }

            Debug.Log($"[CricketCharacterPbrUpgrader] Generated UV-exact EyeIris_Albedo.png: centers={uvCenters.Count}, r={uvIrisRadius:F4}");
            return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
        }

        private static Texture2D GenerateFabricWeaveNormal()
        {
            const string outPath = GeneratedTexFolder + "/FabricWeave_Normal.png";
            const int size = 256;
            float[] h = new float[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = (y / (float)size) * Mathf.PI * 16f;
                for (int x = 0; x < size; x++)
                {
                    float u = (x / (float)size) * Mathf.PI * 16f;
                    // Micro-knit jersey pique / twill diamond pattern
                    float warp = Mathf.Sin(u) * Mathf.Cos(v * 0.5f);
                    float weft = Mathf.Sin(v) * Mathf.Cos(u * 0.5f);
                    h[y * size + x] = 0.5f + 0.25f * (warp + weft);
                }
            }

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int yd = (y + size - 1) % size, yu = (y + 1) % size;
                for (int x = 0; x < size; x++)
                {
                    int xl = (x + size - 1) % size, xr = (x + 1) % size;
                    float dx = (h[y * size + xl] - h[y * size + xr]) * 1.4f;
                    float dy = (h[yd * size + x] - h[yu * size + x]) * 1.4f;
                    Vector3 n = new Vector3(dx, dy, 1f).normalized;
                    pixels[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
            tex.SetPixels(pixels);
            tex.Apply(false, false);
            File.WriteAllBytes(outPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceSynchronousImport);
            var imp = AssetImporter.GetAtPath(outPath) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.NormalMap;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.filterMode = FilterMode.Trilinear;
                imp.anisoLevel = 8;
                imp.mipmapEnabled = true;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
        }

        private static Material EnsureHiddenSlotMaterial()
        {
            string path = PlayerMatFolder + "/HiddenSlot.mat";
            Shader sh = Shader.Find("Cricket/SlotHide") ?? Shader.Find("Universal Render Pipeline/Lit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(sh) { name = "HiddenSlot" };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != sh)
            {
                mat.shader = sh;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void RestoreCleanFbxSkeletonPose(GameObject targetRoot, GameObject fbxAsset)
        {
            if (targetRoot == null || fbxAsset == null) return;
            var bindRot = new Dictionary<string, Quaternion>();
            var bindPos = new Dictionary<string, Vector3>();
            foreach (Transform bt in fbxAsset.GetComponentsInChildren<Transform>(true))
            {
                if (!bindRot.ContainsKey(bt.name))
                {
                    bindRot[bt.name] = bt.localRotation;
                    bindPos[bt.name] = bt.localPosition;
                }
            }
            foreach (Transform t in targetRoot.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.Contains("Guard") || t.name.Contains("Socket") || t.name.Contains("Root") || t.name.Contains("Bat"))
                    continue;
                if (bindRot.TryGetValue(t.name, out Quaternion r)) t.localRotation = r;
                if (t.name == "Hips" && bindPos.TryGetValue(t.name, out Vector3 p)) t.localPosition = p;
            }
        }

        private static Color ClampShirtWhite(Color src, Color fallback)
        {
            if (src.maxColorComponent < 0.05f || src == Color.white) return fallback;
            return src;
        }

        private static Material LoadOrCreateMat(string path, Shader shader)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader) { name = Path.GetFileNameWithoutExtension(path) };
                AssetDatabase.CreateAsset(m, path);
            }
            return m;
        }

        private static void SetTex(Material m, string prop, Texture tex)
        {
            if (m != null && m.HasProperty(prop)) m.SetTexture(prop, tex);
        }

        private static void SetColor(Material m, string prop, Color c)
        {
            if (m != null && m.HasProperty(prop)) m.SetColor(prop, c);
        }

        private static void SetFloat(Material m, string prop, float v)
        {
            if (m != null && m.HasProperty(prop)) m.SetFloat(prop, v);
        }

        private static string SanitizeFileName(string s)
        {
            foreach (char ch in Path.GetInvalidFileNameChars())
                s = s.Replace(ch, '_');
            return s.Replace(' ', '_');
        }

        private static T GetOrAddComponent<T>(GameObject go) where T : Component
        {
            T c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string p = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string n = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(p) && !AssetDatabase.IsValidFolder(p)) EnsureFolder(p);
            if (!string.IsNullOrEmpty(p)) AssetDatabase.CreateFolder(p, n);
        }
    }
}
