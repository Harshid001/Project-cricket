using UnityEngine;

namespace CricketGame.Presentation
{
    /// <summary>
    /// Lightweight match SFX without any audio assets: four short procedural clips
    /// (bat crack, wicket shatter, keeper thud, boundary crowd swell) are synthesized
    /// once on first use and played through a dedicated 2D AudioSource. Volume is
    /// clamped well below full so repeated hits never clip harshly. All playback is
    /// null-safe — a failing audio device degrades to silence, never an exception.
    /// </summary>
    public sealed class CricketMatchAudio : MonoBehaviour
    {
        [Header("Levels")]
        [Range(0f, 1f)] public float masterVolume = 0.7f;
        [Range(0f, 1f)] public float batHitVolume = 0.9f;
        [Range(0f, 1f)] public float wicketVolume = 0.9f;
        [Range(0f, 1f)] public float catchVolume = 0.7f;
        [Range(0f, 1f)] public float boundaryVolume = 0.6f;

        private AudioSource source;
        private AudioClip batHitClip;
        private AudioClip wicketClip;
        private AudioClip catchClip;
        private AudioClip boundaryClip;
        private bool clipsBuilt;

        private const int SampleRate = 22050;

        // ---- Public API -----------------------------------------------------------

        /// <summary>Short bright "crack" when bat meets ball.</summary>
        public void PlayBatHit() { EnsureClipsBuilt(); Play(batHitClip, batHitVolume); }

        /// <summary>Rattling burst when the stumps shatter.</summary>
        public void PlayWicketShatter() { EnsureClipsBuilt(); Play(wicketClip, wicketVolume); }

        /// <summary>Dull thud for a keeper/fielder catch.</summary>
        public void PlayKeeperCatch() { EnsureClipsBuilt(); Play(catchClip, catchVolume); }

        /// <summary>Crowd swell for a boundary.</summary>
        public void PlayBoundaryCheer() { EnsureClipsBuilt(); Play(boundaryClip, boundaryVolume); }

        // ---- Implementation -------------------------------------------------------

        private void Play(AudioClip clip, float volume)
        {
            if (clip == null)
                return;

            if (source == null)
            {
                source = gameObject.GetComponent<AudioSource>();
                if (source == null)
                    source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 0f; // 2D: match audio is UI-level, not positional.
            }

            source.PlayOneShot(clip, Mathf.Clamp01(volume * masterVolume));
        }

        private void EnsureClipsBuilt()
        {
            if (clipsBuilt)
                return;
            clipsBuilt = true;

            try
            {
                batHitClip = BuildClip("SFX_BatHit", 0.14f, BatHitSample);
                wicketClip = BuildClip("SFX_WicketShatter", 0.32f, WicketSample);
                catchClip = BuildClip("SFX_CatchThud", 0.12f, CatchSample);
                boundaryClip = BuildClip("SFX_BoundaryCheer", 1.6f, BoundarySample);
            }
            catch (System.Exception e)
            {
                // Audio must never take the match down with it.
                Debug.LogException(e);
                batHitClip = null;
                wicketClip = null;
                catchClip = null;
                boundaryClip = null;
            }
        }

        private delegate float ClipSample(float t, float duration);

        private static AudioClip BuildClip(string name, float duration, ClipSample generator)
        {
            int count = Mathf.CeilToInt(duration * SampleRate);
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float sample = generator(t, duration);
                // Hard-limit so overlapping playbacks cannot clip badly.
                data[i] = Mathf.Clamp(sample, -0.85f, 0.85f);
            }

            AudioClip clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ---- Clip generators --------------------------------------------------------

        /// <summary>Bat crack: an exponentially decaying click plus a bright wood tone.</summary>
        private static float BatHitSample(float t, float duration)
        {
            float decay = Mathf.Exp(-t * 55f);
            float click = (Random.Range(-1f, 1f)) * decay * 0.8f;
            float tone = Mathf.Sin(2f * Mathf.PI * 880f * t) * decay * 0.35f;
            float body = Mathf.Sin(2f * Mathf.PI * 220f * t) * Mathf.Exp(-t * 30f) * 0.25f;
            return click + tone + body;
        }

        /// <summary>Wicket shatter: two quick rattles (bails off) with descending pitch.</summary>
        private static float WicketSample(float t, float duration)
        {
            float rattle = Mathf.Exp(-t * 18f) * 0.6f + Mathf.Exp(-Mathf.Max(0f, t - 0.09f) * 22f) * 0.5f;
            float noise = (Random.Range(-1f, 1f)) * rattle * 0.7f;
            float clatter = Mathf.Sin(2f * Mathf.PI * (340f - 180f * t / duration) * t) * rattle * 0.4f;
            return noise + clatter;
        }

        /// <summary>Catch thud: low, rounded impact with a short leather-ish tail.</summary>
        private static float CatchSample(float t, float duration)
        {
            float envelope = Mathf.Exp(-t * 60f);
            float thud = Mathf.Sin(2f * Mathf.PI * 150f * t) * envelope * 0.7f;
            float slap = (Random.Range(-1f, 1f)) * envelope * 0.2f;
            return thud + slap;
        }

        /// <summary>Boundary cheer: a swelling band of pseudo-crowd noise (filtered randomness).</summary>
        private static float BoundarySample(float t, float duration)
        {
            // Smooth up-and-down swell: the crowd rises for most of the clip and fades at the tail.
            float swell = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / (duration * 0.35f)))
                * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - duration * 0.7f) / (duration * 0.3f))));
            // Slow random-walk-like waveform approximates many overlapping voices.
            float voice = Mathf.Sin(2f * Mathf.PI * 110f * t + Mathf.Sin(2f * Mathf.PI * 7.3f * t) * 3f)
                * 0.35f
                + Mathf.Sin(2f * Mathf.PI * 173f * t + Mathf.Sin(2f * Mathf.PI * 11.1f * t) * 2f) * 0.25f;
            float crowdHiss = (Random.Range(-1f, 1f)) * 0.25f;
            return (voice + crowdHiss) * swell;
        }

        private void OnDestroy()
        {
            // Clips are owned solely by this component.
            if (batHitClip != null) Destroy(batHitClip);
            if (wicketClip != null) Destroy(wicketClip);
            if (catchClip != null) Destroy(catchClip);
            if (boundaryClip != null) Destroy(boundaryClip);
        }
    }
}
