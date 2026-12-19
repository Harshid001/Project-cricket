using System.Collections.Generic;
using System.IO;
using CricketArena.Stadium;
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
    /// Phase 2 Graphics Foundation setup: builds PBR textures, custom atmospheric skybox,
    /// tuned URP post-processing volume, volumetric floodlight materials, light probes,
    /// reflection probes, and wires CricketAtmosphereController + CricketPostProcessDirector.
    /// </summary>
    public static class CricketGraphicsFoundationBuilder
    {
        public const string GeneratedRoot = "Assets/CricketArena/Generated";
        public const string MaterialFolder = GeneratedRoot + "/Materials";
        public const string SkyboxMatPath = MaterialFolder + "/CricketAtmosphericSky.mat";
        public const string VolumeProfilePath = "Assets/Settings/CricketMatchVolume.asset";

        [MenuItem("Tools/Cricket Arena/Phase 2 - Apply Graphics Foundation")]
        public static void ApplyToActiveAndMergedScenes()
        {
            ApplyToActiveAndMergedScenes(false);
        }

        [MenuItem("Tools/Cricket Arena/Phase 2 - Rebuild Textures & Apply Foundation")]
        public static void RebuildTexturesAndApply()
        {
            ApplyToActiveAndMergedScenes(true);
        }

        public static void ApplyToActiveAndMergedScenes(bool forceTextures)
        {
            CricketPbrTextureGenerator.GenerateAll(forceTextures);
            EnsureMaterials();
            EnsureVolumeProfile();

            foreach (string path in new[]
            {
                "Assets/CricketArena/Scenes/Stadium.unity",
                "Assets/CricketArena/Scenes/CricketPrototypeStadium.unity"
            })
            {
                if (!File.Exists(path)) continue;
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                ApplyToScene(scene);
                EditorSceneManager.SaveScene(scene, path);
            }
            AssetDatabase.SaveAssets();
        }

        public static void ApplyToScene(Scene scene)
        {
            CricketPbrTextureGenerator.GenerateAll(false);
            Material skyMat = EnsureMaterials();
            VolumeProfile volumeProfile = EnsureVolumeProfile();

            GameObject stadiumObj = FindRoot(scene, "Stadium");
            if (stadiumObj == null) return;

            Light sun = FindSun(scene);
            if (sun != null)
            {
                sun.shadows = LightShadows.Soft;
                sun.shadowBias = 0.03f;
                sun.shadowNormalBias = 0.25f;
                RenderSettings.sun = sun;
            }

            // Ensure Main Camera + all Camera rigs use Skybox clear & post-processing
            foreach (Camera cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.allowHDR = true;
                var urp = GetOrAddComponent<UniversalAdditionalCameraData>(cam.gameObject);
                urp.renderPostProcessing = true;
                urp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                urp.antialiasingQuality = AntialiasingQuality.High;
                urp.volumeLayerMask = ~0;
            }

            // Global Post-Process Volume
            GameObject volObj = FindRoot(scene, "Cricket Cinematic Post Process");
            if (volObj == null) volObj = new GameObject("Cricket Cinematic Post Process");
            Volume vol = GetOrAddComponent<Volume>(volObj);
            vol.isGlobal = true;
            vol.priority = 1f;
            vol.weight = 1f;
            vol.sharedProfile = volumeProfile;

            // Light Probe Grid & Reflection Probes
            EnsureProbes(stadiumObj.transform);

            // Atmosphere Controller
            CricketAtmosphereController atmosphere = GetOrAddComponent<CricketAtmosphereController>(stadiumObj);

            var floodLights = new List<Light>();
            var lampRenderers = new List<Renderer>();
            var beamRenderers = new List<Renderer>();
            Transform floodParent = stadiumObj.transform.Find("Floodlights");
            if (floodParent != null)
            {
                foreach (Light l in floodParent.GetComponentsInChildren<Light>(true))
                    floodLights.Add(l);
                foreach (Renderer r in floodParent.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name.Contains("LampBank") || r.name.Contains("LampPanel"))
                        lampRenderers.Add(r);
                    else if (r.name.Contains("VolumetricBeam"))
                        beamRenderers.Add(r);
                }
            }

            var concourseLights = new List<Light>();
            Transform concourseParent = stadiumObj.transform.Find("AAA_Architecture/ConcourseLights");
            if (concourseParent != null)
            {
                foreach (Light l in concourseParent.GetComponentsInChildren<Light>(true))
                    concourseLights.Add(l);
            }

            atmosphere.Configure(
                skyMat,
                sun,
                floodLights.ToArray(),
                concourseLights.ToArray(),
                lampRenderers.ToArray(),
                beamRenderers.ToArray());

            CricketPostProcessDirector ppDirector = GetOrAddComponent<CricketPostProcessDirector>(volObj);

            EditorUtility.SetDirty(stadiumObj);
            EditorUtility.SetDirty(volObj);
        }

        public static Material EnsureMaterials()
        {
            EnsureFolder(GeneratedRoot);
            EnsureFolder(MaterialFolder);

            Shader skyShader = Shader.Find("Cricket/AtmosphericSky");
            if (skyShader == null) skyShader = Shader.Find("Skybox/Procedural");
            Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(SkyboxMatPath);
            if (skyMat == null)
            {
                skyMat = new Material(skyShader) { name = "CricketAtmosphericSky" };
                AssetDatabase.CreateAsset(skyMat, SkyboxMatPath);
            }
            else if (skyMat.shader != skyShader)
            {
                skyMat.shader = skyShader;
            }
            EditorUtility.SetDirty(skyMat);

            // Upgrade legacy Generated materials to use our new compressed PBR texture maps
            UpgradeLitMaterial(GeneratedRoot + "/Concrete.mat",
                "Concrete_Albedo.png", "Concrete_Normal.png", new Color(0.84f, 0.85f, 0.87f), 0f, 0.16f, 0.9f, new Vector2(12f, 12f));
            UpgradeLitMaterial(GeneratedRoot + "/Metal.mat",
                "BrushedSteel_Albedo.png", "BrushedSteel_Normal.png", new Color(0.76f, 0.78f, 0.82f), 0.78f, 0.44f, 0.7f, new Vector2(6f, 6f));
            UpgradeLitMaterial(GeneratedRoot + "/RoofMetal.mat",
                "RoofCladding_Albedo.png", "RoofCladding_Normal.png", new Color(0.78f, 0.82f, 0.85f), 0.65f, 0.46f, 1.0f, new Vector2(24f, 6f));
            UpgradeLitMaterial(GeneratedRoot + "/RoofTruss.mat",
                "BrushedSteel_Albedo.png", "BrushedSteel_Normal.png", new Color(0.28f, 0.32f, 0.36f), 0.75f, 0.38f, 0.7f, new Vector2(4f, 4f));
            UpgradeLitMaterial(GeneratedRoot + "/Wood.mat",
                "WoodStump_Albedo.png", "WoodStump_Normal.png", new Color(0.92f, 0.90f, 0.86f), 0f, 0.24f, 0.8f, Vector2.one);
            UpgradeLitMaterial(GeneratedRoot + "/BoundaryRope.mat",
                "BoundaryRope_Albedo.png", "BoundaryRope_Normal.png", new Color(0.94f, 0.93f, 0.91f), 0f, 0.16f, 0.8f, Vector2.one);
            UpgradeLitMaterial(GeneratedRoot + "/BatWillow.mat",
                "Willow_Albedo.png", "Willow_Normal.png", new Color(0.94f, 0.91f, 0.86f), 0f, 0.20f, 0.9f, Vector2.one);
            UpgradeLitMaterial(GeneratedRoot + "/BatGrip.mat",
                "BatGrip_Albedo.png", "BatGrip_Normal.png", Color.white, 0f, 0.20f, 1.2f, new Vector2(2f, 3f));

            // Suppress grazing-angle sky mirror glare on fallback Grass.mat
            Material grassMat = AssetDatabase.LoadAssetAtPath<Material>(GeneratedRoot + "/Grass.mat");
            if (grassMat != null)
            {
                grassMat.DisableKeyword("_SPECULAR_SETUP");
                grassMat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                grassMat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                if (grassMat.HasProperty("_WorkflowMode")) grassMat.SetFloat("_WorkflowMode", 0f);
                if (grassMat.HasProperty("_Metallic")) grassMat.SetFloat("_Metallic", 0f);
                if (grassMat.HasProperty("_Smoothness")) grassMat.SetFloat("_Smoothness", 0.04f);
                if (grassMat.HasProperty("_Glossiness")) grassMat.SetFloat("_Glossiness", 0.04f);
                if (grassMat.HasProperty("_SpecularHighlights")) grassMat.SetFloat("_SpecularHighlights", 0f);
                if (grassMat.HasProperty("_EnvironmentReflections")) grassMat.SetFloat("_EnvironmentReflections", 0f);
                if (grassMat.HasProperty("_ScreenSpaceReflections")) grassMat.SetFloat("_ScreenSpaceReflections", 0f);
                if (grassMat.HasProperty("_BaseColor")) grassMat.SetColor("_BaseColor", new Color(0.82f, 0.86f, 0.80f));
                EditorUtility.SetDirty(grassMat);
            }

            // Fix sightscreen material so it is bright architectural off-white matte (never solid black!)
            Material sightscreen = AssetDatabase.LoadAssetAtPath<Material>(GeneratedRoot + "/Sightscreen.mat");
            if (sightscreen != null)
            {
                sightscreen.color = new Color(0.92f, 0.92f, 0.89f);
                if (sightscreen.HasProperty("_BaseColor")) sightscreen.SetColor("_BaseColor", new Color(0.92f, 0.92f, 0.89f));
                if (sightscreen.HasProperty("_Smoothness")) sightscreen.SetFloat("_Smoothness", 0.14f);
                if (sightscreen.HasProperty("_Metallic")) sightscreen.SetFloat("_Metallic", 0f);
                EditorUtility.SetDirty(sightscreen);
            }

            // Volumetric beam material
            Shader beamShader = Shader.Find("Cricket/VolumetricLightBeam");
            if (beamShader != null)
            {
                string beamPath = MaterialFolder + "/FloodlightBeam.mat";
                Material beamMat = AssetDatabase.LoadAssetAtPath<Material>(beamPath);
                if (beamMat == null)
                {
                    beamMat = new Material(beamShader) { name = "FloodlightBeam" };
                    AssetDatabase.CreateAsset(beamMat, beamPath);
                }
                beamMat.SetColor("_BeamColor", new Color(0.92f, 0.95f, 1.0f, 0.10f));
                beamMat.SetFloat("_FadePower", 2.5f);
                beamMat.SetFloat("_VerticalFade", 1.7f);
                EditorUtility.SetDirty(beamMat);
            }

            return skyMat;
        }

        public static void UpgradeLitMaterial(string matPath, string albedoFile, string normalFile, Color tint,
            float metallic, float smoothness, float bumpScale, Vector2 tiling)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit");
                if (lit == null) return;
                mat = new Material(lit) { name = Path.GetFileNameWithoutExtension(matPath) };
                AssetDatabase.CreateAsset(mat, matPath);
            }

            Texture2D albedo = string.IsNullOrEmpty(albedoFile) ? null : CricketPbrTextureGenerator.Load(albedoFile);
            Texture2D normal = string.IsNullOrEmpty(normalFile) ? null : CricketPbrTextureGenerator.Load(normalFile);

            if (albedo != null)
            {
                mat.mainTexture = albedo;
                if (mat.HasProperty("_BaseMap"))
                {
                    mat.SetTexture("_BaseMap", albedo);
                    mat.SetTextureScale("_BaseMap", tiling);
                }
            }
            if (normal != null)
            {
                if (mat.HasProperty("_BumpMap"))
                {
                    mat.SetTexture("_BumpMap", normal);
                    mat.SetTextureScale("_BumpMap", tiling);
                }
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }
            mat.DisableKeyword("_SPECULAR_SETUP");
            if (mat.HasProperty("_WorkflowMode")) mat.SetFloat("_WorkflowMode", 0f);
            mat.color = tint;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
        }

        public static VolumeProfile EnsureVolumeProfile()
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.name = "CricketMatchVolume";
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }

            Tonemapping tone = GetOrAdd<Tonemapping>(profile);
            tone.mode.value = TonemappingMode.ACES;
            tone.mode.overrideState = true;

            ColorAdjustments color = GetOrAdd<ColorAdjustments>(profile);
            color.postExposure.value = 0f;
            color.postExposure.overrideState = true;
            color.contrast.value = 11f;
            color.contrast.overrideState = true;
            color.saturation.value = 8f;
            color.saturation.overrideState = true;

            SplitToning split = GetOrAdd<SplitToning>(profile);
            split.shadows.value = new Color(0.47f, 0.50f, 0.55f, 1f);
            split.shadows.overrideState = true;
            split.highlights.value = new Color(0.54f, 0.51f, 0.47f, 1f);
            split.highlights.overrideState = true;
            split.balance.value = 6f;
            split.balance.overrideState = true;

            Bloom bloom = GetOrAdd<Bloom>(profile);
            bloom.threshold.value = 1.18f;
            bloom.threshold.overrideState = true;
            bloom.intensity.value = 0.16f;
            bloom.intensity.overrideState = true;
            bloom.scatter.value = 0.65f;
            bloom.scatter.overrideState = true;
            bloom.highQualityFiltering.value = true;
            bloom.highQualityFiltering.overrideState = true;

            Vignette vignette = GetOrAdd<Vignette>(profile);
            vignette.intensity.value = 0.09f;
            vignette.intensity.overrideState = true;
            vignette.smoothness.value = 0.55f;
            vignette.smoothness.overrideState = true;

            FilmGrain grain = GetOrAdd<FilmGrain>(profile);
            grain.type.value = FilmGrainLookup.Thin1;
            grain.type.overrideState = true;
            grain.intensity.value = 0.012f;
            grain.intensity.overrideState = true;

            // Cinematic-only DepthOfField & MotionBlur (inactive during normal batting/bowling)
            DepthOfField dof = GetOrAdd<DepthOfField>(profile);
            dof.mode.value = DepthOfFieldMode.Bokeh;
            dof.mode.overrideState = true;
            dof.focusDistance.value = 18f;
            dof.focusDistance.overrideState = true;
            dof.focalLength.value = 50f;
            dof.focalLength.overrideState = true;
            dof.aperture.value = 5.6f;
            dof.aperture.overrideState = true;
            dof.active = false;

            MotionBlur blur = GetOrAdd<MotionBlur>(profile);
            blur.quality.value = MotionBlurQuality.Medium;
            blur.quality.overrideState = true;
            blur.intensity.value = 0.2f;
            blur.intensity.overrideState = true;
            blur.active = false;

            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static void EnsureProbes(Transform stadium)
        {
            Transform probes = stadium.Find("Light Probes");
            if (probes == null)
            {
                probes = new GameObject("Light Probes").transform;
                probes.SetParent(stadium, false);
            }

            ReflectionProbe mainProbe = GetOrAddComponent<ReflectionProbe>(probes.gameObject);
            mainProbe.intensity = 0.85f;
            mainProbe.size = new Vector3(240f, 70f, 240f);
            mainProbe.center = new Vector3(0f, 22f, 0f);
            mainProbe.resolution = 256;
            mainProbe.mode = ReflectionProbeMode.Realtime;
            mainProbe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            mainProbe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;

            LightProbeGroup group = GetOrAddComponent<LightProbeGroup>(probes.gameObject);
            var positions = new List<Vector3>();
            // Dense pitch & inner-circle grid
            for (int x = -5; x <= 5; x++)
            {
                for (int z = -6; z <= 6; z++)
                {
                    positions.Add(new Vector3(x * 5f, 0.5f, z * 5f));
                    positions.Add(new Vector3(x * 5f, 2.8f, z * 5f));
                }
            }
            // Outfield & boundary ring probes
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI * 2f / 16f;
                foreach (float r in new[] { 46f, 68f, 84f })
                {
                    float yLow = r > 74f ? 3.5f : 0.6f;
                    float yHigh = r > 74f ? 12f : 4.0f;
                    positions.Add(new Vector3(Mathf.Sin(a) * r, yLow, Mathf.Cos(a) * r));
                    positions.Add(new Vector3(Mathf.Sin(a) * r, yHigh, Mathf.Cos(a) * r));
                }
            }
            group.probePositions = positions.ToArray();
            EditorUtility.SetDirty(probes.gameObject);
        }

        private static T GetOrAddComponent<T>(GameObject go) where T : Component
        {
            T comp = go.GetComponent<T>();
            return comp != null ? comp : go.AddComponent<T>();
        }

        private static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet<T>(out T comp))
            {
                comp = profile.Add<T>(true);
                if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(comp)))
                    AssetDatabase.AddObjectToAsset(comp, profile);
            }
            comp.active = true;
            EditorUtility.SetDirty(comp);
            return comp;
        }

        private static GameObject FindRoot(Scene scene, string name)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name == name) return root;
            return null;
        }

        private static Light FindSun(Scene scene)
        {
            GameObject sunObj = FindRoot(scene, "Sun");
            if (sunObj != null && sunObj.TryGetComponent<Light>(out Light sun)) return sun;
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) return l;
            return null;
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
