using System;
using UnityEngine;

namespace DodgeCounter.Presentation
{
    /// <summary>
    /// Adaptive battle music, synthesized at startup (no imported audio). Four loops of identical length play in
    /// sync and only their volumes change, so the music follows the fight without restarting:
    ///   pad + bass (always) / drums (fighting) / lead (elite and boss phases, high pressure).
    /// Heavy impacts duck the music briefly so hits punch through. Replace a layer with SetLayerClip.
    /// </summary>
    public class MusicManager : MonoBehaviour
    {
        public enum Layer { Pad, Bass, Drums, Lead }
        public enum Mood { Title, EnemyTurn, PlayerTurn, Quiet }

        private const string PrefMuted = "dc.musicMuted";
        private const int SampleRate = 22050;
        private const double Bpm = 132.0;
        private const int Bars = 8;
        private const int LayerCount = 4;

        [Range(0f, 1f)] public float volume = 0.42f;

        private readonly AudioSource[] sources = new AudioSource[LayerCount];
        private readonly float[] current = new float[LayerCount];
        private Mood mood = Mood.Title;
        private float pressure;
        private float duck = 1f;
        private float duckHold;

        public bool Muted { get; private set; }
        public Mood CurrentMood => mood;
        public float LayerTarget(Layer layer) => Target((int)layer);
        public bool IsPlaying => sources[0] != null && sources[0].isPlaying;

        private static int SamplesPerBeat => (int)Math.Round(60.0 / Bpm * SampleRate);
        private static int LoopSamples => SamplesPerBeat * 4 * Bars;

        public void Init()
        {
            Muted = PlayerPrefs.GetInt(PrefMuted, 0) == 1;
            var rng = new System.Random(99);
            var clips = new[] { MakeClip("music_pad", Pad()), MakeClip("music_bass", Bass()), MakeClip("music_drums", Drums(rng)), MakeClip("music_lead", Lead()) };
            double start = AudioSettings.dspTime + 0.15;
            for (int i = 0; i < LayerCount; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.loop = true;
                s.spatialBlend = 0f;
                s.priority = 0;
                s.volume = 0f;
                s.clip = clips[i];
                s.PlayScheduled(start);
                sources[i] = s;
            }
        }

        public void SetMood(Mood m) => mood = m;

        /// <summary>0 = ordinary fight, 1 = last boss phase.</summary>
        public void SetPressure(float value) => pressure = Mathf.Clamp01(value);

        /// <summary>Dips the music under an impact, then lets it swell back.</summary>
        public void Duck(float level, float holdSeconds)
        {
            duck = Mathf.Min(duck, Mathf.Clamp01(level));
            duckHold = Mathf.Max(duckHold, holdSeconds);
        }

        /// <summary>Keeps the music playing quietly while the fight is paused.</summary>
        public bool Paused { get; set; }

        public void ToggleMute()
        {
            Muted = !Muted;
            PlayerPrefs.SetInt(PrefMuted, Muted ? 1 : 0);
        }

        /// <summary>Swap a layer for authored music. All layers should share the same length and tempo.</summary>
        public void SetLayerClip(Layer layer, AudioClip clip)
        {
            if (clip == null) return;
            var s = sources[(int)layer];
            s.clip = clip;
            s.Play();
        }

        private float Target(int layer)
        {
            switch ((Layer)layer)
            {
                case Layer.Pad: return mood == Mood.Quiet ? 0.5f : 0.8f;
                case Layer.Bass: return mood == Mood.EnemyTurn ? 0.9f : mood == Mood.PlayerTurn ? 0.6f : mood == Mood.Title ? 0.25f : 0f;
                case Layer.Drums: return mood == Mood.EnemyTurn ? 0.9f : mood == Mood.PlayerTurn ? 0.35f : 0f;
                default: return mood == Mood.EnemyTurn ? pressure * 0.8f : mood == Mood.PlayerTurn ? pressure * 0.4f : 0f;
            }
        }

        private void Update()
        {
            if (sources[0] == null) return;
            float udt = Time.unscaledDeltaTime;
            if (duckHold > 0f) duckHold -= udt;
            else duck = Mathf.MoveTowards(duck, 1f, udt * 2.5f);

            // Slow motion bends the music down; a hit-stop (timeScale 0) is too short to bend.
            float pitchTarget = Time.timeScale > 0.01f && Time.timeScale < 0.9f ? 0.72f : 1f;
            float pitch = Mathf.MoveTowards(sources[0].pitch, pitchTarget, udt * 2.2f);
            for (int i = 0; i < LayerCount; i++)
            {
                current[i] = Mathf.MoveTowards(current[i], Target(i), udt * 1.6f);
                sources[i].volume = Muted ? 0f : current[i] * duck * volume * (Paused ? 0.35f : 1f);
                sources[i].pitch = pitch; // identical on every layer, so they stay in sync
            }
        }

        // ---------------- Composition (D minor: Dm Dm Bb Bb Gm Gm A A) ----------------

        private static readonly int[] Roots = { 38, 38, 34, 34, 31, 31, 33, 33 }; // MIDI, one per bar
        private static readonly int[][] Chords =
        {
            new[] { 50, 53, 57 }, new[] { 50, 53, 57 }, new[] { 46, 50, 53 }, new[] { 46, 50, 53 },
            new[] { 43, 46, 50 }, new[] { 43, 46, 50 }, new[] { 45, 49, 52 }, new[] { 45, 49, 52 }
        };

        private static float Freq(int midi) => 440f * Mathf.Pow(2f, (midi - 69) / 12f);

        private static float[] Pad()
        {
            var buf = new float[LoopSamples];
            for (int bar = 0; bar < Bars; bar += 2)
                foreach (int note in Chords[bar])
                {
                    float f = Freq(note);
                    Add(buf, bar * 4.0, 8.0, 0.6f, (t, d) =>
                    {
                        float env = Mathf.Clamp01(t / 0.7f) * Mathf.Clamp01((d - t) / 0.6f);
                        return (Sin(f * t) + Sin(f * 1.004f * t) * 0.7f + Sin(f * 2f * t) * 0.18f) * env * 0.11f;
                    });
                }
            return buf;
        }

        private static float[] Bass()
        {
            var buf = new float[LoopSamples];
            int[] offsets = { 0, 0, 12, 0, 0, 7, 0, 10 }; // driving eighths
            for (int bar = 0; bar < Bars; bar++)
                for (int i = 0; i < 8; i++)
                {
                    float f = Freq(Roots[bar] + (bar >= 6 && offsets[i] == 10 ? 12 : offsets[i]));
                    float accent = i % 4 == 0 ? 1f : 0.75f;
                    Add(buf, bar * 4 + i * 0.5, 0.48, 0f, (t, d) =>
                    {
                        float bright = Mathf.Exp(-t * 9f);
                        float v = Sin(f * t) + Sin(f * 2f * t) * 0.5f * bright + Sin(f * 3f * t) * 0.35f * bright + Sin(f * 4f * t) * 0.2f * bright;
                        return Tanh(v * 1.6f) * Mathf.Clamp01(t / 0.004f) * Mathf.Exp(-t * 5f) * Mathf.Clamp01((d - t) / 0.02f) * 0.42f * accent;
                    });
                }
            return buf;
        }

        private static float[] Drums(System.Random rng)
        {
            var buf = new float[LoopSamples];
            for (int bar = 0; bar < Bars; bar++)
            {
                double b = bar * 4;
                foreach (double k in new[] { 0.0, 1.5, 2.0 }) Kick(buf, b + k, 0.8f);
                Snare(buf, rng, b + 1, 0.5f);
                Snare(buf, rng, b + 3, 0.5f);
                for (int i = 0; i < 8; i++) Hat(buf, rng, b + i * 0.5, i % 2 == 0 ? 0.08f : 0.14f);
                if (bar % 4 == 3) // tom fill into the next section
                    for (int i = 0; i < 4; i++) Tom(buf, b + 3 + i * 0.25, 150f - i * 22f, 0.45f);
            }
            return buf;
        }

        private static float[] Lead()
        {
            var buf = new float[LoopSamples];
            for (int bar = 0; bar < Bars; bar++)
            {
                var c = Chords[bar];
                int[] arp = { c[0] + 24, c[1] + 24, c[2] + 24, c[1] + 24, c[0] + 24, c[2] + 24, c[0] + 36, c[2] + 24 };
                for (int i = 0; i < 16; i++)
                {
                    float f = Freq(arp[i % 8]);
                    float accent = i % 4 == 0 ? 1f : 0.6f;
                    Add(buf, bar * 4 + i * 0.25, 0.24, 0f, (t, d) =>
                        (Sin(f * t) + Sin(f * 3f * t) * 0.3f + Sin(f * 5f * t) * 0.14f) * Mathf.Clamp01(t / 0.003f) * Mathf.Exp(-t * 12f) * 0.13f * accent);
                }
                if (bar % 2 != 0) continue;
                foreach (int note in c) // brass-like stab
                {
                    float f = Freq(note + 12);
                    Add(buf, bar * 4, 1.5, 0f, (t, d) =>
                        Tanh((Sin(f * t) + Sin(f * 2f * t) * 0.6f + Sin(f * 3f * t) * 0.4f) * 1.4f) * Mathf.Clamp01(t / 0.02f) * Mathf.Exp(-t * 4f) * 0.12f);
                }
            }
            return buf;
        }

        private static void Kick(float[] buf, double beat, float gain) =>
            Add(buf, beat, 0.6, 0f, (t, d) => Sin(45f * t + 110f * (1f - Mathf.Exp(-t * 38f)) / 38f) * Mathf.Exp(-t * 11f) * gain);

        private static void Tom(float[] buf, double beat, float f, float gain) =>
            Add(buf, beat, 0.6, 0f, (t, d) => Sin(f * 0.6f * t + f * 0.6f * (1f - Mathf.Exp(-t * 18f)) / 18f) * Mathf.Exp(-t * 12f) * gain);

        private static void Snare(float[] buf, System.Random rng, double beat, float gain) =>
            Add(buf, beat, 0.5, 0f, (t, d) => ((float)(rng.NextDouble() * 2 - 1) * Mathf.Exp(-t * 20f) * 0.7f + Sin(185f * t) * Mathf.Exp(-t * 26f) * 0.6f) * gain);

        private static void Hat(float[] buf, System.Random rng, double beat, float gain)
        {
            float prev = 0f;
            Add(buf, beat, 0.2, 0f, (t, d) =>
            {
                float n = (float)(rng.NextDouble() * 2 - 1);
                float high = n - prev;
                prev = n;
                return high * Mathf.Exp(-t * 60f) * gain;
            });
        }

        /// <summary>Mixes a note into the loop. Tails wrap to the start, so the loop point is seamless.</summary>
        private static void Add(float[] buf, double beat, double beats, float tailSeconds, Func<float, float, float> f)
        {
            int start = (int)(beat * SamplesPerBeat);
            int n = (int)(beats * SamplesPerBeat + tailSeconds * SampleRate);
            float d = (float)n / SampleRate;
            for (int i = 0; i < n; i++) buf[(start + i) % buf.Length] += f((float)i / SampleRate, d);
        }

        private static float Sin(float cycles) => Mathf.Sin(2f * Mathf.PI * (cycles - Mathf.Floor(cycles)));
        private static float Tanh(float x) => (float)Math.Tanh(x);

        private static AudioClip MakeClip(string name, float[] data)
        {
            for (int i = 0; i < data.Length; i++) data[i] = Tanh(data[i]); // soft limit
            var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
