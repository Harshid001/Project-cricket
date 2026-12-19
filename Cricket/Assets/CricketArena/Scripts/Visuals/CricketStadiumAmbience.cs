using CricketGame.Core;
using CricketGame.Gameplay;
using UnityEngine;

namespace CricketArena.Visuals
{
    /// <summary>
    /// Subtle procedural stadium ambience bed (distant crowd murmur & boundary wind)
    /// that rises naturally on fours, sixes, and wickets without modifying CricketMatchAudio SFX.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CricketStadiumAmbience : MonoBehaviour
    {
        [SerializeField, Range(0f, 0.4f)] private float baseVolume = 0.08f;
        [SerializeField, Range(0f, 0.6f)] private float roarVolume = 0.24f;

        private AudioSource source;
        private AudioClip murmurClip;
        private CricketStadiumMatchController matchController;
        private MatchController hookedMatch;
        private float currentVol;
        private float surgeTimer;

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            if (source == null) source = gameObject.AddComponent<AudioSource>();
            source.loop = true;
            source.spatialBlend = 0f;
            source.playOnAwake = false;
            source.volume = baseVolume;

            murmurClip = BuildFilteredMurmurClip();
            source.clip = murmurClip;
            currentVol = baseVolume;
        }

        private void Start()
        {
            if (Application.isPlaying && source != null && !source.isPlaying)
                source.Play();
            HookMatch();
        }

        private void OnDestroy()
        {
            UnhookMatch();
            if (murmurClip != null) Destroy(murmurClip);
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            if (hookedMatch == null) HookMatch();

            if (surgeTimer > 0f) surgeTimer -= Time.deltaTime;
            float targetVol = surgeTimer > 0f ? roarVolume : baseVolume;
            currentVol = Mathf.Lerp(currentVol, targetVol, 1f - Mathf.Exp(-3f * Time.deltaTime));
            if (source != null) source.volume = currentVol;
        }

        private void HookMatch()
        {
            UnhookMatch();
            matchController = FindAnyObjectByType<CricketStadiumMatchController>();
            if (matchController != null && matchController.Match != null)
            {
                hookedMatch = matchController.Match;
                hookedMatch.DeliveryRecorded += HandleDelivery;
            }
        }

        private void UnhookMatch()
        {
            if (hookedMatch != null)
            {
                hookedMatch.DeliveryRecorded -= HandleDelivery;
                hookedMatch = null;
            }
        }

        private void HandleDelivery(InningsScorecard _, DeliveryOutcome outcome)
        {
            if (outcome == null) return;
            if (outcome.IsWicket || outcome.BatterRuns >= 4)
                surgeTimer = 3.2f;
        }

        private static AudioClip BuildFilteredMurmurClip()
        {
            const int sampleRate = 22050;
            const int length = sampleRate * 4;
            float[] data = new float[length];
            var rng = new System.Random(8421);
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < length; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Warm low-pass stadium crowd murmur contour
                lp1 = lp1 * 0.94f + white * 0.06f;
                lp2 = lp2 * 0.86f + lp1 * 0.14f;
                float swell = 0.85f + 0.15f * Mathf.Sin((i / (float)length) * Mathf.PI * 4f);
                data[i] = Mathf.Clamp(lp2 * 4.2f * swell, -0.8f, 0.8f);
            }
            AudioClip clip = AudioClip.Create("StadiumCrowdMurmur", length, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
