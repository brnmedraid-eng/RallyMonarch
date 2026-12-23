using UnityEngine;

namespace RallyMonarch
{
    /// <summary>
    /// Procedural PCM synthesizer & static gain layer (MusicVol / SFXVol).
    /// Zero external audio assets needed; 5ms envelopes eliminate clicks.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        public static float MusicVolume { get; private set; } = 0.55f;
        public static float SfxVolume { get; private set; } = 0.85f;

        private AudioSource sfxSource;
        private AudioSource ambientSource;

        private AudioClip clipPaddleHit;
        private AudioClip clipPerfectSmash;
        private AudioClip clipTableBounce;
        private AudioClip clipNetClang;
        private AudioClip clipBallShift;
        private AudioClip clipDamage;
        private AudioClip clipAbility;
        private AudioClip clipVictorySting;
        private AudioClip clipDefeatSting;
        private AudioClip clipUiClick;
        private AudioClip clipAmbientBed;

        private const int SampleRate = 44100;
        private bool isDucked;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;

            ambientSource = gameObject.AddComponent<AudioSource>();
            ambientSource.playOnAwake = false;
            ambientSource.loop = true;
            ambientSource.spatialBlend = 0f;

            SynthesizeAllClips();
            StartAmbient();
        }

        private void StartAmbient()
        {
            if (clipAmbientBed == null) return;
            ambientSource.clip = clipAmbientBed;
            ApplyVolumes();
            ambientSource.Play();
        }

        public static void SetMusicVolume(float value)
        {
            MusicVolume = Mathf.Clamp01(value);
            if (Instance != null) Instance.ApplyVolumes();
        }

        public static void SetSfxVolume(float value)
        {
            SfxVolume = Mathf.Clamp01(value);
            if (Instance != null) Instance.ApplyVolumes();
        }

        public void SetPausedDuck(bool ducked)
        {
            isDucked = ducked;
            ApplyVolumes();
        }

        public float GetEffectiveAmbientVolume()
        {
            return ambientSource != null ? ambientSource.volume : 0f;
        }

        public bool IsSfxPlaying() => sfxSource != null && sfxSource.isPlaying;

        private void ApplyVolumes()
        {
            if (ambientSource != null)
            {
                float duckMult = isDucked ? 0.5f : 1.0f;
                ambientSource.volume = MusicVolume * 0.28f * duckMult;
            }
            if (sfxSource != null)
            {
                sfxSource.volume = SfxVolume;
            }
        }

        public void PlayPaddleHit(int rallyCount = 1, bool isBoss = false)
        {
            float basePitch = isBoss ? 0.86f : 1.0f;
            float rallyLift = Mathf.Min(rallyCount * 0.035f, 0.45f);
            PlayOneShot(clipPaddleHit, 0.82f, basePitch + rallyLift + Random.Range(-0.04f, 0.04f));
        }

        public void PlayPerfectSmash()
        {
            PlayOneShot(clipPerfectSmash, 0.95f, Random.Range(0.96f, 1.05f));
        }

        public void PlayTableBounce(bool heavy = false)
        {
            PlayOneShot(clipTableBounce, heavy ? 0.85f : 0.55f, heavy ? 0.65f : Random.Range(0.94f, 1.08f));
        }

        public void PlayNetClang()
        {
            PlayOneShot(clipNetClang, 0.88f, Random.Range(0.95f, 1.06f));
        }

        public void PlayBallShift()
        {
            PlayOneShot(clipBallShift, 0.72f, Random.Range(0.96f, 1.04f));
        }

        public void PlayDamage(bool playerDamaged)
        {
            PlayOneShot(clipDamage, 0.92f, playerDamaged ? 0.75f : 1.08f);
        }

        public void PlayAbility()
        {
            PlayOneShot(clipAbility, 0.9f, 1.0f);
        }

        public void PlayVictorySting()
        {
            PlayOneShot(clipVictorySting, 0.9f, 1.0f);
        }

        public void PlayDefeatSting()
        {
            PlayOneShot(clipDefeatSting, 0.85f, 1.0f);
        }

        public void PlayUiClick()
        {
            PlayOneShot(clipUiClick, 0.55f, Random.Range(0.95f, 1.05f));
        }

        private void PlayOneShot(AudioClip clip, float scale, float pitch)
        {
            if (clip == null || sfxSource == null) return;
            sfxSource.pitch = Mathf.Clamp(pitch, 0.5f, 1.8f);
            sfxSource.PlayOneShot(clip, Mathf.Clamp01(scale * SfxVolume));
        }

        private void SynthesizeAllClips()
        {
            // Woody ping-pong crack: quick pitch drop + subtle click transient
            clipPaddleHit = BuildClip("SFX_PaddleHit", 0.085f, (t, dur) =>
            {
                float env = Mathf.Exp(-t * 36f);
                float freq = Mathf.Lerp(780f, 340f, t / dur);
                float tone = Mathf.Sin(2f * Mathf.PI * freq * t);
                float click = Mathf.Sin(2f * Mathf.PI * 1950f * t) * Mathf.Exp(-t * 140f) * 0.45f;
                return (tone * 0.75f + click) * env;
            });

            // Perfect smash: golden dual-harmonic strike + ascending shimmer
            clipPerfectSmash = BuildClip("SFX_PerfectSmash", 0.24f, (t, dur) =>
            {
                float punch = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(260f, 95f, t / dur) * t) * Mathf.Exp(-t * 24f);
                float chime1 = Mathf.Sin(2f * Mathf.PI * 880f * t) * Mathf.Exp(-t * 11f);
                float chime2 = Mathf.Sin(2f * Mathf.PI * 1318.5f * t) * Mathf.Exp(-t * 9f);
                return (punch * 0.65f + chime1 * 0.35f + chime2 * 0.30f);
            });

            // Crisp hollow table tick
            clipTableBounce = BuildClip("SFX_TableBounce", 0.065f, (t, dur) =>
            {
                float env = Mathf.Exp(-t * 52f);
                float freq = Mathf.Lerp(1180f, 620f, t / dur);
                return Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.85f;
            });

            // Metallic brass rising-net rebound clang
            clipNetClang = BuildClip("SFX_NetClang", 0.28f, (t, dur) =>
            {
                float env = Mathf.Exp(-t * 12f);
                float s1 = Mathf.Sin(2f * Mathf.PI * 612f * t);
                float s2 = Mathf.Sin(2f * Mathf.PI * 1475f * t) * 0.55f;
                float s3 = Mathf.Sin(2f * Mathf.PI * 2210f * t) * 0.30f;
                return (s1 + s2 + s3) * 0.42f * env;
            });

            // Telegraphed ball-type morph shimmer (two-note upward sweep)
            clipBallShift = BuildClip("SFX_BallShift", 0.32f, (t, dur) =>
            {
                float u = t / dur;
                float freq = u < 0.5f ? Mathf.Lerp(440f, 587f, u * 2f) : Mathf.Lerp(587f, 880f, (u - 0.5f) * 2f);
                float env = Mathf.Sin(Mathf.PI * u) * Mathf.Exp(-t * 2.5f);
                return (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.7f + Mathf.Sin(2f * Mathf.PI * freq * 1.5f * t) * 0.25f) * env;
            });

            // Impact damage burst
            clipDamage = BuildClip("SFX_Damage", 0.26f, (t, dur) =>
            {
                float env = Mathf.Exp(-t * 14f);
                float sub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(180f, 58f, t / dur) * t);
                float grit = Mathf.Sin(2f * Mathf.PI * 310f * t) * 0.35f;
                return (sub * 0.8f + grit) * env;
            });

            // Ability chrono/prism pulse
            clipAbility = BuildClip("SFX_Ability", 0.36f, (t, dur) =>
            {
                float u = t / dur;
                float freq = Mathf.Lerp(980f, 330f, u);
                float harmonic = Mathf.Sin(2f * Mathf.PI * 660f * t) * 0.4f;
                float env = Mathf.Sin(Mathf.PI * u);
                return (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.6f + harmonic) * env;
            });

            // Three-note ascending major triad victory sting (C5, E5, G5)
            clipVictorySting = BuildClip("SFX_VictorySting", 0.52f, (t, dur) =>
            {
                float sample = 0f;
                float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
                float[] starts = { 0.00f, 0.11f, 0.22f, 0.33f };
                for (int i = 0; i < notes.Length; i++)
                {
                    float nt = t - starts[i];
                    if (nt >= 0f && nt < 0.24f)
                    {
                        float env = Mathf.Sin(Mathf.PI * (nt / 0.24f)) * Mathf.Exp(-nt * 4f);
                        sample += Mathf.Sin(2f * Mathf.PI * notes[i] * nt) * env * 0.38f;
                    }
                }
                return sample;
            });

            // Descending manor minor cadence for defeat
            clipDefeatSting = BuildClip("SFX_DefeatSting", 0.55f, (t, dur) =>
            {
                float sample = 0f;
                float[] notes = { 392.0f, 349.23f, 293.66f };
                float[] starts = { 0.00f, 0.16f, 0.32f };
                for (int i = 0; i < notes.Length; i++)
                {
                    float nt = t - starts[i];
                    if (nt >= 0f && nt < 0.26f)
                    {
                        float env = Mathf.Sin(Mathf.PI * (nt / 0.26f)) * Mathf.Exp(-nt * 3.5f);
                        sample += Mathf.Sin(2f * Mathf.PI * notes[i] * nt) * env * 0.42f;
                    }
                }
                return sample;
            });

            // Crisp 22ms UI click
            clipUiClick = BuildClip("SFX_UiClick", 0.024f, (t, dur) =>
            {
                float env = Mathf.Exp(-t * 140f);
                return Mathf.Sin(2f * Mathf.PI * 1400f * t) * env * 0.7f;
            });

            // Warm surreal manor hall ambient drone + gentle room tone (6s seamless loop)
            clipAmbientBed = BuildAmbientBed("AMB_ManorHall", 6.0f);
        }

        private AudioClip BuildClip(string clipName, float duration, System.Func<float, float, float> generator)
        {
            int count = Mathf.Max(64, Mathf.RoundToInt(duration * SampleRate));
            float[] samples = new float[count];
            int fadeSamples = Mathf.Min(count / 4, Mathf.RoundToInt(0.005f * SampleRate));

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float v = generator(t, duration);
                float fade = 1f;
                if (i < fadeSamples) fade = i / (float)fadeSamples;
                else if (i > count - fadeSamples) fade = (count - i) / (float)fadeSamples;
                samples[i] = Mathf.Clamp(v * fade, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create(clipName, count, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private AudioClip BuildAmbientBed(string clipName, float duration)
        {
            int count = Mathf.RoundToInt(duration * SampleRate);
            float[] samples = new float[count];
            System.Random rng = new System.Random(42);
            float brown = 0f;

            // Seamless integer-cycle frequencies over 6.0 seconds
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                brown = Mathf.Clamp(brown * 0.985f + white * 0.04f, -0.5f, 0.5f);

                float swell = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * (1f / duration) * t);
                float drone1 = Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.22f; // A2
                float drone2 = Mathf.Sin(2f * Mathf.PI * 165f * t) * 0.12f; // E3
                float drone3 = Mathf.Sin(2f * Mathf.PI * 220f * t) * 0.06f * swell;

                samples[i] = Mathf.Clamp((brown * 0.28f + drone1 + drone2 + drone3) * 0.55f, -0.8f, 0.8f);
            }

            // Crossfade loop seam softly
            int seam = Mathf.RoundToInt(0.05f * SampleRate);
            for (int i = 0; i < seam; i++)
            {
                float a = i / (float)seam;
                samples[count - seam + i] = Mathf.Lerp(samples[count - seam + i], samples[i], a);
            }

            AudioClip clip = AudioClip.Create(clipName, count, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
