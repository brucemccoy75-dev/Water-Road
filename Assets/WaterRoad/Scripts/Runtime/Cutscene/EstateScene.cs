using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using WaterRoad.World;

namespace WaterRoad.Cutscenes
{
    /// <summary>
    /// "The estate arrives" (the tombstone with the static; storyboard Tools/storyboard/scenes/estate, approved by Bruce
    /// 2026-12-23): eight shots, 30 s. You touch the stone, the house comes apart, and you see the bank as it was before
    /// the estate was put there: then the lines, the fence and the maze, the house, the lamps, and last of all your grave.
    ///
    /// It is the real estate, taken off and put back on this client only. The Stylized shader leaves out everything past a
    /// moving plane and draws a cyan lattice just ahead of it (_WRArrive); what a shot must not have at all is switched off.
    /// The stage is the estate's plan turned over: x as on the plan, y the other way, so the river lies south.
    /// </summary>
    public sealed class EstateScene : CutsceneStage
    {
        public const string Id = "estate";

        /// <summary>The static stone and your own headstone, on the stage (WorldBuilder.Reborn BuildGraveyard).</summary>
        public static readonly Vector2 Stone = new Vector2(52f, -24f), Own = new Vector2(76f, -34.1f);
        static readonly Vector2 You = Stone + new Vector2(.28f, -.8f), Waiting = new Vector2(97f, -128f);

        const float Dusk = .585f, Above = .51f, Before = .13f;        // the sky's phase (sunset is DayNight.DayFrac, .62): low sun, late afternoon, morning
        static readonly Color Cyan = new Color(.37f, .95f, 1f);
        static readonly int ArriveId = Shader.PropertyToID("_WRArrive"), ParmId = Shader.PropertyToID("_WRArriveParm"), BoxId = Shader.PropertyToID("_WRArriveBox"),
            MarkId = Shader.PropertyToID("_Arrive"), GlowId = Shader.PropertyToID("_EmissionColor");

        enum Part { House, Lines, Yard, Graves, Own }

        Transform estate;
        readonly List<(Renderer r, Part part)> pieces = new List<(Renderer, Part)>();
        readonly List<(Light l, float intensity)> lamps = new List<(Light, float)>();
        readonly List<Material> marked = new List<Material>();
        readonly List<(Material m, Color glow)> windows = new List<(Material, Color)>();
        readonly HashSet<Renderer> hidden = new HashSet<Renderer>(), people = new HashSet<Renderer>();
        TextMesh ownName;
        string fullName;
        float ground;

        StandIn you;
        Transform stone, reaper, lawn, plan;
        readonly List<GameObject> planBits = new List<GameObject>();
        HoloBody stoneStatic;
        Material cyan;
        Transform[] cubes;
        Light glow;
        SceneSounds sounds;
        string shot;
        float nextPeople;

        public override float Exposure => .55f;

        // ------------------------------------------------------------------ where things are

        public override Vector3 Point(int frame, Vector3 p)
        {
            Vector3 w = Flat(p.x, p.y);
            w.y = Mathf.Max(Water.GroundY(w), WorldLayout.WaterLevel) + p.z;
            return w;
        }

        static Vector3 Flat(float x, float y) => new Vector3(EstateLayout.OriginX - x, 0f, EstateLayout.OriginZ - y);
        Vector3 Ground(Vector2 p) { Vector3 w = Flat(p.x, p.y); w.y = Water.GroundY(w); return w; }
        static float S(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        /// <summary>A number in 0..1 that is always the same for the same two.</summary>
        static float H(int i, int k) => Mathf.Repeat(Mathf.Sin(i * 127.1f + k * 311.7f) * 43758.5f, 1f);

        // ------------------------------------------------------------------ building

        public override bool Build()
        {
            GameObject root = GameObject.Find("Reborn Estate");
            PlayerCharacter me = PlayerCharacter.Local;
            ground = Ground(Stone).y;
            if (root == null || !PersonBody.Available || HoloBody.Shader == null || float.IsNegativeInfinity(ground)) return false;
            estate = root.transform;
            string name = string.IsNullOrEmpty(me.CharacterName.Value) ? "you" : me.CharacterName.Value;
            you = StandIn.Make(transform, "You", name, me.Look.Value, GearVisual.Items(me.Appearance.Value));
            StaticStone real = estate.GetComponentInChildren<StaticStone>(true);
            NamedStone own = estate.GetComponentInChildren<NamedStone>(true);
            if (you == null || real == null || own == null) return false;

            ownName = own.text;
            fullName = ownName != null ? ownName.text : "";
            Vector3 ownAt = Ground(Own);
            foreach (Renderer r in estate.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                Transform top = r.transform;
                while (top.parent != null && top.parent != estate) top = top.parent;
                if (r.GetComponentInParent<Undertaker>() != null) { people.Add(r); continue; }
                if (r.GetComponentInParent<StaticStone>() != null) continue;      // CopyStone stands in for it
                Vector3 off = r.transform.position - ownAt; off.y = 0f;
                Part part = top.name == "Reborn House" ? Part.House
                    : top.name == "Estate Fence" || top.name == "Estate Maze" || top.name == "Reborn Gate" ? Part.Lines
                    : top.name == "Estate Graveyard" ? off.magnitude < .6f ? Part.Own : Part.Graves : Part.Yard;
                pieces.Add((r, part));
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null || !m.HasProperty(MarkId) || marked.Contains(m)) continue;
                    marked.Add(m);
                    if (m.name.StartsWith("Estate Window") || m.name.StartsWith("Estate Clock")) windows.Add((m, m.GetColor(GlowId)));
                }
            }
            foreach (Light l in estate.GetComponentsInChildren<Light>()) if (l.enabled) lamps.Add((l, l.intensity));

            cyan = new Material(HoloBody.Shader);
            cyan.SetColor("_BaseColor", new Color(.6f, 2.2f, 2.6f));
            cyan.SetFloat("_Solid", 10000f);
            cyan.SetFloat("_Holo", 10000f);
            stone = CopyStone(real);
            reaper = MakeReaper();
            lawn = MakeLawn();
            plan = MakePlan();
            MakeCubes(320);
            glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(transform, false);
            glow.type = LightType.Point; glow.color = Cyan; glow.intensity = 0f; glow.shadows = LightShadows.None;
            sounds = new SceneSounds(transform);
            sounds.Warm("buzz", "wind", "download", "stonefall", "tick", "piano", "chisel");

            foreach (Material m in marked) m.SetFloat(MarkId, 1f);
            HidePeople();
            MonolithLightning.Still = true;
            return true;
        }

        /// <summary>The stone you touch stays when everything else goes, so it is a copy with materials of its own.</summary>
        Transform CopyStone(StaticStone real)
        {
            var t = new GameObject("The stone").transform;
            t.SetParent(transform, false);
            foreach (MeshRenderer r in real.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null) continue;
                var go = new GameObject(r.name);
                go.transform.SetParent(t, false);
                go.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                go.transform.localScale = r.transform.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var copies = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < copies.Length; i++) { copies[i] = new Material(r.sharedMaterials[i]); if (copies[i].HasProperty(MarkId)) copies[i].SetFloat(MarkId, 0f); own.Add(copies[i]); }
                go.AddComponent<MeshRenderer>().sharedMaterials = copies;
                people.Add(r);      // the real one is out of the picture throughout
            }
            stoneStatic = new HoloBody(t);
            return t;
        }
        readonly List<Object> own = new List<Object>();     // made here, destroyed at the end

        /// <summary>The undertaker, already there before there was anything to bury anyone in.</summary>
        Transform MakeReaper()
        {
            var t = new GameObject("Waiting").transform;
            t.SetParent(transform, false);
            Vector3 at = Ground(Waiting), to = Flat(101f, -98f) - at; to.y = 0f;
            t.SetPositionAndRotation(at, Quaternion.LookRotation(to));
            RebornWear.Make(t, "death", new Color32(0x0C, 0x0B, 0x0E, 255), "undertaker");
            Undertaker real = estate.GetComponentInChildren<Undertaker>(true);
            if (real != null && real.scythe != null)
            {
                GameObject sc = Instantiate(real.scythe, t);
                sc.transform.localPosition = new Vector3(.44f, 0f, .22f);
                sc.transform.localRotation = Quaternion.Euler(0f, 200f, 0f);
                foreach (Renderer r in sc.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] ms = r.sharedMaterials;
                    for (int i = 0; i < ms.Length; i++) { ms[i] = new Material(ms[i]); if (ms[i].HasProperty(MarkId)) ms[i].SetFloat(MarkId, 0f); own.Add(ms[i]); }
                    r.sharedMaterials = ms;
                    r.forceRenderingOff = false;
                }
            }
            return t;
        }

        /// <summary>Long grass over everything the estate has trodden bare, for the one shot of the bank before it came:
        /// the terrain's own clumps, in small patches because the grass shader bends and fades each by its own middle.</summary>
        Transform MakeLawn()
        {
            var t = new GameObject("Before").transform;
            t.SetParent(transform, false);
            Terrain land = Terrain.activeTerrain;
            if (land == null) return t;
            var kinds = new List<(Mesh mesh, Material mat)>();
            foreach (DetailPrototype d in land.terrainData.detailPrototypes)
            {
                if (d.prototype == null || !(d.prototype.name.Contains("GrassTall") || d.prototype.name.Contains("GrassLush"))) continue;
                var mf = d.prototype.GetComponentInChildren<MeshFilter>();
                var mr = d.prototype.GetComponentInChildren<MeshRenderer>();
                if (mf != null && mr != null && mf.sharedMesh != null && mf.sharedMesh.isReadable) kinds.Add((mf.sharedMesh, mr.sharedMaterial));
            }
            if (kinds.Count == 0) return t;
            const float Patch = 3f;
            int seed = 0;
            for (float x = 62f; x < 140f; x += Patch)
                for (float y = -200f; y < -100f; y += Patch)
                {
                    // What the lens sees, no more: a wedge from the camera toward the river.
                    Vector2 q = new Vector2(x - 103f, y + 95f);
                    if (Mathf.Abs(q.x + q.y * -.14f) > 5f + -q.y * .48f) continue;
                    int k = seed++;
                    var (mesh, mat) = kinds[H(k, 1) < .65f ? kinds.Count - 1 : 0];
                    Vector3 mid = Ground(new Vector2(x, y));
                    int clumps = q.y > -45f ? 14 : 8;
                    var parts = new CombineInstance[clumps];
                    for (int i = 0; i < clumps; i++)
                    {
                        Vector3 at = Ground(new Vector2(x + (H(k, i * 3 + 2) - .5f) * Patch * 1.3f, y + (H(k, i * 3 + 3) - .5f) * Patch * 1.3f));
                        parts[i].mesh = mesh;
                        parts[i].transform = Matrix4x4.TRS(at - mid, Quaternion.Euler(0f, H(k, i * 3 + 4) * 360f, 0f), Vector3.one * (1f + H(k, i + 90) * .7f));
                    }
                    var m = new Mesh { name = "Grass patch" };
                    m.CombineMeshes(parts, true, true);
                    own.Add(m);
                    var go = new GameObject("Patch");
                    go.transform.SetParent(t, false);
                    go.transform.position = mid;
                    go.AddComponent<MeshFilter>().sharedMesh = m;
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterial = mat;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
            t.gameObject.SetActive(false);
            return t;
        }

        /// <summary>The whole plan in lines of light on the grass, in the order the sweep will cross them.</summary>
        Transform MakePlan()
        {
            var t = new GameObject("The plan").transform;
            t.SetParent(transform, false);
            var segs = new List<(Vector2 a, Vector2 b)>();
            void Seg(float x0, float y0, float x1, float y1)
            {
                Vector2 a = new Vector2(x0, -y0), b = new Vector2(x1, -y1);
                int n = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / 12f));     // short, so they lie on the ground
                for (int i = 0; i < n; i++) segs.Add((Vector2.Lerp(a, b, i / (float)n), Vector2.Lerp(a, b, (i + 1f) / n)));
            }
            void Square(Vector4 r) { Seg(r.x, r.y, r.z, r.y); Seg(r.z, r.y, r.z, r.w); Seg(r.z, r.w, r.x, r.w); Seg(r.x, r.w, r.x, r.y); }
            void Ring(Vector2 c, float r) { for (int i = 0; i < 24; i++) { float a = i * Mathf.PI / 12f, b = a + Mathf.PI / 12f; Seg(c.x + r * Mathf.Cos(a), c.y + r * Mathf.Sin(a), c.x + r * Mathf.Cos(b), c.y + r * Mathf.Sin(b)); } }
            foreach (Vector4 h in EstateLayout.Hedges) Seg(h.x, h.y, h.z, h.w);
            foreach (Vector4 f in EstateLayout.Fences) Seg(f.x, f.y, f.z, f.w);
            foreach (Vector4 h in EstateLayout.House) Square(h);
            Square(EstateLayout.Graves); Square(EstateLayout.Glass); Square(EstateLayout.Orchard);
            Ring(EstateLayout.Tower, 9f); Ring(EstateLayout.Pond, EstateLayout.PondRadius);
            segs.Sort((p, q) => Along(p.a).CompareTo(Along(q.a)));
            foreach (var (a, b) in segs)
            {
                Vector3 p = Ground(a) + Vector3.up * .25f, q = Ground(b) + Vector3.up * .25f;
                GameObject c = Cube(t);
                c.transform.SetPositionAndRotation((p + q) / 2f, Quaternion.LookRotation(q - p));
                c.transform.localScale = new Vector3(.3f, .06f, (q - p).magnitude + .1f);
                c.SetActive(false);
                planBits.Add(c);
            }
            return t;
        }

        // The sweep crosses the plan from the river's gate corner toward the hill behind the maze.
        static readonly Vector2 Sweep = new Vector2(-.6f, .8f);
        static float Along(Vector2 p) => Vector2.Dot(p, Sweep);

        GameObject Cube(Transform parent)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(c.GetComponent<Collider>());
            c.transform.SetParent(parent, false);
            var r = c.GetComponent<Renderer>();
            r.sharedMaterial = cyan;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return c;
        }

        void MakeCubes(int n)
        {
            cubes = new Transform[n];
            for (int i = 0; i < n; i++) { cubes[i] = Cube(transform).transform; cubes[i].gameObject.SetActive(false); }
        }

        // ------------------------------------------------------------------ what is in the picture

        void Off(Renderer r) { if (r != null && (hidden.Contains(r) || !r.forceRenderingOff)) { r.forceRenderingOff = true; hidden.Add(r); } }

        void HidePeople()
        {
            Vector3 mid = Flat(95f, -100f);
            void Whole(Component c)
            {
                Vector3 d = c.transform.position - mid; d.y = 0f;
                if (d.sqrMagnitude < 190f * 190f) foreach (Renderer r in c.GetComponentsInChildren<Renderer>(true)) if (!(r is ParticleSystemRenderer)) people.Add(r);
            }
            foreach (Npc n in FindObjectsByType<Npc>(FindObjectsSortMode.None)) Whole(n);
            foreach (PlayerCharacter p in FindObjectsByType<PlayerCharacter>(FindObjectsSortMode.None)) Whole(p);
        }

        void Show(bool house, bool lines, bool yard, bool graves, bool ownStone)
        {
            foreach (var (r, part) in pieces)
            {
                if (r == null) continue;
                bool on = part == Part.House ? house : part == Part.Lines ? lines : part == Part.Yard ? yard : part == Part.Graves ? graves : ownStone;
                if (!on) Off(r);
                else if (hidden.Remove(r)) r.forceRenderingOff = false;
            }
        }

        void Lamps(float k)
        {
            foreach (var (l, i) in lamps) if (l != null) { l.enabled = k > 0f; l.intensity = i * k; }
            foreach (var (m, c) in windows) if (m != null) m.SetColor(GlowId, c * k);
        }

        /// <summary>Nothing past this plane (world space) is there yet.</summary>
        void Plane(Vector3 normal, float along, float lattice, float block, float s, Vector4? box = null)
        {
            Vector3 a = Flat(-20f, 20f), b = Flat(210f, -230f);
            Shader.SetGlobalVector(ArriveId, new Vector4(normal.x, normal.y, normal.z, along));
            Shader.SetGlobalVector(ParmId, new Vector4(1f, lattice, block, Mathf.Floor(s * 11f) * .37f));
            Shader.SetGlobalVector(BoxId, box ?? new Vector4(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z)));
        }

        static void Solid() => Shader.SetGlobalVector(ParmId, Vector4.zero);

        /// <summary>Loose blocks in the air: each lives a moment, then starts again somewhere else.</summary>
        void Swarm(int n, float s, float life, float size, System.Func<int, int, Vector3> from, System.Func<int, int, Vector3> drift)
        {
            for (int i = 0; i < cubes.Length; i++)
            {
                bool on = i < n;
                float t = s / life + H(i, 5);
                int k = Mathf.FloorToInt(t) * 7 + 11;
                float u = t - Mathf.Floor(t);
                on &= t >= 1f || s > .01f;
                if (cubes[i].gameObject.activeSelf != on) cubes[i].gameObject.SetActive(on);
                if (!on) continue;
                cubes[i].position = from(i, k) + drift(i, k) * u;
                cubes[i].rotation = Quaternion.Euler(0f, H(i, k + 1) * 90f, 0f);
                cubes[i].localScale = Vector3.one * (size * (.25f + H(i, k + 2)) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(u * .92f + .08f)));
            }
        }

        void NoCubes() { foreach (Transform c in cubes) if (c.gameObject.activeSelf) c.gameObject.SetActive(false); }

        public override void Strike()
        {
            Solid();
            foreach (Material m in marked) if (m != null) m.SetFloat(MarkId, 0f);
            foreach (var (m, c) in windows) if (m != null) m.SetColor(GlowId, c);
            foreach (var (l, i) in lamps) if (l != null) { l.enabled = true; l.intensity = i; }
            foreach (Renderer r in hidden) if (r != null) r.forceRenderingOff = false;
            hidden.Clear();
            if (ownName != null) ownName.text = fullName;
            stoneStatic?.Dispose();
            foreach (Object o in own) if (o != null) Destroy(o);
            if (cyan != null) Destroy(cyan);
            // The prefab itself fades out for another second: nothing of the set may stand in the yard meanwhile.
            foreach (Transform t in new[] { stone, reaper, lawn, plan, you?.Root }) if (t != null) t.gameObject.SetActive(false);
            if (cubes != null) foreach (Transform c in cubes) if (c != null) c.gameObject.SetActive(false);
            if (glow != null) glow.intensity = 0f;
            DayNight.ReleaseSky(3f);
            MonolithLightning.Still = false;
            RiverSound.Duck = 1f;
        }

        // ------------------------------------------------------------------ the shots

        public override void Tick(string id, float s, float length, float dt)
        {
            if (Time.unscaledTime > nextPeople) { nextPeople = Time.unscaledTime + .5f; HidePeople(); }
            // The undertaker is one of the people: only the copy that waits is seen. Bodies switch themselves on again, so every frame.
            foreach (Renderer r in people) Off(r);
            if (id != shot) { shot = id; Cut(id); }
            foreach (Renderer r in hidden) if (r != null) r.forceRenderingOff = true;
            switch (id)
            {
                case "d1": Touch(s, length); break;
                case "d2": ComesUndone(s, length); break;
                case "d3": sounds.Hold("wind", .10f); RiverSound.Duck = 1.6f; break;
                case "d4": TheLines(s, length); break;
                case "d5": TheHouse(s, length); break;
                case "d6": LampsForNobody(s); break;
                case "d7": TheLastThing(s, length); break;
                case "d8": OnlyAStone(s, length); break;
            }
        }

        void Cut(string id)
        {
            bool atStone = id == "d1" || id == "d2" || id == "d8";
            you.Show(atStone);
            stone.gameObject.SetActive(atStone || id == "d7");
            reaper.gameObject.SetActive(id == "d3");
            lawn.gameObject.SetActive(id == "d3");
            plan.gameObject.SetActive(id == "d4");
            bool built = id != "d3" && id != "d4";
            Show(house: built, lines: id != "d3", yard: built, graves: atStone || id == "d7", ownStone: atStone || id == "d7");
            DayNight.HoldSky(id == "d3" ? Before : id == "d4" ? Above : Dusk);
            Lamps(atStone || id == "d7" ? 1f : 0f);
            Solid();
            NoCubes();
            glow.intensity = 0f;
            if (stoneStatic.Swapped) stoneStatic.Restore();
            if (ownName != null) ownName.text = id == "d7" ? "" : fullName;
            sounds.Hold("buzz", 0f);
            sounds.Hold("wind", 0f);
        }

        /// <summary>Your hand flat on the top of the stone, head down to look at it.</summary>
        void Reaching(float reach, float look)
        {
            Vector3 at = Ground(You), to = Ground(Stone) - at;
            BodyPose p = BodyPose.Stand;
            p.lean = 12f * reach; p.look = look;
            you.Pose(p, at, to);
            you.Reach("r", Ground(Stone) + new Vector3(.02f, 1.62f, .1f), reach);
        }

        /// <summary>The static on the stone, and cubes of it running up your arm as far as `up` (0..1).</summary>
        void Static(float s, float up, int n)
        {
            bool on = Mathf.PerlinNoise(s * 9f, .3f) > .38f;
            if (on && !stoneStatic.Swapped) stoneStatic.Swap(); else if (!on && stoneStatic.Swapped) stoneStatic.Restore();
            if (on) stoneStatic.Set(ground - .1f, 100f, Mathf.PingPong(s * 5f, 1.7f), .6f);
            Vector3 hand = you.Hand("r"), shoulder = you.Bone("upperarm_r").position, top = you.Bone("Head").position;
            Swarm(n, s, .22f, .035f, (i, k) =>
            {
                if (i % 3 == 0) return Ground(Stone) + new Vector3((H(i, k) - .5f) * .8f, .2f + H(i, k + 3) * 1.4f, (H(i, k + 4) - .5f) * .3f);
                float u = H(i, k) * up;
                Vector3 p = u < .7f ? Vector3.Lerp(hand, shoulder, u / .7f) : Vector3.Lerp(shoulder, top, (u - .7f) / .3f);
                return p + new Vector3(H(i, k + 3) - .5f, H(i, k + 4) - .5f, H(i, k + 6) - .5f) * .16f;
            }, (i, k) => Vector3.up * .08f);
            glow.transform.position = hand + new Vector3(0f, .2f, .3f);
            glow.range = 5f;
            glow.intensity = (on ? 2.2f : .8f) + 1.5f * up;
        }

        /// <summary>1. Your hand meets the stone.</summary>
        void Touch(float s, float length)
        {
            float reach = S(.15f, 1.05f, s);
            Reaching(reach, Mathf.Lerp(4f, 12f, reach));
            Static(s, S(1f, 2.8f, s) * .75f, s < 1f ? 60 : 200);
            sounds.Hold("buzz", Mathf.Lerp(.05f, .38f, S(.6f, length, s)), Mathf.Lerp(.8f, 1.7f, S(.9f, length, s)));
            sounds.Hold("wind", .16f);
            RiverSound.Duck = .5f;
        }

        /// <summary>2. Nobody moves. The house goes from the top down.</summary>
        void ComesUndone(float s, float length)
        {
            Reaching(1f, 12f);
            if (stoneStatic.Swapped) stoneStatic.Restore();
            float top = Mathf.Lerp(ground + 56f, ground - 3f, Mathf.Pow(Mathf.InverseLerp(.1f, length - .25f, s), .8f));
            Plane(Vector3.up, top, 9f, .7f, s);
            Lamps(1f - S(.3f, 1.4f, s));
            Swarm(cubes.Length, s + 1f, .9f, .8f, (i, k) => HousePoint(i, k, Mathf.Min(top, ground + 30f) + H(i, k + 8) * 5f), (i, k) => new Vector3(H(i, k + 5) - .5f, 1.1f + H(i, k + 6), H(i, k + 7) - .5f) * 6f);
            glow.intensity = Mathf.Lerp(3f, .4f, s / length);
            sounds.Hold("wind", s < .1f ? .16f : 0f);
            sounds.Hold("buzz", s < .1f ? .38f : 0f, 1.7f);     // both stop dead
            RiverSound.Duck = 0f;
        }

        /// <summary>Somewhere on the outer walls (or round the tower), at this height.</summary>
        Vector3 HousePoint(int i, int k, float y)
        {
            Vector3 p;
            if (y > ground + 22f || i % 4 == 0)
            {
                float a = H(i, k) * Mathf.PI * 2f;
                Vector3 t = Flat(EstateLayout.Tower.x, -EstateLayout.Tower.y);
                p = t + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 8.5f;
            }
            else
            {
                Vector4 r = EstateLayout.House[i % EstateLayout.House.Length];
                bool side = H(i, k + 3) < .5f;
                float x = side ? H(i, k + 4) < .5f ? r.x : r.z : Mathf.Lerp(r.x, r.z, H(i, k)), z = side ? Mathf.Lerp(r.y, r.w, H(i, k)) : r.w;
                p = Flat(x, -z);
            }
            p.y = y;
            return p;
        }

        /// <summary>4. The plan draws itself, and the fence and the hedges stand up along it.</summary>
        void TheLines(float s, float length)
        {
            float from = Along(new Vector2(190f, -200f)), to = Along(new Vector2(0f, -60f)), far = Along(new Vector2(0f, 0f));
            float drawn = Mathf.Lerp(from, far, S(.05f, 2.2f, s)), sweep = Mathf.Lerp(from - 6f, to, Mathf.InverseLerp(.9f, length - .15f, s));
            foreach (GameObject b in planBits)
            {
                Vector3 p = b.transform.position;
                bool on = Along(new Vector2(EstateLayout.OriginX - p.x, EstateLayout.OriginZ - p.z)) < drawn;
                if (b.activeSelf != on) b.SetActive(on);
            }
            // Along the stage's sweep, in the world's directions (both turned over).
            Vector3 n = new Vector3(-Sweep.x, 0f, -Sweep.y);
            Plane(n, sweep + Vector3.Dot(n, Flat(0f, 0f)), 13f, .8f, s);
            Swarm(cubes.Length, s, .8f, .95f, (i, k) =>
            {
                // A hedge or fence near the edge of what stands: the nearest of a few throws.
                Vector2 best = default; float bestD = float.MaxValue;
                for (int j = 0; j < 7; j++)
                {
                    Vector4 h = EstateLayout.Hedges[(int)(H(i + j * 53, k) * EstateLayout.Hedges.Length) % EstateLayout.Hedges.Length];
                    float u = H(i + j * 53, k + 3);
                    Vector2 p = new Vector2(Mathf.Lerp(h.x, h.z, u), -Mathf.Lerp(h.y, h.w, u));
                    float d = Mathf.Abs(Along(p) - sweep - 2f);
                    if (d < bestD) { bestD = d; best = p; }
                }
                Vector3 w = Ground(best);
                if (bestD > 16f) w.y -= 50f;
                return w + Vector3.up * (1f + H(i, k + 4) * 6f);
            }, (i, k) => Vector3.down * 2.5f);
            sounds.Once("download", true, "download", .8f);
            RiverSound.Duck = .4f;
        }

        /// <summary>5. The house, from the ground up; the iron closes over the tower last.</summary>
        void TheHouse(float s, float length)
        {
            float u = Mathf.InverseLerp(.1f, length - .35f, s);
            float top = Mathf.Lerp(ground - 1f, ground + 58f, Mathf.Pow(u, 1.15f));
            Plane(Vector3.up, top, 8f, .7f, s);
            Swarm(cubes.Length, s + 1f, .7f, .75f, (i, k) => HousePoint(i, k, top + 1f + H(i, k + 8) * 7f), (i, k) => Vector3.down * (3f + 4f * H(i, k + 5)));
            Vector3 t = Flat(EstateLayout.Tower.x, -EstateLayout.Tower.y - 14f);
            glow.transform.position = new Vector3(t.x, top, t.z);
            glow.range = 40f;
            glow.intensity = 14f * (1f - S(.9f, 1f, u));
            for (int i = 0; i < 11; i++) sounds.Once("course" + i, s > .15f + i * .38f, "stonefall", .75f - .03f * i, .85f + .035f * i, i % 2 == 0 ? -.2f : .2f);
            for (int i = 0; i < 3; i++) sounds.Once("tick" + i, s > length - 1.1f + i * .5f, "tick", .5f, i % 2 == 0 ? 1f : .92f);
            RiverSound.Duck = .3f;
        }

        /// <summary>6. Every window at once, and nobody behind any of them.</summary>
        void LampsForNobody(float s)
        {
            float k = s < .7f ? 0f : s < .78f ? 1.5f : s < .86f ? .3f : 1f;
            Lamps(k);
            for (int i = 0; i < 3; i++) sounds.Once("tock" + i, s > .4f + i, "tick", .4f, i % 2 == 0 ? .92f : 1f);
            sounds.Once("piano", s > 1.35f, "piano", .5f, 1f, .15f);
            RiverSound.Duck = .3f;
        }

        /// <summary>7. A headstone over the open grave, and a name that cuts itself in.</summary>
        void TheLastThing(float s, float length)
        {
            Vector3 at = Ground(Own);
            float top = Mathf.Lerp(at.y - .1f, at.y + 1.75f, S(.1f, 1.5f, s));
            Vector4 box = new Vector4(at.x - .7f, at.z - .4f, at.x + .7f, at.z + .4f);
            if (s < 1.6f) Plane(Vector3.up, top, .5f, .045f, s, box); else Solid();
            float cut = Mathf.InverseLerp(1.7f, length - .45f, s);
            int letters = Mathf.Min(fullName.Length, Mathf.FloorToInt(cut * (fullName.Length + .99f)));
            string text = fullName.Substring(0, letters);
            if (ownName != null && ownName.text != text) ownName.text = text;
            for (int i = 1; i <= letters; i++) sounds.Once("cut" + i, true, "chisel", .6f, .92f + .16f * H(i, 2));
            float edge = ownName != null && letters > 0 ? ownName.GetComponent<Renderer>().bounds.extents.x : 0f;
            // World east is the stage's west, and the name reads from the grave's side: its last letter is on the world's west.
            Vector3 chip = at + new Vector3(-edge, .82f, .13f);
            bool building = s < 1.6f, cutting = cut > 0f && cut < 1f;
            if (!building && !cutting) NoCubes();
            else Swarm(building ? 170 : 26, s + 1f, building ? .4f : .25f, building ? .045f : .018f,
                (i, k) => building ? new Vector3(at.x + (H(i, k) - .5f) * .8f, top + .05f + H(i, k + 3) * .5f, at.z + (H(i, k + 4) - .5f) * .25f) : chip + new Vector3(H(i, k) - .5f, H(i, k + 3) - .5f, 0f) * .08f,
                (i, k) => building ? Vector3.down * .35f : new Vector3(H(i, k + 5) - .5f, -.4f, .5f) * .35f);
            glow.transform.position = at + new Vector3(-.4f, building ? 1.5f : 1f, 1f);
            glow.range = 5f;
            glow.intensity = building ? 2.6f : cutting ? 1.5f : Mathf.MoveTowards(glow.intensity, .25f, Time.unscaledDeltaTime * 3f);
            sounds.Once("small", true, "download", .22f, 3f);
            RiverSound.Duck = .25f;
        }

        /// <summary>8. Plain cold stone, and the camera goes back to where you left it.</summary>
        void OnlyAStone(float s, float length)
        {
            Reaching(1f - S(.9f, 2f, s), Mathf.Lerp(12f, -4f, S(.5f, 1.5f, s)));
            float back = S(0f, length, s);
            sounds.Hold("wind", .16f * back);
            RiverSound.Duck = back;
        }
    }
}
