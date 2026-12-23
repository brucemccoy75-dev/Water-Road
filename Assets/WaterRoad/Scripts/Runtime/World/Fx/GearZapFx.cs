using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace WaterRoad.World
{
    /// <summary>
    /// Once in a while (Bruce 12-23) a weapon or shield one of the Reborn has equipped forgets to be iron: for less
    /// than a second a cyan sweep runs over it, it is the terminal's lattice, it tears sideways, and it is iron
    /// again. The same look as the rare corpse sweeps (CorpseSweepFx), with the same rule: never explained.
    ///
    /// Client only and nobody's business but this client's: two players need not see the same flicker. Each held
    /// thing keeps its own clock, and a swing sometimes sets one off, so it turns up in fights too.
    /// </summary>
    public sealed class GearZapFx : MonoBehaviour
    {
        const float SeenFrom = 35f;                       // metres: further off nobody would notice
        public static float MinGap = 25f, MaxGap = 80f;   // seconds between one thing's zaps
        public static float SwingChance = 0.05f;
        static readonly Color Cyan = new Color(0.37f, 0.95f, 1f);
        public static int Played;

        sealed class Held { public Transform gear; public float next; }

        readonly List<Held> held = new List<Held>();
        System.Func<bool> dead;

        // The one that is going now.
        HoloBody holo;
        Transform on;
        float clock, length, floor, top;
        readonly List<(float from, float to, bool down)> sweeps = new List<(float, float, bool)>();
        float glitchFrom, glitchTo;
        Light glow;
        AudioSource voice;
        Material moteMat;
        readonly List<Transform> motes = new List<Transform>();
        readonly List<Vector3> drift = new List<Vector3>();

        /// <summary>Watch the weapon and shield on this body (GearVisual's "Gear Main" and "Gear Off").</summary>
        public static GearZapFx Watch(PersonBody body, System.Func<bool> dead)
        {
            if (NetworkBootstrap.IsHeadless || body == null || HoloBody.Shader == null) return null;
            var fx = body.gameObject.AddComponent<GearZapFx>();
            fx.dead = dead;
            foreach (Transform t in body.GetComponentsInChildren<Transform>(true))
                if (t.name == "Gear Main" || t.name == "Gear Off") fx.held.Add(new Held { gear = t, next = Time.time + Random.Range(4f, MaxGap) });
            if (fx.held.Count == 0) { Destroy(fx); return null; }
            return fx;
        }

        /// <summary>It struck: now and then that is when it slips.</summary>
        public void Swung() { if (Random.value < SwingChance) Zap(); }

        /// <summary>One of the things it holds goes now.</summary>
        public void Zap()
        {
            if (holo != null || held.Count == 0) return;
            Begin(held[Random.Range(0, held.Count)]);
        }

        bool Near()
        {
            Camera cam = Camera.main;
            return cam != null && (cam.transform.position - transform.position).sqrMagnitude < SeenFrom * SeenFrom;
        }

        void Begin(Held h)
        {
            h.next = Time.time + Random.Range(MinGap, MaxGap);
            if (h.gear == null || !h.gear.gameObject.activeInHierarchy || dead != null && dead() || !Near()) return;
            on = h.gear;
            holo = new HoloBody(on);
            holo.Swap();
            Bounds();
            clock = 0f;
            sweeps.Clear();
            float t = 0f;
            int n = Random.Range(1, 4);
            for (int i = 0; i < n; i++)
            {
                float d = Random.Range(0.12f, 0.26f);
                sweeps.Add((t, t + d, i % 2 == 0));
                t += d + (Random.value < 0.4f ? Random.Range(0.03f, 0.16f) : 0f);
            }
            if (n % 2 == 1) { float d = Random.Range(0.1f, 0.2f); sweeps.Add((t, t + d, false)); t += d; }   // back to iron
            length = t;
            glitchFrom = Random.Range(0f, length * 0.6f);
            glitchTo = glitchFrom + Random.Range(0.06f, 0.16f);
            if (glow == null)
            {
                glow = new GameObject("Zap Glow").AddComponent<Light>();
                glow.transform.SetParent(transform, false);
                glow.type = LightType.Point; glow.color = Cyan; glow.range = 3f; glow.shadows = LightShadows.None;
                voice = glow.gameObject.AddComponent<AudioSource>();
                voice.playOnAwake = false; voice.spatialBlend = 1f; voice.rolloffMode = AudioRolloffMode.Linear; voice.minDistance = 2f; voice.maxDistance = 18f;
            }
            glow.enabled = true;
            voice.clip = StoneWakeFx.SizzleClip; voice.volume = 0.16f; voice.pitch = Random.Range(1.3f, 1.9f);
            voice.Play();
            Motes();
            Played++;
        }

        /// <summary>The height it reaches over now: it is in a moving hand, and the lattice is cut by height.</summary>
        void Bounds()
        {
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (Renderer r in on.GetComponentsInChildren<Renderer>())
            {
                lo = Mathf.Min(lo, r.bounds.min.y);
                hi = Mathf.Max(hi, r.bounds.max.y);
            }
            if (lo > hi) { lo = on.position.y; hi = lo + 0.1f; }
            floor = lo - 0.02f;
            top = hi - lo + 0.04f;
        }

        void Motes()
        {
            if (moteMat == null)
            {
                moteMat = new Material(HoloBody.Shader);
                moteMat.SetColor("_BaseColor", new Color(0.6f, 2.2f, 2.6f));
                moteMat.SetFloat("_Solid", 10000f);
                moteMat.SetFloat("_Holo", 10000f);
            }
            int n = Random.Range(3, 7);
            for (int i = 0; i < n; i++)
            {
                var v = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(v.GetComponent<Collider>());
                Renderer r = v.GetComponent<Renderer>();
                r.sharedMaterial = moteMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                v.transform.position = on.position + Random.insideUnitSphere * 0.25f;
                v.transform.localScale = Vector3.one * Random.Range(0.015f, 0.035f);
                motes.Add(v.transform);
                drift.Add(Random.insideUnitSphere * 0.4f + Vector3.up * Random.Range(0.2f, 0.7f));
            }
        }

        private void LateUpdate()
        {
            for (int i = motes.Count - 1; i >= 0; i--)
            {
                Transform m = motes[i];
                float s = m != null ? m.localScale.x - HoloBody.Step * 0.035f : 0f;
                if (s <= 0.003f) { if (m != null) Destroy(m.gameObject); motes.RemoveAt(i); drift.RemoveAt(i); continue; }
                m.position += drift[i] * HoloBody.Step;
                m.localScale = Vector3.one * s;
            }
            if (holo == null)
            {
                foreach (Held h in held) if (Time.time >= h.next) { Begin(h); break; }
                return;
            }
            clock += HoloBody.Step;
            // Dead: the corpse sweeps may want these renderers next, so give them back at once.
            if (on == null || clock >= length || dead != null && dead()) { End(); return; }
            Bounds();
            float solid = top + 1f;
            bool lattice = false;
            foreach (var (from, to, down) in sweeps)
            {
                if (clock < from) break;
                float u = Mathf.Clamp01((clock - from) / (to - from));
                solid = down ? Mathf.Lerp(top, -0.1f, u) : Mathf.Lerp(-0.1f, top + 0.06f, u);
                lattice = true;
            }
            holo.Set(floor, 100f, solid, clock >= glitchFrom && clock <= glitchTo ? 0.6f : 0f);
            glow.transform.position = on.position;
            glow.intensity = lattice ? 0.7f + Mathf.PingPong(clock * 9f, 0.6f) : 0f;
        }

        void End()
        {
            holo?.Dispose();
            holo = null;
            on = null;
            if (glow != null) glow.enabled = false;
        }

        private void OnDisable() => End();

        private void OnDestroy()
        {
            End();
            foreach (Transform m in motes) if (m != null) Destroy(m.gameObject);
            if (moteMat != null) Destroy(moteMat);
        }
    }
}
