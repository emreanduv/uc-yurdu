using System.Collections.Generic;
using UnityEngine;

namespace UcYurdu
{
    // All sounds are synthesised at startup: coins, bow, hits, building, horn, steppe wind and a plucked-string loop.
    public class Sfx : MonoBehaviour
    {
        public static Sfx I;
        const int SR = 44100;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        AudioSource one, amb, music;
        readonly System.Random rng = new System.Random(1923);

        float N() => (float)(rng.NextDouble() * 2 - 1);

        AudioClip Make(string name, float len, System.Func<float, float> f)
        {
            int n = (int)(SR * len); var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = Mathf.Clamp(f(i / (float)SR), -1f, 1f);
            var c = AudioClip.Create(name, n, 1, SR, false); c.SetData(d, 0); clips[name] = c; return c;
        }

        // Karplus-Strong plucked string, written into buf at offset.
        void Pluck(float[] buf, int at, float freq, float amp, float decay)
        {
            int p = Mathf.Max(2, (int)(SR / freq)); var ring = new float[p];
            for (int i = 0; i < p; i++) ring[i] = N() * amp;
            int len = Mathf.Min(buf.Length - at, (int)(SR * 2.5f)); int k = 0;
            for (int i = 0; i < len; i++)
            {
                int j = k % p, j2 = (k + 1) % p;
                float v = ring[j];
                ring[j] = (ring[j] + ring[j2]) * 0.5f * decay;
                buf[at + i] += v; k++;
            }
        }

        void Awake()
        {
            I = this;
            Make("coin", 0.25f, t => (Mathf.Sin(t * 2 * Mathf.PI * 1760f) * 0.5f + Mathf.Sin(t * 2 * Mathf.PI * 2637f) * 0.35f) * Mathf.Exp(-t * 16f) * 0.5f);
            Make("pay", 0.07f, t => Mathf.Sin(t * 2 * Mathf.PI * 1200f) * Mathf.Exp(-t * 60f) * 0.35f);
            float lp = 0;
            Make("bow", 0.32f, t => { lp += (N() - lp) * 0.08f; return (Mathf.Sin(t * 2 * Mathf.PI * (210f - t * 160f)) * 0.55f * Mathf.Exp(-t * 14f) + lp * Mathf.Exp(-t * 30f)) * 0.7f; });
            Make("hit", 0.16f, t => (N() * 0.45f + Mathf.Sin(t * 2 * Mathf.PI * 120f)) * Mathf.Exp(-t * 32f) * 0.6f);
            float lp2 = 0;
            Make("build", 0.9f, t => { lp2 += (N() - lp2) * 0.04f; return (Mathf.Sin(t * 2 * Mathf.PI * 52f) * Mathf.Exp(-t * 6f) + lp2 * 5f * Mathf.Exp(-t * 4f)) * 0.7f; });
            Make("horn", 1.6f, t =>
            {
                float env = Mathf.Clamp01(t * 6f) * Mathf.Clamp01((1.6f - t) * 2.5f);
                float f = 146.8f * (1f + 0.004f * Mathf.Sin(t * 30f));
                return (Mathf.Sin(t * 2 * Mathf.PI * f) + 0.5f * Mathf.Sin(t * 2 * Mathf.PI * f * 2f) + 0.3f * Mathf.Sin(t * 2 * Mathf.PI * f * 3f) + 0.15f * Mathf.Sin(t * 2 * Mathf.PI * f * 4f)) * env * 0.28f;
            });
            Make("die", 0.5f, t => (Mathf.Sin(t * 2 * Mathf.PI * (180f - t * 200f)) * 0.5f + N() * 0.2f) * Mathf.Exp(-t * 7f) * 0.5f);
            Make("win", 1.4f, t =>
            {
                float[] notes = { 440f, 523.3f, 659.3f, 880f }; int i = Mathf.Min(3, (int)(t / 0.22f)); float lt = t - i * 0.22f;
                return Mathf.Sin(t * 2 * Mathf.PI * notes[i]) * Mathf.Exp(-lt * 3f) * 0.3f;
            });
            float wl = 0;
            Make("amb", 10f, t =>
            {
                wl += (N() - wl) * 0.003f;
                float chirp = 0f; float bt = t % 3.7f;
                if (bt < 0.25f) chirp = Mathf.Sin(bt * 2 * Mathf.PI * (3200f + Mathf.Sin(bt * 90f) * 600f)) * Mathf.Sin(Mathf.PI * bt / 0.25f) * 0.05f;
                return wl * 2.5f * (0.6f + 0.4f * Mathf.Sin(t * 0.6f)) + chirp;
            });
            // plucked-string loop in A minor pentatonic, 16 s
            {
                int n = SR * 16; var buf = new float[n];
                float[] scale = { 220f, 261.6f, 293.7f, 329.6f, 392f, 440f, 523.3f };
                int[] melody = { 0, 2, 3, 4, 3, 2, 0, -1, 5, 4, 3, 2, 3, 2, 0, -1, 0, 2, 3, 5, 6, 5, 4, 3, 2, 3, 2, 0, 1, 0, -1, -1 };
                for (int i = 0; i < melody.Length; i++)
                {
                    if (melody[i] < 0) continue;
                    Pluck(buf, i * SR / 2, scale[melody[i]], 0.32f, 0.996f);
                    if (i % 4 == 0) Pluck(buf, i * SR / 2, 110f, 0.25f, 0.997f);
                }
                for (int i = 0; i < n; i++) buf[i] = Mathf.Clamp(buf[i], -1f, 1f) * 0.6f;
                var c = AudioClip.Create("music", n, 1, SR, false); c.SetData(buf, 0); clips["music"] = c;
            }
            one = gameObject.AddComponent<AudioSource>(); one.playOnAwake = false;
            amb = gameObject.AddComponent<AudioSource>(); amb.clip = clips["amb"]; amb.loop = true; amb.volume = 0.45f;
            music = gameObject.AddComponent<AudioSource>(); music.clip = clips["music"]; music.loop = true; music.volume = 0.35f;
        }

        public void StartAmbience() { if (!amb.isPlaying) amb.Play(); if (!music.isPlaying) music.Play(); }

        public void Play(string name, float vol = 1f, float pitch = 1f)
        {
            if (!clips.TryGetValue(name, out var c)) return;
            one.pitch = pitch;
            one.PlayOneShot(c, vol);
        }
    }
}
