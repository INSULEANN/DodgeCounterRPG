using System;
using System.Collections.Generic;
using UnityEngine;

namespace DodgeCounter.Presentation
{
    public enum Sfx
    {
        Whoosh, PerfectChime, ImpactLight, ImpactHeavy, ImpactCrack, Slash, TelegraphTick, TelegraphHeavy,
        UiMove, UiConfirm, UiDeny, Heal, Break, Victory, Defeat, Taunt, TurnStart, Clang,
        PunchBody, SubDrop, HeavySwing, Roar, PoisonTick, DazeRing, BleedCut
    }

    /// <summary>
    /// Plays sound effects from a pooled set of AudioSources. Every sound has a procedurally synthesized
    /// placeholder so the game has layered audio with zero imported assets; assign real clips via Override().
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        private readonly Dictionary<Sfx, AudioClip> clips = new Dictionary<Sfx, AudioClip>();
        private readonly List<AudioSource> sources = new List<AudioSource>();
        private int next;
        private const int SampleRate = 44100;

        private const string PrefMuted = "dc.sfxMuted";

        [Range(0f, 1f)] public float masterVolume = 0.8f;
        public bool Muted { get; private set; }

        public void ToggleMute()
        {
            Muted = !Muted;
            PlayerPrefs.SetInt(PrefMuted, Muted ? 1 : 0);
        }

        public void Init()
        {
            Muted = PlayerPrefs.GetInt(PrefMuted, 0) == 1;
            for (int i = 0; i < 16; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                sources.Add(s);
            }
            var rng = new System.Random(1234);
            clips[Sfx.Whoosh] = Synth("whoosh", 0.22f, (t, d) => Noise(rng) * Env(t, d, 0.35f, 2f) * 0.5f, lowpass: 0.25f);
            clips[Sfx.PerfectChime] = Synth("chime", 0.6f, (t, d) =>
                (Mathf.Sin(2 * Mathf.PI * 1318f * t) * 0.5f + Mathf.Sin(2 * Mathf.PI * 1975f * t) * 0.35f + Mathf.Sin(2 * Mathf.PI * 2637f * t) * 0.2f)
                * Mathf.Exp(-t * 6f) * 0.5f + Noise(rng) * Mathf.Exp(-t * 30f) * 0.25f);
            clips[Sfx.ImpactCrack] = Synth("crack", 0.12f, (t, d) => Noise(rng) * Mathf.Exp(-t * 55f) * 0.9f);
            clips[Sfx.Slash] = Synth("slash", 0.2f, (t, d) => Noise(rng) * Env(t, d, 0.2f, 3f) * 0.55f, highpass: true);
            clips[Sfx.TelegraphTick] = Synth("tick", 0.09f, (t, d) => Mathf.Sin(2 * Mathf.PI * 880f * t) * Mathf.Exp(-t * 40f) * 0.25f);
            clips[Sfx.TelegraphHeavy] = Synth("growl", 0.45f, (t, d) =>
                (Saw(95f * t) * 0.5f + Saw(97.5f * t) * 0.5f) * Env(t, d, 0.3f, 1.5f) * 0.35f, lowpass: 0.12f);
            clips[Sfx.UiMove] = Synth("uimove", 0.05f, (t, d) => Mathf.Sin(2 * Mathf.PI * 1200f * t) * Mathf.Exp(-t * 70f) * 0.25f);
            clips[Sfx.UiConfirm] = Synth("uiok", 0.14f, (t, d) => Mathf.Sin(2 * Mathf.PI * (t < 0.05f ? 880f : 1320f) * t) * Mathf.Exp(-t * 18f) * 0.3f);
            clips[Sfx.UiDeny] = Synth("uino", 0.16f, (t, d) => Square(180f * t) * Mathf.Exp(-t * 15f) * 0.18f);
            clips[Sfx.Heal] = Synth("heal", 0.5f, (t, d) => Mathf.Sin(2 * Mathf.PI * Mathf.Lerp(500f, 1000f, t / d) * t) * Env(t, d, 0.2f, 2f) * 0.3f);
            clips[Sfx.Break] = Synth("break", 0.6f, (t, d) =>
                (Noise(rng) * 0.6f + Mathf.Sin(2 * Mathf.PI * 70f * t)) * Mathf.Exp(-t * 7f) * 0.7f + Mathf.Sin(2 * Mathf.PI * 1600f * t) * Mathf.Exp(-t * 12f) * 0.2f);
            clips[Sfx.Victory] = Synth("victory", 1.1f, (t, d) =>
            {
                float f = t < 0.18f ? 523f : t < 0.36f ? 659f : t < 0.54f ? 784f : 1046f;
                return (Mathf.Sin(2 * Mathf.PI * f * t) * 0.6f + Square(f * t) * 0.1f) * Env(t, d, 0.05f, 1.2f) * 0.4f;
            });
            clips[Sfx.Defeat] = Synth("defeat", 1.2f, (t, d) =>
                Mathf.Sin(2 * Mathf.PI * Mathf.Lerp(300f, 90f, t / d) * t) * Env(t, d, 0.05f, 1.5f) * 0.4f);
            clips[Sfx.Taunt] = Synth("taunt", 0.3f, (t, d) => Mathf.Sin(2 * Mathf.PI * (220f + 40f * Mathf.Sin(t * 50f)) * t) * Env(t, d, 0.2f, 2f) * 0.25f);
            // Metallic parry: inharmonic partials with long decay + a sharp transient.
            clips[Sfx.Clang] = Synth("clang", 0.7f, (t, d) =>
                (Mathf.Sin(2 * Mathf.PI * 1870f * t) * 0.45f + Mathf.Sin(2 * Mathf.PI * 2730f * t) * 0.3f +
                 Mathf.Sin(2 * Mathf.PI * 4150f * t) * 0.2f + Mathf.Sin(2 * Mathf.PI * 5390f * t) * 0.12f) * Mathf.Exp(-t * 7f) * 0.55f
                + Noise(rng) * Mathf.Exp(-t * 70f) * 0.6f);
            // Punch layers: a fast pitch drop reads as mass, saturation keeps it audible on small speakers.
            clips[Sfx.ImpactLight] = Synth("thump", 0.24f, (t, d) =>
                Drive(Drop(t, 210f, 62f, 32f) * Mathf.Exp(-t * 17f) * 1.5f + Noise(rng) * Mathf.Exp(-t * 60f) * 0.5f));
            clips[Sfx.PunchBody] = Synth("punchbody", 0.16f, (t, d) =>
                Drive((Drop(t, 420f, 130f, 55f) * 0.7f + Noise(rng) * 0.9f) * Mathf.Exp(-t * 34f) * 1.6f), lowpass: 0.4f);
            clips[Sfx.ImpactHeavy] = Synth("boom", 0.6f, (t, d) =>
                Drive(Drop(t, 170f, 42f, 16f) * Mathf.Exp(-t * 6.5f) * 1.9f + Noise(rng) * Mathf.Exp(-t * 24f) * 0.7f), lowpass: 0.55f);
            clips[Sfx.SubDrop] = Synth("sub", 0.9f, (t, d) => Drop(t, 95f, 30f, 5f) * Env(t, d, 0.02f, 1.6f) * 0.85f);
            clips[Sfx.HeavySwing] = Synth("heavyswing", 0.32f, (t, d) => Noise(rng) * Env(t, d, 0.55f, 1.6f) * 0.9f, lowpass: 0.14f);
            clips[Sfx.Roar] = Synth("roar", 1.1f, (t, d) =>
                Drive((Saw(62f * t + 0.6f * Mathf.Sin(t * 37f)) + Saw(93.5f * t) * 0.6f + Noise(rng) * 0.7f) * Env(t, d, 0.18f, 1.3f) * 1.3f) * 0.8f, lowpass: 0.16f);
            clips[Sfx.PoisonTick] = Synth("poison", 0.4f, (t, d) =>
                Mathf.Sin(2 * Mathf.PI * 190f * t + 5f * Mathf.Sin(t * 95f)) * Env(t, d, 0.1f, 2f) * 0.35f);
            clips[Sfx.DazeRing] = Synth("daze", 0.9f, (t, d) =>
                (Mathf.Sin(2 * Mathf.PI * 1480f * t) + Mathf.Sin(2 * Mathf.PI * 1493f * t)) * Mathf.Exp(-t * 4f) * 0.16f);
            clips[Sfx.BleedCut] = Synth("bleed", 0.25f, (t, d) => Noise(rng) * Env(t, d, 0.1f, 3f) * 0.5f, lowpass: 0.35f);
            clips[Sfx.TurnStart] = Synth("turn", 0.35f, (t, d) =>
                (Mathf.Sin(2 * Mathf.PI * 220f * t) + Mathf.Sin(2 * Mathf.PI * 330f * t) * 0.5f) * Env(t, d, 0.05f, 3f) * 0.25f);
        }

        /// <summary>Replace a synthesized placeholder with a real clip.</summary>
        public void Override(Sfx id, AudioClip clip)
        {
            if (clip != null) clips[id] = clip;
        }

        public void Play(Sfx id, float volume = 1f, float pitchVariance = 0.05f, float pitch = 1f)
        {
            if (!clips.TryGetValue(id, out var clip) || clip == null) return;
            PlayClip(clip, volume, pitch + UnityEngine.Random.Range(-pitchVariance, pitchVariance));
        }

        public void PlayClip(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            if (Muted || clip == null || sources.Count == 0) return;
            var s = sources[next];
            next = (next + 1) % sources.Count;
            s.pitch = pitch;
            s.PlayOneShot(clip, volume * masterVolume);
        }

        /// <summary>
        /// Layered impact: low thump + body + high crack (+ boom and sub drop for heavy hits).
        /// Raise pitch a little per hit of a flurry so the sequence climbs.
        /// </summary>
        public void PlayImpact(bool heavy, AudioClip custom = null, float pitch = 1f)
        {
            if (custom != null) PlayClip(custom, 1f, 1f);
            if (heavy)
            {
                Play(Sfx.ImpactHeavy, 1f, 0.04f, pitch);
                Play(Sfx.SubDrop, 0.8f, 0.02f);
                Play(Sfx.PunchBody, 0.9f, 0.08f, pitch);
                Play(Sfx.ImpactCrack, 0.8f, 0.1f, pitch);
            }
            else
            {
                Play(Sfx.ImpactLight, 0.95f, 0.06f, pitch);
                Play(Sfx.PunchBody, 0.7f, 0.1f, pitch);
                Play(Sfx.ImpactCrack, 0.55f, 0.12f, pitch);
            }
        }

        // ---------------- synthesis helpers ----------------

        private static float Noise(System.Random rng) => (float)(rng.NextDouble() * 2.0 - 1.0);
        private static float Saw(float phase) => 2f * (phase - Mathf.Floor(phase + 0.5f));
        private static float Square(float phase) => (phase - Mathf.Floor(phase)) < 0.5f ? 1f : -1f;

        private static float Drive(float v) => (float)Math.Tanh(v);

        /// <summary>Sine falling from f0 to f1 (Hz) at the given rate, with a continuous phase.</summary>
        private static float Drop(float t, float f0, float f1, float rate) =>
            Mathf.Sin(2 * Mathf.PI * (f1 * t + (f0 - f1) * (1f - Mathf.Exp(-t * rate)) / rate));

        /// <summary>Attack/decay envelope: rises over attackFrac of the duration, then decays.</summary>
        private static float Env(float t, float d, float attackFrac, float decayPower)
        {
            float a = d * attackFrac;
            if (t < a) return t / Mathf.Max(0.0001f, a);
            return Mathf.Pow(1f - (t - a) / Mathf.Max(0.0001f, d - a), decayPower);
        }

        private static AudioClip Synth(string name, float duration, Func<float, float, float> f, float lowpass = 1f, bool highpass = false)
        {
            int n = Mathf.CeilToInt(duration * SampleRate);
            var data = new float[n];
            float lp = 0f, prev = 0f, hp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float v = f(t, duration);
                if (lowpass < 1f) { lp += (v - lp) * lowpass; v = lp; }
                if (highpass) { hp = 0.85f * (hp + v - prev); prev = v; v = hp; }
                data[i] = Mathf.Clamp(v, -1f, 1f);
            }
            // Tiny fade-out to avoid clicks.
            int fade = Mathf.Min(200, n);
            for (int i = 0; i < fade; i++) data[n - 1 - i] *= (float)i / fade;
            var clip = AudioClip.Create(name, n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
