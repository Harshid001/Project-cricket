using System;
using System.Collections.Generic;
using System.IO;
using CricketArena.Stadium;
using CricketGame.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace CricketGame.Core.Tests
{
    /// <summary>
    /// Phase 9 automated EditMode verification for AAA visuals, materials, shaders,
    /// preserved gameplay anchors, ground alignment, atmosphere presets, and quality tiers.
    /// </summary>
    public class CricketVisualIntegrityEditModeTests
    {
        private static readonly string[] UpgradedScenes =
        {
            "Assets/CricketArena/Scenes/CricketPrototypeStadium.unity",
            "Assets/CricketArena/Scenes/Stadium.unity"
        };

        [Test]
        public void Scenes_HaveZeroMissingScripts_NullMaterials_OrErrorShaders()
        {
            foreach (string scenePath in UpgradedScenes)
            {
                Assert.IsTrue(File.Exists(scenePath), $"Missing scene: {scenePath}");
                Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

                var missingScripts = new List<string>();
                var brokenMaterials = new List<string>();
                var missingMeshes = new List<string>();

                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    {
                        int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                        if (missing > 0)
                            missingScripts.Add($"{GetPath(t)} (count={missing})");
                    }

                    foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                    {
                        if (!r.enabled || !r.gameObject.activeInHierarchy) continue;

                        if (r is MeshRenderer mr)
                        {
                            MeshFilter mf = mr.GetComponent<MeshFilter>();
                            if (mf == null || mf.sharedMesh == null)
                                missingMeshes.Add(GetPath(mr.transform));
                        }
                        else if (r is SkinnedMeshRenderer smr && smr.sharedMesh == null)
                        {
                            missingMeshes.Add(GetPath(smr.transform));
                        }

                        Material[] mats = r.sharedMaterials;
                        if (mats == null || mats.Length == 0)
                        {
                            brokenMaterials.Add($"{GetPath(r.transform)} (no materials)");
                            continue;
                        }

                        for (int i = 0; i < mats.Length; i++)
                        {
                            Material m = mats[i];
                            if (m == null)
                                brokenMaterials.Add($"{GetPath(r.transform)} slot {i} is null");
                            else if (m.shader == null || m.shader.name == "Hidden/InternalErrorShader")
                                brokenMaterials.Add($"{GetPath(r.transform)} slot {i} mat='{m.name}' error/null shader");
                        }
                    }
                }

                Assert.IsEmpty(missingScripts, $"Missing scripts in {scenePath}: {string.Join(", ", missingScripts)}");
                Assert.IsEmpty(missingMeshes, $"Missing meshes in {scenePath}: {string.Join(", ", missingMeshes)}");
                Assert.IsEmpty(brokenMaterials, $"Broken materials/shaders in {scenePath}: {string.Join(", ", brokenMaterials)}");
            }
        }

        [Test]
        public void GameplayAnchors_And_Colliders_ArePreservedInPrototypeStadium()
        {
            Scene scene = EditorSceneManager.OpenScene("Assets/CricketArena/Scenes/CricketPrototypeStadium.unity", OpenSceneMode.Single);
            Assert.IsTrue(scene.IsValid());

            string[] requiredObjects =
            {
                "Pitch",
                "GroundCollider",
                "Grass",
                "Wicket_Striker",
                "Wicket_Bowler",
                "Batter Placeholder",
                "Bowler Placeholder",
                "Bat Placeholder",
                "BowlerRunUpStart",
                "Cricket Stadium Match Controller",
                "Main Camera",
                "Sun",
                "Stadium",
                "BoundaryRope",
                "BoundaryRope_AAA"
            };

            foreach (string name in requiredObjects)
                Assert.IsNotNull(GameObject.Find(name), $"Required gameplay/stadium object missing: {name}");

            Assert.IsTrue(
                GameObject.Find("BallReleasePoint") != null || GameObject.Find("Ball Release Point") != null,
                "Missing BallReleasePoint / Ball Release Point anchor");

            var mc = UnityEngine.Object.FindAnyObjectByType<CricketStadiumMatchController>();
            Assert.IsNotNull(mc, "CricketStadiumMatchController missing");

            GameObject groundCol = GameObject.Find("GroundCollider");
            Assert.IsNotNull(groundCol.GetComponent<Collider>(), "GroundCollider missing Collider component");
            Assert.IsTrue(groundCol.GetComponent<Collider>().enabled, "GroundCollider should remain enabled");
        }

        [Test]
        public void GroundAlignment_PlayersWicketsAndBoundaryRestOnGround()
        {
            EditorSceneManager.OpenScene("Assets/CricketArena/Scenes/CricketPrototypeStadium.unity", OpenSceneMode.Single);

            foreach (string wicketName in new[] { "Wicket_Striker", "Wicket_Bowler" })
            {
                GameObject wicket = GameObject.Find(wicketName);
                Assert.IsNotNull(wicket, $"Missing {wicketName}");

                int stumpCount = 0;
                int bailCount = 0;
                foreach (MeshRenderer mr in wicket.GetComponentsInChildren<MeshRenderer>(false))
                {
                    if (!mr.enabled || !mr.gameObject.activeInHierarchy) continue;
                    if (mr.name.IndexOf("Stump", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        stumpCount++;
                        Assert.That(mr.bounds.min.y, Is.InRange(-0.10f, 0.08f),
                            $"{wicketName}/{mr.name} bottom Y={mr.bounds.min.y:F3} out of ground tolerance");
                    }
                    else if (mr.name.IndexOf("Bail", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        bailCount++;
                        Assert.That(mr.bounds.min.y, Is.InRange(0.62f, 0.80f),
                            $"{wicketName}/{mr.name} height Y={mr.bounds.min.y:F3} not resting atop stumps");
                    }
                }
                Assert.AreEqual(3, stumpCount, $"{wicketName} expected 3 active stumps");
                Assert.AreEqual(2, bailCount, $"{wicketName} expected 2 active bails");
            }

            foreach (string playerName in new[] { "Batter Placeholder", "Bowler Placeholder" })
            {
                GameObject player = GameObject.Find(playerName);
                Assert.IsNotNull(player);
                SkinnedMeshRenderer smr = player.GetComponentInChildren<SkinnedMeshRenderer>(false);
                Assert.IsNotNull(smr, $"{playerName} missing active human SkinnedMeshRenderer");

                var baked = new Mesh();
                float minWorldY = float.MaxValue;
                try
                {
                    smr.BakeMesh(baked);
                    Vector3[] verts = baked.vertices;
                    for (int vi = 0; vi < verts.Length; vi++)
                    {
                        float wy = smr.transform.TransformPoint(verts[vi]).y;
                        if (wy < minWorldY) minWorldY = wy;
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(baked);
                }

                Assert.That(minWorldY, Is.InRange(-0.15f, 0.25f),
                    $"{playerName} baked foot minWorldY={minWorldY:F3} indicates floating/sunken character");
            }

            GameObject rope = GameObject.Find("BoundaryRope_AAA");
            Assert.IsNotNull(rope);
            MeshRenderer ropeMr = rope.GetComponentInChildren<MeshRenderer>();
            Assert.IsNotNull(ropeMr);
            Assert.That(ropeMr.bounds.min.y, Is.InRange(-0.10f, 0.10f),
                $"BoundaryRope_AAA min.y={ropeMr.bounds.min.y:F3} should rest on turf");
        }

        [Test]
        public void QualityPresets_ConfiguredWithForwardPlusPipelines()
        {
            string[] expectedTiers = { "Low", "Medium", "High", "Ultra" };
            string[] names = QualitySettings.names;
            Assert.AreEqual(expectedTiers.Length, names.Length, "Expected exactly 4 Quality tiers (Low..Ultra)");

            for (int i = 0; i < expectedTiers.Length; i++)
            {
                Assert.AreEqual(expectedTiers[i], names[i]);
                var rp = QualitySettings.GetRenderPipelineAssetAt(i) as UniversalRenderPipelineAsset;
                Assert.IsNotNull(rp, $"Tier '{names[i]}' has no UniversalRenderPipelineAsset assigned");
                Assert.IsTrue(rp.supportsHDR, $"Tier '{names[i]}' should keep HDR enabled");

                var ren = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>($"Assets/Settings/PC_{names[i]}_Renderer.asset");
                Assert.IsNotNull(ren, $"Missing PC_{names[i]}_Renderer.asset");
            }

            Assert.AreEqual(2, QualitySettings.GetQualityLevel(), "Default active quality preset should be 'High' (index 2)");
        }

        [Test]
        public void VisualUpgradeAssets_And_CustomShaders_LoadCleanly()
        {
            string[] shaderNames =
            {
                "Cricket/AtmosphericSky",
                "Cricket/VolumetricLightBeam",
                "Cricket/TurfOutfield",
                "Cricket/GrassBlade",
                "Cricket/PitchSurface",
                "Cricket/LedBoard",
                "Cricket/CrowdInstanced",
                "Cricket/CharacterSkin",
                "Cricket/CharacterEye",
                "Cricket/CharacterCloth",
                "Cricket/ArmSleeve",
                "Cricket/SlotHide"
            };

            foreach (string sName in shaderNames)
            {
                Shader sh = Shader.Find(sName);
                Assert.IsNotNull(sh, $"Missing custom shader: {sName}");
                Assert.IsTrue(sh.isSupported, $"Shader not supported on active GPU backend: {sName}");
            }

            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/CricketArena/Generated/Textures/EyeIris_Albedo.png"));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/CricketArena/Generated/Textures/FabricWeave_Normal.png"));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("Assets/_Cricket/Art/Equipment/CricketEquipmentMeshes.asset"));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("Assets/CricketArena/Generated/StadiumMeshes_CricketPrototypeStadium.asset"));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Cricket/Prefabs/CricketBall.prefab"));
        }

        [Test]
        public void AtmosphereController_AllWeatherPresetsApplyCleanly()
        {
            EditorSceneManager.OpenScene("Assets/CricketArena/Scenes/CricketPrototypeStadium.unity", OpenSceneMode.Single);
            var atmo = UnityEngine.Object.FindAnyObjectByType<CricketAtmosphereController>();
            Assert.IsNotNull(atmo, "CricketAtmosphereController missing");

            foreach (CricketWeatherPreset preset in Enum.GetValues(typeof(CricketWeatherPreset)))
            {
                atmo.ApplyImmediate(preset);
                Light sun = GameObject.Find("Sun")?.GetComponent<Light>();
                Assert.IsNotNull(sun);
                Assert.IsTrue(sun.intensity >= 0f, $"Invalid sun intensity on {preset}");
            }

            atmo.ApplyImmediate(CricketWeatherPreset.ClearAfternoon);
        }

        private static string GetPath(Transform t)
        {
            string s = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                s = t.name + "/" + s;
            }
            return s;
        }
    }
}
