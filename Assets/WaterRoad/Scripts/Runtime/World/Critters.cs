using System.Collections.Generic;
using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// Ambient wildlife round the local player, client only and never in a fight (Bruce 12-13): a few
    /// fish under the water (pike, perch, salmon), crabs on the wet margin, butterflies over the
    /// fields, scorpions and snails out on the Plains. Only a handful near you at once; they wander,
    /// and the ones you leave behind are put back somewhere new. Bodies come from the animal pack
    /// (Resources/Animals, built by Water Road > Build Animals); without it there are none.
    /// They live in the world, not on the player (12-20: they used to be children of the host that
    /// follows you, so they ran along beside a running player). Stand still for a while and now and
    /// then a butterfly comes to look you over, or a crab if you are by the water; move and it leaves.
    /// </summary>
    public sealed class Critters : MonoBehaviour
    {
        enum Where { Water, Shore, Field, Plains }

        sealed class Kind
        {
            public string body; public Where where; public int max; public float speed, height, scale;
            public Kind(string body, Where where, int max, float speed, float height = 0f, float scale = 1f)
            { this.body = body; this.where = where; this.max = max; this.speed = speed; this.height = height; this.scale = scale; }
        }

        sealed class Critter
        {
            public Kind kind; public Transform t; public Animator anim; public string loop;
            public Vector3 goal; public float rest, bob;
            public bool visiting; public float visitEnd, orbit;
        }

        // How many of each can be near you at once: enough to notice, never a swarm. Scale is over the
        // pack's real size (12-14: a real butterfly or perch is too small to see from a game camera).
        static readonly Kind[] Kinds =
        {
            new Kind("Pike", Where.Water, 1, 0.9f, 0f, 1.1f),
            new Kind("Perch", Where.Water, 2, 0.7f, 0f, 1.6f),
            new Kind("Salmon", Where.Water, 1, 1.2f, 0f, 1.2f),
            new Kind("Crab", Where.Shore, 2, 0.5f, 0f, 1.8f),
            new Kind("Butterfly", Where.Field, 3, 1.3f, 1.2f, 2.6f),
            new Kind("Scorpion", Where.Plains, 1, 0.6f, 0f, 1.4f),
            new Kind("Snail", Where.Plains, 2, 0.06f, 0f, 2f),
        };

        const float Near = 8f, Range = 30f, Forget = 50f;
        int nextKind, logged;
        readonly List<Critter> live = new List<Critter>();
        readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
        float nextFill;

        // A world-space holder that never moves. This component sits on the host that follows the player
        // (AmbientLife), so critters must NOT be its children or they get dragged along with you.
        Transform holder;

        // Visits: how fast you are going, how long you have stood still, and who is visiting.
        const float MovingSpeed = 0.6f;
        Vector3 lastMe; bool haveLast;
        float speed, stillFor, waitBeforeVisit, visitCool;
        Critter visitor;
        int visitsLogged;

        private void Start()
        {
            if (NetworkBootstrap.IsHeadless) { enabled = false; return; }
            holder = new GameObject("Critters (world)").transform;
            foreach (Kind k in Kinds) prefabs[k.body] = Resources.Load<GameObject>("Animals/" + k.body);
        }

        private void Update()
        {
            Terrain terrain = Terrain.activeTerrain;
            Vector3 me = PlayerCharacter.Local != null ? PlayerCharacter.Local.transform.position : Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            if (terrain == null) return;
            bool below = DungeonLayout.Inside(me);
            Visits(terrain, me, below);

            // Left behind, or you went underground: put it away.
            for (int i = live.Count - 1; i >= 0; i--)
            {
                Critter c = live[i];
                if (c.t == null || below || Flat(c.t.position, me) > Forget)
                {
                    if (c.t != null) Destroy(c.t.gameObject);
                    if (c == visitor) visitor = null;
                    live.RemoveAt(i); continue;
                }
                Move(c, terrain, me);
            }
            if (below || Time.time < nextFill) return;
            nextFill = Time.time + 1.5f;
            // One new one at most per check, so they drift in rather than pop in. Each check starts at the
            // next kind, and a kind with no fitting ground here (fish, away from water) no longer blocks
            // the rest: before 12-14 the pike came first, found no water in the woods, and nothing spawned.
            for (int n = 0; n < Kinds.Length; n++)
            {
                Kind k = Kinds[(nextKind + n) % Kinds.Length];
                if (prefabs[k.body] == null || Count(k) >= k.max) continue;
                if (!Spot(k, terrain, me, out Vector3 p)) continue;
                Spawn(k, p);
                nextKind = (nextKind + n + 1) % Kinds.Length;
                break;
            }
        }

        int Count(Kind k)
        {
            int n = 0;
            foreach (Critter c in live) if (c.kind == k) n++;
            return n;
        }

        static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0; return Vector3.Distance(a, b); }

        /// <summary>Ground or water that suits it: deep enough to swim, the wet margin, land, or the Plains.</summary>
        static bool Fits(Where w, Terrain terrain, Vector3 p, out float y)
        {
            float h = terrain.SampleHeight(p) + terrain.transform.position.y;
            y = h;
            switch (w)
            {
                case Where.Water:
                    y = WorldLayout.WaterLevel - 0.35f;   // near the top, where you can see them
                    return h < WorldLayout.WaterLevel - 1.0f;
                case Where.Shore:
                    return h > WorldLayout.WaterLevel + 0.05f && h < WorldLayout.WaterLevel + 1.1f;
                case Where.Field:
                    return h > WorldLayout.WaterLevel + 1.5f && !Monolith.InSafeZone(p);
                default:
                    return p.x > WorldLayout.ForestEnd && h > WorldLayout.WaterLevel + 1.5f;
            }
        }

        bool Spot(Kind k, Terrain terrain, Vector3 me, out Vector3 p)
        {
            for (int tries = 0; tries < 10; tries++)
            {
                Vector2 r = Random.insideUnitCircle.normalized * Random.Range(Near, Range);
                p = me + new Vector3(r.x, 0, r.y);
                if (Fits(k.where, terrain, p, out float y)) { p.y = y + k.height; return true; }
            }
            p = default;
            return false;
        }

        Critter Spawn(Kind k, Vector3 p)
        {
            GameObject go = Instantiate(prefabs[k.body], p, Quaternion.Euler(0, Random.Range(0f, 360f), 0), holder);
            go.name = k.body;
            go.transform.localScale *= k.scale;
            if (logged++ < 12) Debug.Log($"[WaterRoad] critter {k.body} at {p.x:F0},{p.z:F0}");
            var c = new Critter { kind = k, t = go.transform, anim = go.GetComponentInChildren<Animator>(), goal = p, rest = Time.time + Random.Range(0f, 3f), bob = Random.value * 10f };
            live.Add(c);
            Play(c, "still");
            return c;
        }

        private void OnDestroy()
        {
            if (holder != null) Destroy(holder.gameObject);
        }

        static float Ground(Terrain terrain, Vector3 p) => terrain.SampleHeight(p) + terrain.transform.position.y;

        /// <summary>
        /// Stand still a few seconds and, from time to time, a butterfly (or a crab, near the water) comes
        /// over and looks you over for a while. Start moving and it goes back about its business: nothing
        /// tags along behind a running player.
        /// </summary>
        void Visits(Terrain terrain, Vector3 me, bool below)
        {
            float dt = Time.deltaTime;
            if (haveLast && dt > 0f)
            {
                float now = Flat(me, lastMe) / dt;
                if (now > 30f) now = 0f;   // a teleport or a stone recall, not running
                speed = Mathf.Lerp(speed, now, 1f - Mathf.Exp(-dt * 8f));
            }
            lastMe = me; haveLast = true;

            bool moving = speed > MovingSpeed;
            if (moving || below)
            {
                stillFor = 0f;
                if (visitor != null) EndVisit(terrain, me);
                return;
            }
            if (stillFor == 0f) waitBeforeVisit = Random.Range(4f, 10f);
            stillFor += dt;

            if (visitor != null)
            {
                if (Time.time > visitor.visitEnd) EndVisit(terrain, me);
                return;
            }
            if (stillFor < waitBeforeVisit || Time.time < visitCool) return;

            // Not while you stand in the river; crabs only by the water, butterflies anywhere on land.
            float myGround = Ground(terrain, me);
            if (myGround < WorldLayout.WaterLevel - 0.2f) { visitCool = Time.time + 5f; return; }
            bool shore = NearShore(terrain, me);
            string want = shore && Random.value < 0.6f ? "Crab" : "Butterfly";
            Critter c = FindOrCall(want, terrain, me);
            if (c == null && want == "Crab") c = FindOrCall("Butterfly", terrain, me);
            if (c == null) { visitCool = Time.time + 5f; return; }

            visitor = c;
            c.visiting = true;
            Vector3 away = c.t.position - me; away.y = 0;
            if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
            c.orbit = Mathf.Atan2(away.z, away.x);
            float travel = away.magnitude / (c.kind.speed * (c.kind.body == "Crab" ? 1.8f : 1f));
            c.visitEnd = Time.time + travel + (c.kind.body == "Crab" ? Random.Range(10f, 18f) : Random.Range(8f, 14f));
            c.goal = Visiting(c, terrain, me);
            c.rest = Time.time + Random.Range(2f, 4f);
            if (visitsLogged++ < 12) Debug.Log($"[WaterRoad] critter visit: {c.kind.body} comes over after {stillFor:F0} s still ({Flat(c.t.position, me):F1} m off)");
        }

        /// <summary>A critter of this kind already near you, or a new one called in from a little way off.</summary>
        Critter FindOrCall(string body, Terrain terrain, Vector3 me)
        {
            Critter best = null; float bestD = 22f;
            foreach (Critter c in live)
            {
                if (c.kind.body != body || c.t == null) continue;
                float d = Flat(c.t.position, me);
                if (d < bestD) { bestD = d; best = c; }
            }
            if (best != null) return best;
            Kind k = null;
            foreach (Kind kk in Kinds) if (kk.body == body) k = kk;
            if (k == null || prefabs[k.body] == null || Count(k) > k.max) return null;
            for (int tries = 0; tries < 12; tries++)
            {
                Vector2 r = Random.insideUnitCircle.normalized * Random.Range(5f, 10f);
                Vector3 p = me + new Vector3(r.x, 0, r.y);
                float h = Ground(terrain, p);
                bool ok = body == "Crab" ? h > WorldLayout.WaterLevel + 0.05f && h < WorldLayout.WaterLevel + 1.6f
                                         : h > WorldLayout.WaterLevel + 0.5f;   // safe zones too: a visitor is welcome there
                if (!ok) continue;
                p.y = h + k.height;
                return Spawn(k, p);
            }
            return null;
        }

        static bool NearShore(Terrain terrain, Vector3 me)
        {
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI / 8f;
                for (float d = 2f; d <= 8f; d += 3f)
                {
                    Vector3 p = me + new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                    if (Ground(terrain, p) < WorldLayout.WaterLevel + 0.3f) return true;
                }
            }
            return false;
        }

        /// <summary>Where a visitor wants to be right now: a butterfly circles about head height, a crab sits at your feet.</summary>
        static Vector3 Visiting(Critter c, Terrain terrain, Vector3 me)
        {
            if (c.kind.body == "Crab")
            {
                Vector3 g = me + new Vector3(Mathf.Cos(c.orbit), 0, Mathf.Sin(c.orbit)) * Random.Range(0.9f, 1.4f);
                g.y = Ground(terrain, g);
                return g;
            }
            Vector3 b = me + new Vector3(Mathf.Cos(c.orbit), 0, Mathf.Sin(c.orbit)) * 1.7f;
            b.y = Ground(terrain, b) + 1.5f;
            return b;
        }

        void EndVisit(Terrain terrain, Vector3 me)
        {
            Critter c = visitor;
            visitor = null;
            visitCool = Time.time + Random.Range(15f, 40f);
            if (c == null || c.t == null) return;
            if (visitsLogged++ < 12) Debug.Log($"[WaterRoad] critter visit ends: {c.kind.body} leaves ({(speed > MovingSpeed ? "you moved" : "done")}, {Flat(c.t.position, me):F1} m off)");
            c.visiting = false;
            // Off it goes, away from you, to somewhere that suits it (or just away, if nothing nearby does).
            Vector3 pos = c.t.position;
            Vector3 away = pos - me; away.y = 0;
            if (away.sqrMagnitude < 0.01f) away = Random.insideUnitSphere;
            away.y = 0; away.Normalize();
            c.goal = pos + away * 5f; c.goal.y = Ground(terrain, c.goal) + c.kind.height;
            for (int i = 0; i < 8; i++)
            {
                Vector2 r = Random.insideUnitCircle * 3f;
                Vector3 g = pos + away * Random.Range(5f, 9f) + new Vector3(r.x, 0, r.y);
                if (Fits(c.kind.where, terrain, g, out float gy)) { c.goal = new Vector3(g.x, gy + c.kind.height, g.z); break; }
            }
            c.rest = Time.time + Random.Range(1f, 3f);
        }

        void Move(Critter c, Terrain terrain, Vector3 me)
        {
            Vector3 pos = c.t.position;
            float pace = c.kind.speed;
            if (c.visiting)
            {
                if (c.kind.body == "Crab")
                {
                    pace *= 1.8f;
                    // Now and then a little sideways shuffle round your feet.
                    if (Time.time > c.rest) { c.orbit += Random.Range(-0.6f, 0.6f); c.goal = Visiting(c, terrain, me); c.rest = Time.time + Random.Range(2f, 4f); }
                }
                else
                {
                    c.orbit += Time.deltaTime * 0.55f;
                    c.goal = Visiting(c, terrain, me);
                    c.bob += Time.deltaTime * 3f;
                    c.goal.y += Mathf.Sin(c.bob) * 0.25f;
                }
            }
            Vector3 to = c.goal - pos; to.y = 0;
            if (c.visiting && to.magnitude < 0.15f) { Play(c, "still"); return; }
            if (to.magnitude < 0.15f)
            {
                if (Time.time < c.rest) { Play(c, "still"); return; }
                // A new little wander from here, somewhere that still suits it.
                for (int i = 0; i < 6; i++)
                {
                    Vector2 r = Random.insideUnitCircle * (c.kind.where == Where.Field ? 6f : c.kind.where == Where.Water ? 5f : 2.5f);
                    Vector3 g = pos + new Vector3(r.x, 0, r.y);
                    if (Fits(c.kind.where, terrain, g, out float gy)) { c.goal = new Vector3(g.x, gy + c.kind.height, g.z); break; }
                }
                c.rest = Time.time + (c.kind.where == Where.Field ? Random.Range(0.5f, 2f) : Random.Range(2f, 7f));
                return;
            }
            Play(c, "move");
            Vector3 step = to.normalized * pace * Time.deltaTime;
            if (step.sqrMagnitude > to.sqrMagnitude) step = to;
            Vector3 next = pos + step;
            if (c.kind.where == Where.Water) next.y = c.goal.y;
            else if (c.visiting && c.kind.where == Where.Field)
                next.y = Mathf.MoveTowards(pos.y, c.goal.y, 1.5f * Time.deltaTime);
            else
            {
                float gy = terrain.SampleHeight(next) + terrain.transform.position.y;
                c.bob += Time.deltaTime * 3f;
                next.y = gy + c.kind.height + (c.kind.where == Where.Field ? Mathf.Sin(c.bob) * 0.25f : 0f);
            }
            c.t.position = next;
            // Crabs go sideways; everything else faces where it is going.
            Vector3 face = c.kind.body == "Crab" ? Vector3.Cross(Vector3.up, to.normalized) : to.normalized;
            if (face.sqrMagnitude > 0.001f)
                c.t.rotation = Quaternion.RotateTowards(c.t.rotation, Quaternion.LookRotation(face), 240f * Time.deltaTime);
        }

        static readonly string[] Moving = { "Swim", "Fly", "Walk", "Run", "Idle" };
        static readonly string[] Still = { "Idle", "Swim", "Fly", "Eat", "Walk" };

        static void Play(Critter c, string what)
        {
            if (c.anim == null || c.loop == what) return;
            c.loop = what;
            foreach (string s in what == "move" ? Moving : Still)
            {
                int h = Animator.StringToHash(s);
                if (c.anim.HasState(0, h)) { c.anim.CrossFadeInFixedTime(h, 0.2f, 0); return; }
            }
        }
    }
}
