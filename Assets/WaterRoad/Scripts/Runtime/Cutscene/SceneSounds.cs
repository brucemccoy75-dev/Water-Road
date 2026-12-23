using System;
using System.Collections.Generic;
using UnityEngine;
using Synth = WaterRoad.TerminalIntro.Synth;

namespace WaterRoad.Cutscenes
{
    /// <summary>
    /// The sounds a cutscene makes for itself, synthesised like the rest of the game's (TerminalIntro.Synth), and a
    /// small player for them: Once plays a sound the first time its moment has come, Hold keeps a loop at a volume.
    /// </summary>
    public sealed class SceneSounds
    {
        readonly Transform at;
        readonly HashSet<string> played = new HashSet<string>();
        readonly Dictionary<string, AudioSource> loops = new Dictionary<string, AudioSource>();
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

        public SceneSounds(Transform parent)
        {
            at = new GameObject("Sounds").transform;
            at.SetParent(parent, false);
        }

        static AudioClip Clip(string name)
        {
            if (clips.TryGetValue(name, out AudioClip c) && c != null) return c;
            return clips[name] = Make(name);
        }

        /// <summary>Make the clips now, so that none is synthesised in the middle of a shot.</summary>
        public void Warm(params string[] names) { foreach (string n in names) Clip(n); }

        AudioSource Source(string name, bool loop)
        {
            var a = at.gameObject.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.spatialBlend = 0f;
            a.loop = loop;
            a.clip = Clip(name);
            return a;
        }

        /// <summary>Play `clip` once, when `when` first is true. `key` tells two uses of one clip apart.</summary>
        public void Once(string key, bool when, string clip, float volume, float pitch = 1f, float pan = 0f)
        {
            if (!when || !played.Add(key)) return;
            AudioSource a = Source(clip, false);
            a.volume = volume; a.pitch = pitch; a.panStereo = pan;
            a.Play();
        }

        /// <summary>Keep a loop running at this volume (0 = silent, at once).</summary>
        public void Hold(string clip, float volume, float pitch = 1f)
        {
            if (!loops.TryGetValue(clip, out AudioSource a))
            {
                if (volume <= 0f) return;
                loops[clip] = a = Source(clip, true);
                a.Play();
            }
            a.volume = volume;
            a.pitch = pitch;
        }

        // ------------------------------------------------------------------ the clips

        const int Rate = Synth.Rate;

        /// <summary>A resonance: rings at `f` with bandwidth `bw`.</summary>
        sealed class Ring
        {
            float y1, y2;
            public float Next(float x, float f, float bw)
            {
                float r = Mathf.Exp(-Mathf.PI * bw / Rate);
                float y = x * (1f - r) + 2f * r * Mathf.Cos(2f * Mathf.PI * f / Rate) * y1 - r * r * y2;
                y2 = y1; y1 = y;
                return y;
            }
        }

        /// <summary>A throat: a buzz at pitch(t) with breath in it, through three vowel resonances, shaped by loud(t).</summary>
        static float[] Voice(float seconds, Func<float, float> pitch, Func<float, float> loud, float f1, float f2, float f3, float breath)
        {
            float[] d = Synth.Buf(seconds);
            Ring a = new Ring(), b = new Ring(), c = new Ring();
            float ph = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                ph = Mathf.Repeat(ph + pitch(t) / Rate, 1f);
                float x = (1f - 2f * ph) + Synth.N() * breath;
                d[i] = (a.Next(x, f1, 120f) + b.Next(x, f2, 160f) * 0.7f + c.Next(x, f3, 260f) * 0.4f) * loud(t);
            }
            return d;
        }

        /// <summary>Heard from far off: duller, with the valley's echo.</summary>
        static float[] Far(float[] d, float dull, float tail)
        {
            float[] o = new float[d.Length + Mathf.CeilToInt(tail * Rate)];
            float lp = 0f;
            for (int i = 0; i < o.Length; i++) { lp += ((i < d.Length ? d[i] : 0f) - lp) * dull; o[i] = lp; }
            foreach (var (s, g) in new[] { (0.11f, 0.4f), (0.23f, 0.28f), (0.41f, 0.17f) })
            {
                int k = (int)(s * Rate);
                for (int i = o.Length - 1; i >= k; i--) o[i] += o[i - k] * g;
            }
            return o;
        }

        static void Add(float[] into, float[] d, float at, float gain)
        {
            int k = (int)(at * Rate);
            for (int i = 0; i < d.Length && i + k < into.Length; i++) into[i + k] += d[i] * gain;
        }

        static float Bump(float t, float a, float b, float edge) => Mathf.Clamp01((t - a) / edge) * Mathf.Clamp01((b - t) / edge);

        /// <summary>Dry crackle: grains of high noise, `thick` of them a second.</summary>
        static float[] Crackle(float seconds, float thick, float grain, Func<float, float> loud)
        {
            float[] d = Synth.Buf(seconds);
            float env = 0f, last = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                if ((Synth.N() + 1f) * 0.5f < thick / Rate) env = 0.4f + 0.6f * Mathf.Abs(Synth.N());
                env *= Mathf.Exp(-1f / (grain * Rate));
                float n = Synth.N();
                d[i] = (n - last) * env * loud(t);
                last = n;
            }
            return d;
        }

        static AudioClip Make(string name)
        {
            var rng = new System.Random(name.GetHashCode() & 0xffff);
            float R() => (float)rng.NextDouble();
            switch (name)
            {
                case "scream":      // three voices, each stopping as if a hand came down on it
                {
                    float[] o = Synth.Buf(3.4f);
                    foreach (var (at, len, f, g) in new[] { (0.05f, 0.95f, 620f, 1f), (0.9f, 0.7f, 430f, 0.8f), (1.55f, 1.05f, 760f, 0.9f) })
                        Add(o, Voice(len, t => f * (1f + 0.35f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / len * 0.8f)) + 0.03f * Mathf.Sin(t * 41f)),
                            t => Mathf.Clamp01(t / 0.05f) * (t < len - 0.012f ? 1f : 0f), 980f, 1650f, 2900f, 0.5f), at, g);
                    return Synth.Make(name, Far(o, 0.35f, 0.7f));
                }
                case "breath":      // running: in and out, twice a second
                {
                    float[] d = Synth.Buf(4f);
                    Ring a = new Ring(), b = new Ring();
                    for (int i = 0; i < d.Length; i++)
                    {
                        float t = (float)i / Rate, u = Mathf.Repeat(t * 1.9f, 1f);
                        bool inward = u < 0.42f;
                        float e = inward ? Bump(u, 0f, 0.4f, 0.1f) * 0.6f : Bump(u, 0.46f, 0.95f, 0.12f);
                        float n = Synth.N();
                        d[i] = (a.Next(n, inward ? 1500f : 800f, 500f) + b.Next(n, inward ? 2600f : 1500f, 700f) * 0.6f) * e;
                    }
                    return Synth.Make(name, d);
                }
                case "leaves": return Synth.Make(name, Crackle(1.1f, 900f, 0.004f, t => Mathf.Clamp01(t / 0.04f) * Mathf.Exp(-t * 3f)));
                case "thud":
                {
                    float[] d = Synth.Buf(0.6f);
                    float lp = 0f;
                    for (int i = 0; i < d.Length; i++)
                    {
                        float t = (float)i / Rate;
                        lp += (Synth.N() - lp) * 0.09f;
                        d[i] = Mathf.Sin(t * Mathf.Lerp(95f, 45f, t / 0.3f) * 6.2832f) * Mathf.Exp(-t * 14f) + lp * 2.5f * Mathf.Exp(-t * 22f);
                    }
                    return Synth.Make(name, d);
                }
                case "murmur":      // low voices round the stone
                {
                    float[] o = Synth.Buf(5.6f);
                    for (int v = 0; v < 3; v++)
                    {
                        float f = 88f + v * 21f, p = R() * 9f;
                        Add(o, Voice(5.2f, t => f * (1f + 0.06f * Mathf.Sin(t * 2.1f + p)),
                            t => Mathf.Pow(Mathf.Abs(Mathf.Sin(t * (7.3f + v) + p)), 1.5f) * Mathf.Clamp01(1.3f * Mathf.Sin(t * 1.3f + p * 2f) + 0.3f) * Bump(t, 0f, 5.2f, 0.4f),
                            430f + v * 60f, 950f + v * 90f, 2300f, 0.15f), 0.1f * v, 1f);
                    }
                    return Synth.Make(name, Far(o, 0.2f, 0.4f));
                }
                case "laugh":
                {
                    float[] d = Voice(1.5f, t => Mathf.Lerp(190f, 120f, t / 1.5f) * (1f + 0.12f * Mathf.Sin(t * 5.2f * 6.2832f)),
                        t => { float u = Mathf.Repeat(t * 5.2f, 1f); return Mathf.Clamp01(u / 0.08f) * Mathf.Exp(-u * 4.5f) * Mathf.Clamp01((1.4f - t) / 0.7f); }, 700f, 1150f, 2500f, 0.5f);
                    return Synth.Make(name, Far(d, 0.3f, 0.5f));
                }
                case "paper": return Synth.Make(name, Crackle(1.3f, 260f, 0.0035f, t => Bump(Mathf.Repeat(t, 0.45f), 0f, 0.38f, 0.08f) * Mathf.Clamp01((1.3f - t) / 0.3f)));
                case "cough":
                {
                    float[] o = Synth.Buf(1.7f);
                    foreach (var (at, g) in new[] { (0f, 1f), (0.36f, 0.7f), (0.95f, 0.85f) })
                        Add(o, Voice(0.3f, t => 230f - 200f * t, t => Mathf.Clamp01(t / 0.008f) * Mathf.Exp(-t * 14f), 820f, 1400f, 2700f, 2.5f), at, g);
                    return Synth.Make(name, o);
                }
                case "splash":
                {
                    float[] d = Synth.Buf(0.9f);
                    Ring a = new Ring();
                    for (int i = 0; i < d.Length; i++)
                    {
                        float t = (float)i / Rate, n = Synth.N();
                        d[i] = (n * 0.25f + a.Next(n, 700f + 900f * Mathf.Exp(-t * 6f), 300f)) * Mathf.Clamp01(t / 0.01f) * Mathf.Exp(-t * 6f);
                    }
                    return Synth.Make(name, d);
                }
                case "stonehum":
                {
                    float[] d = Synth.Buf(4.2f);
                    for (int i = 0; i < d.Length; i++)
                    {
                        float t = (float)i / Rate, s = 0f;
                        foreach (var (f, g) in new[] { (65.5f, 1f), (66.25f, 0.8f), (131f, 0.5f), (196.5f, 0.3f), (393f, 0.12f), (524.5f, 0.07f) }) s += Mathf.Sin(t * f * 6.2832f) * g;
                        d[i] = s;
                    }
                    return Synth.Loop(name, d, 0.2f);
                }
                case "buzz":        // static under your hand
                {
                    float[] d = Synth.Buf(2f);
                    for (int i = 0; i < d.Length; i++)
                    {
                        float t = (float)i / Rate, ph = Mathf.Repeat(t * 100f, 1f);
                        d[i] = (ph < 0.12f ? 1f : -0.15f) * (0.5f + 0.5f * Mathf.Abs(Synth.N())) + 0.2f * Synth.N();
                    }
                    return Synth.Loop(name, d, 0.1f);
                }
                case "wind":
                {
                    float[] d = Synth.Buf(6f);
                    Ring a = new Ring(), b = new Ring();
                    for (int i = 0; i < d.Length; i++)
                    {
                        float t = (float)i / Rate, n = Synth.N(), g = 0.6f + 0.4f * Mathf.Sin(t * 6.2832f / 6f);
                        d[i] = (a.Next(n, 260f + 90f * g, 160f) + b.Next(n, 620f + 200f * g, 300f) * 0.4f) * g;
                    }
                    return Synth.Loop(name, d, 0.5f);
                }
                case "download":    // the stone's own sound, as big as a house: a falling-apart arpeggio four octaves down
                {
                    float[] d = Synth.Buf(4.6f);
                    float ph = 0f, lp = 0f;
                    for (int i = 0; i < d.Length; i++)
                    {
                        float t = (float)i / Rate, u = t / 4.6f;
                        int step = (int)(t * 11f);
                        float f = 55f * Mathf.Pow(2f, u * 2f) * new[] { 1f, 1.5f, 2f, 3f, 2.5f }[step % 5];
                        ph = Mathf.Repeat(ph + f / Rate, 1f);
                        lp += (Synth.N() - lp) * 0.2f;
                        d[i] = ((ph < 0.5f ? 0.5f : -0.5f) * (1f - 0.6f * Mathf.Repeat(t * 11f, 1f)) + Mathf.Sin(t * 41f * 6.2832f) * 0.6f + lp * 0.8f) * Bump(t, 0f, 4.6f, 0.35f);
                    }
                    return Synth.Make(name, Far(d, 0.35f, 0.8f));
                }
                case "stonefall":   // one course of stone landing on another
                {
                    float[] d = Synth.Buf(0.8f);
                    Ring a = new Ring();
                    float lp = 0f;
                    for (int i = 0; i < d.Length; i++)
                    {
                        float t = (float)i / Rate, n = Synth.N();
                        lp += (n - lp) * 0.12f;
                        d[i] = Mathf.Sin(t * Mathf.Lerp(70f, 34f, t / 0.4f) * 6.2832f) * Mathf.Exp(-t * 9f) + lp * 2f * Mathf.Exp(-t * 18f) + a.Next(n, 1900f, 700f) * 0.5f * Mathf.Exp(-t * 40f);
                    }
                    return Synth.Make(name, d);
                }
                case "tick":
                {
                    float[] d = Synth.Buf(0.25f);
                    Ring a = new Ring(), b = new Ring();
                    for (int i = 0; i < d.Length; i++)
                    {
                        float t = (float)i / Rate, x = t < 0.002f ? 1f : 0f;
                        d[i] = a.Next(x, 1450f, 40f) + b.Next(x, 520f, 30f) * 0.8f;
                    }
                    return Synth.Make(name, Far(d, 0.6f, 0.4f));
                }
                case "piano":       // three notes, from somewhere upstairs
                {
                    float[] d = Synth.Buf(3.2f);
                    foreach (var (at, f) in new[] { (0f, 329.63f), (0.62f, 311.13f), (1.24f, 246.94f) })
                        for (int i = (int)(at * Rate); i < d.Length; i++)
                        {
                            float t = (float)i / Rate - at, s = 0f;
                            for (int k = 1; k <= 6; k++) s += Mathf.Sin(t * f * k * (1f + 0.0004f * k * k) * 6.2832f) * Mathf.Exp(-t * (1.3f + k * 0.9f)) / (k * k * 0.6f + 0.4f);
                            d[i] += s * Mathf.Clamp01(t / 0.004f);
                        }
                    return Synth.Make(name, Far(d, 0.3f, 0.6f));
                }
                case "chisel":
                {
                    float[] d = Synth.Buf(0.35f);
                    Ring a = new Ring(), b = new Ring();
                    for (int i = 0; i < d.Length; i++)
                    {
                        float t = (float)i / Rate, n = Synth.N() * Mathf.Exp(-t * 90f);
                        d[i] = a.Next(n, 3300f, 60f) + b.Next(n, 5100f, 90f) * 0.6f + n * 0.3f;
                    }
                    return Synth.Make(name, d);
                }
                case "beat": return Synth.Beat();
                case "gasp": return Synth.Gasp();
            }
            throw new ArgumentException("no such sound: " + name);
        }
    }
}
