using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace WaterRoad.World
{
    /// <summary>
    /// A body waking at a stone (Bruce 12-20): the download from the end of the arrival flight, on its own.
    /// Cyan voxels are pulled in from around the spot, the body builds up from the feet as the terminal's cyan
    /// lattice, then its own skin follows the lattice up, with a cyan flash, rising beeps, a sizzle and the
    /// lock-in chime. Played for every player respawn (yours and anyone else's) and for every person who comes
    /// back at their faction's stone (Greg's Chosen, the Reborn).
    ///
    /// Client only, nothing networked here: Vitals.RpcStoneWake starts it on every client. The body is hidden
    /// from that moment until the lattice reaches it (so a corpse doesn't slide over to the stone first). For
    /// your own respawn it waits until the death fade has mostly lifted, so you see yourself download. The
    /// schedule and the look are ArrivalFlight's (VoxFrom .. Done), measured from the first voxel.
    /// </summary>
    public sealed class StoneWakeFx : MonoBehaviour
    {
        // ---- the schedule (seconds from the first voxel), as in ArrivalFlight ----
        const float LatFrom = 0.45f, LatTo = 1.15f, SkinFrom = 0.9f, SkinTo = 1.6f, Done = 1.65f, GlitchFrom = 0.75f, GlitchTo = 0.9f;
        const float End = 2.4f;
        /// <summary>Further than this from the camera nobody plays it (the body just appears).</summary>
        const float PlayDistance = 90f;
        const float BodyTop = 2.1f;
        static readonly Color Cyan = new Color(0.37f, 0.95f, 1f);

        public static int Played;   // tests and /fxstats-style checks

        Transform body;
        bool mine;
        float clock = -1f, waitUntil;   // clock: seconds since the first voxel, -1 before
        Vector3 at;
        Material voxMat;
        readonly List<Transform> voxels = new List<Transform>();
        readonly List<Vector3> voxFrom = new List<Vector3>(), voxTo = new List<Vector3>();
        Light flash;
        HoloBody holo;
        bool bodyRestored, sSizzle, sChime;
        float nextBeep;
        AudioSource[] pool;

        static AudioClip cBeep, cSizzle, cChime;
        internal static AudioClip BeepClip => cBeep != null ? cBeep : (cBeep = TerminalIntro.Synth.Beep());
        internal static AudioClip SizzleClip => cSizzle != null ? cSizzle : (cSizzle = TerminalIntro.Synth.Glitch());
        internal static AudioClip ChimeClip => cChime != null ? cChime : (cChime = Chime());

        /// <summary>Play the download on this body, which has just woken at a stone. Mine = the local player's own.</summary>
        public static void Play(Transform who, bool mine)
        {
            if (NetworkBootstrap.IsHeadless || who == null) return;
            Camera cam = Camera.main;
            if (!mine && (cam == null || (cam.transform.position - who.position).sqrMagnitude > PlayDistance * PlayDistance)) return;
            if (HoloBody.Shader == null) return;
            // A second wake on the same body (dying again within seconds) replaces the first.
            foreach (StoneWakeFx old in FindObjectsByType<StoneWakeFx>(FindObjectsSortMode.None))
                if (old.body == who) Destroy(old.gameObject);
            var go = new GameObject("Stone Wake " + who.name);
            var fx = go.AddComponent<StoneWakeFx>();
            fx.body = who;
            fx.holo = new HoloBody(who);
            fx.mine = mine;
            fx.waitUntil = Time.unscaledTime + (mine ? 30f : 0f);
            fx.holo.Hide();
            Played++;
        }

        private void Update()
        {
            if (body == null) { Destroy(gameObject); return; }
            if (clock < 0f)
            {
                holo.Hide();   // bodies build their parts over a few frames (a fresh NPC, gear going on): keep them all hidden
                // Your own: after the death fade has mostly lifted (or a death flash is read and closed).
                if (mine && Time.unscaledTime < waitUntil && WaterRoad.Hud.ScreenFade > 0.35f) return;
                Begin();
            }
            else clock += HoloBody.Step;
            float t = clock;
            Voxels(t);
            Body(t);
            Sounds(t);
            if (t > End) Destroy(gameObject);
        }

        private void OnDestroy()
        {
            holo?.Dispose();
            if (voxMat != null) Destroy(voxMat);
        }

        // ------------------------------------------------------------------ setup

        void Begin()
        {
            clock = 0f;
            at = body.position;
            transform.position = at;
            BuildVoxels();
            MakeSounds();
        }

        void BuildVoxels()
        {
            voxMat = new Material(HoloBody.Shader);
            voxMat.SetColor("_BaseColor", new Color(0.6f, 2.2f, 2.6f));
            voxMat.SetFloat("_Solid", 10000f);
            voxMat.SetFloat("_Holo", 10000f);
            var rng = new System.Random(Random.Range(0, 1 << 30));
            for (int i = 0; i < 56; i++)
            {
                var v = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(v.GetComponent<Collider>());
                v.transform.SetParent(transform, false);
                Renderer r = v.GetComponent<Renderer>();
                r.sharedMaterial = voxMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, d = 2f + (float)rng.NextDouble() * 4.5f;
                voxFrom.Add(at + new Vector3(Mathf.Cos(a) * d, 0.4f + (float)rng.NextDouble() * 3.5f, Mathf.Sin(a) * d));
                voxTo.Add(at + new Vector3(((float)rng.NextDouble() - 0.5f) * 0.45f, 0.1f + (float)rng.NextDouble() * 1.7f, ((float)rng.NextDouble() - 0.5f) * 0.3f));
                v.transform.localScale = Vector3.one * (0.05f + (float)rng.NextDouble() * 0.07f);
                v.SetActive(false);
                voxels.Add(v.transform);
            }
            var lg = new GameObject("Stone Wake Flash");
            lg.transform.SetParent(transform, false);
            lg.transform.position = at + Vector3.up * 1.2f;
            flash = lg.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.color = Cyan;
            flash.range = 7f;
            flash.intensity = 0f;
            flash.shadows = LightShadows.None;
        }

        // ------------------------------------------------------------------ frame

        void Voxels(float t)
        {
            for (int i = 0; i < voxels.Count; i++)
            {
                float own = (i % 14) * 0.05f;
                float u = Mathf.InverseLerp(own, own + 0.75f, t);
                bool on = u > 0f && u < 1f;
                if (voxels[i].gameObject.activeSelf != on) voxels[i].gameObject.SetActive(on);
                if (!on) continue;
                float e = u * u * (3f - 2f * u);
                // Home in on the body where it stands now (it may still be settling onto the ground).
                Vector3 to = voxTo[i] + (body.position - at);
                Vector3 p = Vector3.Lerp(voxFrom[i], to, e) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 0.6f;
                voxels[i].position = p;
                voxels[i].rotation = Quaternion.Euler(t * 300f + i * 37f, t * 220f + i * 11f, 0);
            }
            if (flash != null)
            {
                flash.transform.position = body.position + Vector3.up * 1.2f;
                float build = t > LatFrom && t < Done ? 1.2f + Mathf.PingPong(t * 9f, 0.8f) : 0f;
                flash.intensity = Mathf.Max(build, Mathf.MoveTowards(flash.intensity, 0f, HoloBody.Step * 10f));
            }
        }

        void Body(float t)
        {
            if (t < LatFrom || bodyRestored) return;
            if (!holo.Swapped) { holo.Unhide(); holo.Swap(); }
            holo.Set(body.position.y, Ease(LatFrom, LatTo, t) * BodyTop, Ease(SkinFrom, SkinTo, t) * BodyTop, t > GlitchFrom && t < GlitchTo ? 0.6f : 0f);
            if (t >= Done)
            {
                bodyRestored = true;
                holo.Restore();
                if (flash != null) flash.intensity = 6f;
            }
        }

        static float Ease(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        // ------------------------------------------------------------------ sound

        void MakeSounds()
        {
            pool = new AudioSource[5];
            for (int i = 0; i < pool.Length; i++)
            {
                var a = gameObject.AddComponent<AudioSource>();
                a.playOnAwake = false;
                // Your own is in your head; anyone else's comes from where they stand.
                a.spatialBlend = mine ? 0f : 1f;
                a.rolloffMode = AudioRolloffMode.Linear;
                a.minDistance = 4f;
                a.maxDistance = 45f;
                pool[i] = a;
            }
        }

        void Sounds(float t)
        {
            if (pool == null) return;
            float v = mine ? 1f : 0.8f;
            if (!sSizzle && t >= LatFrom) { sSizzle = true; Sound(SizzleClip, 0.45f * v); }
            if (t > LatFrom && t < Done && t >= nextBeep) { Sound(BeepClip, 0.2f * v, Mathf.Lerp(0.8f, 2.2f, Ease(LatFrom, Done, t))); nextBeep = t + 0.07f; }
            if (!sChime && t >= Done) { sChime = true; Sound(ChimeClip, 0.7f * v); }
        }

        void Sound(AudioClip c, float vol, float pitch = 1f)
        {
            AudioSource free = pool[0];
            foreach (AudioSource a in pool) if (!a.isPlaying) { free = a; break; }
            free.transform.position = body != null ? body.position : at;
            free.clip = c; free.volume = vol; free.pitch = pitch;
            free.Play();
        }

        /// <summary>The lock-in chime (the arrival flight's): four rising notes.</summary>
        static AudioClip Chime()
        {
            const int Rate = TerminalIntro.Synth.Rate;
            float[] d = TerminalIntro.Synth.Buf(2.2f);
            float[] f = { 523.25f, 659.25f, 783.99f, 1046.5f };
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate, s = 0f;
                for (int k = 0; k < f.Length; k++) { float tk = t - k * 0.06f; if (tk > 0f) s += Mathf.Sin(tk * f[k] * 6.2832f) * Mathf.Exp(-tk * 2.2f); }
                d[i] = s;
            }
            return TerminalIntro.Synth.Make("wake_chime", d);
        }
    }
}
