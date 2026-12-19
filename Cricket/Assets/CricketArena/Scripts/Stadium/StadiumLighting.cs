using UnityEngine;
using UnityEngine.Rendering;

namespace CricketArena.Stadium
{
    /// <summary>
    /// Day / night switch. Lives on the Stadium object; tick "Night Match" in the Inspector.
    /// </summary>
    public class StadiumLighting : MonoBehaviour
    {
        [SerializeField] private bool nightMatch;
        [SerializeField] private Light sun;
        [SerializeField] private Light[] floodlights;
        [SerializeField] private Camera matchCamera;
        [SerializeField] private float floodlightIntensity;

        public bool NightMatch
        {
            get { return nightMatch; }
            set { nightMatch = value; Apply(); }
        }

        public void Configure(Light sunLight, Light[] lamps, Camera cam, float lampIntensity)
        {
            sun = sunLight;
            floodlights = lamps;
            matchCamera = cam;
            floodlightIntensity = lampIntensity;
            Apply();
        }

        private void Start()
        {
            Apply();
        }

        private void OnValidate()
        {
            Apply();
        }

        private void Apply()
        {
            CricketAtmosphereController atmosphere = GetComponent<CricketAtmosphereController>();
            if (atmosphere != null)
            {
                atmosphere.SetPreset(nightMatch ? CricketWeatherPreset.NightFloodlit : CricketWeatherPreset.ClearAfternoon, instant: !Application.isPlaying);
                return;
            }

            if (sun != null) RenderSettings.sun = sun;
            // Matches the graphics upgrade's daylight level under ACES tonemapping.
            if (sun != null) sun.intensity = nightMatch ? 0.05f : 2.6f;

            if (floodlights != null)
            {
                foreach (Light lamp in floodlights)
                {
                    if (lamp == null) continue;
                    lamp.intensity = floodlightIntensity;
                    lamp.enabled = nightMatch;
                }
            }

            if (matchCamera != null)
            {
                matchCamera.clearFlags = nightMatch ? CameraClearFlags.SolidColor : CameraClearFlags.Skybox;
                matchCamera.backgroundColor = new Color(0.02f, 0.03f, 0.08f);
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = nightMatch
                ? new Color(0.10f, 0.13f, 0.20f)
                : new Color(0.50f, 0.65f, 0.85f);
            RenderSettings.ambientEquatorColor = nightMatch
                ? new Color(0.075f, 0.09f, 0.13f)
                : new Color(0.36f, 0.43f, 0.30f);
            RenderSettings.ambientGroundColor = nightMatch
                ? new Color(0.025f, 0.03f, 0.045f)
                : new Color(0.22f, 0.24f, 0.16f);
            RenderSettings.ambientIntensity = 1f;

            RenderSettings.fog = !nightMatch;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.66f, 0.76f, 0.85f);
            // Beyond the stands and sightscreens so they stay crisp and saturated.
            RenderSettings.fogStartDistance = 150f;
            RenderSettings.fogEndDistance = 320f;
        }
    }
}
