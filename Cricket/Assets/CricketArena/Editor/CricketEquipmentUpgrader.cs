using System;
using System.Collections.Generic;
using System.IO;
using CricketArena.Visuals;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CricketArena.EditorTools
{
    /// <summary>
    /// Phase 5 AAA Cricket Equipment Upgrader.
    /// Sculpts realistic, properly proportioned meshes with PBR textures/materials for:
    /// - English Willow Bat (cambered face, V-spine ridge, toe guard, grip) preserving Bat Placeholder physics
    /// - Stitched Leather Cricket Ball (high-res sphere + dual-row equatorial cord seam)
    /// - Lathed Ash Wood Stumps & Grooved Bails preserving WicketActor hierarchy & colliders
    /// - Dorsal-offset Batting Gloves (zero palm protrusion!), Contoured 3-Panel Pads & Tight Straps
    /// - Vented Polycarbonate Helmet Shell + Foam Liner + Metallic Grille
    /// </summary>
    public static class CricketEquipmentUpgrader
    {
        public const string EquipFolder = "Assets/_Cricket/Art/Equipment";
        public const string EquipMeshesAsset = "Assets/CricketArena/Generated/CricketEquipmentMeshes.asset";

        [MenuItem("Tools/Cricket Arena/Phase 5 - Upgrade Cricket Equipment (Bat, Ball, Stumps, Gear)")]
        public static void UpgradeAllEquipment()
        {
            CricketPbrTextureGenerator.GenerateAll(false);
            UpgradeProtectiveEquipmentAssets();
            UpgradeCricketBallPrefab();

            var sceneMeshes = new List<Mesh>();
            Mesh bladeMesh = BuildSculptedBatBladeMesh();
            Mesh gripMesh = BuildOctagonalBatGripMesh();
            Mesh handleMesh = BuildTwineHandleMesh();
            Mesh stumpMesh = BuildLathedCricketStumpMesh();
            Mesh bailMesh = BuildTurnedCricketBailMesh();
            sceneMeshes.Add(bladeMesh);
            sceneMeshes.Add(gripMesh);
            sceneMeshes.Add(handleMesh);
            sceneMeshes.Add(stumpMesh);
            sceneMeshes.Add(bailMesh);
            SaveSceneEquipmentMeshes(sceneMeshes);

            Material ballLeatherMat = EnsureBallLeatherMaterial();
            Material ballSeamMat = EnsureBallSeamMaterial();
            Material willowMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/CricketArena/Generated/BatWillow.mat");
            Material gripMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/CricketArena/Generated/BatGrip.mat");
            Material woodMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/CricketArena/Generated/Wood.mat");
            _ = ballLeatherMat; _ = ballSeamMat;

            foreach (string scenePath in new[]
            {
                "Assets/CricketArena/Scenes/CricketPrototypeStadium.unity",
                "Assets/CricketArena/Scenes/Stadium.unity"
            })
            {
                if (!File.Exists(scenePath)) continue;
                Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                ApplyEquipmentToScene(scene, bladeMesh, gripMesh, handleMesh, stumpMesh, bailMesh, willowMat, gripMat, woodMat);
                EditorSceneManager.SaveScene(scene, scenePath);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[CricketEquipmentUpgrader] Phase 5 AAA cricket equipment upgrade complete.");
        }

        // ------------------------------------------------------------------ Protective Equipment Assets (.asset)

        private static void UpgradeProtectiveEquipmentAssets()
        {
            Texture2D leatherAlb = CricketPbrTextureGenerator.Load("LeatherPad_Albedo.png");
            Texture2D leatherNrm = CricketPbrTextureGenerator.Load("LeatherPad_Normal.png");
            Texture2D helmetNrm = CricketPbrTextureGenerator.Load("HelmetShell_Normal.png");

            // 1. Update Equipment PBR Materials
            UpdateEquipMaterial($"{EquipFolder}/BattingGloveShell.mat", new Color(0.85f, 0.84f, 0.80f), 0f, 0.24f, leatherAlb, leatherNrm, new Vector2(2f, 2f));
            UpdateEquipMaterial($"{EquipFolder}/BattingGloveFingerPads.mat", new Color(0.88f, 0.87f, 0.83f), 0f, 0.22f, leatherAlb, leatherNrm, new Vector2(3f, 2f));
            UpdateEquipMaterial($"{EquipFolder}/BattingPadShell.mat", new Color(0.86f, 0.85f, 0.81f), 0f, 0.26f, leatherAlb, leatherNrm, new Vector2(2f, 3f));
            UpdateEquipMaterial($"{EquipFolder}/BattingPadRibs.mat", new Color(0.88f, 0.87f, 0.84f), 0f, 0.30f, leatherAlb, leatherNrm, new Vector2(2f, 3f));
            UpdateEquipMaterial($"{EquipFolder}/BattingPadStraps.mat", new Color(0.08f, 0.24f, 0.28f), 0f, 0.20f, null, leatherNrm, new Vector2(4f, 1f));
            UpdateEquipMaterial($"{EquipFolder}/BattingHelmetShell.mat", new Color(0.08f, 0.24f, 0.27f), 0.08f, 0.34f, null, helmetNrm, new Vector2(4f, 4f));
            UpdateEquipMaterial($"{EquipFolder}/BattingHelmetPadding.mat", new Color(0.11f, 0.12f, 0.14f), 0f, 0.14f, null, helmetNrm, new Vector2(6f, 6f));
            UpdateEquipMaterial($"{EquipFolder}/BattingHelmetGrille.mat", new Color(0.76f, 0.78f, 0.82f), 0.86f, 0.72f, null, null, Vector2.one);

            // 2. Replace Equipment Meshes IN-PLACE (updating existing .asset files preserves all Prefab GUID links!)
            UpdateMeshAsset($"{EquipFolder}/BattingGloveFingerSegmentLeft.asset", BuildGloveFingerBlockMesh(+1f));
            UpdateMeshAsset($"{EquipFolder}/BattingGloveFingerSegmentRight.asset", BuildGloveFingerBlockMesh(-1f));
            UpdateMeshAsset($"{EquipFolder}/BattingGloveFingerPads.asset", BuildGloveDorsalKnucklePads(+1f));
            UpdateMeshAsset($"{EquipFolder}/BattingGloveRightFingerPads.asset", BuildGloveDorsalKnucklePads(-1f));
            UpdateMeshAsset($"{EquipFolder}/BattingGloveShell.asset", BuildGloveBackShellMesh(+1f));
            UpdateMeshAsset($"{EquipFolder}/BattingGloveRightShell.asset", BuildGloveBackShellMesh(-1f));
            UpdateMeshAsset($"{EquipFolder}/BattingPadStraps.asset", BuildContouredPadStrapsMesh());
            UpdateMeshAsset($"{EquipFolder}/BattingPadRibs.asset", BuildPadBolsterRibsMesh());
            UpdateMeshAsset($"{EquipFolder}/BattingHelmetGrille.asset", BuildTitaniumFaceGrilleMesh());
        }

        private static void UpdateMeshAsset(string assetPath, Mesh src)
        {
            Mesh dst = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (dst == null)
            {
                AssetDatabase.CreateAsset(src, assetPath);
                return;
            }
            dst.Clear();
            dst.vertices = src.vertices;
            dst.normals = src.normals;
            dst.uv = src.uv;
            dst.triangles = src.triangles;
            dst.RecalculateBounds();
            dst.RecalculateTangents();
            EditorUtility.SetDirty(dst);
            UnityEngine.Object.DestroyImmediate(src);
        }

        // ------------------------------------------------------------------ Cricket Ball Prefab

        private static void UpgradeCricketBallPrefab()
        {
            const string ballPath = "Assets/_Cricket/Prefabs/CricketBall.prefab";
            if (!File.Exists(ballPath)) return;

            Mesh sphereMesh = BuildHighResUvSphere(32, 24, 0.5f);
            Mesh seamMesh = BuildDetailedCricketBallSeamMesh();
            UpdateMeshAsset($"{EquipFolder}/CricketBallSphere_AAA.asset", sphereMesh);
            UpdateMeshAsset($"{EquipFolder}/CricketBallSeam_AAA.asset", seamMesh);

            Mesh savedSphere = AssetDatabase.LoadAssetAtPath<Mesh>($"{EquipFolder}/CricketBallSphere_AAA.asset");
            Mesh savedSeam = AssetDatabase.LoadAssetAtPath<Mesh>($"{EquipFolder}/CricketBallSeam_AAA.asset");
            Material leatherMat = EnsureBallLeatherMaterial();
            Material seamMat = EnsureBallSeamMaterial();

            GameObject root = PrefabUtility.LoadPrefabContents(ballPath);
            try
            {
                MeshFilter mf = root.GetComponent<MeshFilter>();
                if (mf != null) mf.sharedMesh = savedSphere;
                MeshRenderer mr = root.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = leatherMat;

                Transform seamT = root.transform.Find("Stitched Seam");
                if (seamT != null)
                {
                    MeshFilter smf = seamT.GetComponent<MeshFilter>();
                    if (smf != null) smf.sharedMesh = savedSeam;
                    MeshRenderer smr = seamT.GetComponent<MeshRenderer>();
                    if (smr != null) smr.sharedMaterial = seamMat;
                }

                var visual = root.GetComponent<CricketBallVisual>() ?? root.AddComponent<CricketBallVisual>();
                visual.ApplyVariant(CricketBallVariant.RedTest);

                PrefabUtility.SaveAsPrefabAsset(root, ballPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static Material EnsureBallLeatherMaterial()
        {
            const string path = "Assets/CricketArena/Generated/Materials/CricketBallLeather_AAA.mat";
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Material m = LoadOrCreateMat(path, lit);
            m.DisableKeyword("_SPECULAR_SETUP");
            m.SetFloat("_WorkflowMode", 0f);
            m.SetTexture("_BaseMap", CricketPbrTextureGenerator.Load("BallLeather_Albedo.png"));
            m.SetTexture("_BumpMap", CricketPbrTextureGenerator.Load("BallLeather_Normal.png"));
            m.SetFloat("_BumpScale", 1.15f);
            m.EnableKeyword("_NORMALMAP");
            m.SetColor("_BaseColor", new Color(0.58f, 0.085f, 0.075f));
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", 0.58f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material EnsureBallSeamMaterial()
        {
            const string path = "Assets/CricketArena/Generated/Materials/CricketBallSeam_AAA.mat";
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Material m = LoadOrCreateMat(path, lit);
            m.DisableKeyword("_SPECULAR_SETUP");
            m.SetFloat("_WorkflowMode", 0f);
            m.SetColor("_BaseColor", new Color(0.88f, 0.85f, 0.76f));
            m.SetTexture("_BumpMap", CricketPbrTextureGenerator.Load("BoundaryRope_Normal.png"));
            m.SetFloat("_BumpScale", 1.4f);
            m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", 0.16f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ Scene Bat & Stumps Assignment

        private static void ApplyEquipmentToScene(
            Scene scene, Mesh bladeMesh, Mesh gripMesh, Mesh handleMesh, Mesh stumpMesh, Mesh bailMesh,
            Material willowMat, Material gripMat, Material woodMat)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Willow Blade" && t.TryGetComponent(out MeshFilter bmf))
                    {
                        bmf.sharedMesh = bladeMesh;
                        if (willowMat != null && t.TryGetComponent(out MeshRenderer bmr)) bmr.sharedMaterial = willowMat;
                    }
                    else if (t.name == "Grip" && t.TryGetComponent(out MeshFilter gmf))
                    {
                        gmf.sharedMesh = gripMesh;
                        if (gripMat != null && t.TryGetComponent(out MeshRenderer gmr)) gmr.sharedMaterial = gripMat;
                    }
                    else if (t.name == "Handle" && t.TryGetComponent(out MeshFilter hmf))
                    {
                        hmf.sharedMesh = handleMesh;
                    }
                    else if (t.name == "Stump" && t.TryGetComponent(out MeshFilter smf))
                    {
                        smf.sharedMesh = stumpMesh;
                        if (woodMat != null && t.TryGetComponent(out MeshRenderer smr)) smr.sharedMaterial = woodMat;
                    }
                    else if (t.name == "Bail" && t.TryGetComponent(out MeshFilter baimf))
                    {
                        baimf.sharedMesh = bailMesh;
                        if (woodMat != null && t.TryGetComponent(out MeshRenderer baimr)) baimr.sharedMaterial = woodMat;
                    }
                }
            }
        }

        /// <summary>
        /// Loads the sculpted AAA bat meshes from the shared equipment mesh asset, building and
        /// appending any that are missing (without recreating the asset, so stump/bail references
        /// held by scenes and prefabs stay intact).
        /// </summary>
        public static void EnsureBatMeshes(out Mesh blade, out Mesh handle, out Mesh grip)
        {
            blade = null;
            handle = null;
            grip = null;
            if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(EquipMeshesAsset) == null)
            {
                var root = new Mesh { name = "AAA_EquipmentMeshes" };
                AssetDatabase.CreateAsset(root, EquipMeshesAsset);
            }

            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(EquipMeshesAsset))
            {
                if (!(asset is Mesh mesh)) continue;
                if (mesh.name == "CricketBatBlade_Sculpted") blade = mesh;
                else if (mesh.name == "CricketBatHandle_AAA") handle = mesh;
                else if (mesh.name == "CricketBatGrip_AAA") grip = mesh;
            }

            bool added = false;
            if (blade == null) { blade = BuildSculptedBatBladeMesh(); AssetDatabase.AddObjectToAsset(blade, EquipMeshesAsset); added = true; }
            if (handle == null) { handle = BuildTwineHandleMesh(); AssetDatabase.AddObjectToAsset(handle, EquipMeshesAsset); added = true; }
            if (grip == null) { grip = BuildOctagonalBatGripMesh(); AssetDatabase.AddObjectToAsset(grip, EquipMeshesAsset); added = true; }
            if (added)
            {
                AssetDatabase.SaveAssets();
                Debug.Log("[CricketEquipmentUpgrader] Rebuilt missing AAA bat meshes into " + EquipMeshesAsset);
            }
        }

        // ------------------------------------------------------------------ Sculpted Procedural Meshes

        private static Mesh BuildSculptedBatBladeMesh()
        {
            // Fits neatly within [-0.5..+0.5] normalized cube scaled by (0.19, 0.88, 0.055):
            // Tapered ICC ~11cm width (x in [-0.30..+0.30]), sculpted shoulders at top (y +0.34..+0.50),
            // flat slightly-cambered front hitting face (-Z), pronounced central spine ridge (+Z) tapering smoothly to edges!
            var acc = new Acc();
            const int rows = 14;
            const int cols = 8;

            Vector3[,] front = new Vector3[rows + 1, cols + 1];
            Vector3[,] back = new Vector3[rows + 1, cols + 1];

            for (int r = 0; r <= rows; r++)
            {
                float v = r / (float)rows; // 0 = toe (-0.5), 1 = top of splice (+0.5)
                float y = Mathf.Lerp(-0.50f, 0.50f, v);

                // Width factor: subtle rounded toe corners, parallel edges up middle, taper to narrow cane splice at top
                float halfW = 0.30f;
                if (v < 0.08f) halfW *= Mathf.Lerp(0.76f, 1.0f, Mathf.Sqrt(v / 0.08f));
                else if (v > 0.78f) halfW *= Mathf.Lerp(1.0f, 0.24f, Mathf.SmoothStep(0.78f, 1.0f, v));

                // Spine ridge height (+Z back) peaks at classic sweet spot v=0.35
                float spinePeak = v > 0.78f
                    ? Mathf.Lerp(0.46f, 0.22f, (v - 0.78f) / 0.22f)
                    : Mathf.Lerp(0.22f, 0.48f, Mathf.Sin(Mathf.Clamp01(v / 0.78f) * Mathf.PI * 0.72f));
                float edgeThick = v > 0.78f ? 0.14f : Mathf.Lerp(0.18f, 0.30f, Mathf.Sin(Mathf.Clamp01(v / 0.78f) * Mathf.PI * 0.65f));

                for (int c = 0; c <= cols; c++)
                {
                    float u = c / (float)cols; // 0..1 across width
                    float sx = (u - 0.5f) * 2f; // -1..+1
                    float x = sx * halfW;

                    // Subtle cambered front hitting face (-Z)
                    float zFront = -edgeThick * 0.5f - (1f - sx * sx) * 0.055f;
                    // Sculpted V-spine ridge + subtle duckbill hollow scallops on back (+Z)
                    float ridge = 1f - Mathf.Pow(Mathf.Abs(sx), 1.35f);
                    float zBack = edgeThick * 0.5f + ridge * (spinePeak - edgeThick * 0.5f);

                    front[r, c] = new Vector3(x, y, zFront);
                    back[r, c] = new Vector3(x, y, zBack);
                }
            }

            // Build front, back, left edge, right edge, bottom toe, top splice quads
            for (int r = 0; r < rows; r++)
            {
                float v0 = r / (float)rows;
                float v1 = (r + 1) / (float)rows;
                for (int c = 0; c < cols; c++)
                {
                    float u0 = c / (float)cols;
                    float u1 = (c + 1) / (float)cols;

                    // Front (-Z facing)
                    acc.AddQuad(front[r, c], front[r + 1, c], front[r + 1, c + 1], front[r, c + 1],
                        new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0));
                    // Back (+Z facing spine)
                    acc.AddQuad(back[r, c + 1], back[r + 1, c + 1], back[r + 1, c], back[r, c],
                        new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1), new Vector2(u0, v0));
                }

                // Left thickness edge (-X)
                acc.AddQuad(back[r, 0], back[r + 1, 0], front[r + 1, 0], front[r, 0],
                    new Vector2(0f, v0), new Vector2(0f, v1), new Vector2(0.15f, v1), new Vector2(0.15f, v0));
                // Right thickness edge (+X)
                acc.AddQuad(front[r, cols], front[r + 1, cols], back[r + 1, cols], back[r, cols],
                    new Vector2(0.85f, v0), new Vector2(0.85f, v1), new Vector2(1f, v1), new Vector2(1f, v0));
            }

            // Bottom toe cap & top splice cap
            for (int c = 0; c < cols; c++)
            {
                float u0 = c / (float)cols, u1 = (c + 1) / (float)cols;
                acc.AddQuad(front[0, c], front[0, c + 1], back[0, c + 1], back[0, c],
                    new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u1, 0.1f), new Vector2(u0, 0.1f));
                acc.AddQuad(back[rows, c], back[rows, c + 1], front[rows, c + 1], front[rows, c],
                    new Vector2(u0, 0.9f), new Vector2(u1, 0.9f), new Vector2(u1, 1f), new Vector2(u0, 1f));
            }

            return acc.ToMesh("CricketBatBlade_Sculpted", smoothByAngle: false);
        }

        private static Mesh BuildOctagonalBatGripMesh()
        {
            return BuildLathedProfile("CricketBatGrip_AAA", 12, 10, t =>
            {
                // Fits Unity Cylinder space (r <= 0.44, y in [-1..+1]) with subtle chevron rings & rounded top butt knob
                float knob = t > 0.88f ? Mathf.Lerp(0.45f, 0.50f, Mathf.Sin((t - 0.88f) / 0.12f * Mathf.PI)) : 0.40f;
                float ring = Mathf.Sin(t * Mathf.PI * 16f) * 0.025f;
                return knob + ring;
            });
        }

        private static Mesh BuildTwineHandleMesh()
        {
            return BuildLathedProfile("CricketBatHandle_AAA", 12, 8, t => Mathf.Lerp(0.44f, 0.38f, t));
        }

        private static Mesh BuildLathedCricketStumpMesh()
        {
            // Fits Unity Cylinder space (radius ~0.48, y in [-1..+1]) with tapered top shoulder, dome crown, and bails groove!
            return BuildLathedProfile("CricketStump_AAA", 20, 14, t =>
            {
                if (t > 0.985f) return 0.12f;
                if (t > 0.955f) return Mathf.Lerp(0.46f, 0.16f, (t - 0.955f) / 0.03f);
                if (t > 0.92f) return 0.46f - 0.07f * Mathf.Sin(((t - 0.92f) / 0.035f) * Mathf.PI); // Bail notch ring
                if (t < 0.08f) return Mathf.Lerp(0.46f, 0.50f, t / 0.08f);
                return Mathf.Lerp(0.50f, 0.46f, t);
            });
        }

        private static Mesh BuildTurnedCricketBailMesh()
        {
            // Fits horizontal bail cylinder space (y in [-1..+1]) with sculpted raised barrel & slim end spigots
            return BuildLathedProfile("CricketBail_AAA", 16, 14, t =>
            {
                float sym = Mathf.Abs(t - 0.5f) * 2f; // 0 at center, 1 at tips
                if (sym > 0.95f) return 0.15f;
                if (sym < 0.42f) return Mathf.Lerp(0.74f, 0.56f, sym / 0.42f); // Center barrel
                return Mathf.Lerp(0.44f, 0.34f, (sym - 0.42f) / 0.58f); // Tapered spigot arms
            });
        }

        private static Mesh BuildHighResUvSphere(int slices, int stacks, float radius)
        {
            var acc = new Acc();
            for (int st = 0; st < stacks; st++)
            {
                float phi0 = (st / (float)stacks) * Mathf.PI;
                float phi1 = ((st + 1) / (float)stacks) * Mathf.PI;
                for (int sl = 0; sl < slices; sl++)
                {
                    float th0 = (sl / (float)slices) * Mathf.PI * 2f;
                    float th1 = ((sl + 1) / (float)slices) * Mathf.PI * 2f;

                    Vector3 p00 = Sph(radius, phi0, th0);
                    Vector3 p01 = Sph(radius, phi0, th1);
                    Vector3 p10 = Sph(radius, phi1, th0);
                    Vector3 p11 = Sph(radius, phi1, th1);

                    Vector2 uv00 = new Vector2(sl / (float)slices, st / (float)stacks);
                    Vector2 uv01 = new Vector2((sl + 1) / (float)slices, st / (float)stacks);
                    Vector2 uv10 = new Vector2(sl / (float)slices, (st + 1) / (float)stacks);
                    Vector2 uv11 = new Vector2((sl + 1) / (float)slices, (st + 1) / (float)stacks);

                    acc.AddQuadSmooth(p00, p01, p11, p10, p00.normalized, p01.normalized, p11.normalized, p10.normalized, uv00, uv01, uv11, uv10);
                }
            }
            return acc.ToMesh("CricketBallSphere_AAA", smoothByAngle: true);
        }

        private static Mesh BuildDetailedCricketBallSeamMesh()
        {
            // Dual-row stitched raised equatorial seam cords around local XZ equator (matching Ball radius 0.5)
            var acc = new Acc();
            const int aroundSegs = 64;
            const int tubeSides = 6;
            float[] ringOffsets = { -0.020f, 0.020f };

            for (int r = 0; r < ringOffsets.Length; r++)
            {
                float yOff = ringOffsets[r];
                float baseR = Mathf.Sqrt(Mathf.Max(0.01f, 0.5f * 0.5f - yOff * yOff)) + 0.008f;
                for (int i = 0; i < aroundSegs; i++)
                {
                    float a0 = (i / (float)aroundSegs) * Mathf.PI * 2f;
                    float a1 = ((i + 1) / (float)aroundSegs) * Mathf.PI * 2f;
                    float stitchBump = (i % 2 == 0) ? 0.011f : 0.007f;

                    for (int s = 0; s < tubeSides; s++)
                    {
                        float p0 = (s / (float)tubeSides) * Mathf.PI * 2f;
                        float p1 = ((s + 1) / (float)tubeSides) * Mathf.PI * 2f;

                        Vector3 v00 = SeamPt(a0, baseR, yOff, p0, stitchBump);
                        Vector3 v01 = SeamPt(a0, baseR, yOff, p1, stitchBump);
                        Vector3 v10 = SeamPt(a1, baseR, yOff, p0, stitchBump);
                        Vector3 v11 = SeamPt(a1, baseR, yOff, p1, stitchBump);
                        acc.AddQuad(v00, v01, v11, v10, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                    }
                }
            }
            return acc.ToMesh("CricketBallSeam_AAA", smoothByAngle: false);
        }

        private static Mesh BuildGloveFingerBlockMesh(float sideSign)
        {
            // Strictly dorsal-offset beveled foam shield (+X left / -X right, NEVER crossing x=0 into palm!)
            var acc = new Acc();
            float minX = 0.0068f, maxX = 0.0158f;
            float xInner = sideSign > 0f ? minX : -maxX;
            float xOuter = sideSign > 0f ? maxX : -minX;
            acc.AddBeveledBox(new Vector3((xInner + xOuter) * 0.5f, 0.0125f, 0f),
                new Vector3(Mathf.Abs(xOuter - xInner), 0.022f, 0.0155f), 0.002f);
            return acc.ToMesh("GloveFingerDorsal", false);
        }

        private static Mesh BuildGloveDorsalKnucklePads(float sideSign)
        {
            // 4 articulated back-of-palm bolster pads seated squarely above metacarpals (zero palm overlap!)
            var acc = new Acc();
            float xCenter = sideSign * 0.0195f;
            for (int k = 0; k < 4; k++)
            {
                float z = Mathf.Lerp(-0.026f, 0.026f, k / 3f);
                acc.AddBeveledBox(new Vector3(xCenter, 0.038f, z), new Vector3(0.013f, 0.056f, 0.015f), 0.0025f);
            }
            return acc.ToMesh("GloveKnucklePads", false);
        }

        private static Mesh BuildGloveBackShellMesh(float sideSign)
        {
            // Slim dorsal wrist cuff & thin palm leather wrap (zero oversized boxing-glove puff!)
            var acc = new Acc();
            acc.AddBeveledBox(new Vector3(sideSign * 0.013f, -0.018f, 0f), new Vector3(0.014f, 0.052f, 0.068f), 0.003f);
            acc.AddBeveledBox(new Vector3(0f, 0.030f, 0f), new Vector3(0.020f, 0.072f, 0.072f), 0.002f);
            return acc.ToMesh("GloveBackShell", false);
        }

        private static Mesh BuildContouredPadStrapsMesh()
        {
            // 3 snug calf-hugging curved straps (max depth -0.058m instead of -0.111m poking in air!)
            var acc = new Acc();
            float[] strapYs = { 0.045f, 0.145f, 0.245f };
            for (int i = 0; i < strapYs.Length; i++)
            {
                float y = strapYs[i];
                const int arc = 10;
                for (int a = 0; a < arc; a++)
                {
                    float t0 = Mathf.Lerp(-Mathf.PI * 0.85f, Mathf.PI * 0.85f, a / (float)arc);
                    float t1 = Mathf.Lerp(-Mathf.PI * 0.85f, Mathf.PI * 0.85f, (a + 1f) / arc);
                    float r = i == 2 ? 0.062f : 0.054f;
                    Vector3 p0 = new Vector3(Mathf.Sin(t0) * r, y, -0.008f + Mathf.Cos(t0) * r * 0.82f);
                    Vector3 p1 = new Vector3(Mathf.Sin(t1) * r, y, -0.008f + Mathf.Cos(t1) * r * 0.82f);
                    acc.AddBeam(p0, p1, 0.009f, 0.028f);
                }
            }
            return acc.ToMesh("PadStraps_Contoured", false);
        }

        private static Mesh BuildPadBolsterRibsMesh()
        {
            // 5 sleek vertical front cane channels + upper knee-roll dome
            var acc = new Acc();
            for (int c = -2; c <= 2; c++)
            {
                float ang = c * 0.26f;
                float rx = Mathf.Sin(ang) * 0.088f;
                float rz = 0.025f + Mathf.Cos(ang) * 0.056f;
                acc.AddBeveledBox(new Vector3(rx, 0.115f, rz), new Vector3(0.026f, 0.31f, 0.018f), 0.004f);
            }
            // Sculpted horizontal knee-roll bumper
            for (int r = 0; r < 2; r++)
                acc.AddBeveledBox(new Vector3(0f, 0.285f + r * 0.042f, 0.072f), new Vector3(0.145f, 0.036f, 0.032f), 0.006f);
            return acc.ToMesh("PadRibs_Sculpted", false);
        }

        private static Mesh BuildTitaniumFaceGrilleMesh()
        {
            // Sleek thin forged steel 2-tier horizontal bars + twin vertical brow/chin struts (never clunky chunky bars!)
            var acc = new Acc();
            for (float y = -0.075f; y <= 0.016f; y += 0.045f)
            {
                const int segs = 10;
                for (int s = 0; s < segs; s++)
                {
                    float a0 = Mathf.Lerp(-0.78f, 0.78f, s / (float)segs);
                    float a1 = Mathf.Lerp(-0.78f, 0.78f, (s + 1f) / segs);
                    Vector3 p0 = new Vector3(Mathf.Sin(a0) * 0.102f, y, 0.082f + Mathf.Cos(a0) * 0.098f);
                    Vector3 p1 = new Vector3(Mathf.Sin(a1) * 0.102f, y, 0.082f + Mathf.Cos(a1) * 0.098f);
                    acc.AddBeam(p0, p1, 0.0042f, 0.0042f);
                }
            }
            // Side vertical temple brackets & central brow-chin twin bars
            foreach (float xAng in new[] { -0.74f, -0.22f, 0.22f, 0.74f })
            {
                Vector3 bot = new Vector3(Mathf.Sin(xAng) * 0.102f, -0.082f, 0.082f + Mathf.Cos(xAng) * 0.098f);
                Vector3 top = new Vector3(Mathf.Sin(xAng) * 0.102f, 0.025f, 0.082f + Mathf.Cos(xAng) * 0.098f);
                acc.AddBeam(bot, top, 0.0045f, 0.0045f);
            }
            return acc.ToMesh("HelmetGrille_Titanium", false);
        }

        // ------------------------------------------------------------------ Geometry & Material Utilities

        private static Mesh BuildLathedProfile(string name, int slices, int stacks, Func<float, float> radiusAtT)
        {
            var acc = new Acc();
            for (int st = 0; st < stacks; st++)
            {
                float t0 = st / (float)stacks;
                float t1 = (st + 1) / (float)stacks;
                float y0 = Mathf.Lerp(-1f, 1f, t0);
                float y1 = Mathf.Lerp(-1f, 1f, t1);
                float r0 = Mathf.Max(0.01f, radiusAtT(t0));
                float r1 = Mathf.Max(0.01f, radiusAtT(t1));

                for (int sl = 0; sl < slices; sl++)
                {
                    float a0 = (sl / (float)slices) * Mathf.PI * 2f;
                    float a1 = ((sl + 1) / (float)slices) * Mathf.PI * 2f;
                    Vector3 v00 = new Vector3(Mathf.Cos(a0) * r0, y0, Mathf.Sin(a0) * r0);
                    Vector3 v01 = new Vector3(Mathf.Cos(a1) * r0, y0, Mathf.Sin(a1) * r0);
                    Vector3 v10 = new Vector3(Mathf.Cos(a0) * r1, y1, Mathf.Sin(a0) * r1);
                    Vector3 v11 = new Vector3(Mathf.Cos(a1) * r1, y1, Mathf.Sin(a1) * r1);
                    Vector2 uv00 = new Vector2(sl / (float)slices, t0);
                    Vector2 uv01 = new Vector2((sl + 1) / (float)slices, t0);
                    Vector2 uv10 = new Vector2(sl / (float)slices, t1);
                    Vector2 uv11 = new Vector2((sl + 1) / (float)slices, t1);
                    acc.AddQuad(v00, v10, v11, v01, uv00, uv10, uv11, uv01);
                }
            }
            return acc.ToMesh(name, false);
        }

        private static Vector3 Sph(float r, float phi, float theta)
        {
            float sp = Mathf.Sin(phi);
            return new Vector3(r * sp * Mathf.Cos(theta), r * Mathf.Cos(phi), r * sp * Mathf.Sin(theta));
        }

        private static Vector3 SeamPt(float ringA, float ringR, float yOff, float tubePhi, float tubeR)
        {
            Vector3 radial = new Vector3(Mathf.Cos(ringA), 0f, Mathf.Sin(ringA));
            return radial * ringR + Vector3.up * yOff + (radial * Mathf.Cos(tubePhi) + Vector3.up * Mathf.Sin(tubePhi)) * tubeR;
        }

        private static void UpdateEquipMaterial(string path, Color col, float metal, float smooth, Texture alb, Texture nrm, Vector2 tiling)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) return;
            m.DisableKeyword("_SPECULAR_SETUP");
            if (m.HasProperty("_WorkflowMode")) m.SetFloat("_WorkflowMode", 0f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            m.color = col;
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
            if (alb != null && m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", alb); m.SetTextureScale("_BaseMap", tiling); }
            if (nrm != null && m.HasProperty("_BumpMap")) { m.SetTexture("_BumpMap", nrm); m.SetTextureScale("_BumpMap", tiling); m.EnableKeyword("_NORMALMAP"); }
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
        }

        private static Material LoadOrCreateMat(string path, Shader sh)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(sh) { name = Path.GetFileNameWithoutExtension(path) };
                AssetDatabase.CreateAsset(m, path);
            }
            else if (sh != null && m.shader != sh) m.shader = sh;
            return m;
        }

        private static void SaveSceneEquipmentMeshes(List<Mesh> meshes)
        {
            if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(EquipMeshesAsset) != null)
                AssetDatabase.DeleteAsset(EquipMeshesAsset);
            var root = new Mesh { name = "AAA_EquipmentMeshes" };
            AssetDatabase.CreateAsset(root, EquipMeshesAsset);
            foreach (Mesh m in meshes)
            {
                if (m != null) AssetDatabase.AddObjectToAsset(m, EquipMeshesAsset);
            }
            AssetDatabase.SaveAssets();
        }

        private sealed class Acc
        {
            private readonly List<Vector3> v = new List<Vector3>(1024);
            private readonly List<Vector3> n = new List<Vector3>(1024);
            private readonly List<Vector2> uv = new List<Vector2>(1024);
            private readonly List<int> t = new List<int>(2048);

            public void AddQuad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3)
            {
                int i = v.Count;
                Vector3 nrm = Vector3.Cross(p1 - p0, p2 - p0).normalized;
                if (nrm.sqrMagnitude < 1e-6f) nrm = Vector3.up;
                v.Add(p0); v.Add(p1); v.Add(p2); v.Add(p3);
                n.Add(nrm); n.Add(nrm); n.Add(nrm); n.Add(nrm);
                uv.Add(uv0); uv.Add(uv1); uv.Add(uv2); uv.Add(uv3);
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
                t.Add(i); t.Add(i + 2); t.Add(i + 3);
            }

            public void AddQuadSmooth(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 n0, Vector3 n1, Vector3 n2, Vector3 n3, Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3)
            {
                int i = v.Count;
                v.Add(p0); v.Add(p1); v.Add(p2); v.Add(p3);
                n.Add(n0); n.Add(n1); n.Add(n2); n.Add(n3);
                uv.Add(uv0); uv.Add(uv1); uv.Add(uv2); uv.Add(uv3);
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
                t.Add(i); t.Add(i + 2); t.Add(i + 3);
            }

            public void AddBeveledBox(Vector3 center, Vector3 size, float bevel)
            {
                Vector3 h = size * 0.5f;
                Vector3[] dirs = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right, Vector3.up, Vector3.down };
                Vector3[][] q =
                {
                    new[] { new Vector3(-h.x,-h.y,h.z), new Vector3(h.x,-h.y,h.z), new Vector3(h.x,h.y,h.z), new Vector3(-h.x,h.y,h.z) },
                    new[] { new Vector3(h.x,-h.y,-h.z), new Vector3(-h.x,-h.y,-h.z), new Vector3(-h.x,h.y,-h.z), new Vector3(h.x,h.y,-h.z) },
                    new[] { new Vector3(-h.x,-h.y,-h.z), new Vector3(-h.x,-h.y,h.z), new Vector3(-h.x,h.y,h.z), new Vector3(-h.x,h.y,-h.z) },
                    new[] { new Vector3(h.x,-h.y,h.z), new Vector3(h.x,-h.y,-h.z), new Vector3(h.x,h.y,-h.z), new Vector3(h.x,h.y,h.z) },
                    new[] { new Vector3(-h.x,h.y,h.z), new Vector3(h.x,h.y,h.z), new Vector3(h.x,h.y,-h.z), new Vector3(-h.x,h.y,-h.z) },
                    new[] { new Vector3(-h.x,-h.y,-h.z), new Vector3(h.x,-h.y,-h.z), new Vector3(h.x,-h.y,h.z), new Vector3(-h.x,-h.y,h.z) },
                };
                for (int f = 0; f < 6; f++)
                    AddQuad(center + q[f][0], center + q[f][1], center + q[f][2], center + q[f][3], Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                _ = bevel;
            }

            public void AddBeam(Vector3 a, Vector3 b, float thickX, float heightY)
            {
                Vector3 d = b - a;
                float len = d.magnitude;
                if (len < 0.0005f) return;
                Quaternion rot = Quaternion.LookRotation(d / len, Vector3.up);
                Vector3 center = (a + b) * 0.5f;
                Vector3 h = new Vector3(thickX, heightY, len) * 0.5f;
                Vector3[][] q =
                {
                    new[] { new Vector3(-h.x,-h.y,h.z), new Vector3(h.x,-h.y,h.z), new Vector3(h.x,h.y,h.z), new Vector3(-h.x,h.y,h.z) },
                    new[] { new Vector3(h.x,-h.y,-h.z), new Vector3(-h.x,-h.y,-h.z), new Vector3(-h.x,h.y,-h.z), new Vector3(h.x,h.y,-h.z) },
                    new[] { new Vector3(-h.x,-h.y,-h.z), new Vector3(-h.x,-h.y,h.z), new Vector3(-h.x,h.y,h.z), new Vector3(-h.x,h.y,-h.z) },
                    new[] { new Vector3(h.x,-h.y,h.z), new Vector3(h.x,-h.y,-h.z), new Vector3(h.x,h.y,-h.z), new Vector3(h.x,h.y,h.z) },
                    new[] { new Vector3(-h.x,h.y,h.z), new Vector3(h.x,h.y,h.z), new Vector3(h.x,h.y,-h.z), new Vector3(-h.x,h.y,-h.z) },
                    new[] { new Vector3(-h.x,-h.y,-h.z), new Vector3(h.x,-h.y,-h.z), new Vector3(h.x,-h.y,h.z), new Vector3(-h.x,-h.y,h.z) },
                };
                for (int f = 0; f < 6; f++)
                    AddQuad(center + rot * q[f][0], center + rot * q[f][1], center + rot * q[f][2], center + rot * q[f][3], Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            }

            public Mesh ToMesh(string name, bool smoothByAngle)
            {
                var m = new Mesh { name = name };
                m.SetVertices(v);
                m.SetNormals(n);
                m.SetUVs(0, uv);
                m.SetTriangles(t, 0);
                if (!smoothByAngle) m.RecalculateNormals();
                m.RecalculateBounds();
                m.RecalculateTangents();
                return m;
            }
        }
    }
}
