using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using WaterRoad.Data;
using WaterRoad.World;

namespace WaterRoad.Cutscenes
{
    /// <summary>
    /// "The raid at the Waking Stone" (Beat 3; storyboard Tools/storyboard/scenes/raid, approved by Bruce 2026-12-22):
    /// nine shots, 37 s. The people in it are stand-ins on this client only; everyone real near the stone is
    /// kept out of the picture until the last shot, which hands over to what the server has there.
    ///
    /// Two coordinate frames. 0 is the stone, as drawn. 1 is the river bank: in the drawing the water is 6 m south
    /// of the stone, in the game it is 20 m to the south-east, so everything the drawing puts at the water's edge
    /// (shots 4, 5, 6 and 8) is moved there and turned to keep the stone behind it.
    /// </summary>
    public sealed class RaidScene : CutsceneStage
    {
        public const string Id = "raid";
        const string StoneId = "forest_1";

        /// <summary>Where you are hidden, from the stone (east, north). The server puts you there (GameServer.Wendz.cs).</summary>
        public static readonly Vector2 Hide = new Vector2(57.6f, 6f);
        /// <summary>Where Wendz crouches, from you.</summary>
        public static readonly Vector2 WendzFromYou = new Vector2(-0.35f, 1.15f);
        public const string WendzLook = "f2320";

        // The bank: the drawing's spot in the shallows (1.1, -8.4) lies here from the stone, everything round it turned this far.
        static readonly Vector2 BankDrawn = new Vector2(1.1f, -8.4f), Bank = new Vector2(17.2f, -13.7f);
        const float BankTurn = 45f;
        const float DawnPhase = 0.042f;     // about 7:00: the sun low in the east

        static readonly Color Purple = new Color32(0x47, 0x26, 0x5E, 255), Robe = new Color32(0x6E, 0x3C, 0x94, 255), Cyan = new Color(0.37f, 0.95f, 1f);
        static readonly Color Warm = new Color32(0xFF, 0xD9, 0xB0, 255);

        // The six dead (east, north, turned), as drawn; the first is the woman who comes back, and lies on the bank.
        static readonly (float x, float y, float turn, string look)[] Dead =
        {
            (3.2f, -3.0f, 100, "f4040"), (-4.2f, -2.6f, 130, "m1210"), (6.8f, .6f, 250, "f5410"),
            (-6.8f, 1.6f, 80, "m3131"), (1.2f, 5.2f, 310, "f4520"), (9.6f, -2.4f, 170, "m0000"),
        };
        // The five going through their things: whose body, where from it, kneeling or not.
        static readonly (int body, float dx, float dy, bool kneel)[] Looting =
            { (0, 1.0f, .6f, true), (1, -.9f, -.5f, true), (2, .9f, .8f, false), (3, -.8f, .9f, true), (5, .9f, -.9f, false) };

        Vector3 stone;
        StandIn you, wendz, woman;
        readonly StandIn[] dead = new StandIn[Dead.Length];
        readonly RobedActor[] acolytes = new RobedActor[Looting.Length];
        RobedActor tall;
        Note note, yours;
        Flare flare;
        Light fill;
        SceneSounds sounds;
        GameObject bushes3, bushes2, bushes7;
        readonly HashSet<Renderer> hidden = new HashSet<Renderer>();
        readonly List<Light> hiddenLights = new List<Light>();
        float nextHide;
        bool realHidden, woke, hasNote;
        string shot;
        PlayerCharacter me;

        // ------------------------------------------------------------------ where things are

        public override Vector3 Point(int frame, Vector3 p)
        {
            Vector2 q = new Vector2(p.x, p.y);
            if (frame == 1)
            {
                float a = BankTurn * Mathf.Deg2Rad;
                Vector2 d = q - BankDrawn;
                q = Bank + new Vector2(d.x * Mathf.Cos(a) - d.y * Mathf.Sin(a), d.x * Mathf.Sin(a) + d.y * Mathf.Cos(a));
            }
            Vector3 w = new Vector3(stone.x + q.x, 0f, stone.z + q.y);
            w.y = Mathf.Max(Water.GroundY(w), p.z >= 0f ? WorldLayout.WaterLevel : float.MinValue) + p.z;
            return w;
        }

        /// <summary>The ground itself at a spot (under the water too).</summary>
        Vector3 Ground(int frame, float x, float y)
        {
            Vector3 p = Point(frame, new Vector3(x, y, 0f));
            p.y = Water.GroundY(p);
            return p;
        }

        /// <summary>In the water at the bank, never deeper than a hand's width over the knees of someone kneeling.</summary>
        Vector3 Shallow(float x, float y)
        {
            Vector3 p = Ground(1, x, y);
            p.y = Mathf.Max(p.y, WorldLayout.WaterLevel - .22f);
            return p;
        }

        Vector3 Slope(Vector3 at)
        {
            float h(float dx, float dz) => Water.GroundY(at + new Vector3(dx, 0, dz));
            return new Vector3(h(-.8f, 0) - h(.8f, 0), 1.6f, h(0, -.8f) - h(0, .8f)).normalized;
        }

        /// <summary>The direction a storyboard "turn" faces: 0 = toward the viewer (south), growing anticlockwise.</summary>
        Vector3 Turned(int frame, float degrees)
        {
            float a = (degrees - 90f + (frame == 1 ? BankTurn : 0f)) * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
        }

        Vector3 To(int frame, Vector3 from, float x, float y) { Vector3 d = Point(frame, new Vector3(x, y, 0f)) - from; d.y = 0f; return d; }

        static float S(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        public override float Exposure => .8f;

        // ------------------------------------------------------------------ building

        public override bool Build()
        {
            me = PlayerCharacter.Local;
            Monolith m = Monolith.Find(StoneId);
            if (m == null || !PersonBody.Available || float.IsNegativeInfinity(Water.GroundY(m.transform.position))) return false;
            stone = m.transform.position;
            hasNote = PlayerView.Current.noteHeld;

            string name = string.IsNullOrEmpty(me.CharacterName.Value) ? "you" : me.CharacterName.Value;
            you = StandIn.Make(transform, "You", name, me.Look.Value, GearVisual.Items(me.Appearance.Value));
            wendz = StandIn.Make(transform, "Wendz", "companion:Wendz", WendzLook, Worn("rusty_sword", "hide_wraps"));
            woman = StandIn.Make(transform, "The woman", "raid0", Dead[0].look);
            for (int i = 0; i < Dead.Length; i++) dead[i] = StandIn.Make(transform, "Dead " + i, "raid" + i, Dead[i].look);
            if (you == null || wendz == null || woman == null || System.Array.IndexOf(dead, null) >= 0) return false;

            for (int i = 0; i < acolytes.Length; i++) acolytes[i] = new RobedActor(transform, "Acolyte " + i, Robe, 1f);
            tall = new RobedActor(transform, "The tall one", Purple, 1.2f);
            note = new Note(transform, .22f, .27f);
            yours = new Note(transform, .11f, .13f);
            flare = new Flare(transform, Ground(0, 0, 0));
            fill = new GameObject("Fill").AddComponent<Light>();
            fill.transform.SetParent(transform, false);
            fill.type = LightType.Point; fill.color = Warm; fill.range = 7f; fill.intensity = 0f;

            float hx = Hide.x, hy = Hide.y;
            bushes2 = Bushes("Leaves 2", (hx - .4f, hy - 1.3f, 0, 1.6f), (hx + 1f, hy - 1.5f, 0, 1.9f), (hx + 3.1f, hy - 2.1f, 0, 1.8f), (hx + 2.3f, hy - 1.2f, 0, 2.3f), (hx + 3f, hy - 3.7f, 0, .8f));
            bushes7 = Bushes("Leaves 7", (hx - 1.25f, hy + 1.35f, -.35f, 1.15f), (hx - 1.2f, hy - 1.55f, -.3f, 1.1f), (hx + 1.6f, hy + 1.9f, 0, 1.9f), (hx + 2f, hy - .4f, 0, 1.6f), (hx + 1.8f, hy + .8f, 0, 1.8f));
            bushes3 = LeavesByTheLens();

            sounds = new SceneSounds(transform);
            sounds.Warm("scream", "breath", "leaves", "thud", "murmur", "laugh", "paper", "cough", "splash", "stonehum", "beat", "gasp");
            HideReal();
            ClearTheView();
            DayNight.HoldSky(DawnPhase);
            MonolithLightning.Still = true;
            return true;
        }

        static ItemDef[] Worn(params string[] ids)
        {
            var worn = new ItemDef[HumanBodies.AppearanceSlots.Length];
            foreach (string id in ids)
            {
                ItemDef it = GameData.Get().Item(id);
                int k = it != null ? System.Array.IndexOf(HumanBodies.AppearanceSlots, it.slot) : -1;
                if (k >= 0) worn[k] = it;
            }
            return worn;
        }

        // ---- leaves: copies of the wood's own bushes ----

        static LODGroup bush;

        Transform Bush(Transform parent, Vector3 foot, float height, float turn)
        {
            if (bush == null)
                foreach (LODGroup g in FindObjectsByType<LODGroup>(FindObjectsSortMode.None))
                    if (g.name.StartsWith("Nature_Bush") && !g.name.Contains("Flowers")) { bush = g; break; }
            if (bush == null) return null;
            GameObject go = Instantiate(bush.gameObject, parent);
            foreach (Collider c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) r.forceRenderingOff = false;
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.transform.localScale = Vector3.one;
            bool any = false; Bounds b = default;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            float k = height / Mathf.Max(0.1f, b.size.y);
            go.transform.localScale = Vector3.one * k;
            go.transform.SetPositionAndRotation(foot - Vector3.up * (b.min.y * k + .05f), Quaternion.Euler(0, turn, 0));
            return go.transform;
        }

        GameObject Bushes(string name, params (float x, float y, float z, float h)[] at)
        {
            var g = new GameObject(name);
            g.transform.SetParent(transform, false);
            foreach (var (x, y, z, h) in at) Bush(g.transform, Ground(0, x, y) + Vector3.up * z, h, x * 70f + y * 40f);
            g.SetActive(false);
            return g;
        }

        /// <summary>Shot 3 looks out of the brush: leaves just ahead of the lens, at both edges and along the foot.</summary>
        GameObject LeavesByTheLens()
        {
            var g = new GameObject("Leaves 3");
            g.transform.SetParent(transform, false);
            Vector3 cam = Point(0, new Vector3(Hide.x, Hide.y, 1.15f)), d = (Point(0, new Vector3(3.5f, -.5f, 1.2f)) - cam).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, d).normalized;
            foreach (var (s, ahead, up, h) in new[] { (-1.05f, 3.4f, -1.4f, 1.5f), (1.05f, 3.0f, -1.3f, 1.6f), (.1f, 3.2f, -1.72f, 1.2f) })
                Bush(g.transform, cam + d * ahead + side * s + Vector3.up * up, h, s * 80f);
            g.SetActive(false);
            return g;
        }

        // ---- the real people and the trees in the way ----

        void Off(Renderer r) { if (r != null && !(r is ParticleSystemRenderer) && (hidden.Contains(r) || !r.forceRenderingOff)) { r.forceRenderingOff = true; hidden.Add(r); } }

        /// <summary>Everyone the server has here (you, Wendz, the raid, whoever is about) is out of the picture.</summary>
        void HideReal()
        {
            realHidden = true;
            void Whole(Component c, float range)
            {
                if (c == null || (c.transform.position - stone).sqrMagnitude > range * range) return;
                foreach (Renderer r in c.GetComponentsInChildren<Renderer>(true)) Off(r);
                foreach (Light l in c.GetComponentsInChildren<Light>()) if (l.enabled) { l.enabled = false; hiddenLights.Add(l); }
            }
            foreach (Npc n in FindObjectsByType<Npc>(FindObjectsSortMode.None)) Whole(n, 140f);   // Npc.All is the server's
            foreach (Talker t in FindObjectsByType<Talker>(FindObjectsSortMode.None)) Whole(t, 140f);
            foreach (PlayerCharacter p in FindObjectsByType<PlayerCharacter>(FindObjectsSortMode.None)) Whole(p, 140f);
        }

        /// <summary>What you must be able to see from the brush, in play too: WorldBuilder clears the trees off these lines.</summary>
        public static readonly (Vector2 a, Vector2 b, float w)[] FromTheBrush =
            { (Hide, new Vector2(0, 1), 1.8f), (Hide + new Vector2(3.7f, -.9f), new Vector2(0, 0), 1.6f) };

        /// <summary>Does something this wide (half its width) at p, from the stone, stand in one of these views?</summary>
        public static bool InTheWay(IEnumerable<(Vector2 a, Vector2 b, float w)> lines, Vector2 p, float wide)
        {
            foreach (var (a, b, w) in lines)
            {
                float u = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude);
                if ((a + (b - a) * u - p).magnitude < w + wide * .8f) return true;
            }
            return false;
        }

        /// <summary>The drawing's view of the stone is open; the wood has grown across it. Trees and plants standing
        /// in the way of a shot are left out of the picture until the last one.</summary>
        void ClearTheView()
        {
            var lines = new List<(Vector2 a, Vector2 b, float w)>
            {
                (new Vector2(84, 0), new Vector2(0, 0), 2.2f), (Hide, V2(1, 3.2f, -3f), 1.5f),
                (V2(1, 1f, -13f), new Vector2(0, 0), 2.5f), (V2(1, 5f, -9f), new Vector2(0, 0), 2.5f),
            };
            lines.AddRange(FromTheBrush);
            foreach (LODGroup g in FindObjectsByType<LODGroup>(FindObjectsSortMode.None))
            {
                if (!g.name.StartsWith("Nature_") || g.transform.IsChildOf(transform)) continue;
                Vector2 p = new Vector2(g.transform.position.x - stone.x, g.transform.position.z - stone.z);
                if (p.sqrMagnitude > 100f * 100f) continue;
                Renderer[] rs = g.GetComponentsInChildren<Renderer>();
                float wide = 0f;
                foreach (Renderer r in rs) wide = Mathf.Max(wide, r.bounds.extents.x);
                bool inWay = (p - Hide).magnitude < 4.2f && wide < 2.5f;
                if (inWay || InTheWay(lines, p, wide)) foreach (Renderer r in rs) Off(r);
            }
        }

        Vector2 V2(int frame, float x, float y) { Vector3 p = Point(frame, new Vector3(x, y, 0)); return new Vector2(p.x - stone.x, p.z - stone.z); }

        void ShowReal()
        {
            if (!realHidden) return;
            realHidden = false;
            foreach (Renderer r in hidden) if (r != null) r.forceRenderingOff = false;
            foreach (Light l in hiddenLights) if (l != null) l.enabled = true;
            hidden.Clear();
            hiddenLights.Clear();
        }

        public override void Strike()
        {
            ShowReal();
            DayNight.ReleaseSky(6f);
            MonolithLightning.Still = false;
            RiverSound.Duck = 1f;
        }

        // ------------------------------------------------------------------ the shots

        public override void Tick(string id, float s, float length, float dt)
        {
            if (id != shot) { shot = id; Cut(id); }
            if (realHidden)
            {
                if (Time.unscaledTime > nextHide) { nextHide = Time.unscaledTime + .5f; HideReal(); }
                // Bodies switch their own renderers back on (their distance check), so say it again every frame.
                foreach (Renderer r in hidden) if (r != null) r.forceRenderingOff = true;
            }
            flare.Power = 0f;
            switch (id)
            {
                case "s1": Screams(s, length); break;
                case "s2": Grabbed(s); break;
                case "s3": ThroughTheLeaves(s, length); break;
                case "s4": ReadsTheNote(s); break;
                case "s5": WakesInTheShallows(s); break;
                case "s6": GiveIt(s, length); break;
                case "s7": YourOwnNote(s); break;
                case "s8": UpToTheLight(s); break;
                case "s9": RiverSound.Duck = Mathf.Lerp(.55f, 1f, s / length); break;
            }
        }

        public override void Seen(Transform camera) { lens = camera.position; flare.Face(lens); }
        Vector3 lens;

        /// <summary>The set for a shot: who is in it at all.</summary>
        void Cut(string id)
        {
            bool far = id == "s1" || id == "s3";
            you.Show(id == "s1" || id == "s2" || id == "s7");
            you.Animate(id == "s1");
            wendz.Show(id == "s2" || id == "s7");
            woman.Show(id == "s6");
            for (int i = 0; i < dead.Length; i++) dead[i].Show(id != "s2" && id != "s7" && id != "s9" && !(i == 0 && (id == "s6" || id == "s8")));
            for (int i = 0; i < acolytes.Length; i++) acolytes[i].Show(far || (id != "s2" && id != "s7" && id != "s9" && i > 0));
            tall.Show(id == "s3" || id == "s4" || id == "s6" || id == "s8" || id == "s1");
            note.Show(false);
            yours.Show(false);
            fill.intensity = 0f;
            bushes2.SetActive(id == "s2");
            bushes3.SetActive(id == "s3");
            bushes7.SetActive(id == "s7");
            for (int i = 0; i < dead.Length; i++)
            {
                int f = i == 0 ? 1 : 0;
                Vector3 at = Ground(f, Dead[i].x, Dead[i].y);
                dead[i].Pose(BodyPose.Dead, at, Turned(f, Dead[i].turn), Slope(at), .03f);
            }
            if (id == "s9") ShowReal();
        }

        /// <summary>The five at their bodies, busy: hands working, heads down.</summary>
        void Loot(float s, params int[] skip)
        {
            for (int i = 0; i < acolytes.Length; i++)
            {
                if (System.Array.IndexOf(skip, i) >= 0) continue;
                var (b, dx, dy, kneel) = Looting[i];
                int f = b == 0 ? 1 : 0;
                Vector3 at = Ground(f, Dead[b].x + dx, Dead[b].y + dy);
                RobedActor a = acolytes[i];
                float w = s * 3.1f + i * 1.9f;
                a.kneel = kneel ? 1f : 0f;
                a.lean = (kneel ? 32f : 14f) + 3f * Mathf.Sin(w * .6f);
                a.turnHood = 8f * Mathf.Sin(w * .37f);
                a.handL = new Vector3(.2f, .5f + .06f * Mathf.Sin(w), .75f + .05f * Mathf.Cos(w * 1.3f));
                a.handR = new Vector3(-.16f, .55f + .07f * Mathf.Cos(w * 1.1f), .7f + .06f * Mathf.Sin(w * .9f));
                a.Place(at, To(f, at, Dead[b].x, Dead[b].y));
                a.Hold();
            }
        }

        void Stand(RobedActor a, int frame, float x, float y, float tx, float ty, float lean, float s, float sway)
        {
            Vector3 at = Ground(frame, x, y);
            a.kneel = 0f; a.lean = lean + 1.2f * Mathf.Sin(s * 1.3f + sway); a.turnHood = 4f * Mathf.Sin(s * .7f + sway); a.nodHood = 0f;
            a.handL = RobedActor.RestL; a.handR = RobedActor.RestR;
            a.Place(at, To(frame, at, tx, ty));
            a.Hold();
        }

        void Walk(RobedActor a, int frame, Vector2 from, Vector2 to, float u, float s)
        {
            Vector2 p = Vector2.Lerp(from, to, u);
            Vector3 at = Ground(frame, p.x, p.y);
            a.kneel = 0f; a.lean = 4f + 1.5f * Mathf.Sin(s * 7f); a.turnHood = 0f; a.nodHood = 0f;
            a.handL = RobedActor.RestL + new Vector3(0, .05f * Mathf.Sin(s * 3.5f), 0); a.handR = RobedActor.RestR - new Vector3(0, .05f * Mathf.Sin(s * 3.5f), 0);
            a.Place(at + Vector3.up * (.02f * Mathf.Abs(Mathf.Sin(s * 3.5f))), To(frame, at, to.x, to.y));
            a.Hold();
        }

        /// <summary>1. You run along the bank toward the light, and slow.</summary>
        void Screams(float s, float length)
        {
            float x = Mathf.Lerp(RunFrom, RunTo, ShotCamera.Curve(ShotCamera.Ease.Out, s / length));
            Vector3 at = Ground(0, x, RunY);
            you.Root.SetPositionAndRotation(at, Quaternion.LookRotation(To(0, at, 0, RunY)));
            Loot(s);
            Walk(tall, 0, new Vector2(4.5f, 4.5f), new Vector2(5.5f, .5f), s / length, s);
            flare.Power = .7f + .2f * Mathf.PerlinNoise(s * 2.5f, .2f) - .25f * S(2.8f, 4f, s);
            sounds.Once("scream", s > .1f, "scream", .7f, 1f, -.1f);
            sounds.Once("breath", true, "breath", .3f);
            RiverSound.Duck = 1f;
        }
        public const float RunFrom = 80f, RunTo = 65f, RunY = -1f;

        /// <summary>2. A hand out of the brush, and you are off your feet.</summary>
        void Grabbed(float s)
        {
            float hx = Hide.x, hy = Hide.y;
            BodyPose thrown = BodyPose.Run;
            thrown.lean = -24; thrown.look = 26; thrown.twist = -14;
            thrown.thighL = new Vector3(.05f, .9f, -.5f); thrown.calfL = new Vector3(0, .55f, -.9f); thrown.thighR = new Vector3(-.08f, .25f, -1); thrown.calfR = new Vector3(-.05f, -.15f, -1);
            thrown.upperarmL = new Vector3(.45f, .8f, -.15f); thrown.lowerarmL = new Vector3(.1f, .8f, .55f); thrown.upperarmR = new Vector3(-.5f, .75f, -.35f); thrown.lowerarmR = new Vector3(-.2f, .85f, .4f);

            float run = S(0f, .4f, s), jerk = S(.38f, .62f, s), down = S(1.0f, 1.75f, s);
            Vector2 p = Vector2.Lerp(new Vector2(hx + 3.2f, hy - 3.6f), new Vector2(hx + 1.1f, hy - 3.4f), run);
            p = Vector2.Lerp(p, new Vector2(hx + 1.2f, hy - 3.2f), jerk);
            p = Vector2.Lerp(p, new Vector2(hx + 1.0f, hy - 2.4f), down);
            Vector3 at = Ground(0, p.x, p.y);
            BodyPose legs = BodyPose.Run;     // two strides before the hand
            float stride = Mathf.Sin(s * 13f) * .5f + .5f;
            BodyPose other = legs;
            other.thighL = Flip(legs.thighR); other.thighR = Flip(legs.thighL); other.calfL = Flip(legs.calfR); other.calfR = Flip(legs.calfL);
            other.upperarmL = Flip(legs.upperarmR); other.upperarmR = Flip(legs.upperarmL); other.lowerarmL = Flip(legs.lowerarmR); other.lowerarmR = Flip(legs.lowerarmL);
            BodyPose pose = BodyPose.Lerp(BodyPose.Lerp(legs, other, stride), thrown, jerk);
            pose = BodyPose.Lerp(pose, BodyPose.Crouch, down);
            float lift = .10f * jerk * (1f - down);
            you.Pose(pose, at + Vector3.up * lift, To(0, at, 38f + hx - 44f, hy - 4.4f));

            Vector3 w = Vector3.Lerp(Ground(0, hx + 1.74f, hy - 3.0f), Ground(0, hx + 1.55f, hy - 2.75f), down);
            BodyPose lunge = BodyPose.Crouch;
            lunge.lean = Mathf.Lerp(26f, 8f, jerk); lunge.look = -6;
            lunge.thighL = new Vector3(.35f, .7f, -.6f); lunge.thighR = new Vector3(-.2f, -.1f, -1); lunge.calfR = new Vector3(-.05f, -.6f, -.8f);
            BodyPose wp = BodyPose.Lerp(lunge, BodyPose.Crouch, down);
            wendz.Pose(wp, w, at - w);
            Vector3 collar = you.Bone("neck_01").position + new Vector3(.03f, -.05f, 0f);
            wendz.Reach("r", collar, S(.12f, .4f, s));

            fill.transform.position = Point(0, new Vector3(hx - .4f, hy - 6.6f, 2.6f));
            fill.intensity = 10f;
            sounds.Once("leaves", s > .3f, "leaves", .8f);
            sounds.Once("thud", s > 1.55f, "thud", .8f);
            sounds.Once("leaves2", s > 1.5f, "leaves", .4f, .8f);
            RiverSound.Duck = Mathf.Lerp(1f, .3f, S(1.4f, 2.1f, s));
        }

        static Vector3 Flip(Vector3 v) => new Vector3(-v.x, v.y, v.z);

        /// <summary>3. Out of the leaves: six dead, five searching, one walking between them.</summary>
        void ThroughTheLeaves(float s, float length)
        {
            Loot(s);
            Walk(tall, 0, new Vector2(2.6f, 6.2f), new Vector2(4.4f, 1.4f), s / length, s);
            sounds.Once("murmur", true, "murmur", .5f);
            sounds.Once("laugh", s > 3.1f, "laugh", .4f, 1f, -.15f);
            RiverSound.Duck = .6f;
        }

        /// <summary>4. The tall one takes a dead woman's note, reads it, and lets it go.</summary>
        void ReadsTheNote(float s)
        {
            Loot(s, 0);
            Vector3 body = Ground(1, Dead[0].x, Dead[0].y), at = Ground(1, 4.35f, -2.45f);
            float down = S(-.4f, .8f, s), take = S(.7f, 1.3f, s), lift = S(1.45f, 2.2f, s), open = S(2.0f, 2.6f, s), drop = S(3.75f, 4.15f, s);
            tall.kneel = down;
            tall.lean = Mathf.Lerp(4f, 34f, take) - 20f * lift;
            tall.turnHood = 0f;
            tall.nodHood = Mathf.Lerp(8f, 14f, lift) + 3f * Mathf.Sin(s * 2f) * open;
            tall.Place(at, To(1, at, Dead[0].x, Dead[0].y - .4f));
            Vector3 hand = dead[0].Bone("pelvis").position + Vector3.up * .16f;
            Vector3 reach = tall.HandAt(hand + Vector3.up * .06f);
            reach = Vector3.ClampMagnitude(reach - new Vector3(-.24f, 0, 1.2f), 1.0f) + new Vector3(-.24f, 0, 1.2f);
            Vector3 readL = new Vector3(.13f, .5f, 1.12f), readR = new Vector3(-.13f, .5f, 1.12f), away = new Vector3(-.5f, .5f, .85f);
            tall.handR = Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(RobedActor.RestR, reach, take), readR, lift), away, drop);
            tall.handL = Vector3.Lerp(RobedActor.RestL, readL, lift);
            tall.Hold();

            note.Show(true);
            note.Open = open * (1f - .3f * drop);
            Vector3 mid = (tall.Hand(true) + tall.Hand(false)) / 2f + Vector3.up * .1f;
            Vector3 held = Vector3.Lerp(tall.Hand(false) + Vector3.up * .03f, mid, lift * (1f - drop));
            if (take < 1f) held = Vector3.Lerp(hand, held, S(1.2f, 1.35f, s));
            Vector3 face = Vector3.Slerp(Vector3.up, (tall.Eyes - held).normalized + Vector3.up * .5f, lift);
            float fall = s - 4.1f;
            if (fall > 0f) { held = Flutter(tall.Hand(false), To(1, at, 1.6f, -9f).normalized, fall); face = Vector3.up + new Vector3(Mathf.Sin(fall * 6f), 0, Mathf.Cos(fall * 5f)) * .6f; }
            note.Hold(held, face, .25f);
            sounds.Once("paper", s > 1.95f, "paper", .55f);
            RiverSound.Duck = .15f;
        }

        /// <summary>A note let go, on its way down to the water: side to side, drifting off with the air.</summary>
        static Vector3 Flutter(Vector3 from, Vector3 way, float t) =>
            from + way * (t * 1.1f) + Vector3.Cross(Vector3.up, way) * (.16f * Mathf.Sin(t * 5f)) + Vector3.down * (t * .75f + .08f * Mathf.Sin(t * 10f));

        /// <summary>5. The stone flares. She is gone from the bank, and builds up out of the shallows, coughing.</summary>
        void WakesInTheShallows(float s)
        {
            Loot(s, 0, 1, 2);
            dead[0].Show(s < .45f);
            flare.Power = S(0f, .45f, s) * (1f - .55f * S(1.6f, 4.2f, s)) * (1f + .1f * Mathf.Sin(s * 23f));
            Vector3 at = Shallow(1.1f, -8.4f);
            float up = S(2.6f, 4.6f, s);
            BodyPose p = BodyPose.Lerp(BodyPose.Fours, Kneeling(), up * .55f);
            float cough = Cough(s - 2.45f);
            p.lean += 9f * cough; p.look += 14f * cough - 6f * up;
            woman.Pose(p, at, Point(1, new Vector3(-2.5f, -11.5f, 0)) - at);
            if (!woke && s > .55f) { woke = true; woman.Show(true); StoneWakeFx.Play(woman.Root, false); }
            Stand(acolytes[0], 1, -2.3f, -5.9f, 1.1f, -8.4f, 4f, s, 0f);
            Stand(acolytes[1], 1, 3.7f, -5.7f, 1.1f, -8.4f, 4f, s, 2f);
            acolytes[0].Show(true); acolytes[2].Show(false);
            Hum(.5f * flare.Power, 1.25f);
            sounds.Once("gasp", s > 2.2f, "gasp", .75f);
            sounds.Once("rise", s > 1.7f, "splash", .5f, .8f);
            sounds.Once("cough", s > 2.75f, "cough", .5f);
            RiverSound.Duck = .7f;
        }

        static float Cough(float t)
        {
            float c = 0f;
            foreach (float at in new[] { .3f, .66f, 1.25f }) if (t > at) c = Mathf.Max(c, Mathf.Exp(-(t - at) * 7f) * Mathf.Clamp01((t - at) / .04f));
            return c;
        }

        static BodyPose Kneeling() { BodyPose k = BodyPose.Kneel; k.lean = 6; k.look = -22; return k; }

        /// <summary>6. A hand held out. She gives up the note she has only just woken with; it is read, and goes in the river.</summary>
        void GiveIt(float s, float length)
        {
            Loot(s, 0, 1, 2);
            acolytes[0].Show(true); acolytes[2].Show(false);
            Vector3 at = Shallow(1.0f, -7.2f), t = Ground(1, 2.75f, -5.95f);
            float give = S(.5f, 1.4f, s), taken = S(1.75f, 1.95f, s), read = S(2.0f, 2.7f, s), drop = S(3.7f, 4.05f, s);
            tall.kneel = 0f;
            tall.lean = 12f - 4f * read; tall.turnHood = 0f; tall.nodHood = 10f + 8f * read;
            tall.Place(t, at - t);
            tall.handL = new Vector3(.42f, .2f, .8f);

            BodyPose p = Kneeling();
            p.lean = 6f + 8f * taken;  p.look = -22f + 30f * S(2.4f, 3.4f, s);
            p.upperarmR = Vector3.Slerp(new Vector3(-.2f, .3f, -1), new Vector3(-.1f, .85f, -.1f), give * (1f - .8f * S(2.1f, 2.9f, s)));
            p.lowerarmR = Vector3.Slerp(new Vector3(.2f, .8f, -.3f), new Vector3(.05f, 1, .3f), give * (1f - .8f * S(2.1f, 2.9f, s)));
            p.upperarmL = new Vector3(.3f, .1f, -1); p.lowerarmL = new Vector3(-.4f, .7f, -.3f);
            woman.Pose(p, at, To(1, at, 3.2f, -5.4f));
            Vector3 hers = woman.Hand("r");
            Vector3 offer = new Vector3(-.12f, .72f, .9f), meet = tall.HandAt(hers + Vector3.up * .1f);
            meet = Vector3.ClampMagnitude(meet - new Vector3(-.24f, 0, 1.2f), .95f) + new Vector3(-.24f, 0, 1.2f);
            Vector3 up = new Vector3(-.1f, .5f, 1.25f), out_ = new Vector3(-.75f, .35f, .95f);
            tall.handR = Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(offer, meet, S(1.2f, 1.75f, s) * (1f - taken)), up, read), out_, drop);
            tall.Hold();

            note.Show(true);
            note.Open = .75f + .25f * read;
            Vector3 held = Vector3.Lerp(hers + Vector3.up * .06f, tall.Hand(false) + Vector3.up * .08f, taken);
            Vector3 face = Vector3.Slerp(To(1, at, 1.8f, -11f).normalized + Vector3.up * .7f, (tall.Eyes - held).normalized + To(1, at, 1.8f, -11f).normalized * .5f, read);
            float fall = s - 3.95f;
            if (fall > 0f) { held = Flutter(tall.Hand(false), To(1, t, 2.4f, -11f).normalized, fall * 1.1f); held.y = Mathf.Max(held.y, WorldLayout.WaterLevel + .02f); face = Vector3.up + new Vector3(Mathf.Sin(fall * 6f), 0, Mathf.Cos(fall * 5f)) * .5f; }
            note.Hold(held, face, .3f);
            Stand(acolytes[0], 1, -.9f, -5.2f, 1f, -7.2f, 6f, s, 0f);
            Stand(acolytes[1], 1, 4.6f, -4.4f, 1f, -7.2f, 4f, s, 2f);
            flare.Power = .12f * S(3f, 5f, s);
            Hum(.10f + .30f * S(2.5f, length, s), 1f);
            sounds.Once("paper6", s > 2f, "paper", .3f, 1.1f);
            RiverSound.Duck = .8f;
        }

        /// <summary>7. Your hand goes to your own note. She doesn't see.</summary>
        void YourOwnNote(float s)
        {
            Vector3 at = Ground(0, Hide.x + .1f, Hide.y - .5f), w = Ground(0, Hide.x + .15f, Hide.y + .42f);
            BodyPose p = BodyPose.Crouch;
            float feel = S(.35f, 1.0f, s), draw = S(1.25f, 1.8f, s), look = S(1.0f, 1.6f, s), away = S(2.75f, 3.3f, s);
            p.look = Mathf.Lerp(-16f, 14f, look * (1f - .6f * away));
            p.turnHead = -8f * look;
            p.upperarmR = new Vector3(-.3f, .3f, -1); p.lowerarmR = new Vector3(.3f, .9f, -.2f);
            Vector3 pocketU = new Vector3(.45f, -.05f, -1), pocketL = new Vector3(-.75f, .55f, .05f), showU = new Vector3(.25f, .2f, -1), showL = new Vector3(-.6f, .6f, .35f);
            p.upperarmL = Vector3.Slerp(Vector3.Slerp(p.upperarmL, pocketU, feel), showU, draw * (1f - away));
            p.lowerarmL = Vector3.Slerp(Vector3.Slerp(p.lowerarmL, pocketL, feel), showL, draw * (1f - away));
            you.Pose(p, at, To(0, at, 0, 0));
            BodyPose q = BodyPose.Crouch;
            q.look = -14 + 1.5f * Mathf.Sin(s * 1.7f); q.turnHead = -34;
            q.upperarmR = new Vector3(-.25f, .3f, -1); q.lowerarmR = new Vector3(.2f, .8f, -.5f); q.upperarmL = new Vector3(.3f, .3f, -1); q.lowerarmL = new Vector3(-.2f, .9f, -.3f);
            wendz.Pose(q, w, To(0, w, 0, 0));

            yours.Show(hasNote && s > 1.2f && s < 3.05f);
            yours.Open = .95f;
            yours.Hold(you.Hand("l") + Vector3.up * .05f, new Vector3(-1f, .35f, -.1f), .2f);
            fill.transform.position = Point(0, new Vector3(Hide.x - 3f, Hide.y - 1.6f, 2.2f));
            fill.intensity = 6f;
            for (int i = 0; i < 4; i++) sounds.Once("beat" + i, s > .2f + i * .82f, "beat", .75f);
            Hum(.12f, 1f);
            RiverSound.Duck = .35f;
        }

        /// <summary>8. A note held up to the sun, a long moment. Not this one. And the hood turns toward the brush.</summary>
        void UpToTheLight(float s)
        {
            Loot(s, 0, 1, 3);
            acolytes[0].Show(false); acolytes[1].Show(false); acolytes[3].Show(false);
            dead[0].Show(false);
            Vector3 at = Ground(1, 2.6f, -5.0f);
            Vector3 toBrush = To(0, at, Hide.x, Hide.y).normalized;
            Vector3 toSun = Quaternion.Euler(0, 38f, 0) * toBrush;
            float turn = S(3.1f, 4.5f, s), lower = S(2.9f, 4.4f, s);
            tall.kneel = 0f; tall.lean = -4f + 4f * lower;
            tall.Place(at, Vector3.Slerp(toSun, toBrush, turn * .35f));
            tall.nodHood = Mathf.Lerp(-22f, 2f, lower);
            float want = Vector3.SignedAngle(tall.Root.forward, toBrush, Vector3.up);
            tall.turnHood = Mathf.Lerp(14f + 3f * Mathf.Sin(s * .9f), -want, turn);
            tall.handL = new Vector3(.42f, .55f, 1.78f) + Vector3.Lerp(Vector3.zero, new Vector3(.08f, -.05f, -.45f), lower) + new Vector3(0, 0, .01f * Mathf.Sin(s * 2.1f));
            tall.handR = new Vector3(-.32f, .2f, .8f);
            tall.Hold();
            note.Show(true);
            note.Open = 1f;
            Vector3 face = (lens - tall.Hand(true)).normalized;
            note.Hold(tall.Hand(true) + Vector3.up * .12f, face + Vector3.up * .15f, Mathf.Lerp(1.1f, .4f, lower));
            Hum(s < 3.1f ? .32f + .12f * s / 3.1f : 0f, 1f);     // stops dead as the hood turns
            RiverSound.Duck = s < 3.1f ? .7f : .12f;
        }

        void Hum(float volume, float pitch) => sounds.Hold("stonehum", volume, pitch);

        // ------------------------------------------------------------------ props

        /// <summary>A small folded note: two halves that open.</summary>
        sealed class Note
        {
            readonly Transform root, l, r;
            readonly Material mat;
            readonly float wide;
            public float Open;

            public Note(Transform parent, float w, float h)
            {
                wide = w;
                root = new GameObject("Note").transform;
                root.SetParent(parent, false);
                mat = new Material(NpcVisual.Mat(new Color32(0xF2, 0xEB, 0xD8, 255)));
                mat.EnableKeyword("_EMISSION");
                l = Half(w, h); r = Half(w, h);
            }

            Transform Half(float w, float h)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(root, false);
                g.transform.localScale = new Vector3(w / 2f, h, .003f);
                g.GetComponent<Renderer>().sharedMaterial = mat;
                return g.transform;
            }

            public void Show(bool on) { if (root.gameObject.activeSelf != on) root.gameObject.SetActive(on); }

            public void Hold(Vector3 at, Vector3 facing, float glow)
            {
                root.SetPositionAndRotation(at, Quaternion.LookRotation(facing.sqrMagnitude > 1e-5f ? facing : Vector3.up, Mathf.Abs(facing.normalized.y) > .98f ? Vector3.forward : Vector3.up));
                float fold = Mathf.Lerp(86f, 18f, Open);
                Set(l, -1f, fold); Set(r, 1f, fold);
                mat.SetColor("_EmissionColor", new Color(.95f, .9f, .8f) * glow);
            }

            void Set(Transform t, float side, float fold)
            {
                t.localRotation = Quaternion.Euler(0, side * fold, 0);
                t.localPosition = t.localRotation * new Vector3(side * wide / 4f, 0, 0);
            }
        }

        /// <summary>The stone bringing somebody back: a soft column of cyan light over it.</summary>
        sealed class Flare
        {
            readonly Transform[] beams = new Transform[3];
            readonly Material[] mats = new Material[3];
            static readonly (float r, float a)[] Beams = { (1.5f, .75f), (2.6f, .34f), (4.4f, .16f) };
            readonly Light light;
            readonly Vector3 foot;
            public float Power;

            public Flare(Transform parent, Vector3 at)
            {
                foot = at;
                Texture2D soft = SoftColumn();
                for (int i = 0; i < 3; i++)
                {
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Destroy(q.GetComponent<Collider>());
                    q.name = "Flare";
                    q.transform.SetParent(parent, false);
                    q.transform.position = foot + Vector3.up * 23f;
                    q.transform.localScale = new Vector3(Beams[i].r * 2.6f, 46f, 1f);
                    mats[i] = SpellFx.Mat("Stone Flare", soft, Color.black, 1f);
                    mats[i].SetFloat("_Line", 1f);
                    mats[i].SetFloat("_SoftFade", 1.2f);
                    var r = q.GetComponent<Renderer>();
                    r.sharedMaterial = mats[i];
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    beams[i] = q.transform;
                }
                light = new GameObject("Flare Light").AddComponent<Light>();
                light.transform.SetParent(parent, false);
                light.transform.position = foot + new Vector3(1.5f, 5f, -2.5f);
                light.type = LightType.Point; light.color = Cyan; light.range = 34f; light.intensity = 0f;
                Face(foot + Vector3.right);
            }

            /// <summary>Bright across the middle, nothing at the sides; fading out at the top.</summary>
            static Texture2D SoftColumn()
            {
                const int w = 64, h = 64;
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SoftColumn" };
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float u = Mathf.Abs((x + .5f) / w * 2f - 1f), a = Mathf.Pow(Mathf.Clamp01(1f - u * u), 2f) * (1f - .75f * y / h);
                        t.SetPixel(x, y, new Color(a, a, a, a));
                    }
                t.Apply();
                return t;
            }

            public void Face(Vector3 camera)
            {
                for (int i = 0; i < 3; i++)
                {
                    Vector3 d = foot - camera; d.y = 0f;
                    beams[i].position = foot + Vector3.up * 23f - d.normalized * 3f;   // in front of the stone, whichever side that is
                    beams[i].rotation = Quaternion.LookRotation(d);
                    beams[i].gameObject.SetActive(Power > .001f);
                    Color c = Cyan * (2.2f * Power * Beams[i].a); c.a = 1f;
                    mats[i].SetColor("_Color", c);
                }
                light.intensity = 26f * Power;
                light.enabled = Power > .001f;
            }
        }
    }
}
