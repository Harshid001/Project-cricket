using System;
using System.Collections.Generic;
using System.IO;
using CricketArena.Stadium;
using CricketArena.Visuals;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CricketArena.EditorTools
{
    /// <summary>
    /// Phase 3 AAA Stadium, Turf, Pitch, Boundary & Crowd Builder.
    /// Upgrades Pitch, Grass, InnerCircle, BoundaryRope, Sightscreens, Stands, Roof,
    /// Pavilion, Media/Commentary Boxes, Jumbo Scoreboards, Floodlight Towers, Exterior
    /// Environment, GPU-instanced Spectators, and 3D Grass Tufts while strictly preserving
    /// every gameplay object name, collider, physics layer, anchor, and script reference.
    /// </summary>
    public static class CricketStadiumArchitectureBuilder
    {
        public const string GeneratedRoot = "Assets/CricketArena/Generated";
        public const string MaterialFolder = GeneratedRoot + "/Materials";
        public const string MeshContainerPath = GeneratedRoot + "/StadiumArchitectureMeshes.asset";

        [MenuItem("Tools/Cricket Arena/Phase 3 - Build AAA Stadium, Turf & Crowd")]
        public static void BuildAllScenes()
        {
            CricketPbrTextureGenerator.GenerateAll(false);
            CricketGraphicsFoundationBuilder.EnsureMaterials();
            EnsurePhase3Materials();

            foreach (string path in new[]
            {
                "Assets/CricketArena/Scenes/Stadium.unity",
                "Assets/CricketArena/Scenes/CricketPrototypeStadium.unity"
            })
            {
                if (!File.Exists(path)) continue;
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                BuildForScene(scene);
                CricketGraphicsFoundationBuilder.ApplyToScene(scene);
                EditorSceneManager.SaveScene(scene, path);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[CricketStadiumArchitectureBuilder] Phase 3 AAA Stadium, Turf & Crowd build complete.");
        }

        public static void BuildForScene(Scene scene)
        {
            GameObject stadiumObj = FindRoot(scene, "Stadium");
            if (stadiumObj == null)
            {
                Debug.LogWarning("[CricketStadiumArchitectureBuilder] No 'Stadium' root in scene " + scene.name);
                return;
            }

            EnsureFolder(GeneratedRoot);
            EnsureFolder(MaterialFolder);
            EnsurePhase3Materials();

            // 1. Upgrade Turf ("Grass") and Clay Pitch ("Pitch") materials & subtle surface quality
            UpgradeTurfAndPitch(stadiumObj.transform);

            // 2. Cleanly suppress legacy low-detail stadium architecture & primitive block crowds
            DisableLegacyVisuals(stadiumObj.transform);

            // 3. Build procedural AAA stadium architecture meshes saved into persistent asset container
            Transform archRoot = RecreateChild(stadiumObj.transform, "AAA_Architecture");
            var meshAssets = new List<Mesh>();

            BuildBoundaryAndTrack(archRoot, meshAssets);
            BuildMultiTierBowlAndSeats(archRoot, meshAssets);
            BuildSculptedRoofAndTrusses(archRoot, meshAssets);
            BuildPavilionAndMediaComplex(archRoot, meshAssets);
            BuildSightscreensAndBroadcastPlatforms(archRoot, meshAssets);
            BuildScoreboardsAndLedRibbons(archRoot, stadiumObj, meshAssets);
            BuildExteriorEnvironment(archRoot, meshAssets);
            BuildConcourseAndTunnelLights(archRoot);

            // 4. Upgrade Floodlights into 4 towering multi-fixture international pylons + roof pods
            BuildInternationalFloodlights(stadiumObj.transform, meshAssets);

            // Save all generated meshes into scene-specific persistent asset container
            string meshAssetPath = GeneratedRoot + $"/StadiumMeshes_{scene.name}.asset";
            SaveMeshContainer(meshAssetPath, meshAssets);

            // 5. Attach & rebuild GPU-instanced Crowd & 3D Grass Blade Renderers
            StadiumCrowdRenderer crowdRenderer = GetOrAddComponent<StadiumCrowdRenderer>(stadiumObj);
            crowdRenderer.RebuildCrowdData();

            CricketGrassRenderer grassRenderer = GetOrAddComponent<CricketGrassRenderer>(stadiumObj);
            grassRenderer.SetQualityTuning(1.0f, 52f);

            EditorUtility.SetDirty(stadiumObj);
        }

        // ------------------------------------------------------------------ Materials

        public static void EnsurePhase3Materials()
        {
            EnsureFolder(MaterialFolder);

            // 1. Outfield Turf shader material
            Shader turfShader = Shader.Find("Cricket/TurfOutfield") ?? Shader.Find("Universal Render Pipeline/Lit");
            Material turfMat = GetOrCreateMat(MaterialFolder + "/TurfOutfield.mat", turfShader);
            SetTex(turfMat, "_BaseMap", "Grass_Albedo.png");
            SetTex(turfMat, "_BumpMap", "Grass_Normal.png");
            SetFloat(turfMat, "_BumpScale", 0.90f);
            SetFloat(turfMat, "_StripeWidth", 6.2f);
            SetFloat(turfMat, "_StripeContrast", 0.145f);
            SetFloat(turfMat, "_CrossStripeStrength", 0.032f);
            SetColor(turfMat, "_LushColor", new Color(0.84f, 0.95f, 0.78f));
            SetColor(turfMat, "_DryPatchColor", new Color(0.96f, 0.89f, 0.62f));
            SetColor(turfMat, "_BacklitColor", new Color(0.42f, 0.64f, 0.18f));
            SetFloat(turfMat, "_BacklitStrength", 0.18f);
            SetFloat(turfMat, "_DetailScale", 0.19f);
            SetFloat(turfMat, "_DetailScale2", 0.043f);
            SetFloat(turfMat, "_WearStrength", 0.18f);
            EditorUtility.SetDirty(turfMat);

            // 2. Clay Pitch shader material
            Shader pitchShader = Shader.Find("Cricket/PitchSurface") ?? Shader.Find("Universal Render Pipeline/Lit");
            Material pitchMat = GetOrCreateMat(MaterialFolder + "/PitchPBR.mat", pitchShader);
            SetTex(pitchMat, "_BaseMap", "Pitch_Albedo.png");
            SetTex(pitchMat, "_BumpMap", "Pitch_Normal.png");
            SetTex(pitchMat, "_MaskMap", "Pitch_Mask.png");
            SetColor(pitchMat, "_BaseColor", new Color(0.96f, 0.94f, 0.90f));
            SetFloat(pitchMat, "_BumpScale", 1.35f);
            SetFloat(pitchMat, "_CrackDarkening", 0.22f);
            SetFloat(pitchMat, "_FootmarkDarkening", 0.26f);
            SetFloat(pitchMat, "_BaseSmoothness", 0.13f);
            SetFloat(pitchMat, "_EdgeGrassBlend", 0.74f);
            SetColor(pitchMat, "_EdgeTurfColor", new Color(0.14f, 0.29f, 0.08f));
            EditorUtility.SetDirty(pitchMat);

            // 3. Perimeter LED Boards & Upper Ribbon LEDs
            Shader ledShader = Shader.Find("Cricket/LedBoard") ?? Shader.Find("Universal Render Pipeline/Unlit");
            Material ledPerim = GetOrCreateMat(MaterialFolder + "/LedPerimeter.mat", ledShader);
            SetTex(ledPerim, "_BaseMap", "SponsorAtlas_Albedo.png");
            SetColor(ledPerim, "_BaseColor", Color.white);
            SetColor(ledPerim, "_EmissionColor", Color.white);
            SetFloat(ledPerim, "_DayEmission", 1.28f);
            SetFloat(ledPerim, "_NightEmission", 2.35f);
            SetFloat(ledPerim, "_ScrollSpeed", 0.018f);
            SetFloat(ledPerim, "_PanelIndex", 0f);
            SetFloat(ledPerim, "_PanelCount", 1f);
            SetFloat(ledPerim, "_PixelDensityU", 320f);
            SetFloat(ledPerim, "_PixelDensityV", 48f);
            SetFloat(ledPerim, "_PixelMaskStrength", 0.26f);
            EditorUtility.SetDirty(ledPerim);

            Material ledRibbon = GetOrCreateMat(MaterialFolder + "/LedRibbon.mat", ledShader);
            SetTex(ledRibbon, "_BaseMap", "SponsorAtlas_Albedo.png");
            SetColor(ledRibbon, "_BaseColor", new Color(0.92f, 0.96f, 1.0f));
            SetColor(ledRibbon, "_EmissionColor", Color.white);
            SetFloat(ledRibbon, "_DayEmission", 1.15f);
            SetFloat(ledRibbon, "_NightEmission", 2.0f);
            SetFloat(ledRibbon, "_ScrollSpeed", -0.012f);
            SetFloat(ledRibbon, "_PanelCount", 1f);
            SetFloat(ledRibbon, "_PixelDensityU", 420f);
            SetFloat(ledRibbon, "_PixelDensityV", 32f);
            SetFloat(ledRibbon, "_PixelMaskStrength", 0.22f);
            EditorUtility.SetDirty(ledRibbon);

            // 4. Architectural Lit materials (Teal seats, Slate seats, Gold seats, Dark Asphalt, Glass, Wood Timber, Foilage, Horizon)
            CreateSimpleLit(MaterialFolder + "/SeatTeal.mat", new Color(0.06f, 0.34f, 0.38f), 0.0f, 0.36f, null, null, Vector2.one);
            CreateSimpleLit(MaterialFolder + "/SeatSlate.mat", new Color(0.14f, 0.17f, 0.22f), 0.0f, 0.32f, null, null, Vector2.one);
            CreateSimpleLit(MaterialFolder + "/SeatGold.mat", new Color(0.76f, 0.56f, 0.14f), 0.0f, 0.36f, null, null, Vector2.one);
            CreateSimpleLit(MaterialFolder + "/TrackAsphalt.mat", new Color(0.18f, 0.19f, 0.21f), 0f, 0.18f, "Concrete_Albedo.png", "Concrete_Normal.png", new Vector2(18f, 18f));
            CreateSimpleLit(MaterialFolder + "/DarkConcrete.mat", new Color(0.44f, 0.46f, 0.49f), 0f, 0.14f, "Concrete_Albedo.png", "Concrete_Normal.png", new Vector2(14f, 14f));
            CreateSimpleLit(MaterialFolder + "/PavilionStone.mat", new Color(0.72f, 0.71f, 0.68f), 0f, 0.18f, "Concrete_Albedo.png", "Concrete_Normal.png", new Vector2(8f, 8f));
            CreateSimpleLit(MaterialFolder + "/PavilionTimber.mat", new Color(0.48f, 0.33f, 0.19f), 0f, 0.28f, "Willow_Albedo.png", "Willow_Normal.png", new Vector2(6f, 2f));
            CreateSimpleLit(MaterialFolder + "/WhitePaint.mat", new Color(0.92f, 0.93f, 0.92f), 0f, 0.10f, null, null, Vector2.one);
            CreateSimpleLit(MaterialFolder + "/ExteriorGround.mat", new Color(0.11f, 0.16f, 0.09f), 0f, 0.06f, null, null, Vector2.one);
            CreateSimpleLit(MaterialFolder + "/SkylineTower.mat", new Color(0.20f, 0.24f, 0.30f), 0.25f, 0.42f, null, null, Vector2.one);
            CreateSimpleLit(MaterialFolder + "/ParkFoliage.mat", new Color(0.11f, 0.24f, 0.09f), 0f, 0.08f, null, null, Vector2.one);

            // Glass with clean sky & field reflection
            Material glass = CreateSimpleLit(MaterialFolder + "/TintedGlass.mat", new Color(0.11f, 0.18f, 0.24f), 0.18f, 0.90f, null, null, Vector2.one);
            glass.SetFloat("_EnvironmentReflections", 1f);
            EditorUtility.SetDirty(glass);

            // Emissive warm interior glow for dressing-room / commentary / vomitory concourses
            Material warmInterior = CreateSimpleLit(MaterialFolder + "/InteriorGlow.mat", new Color(0.24f, 0.21f, 0.16f), 0f, 0.2f, null, null, Vector2.one);
            warmInterior.EnableKeyword("_EMISSION");
            warmInterior.SetColor("_EmissionColor", new Color(1.35f, 1.05f, 0.65f));
            EditorUtility.SetDirty(warmInterior);

            // Boundary cushion alternating sponsor colors
            CreateSimpleLit(MaterialFolder + "/CushionTeal.mat", new Color(0.06f, 0.36f, 0.40f), 0f, 0.34f, "LeatherPad_Albedo.png", "LeatherPad_Normal.png", new Vector2(2f, 1f));
            CreateSimpleLit(MaterialFolder + "/CushionGold.mat", new Color(0.80f, 0.60f, 0.14f), 0f, 0.34f, "LeatherPad_Albedo.png", "LeatherPad_Normal.png", new Vector2(2f, 1f));
        }

        // ------------------------------------------------------------------ Turf, Pitch & Legacy Cleanup

        private static void UpgradeTurfAndPitch(Transform stadium)
        {
            Material turfMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/TurfOutfield.mat");
            Material pitchMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/PitchPBR.mat");
            Material whitePaint = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/WhitePaint.mat");

            Transform grass = stadium.Find("Grass");
            if (grass != null)
            {
                Renderer r = grass.GetComponent<Renderer>();
                if (r != null && turfMat != null) r.sharedMaterial = turfMat;
            }

            Transform pitch = stadium.Find("Pitch");
            if (pitch != null)
            {
                Renderer r = pitch.GetComponent<Renderer>();
                if (r != null && pitchMat != null) r.sharedMaterial = pitchMat;
            }

            // Upgrade InnerCircle markers so they are crisp flush white turf chalk discs (not dark floating boxes)
            Transform innerCircle = stadium.Find("InnerCircle");
            if (innerCircle != null && whitePaint != null)
            {
                foreach (Transform child in innerCircle)
                {
                    Vector3 p = child.localPosition;
                    child.localPosition = new Vector3(p.x, 0.008f, p.z);
                    child.localScale = new Vector3(0.26f, 0.008f, 0.26f);
                    Renderer r = child.GetComponent<Renderer>();
                    if (r != null)
                    {
                        r.sharedMaterial = whitePaint;
                        r.shadowCastingMode = ShadowCastingMode.Off;
                    }
                }
            }
        }

        private static void DisableLegacyVisuals(Transform stadium)
        {
            string[] legacyPaths =
            {
                "Stands",
                "Covered Stand Roof",
                "Stand Columns",
                "Roof Support Trusses",
                "Concrete Spectator Aisles",
                "AdvertisingBoards",
                "BoundaryRope",
                "Sightscreen",
                "Crowd",
                "Realistic Architecture",
                "Floodlights"
            };

            // Note: Find all matching top-level children (including multiple Sightscreen objects)
            foreach (Transform child in stadium)
            {
                for (int i = 0; i < legacyPaths.Length; i++)
                {
                    if (!string.Equals(child.name, legacyPaths[i], StringComparison.Ordinal))
                        continue;

                    if (child.name == "Floodlights")
                    {
                        // We will cleanly rebuild Floodlights with AAA pylons while keeping the "Floodlights" parent name
                        continue;
                    }

                    // Disable renderers on legacy visual shells while preserving any Colliders for safety
                    foreach (Renderer r in child.GetComponentsInChildren<Renderer>(true))
                        r.enabled = false;
                    foreach (Light l in child.GetComponentsInChildren<Light>(true))
                        l.enabled = false;
                }
            }
        }

        // ------------------------------------------------------------------ Boundary & Track

        private static void BuildBoundaryAndTrack(Transform root, List<Mesh> meshes)
        {
            Transform parent = CreateChild(root, "BoundaryAndTrack");
            float boundaryR = 68.0f;

            // 1. Continuous braided rope + alternating sponsor Toblerone cushions along r = 68.0m
            var ropeMesh = BuildRingExtrusion("BoundaryRopePBR", boundaryR, 0.048f, 0.048f, 160, 8, false, 0.4f);
            meshes.Add(ropeMesh);
            AddStaticMeshObj(parent, "BoundaryRope_AAA", ropeMesh,
                AssetDatabase.LoadAssetAtPath<Material>(GeneratedRoot + "/BoundaryRope.mat"), true, meshes);

            // Sponsor boundary cushions spaced every ~5.2m around circumference
            var tealBuilder = new MeshAccumulator();
            var goldBuilder = new MeshAccumulator();
            int cushionCount = 64;
            for (int i = 0; i < cushionCount; i++)
            {
                float theta = (i / (float)cushionCount) * Mathf.PI * 2f;
                Vector3 center = new Vector3(Mathf.Cos(theta) * (boundaryR + 0.14f), 0.09f, Mathf.Sin(theta) * (boundaryR + 0.14f));
                Vector3 toCenter = new Vector3(-center.x, 0f, -center.z).normalized;
                Quaternion rot = Quaternion.LookRotation(toCenter, Vector3.up);
                MeshAccumulator target = (i % 2 == 0) ? tealBuilder : goldBuilder;
                target.AddTriangularPrism(center, rot, 1.85f, 0.22f, 0.20f);
            }
            AddStaticMeshObj(parent, "BoundaryCushions_Teal", tealBuilder.ToMesh("BoundaryCushions_Teal"),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/CushionTeal.mat"), true, meshes);
            AddStaticMeshObj(parent, "BoundaryCushions_Gold", goldBuilder.ToMesh("BoundaryCushions_Gold"),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/CushionGold.mat"), true, meshes);

            // 2. Perimeter Apron Track (r = 71.4 to 75.7) + Podium Retaining Wall (r = 75.5)
            Mesh trackMesh = BuildAnnulusDisk("PerimeterTrackMesh", 70.8f, 75.6f, 0.008f, 128);
            AddStaticMeshObj(parent, "PerimeterTrack", trackMesh,
                AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/TrackAsphalt.mat"), false, meshes);

            // 3. Perimeter LED Digital Boards (r = 71.2m, h = 0.92m, gaps at Pavilion tunnel + Sightscreens)
            var ledPanels = new MeshAccumulator();
            var ledHousing = new MeshAccumulator();
            int boardSegments = 96;
            for (int i = 0; i < boardSegments; i++)
            {
                float a0 = (i / (float)boardSegments) * Mathf.PI * 2f;
                float a1 = ((i + 0.96f) / boardSegments) * Mathf.PI * 2f;
                float midDeg = (a0 + a1) * 0.5f * Mathf.Rad2Deg;
                // Keep slim sightline opening at player tunnel (+X = 0 deg) & sightscreens (90 / 270 deg)
                if (Mathf.Abs(Mathf.DeltaAngle(midDeg, 0f)) < 3.5f) continue;

                float rBoard = 71.2f;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * rBoard, 0f, Mathf.Sin(a0) * rBoard);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * rBoard, 0f, Mathf.Sin(a1) * rBoard);
                Vector3 mid = (p0 + p1) * 0.5f;
                Vector3 inward = new Vector3(-mid.x, 0f, -mid.z).normalized;
                float len = Vector3.Distance(p0, p1);
                Quaternion rot = Quaternion.LookRotation(inward, Vector3.up);

                // Cabinet housing & rear support frame
                ledHousing.AddOrientedBox(mid + Vector3.up * 0.45f - inward * 0.14f, rot, new Vector3(len * 1.01f, 0.90f, 0.24f));
                // Glowing inward-facing LED display quad
                ledPanels.AddQuadFacing(mid + Vector3.up * 0.47f + inward * 0.01f, rot, len, 0.82f, new Vector2(i * 0.25f, 0f), new Vector2((i + 1) * 0.25f, 1f));
            }
            AddStaticMeshObj(parent, "PerimeterLedHousing", ledHousing.ToMesh("PerimeterLedHousing"),
                AssetDatabase.LoadAssetAtPath<Material>(GeneratedRoot + "/RoofTruss.mat"), true, meshes);
            GameObject ledObj = AddStaticMeshObj(parent, "PerimeterLedBoards", ledPanels.ToMesh("PerimeterLedBoards"),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/LedPerimeter.mat"), false, meshes);

            // Hook to StadiumLedBoardController later inside BuildScoreboardsAndLedRibbons
            ledObj.tag = "Untagged";
        }

        // ------------------------------------------------------------------ Multi-Tier Bowl & Individual Seats

        private static void BuildMultiTierBowlAndSeats(Transform root, List<Mesh> meshes)
        {
            Transform parent = CreateChild(root, "BowlAndSeating");
            float rx0 = 76.5f, rz0 = 83.5f;
            float rowRise = 0.50f, rowDepth = 0.92f;
            int lowerRows = 16;
            int upperRows = 12;
            float upperBaseY = 12.2f, upperBaseOffset = 10.6f;

            var concreteBowl = new MeshAccumulator();
            var darkConcrete = new MeshAccumulator();
            var metalTrim = new MeshAccumulator();
            var glassRail = new MeshAccumulator();
            var seatTeal = new MeshAccumulator();
            var seatSlate = new MeshAccumulator();
            var seatGold = new MeshAccumulator();

            const int segs = 120;
            for (int i = 0; i < segs; i++)
            {
                float a0 = (i / (float)segs) * Mathf.PI * 2f;
                float a1 = ((i + 1f) / segs) * Mathf.PI * 2f;
                float midDeg = ((a0 + a1) * 0.5f) * Mathf.Rad2Deg;

                bool inSightGap = Mathf.Abs(Mathf.DeltaAngle(midDeg, 90f)) < 11.5f || Mathf.Abs(Mathf.DeltaAngle(midDeg, 270f)) < 11.5f;
                bool inPavilionLower = Mathf.Abs(Mathf.DeltaAngle(midDeg, 0f)) < 7.5f;
                bool inPavilionUpper = Mathf.Abs(Mathf.DeltaAngle(midDeg, 0f)) < 17f;
                bool inMediaUpper = Mathf.Abs(Mathf.DeltaAngle(midDeg, 180f)) < 13f;

                // Lower bowl front podium retaining wall (even past sightscreens so bowl stays enclosed!)
                float wallY = inSightGap ? 1.55f : 1.72f;
                AddArcWall(darkConcrete, a0, a1, rx0 - 1.0f, rz0 - 1.0f, rx0 - 0.1f, rz0 - 0.1f, -0.5f, wallY);

                // Safety glass & steel handrail atop lower bowl front wall (skip pavilion tunnel center)
                if (!inPavilionLower)
                {
                    AddArcWall(glassRail, a0, a1, rx0 - 0.65f, rz0 - 0.65f, rx0 - 0.60f, rz0 - 0.60f, wallY, wallY + 0.85f);
                    AddArcWall(metalTrim, a0, a1, rx0 - 0.66f, rz0 - 0.66f, rx0 - 0.58f, rz0 - 0.58f, wallY + 0.85f, wallY + 0.92f);
                }

                if (!inSightGap && !inPavilionLower)
                {
                    // Stepped Lower Tier Concrete Risers (rows 0..15)
                    for (int r = 0; r < lowerRows; r++)
                    {
                        float rInnerX = rx0 + 0.3f + r * rowDepth;
                        float rInnerZ = rz0 + 0.3f + r * rowDepth;
                        float rOuterX = rInnerX + rowDepth;
                        float rOuterZ = rInnerZ + rowDepth;
                        float yTop = 1.65f + r * rowRise;
                        float yBot = Mathf.Max(0f, yTop - rowRise - 0.12f);

                        // Vomitory portal cut on lower rows 0..4 every 60 deg
                        float aisleDist = Mathf.Abs(((midDeg + 15f) % 30f) - 15f);
                        bool isAisle = aisleDist < 1.25f;
                        bool isVomitoryCut = r <= 4 && aisleDist < 3.4f && (((int)((midDeg + 15f) / 30f)) % 2 == 0);

                        if (isVomitoryCut)
                        {
                            // Vomitory back dark concrete wall + floor ramp
                            if (r == 4)
                                AddArcWall(darkConcrete, a0, a1, rInnerX, rInnerZ, rOuterX + 0.6f, rOuterZ + 0.6f, 0f, yTop + 1.2f);
                            continue;
                        }

                        AddArcStep(concreteBowl, a0, a1, rInnerX, rInnerZ, rOuterX, rOuterZ, yBot, yTop);

                        if (!isAisle && r % 1 == 0)
                        {
                            // Molded stadium bucket seats along the segment (~2 seats per segment -> low poly chamfered L-shape)
                            int seatsInSeg = 2;
                            for (int k = 0; k < seatsInSeg; k++)
                            {
                                float t = a0 + (a1 - a0) * ((k + 0.5f) / seatsInSeg);
                                Vector3 sPos = new Vector3(
                                    Mathf.Cos(t) * (rInnerX + 0.44f),
                                    yTop + 0.04f,
                                    Mathf.Sin(t) * (rInnerZ + 0.44f));
                                Vector3 dir = new Vector3(-sPos.x, 0f, -sPos.z).normalized;
                                Quaternion sRot = Quaternion.LookRotation(dir, Vector3.up);
                                MeshAccumulator target = (r < 4 || r >= 13) ? seatGold : ((i / 4 + k) % 2 == 0 ? seatTeal : seatSlate);
                                target.AddSeatBucket(sPos, sRot);
                            }
                        }
                    }

                    // Lower Tier rear concourse slab + back wall
                    float backRX = rx0 + 0.3f + lowerRows * rowDepth;
                    float backRZ = rz0 + 0.3f + lowerRows * rowDepth;
                    float backY = 1.65f + lowerRows * rowRise;
                    AddArcStep(darkConcrete, a0, a1, backRX, backRZ, backRX + 5.5f, backRZ + 5.5f, backY - 0.5f, backY);
                    AddArcWall(darkConcrete, a0, a1, backRX + 5.5f, backRZ + 5.5f, backRX + 6.4f, backRZ + 6.4f, -0.5f, backY + 5.2f);
                }

                // Concourse Fascia / Upper Deck Ring Slab & Upper Tier (unless sightscreen or pavilion/media cut)
                if (!inSightGap && !inPavilionUpper && !inMediaUpper)
                {
                    float uInX = rx0 + upperBaseOffset - 1.2f;
                    float uInZ = rz0 + upperBaseOffset - 1.2f;
                    // Cantilevered fascia soffit + glass safety parapet
                    AddArcStep(darkConcrete, a0, a1, uInX, uInZ, uInX + 2.0f, uInZ + 2.0f, upperBaseY - 2.0f, upperBaseY);
                    AddArcWall(glassRail, a0, a1, uInX + 0.25f, uInZ + 0.25f, uInX + 0.30f, uInZ + 0.30f, upperBaseY, upperBaseY + 0.90f);
                    AddArcWall(metalTrim, a0, a1, uInX + 0.24f, uInZ + 0.24f, uInX + 0.32f, uInZ + 0.32f, upperBaseY + 0.90f, upperBaseY + 0.97f);

                    for (int r = 0; r < upperRows; r++)
                    {
                        float rInnerX = rx0 + upperBaseOffset + r * rowDepth;
                        float rInnerZ = rz0 + upperBaseOffset + r * rowDepth;
                        float rOuterX = rInnerX + rowDepth;
                        float rOuterZ = rInnerZ + rowDepth;
                        float yTop = upperBaseY + r * rowRise;
                        float yBot = yTop - rowRise - 0.15f;

                        AddArcStep(concreteBowl, a0, a1, rInnerX, rInnerZ, rOuterX, rOuterZ, yBot, yTop);

                        float aisleDist = Mathf.Abs(((midDeg + 15f) % 30f) - 15f);
                        if (aisleDist >= 1.25f)
                        {
                            for (int k = 0; k < 2; k++)
                            {
                                float t = a0 + (a1 - a0) * ((k + 0.5f) / 2f);
                                Vector3 sPos = new Vector3(Mathf.Cos(t) * (rInnerX + 0.44f), yTop + 0.04f, Mathf.Sin(t) * (rInnerZ + 0.44f));
                                Vector3 dir = new Vector3(-sPos.x, 0f, -sPos.z).normalized;
                                Quaternion sRot = Quaternion.LookRotation(dir, Vector3.up);
                                MeshAccumulator target = (r == 0 || r >= upperRows - 2) ? seatGold : ((i / 3 + r) % 2 == 0 ? seatTeal : seatSlate);
                                target.AddSeatBucket(sPos, sRot);
                            }
                        }
                    }
                }

                // Exterior Stadium Architectural Facade Wall & Structural Fins (full 360 around bowl outside)
                float extInX = rx0 + upperBaseOffset + upperRows * rowDepth + 0.8f;
                float extInZ = rz0 + upperBaseOffset + upperRows * rowDepth + 0.8f;
                AddArcWall(darkConcrete, a0, a1, extInX, extInZ, extInX + 1.4f, extInZ + 1.4f, -1.0f, 22.8f);
                if (i % 3 == 0)
                {
                    Vector3 finCenter = new Vector3(Mathf.Cos(a0) * (extInX + 1.7f), 11.0f, Mathf.Sin(a0) * (extInZ + 1.7f));
                    Vector3 radial = new Vector3(finCenter.x, 0f, finCenter.z).normalized;
                    metalTrim.AddOrientedBox(finCenter, Quaternion.LookRotation(radial, Vector3.up), new Vector3(0.55f, 24.0f, 1.4f));
                }
            }

            AddStaticMeshObj(parent, "BowlConcrete", concreteBowl.ToMesh("BowlConcrete"),
                AssetDatabase.LoadAssetAtPath<Material>(GeneratedRoot + "/Concrete.mat"), true, meshes);
            AddStaticMeshObj(parent, "BowlDarkConcrete", darkConcrete.ToMesh("BowlDarkConcrete"),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/DarkConcrete.mat"), true, meshes);
            AddStaticMeshObj(parent, "BowlMetalTrim", metalTrim.ToMesh("BowlMetalTrim"),
                AssetDatabase.LoadAssetAtPath<Material>(GeneratedRoot + "/Metal.mat"), true, meshes);
            AddStaticMeshObj(parent, "BowlSafetyGlass", glassRail.ToMesh("BowlSafetyGlass"),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/TintedGlass.mat"), false, meshes);
            AddStaticMeshObj(parent, "Seats_Teal", seatTeal.ToMesh("Seats_Teal"),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/SeatTeal.mat"), false, meshes);
            AddStaticMeshObj(parent, "Seats_Slate", seatSlate.ToMesh("Seats_Slate"),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/SeatSlate.mat"), false, meshes);
            AddStaticMeshObj(parent, "Seats_Gold", seatGold.ToMesh("Seats_Gold"),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/SeatGold.mat"), false, meshes);
        }

        // ------------------------------------------------------------------ Roof & Trusses

        private static void BuildSculptedRoofAndTrusses(Transform root, List<Mesh> meshes)
        {
            Transform parent = CreateChild(root, "StadiumRoof");
            var cladding = new MeshAccumulator();
            var trusses = new MeshAccumulator();
            var underSoffit = new MeshAccumulator();

            float innerRX = 74.5f, innerRZ = 81.5f;
            float outerRX = 104.5f, outerRZ = 111.5f;
            const int segs = 96;

            for (int i = 0; i < segs; i++)
            {
                float a0 = (i / (float)segs) * Mathf.PI * 2f;
                float a1 = ((i + 1f) / segs) * Mathf.PI * 2f;

                // Subtle architectural wave elevation along the oval
                float wave0 = Mathf.Cos(a0 * 2f) * 1.1f;
                float wave1 = Mathf.Cos(a1 * 2f) * 1.1f;
                float yIn0 = 24.4f + wave0;
                float yIn1 = 24.4f + wave1;
                float yOut0 = 22.8f + wave0 * 0.5f;
                float yOut1 = 22.8f + wave1 * 0.5f;

                Vector3 pIn0 = new Vector3(Mathf.Cos(a0) * innerRX, yIn0, Mathf.Sin(a0) * innerRZ);
                Vector3 pIn1 = new Vector3(Mathf.Cos(a1) * innerRX, yIn1, Mathf.Sin(a1) * innerRZ);
                Vector3 pOut0 = new Vector3(Mathf.Cos(a0) * outerRX, yOut0, Mathf.Sin(a0) * outerRZ);
                Vector3 pOut1 = new Vector3(Mathf.Cos(a1) * outerRX, yOut1, Mathf.Sin(a1) * outerRZ);

                // Upper corrugated roof deck (UPWARD +Y)
                cladding.AddQuadPoints(pIn0 + Vector3.up * 0.35f, pIn1 + Vector3.up * 0.35f, pOut1 + Vector3.up * 0.35f, pOut0 + Vector3.up * 0.35f);
                // Underside acoustic ceiling liner (DOWNWARD -Y)
                underSoffit.AddQuadPoints(pOut0, pOut1, pIn1, pIn0);
                // Inner tension fascia ring edge (INWARD toward pitch)
                trusses.AddQuadPoints(pIn1, pIn1 + Vector3.up * 0.85f, pIn0 + Vector3.up * 0.85f, pIn0);

                // Radial space-frame truss ribs & compression backstays every 3 segments (32 radial bays)
                if (i % 3 == 0)
                {
                    Vector3 radialDir = new Vector3(pIn0.x - pOut0.x, 0f, pIn0.z - pOut0.z).normalized;
                    Vector3 tang = Vector3.Cross(Vector3.up, radialDir);
                    Vector3 topMid = (pIn0 + pOut0) * 0.5f;
                    Vector3 lowMid = topMid - Vector3.up * 1.45f;
                    float span = Vector3.Distance(pIn0, pOut0);
                    Quaternion spanRot = Quaternion.LookRotation((pIn0 - pOut0).normalized, Vector3.up);

                    // Top chord, bottom chord, inner nose diagonal, outer compression column
                    trusses.AddOrientedBox(topMid, spanRot, new Vector3(0.36f, 0.38f, span));
                    trusses.AddOrientedBox(lowMid + Vector3.up * 0.35f, spanRot, new Vector3(0.32f, 0.34f, span * 0.92f));
                    trusses.AddBeamBetween(pOut0 + Vector3.down * 1.4f, pIn0, 0.24f);
                    trusses.AddBeamBetween((pIn0 + pOut0) * 0.5f + Vector3.down * 1.3f, pIn0, 0.22f);
                    trusses.AddBeamBetween(pOut0 + Vector3.down * 1.4f, (pIn0 + pOut0) * 0.5f, 0.22f);

                    // Exterior structural compression pier down to ground
                    Vector3 pierBase = new Vector3(pOut0.x * 0.985f, -0.5f, pOut0.z * 0.985f);
                    trusses.AddBeamBetween(pierBase, pOut0 + Vector3.down * 0.4f, 0.52f);
                    trusses.AddBeamBetween(pierBase, topMid - radialDir * 5.0f + Vector3.down * 1.2f, 0.30f);
                    _ = tang;
                }
            }

            AddStaticMeshObj(parent, "RoofCladdingShell", cladding.ToMesh("RoofCladdingShell"),
                AssetDatabase.LoadAssetAtPath<Material>(GeneratedRoot + "/RoofMetal.mat"), true, meshes);
            AddStaticMeshObj(parent, "RoofSpaceTrusses", trusses.ToMesh("RoofSpaceTrusses"),
                AssetDatabase.LoadAssetAtPath<Material>(GeneratedRoot + "/RoofTruss.mat"), true, meshes);
            AddStaticMeshObj(parent, "RoofUndersideSoffit", underSoffit.ToMesh("RoofUndersideSoffit"),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/PavilionStone.mat"), true, meshes);
        }

        // ------------------------------------------------------------------ Pavilion, Dressing Rooms & Media Boxes

        private static void BuildPavilionAndMediaComplex(Transform root, List<Mesh> meshes)
        {
            Transform parent = CreateChild(root, "PavilionAndMedia");
            var stone = new MeshAccumulator();
            var timber = new MeshAccumulator();
            var steel = new MeshAccumulator();
            var glass = new MeshAccumulator();
            var interior = new MeshAccumulator();

            // EAST PAVILION (+X side, centered at x = +87m, facing -X onto the field)
            Vector3 pavCenter = new Vector3(87.5f, 0f, 0f);
            Quaternion pavRot = Quaternion.LookRotation(Vector3.left, Vector3.up);

            // Ground level Player Dressing Room facade + central Player Field Tunnel
            stone.AddOrientedBox(pavCenter + new Vector3(5.5f, 2.2f, -11.5f), pavRot, new Vector3(13.5f, 4.4f, 11.0f));
            stone.AddOrientedBox(pavCenter + new Vector3(5.5f, 2.2f, 11.5f), pavRot, new Vector3(13.5f, 4.4f, 11.0f));
            // Dark tunnel recess & warm interior glow ceiling at center (Player Entrance)
            stone.AddOrientedBox(pavCenter + new Vector3(8.5f, 2.2f, 0f), pavRot, new Vector3(8.5f, 4.4f, 4.5f));
            interior.AddOrientedBox(pavCenter + new Vector3(2.8f, 3.3f, 0f), pavRot, new Vector3(5.6f, 0.25f, 4.2f));
            // Timber dugout / team viewing balconies (Level 1: y = 4.5..9.5)
            timber.AddOrientedBox(pavCenter + new Vector3(-2.5f, 4.45f, 0f), pavRot, new Vector3(32.0f, 0.42f, 5.2f));
            glass.AddOrientedBox(pavCenter + new Vector3(-4.8f, 5.15f, 0f), pavRot, new Vector3(31.6f, 1.05f, 0.08f));
            // Dressing Room glazed front + interior lighting backdrop
            interior.AddOrientedBox(pavCenter + new Vector3(3.2f, 6.8f, 0f), pavRot, new Vector3(29.0f, 3.9f, 1.2f));
            glass.AddOrientedBox(pavCenter + new Vector3(1.2f, 6.8f, 0f), pavRot, new Vector3(29.8f, 4.2f, 0.14f));
            stone.AddOrientedBox(pavCenter + new Vector3(5.5f, 7.0f, 0f), pavRot, new Vector3(34.0f, 4.8f, 11.5f));
            // Mullions across pavilion glass
            for (int m = -4; m <= 4; m++)
                steel.AddOrientedBox(pavCenter + new Vector3(1.05f, 6.8f, m * 3.5f), pavRot, new Vector3(0.18f, 4.4f, 0.22f));

            // Level 2 VIP / Match Referee Suites (y = 9.5..15.0)
            timber.AddOrientedBox(pavCenter + new Vector3(-1.2f, 9.5f, 0f), pavRot, new Vector3(34.0f, 0.42f, 6.4f));
            glass.AddOrientedBox(pavCenter + new Vector3(-3.9f, 10.2f, 0f), pavRot, new Vector3(33.4f, 1.05f, 0.08f));
            interior.AddOrientedBox(pavCenter + new Vector3(4.2f, 12.0f, 0f), pavRot, new Vector3(30.0f, 4.0f, 1.2f));
            glass.AddOrientedBox(pavCenter + new Vector3(2.2f, 12.0f, 0f), pavRot, new Vector3(30.6f, 4.2f, 0.14f));
            stone.AddOrientedBox(pavCenter + new Vector3(6.8f, 12.2f, 0f), pavRot, new Vector3(35.0f, 5.2f, 12.0f));
            // Cantilevered Pavilion roof canopy
            steel.AddOrientedBox(pavCenter + new Vector3(0.5f, 15.2f, 0f), pavRot, new Vector3(36.8f, 0.65f, 15.5f));

            // WEST COMMENTARY & MEDIA POD (-X side, upper deck at x = -89m, y = 12.5..20.5)
            Vector3 mediaCenter = new Vector3(-89.5f, 0f, 0f);
            Quaternion mediaRot = Quaternion.LookRotation(Vector3.right, Vector3.up);
            stone.AddOrientedBox(mediaCenter + new Vector3(-4.0f, 15.8f, 0f), mediaRot, new Vector3(26.0f, 7.2f, 9.0f));
            glass.AddOrientedBox(mediaCenter + new Vector3(0.8f, 15.6f, 0f), mediaRot * Quaternion.Euler(11f, 0f, 0f), new Vector3(23.5f, 4.2f, 0.15f));
            interior.AddOrientedBox(mediaCenter + new Vector3(-0.6f, 15.6f, 0f), mediaRot, new Vector3(22.5f, 3.6f, 0.8f));
            for (int m = -3; m <= 3; m++)
                steel.AddOrientedBox(mediaCenter + new Vector3(0.95f, 15.6f, m * 3.8f), mediaRot, new Vector3(0.20f, 4.5f, 0.25f));
            // Roof canopy & broadcast microwave dish mast
            steel.AddOrientedBox(mediaCenter + new Vector3(0.2f, 19.6f, 0f), mediaRot, new Vector3(28.0f, 0.55f, 11.5f));
            steel.AddOrientedBox(mediaCenter + new Vector3(-2.0f, 21.8f, 0f), mediaRot, new Vector3(0.22f, 4.2f, 0.22f));

            AddStaticMeshObj(parent, "PavilionStone", stone.ToMesh("PavilionStone"),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/PavilionStone.mat"), true, meshes);
            AddStaticMeshObj(parent, "PavilionTimber", timber.ToMesh("PavilionTimber"),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/PavilionTimber.mat"), true, meshes);
            AddStaticMeshObj(parent, "PavilionSteel", steel.ToMesh("PavilionSteel"),
                AssetDatabase.LoadAssetAtPath<Material>(GeneratedRoot + "/RoofTruss.mat"), true, meshes);
            AddStaticMeshObj(parent, "PavilionGlass", glass.ToMesh("PavilionGlass"),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/TintedGlass.mat"), false, meshes);
            AddStaticMeshObj(parent, "PavilionInteriorGlow", interior.ToMesh("PavilionInteriorGlow"),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/InteriorGlow.mat"), false, meshes);
        }

        // ------------------------------------------------------------------ Sightscreens & Broadcast Platforms

        private static void BuildSightscreensAndBroadcastPlatforms(Transform root, List<Mesh> meshes)
        {
            Transform parent = CreateChild(root, "SightscreensAndCameras");
            var screenFace = new MeshAccumulator();
            var screenFrame = new MeshAccumulator();
            var camRig = new MeshAccumulator();

            // North (+Z) & South (-Z) Louvered Sightscreens at z = +-78.2m
            foreach (float signZ in new[] { 1f, -1f })
            {
                Vector3 center = new Vector3(0f, 0f, signZ * 78.2f);
                Quaternion rot = Quaternion.LookRotation(new Vector3(0f, 0f, -signZ), Vector3.up);

                // Steel wheeled base & rear X-braced A-frames
                screenFrame.AddOrientedBox(center + new Vector3(0f, 0.35f, -signZ * 0.9f), rot, new Vector3(17.4f, 0.55f, 2.2f));
                for (float sx = -7.2f; sx <= 7.21f; sx += 3.6f)
                {
                    screenFrame.AddOrientedBox(center + new Vector3(sx, 5.2f, signZ * 0.65f), rot, new Vector3(0.32f, 9.6f, 0.42f));
                    screenFrame.AddBeamBetween(
                        center + new Vector3(sx, 0.6f, signZ * 1.9f),
                        center + new Vector3(sx, 9.2f, signZ * 0.5f), 0.20f);
                }
                // Dark border vertical baffles on edges
                screenFrame.AddOrientedBox(center + new Vector3(-8.55f, 5.2f, 0f), rot, new Vector3(0.85f, 9.4f, 0.45f));
                screenFrame.AddOrientedBox(center + new Vector3(8.55f, 5.2f, 0f), rot, new Vector3(0.85f, 9.4f, 0.45f));
                screenFrame.AddOrientedBox(center + new Vector3(0f, 9.75f, 0f), rot, new Vector3(17.9f, 0.55f, 0.45f));

                // Louvered crisp off-white slats (7 horizontal louver planks)
                for (int s = 0; s < 10; s++)
                {
                    float sy = 1.15f + s * 0.85f;
                    screenFace.AddOrientedBox(center + new Vector3(0f, sy, -signZ * 0.04f), rot, new Vector3(16.2f, 0.80f, 0.16f));
                }
            }

            // Broadcast Field Camera Gantries (4 strategic field positions outside rope r = 72.5m)
            Vector2[] camAngles = { new Vector2(18f, 3.8f), new Vector2(162f, 3.8f), new Vector2(205f, 3.2f), new Vector2(335f, 3.2f) };
            foreach (var cfg in camAngles)
            {
                float rad = cfg.x * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(rad) * 72.8f, 0f, Mathf.Sin(rad) * 72.8f);
                Vector3 inward = new Vector3(-pos.x, 0f, -pos.z).normalized;
                Quaternion rot = Quaternion.LookRotation(inward, Vector3.up);
                // Railing scaffold tower + broadcast box lens camera
                camRig.AddOrientedBox(pos + Vector3.up * (cfg.y * 0.5f), rot, new Vector3(1.8f, cfg.y, 1.4f));
                camRig.AddOrientedBox(pos + Vector3.up * (cfg.y + 0.35f) + inward * 0.25f, rot, new Vector3(0.45f, 0.38f, 0.95f));
                camRig.AddOrientedBox(pos + Vector3.up * (cfg.y + 0.35f) + inward * 0.95f, rot, new Vector3(0.24f, 0.24f, 0.55f));
            }

            AddStaticMeshObj(parent, "SightscreenFace", screenFace.ToMesh("SightscreenFace"),
                AssetDatabase.LoadAssetAtPath<Material>(GeneratedRoot + "/Sightscreen.mat"), true, meshes);
            AddStaticMeshObj(parent, "SightscreenFrame", screenFrame.ToMesh("SightscreenFrame"),
                AssetDatabase.LoadAssetAtPath<Material>(GeneratedRoot + "/RoofTruss.mat"), true, meshes);
            AddStaticMeshObj(parent, "BroadcastCameraPlatforms", camRig.ToMesh("BroadcastCameraPlatforms"),
                AssetDatabase.LoadAssetAtPath<Material>(GeneratedRoot + "/Metal.mat"), true, meshes);
        }

        // ------------------------------------------------------------------ Scoreboards & LED Ribbons

        private static void BuildScoreboardsAndLedRibbons(Transform root, GameObject stadiumObj, List<Mesh> meshes)
        {
            Transform parent = CreateChild(root, "ScoreboardsAndRibbons");
            var ribbonMesh = new MeshAccumulator();
            const int segs = 96;
            for (int i = 0; i < segs; i++)
            {
                float a0 = (i / (float)segs) * Mathf.PI * 2f;
                float a1 = ((i + 1f) / segs) * Mathf.PI * 2f;
                float deg = (a0 + a1) * 0.5f * Mathf.Rad2Deg;
                if (Mathf.Abs(Mathf.DeltaAngle(deg, 90f)) < 12f || Mathf.Abs(Mathf.DeltaAngle(deg, 270f)) < 12f) continue;
                if (Mathf.Abs(Mathf.DeltaAngle(deg, 0f)) < 17f || Mathf.Abs(Mathf.DeltaAngle(deg, 180f)) < 13f) continue;

                float rx = 86.2f, rz = 93.2f;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * rx, 10.6f, Mathf.Sin(a0) * rz);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * rx, 10.6f, Mathf.Sin(a1) * rz);
                Vector3 mid = (p0 + p1) * 0.5f;
                Vector3 inward = new Vector3(-mid.x, 0f, -mid.z).normalized;
                float len = Vector3.Distance(p0, p1);
                Quaternion rot = Quaternion.LookRotation(inward, Vector3.up);
                ribbonMesh.AddQuadFacing(mid, rot, len * 1.01f, 1.35f, new Vector2(i * 0.25f, 0f), new Vector2((i + 1) * 0.25f, 1f));
            }
            GameObject ribbonObj = AddStaticMeshObj(parent, "UpperBowlLedRibbon", ribbonMesh.ToMesh("UpperBowlLedRibbon"),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/LedRibbon.mat"), false, meshes);

            // Architectural mullions at sightscreen / pavilion ribbon gaps so LED words never end abruptly on bare concrete
            var mullionAccum = new MeshAccumulator();
            foreach (float edgeDeg in new[] { 78f, 102f, 258f, 282f, 17f, 343f, 167f, 193f })
            {
                float rad = edgeDeg * Mathf.Deg2Rad;
                Vector3 mPos = new Vector3(Mathf.Cos(rad) * 86.0f, 10.6f, Mathf.Sin(rad) * 93.0f);
                Vector3 mIn = new Vector3(-mPos.x, 0f, -mPos.z).normalized;
                mullionAccum.AddOrientedBox(mPos, Quaternion.LookRotation(mIn, Vector3.up), new Vector3(0.75f, 1.65f, 0.65f));
            }
            AddStaticMeshObj(parent, "RibbonEndPillars", mullionAccum.ToMesh("RibbonEndPillars"),
                AssetDatabase.LoadAssetAtPath<Material>(GeneratedRoot + "/RoofTruss.mat"), true, meshes);

            // Hook Perimeter LED + Upper Ribbon to StadiumLedBoardController
            GameObject perimObj = root.Find("BoundaryAndTrack/PerimeterLedBoards")?.gameObject;
            var ledList = new List<Renderer>();
            if (perimObj != null) ledList.Add(perimObj.GetComponent<Renderer>());
            if (ribbonObj != null) ledList.Add(ribbonObj.GetComponent<Renderer>());

            StadiumLedBoardController ledCtrl = GetOrAddComponent<StadiumLedBoardController>(stadiumObj);
            ledCtrl.ConfigureBoards(ledList.ToArray());

            // TWO JUMBO SCOREBOARDS (North-East theta = 62 deg & South-West theta = 242 deg)
            var frameAccum = new MeshAccumulator();
            var screenRenderers = new List<Renderer>();
            float[] sbAngles = { 62f, 242f };

            for (int s = 0; s < sbAngles.Length; s++)
            {
                float rad = sbAngles[s] * Mathf.Deg2Rad;
                Vector3 basePos = new Vector3(Mathf.Cos(rad) * 89.0f, 18.0f, Mathf.Sin(rad) * 96.0f);
                Vector3 inward = new Vector3(-basePos.x, 0f, -basePos.z).normalized;
                Quaternion rot = Quaternion.LookRotation(inward, Vector3.up);

                // Steel bezel cabinet & support piers
                frameAccum.AddOrientedBox(basePos + Vector3.up * 3.8f - inward * 0.35f, rot, new Vector3(17.2f, 8.6f, 0.72f));
                frameAccum.AddOrientedBox(basePos + new Vector3(0f, 1.5f, 0f) - inward * 0.55f + Vector3.Cross(inward, Vector3.up) * 5.2f, rot, new Vector3(0.65f, 5.2f, 0.65f));
                frameAccum.AddOrientedBox(basePos + new Vector3(0f, 1.5f, 0f) - inward * 0.55f - Vector3.Cross(inward, Vector3.up) * 5.2f, rot, new Vector3(0.65f, 5.2f, 0.65f));

                var screenAccum = new MeshAccumulator();
                screenAccum.AddQuadFacing(basePos + Vector3.up * 3.8f + inward * 0.06f, rot, 16.0f, 7.6f, Vector2.zero, Vector2.one);
                GameObject screenObj = AddStaticMeshObj(parent, $"JumboScoreboardScreen_{s}",
                    screenAccum.ToMesh($"JumboScoreboardScreen_{s}"),
                    AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/LedPerimeter.mat"), false, meshes);
                screenRenderers.Add(screenObj.GetComponent<Renderer>());
            }

            AddStaticMeshObj(parent, "JumboScoreboardFrames", frameAccum.ToMesh("JumboScoreboardFrames"),
                AssetDatabase.LoadAssetAtPath<Material>(GeneratedRoot + "/RoofTruss.mat"), true, meshes);

            CricketLiveScoreboardDisplay sbDisplay = GetOrAddComponent<CricketLiveScoreboardDisplay>(stadiumObj);
            sbDisplay.ConfigureRenderers(screenRenderers.ToArray());
        }

        // ------------------------------------------------------------------ International Floodlights

        private static void BuildInternationalFloodlights(Transform stadium, List<Mesh> meshes)
        {
            Transform floodRoot = RecreateChild(stadium, "Floodlights");
            Material trussMat = AssetDatabase.LoadAssetAtPath<Material>(GeneratedRoot + "/RoofTruss.mat");
            Material steelMat = AssetDatabase.LoadAssetAtPath<Material>(GeneratedRoot + "/Metal.mat");
            Material beamMat = AssetDatabase.LoadAssetAtPath<Material>(CricketGraphicsFoundationBuilder.MaterialFolder + "/FloodlightBeam.mat");

            // Base emissive lamp bank material
            Material lampMat = GetOrCreateMat(MaterialFolder + "/FloodlightLampArray.mat", Shader.Find("Universal Render Pipeline/Lit"));
            SetColor(lampMat, "_BaseColor", new Color(0.92f, 0.95f, 1.0f));
            lampMat.EnableKeyword("_EMISSION");
            SetColor(lampMat, "_EmissionColor", new Color(3.6f, 3.8f, 4.2f));
            EditorUtility.SetDirty(lampMat);

            // 4 iconic tapered lattice stadium floodlight towers positioned behind corners of roof ring
            Vector3[] towerCoords =
            {
                new Vector3(68f, 0f, 84f),
                new Vector3(-68f, 0f, 84f),
                new Vector3(-68f, 0f, -84f),
                new Vector3(68f, 0f, -84f),
            };

            var pylonAccum = new MeshAccumulator();
            var beamMesh = BuildVolumetricConeMesh("VolumetricBeamCone", 1.8f, 14.5f, 92f);
            meshes.Add(beamMesh);

            for (int t = 0; t < towerCoords.Length; t++)
            {
                Vector3 basePos = towerCoords[t];
                Vector3 pitchTarget = new Vector3(0f, 1.2f, 0f);
                Vector3 toPitch = (pitchTarget - (basePos + Vector3.up * 48f)).normalized;
                Quaternion aimRot = Quaternion.LookRotation(toPitch, Vector3.up);

                // Tapered main steel pylon shaft + concrete base + 2 catwalk rings
                pylonAccum.AddOrientedBox(basePos + Vector3.up * 1.2f, Quaternion.identity, new Vector3(3.4f, 3.0f, 3.4f));
                pylonAccum.AddBeamBetween(basePos + Vector3.up * 1.5f, basePos + Vector3.up * 47.5f, 1.45f);
                pylonAccum.AddOrientedBox(basePos + Vector3.up * 36.0f, aimRot, new Vector3(4.2f, 0.35f, 2.2f));
                pylonAccum.AddOrientedBox(basePos + Vector3.up * 47.5f, aimRot, new Vector3(11.8f, 0.45f, 2.6f));
                // Tilted frame housing holding 24 LED heads
                pylonAccum.AddOrientedBox(basePos + Vector3.up * 49.8f - toPitch * 0.45f, aimRot, new Vector3(11.4f, 6.2f, 0.65f));

                GameObject towerObj = CreateChild(floodRoot, $"FloodlightTower_{t}").gameObject;
                towerObj.transform.position = basePos + Vector3.up * 49.8f;
                towerObj.transform.rotation = aimRot;

                // Emissive 6x4 LED Luminaire panel named "LampBank" (auto-detected by CricketAtmosphereController!)
                var lampAccum = new MeshAccumulator();
                for (int r = 0; r < 4; r++)
                {
                    for (int c = 0; c < 6; c++)
                    {
                        float lx = (c - 2.5f) * 1.72f;
                        float ly = (r - 1.5f) * 1.32f;
                        lampAccum.AddQuadFacing(new Vector3(lx, ly, 0.05f), Quaternion.identity, 1.32f, 0.92f, Vector2.zero, Vector2.one);
                    }
                }
                GameObject lampBank = new GameObject("LampBank");
                lampBank.transform.SetParent(towerObj.transform, false);
                lampBank.AddComponent<MeshFilter>().sharedMesh = SaveSingleMesh(lampAccum.ToMesh($"LampBankMesh_{t}"), meshes);
                var lampRenderer = lampBank.AddComponent<MeshRenderer>();
                lampRenderer.sharedMaterial = lampMat;
                lampRenderer.shadowCastingMode = ShadowCastingMode.Off;

                // Volumetric Light Beam cone named "VolumetricBeam"
                GameObject beamObj = new GameObject("VolumetricBeam");
                beamObj.transform.SetParent(towerObj.transform, false);
                beamObj.transform.localPosition = new Vector3(0f, 0f, 0.25f);
                beamObj.AddComponent<MeshFilter>().sharedMesh = beamMesh;
                var beamRenderer = beamObj.AddComponent<MeshRenderer>();
                if (beamMat != null) beamRenderer.sharedMaterial = beamMat;
                beamRenderer.shadowCastingMode = ShadowCastingMode.Off;
                beamRenderer.receiveShadows = false;

                // Spot light illuminating the cricket pitch & players in ForwardPlus
                GameObject spotObj = new GameObject($"FloodSpot_{t}");
                spotObj.transform.SetParent(towerObj.transform, false);
                spotObj.transform.localRotation = Quaternion.identity;
                Light spot = spotObj.AddComponent<Light>();
                spot.type = LightType.Spot;
                spot.color = new Color(0.96f, 0.98f, 1.0f);
                spot.intensity = 34000f;
                spot.range = 240f;
                spot.spotAngle = 82f;
                spot.innerSpotAngle = 44f;
                spot.shadows = (t < 2) ? LightShadows.Soft : LightShadows.None;
                spot.shadowBias = 0.04f;
                spot.shadowNormalBias = 0.35f;
            }

            // 8 Roof-ring LED luminaire pods around inner fascia ring (evening fill over stands + infield)
            for (int rIdx = 0; rIdx < 8; rIdx++)
            {
                float rad = (rIdx * 45f + 22.5f) * Mathf.Deg2Rad;
                Vector3 podPos = new Vector3(Mathf.Cos(rad) * 75.5f, 23.6f, Mathf.Sin(rad) * 82.5f);
                Vector3 aimDir = (new Vector3(Mathf.Cos(rad) * 18f, 0.8f, Mathf.Sin(rad) * 18f) - podPos).normalized;
                Quaternion podRot = Quaternion.LookRotation(aimDir, Vector3.up);

                pylonAccum.AddOrientedBox(podPos - aimDir * 0.25f, podRot, new Vector3(2.8f, 0.75f, 0.45f));

                GameObject podObj = new GameObject($"RoofPod_{rIdx}");
                podObj.transform.SetParent(floodRoot, false);
                podObj.transform.position = podPos;
                podObj.transform.rotation = podRot;

                Light podSpot = podObj.AddComponent<Light>();
                podSpot.type = LightType.Spot;
                podSpot.color = new Color(0.95f, 0.97f, 1.0f);
                podSpot.intensity = 5200f;
                podSpot.range = 140f;
                podSpot.spotAngle = 88f;
                podSpot.innerSpotAngle = 45f;
                podSpot.shadows = LightShadows.None;
            }

            AddStaticMeshObj(floodRoot, "FloodlightPylonsStructure", pylonAccum.ToMesh("FloodlightPylonsStructure"), trussMat, true, meshes);
            _ = steelMat;
        }

        // ------------------------------------------------------------------ Exterior & Concourse

        private static void BuildExteriorEnvironment(Transform root, List<Mesh> meshes)
        {
            Transform parent = CreateChild(root, "ExteriorEnvironment");

            // Large terrain skirt around the entire stadium up to radius 320m so no empty cliff dropoff
            Mesh skirt = BuildAnnulusDisk("ExteriorGroundSkirt", 75.0f, 340.0f, -0.35f, 72);
            AddStaticMeshObj(parent, "ExteriorGroundSkirt", skirt,
                AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/ExteriorGround.mat"), false, meshes);

            // Stylized realistic city skyline & parkland trees visible above upper tier / pavilion gaps
            var buildings = new MeshAccumulator();
            var foliage = new MeshAccumulator();
            var trunks = new MeshAccumulator();
            var rng = new System.Random(55129);

            for (int i = 0; i < 42; i++)
            {
                float theta = (i / 42f) * Mathf.PI * 2f + (float)(rng.NextDouble() - 0.5) * 0.08f;
                float r = 230f + (float)rng.NextDouble() * 110f;
                float h = 16f + (float)rng.NextDouble() * 34f;
                float w = 14f + (float)rng.NextDouble() * 20f;
                float d = 14f + (float)rng.NextDouble() * 20f;
                Vector3 pos = new Vector3(Mathf.Cos(theta) * r, h * 0.5f - 1.5f, Mathf.Sin(theta) * r);
                Quaternion rot = Quaternion.Euler(0f, (float)rng.NextDouble() * 90f, 0f);
                buildings.AddOrientedBox(pos, rot, new Vector3(w, h, d));
                if (h > 36f)
                    buildings.AddOrientedBox(pos + Vector3.up * (h * 0.5f + 3.5f), rot, new Vector3(w * 0.65f, 7f, d * 0.65f));
            }

            for (int i = 0; i < 56; i++)
            {
                float theta = (i / 56f) * Mathf.PI * 2f + (float)(rng.NextDouble() - 0.5) * 0.06f;
                float r = 114f + (float)rng.NextDouble() * 34f;
                float th = 7.5f + (float)rng.NextDouble() * 6.5f;
                Vector3 pos = new Vector3(Mathf.Cos(theta) * r, 0f, Mathf.Sin(theta) * r);
                trunks.AddOrientedBox(pos + Vector3.up * (th * 0.35f), Quaternion.identity, new Vector3(0.55f, th * 0.7f, 0.55f));
                foliage.AddOrientedBox(pos + Vector3.up * (th * 0.85f), Quaternion.Euler(0f, (float)rng.NextDouble() * 45f, 0f), new Vector3(4.8f, 4.2f, 4.8f));
                foliage.AddOrientedBox(pos + Vector3.up * (th * 1.08f), Quaternion.Euler(0f, (float)rng.NextDouble() * 45f, 0f), new Vector3(3.4f, 3.0f, 3.4f));
            }

            AddStaticMeshObj(parent, "CitySkylineSilhouettes", buildings.ToMesh("CitySkylineSilhouettes"),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/SkylineTower.mat"), true, meshes);
            AddStaticMeshObj(parent, "ExteriorTreeTrunks", trunks.ToMesh("ExteriorTreeTrunks"),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/PavilionTimber.mat"), true, meshes);
            AddStaticMeshObj(parent, "ExteriorTreeCanopies", foliage.ToMesh("ExteriorTreeCanopies"),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/ParkFoliage.mat"), true, meshes);
        }

        private static void BuildConcourseAndTunnelLights(Transform root)
        {
            Transform parent = CreateChild(root, "ConcourseLights");
            // 6 subtle warm concourse/vomitory point lights + 2 pavilion balcony fill lights (no shadows -> zero shadowmap cost in ForwardPlus!)
            for (int i = 0; i < 6; i++)
            {
                float rad = (i * 60f) * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(rad) * 79.0f, 4.2f, Mathf.Sin(rad) * 86.0f);
                GameObject lo = new GameObject($"ConcourseLight_{i}");
                lo.transform.SetParent(parent, false);
                lo.transform.position = pos;
                Light pt = lo.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.color = new Color(1.0f, 0.88f, 0.68f);
                pt.intensity = 160f;
                pt.range = 24f;
                pt.shadows = LightShadows.None;
            }
        }

        // ------------------------------------------------------------------ Mesh Building Helpers

        private sealed class MeshAccumulator
        {
            private readonly List<Vector3> verts = new List<Vector3>(2048);
            private readonly List<Vector3> norms = new List<Vector3>(2048);
            private readonly List<Vector2> uvs = new List<Vector2>(2048);
            private readonly List<int> tris = new List<int>(4096);

            public void AddQuadPoints(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float uvScale = 0.25f)
            {
                int idx = verts.Count;
                Vector3 n = Vector3.Cross(p1 - p0, p2 - p0).normalized;
                if (n.sqrMagnitude < 0.0001f) n = Vector3.up;
                verts.Add(p0); verts.Add(p1); verts.Add(p2); verts.Add(p3);
                norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);
                uvs.Add(new Vector2(p0.x + p0.z, p0.y) * uvScale);
                uvs.Add(new Vector2(p1.x + p1.z, p1.y) * uvScale);
                uvs.Add(new Vector2(p2.x + p2.z, p2.y) * uvScale);
                uvs.Add(new Vector2(p3.x + p3.z, p3.y) * uvScale);
                tris.Add(idx + 0); tris.Add(idx + 1); tris.Add(idx + 2);
                tris.Add(idx + 0); tris.Add(idx + 2); tris.Add(idx + 3);
            }

            public void AddQuadFacing(Vector3 center, Quaternion rot, float width, float height, Vector2 uvMin, Vector2 uvMax)
            {
                // Local +Z faces viewer (inward): from viewer's perspective +X is Left, -X is Right.
                int idx = verts.Count;
                float hw = width * 0.5f, hh = height * 0.5f;
                Vector3 bl = center + rot * new Vector3(hw, -hh, 0f);
                Vector3 tl = center + rot * new Vector3(hw, hh, 0f);
                Vector3 tr = center + rot * new Vector3(-hw, hh, 0f);
                Vector3 br = center + rot * new Vector3(-hw, -hh, 0f);
                Vector3 n = rot * Vector3.forward;
                verts.Add(bl); verts.Add(tl); verts.Add(tr); verts.Add(br);
                norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);
                uvs.Add(new Vector2(uvMin.x, uvMin.y));
                uvs.Add(new Vector2(uvMin.x, uvMax.y));
                uvs.Add(new Vector2(uvMax.x, uvMax.y));
                uvs.Add(new Vector2(uvMax.x, uvMin.y));
                // Clockwise facing +Z normal in Unity left-handed coordinates
                tris.Add(idx + 0); tris.Add(idx + 1); tris.Add(idx + 2);
                tris.Add(idx + 0); tris.Add(idx + 2); tris.Add(idx + 3);
            }

            public void AddOrientedBox(Vector3 center, Quaternion rot, Vector3 size, float uvScale = 0.2f)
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
                {
                    int idx = verts.Count;
                    Vector3 n = rot * dirs[f];
                    for (int k = 0; k < 4; k++)
                    {
                        Vector3 wp = center + rot * q[f][k];
                        verts.Add(wp);
                        norms.Add(n);
                        uvs.Add(new Vector2(wp.x + wp.z, wp.y) * uvScale);
                    }
                    // Clockwise winding facing outward from box center
                    tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
                    tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
                }
            }

            public void AddBeamBetween(Vector3 a, Vector3 b, float thickness)
            {
                Vector3 d = b - a;
                float len = d.magnitude;
                if (len < 0.01f) return;
                AddOrientedBox((a + b) * 0.5f, Quaternion.LookRotation(d / len, Vector3.up), new Vector3(thickness, thickness, len));
            }

            public void AddSeatBucket(Vector3 basePos, Quaternion rot)
            {
                // Molded seat pan + gently reclined seat back (compact, clean silhouette)
                AddOrientedBox(basePos + Vector3.up * 0.07f + rot * new Vector3(0f, 0f, 0.05f), rot, new Vector3(0.44f, 0.09f, 0.38f), 1f);
                AddOrientedBox(basePos + Vector3.up * 0.25f + rot * new Vector3(0f, 0f, -0.14f), rot * Quaternion.Euler(-8f, 0f, 0f), new Vector3(0.44f, 0.36f, 0.08f), 1f);
            }

            public void AddTriangularPrism(Vector3 center, Quaternion rot, float lenX, float widthZ, float heightY)
            {
                float hx = lenX * 0.5f, hz = widthZ * 0.5f;
                Vector3 f0 = center + rot * new Vector3(-hx, 0f, hz);
                Vector3 f1 = center + rot * new Vector3(hx, 0f, hz);
                Vector3 b0 = center + rot * new Vector3(-hx, 0f, -hz);
                Vector3 b1 = center + rot * new Vector3(hx, 0f, -hz);
                Vector3 t0 = center + rot * new Vector3(-hx, heightY, 0f);
                Vector3 t1 = center + rot * new Vector3(hx, heightY, 0f);

                AddQuadPoints(f0, f1, t1, t0, 1.5f);
                AddQuadPoints(b1, b0, t0, t1, 1.5f);
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                if (verts.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(verts);
                m.SetNormals(norms);
                m.SetUVs(0, uvs);
                m.SetTriangles(tris, 0);
                m.RecalculateBounds();
                m.RecalculateTangents();
                return m;
            }
        }

        private static void AddArcStep(MeshAccumulator acc, float a0, float a1, float rx0, float rz0, float rx1, float rz1, float yBot, float yTop)
        {
            Vector3 i0Top = new Vector3(Mathf.Cos(a0) * rx0, yTop, Mathf.Sin(a0) * rz0);
            Vector3 i1Top = new Vector3(Mathf.Cos(a1) * rx0, yTop, Mathf.Sin(a1) * rz0);
            Vector3 o0Top = new Vector3(Mathf.Cos(a0) * rx1, yTop, Mathf.Sin(a0) * rz1);
            Vector3 o1Top = new Vector3(Mathf.Cos(a1) * rx1, yTop, Mathf.Sin(a1) * rz1);
            Vector3 i0Bot = new Vector3(i0Top.x, yBot, i0Top.z);
            Vector3 i1Bot = new Vector3(i1Top.x, yBot, i1Top.z);

            // Top tread (UPWARD +Y)
            acc.AddQuadPoints(i0Top, i1Top, o1Top, o0Top, 0.16f);
            // Front vertical riser (INWARD toward pitch)
            acc.AddQuadPoints(i1Bot, i1Top, i0Top, i0Bot, 0.16f);
        }

        private static void AddArcWall(MeshAccumulator acc, float a0, float a1, float rx0, float rz0, float rx1, float rz1, float yBot, float yTop)
        {
            Vector3 i0Top = new Vector3(Mathf.Cos(a0) * rx0, yTop, Mathf.Sin(a0) * rz0);
            Vector3 i1Top = new Vector3(Mathf.Cos(a1) * rx0, yTop, Mathf.Sin(a1) * rz0);
            Vector3 o0Top = new Vector3(Mathf.Cos(a0) * rx1, yTop, Mathf.Sin(a0) * rz1);
            Vector3 o1Top = new Vector3(Mathf.Cos(a1) * rx1, yTop, Mathf.Sin(a1) * rz1);
            Vector3 i0Bot = new Vector3(i0Top.x, yBot, i0Top.z);
            Vector3 i1Bot = new Vector3(i1Top.x, yBot, i1Top.z);
            Vector3 o0Bot = new Vector3(o0Top.x, yBot, o0Top.z);
            Vector3 o1Bot = new Vector3(o1Top.x, yBot, o1Top.z);

            // Inner wall (INWARD)
            acc.AddQuadPoints(i1Bot, i1Top, i0Top, i0Bot, 0.12f);
            // Outer wall (OUTWARD)
            acc.AddQuadPoints(o0Bot, o0Top, o1Top, o1Bot, 0.12f);
            // Top cap (UPWARD)
            acc.AddQuadPoints(i0Top, i1Top, o1Top, o0Top, 0.12f);
        }

        private static Mesh BuildAnnulusDisk(string name, float innerR, float outerR, float y, int segs)
        {
            var acc = new MeshAccumulator();
            for (int i = 0; i < segs; i++)
            {
                float a0 = (i / (float)segs) * Mathf.PI * 2f;
                float a1 = ((i + 1f) / segs) * Mathf.PI * 2f;
                Vector3 i0 = new Vector3(Mathf.Cos(a0) * innerR, y, Mathf.Sin(a0) * innerR);
                Vector3 i1 = new Vector3(Mathf.Cos(a1) * innerR, y, Mathf.Sin(a1) * innerR);
                Vector3 o0 = new Vector3(Mathf.Cos(a0) * outerR, y, Mathf.Sin(a0) * outerR);
                Vector3 o1 = new Vector3(Mathf.Cos(a1) * outerR, y, Mathf.Sin(a1) * outerR);
                acc.AddQuadPoints(i0, i1, o1, o0, 0.12f);
            }
            return acc.ToMesh(name);
        }

        private static Mesh BuildRingExtrusion(string name, float radius, float rx, float ry, int segs, int sides, bool closed, float uvRepeat)
        {
            var verts = new List<Vector3>(segs * (sides + 1));
            var norms = new List<Vector3>(segs * (sides + 1));
            var uvs = new List<Vector2>(segs * (sides + 1));
            var tris = new List<int>(segs * sides * 6);

            for (int i = 0; i <= segs; i++)
            {
                float theta = (i / (float)segs) * Mathf.PI * 2f;
                Vector3 ringPos = new Vector3(Mathf.Cos(theta) * radius, ry, Mathf.Sin(theta) * radius);
                Vector3 radial = new Vector3(Mathf.Cos(theta), 0f, Mathf.Sin(theta));
                for (int s = 0; s <= sides; s++)
                {
                    float phi = (s / (float)sides) * Mathf.PI * 2f;
                    Vector3 offset = radial * (Mathf.Cos(phi) * rx) + Vector3.up * (Mathf.Sin(phi) * ry);
                    verts.Add(ringPos + offset);
                    norms.Add(offset.normalized);
                    uvs.Add(new Vector2((i / (float)segs) * 90f * uvRepeat, s / (float)sides));
                }
            }
            int stride = sides + 1;
            for (int i = 0; i < segs; i++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a = i * stride + s;
                    int b = (i + 1) * stride + s;
                    int c = (i + 1) * stride + (s + 1);
                    int d = i * stride + (s + 1);
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(a); tris.Add(d); tris.Add(c);
                }
            }

            var m = new Mesh { name = name };
            m.SetVertices(verts);
            m.SetNormals(norms);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildVolumetricConeMesh(string name, float topR, float botR, float len)
        {
            const int segs = 16;
            var verts = new List<Vector3>((segs + 1) * 2);
            var norms = new List<Vector3>((segs + 1) * 2);
            var uvs = new List<Vector2>((segs + 1) * 2);
            var tris = new List<int>(segs * 6);

            for (int i = 0; i <= segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                verts.Add(dir * topR);
                norms.Add(dir);
                uvs.Add(new Vector2(i / (float)segs, 0f));

                verts.Add(dir * botR + Vector3.forward * len);
                norms.Add(dir);
                uvs.Add(new Vector2(i / (float)segs, 1f));
            }
            for (int i = 0; i < segs; i++)
            {
                int a = i * 2, b = a + 1, c = a + 3, d = a + 2;
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(a); tris.Add(d); tris.Add(c);
            }
            var m = new Mesh { name = name };
            m.SetVertices(verts);
            m.SetNormals(norms);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------------ Asset & Scene Utilities

        private static GameObject AddStaticMeshObj(Transform parent, string name, Mesh mesh, Material mat, bool castShadows, List<Mesh> meshes)
        {
            SaveSingleMesh(mesh, meshes);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            return go;
        }

        private static Mesh SaveSingleMesh(Mesh mesh, List<Mesh> meshes)
        {
            if (mesh != null && !meshes.Contains(mesh))
                meshes.Add(mesh);
            return mesh;
        }

        private static void SaveMeshContainer(string assetPath, List<Mesh> meshes)
        {
            if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(assetPath) != null)
                AssetDatabase.DeleteAsset(assetPath);

            var rootContainer = new Mesh { name = "AAA_StadiumMeshArchive" };
            AssetDatabase.CreateAsset(rootContainer, assetPath);
            for (int i = 0; i < meshes.Count; i++)
            {
                if (meshes[i] != null)
                    AssetDatabase.AddObjectToAsset(meshes[i], assetPath);
            }
            AssetDatabase.SaveAssets();
        }

        private static Material CreateSimpleLit(string path, Color color, float metallic, float smoothness, string albedoFile, string normalFile, Vector2 tiling)
        {
            Material mat = GetOrCreateMat(path, Shader.Find("Universal Render Pipeline/Lit"));
            mat.DisableKeyword("_SPECULAR_SETUP");
            SetFloat(mat, "_WorkflowMode", 0f);
            SetColor(mat, "_BaseColor", color);
            mat.color = color;
            SetFloat(mat, "_Metallic", metallic);
            SetFloat(mat, "_Smoothness", smoothness);
            SetFloat(mat, "_Glossiness", smoothness);

            if (!string.IsNullOrEmpty(albedoFile))
            {
                Texture2D alb = CricketPbrTextureGenerator.Load(albedoFile);
                if (alb != null)
                {
                    mat.SetTexture("_BaseMap", alb);
                    mat.SetTextureScale("_BaseMap", tiling);
                }
            }
            if (!string.IsNullOrEmpty(normalFile))
            {
                Texture2D nrm = CricketPbrTextureGenerator.Load(normalFile);
                if (nrm != null)
                {
                    mat.SetTexture("_BumpMap", nrm);
                    mat.SetTextureScale("_BumpMap", tiling);
                    SetFloat(mat, "_BumpScale", 0.75f);
                    mat.EnableKeyword("_NORMALMAP");
                }
            }
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetOrCreateMat(string path, Shader shader)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = Path.GetFileNameWithoutExtension(path) };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader != null && mat.shader != shader)
            {
                mat.shader = shader;
            }
            mat.enableInstancing = true;
            return mat;
        }

        private static void SetTex(Material m, string prop, string fileName)
        {
            Texture2D tex = CricketPbrTextureGenerator.Load(fileName);
            if (tex != null && m.HasProperty(prop)) m.SetTexture(prop, tex);
        }

        private static void SetFloat(Material m, string prop, float val)
        {
            if (m.HasProperty(prop)) m.SetFloat(prop, val);
        }

        private static void SetColor(Material m, string prop, Color c)
        {
            if (m.HasProperty(prop)) m.SetColor(prop, c);
        }

        private static Transform RecreateChild(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing.gameObject);
            return CreateChild(parent, name);
        }

        private static Transform CreateChild(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static GameObject FindRoot(Scene scene, string name)
        {
            foreach (GameObject go in scene.GetRootGameObjects())
                if (string.Equals(go.name, name, StringComparison.Ordinal)) return go;
            return null;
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
