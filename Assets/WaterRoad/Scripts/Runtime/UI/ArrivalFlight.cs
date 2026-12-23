using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using WaterRoad.World;

namespace WaterRoad
{
    /// <summary>
    /// The way in (Bruce 12-20): straight after the terminal's INSERT SUBJECT? Y, about 12 s, every class.
    /// The camera rushes down the inside of a network cord (cyan packets, rings, light at the end), bursts out
    /// of its mouth on the riverbed under Greg's rock, rises through the murky water, breaks the surface with
    /// the sea temple above, swings west and flies fast and low down the river to the Waking Stone, then
    /// settles beside the player, whose body downloads in the terminal's cyan lattice (voxels pulled in, the
    /// lattice up from the feet, then skin), and glides into the play camera. It says nothing: the Architect's
    /// routing lines type in the corner, between letterbox bars.
    ///
    /// Client only, in the real world: it drives the main camera through PlayerMotor.Director (after the
    /// follow camera, whose pose it blends back into at the end), so the river, the fog under water and the
    /// world are all the game's own. The cord is a tube mesh with IntroCord.shader; the body uses
    /// IntroSubject.shader for the download and gets its own materials back after. A cutscene Volume adds
    /// vignette, chromatic aberration and lens distortion (strongest in the cord). Sounds are synthesised
    /// (TerminalIntro.Synth). Esc or Space skips. With -introvideo the clock is IntroRecorder's.
    /// </summary>
    [DefaultExecutionOrder(5000)]
    public sealed class ArrivalFlight : MonoBehaviour
    {
        // ---- the schedule (seconds) ----
        const float CordEnd = 1.7f, Surface = 3.05f, RiverFrom = 4.9f, RiverTo = 8.5f, Hold = 9.7f;
        const float VoxFrom = 9.3f, LatFrom = 9.75f, LatTo = 10.45f, SkinFrom = 10.2f, SkinTo = 10.9f, Done = 10.95f;
        const float GlideTo = 11.9f, End = 12.3f;

        static ArrivalFlight current;
        public static bool Playing => current != null;

        Action<bool> onDone;
        float start, recStart;
        bool recording, finished, skipped;
        PlayerCharacter me;
        Camera cam;
        float baseFov;
        Vector3 player, ruthAt, exitPos, exitDir, holdPos;
        Quaternion playPose;
        Vector3 playPos;

        // ---- the path ----
        readonly List<Vector3> cordPts = new List<Vector3>();
        float cordLen;
        struct Key { public float t; public Vector3 pos, look; public float fov; }
        readonly List<Key> keys = new List<Key>();

        // ---- objects ----
        GameObject cord, stage;
        Material cordMat, voxMat;
        readonly List<Transform> voxels = new List<Transform>();
        readonly List<Vector3> voxFrom = new List<Vector3>();
        readonly List<Vector3> voxTo = new List<Vector3>();
        Renderer[] bodyRenderers;
        Material[][] bodyOriginals;
        readonly List<Material> bodyMats = new List<Material>();
        bool bodySwapped, bodyRestored;
        Light flash;
        Volume volume;
        Vignette vignette;
        ChromaticAberration chroma;
        LensDistortion lens;
        bool hudWasHidden;

        // ---- text ----
        Font font;
        sealed class Line { public float t; public string text; public Func<float, string> live; public Color c; }
        readonly List<Line> lines = new List<Line>();
        int told;
        static readonly Color Cyan = new Color(0.37f, 0.95f, 1f);

        // ---- sound ----
        AudioSource rush, under, wind, swell;
        readonly List<AudioSource> pool = new List<AudioSource>();
        AudioClip cZip, cBurst, cSplash, cBloop, cBeep, cChime, cSizzle, cWhoosh;
        float nextZip, nextBloop, nextBeep;
        bool sBurst, sSplash, sWhoosh, sChime, sSizzle, sWhoosh2;

        /// <summary>Start the flight; `done(skipped)` is called when the player has control. False if it can't run
        /// here (no local player yet, or a headless client), and the caller hands over itself.</summary>
        public static bool Play(Action<bool> done)
        {
            if (NetworkBootstrap.IsHeadless || PlayerCharacter.Local == null || Camera.main == null) return false;
            if (current != null) Destroy(current.gameObject);
            var go = new GameObject("Arrival Flight");
            DontDestroyOnLoad(go);
            current = go.AddComponent<ArrivalFlight>();
            current.onDone = done;
            current.Begin();
            return true;
        }

        float T => recording ? IntroRecorder.Seconds - recStart : Time.unscaledTime - start;

        void Begin()
        {
            me = PlayerCharacter.Local;
            cam = Camera.main;
            baseFov = cam.fieldOfView;
            player = me.transform.position;
            Talker ruth = Talker.Find(WaterRoad.Server.GameServer.RuthId);
            ruthAt = ruth != null ? ruth.transform.position : player + me.transform.forward * 2.4f;
            recording = IntroRecorder.Active;
            recStart = IntroRecorder.Seconds;
            start = Time.unscaledTime;
            font = Resources.Load<Font>("Fonts/ChakraPetch-Medium");

            BuildCord();
            BuildKeys();
            BuildVoxels();
            BuildVolume();
            MakeSounds();
            Script();
            HideBody(true);
            hudWasHidden = Hud.Hidden;
            Hud.Hidden = true;
            PlayerMotor.Director = Direct;
            // The flight is in full morning light from its first frame (Bruce 12-20: "too dark doing it at night",
            // then "make sure it's light before that opening cut scene as well"): the waking sunrise ends here.
            DayNight.SunriseAt(1f);
            Debug.Log($"[WaterRoad] arrival flight starts: cord mouth {exitPos}, player {player}");
        }

        // ------------------------------------------------------------------ the route

        void BuildCord()
        {
            // The mouth lies on the riverbed in the channel under Greg's rock, pointing downstream (west).
            float x = 1616f;
            float z = WorldLayout.RiverZ(x);
            float bed = Mathf.Min(WorldLayout.RiverBed, Water.GroundY(new Vector3(x, 0, z)));
            if (float.IsNegativeInfinity(bed) || bed > WorldLayout.WaterLevel - 1.2f) bed = WorldLayout.RiverBed;
            exitPos = new Vector3(x, bed + 0.75f, z);
            Vector3 down = new Vector3(-1f, 0f, (WorldLayout.RiverZ(x - 5f) - z) / 5f).normalized;
            exitDir = down;
            // Up out of the ground in a long bend: from 26 m under the bed to the mouth.
            Vector3 side = Vector3.Cross(Vector3.up, down);
            Vector3[] ctrl =
            {
                exitPos - down * 52f + Vector3.down * 26f + side * 6f,
                exitPos - down * 34f + Vector3.down * 16f - side * 4f,
                exitPos - down * 18f + Vector3.down * 5f + side * 2f,
                exitPos - down * 7f + Vector3.down * 0.6f,
                exitPos,
            };
            cordPts.Clear();
            for (int i = 0; i < ctrl.Length - 1; i++)
                for (int s = 0; s < 12; s++)
                    cordPts.Add(CatmullRom(ctrl[Mathf.Max(0, i - 1)], ctrl[i], ctrl[i + 1], ctrl[Mathf.Min(ctrl.Length - 1, i + 2)], s / 12f));
            cordPts.Add(exitPos);
            cordLen = 0f;
            for (int i = 1; i < cordPts.Count; i++) cordLen += Vector3.Distance(cordPts[i - 1], cordPts[i]);

            cord = new GameObject("Network Cord");
            cord.AddComponent<MeshFilter>().sharedMesh = TubeMesh(cordPts, 0.62f, 28);
            cordMat = new Material(Resources.Load<Shader>("Intro/IntroCord"));
            cordMat.SetFloat("_Len", cordLen);
            var r = cord.AddComponent<MeshRenderer>();
            r.sharedMaterial = cordMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        static Mesh TubeMesh(List<Vector3> pts, float radius, int sides)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            float along = 0f;
            Vector3 up = Vector3.up;
            for (int i = 0; i < pts.Count; i++)
            {
                if (i > 0) along += Vector3.Distance(pts[i - 1], pts[i]);
                Vector3 fwd = (pts[Mathf.Min(pts.Count - 1, i + 1)] - pts[Mathf.Max(0, i - 1)]).normalized;
                Vector3 right = Vector3.Cross(up, fwd).normalized;
                if (right.sqrMagnitude < 0.01f) right = Vector3.right;
                Vector3 u = Vector3.Cross(fwd, right);
                for (int s = 0; s <= sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    v.Add(pts[i] + (right * Mathf.Cos(a) + u * Mathf.Sin(a)) * radius);
                    uv.Add(new Vector2(s / (float)sides, along));
                }
            }
            int ring = sides + 1;
            for (int i = 0; i < pts.Count - 1; i++)
                for (int s = 0; s < sides; s++)
                {
                    int a = i * ring + s, b = a + ring;
                    tri.Add(a); tri.Add(b); tri.Add(a + 1);
                    tri.Add(a + 1); tri.Add(b); tri.Add(b + 1);
                }
            // The cap over the mouth: pure light (uv.y past the length).
            int c = v.Count;
            Vector3 end = pts[pts.Count - 1], dir = (end - pts[pts.Count - 2]).normalized;
            v.Add(end + dir * 0.05f); uv.Add(new Vector2(0, along + 2f));
            int last = (pts.Count - 1) * ring;
            for (int s = 0; s < sides; s++)
            {
                tri.Add(c); tri.Add(last + s); tri.Add(last + s + 1);
            }
            var m = new Mesh { name = "Cord" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }

        Vector3 OnCord(float d, out Vector3 fwd)
        {
            float acc = 0f;
            for (int i = 1; i < cordPts.Count; i++)
            {
                float seg = Vector3.Distance(cordPts[i - 1], cordPts[i]);
                if (acc + seg >= d || i == cordPts.Count - 1)
                {
                    float u = seg > 0f ? Mathf.Clamp01((d - acc) / seg) : 0f;
                    fwd = (cordPts[i] - cordPts[i - 1]).normalized;
                    return Vector3.Lerp(cordPts[i - 1], cordPts[i], u);
                }
                acc += seg;
            }
            fwd = exitDir;
            return exitPos;
        }

        static Vector3 River(float x, float y, float dz = 0f) => new Vector3(x, y, WorldLayout.RiverZ(x) + dz);

        void BuildKeys()
        {
            keys.Clear();
            Vector3 temple = new Vector3(Wilds.Rock.x, Wilds.RockTop - 4f, Wilds.Rock.y);
            void K(float t, Vector3 p, Vector3 look, float fov) => keys.Add(new Key { t = t, pos = p, look = look, fov = fov });
            float w = WorldLayout.WaterLevel;
            Vector3 surf = exitPos + exitDir * 18f;
            K(CordEnd, exitPos, exitPos + exitDir * 12f + Vector3.up * 1.5f, 74f);
            K(2.35f, exitPos + exitDir * 9f + Vector3.up * 0.5f, exitPos + exitDir * 24f + Vector3.up * 4f, 68f);
            K(Surface, new Vector3(surf.x, w - 0.35f, surf.z), new Vector3(surf.x - 6f, w + 9f, surf.z + 22f), 62f);
            K(3.55f, new Vector3(surf.x - 3f, w + 4.5f, surf.z + 2f), temple, 55f);
            K(4.35f, new Vector3(surf.x - 16f, 28f, surf.z - 14f), temple, 48f);
            // Down the river, fast and low, looking ahead.
            float[] xs = { 1480f, 1300f, 1100f, 900f, 720f, 560f };
            for (int i = 0; i < xs.Length; i++)
            {
                float u = i / (float)(xs.Length - 1);
                float t = Mathf.Lerp(RiverFrom, RiverTo, u);
                float y = Mathf.Lerp(34f, 26f, u);
                // Later on the nose dips toward the water, so the great wall at the river's mouth stays out of frame.
                K(t, River(xs[i], y), River(xs[i] - Mathf.Lerp(200f, 150f, u), Mathf.Lerp(4f, -34f, u * u)), Mathf.Lerp(66f, 60f, u));
            }
            // Settle beside the player, with Ruth in the frame.
            Vector3 toRuth = ruthAt - player; toRuth.y = 0f;
            if (toRuth.sqrMagnitude < 0.01f) toRuth = me.transform.forward;
            toRuth.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, toRuth);
            // Hold on the side that looks east, so the great wall at the river's mouth stays behind the camera.
            if (Vector3.Dot(-right, Vector3.right) < 0f) right = -right;
            Vector3 mid = Vector3.Lerp(player, ruthAt, 0.35f) + Vector3.up * 1.15f;
            Vector3 hold = player + right * 4.6f - toRuth * 1.6f + Vector3.up * 1.9f;
            holdPos = hold;
            K(9.0f, player + new Vector3(24f, 21f, -4f) + right * 5f, player + Vector3.up, 52f);
            K(Hold, hold + right * 0.6f + Vector3.up * 0.8f, mid, 44f);
            K(Done, hold, mid, 42f);
            K(GlideTo, hold - right * 0.4f, mid, 42f);
        }

        Key Sample(float t)
        {
            int n = keys.Count;
            if (t <= keys[0].t) return keys[0];
            if (t >= keys[n - 1].t) return keys[n - 1];
            int i = 0;
            while (i < n - 2 && t > keys[i + 1].t) i++;
            Key a = keys[Mathf.Max(0, i - 1)], b = keys[i], c = keys[i + 1], d = keys[Mathf.Min(n - 1, i + 2)];
            float u = (t - b.t) / (c.t - b.t);
            return new Key
            {
                t = t,
                pos = CatmullRom(a.pos, b.pos, c.pos, d.pos, u),
                look = CatmullRom(a.look, b.look, c.look, d.look, u),
                fov = Mathf.Lerp(b.fov, c.fov, Mathf.SmoothStep(0f, 1f, u)),
            };
        }

        static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        static float Ease(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        // ------------------------------------------------------------------ the camera (PlayerMotor.Director)

        void Direct(Transform c)
        {
            float t = T;
            playPos = c.position;
            playPose = c.rotation;
            Vector3 pos; Quaternion rot; float fov;
            if (t < CordEnd)
            {
                // Down the cord, faster and faster, with a slow roll.
                float u = t / CordEnd;
                float d = Mathf.Lerp(2f, cordLen - 0.2f, u * u * (1.6f - 0.6f * u));
                pos = OnCord(d, out Vector3 fwd);
                OnCord(Mathf.Min(cordLen, d + 4f), out Vector3 ahead);
                rot = Quaternion.LookRotation(Vector3.Slerp(fwd, ahead, 0.5f), Vector3.up) * Quaternion.Euler(0, 0, t * 70f);
                fov = Mathf.Lerp(70f, 92f, u * u);
            }
            else
            {
                Key k = Sample(t);
                pos = k.pos; fov = k.fov;
                Vector3 look = k.look - k.pos;
                rot = Quaternion.LookRotation(look.sqrMagnitude > 0.001f ? look : Vector3.forward, Vector3.up);
                // A little bank into the turns on the river.
                if (t > RiverFrom - 0.4f && t < RiverTo)
                {
                    Key k2 = Sample(t + 0.25f);
                    float turn = Vector3.SignedAngle(look.normalized, (k2.look - k2.pos).normalized, Vector3.up);
                    rot *= Quaternion.Euler(0, 0, Mathf.Clamp(-turn * 2.2f, -9f, 9f));
                }
                // Handheld drift while it waits for the body.
                if (t > Hold - 0.3f)
                    rot *= Quaternion.Euler((Mathf.PerlinNoise(t * 0.7f, 0.2f) - 0.5f) * 1.2f, (Mathf.PerlinNoise(0.4f, t * 0.7f) - 0.5f) * 1.2f, 0);
                // Into the play camera.
                float g = Ease(Done, GlideTo, t);
                if (g > 0f)
                {
                    pos = Vector3.Lerp(pos, playPos, g);
                    rot = Quaternion.Slerp(rot, playPose, g);
                    fov = Mathf.Lerp(fov, baseFov, g);
                }
            }
            c.position = pos;
            c.rotation = rot;
            cam.fieldOfView = fov;
        }

        // ------------------------------------------------------------------ frame

        private void Update()
        {
            float t = T;
            if (!finished)
            {
                Keyboard kb = Keyboard.current;
                if (!recording && kb != null && (kb.escapeKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                {
                    skipped = true;
                    Debug.Log("[WaterRoad] arrival flight skipped at " + t.ToString("0.0") + " s");
                    Finish();
                    return;
                }
                if (cord != null && t > CordEnd + 0.4f) { Destroy(cord); cord = null; }
                Body(t);
                Voxels(t);
                Grade(t);
                Sounds(t);
                // Each routing line, whole, once it has had time to type in, for the story record (Dev/StoryRecord.cs).
                while (told < lines.Count && t >= lines[told].t + 0.9f) { Line l = lines[told++]; StoryFeed.Say(l.live != null ? l.live(t) : l.text); }
                if (t >= GlideTo) Finish();
            }
            else if (t > End + 0.8f || skipped)
            {
                if (recording) IntroRecorder.Stop();
                Destroy(gameObject);
            }
        }

        void Finish()
        {
            if (finished) return;
            finished = true;
            PlayerMotor.Director = null;
            if (cam != null) cam.fieldOfView = baseFov;
            RestoreBody();
            HideBody(false);
            Hud.Hidden = hudWasHidden;
            foreach (AudioSource a in new[] { rush, under, wind }) if (a != null) a.Stop();
            if (swell != null && skipped) swell.Stop();
            if (volume != null) volume.weight = 0f;
            Debug.Log("[WaterRoad] arrival flight done" + (skipped ? " (skipped)" : ""));
            onDone?.Invoke(skipped);
        }

        private void OnDestroy()
        {
            if (current == this) current = null;
            if (!finished) { PlayerMotor.Director = null; RestoreBody(); HideBody(false); Hud.Hidden = hudWasHidden; }
            if (cord != null) Destroy(cord);
            if (stage != null) Destroy(stage);
            if (volume != null) Destroy(volume.profile);
            foreach (Material m in bodyMats) if (m != null) Destroy(m);
            if (cordMat != null) Destroy(cordMat);
            if (voxMat != null) Destroy(voxMat);
        }

        // ------------------------------------------------------------------ the body

        void HideBody(bool hide)
        {
            if (me == null) return;
            foreach (Renderer r in me.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r.GetComponent<TextMesh>() != null) continue;
                if (hide) { if (r.enabled) { r.enabled = false; hidden.Add(r); } }
            }
            if (!hide) { foreach (Renderer r in hidden) if (r != null) r.enabled = true; hidden.Clear(); }
        }
        readonly List<Renderer> hidden = new List<Renderer>();

        void Body(float t)
        {
            if (me == null) return;
            if (t < LatFrom) return;
            if (!bodySwapped)
            {
                bodySwapped = true;
                HideBody(false);
                Shader sh = Resources.Load<Shader>("Intro/IntroSubject");
                var list = new List<Renderer>();
                foreach (Renderer r in me.GetComponentsInChildren<Renderer>(true))
                    if (r is SkinnedMeshRenderer || r is MeshRenderer) if (r.GetComponent<TextMesh>() == null) list.Add(r);
                bodyRenderers = list.ToArray();
                bodyOriginals = new Material[bodyRenderers.Length][];
                for (int i = 0; i < bodyRenderers.Length; i++)
                {
                    Renderer r = bodyRenderers[i];
                    bodyOriginals[i] = r.sharedMaterials;
                    var dst = new Material[r.sharedMaterials.Length];
                    for (int j = 0; j < dst.Length; j++)
                    {
                        Material src = r.sharedMaterials[j];
                        var m = new Material(sh);
                        if (src != null)
                        {
                            Texture tex = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : src.mainTexture;
                            if (tex != null) m.SetTexture("_BaseMap", tex);
                            if (src.HasProperty("_BaseColor")) m.SetColor("_BaseColor", src.GetColor("_BaseColor"));
                        }
                        m.SetFloat("_Base", player.y);
                        bodyMats.Add(m);
                        dst[j] = m;
                    }
                    r.sharedMaterials = dst;
                }
            }
            if (bodyRestored) return;
            float top = 2.1f;
            foreach (Material m in bodyMats)
            {
                m.SetFloat("_Holo", Ease(LatFrom, LatTo, t) * top);
                m.SetFloat("_Solid", Ease(SkinFrom, SkinTo, t) * top);
                m.SetFloat("_Glitch", t > 10.05f && t < 10.2f ? 0.6f : 0f);
            }
            if (t >= Done) RestoreBody();
        }

        void RestoreBody()
        {
            if (bodyRestored || bodyRenderers == null) { bodyRestored = true; return; }
            bodyRestored = true;
            for (int i = 0; i < bodyRenderers.Length; i++) if (bodyRenderers[i] != null) bodyRenderers[i].sharedMaterials = bodyOriginals[i];
            if (flash != null) flash.intensity = 6f;
        }

        void BuildVoxels()
        {
            stage = new GameObject("Arrival Voxels");
            voxMat = new Material(Resources.Load<Shader>("Intro/IntroSubject"));
            voxMat.SetColor("_BaseColor", new Color(0.6f, 2.2f, 2.6f));
            voxMat.SetFloat("_Solid", 10000f);
            voxMat.SetFloat("_Holo", 10000f);
            var rng = new System.Random(1219);
            for (int i = 0; i < 70; i++)
            {
                var v = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(v.GetComponent<Collider>());
                v.transform.SetParent(stage.transform, false);
                v.GetComponent<Renderer>().sharedMaterial = voxMat;
                v.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                Vector3 from;
                do
                {
                    float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = 2.5f + (float)rng.NextDouble() * 5f;
                    from = player + new Vector3(Mathf.Cos(a) * r, 0.4f + (float)rng.NextDouble() * 4f, Mathf.Sin(a) * r);
                } while (Vector3.Distance(from, holdPos) < 3.2f);
                voxFrom.Add(from);
                voxTo.Add(player + new Vector3(((float)rng.NextDouble() - 0.5f) * 0.45f, 0.1f + (float)rng.NextDouble() * 1.7f, ((float)rng.NextDouble() - 0.5f) * 0.3f));
                v.transform.localScale = Vector3.one * (0.05f + (float)rng.NextDouble() * 0.07f);
                v.SetActive(false);
                voxels.Add(v.transform);
            }
            var lg = new GameObject("Arrival Flash");
            lg.transform.SetParent(stage.transform, false);
            lg.transform.position = player + Vector3.up * 1.2f;
            flash = lg.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.color = Cyan;
            flash.range = 7f;
            flash.intensity = 0f;
            flash.shadows = LightShadows.None;
        }

        void Voxels(float t)
        {
            for (int i = 0; i < voxels.Count; i++)
            {
                float own = VoxFrom + (i % 14) * 0.05f;
                float u = Mathf.InverseLerp(own, own + 0.75f, t);
                bool on = u > 0f && u < 1f;
                if (voxels[i].gameObject.activeSelf != on) voxels[i].gameObject.SetActive(on);
                if (!on) continue;
                float e = u * u * (3f - 2f * u);
                Vector3 p = Vector3.Lerp(voxFrom[i], voxTo[i], e);
                p += Vector3.up * Mathf.Sin(u * Mathf.PI) * 0.6f;
                voxels[i].position = p;
                voxels[i].rotation = Quaternion.Euler(t * 300f + i * 37f, t * 220f + i * 11f, 0);
            }
            if (flash != null)
            {
                float build = t > LatFrom && t < Done ? 1.2f + Mathf.PingPong(t * 9f, 0.8f) : 0f;
                flash.intensity = Mathf.Max(build, Mathf.MoveTowards(flash.intensity, 0f, Time.unscaledDeltaTime * 10f));
            }
        }

        // ------------------------------------------------------------------ grade

        void BuildVolume()
        {
            volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 80f;
            volume.weight = 1f;
            volume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
            vignette = volume.profile.Add<Vignette>(true);
            vignette.intensity.Override(0.4f);
            vignette.smoothness.Override(0.45f);
            chroma = volume.profile.Add<ChromaticAberration>(true);
            chroma.intensity.Override(0.6f);
            lens = volume.profile.Add<LensDistortion>(true);
            lens.intensity.Override(-0.35f);
        }

        void Grade(float t)
        {
            if (volume == null) return;
            float inCord = 1f - Ease(CordEnd - 0.1f, CordEnd + 0.5f, t);
            float fast = Ease(RiverFrom - 0.3f, RiverFrom + 0.4f, t) * (1f - Ease(RiverTo - 0.4f, RiverTo + 0.4f, t));
            chroma.intensity.Override(Mathf.Max(inCord * 0.9f, fast * 0.45f, 0.12f));
            lens.intensity.Override(-0.45f * inCord - 0.18f * fast);
            vignette.intensity.Override(Mathf.Lerp(0.36f, 0.42f, inCord));
            volume.weight = 1f - Ease(Done, GlideTo, t);
        }

        // ------------------------------------------------------------------ overlay

        void Script()
        {
            string name = me != null && !string.IsNullOrEmpty(me.CharacterName.Value) ? me.CharacterName.Value.ToUpperInvariant() : "SUBJECT";
            string code = TerminalIntro.SubjectCode(name).Substring(0, 8);
            Add(0.15f, "ROUTING SUBJECT " + name + "  [" + code + "]");
            Add(0.8f, "CHANNEL: RIVER  /  SECTOR 3");
            Add(1.75f, "", t => $"DEPTH  {Mathf.Max(0f, WorldLayout.WaterLevel - (cam != null ? cam.transform.position.y : 0f)):0.0} M");
            Add(3.6f, "WAYPOINT 7 OF 9");
            Add(RiverFrom, "", t => $"DOWNSTREAM  {Mathf.Max(0f, (cam != null ? cam.transform.position.x : 0f) - player.x):0000} M TO DELIVERY");
            Add(8.8f, "DELIVERY POINT: THE WAKING STONE");
            Add(LatFrom - 0.1f, "", t => t < Done ? $"DOWNLOADING SUBJECT... {Mathf.RoundToInt(Ease(LatFrom, SkinTo, t) * 100f)}%" : "DELIVERED.");
        }

        void Add(float t, string text, Func<float, string> live = null) => lines.Add(new Line { t = t, text = text, live = live, c = Cyan });

        private void OnGUI()
        {
            if (finished && T > GlideTo + 0.6f) return;
            GUI.depth = -900;
            float SW = Screen.width, SH = Screen.height, s = SH / 1080f, t = T;
            // Letterbox: in over 0.4 s, out during the glide.
            float bars = Ease(0f, 0.4f, t + 0.4f) * (1f - Ease(Done, GlideTo, t));
            float bh = SH * 0.1f * bars;
            Fill(new Rect(0, 0, SW, bh), Color.black);
            Fill(new Rect(0, SH - bh, SW, bh), Color.black);
            // The first frames come out of the terminal's black.
            if (t < 0.25f) Fill(new Rect(0, 0, SW, SH), new Color(0, 0, 0, 1f - t / 0.25f));
            // Under the river: a murky teal wash, light from the surface, bubbles; drops on the lens after.
            if (t > CordEnd - 0.05f && t < Surface + 0.2f) Underwater(t, SW, SH, s);
            if (t > Surface && t < Surface + 1.1f) Drops(t - Surface, SW, SH, s);
            // The burst at the cord's mouth.
            float burst = t > CordEnd - 0.12f ? Mathf.Clamp01(1f - (t - CordEnd) / 0.5f) : 0f;
            if (burst > 0f) Fill(new Rect(0, 0, SW, SH), new Color(0.92f, 1f, 1f, burst * 0.95f));

            // Routing lines, lower left in the bar, typing in; the last three shown.
            float alpha = 1f - Ease(Done + 0.2f, GlideTo, t);
            if (alpha <= 0f) return;
            int size = Mathf.RoundToInt(24 * s);
            var st = new GUIStyle { font = font, fontSize = Mathf.Max(8, size), wordWrap = false };
            var shown = new List<string>();
            foreach (Line l in lines)
            {
                if (t < l.t) break;
                string full = l.live != null ? l.live(t) : l.text;
                int n = Mathf.Min(full.Length, Mathf.FloorToInt((t - l.t) * 60f));
                if (l.live != null) n = full.Length;
                shown.Add(full.Substring(0, n));
            }
            int first = Mathf.Max(0, shown.Count - 2);
            float y = SH - Mathf.Max(bh, SH * 0.1f) + 12 * s;
            for (int i = first; i < shown.Count; i++)
            {
                Color c = Cyan; c.a = alpha * (i == shown.Count - 1 ? 1f : 0.45f);
                Glow(new Rect(SW * 0.04f, y, SW, size * 1.5f), shown[i], st, c);
                y += size * 1.4f;
            }
            // A blinking REC-style marker in the top bar.
            if (Mathf.Repeat(t, 1f) < 0.6f) Fill(new Rect(SW * 0.04f, Mathf.Max(bh, SH * 0.1f) * 0.5f - 6 * s, 12 * s, 12 * s), new Color(Cyan.r, Cyan.g, Cyan.b, alpha * 0.8f));
            var top = new GUIStyle(st) { fontSize = Mathf.RoundToInt(18 * s) };
            Vector3 p = cam != null ? cam.transform.position : Vector3.zero;
            Glow(new Rect(SW * 0.04f + 24 * s, Mathf.Max(bh, SH * 0.1f) * 0.5f - 13 * s, SW, 30 * s), $"ARCHITECT LINK   X {p.x:0000.0}   Y {p.y:000.0}   Z {p.z:000.0}", top, new Color(Cyan.r, Cyan.g, Cyan.b, alpha * 0.6f));
        }

        Texture2D washTex, dotTex, rayTex;

        void Underwater(float t, float SW, float SH, float s)
        {
            if (washTex == null) MakeWaterTextures();
            float a = 1f - Mathf.Clamp01((t - Surface) / 0.2f);
            GUI.color = new Color(1, 1, 1, a);
            GUI.DrawTexture(new Rect(0, 0, SW, SH), washTex);
            // Shafts from the surface, swaying.
            GUI.color = new Color(0.8f, 1f, 0.95f, a * 0.22f);
            float sway = Mathf.Sin(t * 1.7f) * SW * 0.03f;
            GUI.DrawTexture(new Rect(-SW * 0.1f + sway, -SH * 0.1f, SW * 1.2f, SH * 0.9f), rayTex);
            // Bubbles rising past the lens.
            var rng = new System.Random(77);
            for (int i = 0; i < 46; i++)
            {
                float x = (float)rng.NextDouble(), sp = 0.25f + (float)rng.NextDouble() * 0.6f, ph = (float)rng.NextDouble();
                float y = 1.1f - Mathf.Repeat(ph + (t - CordEnd) * sp, 1.2f);
                float size = (5f + (float)rng.NextDouble() * 20f) * s;
                float wob = Mathf.Sin((t + ph * 9f) * 6f) * 6f * s;
                GUI.color = new Color(0.85f, 1f, 1f, a * (0.25f + (float)rng.NextDouble() * 0.35f));
                GUI.DrawTexture(new Rect(x * SW + wob, y * SH, size, size), dotTex);
            }
            GUI.color = Color.white;
        }

        void Drops(float u, float SW, float SH, float s)
        {
            if (dotTex == null) MakeWaterTextures();
            var rng = new System.Random(5);
            for (int i = 0; i < 14; i++)
            {
                float x = (float)rng.NextDouble(), y0 = (float)rng.NextDouble() * 0.7f, sp = 0.05f + (float)rng.NextDouble() * 0.25f;
                float size = (40f + (float)rng.NextDouble() * 90f) * s;
                GUI.color = new Color(0.9f, 1f, 1f, 0.22f * (1f - u / 1.1f));
                GUI.DrawTexture(new Rect(x * SW, (y0 + u * sp) * SH, size, size * 1.15f), dotTex);
            }
            GUI.color = Color.white;
        }

        void MakeWaterTextures()
        {
            washTex = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++)
            {
                float u = y / 63f;   // 0 bottom, 1 top
                washTex.SetPixel(0, y, Color.Lerp(new Color(0.02f, 0.1f, 0.11f, 0.9f), new Color(0.3f, 0.62f, 0.58f, 0.6f), u * u));
            }
            washTex.Apply();
            const int n = 64;
            dotTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n - 0.5f, dy = (y + 0.5f) / n - 0.5f, d = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
                    float ring = Mathf.Clamp01(1f - Mathf.Abs(d - 0.82f) * 7f) + Mathf.Clamp01(1f - d) * 0.25f;
                    float hi = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(dx, dy), new Vector2(-0.15f, 0.15f)) * 9f);
                    dotTex.SetPixel(x, y, new Color(1, 1, 1, d > 1f ? 0f : Mathf.Clamp01(ring + hi)));
                }
            dotTex.Apply();
            const int w = 256, h = 128;
            rayTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float fx = x / (float)w, fy = y / (float)h;
                    float k = fx + (1f - fy) * 0.35f;
                    float rays = Mathf.Pow(Mathf.Abs(Mathf.Sin(k * 23f) * Mathf.Sin(k * 9.7f + 1.3f)), 3f);
                    rayTex.SetPixel(x, y, new Color(1, 1, 1, rays * fy * fy));
                }
            rayTex.Apply();
        }

        static void Fill(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        static void Glow(Rect r, string text, GUIStyle st, Color c)
        {
            if (string.IsNullOrEmpty(text)) return;
            st.normal.textColor = new Color(c.r, c.g, c.b, c.a * 0.18f);
            float d = Mathf.Max(1f, st.fontSize / 14f);
            GUI.Label(new Rect(r.x - d, r.y, r.width, r.height), text, st);
            GUI.Label(new Rect(r.x + d, r.y, r.width, r.height), text, st);
            GUI.Label(new Rect(r.x, r.y - d, r.width, r.height), text, st);
            GUI.Label(new Rect(r.x, r.y + d, r.width, r.height), text, st);
            st.normal.textColor = c;
            GUI.Label(r, text, st);
        }

        // ------------------------------------------------------------------ sound

        void Sounds(float t)
        {
            // The cord: a rising rush and packets zipping past.
            if (t < CordEnd) { if (!rush.isPlaying) rush.Play(); rush.volume = 0.5f; rush.pitch = Mathf.Lerp(0.6f, 1.9f, t / CordEnd); }
            else rush.volume = Mathf.MoveTowards(rush.volume, 0f, Time.unscaledDeltaTime * 4f);
            if (t < CordEnd && t >= nextZip) { Play(cZip, 0.25f, UnityEngine.Random.Range(0.8f, 1.8f) * (1f + t)); nextZip = t + Mathf.Lerp(0.16f, 0.05f, t / CordEnd); }
            Once(ref sBurst, CordEnd - 0.05f, t, () => { Play(cBurst, 0.85f); Play(cWhoosh, 0.6f, 0.8f); });
            // Under the river: a muffled bed and bubbles.
            bool below = t > CordEnd && t < Surface;
            if (below && !under.isPlaying) under.Play();
            under.volume = below ? 0.5f : Mathf.MoveTowards(under.volume, 0f, Time.unscaledDeltaTime * 3f);
            if (below && t >= nextBloop) { Play(cBloop, 0.35f, UnityEngine.Random.Range(0.8f, 1.6f)); nextBloop = t + UnityEngine.Random.Range(0.08f, 0.22f); }
            Once(ref sSplash, Surface - 0.05f, t, () => Play(cSplash, 0.8f));
            // The flight: wind by speed, and the swell under it all from the surface to the stone.
            if (t > Surface && t < GlideTo)
            {
                if (!wind.isPlaying) wind.Play();
                float sp = (Sample(t + 0.05f).pos - Sample(t).pos).magnitude / 0.05f;
                wind.volume = Mathf.Lerp(wind.volume, Mathf.Clamp01(sp / 320f) * 0.55f + 0.05f, Time.unscaledDeltaTime * 4f);
                wind.pitch = 0.8f + Mathf.Clamp01(sp / 320f) * 0.5f;
            }
            if (t > Surface && !swell.isPlaying) swell.Play();
            if (swell.isPlaying) swell.volume = 0.22f * Ease(Surface, RiverFrom, t) * (1f - Ease(Done, End, t));
            Once(ref sWhoosh, RiverFrom - 0.2f, t, () => Play(cWhoosh, 0.7f, 1.1f));
            Once(ref sWhoosh2, RiverTo - 0.1f, t, () => Play(cWhoosh, 0.5f, 0.7f));
            // The download: rising beeps and a sizzle, then the lock-in chime.
            Once(ref sSizzle, LatFrom, t, () => Play(cSizzle, 0.45f));
            if (t > LatFrom && t < Done && t >= nextBeep) { Play(cBeep, 0.2f, Mathf.Lerp(0.8f, 2.2f, Ease(LatFrom, Done, t))); nextBeep = t + 0.07f; }
            Once(ref sChime, Done, t, () => Play(cChime, 0.7f));
        }

        static void Once(ref bool done, float at, float t, Action a)
        {
            if (done || t < at) return;
            done = true;
            a();
        }

        void Play(AudioClip c, float vol, float pitch = 1f)
        {
            AudioSource free = null;
            foreach (AudioSource a in pool) if (!a.isPlaying) { free = a; break; }
            if (free == null) free = pool[0];
            free.clip = c; free.volume = vol; free.pitch = pitch;
            free.Play();
        }

        AudioSource Source(bool loop)
        {
            var a = gameObject.AddComponent<AudioSource>();
            a.spatialBlend = 0f; a.loop = loop; a.playOnAwake = false; a.ignoreListenerPause = true;
            return a;
        }

        void MakeSounds()
        {
            for (int i = 0; i < 10; i++) pool.Add(Source(false));
            rush = Source(true); rush.clip = Clips.Rush();
            under = Source(true); under.clip = Clips.Under();
            wind = Source(true); wind.clip = Clips.Wind(); wind.volume = 0f;
            swell = Source(true); swell.clip = TerminalIntro.Synth.Drone(); swell.pitch = 0.5f;
            cZip = Clips.Zip(); cBurst = TerminalIntro.Synth.Crash(); cSplash = Clips.Splash(); cBloop = Clips.Bloop();
            cBeep = TerminalIntro.Synth.Beep(); cChime = Clips.Chime(); cSizzle = TerminalIntro.Synth.Glitch(); cWhoosh = Clips.Whoosh();
        }

        /// <summary>The flight's own sounds, made with the terminal's synth helpers.</summary>
        static class Clips
        {
            const int Rate = TerminalIntro.Synth.Rate;
            static float N() => TerminalIntro.Synth.N();

            public static AudioClip Rush()
            {
                float[] d = TerminalIntro.Synth.Buf(3.2f);
                float a = 0f, b = 0f;
                for (int i = 0; i < d.Length; i++)
                {
                    float t = (float)i / Rate;
                    a += (N() - a) * 0.25f; b += (a - b) * 0.25f;
                    d[i] = (a - b) * 3f + Mathf.Sin(t * 55f * 6.2832f) * 0.35f;
                }
                return TerminalIntro.Synth.Loop("rush", d, 0.2f);
            }

            public static AudioClip Under()
            {
                float[] d = TerminalIntro.Synth.Buf(3.2f);
                float a = 0f;
                for (int i = 0; i < d.Length; i++)
                {
                    float t = (float)i / Rate;
                    a += (N() - a) * 0.02f;
                    d[i] = a * 4f + Mathf.Sin(t * 41f * 6.2832f) * 0.25f;
                }
                return TerminalIntro.Synth.Loop("under", d, 0.3f);
            }

            public static AudioClip Wind()
            {
                float[] d = TerminalIntro.Synth.Buf(4.2f);
                float a = 0f, b = 0f;
                for (int i = 0; i < d.Length; i++)
                {
                    float t = (float)i / Rate;
                    float k = 0.06f + 0.05f * Mathf.Sin(t * 1.7f) * Mathf.Sin(t * 0.9f + 1f);
                    a += (N() - a) * Mathf.Max(0.02f, k); b += (a - b) * 0.08f;
                    d[i] = (a - b * 0.6f) * (0.7f + 0.3f * Mathf.Sin(t * 2.3f));
                }
                return TerminalIntro.Synth.Loop("wind", d, 0.4f);
            }

            public static AudioClip Zip()
            {
                float[] d = TerminalIntro.Synth.Buf(0.12f);
                for (int i = 0; i < d.Length; i++)
                {
                    float t = (float)i / Rate;
                    d[i] = Mathf.Sin(t * Mathf.Lerp(2400f, 900f, t / 0.12f) * 6.2832f) * Mathf.Exp(-t * 30f);
                }
                return TerminalIntro.Synth.Make("zip", d);
            }

            public static AudioClip Whoosh()
            {
                float[] d = TerminalIntro.Synth.Buf(1.1f);
                float a = 0f;
                for (int i = 0; i < d.Length; i++)
                {
                    float t = (float)i / Rate;
                    float env = Mathf.Sin(Mathf.Clamp01(t / 1.1f) * Mathf.PI);
                    a += (N() - a) * Mathf.Lerp(0.05f, 0.4f, env);
                    d[i] = a * env * env;
                }
                return TerminalIntro.Synth.Make("whoosh", d);
            }

            public static AudioClip Splash()
            {
                float[] d = TerminalIntro.Synth.Buf(0.9f);
                float lp = 0f;
                for (int i = 0; i < d.Length; i++)
                {
                    float t = (float)i / Rate;
                    float n = N(); lp += (n - lp) * 0.3f;
                    d[i] = (n - lp) * Mathf.Exp(-t * 5f) * Mathf.Clamp01(t / 0.01f) + lp * Mathf.Exp(-t * 9f) * 0.8f;
                }
                return TerminalIntro.Synth.Make("splash", d);
            }

            public static AudioClip Bloop()
            {
                float[] d = TerminalIntro.Synth.Buf(0.09f);
                for (int i = 0; i < d.Length; i++)
                {
                    float t = (float)i / Rate;
                    d[i] = Mathf.Sin(t * Mathf.Lerp(380f, 1300f, t / 0.09f) * 6.2832f) * Mathf.Sin(t / 0.09f * Mathf.PI);
                }
                return TerminalIntro.Synth.Make("bloop", d);
            }

            public static AudioClip Chime()
            {
                float[] d = TerminalIntro.Synth.Buf(2.2f);
                float[] f = { 523.25f, 659.25f, 783.99f, 1046.5f };
                for (int i = 0; i < d.Length; i++)
                {
                    float t = (float)i / Rate, s = 0f;
                    for (int k = 0; k < f.Length; k++) { float tk = t - k * 0.06f; if (tk > 0f) s += Mathf.Sin(tk * f[k] * 6.2832f) * Mathf.Exp(-tk * 2.2f); }
                    d[i] = s;
                }
                return TerminalIntro.Synth.Make("chime", d);
            }
        }
    }
}
