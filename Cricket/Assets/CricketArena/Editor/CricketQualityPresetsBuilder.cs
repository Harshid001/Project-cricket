using System;
using System.IO;
using CricketArena.Visuals;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace CricketArena.EditorTools
{
    /// <summary>
    /// Phase 6, 7 & 8 Integration Builder:
    /// - Creates Ultra / High / Medium / Low URP PipelineAssets & ForwardPlus Renderers
    ///   calibrated for NVIDIA RTX 4060 Laptop (8 GB VRAM, 16 GB RAM).
    /// - Configures ProjectSettings/QualitySettings with all 4 presets (defaulting to High).
    /// - Configures LODGroups and GPU Instancing on scene visual assets.
    /// - Wires CricketCinematicCameraRig, CricketVfxManager, CricketStadiumAmbience, and CricketQualityManager.
    /// </summary>
    public static class CricketQualityPresetsBuilder
    {
        public const string SettingsFolder = "Assets/Settings";
        public const string SourceRpAsset = SettingsFolder + "/PC_RPAsset.asset";
        public const string SourceRendererAsset = SettingsFolder + "/PC_Renderer.asset";

        [MenuItem("Tools/Cricket Arena/Phase 6-8 - Configure Cameras, VFX & Quality Presets")]
        public static void BuildAllPresetsAndSystems()
        {
            EnsureQualityPipelineAssets();
            ConfigureProjectQualitySettings();
            WireSystemsIntoScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[CricketQualityPresetsBuilder] Configured 4 URP Quality Presets (Low, Medium, High, Ultra), Cameras, VFX & Ambience.");
        }

        private static void EnsureQualityPipelineAssets()
        {
            BuildTierAsset("Ultra", renderScale: 1.0f, msaa: 4, shadowRes: 4096, cascades: 4, shadowDist: 140f, softShadows: true, texMipLimit: 0);
            BuildTierAsset("High", renderScale: 1.0f, msaa: 2, shadowRes: 2048, cascades: 4, shadowDist: 110f, softShadows: true, texMipLimit: 0);
            BuildTierAsset("Medium", renderScale: 0.90f, msaa: 1, shadowRes: 2048, cascades: 2, shadowDist: 75f, softShadows: true, texMipLimit: 0);
            BuildTierAsset("Low", renderScale: 0.78f, msaa: 1, shadowRes: 1024, cascades: 2, shadowDist: 48f, softShadows: false, texMipLimit: 1);
        }

        private static UniversalRenderPipelineAsset BuildTierAsset(
            string tierName, float renderScale, int msaa, int shadowRes, int cascades, float shadowDist, bool softShadows, int texMipLimit)
        {
            _ = texMipLimit;
            string rpPath = $"{SettingsFolder}/PC_{tierName}_RPAsset.asset";
            string renPath = $"{SettingsFolder}/PC_{tierName}_Renderer.asset";

            if (!File.Exists(renPath) && File.Exists(SourceRendererAsset))
                AssetDatabase.CopyAsset(SourceRendererAsset, renPath);
            if (!File.Exists(rpPath) && File.Exists(SourceRpAsset))
                AssetDatabase.CopyAsset(SourceRpAsset, rpPath);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(rpPath);
            var ren = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(renPath);
            if (rp == null) return null;

            rp.renderScale = renderScale;
            rp.msaaSampleCount = msaa;
            rp.shadowDistance = shadowDist;
            rp.shadowCascadeCount = cascades;
            rp.supportsHDR = true;
            rp.useSRPBatcher = true;

            var so = new SerializedObject(rp);
            SetProp(so, "m_SupportsDynamicBatching", false);
            SetProp(so, "m_AdditionalLightsRenderingMode", 1);
            SetProp(so, "m_MainLightShadowmapResolution", shadowRes);
            SetProp(so, "m_SoftShadowsSupported", softShadows);
            SetProp(so, "m_AdditionalLightsShadowmapResolution", tierName == "Ultra" ? 2048 : 1024);
            SetProp(so, "m_AdditionalLightShadowResolutionTierHigh", tierName == "Low" ? 512 : 1024);
            if (ren != null)
            {
                SerializedProperty renList = so.FindProperty("m_RendererDataList");
                if (renList != null && renList.arraySize > 0)
                    renList.GetArrayElementAtIndex(0).objectReferenceValue = ren;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(rp);

            if (ren != null)
            {
                // Keep ForwardPlus mode intact & scale SSAO samples if present on cloned renderer
                var renSo = new SerializedObject(ren);
                SetProp(renSo, "m_RenderingMode", 2); // ForwardPlus
                renSo.ApplyModifiedPropertiesWithoutUndo();

                foreach (ScriptableRendererFeature feat in ren.rendererFeatures)
                {
                    if (feat == null) continue;
                    if (feat.GetType().Name.Contains("AmbientOcclusion"))
                    {
                        feat.SetActive(tierName != "Low");
                        EditorUtility.SetDirty(feat);
                    }
                }
                EditorUtility.SetDirty(ren);
            }

            return rp;
        }

        private static void ConfigureProjectQualitySettings()
        {
            string[] tiers = { "Low", "Medium", "High", "Ultra" };
            int[] texLimits = { 1, 0, 0, 0 };
            int[] vSyncs = { 0, 0, 1, 1 };
            float[] lodBiases = { 0.70f, 0.95f, 1.25f, 1.60f };
            float[] memBudgets = { 384f, 512f, 768f, 1024f };

            UnityEngine.Object[] qualityAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
            if (qualityAssets == null || qualityAssets.Length == 0) return;

            var qsSo = new SerializedObject(qualityAssets[0]);
            SerializedProperty levelsProp = qsSo.FindProperty("m_QualitySettings");
            if (levelsProp == null || !levelsProp.isArray || levelsProp.arraySize == 0) return;

            // Duplicate first entry cleanly up to 4 quality tiers
            while (levelsProp.arraySize < tiers.Length)
                levelsProp.InsertArrayElementAtIndex(levelsProp.arraySize - 1);
            while (levelsProp.arraySize > tiers.Length)
                levelsProp.DeleteArrayElementAtIndex(levelsProp.arraySize - 1);

            for (int i = 0; i < tiers.Length; i++)
            {
                SerializedProperty elem = levelsProp.GetArrayElementAtIndex(i);
                var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>($"{SettingsFolder}/PC_{tiers[i]}_RPAsset.asset");
                SetProp(elem, "name", tiers[i]);
                SetProp(elem, "pixelLightCount", i >= 2 ? 8 : 4);
                SetProp(elem, "shadows", i == 0 ? 1 : 2); // HardOnly on Low, All on Med/High/Ultra
                SetProp(elem, "shadowResolution", i == 0 ? 1 : (i == 1 ? 2 : 3));
                SetProp(elem, "shadowDistance", i == 0 ? 48f : (i == 1 ? 75f : (i == 2 ? 110f : 140f)));
                SetProp(elem, "shadowCascades", i <= 1 ? 2 : 4);
                SetProp(elem, "globalTextureMipmapLimit", texLimits[i]);
                SetProp(elem, "anisotropicTextures", i == 0 ? 1 : 2);
                SetProp(elem, "antiAliasing", i == 3 ? 4 : (i == 2 ? 2 : 0));
                SetProp(elem, "vSyncCount", vSyncs[i]);
                SetProp(elem, "lodBias", lodBiases[i]);
                SetProp(elem, "streamingMipmapsActive", true);
                SetProp(elem, "streamingMipmapsMemoryBudget", memBudgets[i]);
                SerializedProperty exclProp = elem.FindPropertyRelative("excludedTargetPlatforms");
                if (exclProp != null && exclProp.isArray)
                    exclProp.ClearArray();
                if (rp != null)
                    SetProp(elem, "customRenderPipeline", rp);
            }

            // Default active preset: High (index 2) for smooth 60+ FPS AAA fidelity on RTX 4060 Laptop
            SetProp(qsSo, "m_CurrentQuality", 2);
            qsSo.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        private static void WireSystemsIntoScenes()
        {
            foreach (string scenePath in new[]
            {
                "Assets/CricketArena/Scenes/CricketPrototypeStadium.unity",
                "Assets/CricketArena/Scenes/Stadium.unity"
            })
            {
                if (!File.Exists(scenePath)) continue;
                Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

                GameObject stadium = null;
                foreach (GameObject go in scene.GetRootGameObjects())
                {
                    if (go.name == "Stadium") { stadium = go; break; }
                }

                if (stadium != null)
                {
                    GetOrAdd<CricketVfxManager>(stadium);
                    GetOrAdd<CricketStadiumAmbience>(stadium);
                    GetOrAdd<CricketQualityManager>(stadium);

                    // Prevent legacy StadiumLighting.Start() from overriding CricketAtmosphereController lighting/fog
                    var legacyLighting = stadium.GetComponent<CricketArena.Stadium.StadiumLighting>();
                    if (legacyLighting != null)
                    {
                        legacyLighting.enabled = false;
                        EditorUtility.SetDirty(legacyLighting);
                    }

                    // Add clean LODGroups to distant Exterior Skylines / Stadium Roof / Broadcast Platforms
                    EnsureDistanceLodGroup(stadium.transform.Find("AAA_Architecture/ExteriorEnvironment"), 0.015f);
                    EnsureDistanceLodGroup(stadium.transform.Find("AAA_Architecture/StadiumRoof"), 0.02f);

                    // Enable GPU Instancing across all generated stadium & equipment materials
                    foreach (Renderer r in stadium.GetComponentsInChildren<Renderer>(true))
                    {
                        foreach (Material m in r.sharedMaterials)
                        {
                            if (m != null && !m.enableInstancing)
                            {
                                m.enableInstancing = true;
                                EditorUtility.SetDirty(m);
                            }
                        }
                    }
                }

                if (scenePath.Contains("CricketPrototypeStadium"))
                {
                    var mc = UnityEngine.Object.FindAnyObjectByType<CricketGame.Gameplay.CricketStadiumMatchController>();
                    if (mc != null)
                        GetOrAdd<CricketCinematicCameraRig>(mc.gameObject);
                    else if (stadium != null)
                        GetOrAdd<CricketCinematicCameraRig>(stadium);
                }

                EditorSceneManager.SaveScene(scene, scenePath);
            }
        }

        private static void EnsureDistanceLodGroup(Transform target, float cullTransitionHeight)
        {
            if (target == null) return;
            LODGroup group = GetOrAdd<LODGroup>(target.gameObject);
            Renderer[] rends = target.GetComponentsInChildren<Renderer>(true);
            group.SetLODs(new[] { new LOD(cullTransitionHeight, rends) });
            group.RecalculateBounds();
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            T c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        private static void SetProp(SerializedObject so, string propName, int val)
        {
            SerializedProperty p = so.FindProperty(propName);
            if (p != null) p.intValue = val;
        }

        private static void SetProp(SerializedObject so, string propName, float val)
        {
            SerializedProperty p = so.FindProperty(propName);
            if (p != null) p.floatValue = val;
        }

        private static void SetProp(SerializedObject so, string propName, bool val)
        {
            SerializedProperty p = so.FindProperty(propName);
            if (p != null) p.boolValue = val;
        }

        private static void SetProp(SerializedProperty parent, string relName, string val)
        {
            SerializedProperty p = parent.FindPropertyRelative(relName);
            if (p != null) p.stringValue = val;
        }

        private static void SetProp(SerializedProperty parent, string relName, int val)
        {
            SerializedProperty p = parent.FindPropertyRelative(relName);
            if (p != null) p.intValue = val;
        }

        private static void SetProp(SerializedProperty parent, string relName, float val)
        {
            SerializedProperty p = parent.FindPropertyRelative(relName);
            if (p != null) p.floatValue = val;
        }

        private static void SetProp(SerializedProperty parent, string relName, bool val)
        {
            SerializedProperty p = parent.FindPropertyRelative(relName);
            if (p != null) p.boolValue = val;
        }

        private static void SetProp(SerializedProperty parent, string relName, UnityEngine.Object val)
        {
            SerializedProperty p = parent.FindPropertyRelative(relName);
            if (p != null) p.objectReferenceValue = val;
        }
    }
}
