using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace WaterRoad.World
{
    /// <summary>
    /// Now and then (Bruce 12-20: about one corpse in ten) a dead enemy is taken back the way the stones make
    /// people: one to three cyan sweeps run down the body and back, turning it to the terminal's lattice and
    /// back to skin, with the odd glitch, then a last sweep eats it from the top down and a few cyan voxels rise
    /// off it. Every part is random (count, speeds, gaps, direction of the drift), from a seed the server sends
    /// so every client sees the same sweep. A mystery, never explained.
    ///
    /// Client only: Vitals.RpcCorpseSweep starts it (Npc.OnDied rolls it, a few seconds before the corpse is
    /// removed). After the last sweep the body stays hidden until the server takes it away.
    /// </summary>
    public sealed class CorpseSweepFx : MonoBehaviour
    {
        const float PlayDistance = 80f;
        static readonly Color Cyan = new Color(0.37f, 0.95f, 1f);
        public static int Played;

        struct Pass { public float from, down, up; }

        Transform body;
        HoloBody holo;
        System.Random rng;
        float start, floor, top, vanishFrom, vanishTo, end;
        readonly List<Pass> passes = new List<Pass>();
        readonly List<(float from, float to)> glitches = new List<(float, float)>();
        readonly List<Transform> motes = new List<Transform>();
        readonly List<Vector3> moteDrift = new List<Vector3>();
        readonly List<float> moteBorn = new List<float>();
        Material moteMat;
        Light glow;
        AudioSource[] pool;
        int passSounded = -1;
        bool vanishSounded;
        float nextBeep;

        /// <summary>Sweep this corpse away. The seed makes every client's sweep the same.</summary>
        public static void Play(Transform corpse, int seed)
        {
            if (NetworkBootstrap.IsHeadless || corpse == null || HoloBody.Shader == null) return;
            Camera cam = Camera.main;
            if (cam == null || (cam.transform.position - corpse.position).sqrMagnitude > PlayDistance * PlayDistance) return;
            foreach (CorpseSweepFx old in FindObjectsByType<CorpseSweepFx>(FindObjectsSortMode.None))
                if (old.body == corpse) return;
            var go = new GameObject("Corpse Sweep " + corpse.name);
            var fx = go.AddComponent<CorpseSweepFx>();
            fx.body = corpse;
            fx.rng = new System.Random(seed);
            fx.Begin();
            Played++;
        }

        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        void Begin()
        {
            start = Time.unscaledTime;
            transform.position = body.position;
            holo = new HoloBody(body);
            floor = body.position.y - 0.15f;
            top = holo.Top(floor, 0.5f) + 0.05f;
            holo.Swap();
            holo.Set(floor, 100f, 100f, 0f);

            // The sweeps: down the body (skin to lattice), then back up (lattice to skin).
            float t = R(0f, 0.15f);
            int n = rng.Next(1, 4);
            for (int i = 0; i < n; i++)
            {
                float down = R(0.3f, 0.5f), up = down * R(0.55f, 0.85f);
                passes.Add(new Pass { from = t, down = down, up = up });
                if (rng.NextDouble() < 0.5) { float g = t + R(0.1f, down + up); glitches.Add((g, g + R(0.05f, 0.14f))); }
                t += down + up + R(0.1f, 0.35f);
            }
            vanishFrom = t;
            vanishTo = t + R(0.55f, 0.9f);
            end = vanishTo + 1.2f;

            // Light and sound.
            var lg = new GameObject("Sweep Glow");
            lg.transform.SetParent(transform, false);
            lg.transform.position = body.position + Vector3.up * 0.5f;
            glow = lg.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = Cyan;
            glow.range = 4.5f;
            glow.intensity = 0f;
            glow.shadows = LightShadows.None;
            pool = new AudioSource[3];
            for (int i = 0; i < pool.Length; i++)
            {
                var a = gameObject.AddComponent<AudioSource>();
                a.playOnAwake = false; a.spatialBlend = 1f; a.rolloffMode = AudioRolloffMode.Linear; a.minDistance = 3f; a.maxDistance = 35f;
                pool[i] = a;
            }
            moteMat = new Material(HoloBody.Shader);
            moteMat.SetColor("_BaseColor", new Color(0.6f, 2.2f, 2.6f));
            moteMat.SetFloat("_Solid", 10000f);
            moteMat.SetFloat("_Holo", 10000f);
        }

        private void Update()
        {
            // The server took the corpse away (or the body went back to the pool): done.
            if (body == null || !body.gameObject.activeInHierarchy) { Destroy(gameObject); return; }
            float t = Time.unscaledTime - start;
            float solid = 100f, holoTop = 100f, light = 0f;
            for (int i = 0; i < passes.Count; i++)
            {
                Pass p = passes[i];
                float a = t - p.from;
                if (a < 0f || a > p.down + p.up) continue;
                if (passSounded < i) { passSounded = i; Sound(StoneWakeFx.SizzleClip, 0.28f, R(0.8f, 1.25f)); }
                // Skin from the top down to below the feet, then back up past the head.
                solid = a < p.down ? Mathf.Lerp(top, -0.1f, Smooth(a / p.down)) : Mathf.Lerp(-0.1f, top + 0.05f, Smooth((a - p.down) / p.up));
                light = 1.4f;
            }
            if (t >= vanishFrom)
            {
                float u = Mathf.InverseLerp(vanishFrom, vanishTo, t);
                holoTop = Mathf.Lerp(top, -0.15f, Smooth(u));
                solid = holoTop - 0.3f;
                light = u < 1f ? 1.8f + Mathf.PingPong(t * 8f, 0.7f) : 0f;
                if (!vanishSounded) { vanishSounded = true; Sound(StoneWakeFx.SizzleClip, 0.35f, 0.7f); Motes(); }
                if (u < 1f && t >= nextBeep) { Sound(StoneWakeFx.BeepClip, 0.12f, Mathf.Lerp(2f, 0.7f, u)); nextBeep = t + 0.09f; }
            }
            float glitch = 0f;
            foreach (var g in glitches) if (t >= g.from && t <= g.to) glitch = 0.5f;

            if (t < vanishTo) holo.Set(floor, holoTop, solid, glitch);
            else { holo.Restore(); holo.Hide(); }
            if (glow != null)
            {
                glow.transform.position = body.position + Vector3.up * 0.5f;
                glow.intensity = Mathf.Max(light, Mathf.MoveTowards(glow.intensity, 0f, Time.unscaledDeltaTime * 6f));
            }
            Drift(t);
            // Stay to keep it hidden until the corpse is removed; give up after a while in case it never is.
            if (t > end + 6f) Destroy(gameObject);
        }

        void Motes()
        {
            int n = rng.Next(8, 20);
            Vector3 lean = new Vector3(R(-0.6f, 0.6f), 0f, R(-0.6f, 0.6f));
            for (int i = 0; i < n; i++)
            {
                var v = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(v.GetComponent<Collider>());
                v.transform.SetParent(transform, false);
                Renderer r = v.GetComponent<Renderer>();
                r.sharedMaterial = moteMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                v.transform.position = body.position + new Vector3(R(-0.5f, 0.5f), R(0.05f, top), R(-0.5f, 0.5f));
                v.transform.localScale = Vector3.one * R(0.04f, 0.09f);
                motes.Add(v.transform);
                moteDrift.Add(lean + new Vector3(R(-0.35f, 0.35f), R(0.8f, 2.2f), R(-0.35f, 0.35f)));
                moteBorn.Add(Time.unscaledTime - start + R(0f, 0.6f));
                v.SetActive(false);
            }
        }

        void Drift(float t)
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < motes.Count; i++)
            {
                if (motes[i] == null) continue;
                float age = t - moteBorn[i];
                bool on = age > 0f && age < 1.4f;
                if (motes[i].gameObject.activeSelf != on) motes[i].gameObject.SetActive(on);
                if (!on) continue;
                motes[i].position += moteDrift[i] * dt;
                motes[i].rotation = Quaternion.Euler(t * 260f + i * 31f, t * 190f + i * 17f, 0f);
                float s = motes[i].localScale.x;
                motes[i].localScale = Vector3.one * Mathf.Max(0.005f, s - dt * 0.05f);
            }
        }

        void Sound(AudioClip c, float vol, float pitch)
        {
            AudioSource free = pool[0];
            foreach (AudioSource a in pool) if (!a.isPlaying) { free = a; break; }
            free.clip = c; free.volume = vol; free.pitch = pitch;
            free.Play();
        }

        static float Smooth(float u) { u = Mathf.Clamp01(u); return u * u * (3f - 2f * u); }

        private void OnDestroy()
        {
            holo?.Dispose();
            if (moteMat != null) Destroy(moteMat);
        }
    }
}
