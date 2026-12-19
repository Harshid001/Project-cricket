using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace CricketArena.Stadium
{
    public enum CricketWeatherPreset
    {
        ClearAfternoon = 0,
        OvercastCloudy = 1,
        GoldenSunset = 2,
        DuskTwilight = 3,
        NightFloodlit = 4,
        LightRain = 5
    }

    /// <summary>
    /// Configurable atmosphere, time-of-day, lighting, wind, and weather system.
    /// Drives the custom atmospheric skybox, directional sun, multi-bank stadium floodlights,
    /// volumetric beams, concourse fill lights, ambient trilight GI, fog, and global turf/wind shaders.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class CricketAtmosphereController : MonoBehaviour
    {
        [Serializable]
        private struct AtmosphereState
        {
            public Vector3 sunEuler;
            public Color sunColor;
            public float sunIntensity;
            public float shadowStrength;
            public Color skyTop;
            public Color skyMid;
            public Color skyHorizon;
            public Color skyGround;
            public Color sunDiscColor;
            public Color sunHaloColor;
            public Color cloudShadow;
            public Color cloudLight;
            public float cloudCoverage;
            public float cloudOpacity;
            public float starIntensity;
            public float cityGlow;
            public float skyExposure;
            public Color ambientSky;
            public Color ambientEquator;
            public Color ambientGround;
            public Color fogColor;
            public float fogStart;
            public float fogEnd;
            public float floodlightFactor;
            public float volumetricAlpha;
            public float rainIntensity;
            public float surfaceWetness;
            public float windStrength;
            public float postExposure;
        }

        private static readonly int SkyTopId = Shader.PropertyToID("_SkyTopColor");
        private static readonly int SkyMidId = Shader.PropertyToID("_SkyMidColor");
        private static readonly int SkyHorizonId = Shader.PropertyToID("_SkyHorizonColor");
        private static readonly int GroundColorId = Shader.PropertyToID("_GroundColor");
        private static readonly int SunDiscColorId = Shader.PropertyToID("_SunDiscColor");
        private static readonly int SunHaloColorId = Shader.PropertyToID("_SunHaloColor");
        private static readonly int SunDirectionId = Shader.PropertyToID("_SunDirection");
        private static readonly int CloudTintId = Shader.PropertyToID("_CloudTint");
        private static readonly int CloudLightId = Shader.PropertyToID("_CloudLightColor");
        private static readonly int CloudCoverageId = Shader.PropertyToID("_CloudCoverage");
        private static readonly int CloudOpacityId = Shader.PropertyToID("_CloudOpacity");
        private static readonly int StarIntensityId = Shader.PropertyToID("_StarIntensity");
        private static readonly int CityGlowId = Shader.PropertyToID("_CityGlowIntensity");
        private static readonly int ExposureId = Shader.PropertyToID("_Exposure");

        private static readonly int GlobalWindDirId = Shader.PropertyToID("_CricketWindDir");
        private static readonly int GlobalWindStrengthId = Shader.PropertyToID("_CricketWindStrength");
        private static readonly int GlobalWetnessId = Shader.PropertyToID("_CricketRainWetness");
        private static readonly int GlobalNightFactorId = Shader.PropertyToID("_CricketNightFactor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [Header("Active Atmosphere")]
        [SerializeField] private CricketWeatherPreset activePreset = CricketWeatherPreset.ClearAfternoon;
        [SerializeField, Min(0.1f)] private float transitionSpeed = 1.6f;
        [SerializeField] private Vector2 windDirectionXZ = new Vector2(0.85f, 0.52f);
        [SerializeField] private bool enableHotkeyCycle = true;

        [Header("Scene References")]
        [SerializeField] private Material skyboxMaterial;
        [SerializeField] private Light sunLight;
        [SerializeField] private Light[] floodlights = Array.Empty<Light>();
        [SerializeField] private Light[] concourseLights = Array.Empty<Light>();
        [SerializeField] private Renderer[] lampBankRenderers = Array.Empty<Renderer>();
        [SerializeField] private Renderer[] volumetricBeamRenderers = Array.Empty<Renderer>();
        [SerializeField] private ParticleSystem rainParticleSystem;

        [Header("Floodlight Tuning")]
        [SerializeField] private float primaryFloodlightIntensity = 26000f;
        [SerializeField] private float concourseLightIntensity = 220f;

        private AtmosphereState current;
        private AtmosphereState target;
        private bool initialized;
        private MaterialPropertyBlock lampMpb;
        private MaterialPropertyBlock beamMpb;

        public CricketWeatherPreset ActivePreset => activePreset;
        public float CurrentRainIntensity => current.rainIntensity;
        public float CurrentSurfaceWetness => current.surfaceWetness;
        public float CurrentFloodlightFactor => current.floodlightFactor;
        public float CurrentPostExposure => current.postExposure;
        public float CurrentWindStrength => current.windStrength;
        public Vector2 WindDirectionXZ => windDirectionXZ.sqrMagnitude > 0.001f ? windDirectionXZ.normalized : new Vector2(1f, 0f);

        public event Action<CricketWeatherPreset> PresetChanged;

        public void SetRainParticleSystem(ParticleSystem rainSystem)
        {
            if (rainSystem != null)
                rainParticleSystem = rainSystem;
        }

        public void Configure(
            Material skyMat,
            Light sun,
            Light[] mainFloodlights,
            Light[] fillLights,
            Renderer[] lampRenderers,
            Renderer[] beamRenderers,
            ParticleSystem rainSystem = null)
        {
            skyboxMaterial = skyMat;
            sunLight = sun;
            floodlights = mainFloodlights ?? Array.Empty<Light>();
            concourseLights = fillLights ?? Array.Empty<Light>();
            lampBankRenderers = lampRenderers ?? Array.Empty<Renderer>();
            volumetricBeamRenderers = beamRenderers ?? Array.Empty<Renderer>();
            if (primaryFloodlightIntensity < 20000f || primaryFloodlightIntensity > 32000f) primaryFloodlightIntensity = 26000f;
            if (rainSystem != null) rainParticleSystem = rainSystem;
            ApplyImmediate(activePreset);
        }

        public void SetPreset(CricketWeatherPreset preset, bool instant = false)
        {
            activePreset = preset;
            target = BuildState(preset);
            if (!initialized || instant || !Application.isPlaying)
            {
                current = target;
                initialized = true;
                ApplyState(current);
            }
            PresetChanged?.Invoke(preset);
        }

        public void CyclePreset()
        {
            int count = Enum.GetValues(typeof(CricketWeatherPreset)).Length;
            int next = ((int)activePreset + 1) % count;
            SetPreset((CricketWeatherPreset)next, instant: false);
        }

        public void ApplyImmediate(CricketWeatherPreset preset)
        {
            activePreset = preset;
            target = BuildState(preset);
            current = target;
            initialized = true;
            ApplyState(current);
        }

        private void OnEnable()
        {
            AutoDiscoverMissingReferences();
            ApplyImmediate(activePreset);
        }

        private void OnValidate()
        {
            target = BuildState(activePreset);
            if (!Application.isPlaying)
            {
                current = target;
                initialized = true;
                ApplyState(current);
            }
        }

        private void Update()
        {
            if (Application.isPlaying && enableHotkeyCycle)
            {
                Keyboard kb = Keyboard.current;
                if (kb != null && kb.f5Key != null && kb.f5Key.wasPressedThisFrame)
                    CyclePreset();
            }

            if (!initialized)
            {
                ApplyImmediate(activePreset);
                return;
            }

            if (!Application.isPlaying)
                return;

            float dt = Mathf.Min(0.05f, Time.deltaTime);
            float t = 1f - Mathf.Exp(-transitionSpeed * dt);
            current = LerpState(current, target, t);
            ApplyState(current);
        }

        private void AutoDiscoverMissingReferences()
        {
            if (sunLight == null)
            {
                GameObject sunObj = GameObject.Find("Sun");
                if (sunObj != null) sunLight = sunObj.GetComponent<Light>();
            }
            if (skyboxMaterial == null && RenderSettings.skybox != null &&
                RenderSettings.skybox.shader != null &&
                RenderSettings.skybox.shader.name == "Cricket/AtmosphericSky")
            {
                skyboxMaterial = RenderSettings.skybox;
            }
        }

        private void ApplyState(AtmosphereState s)
        {
            if (sunLight != null)
            {
                RenderSettings.sun = sunLight;
                sunLight.transform.rotation = Quaternion.Euler(s.sunEuler);
                sunLight.color = s.sunColor;
                sunLight.intensity = s.sunIntensity;
                sunLight.shadowStrength = s.shadowStrength;
                sunLight.enabled = s.sunIntensity > 0.01f;
            }

            Vector3 sunForward = sunLight != null
                ? -sunLight.transform.forward
                : Quaternion.Euler(s.sunEuler) * Vector3.back;

            if (skyboxMaterial != null)
            {
                RenderSettings.skybox = skyboxMaterial;
                skyboxMaterial.SetColor(SkyTopId, s.skyTop);
                skyboxMaterial.SetColor(SkyMidId, s.skyMid);
                skyboxMaterial.SetColor(SkyHorizonId, s.skyHorizon);
                skyboxMaterial.SetColor(GroundColorId, s.skyGround);
                skyboxMaterial.SetColor(SunDiscColorId, s.sunDiscColor);
                skyboxMaterial.SetColor(SunHaloColorId, s.sunHaloColor);
                skyboxMaterial.SetVector(SunDirectionId, new Vector4(sunForward.x, sunForward.y, sunForward.z, 0f));
                skyboxMaterial.SetColor(CloudTintId, s.cloudShadow);
                skyboxMaterial.SetColor(CloudLightId, s.cloudLight);
                skyboxMaterial.SetFloat(CloudCoverageId, s.cloudCoverage);
                skyboxMaterial.SetFloat(CloudOpacityId, s.cloudOpacity);
                skyboxMaterial.SetFloat(StarIntensityId, s.starIntensity);
                skyboxMaterial.SetFloat(CityGlowId, s.cityGlow);
                skyboxMaterial.SetFloat(ExposureId, s.skyExposure);
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = s.ambientSky;
            RenderSettings.ambientEquatorColor = s.ambientEquator;
            RenderSettings.ambientGroundColor = s.ambientGround;
            RenderSettings.ambientIntensity = 1f;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = s.fogColor;
            RenderSettings.fogStartDistance = s.fogStart;
            RenderSettings.fogEndDistance = s.fogEnd;

            // Update cameras clear flags to always use Skybox (never flat void)
            if (Camera.main != null)
                Camera.main.clearFlags = CameraClearFlags.Skybox;

            bool floodOn = s.floodlightFactor > 0.02f;
            if (floodlights != null)
            {
                for (int i = 0; i < floodlights.Length; i++)
                {
                    Light l = floodlights[i];
                    if (l == null) continue;
                    l.enabled = floodOn;
                    bool isRoofPod = l.gameObject.name.IndexOf("RoofPod", StringComparison.OrdinalIgnoreCase) >= 0;
                    float scale = isRoofPod ? 0.12f : 1.0f;
                    l.intensity = primaryFloodlightIntensity * scale * s.floodlightFactor;
                }
            }

            if (concourseLights != null)
            {
                for (int i = 0; i < concourseLights.Length; i++)
                {
                    Light l = concourseLights[i];
                    if (l == null) continue;
                    l.enabled = floodOn || s.ambientSky.grayscale < 0.45f;
                    l.intensity = concourseLightIntensity * Mathf.Max(0.22f, s.floodlightFactor);
                }
            }

            if (lampBankRenderers != null && lampBankRenderers.Length > 0)
            {
                if (lampMpb == null) lampMpb = new MaterialPropertyBlock();
                Color em = Color.Lerp(new Color(0.18f, 0.20f, 0.22f), new Color(3.6f, 3.8f, 4.1f), s.floodlightFactor);
                lampMpb.SetColor(EmissionColorId, em);
                for (int i = 0; i < lampBankRenderers.Length; i++)
                {
                    Renderer r = lampBankRenderers[i];
                    if (r != null) r.SetPropertyBlock(lampMpb);
                }
            }

            if (volumetricBeamRenderers != null && volumetricBeamRenderers.Length > 0)
            {
                if (beamMpb == null) beamMpb = new MaterialPropertyBlock();
                bool showBeams = s.volumetricAlpha > 0.005f;
                beamMpb.SetColor("_BeamColor", new Color(0.90f, 0.94f, 1.0f, s.volumetricAlpha));
                for (int i = 0; i < volumetricBeamRenderers.Length; i++)
                {
                    Renderer r = volumetricBeamRenderers[i];
                    if (r == null) continue;
                    r.enabled = showBeams;
                    if (showBeams) r.SetPropertyBlock(beamMpb);
                }
            }

            if (rainParticleSystem != null)
            {
                var emission = rainParticleSystem.emission;
                emission.rateOverTime = s.rainIntensity * 900f;
                if (s.rainIntensity > 0.02f)
                {
                    if (!rainParticleSystem.isPlaying) rainParticleSystem.Play();
                }
                else if (rainParticleSystem.isPlaying)
                {
                    rainParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }

            Vector2 wDir = WindDirectionXZ;
            Shader.SetGlobalVector(GlobalWindDirId, new Vector4(wDir.x, 0f, wDir.y, 0f));
            Shader.SetGlobalFloat(GlobalWindStrengthId, s.windStrength);
            Shader.SetGlobalFloat(GlobalWetnessId, s.surfaceWetness);
            Shader.SetGlobalFloat(GlobalNightFactorId, s.floodlightFactor);
        }

        private static AtmosphereState BuildState(CricketWeatherPreset preset)
        {
            switch (preset)
            {
                case CricketWeatherPreset.OvercastCloudy:
                    return new AtmosphereState
                    {
                        sunEuler = new Vector3(48f, -35f, 0f),
                        sunColor = new Color(0.92f, 0.95f, 1.00f),
                        sunIntensity = 1.45f,
                        shadowStrength = 0.42f,
                        skyTop = new Color(0.32f, 0.40f, 0.50f),
                        skyMid = new Color(0.48f, 0.54f, 0.62f),
                        skyHorizon = new Color(0.64f, 0.69f, 0.74f),
                        skyGround = new Color(0.20f, 0.23f, 0.19f),
                        sunDiscColor = new Color(0.90f, 0.92f, 0.96f),
                        sunHaloColor = new Color(0.75f, 0.79f, 0.85f),
                        cloudShadow = new Color(0.46f, 0.50f, 0.56f),
                        cloudLight = new Color(0.78f, 0.82f, 0.86f),
                        cloudCoverage = 0.82f,
                        cloudOpacity = 0.92f,
                        starIntensity = 0f,
                        cityGlow = 0f,
                        skyExposure = 0.95f,
                        ambientSky = new Color(0.56f, 0.62f, 0.70f),
                        ambientEquator = new Color(0.38f, 0.42f, 0.40f),
                        ambientGround = new Color(0.20f, 0.22f, 0.16f),
                        fogColor = new Color(0.62f, 0.67f, 0.72f),
                        fogStart = 120f,
                        fogEnd = 310f,
                        floodlightFactor = 0.25f,
                        volumetricAlpha = 0f,
                        rainIntensity = 0f,
                        surfaceWetness = 0.10f,
                        windStrength = 0.55f,
                        postExposure = 0.05f
                    };

                case CricketWeatherPreset.GoldenSunset:
                    return new AtmosphereState
                    {
                        sunEuler = new Vector3(14f, -62f, 0f),
                        sunColor = new Color(1.00f, 0.66f, 0.36f),
                        sunIntensity = 2.35f,
                        shadowStrength = 0.82f,
                        skyTop = new Color(0.14f, 0.24f, 0.48f),
                        skyMid = new Color(0.46f, 0.38f, 0.50f),
                        skyHorizon = new Color(0.95f, 0.56f, 0.30f),
                        skyGround = new Color(0.20f, 0.16f, 0.12f),
                        sunDiscColor = new Color(1.00f, 0.78f, 0.42f),
                        sunHaloColor = new Color(1.00f, 0.52f, 0.22f),
                        cloudShadow = new Color(0.42f, 0.30f, 0.38f),
                        cloudLight = new Color(1.00f, 0.70f, 0.44f),
                        cloudCoverage = 0.42f,
                        cloudOpacity = 0.80f,
                        starIntensity = 0.05f,
                        cityGlow = 0.15f,
                        skyExposure = 1.05f,
                        ambientSky = new Color(0.44f, 0.40f, 0.55f),
                        ambientEquator = new Color(0.48f, 0.36f, 0.28f),
                        ambientGround = new Color(0.20f, 0.16f, 0.11f),
                        fogColor = new Color(0.76f, 0.55f, 0.42f),
                        fogStart = 135f,
                        fogEnd = 330f,
                        floodlightFactor = 0.55f,
                        volumetricAlpha = 0.045f,
                        rainIntensity = 0f,
                        surfaceWetness = 0f,
                        windStrength = 0.35f,
                        postExposure = 0.05f
                    };

                case CricketWeatherPreset.DuskTwilight:
                    return new AtmosphereState
                    {
                        sunEuler = new Vector3(4f, -74f, 0f),
                        sunColor = new Color(0.94f, 0.54f, 0.34f),
                        sunIntensity = 0.75f,
                        shadowStrength = 0.55f,
                        skyTop = new Color(0.04f, 0.08f, 0.22f),
                        skyMid = new Color(0.14f, 0.16f, 0.34f),
                        skyHorizon = new Color(0.48f, 0.30f, 0.34f),
                        skyGround = new Color(0.07f, 0.08f, 0.10f),
                        sunDiscColor = new Color(1.00f, 0.62f, 0.32f),
                        sunHaloColor = new Color(0.85f, 0.42f, 0.26f),
                        cloudShadow = new Color(0.16f, 0.16f, 0.26f),
                        cloudLight = new Color(0.68f, 0.42f, 0.38f),
                        cloudCoverage = 0.35f,
                        cloudOpacity = 0.68f,
                        starIntensity = 0.45f,
                        cityGlow = 0.50f,
                        skyExposure = 0.95f,
                        ambientSky = new Color(0.18f, 0.22f, 0.36f),
                        ambientEquator = new Color(0.18f, 0.16f, 0.22f),
                        ambientGround = new Color(0.07f, 0.08f, 0.06f),
                        fogColor = new Color(0.24f, 0.20f, 0.28f),
                        fogStart = 140f,
                        fogEnd = 340f,
                        floodlightFactor = 0.88f,
                        volumetricAlpha = 0.09f,
                        rainIntensity = 0f,
                        surfaceWetness = 0.05f,
                        windStrength = 0.25f,
                        postExposure = 0.10f
                    };

                case CricketWeatherPreset.NightFloodlit:
                    return new AtmosphereState
                    {
                        sunEuler = new Vector3(52f, -32f, 0f),
                        sunColor = new Color(0.55f, 0.68f, 0.95f),
                        sunIntensity = 0.14f, // Subtle crisp moonlight rim so outfield/upper bowl retain silhouette
                        shadowStrength = 0.35f,
                        skyTop = new Color(0.012f, 0.020f, 0.055f),
                        skyMid = new Color(0.022f, 0.036f, 0.085f),
                        skyHorizon = new Color(0.055f, 0.075f, 0.135f),
                        skyGround = new Color(0.015f, 0.018f, 0.025f),
                        sunDiscColor = new Color(0.70f, 0.80f, 1.00f),
                        sunHaloColor = new Color(0.20f, 0.28f, 0.45f),
                        cloudShadow = new Color(0.03f, 0.04f, 0.08f),
                        cloudLight = new Color(0.09f, 0.11f, 0.18f),
                        cloudCoverage = 0.28f,
                        cloudOpacity = 0.48f,
                        starIntensity = 1.25f,
                        cityGlow = 0.72f,
                        skyExposure = 0.95f,
                        ambientSky = new Color(0.11f, 0.14f, 0.24f),
                        ambientEquator = new Color(0.085f, 0.10f, 0.15f),
                        ambientGround = new Color(0.035f, 0.042f, 0.032f),
                        fogColor = new Color(0.04f, 0.055f, 0.10f),
                        fogStart = 120f,
                        fogEnd = 330f,
                        floodlightFactor = 1.10f,
                        volumetricAlpha = 0.12f,
                        rainIntensity = 0f,
                        surfaceWetness = 0.10f,
                        windStrength = 0.22f,
                        postExposure = 0.02f
                    };

                case CricketWeatherPreset.LightRain:
                    return new AtmosphereState
                    {
                        sunEuler = new Vector3(44f, -40f, 0f),
                        sunColor = new Color(0.84f, 0.89f, 0.96f),
                        sunIntensity = 1.15f,
                        shadowStrength = 0.35f,
                        skyTop = new Color(0.20f, 0.26f, 0.34f),
                        skyMid = new Color(0.32f, 0.38f, 0.45f),
                        skyHorizon = new Color(0.46f, 0.52f, 0.58f),
                        skyGround = new Color(0.14f, 0.17f, 0.14f),
                        sunDiscColor = new Color(0.82f, 0.86f, 0.92f),
                        sunHaloColor = new Color(0.65f, 0.70f, 0.78f),
                        cloudShadow = new Color(0.28f, 0.32f, 0.38f),
                        cloudLight = new Color(0.55f, 0.60f, 0.66f),
                        cloudCoverage = 0.92f,
                        cloudOpacity = 0.96f,
                        starIntensity = 0f,
                        cityGlow = 0f,
                        skyExposure = 0.92f,
                        ambientSky = new Color(0.46f, 0.52f, 0.60f),
                        ambientEquator = new Color(0.32f, 0.36f, 0.35f),
                        ambientGround = new Color(0.16f, 0.18f, 0.13f),
                        fogColor = new Color(0.45f, 0.51f, 0.57f),
                        fogStart = 95f,
                        fogEnd = 260f,
                        floodlightFactor = 0.68f,
                        volumetricAlpha = 0.06f,
                        rainIntensity = 0.65f,
                        surfaceWetness = 0.75f,
                        windStrength = 0.85f,
                        postExposure = 0.10f
                    };

                case CricketWeatherPreset.ClearAfternoon:
                default:
                    return new AtmosphereState
                    {
                        sunEuler = new Vector3(38f, -34f, 0f),
                        sunColor = new Color(1.00f, 0.95f, 0.87f),
                        sunIntensity = 2.25f,
                        shadowStrength = 0.78f,
                        skyTop = new Color(0.13f, 0.35f, 0.72f),
                        skyMid = new Color(0.34f, 0.59f, 0.87f),
                        skyHorizon = new Color(0.70f, 0.83f, 0.93f),
                        skyGround = new Color(0.20f, 0.24f, 0.16f),
                        sunDiscColor = new Color(1.00f, 0.95f, 0.82f),
                        sunHaloColor = new Color(1.00f, 0.86f, 0.66f),
                        cloudShadow = new Color(0.68f, 0.74f, 0.82f),
                        cloudLight = new Color(1.00f, 0.99f, 0.96f),
                        cloudCoverage = 0.34f,
                        cloudOpacity = 0.70f,
                        starIntensity = 0f,
                        cityGlow = 0f,
                        skyExposure = 1.0f,
                        ambientSky = new Color(0.52f, 0.68f, 0.90f),
                        ambientEquator = new Color(0.38f, 0.45f, 0.34f),
                        ambientGround = new Color(0.22f, 0.25f, 0.17f),
                        fogColor = new Color(0.68f, 0.79f, 0.90f),
                        fogStart = 155f,
                        fogEnd = 360f,
                        floodlightFactor = 0f,
                        volumetricAlpha = 0f,
                        rainIntensity = 0f,
                        surfaceWetness = 0f,
                        windStrength = 0.32f,
                        postExposure = 0f
                    };
            }
        }

        private static AtmosphereState LerpState(AtmosphereState a, AtmosphereState b, float t)
        {
            return new AtmosphereState
            {
                sunEuler = new Vector3(
                    Mathf.LerpAngle(a.sunEuler.x, b.sunEuler.x, t),
                    Mathf.LerpAngle(a.sunEuler.y, b.sunEuler.y, t),
                    Mathf.LerpAngle(a.sunEuler.z, b.sunEuler.z, t)),
                sunColor = Color.Lerp(a.sunColor, b.sunColor, t),
                sunIntensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, t),
                shadowStrength = Mathf.Lerp(a.shadowStrength, b.shadowStrength, t),
                skyTop = Color.Lerp(a.skyTop, b.skyTop, t),
                skyMid = Color.Lerp(a.skyMid, b.skyMid, t),
                skyHorizon = Color.Lerp(a.skyHorizon, b.skyHorizon, t),
                skyGround = Color.Lerp(a.skyGround, b.skyGround, t),
                sunDiscColor = Color.Lerp(a.sunDiscColor, b.sunDiscColor, t),
                sunHaloColor = Color.Lerp(a.sunHaloColor, b.sunHaloColor, t),
                cloudShadow = Color.Lerp(a.cloudShadow, b.cloudShadow, t),
                cloudLight = Color.Lerp(a.cloudLight, b.cloudLight, t),
                cloudCoverage = Mathf.Lerp(a.cloudCoverage, b.cloudCoverage, t),
                cloudOpacity = Mathf.Lerp(a.cloudOpacity, b.cloudOpacity, t),
                starIntensity = Mathf.Lerp(a.starIntensity, b.starIntensity, t),
                cityGlow = Mathf.Lerp(a.cityGlow, b.cityGlow, t),
                skyExposure = Mathf.Lerp(a.skyExposure, b.skyExposure, t),
                ambientSky = Color.Lerp(a.ambientSky, b.ambientSky, t),
                ambientEquator = Color.Lerp(a.ambientEquator, b.ambientEquator, t),
                ambientGround = Color.Lerp(a.ambientGround, b.ambientGround, t),
                fogColor = Color.Lerp(a.fogColor, b.fogColor, t),
                fogStart = Mathf.Lerp(a.fogStart, b.fogStart, t),
                fogEnd = Mathf.Lerp(a.fogEnd, b.fogEnd, t),
                floodlightFactor = Mathf.Lerp(a.floodlightFactor, b.floodlightFactor, t),
                volumetricAlpha = Mathf.Lerp(a.volumetricAlpha, b.volumetricAlpha, t),
                rainIntensity = Mathf.Lerp(a.rainIntensity, b.rainIntensity, t),
                surfaceWetness = Mathf.Lerp(a.surfaceWetness, b.surfaceWetness, t),
                windStrength = Mathf.Lerp(a.windStrength, b.windStrength, t),
                postExposure = Mathf.Lerp(a.postExposure, b.postExposure, t)
            };
        }
    }
}
