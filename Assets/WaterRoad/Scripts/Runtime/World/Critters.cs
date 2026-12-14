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

        private void Start()
        {
            if (NetworkBootstrap.IsHeadless) { enabled = false; return; }
            foreach (Kind k in Kinds) prefabs[k.body] = Resources.Load<GameObject>("Animals/" + k.body);
        }

        private void Update()
        {
            Terrain terrain = Terrain.activeTerrain;
            Vector3 me = PlayerCharacter.Local != null ? PlayerCharacter.Local.transform.position : Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            if (terrain == null) return;
            bool below = DungeonLayout.Inside(me);

            // Left behind, or you went underground: put it away.
            for (int i = live.Count - 1; i >= 0; i--)
            {
                Critter c = live[i];
                if (c.t == null || below || Flat(c.t.position, me) > Forget) { if (c.t != null) Destroy(c.t.gameObject); live.RemoveAt(i); continue; }
                Move(c, terrain);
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

        void Spawn(Kind k, Vector3 p)
        {
            GameObject go = Instantiate(prefabs[k.body], p, Quaternion.Euler(0, Random.Range(0f, 360f), 0), transform);
            go.name = k.body;
            go.transform.localScale *= k.scale;
            if (logged++ < 12) Debug.Log($"[WaterRoad] critter {k.body} at {p.x:F0},{p.z:F0}");
            var c = new Critter { kind = k, t = go.transform, anim = go.GetComponentInChildren<Animator>(), goal = p, rest = Time.time + Random.Range(0f, 3f), bob = Random.value * 10f };
            live.Add(c);
            Play(c, "still");
        }

        void Move(Critter c, Terrain terrain)
        {
            Vector3 pos = c.t.position;
            Vector3 to = c.goal - pos; to.y = 0;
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
            Vector3 step = to.normalized * c.kind.speed * Time.deltaTime;
            if (step.sqrMagnitude > to.sqrMagnitude) step = to;
            Vector3 next = pos + step;
            if (c.kind.where == Where.Water) next.y = c.goal.y;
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
