using CricketArena.Stadium;
using CricketGame.Presentation;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CricketArena.Visuals
{
    /// <summary>
    /// Dynamically tunes URP Post-Processing (tonemapping, split toning, bloom, exposure,
    /// and cinematic-only Depth of Field / Motion Blur) so active gameplay cameras stay razor-sharp
    /// while Replay/Boundary cinematic shots gain AAA broadcast depth.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CricketPostProcessDirector : MonoBehaviour
    {
        [SerializeField] private Volume globalVolume;
        [SerializeField] private CricketAtmosphereController atmosphere;
        [SerializeField] private CricketCameraDirector cameraDirector;

        private ColorAdjustments colorAdjustments;
        private Bloom bloom;
        private Vignette vignette;
        private DepthOfField depthOfField;
        private MotionBlur motionBlur;

        private float currentDofWeight;
        private float currentFocusDist = 18f;

        private void Awake()
        {
            ResolveReferences();
            CacheComponents();
        }

        private void LateUpdate()
        {
            if (globalVolume == null || globalVolume.sharedProfile == null)
                ResolveReferences();

            if (colorAdjustments == null)
                CacheComponents();

            float nightFactor = atmosphere != null ? atmosphere.CurrentFloodlightFactor : 0f;
            float targetExposure = atmosphere != null ? atmosphere.CurrentPostExposure : 0f;

            if (colorAdjustments != null)
                colorAdjustments.postExposure.value = targetExposure;

            if (bloom != null)
            {
                bloom.threshold.value = Mathf.Lerp(1.18f, 0.96f, Mathf.Clamp01(nightFactor));
                bloom.intensity.value = Mathf.Lerp(0.16f, 0.36f, Mathf.Clamp01(nightFactor));
            }

            bool cinematicMode = false;
            float targetFocus = 18f;
            if (cameraDirector != null)
            {
                var preset = cameraDirector.ActivePreset;
                cinematicMode = preset == CricketCameraDirector.CricketCameraPreset.Replay
                    || preset == CricketCameraDirector.CricketCameraPreset.Boundary;

                Camera cam = cameraDirector.ActiveCamera;
                if (cam != null && cinematicMode)
                    targetFocus = Mathf.Clamp(Vector3.Distance(cam.transform.position, new Vector3(0f, 1.0f, 4f)), 4f, 45f);
            }

            float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
            currentDofWeight = Mathf.MoveTowards(currentDofWeight, cinematicMode ? 1f : 0f, dt * 4f);
            currentFocusDist = Mathf.Lerp(currentFocusDist, targetFocus, 1f - Mathf.Exp(-8f * dt));

            if (vignette != null)
                vignette.intensity.value = Mathf.Lerp(0.09f, 0.22f, currentDofWeight);

            if (depthOfField != null)
            {
                depthOfField.active = currentDofWeight > 0.02f;
                depthOfField.focusDistance.value = currentFocusDist;
                depthOfField.aperture.value = Mathf.Lerp(16f, 4.2f, currentDofWeight);
            }

            if (motionBlur != null)
            {
                motionBlur.active = currentDofWeight > 0.05f;
                motionBlur.intensity.value = 0.22f * currentDofWeight;
            }
        }

        private void ResolveReferences()
        {
            if (globalVolume == null)
            {
                GameObject volObj = GameObject.Find("Cricket Cinematic Post Process");
                if (volObj != null) globalVolume = volObj.GetComponent<Volume>();
                if (globalVolume == null) globalVolume = FindAnyObjectByType<Volume>();
            }
            if (atmosphere == null) atmosphere = FindAnyObjectByType<CricketAtmosphereController>();
            if (cameraDirector == null) cameraDirector = FindAnyObjectByType<CricketCameraDirector>();
        }

        private void CacheComponents()
        {
            if (globalVolume == null || globalVolume.sharedProfile == null)
                return;

            // Runtime-clone the profile so runtime tweaks never dirty project assets
            if (Application.isPlaying && globalVolume.profile == null)
                globalVolume.profile = Instantiate(globalVolume.sharedProfile);

            VolumeProfile profile = Application.isPlaying ? globalVolume.profile : globalVolume.sharedProfile;
            if (profile == null) return;

            profile.TryGet(out colorAdjustments);
            profile.TryGet(out bloom);
            profile.TryGet(out vignette);
            profile.TryGet(out depthOfField);
            profile.TryGet(out motionBlur);
        }
    }
}
