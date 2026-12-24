using System.Collections.Generic;
using FishNet.Object;
using UnityEngine;
using WaterRoad.World;

namespace WaterRoad.Combat
{
    public enum BlowKind : byte { Bare, Weapon, Shot, Kick }

    /// <summary>Which hand: the main one, the off hand on its own beat, or both at once (Both is the main hand's blow,
    /// Second the off hand's in the same swing).</summary>
    public enum BlowHand : byte { Main, Off, Both, Second }

    public enum BlowOutcome : byte { Miss, Dodge, Parry, Block, Hit, Crit }

    /// <summary>What leaves the hand of someone who fights from a distance.</summary>
    public enum Missile { None, Arrow, Spear, Ember }

    /// <summary>
    /// Client: every blow from the moment it starts to the moment it lands (12-24). The server settles a swing at once
    /// and says how it came out (Combatant.RpcBlow); the attacker's body starts the swing and answers how long the
    /// weapon needs to arrive. The guard goes up just before that, and on it come the flinch or the fall, the number,
    /// the sparks and the short freeze that gives a hit its weight. Until then the damage is held back from the
    /// bars (Vitals.Hold). Nothing here changes who hits whom, how hard or how often.
    /// </summary>
    [DefaultExecutionOrder(-50)]   // before the HUD reads the health it shows
    public sealed class Blows : MonoBehaviour
    {
        const float GuardLead = 0.2f, DodgeLead = 0.3f;     // a block or a parry is up this long before contact
        const float Pause = 0.07f, BigPause = 0.13f;
        const float ShowWithin = 60f;                       // past this the swing still plays, but nobody can see it land

        sealed class Blow
        {
            public Combatant a, d;
            public Vitals v;
            public NetworkObject by;
            public BlowOutcome outcome;
            public BlowKind kind;
            public int taken;
            public float lands;
            public bool guarded;
            public Transform flying;
            public Vector3 from;
            public float leaves;
        }

        static Blows instance;
        readonly List<Blow> air = new List<Blow>();
        readonly Dictionary<Combatant, float> lastLands = new Dictionary<Combatant, float>();
        static readonly Dictionary<Missile, Material> stuffs = new Dictionary<Missile, Material>();

        /// <summary>Tests (the bot script's client): write every blow and when it landed to the log.</summary>
        public static bool Log;

        public static BlowOutcome Outcome(string s) => s switch
        {
            "hit" => BlowOutcome.Hit,
            "crit" => BlowOutcome.Crit,
            "block" => BlowOutcome.Block,
            "parry" => BlowOutcome.Parry,
            "dodge" => BlowOutcome.Dodge,
            _ => BlowOutcome.Miss,
        };

        public static void Show(Combatant a, Combatant d, BlowKind kind, BlowHand hand, BlowOutcome outcome, int taken)
        {
            if (instance == null) instance = new GameObject("Blows").AddComponent<Blows>();
            instance.Add(a, d, kind, hand, outcome, taken);
        }

        void Add(Combatant a, Combatant d, BlowKind kind, BlowHand hand, BlowOutcome outcome, int taken)
        {
            float now = Time.time;
            Missile missile = Missile.None;
            float wait;
            if (hand == BlowHand.Second && lastLands.TryGetValue(a, out float main) && main > now) wait = main - now + 0.06f;   // the other blade of the same swing
            else wait = Swing(a, kind, hand, out missile);

            var b = new Blow { a = a, d = d, v = d != null ? d.Vitals : null, by = a.NetworkObject, kind = kind, outcome = outcome, taken = taken, leaves = now + wait };
            if (d != null && missile != Missile.None)
            {
                float far = Vector3.Distance(a.transform.position, d.transform.position);
                wait += far / Speed(missile);
            }
            Camera cam = Camera.main;
            bool seen = d != null && cam != null && (cam.transform.position - d.transform.position).sqrMagnitude < ShowWithin * ShowWithin;
            b.lands = seen ? now + wait : now;
            if (hand != BlowHand.Second) lastLands[a] = b.lands;
            if (lastLands.Count > 200) lastLands.Clear();
            if (b.v == null) return;
            if (seen && missile != Missile.None) b.flying = Make(missile);
            b.v.Hold(taken);
            if (Log) Debug.Log($"[WaterRoad] blow {a.DisplayName} -> {d.DisplayName}: {kind} {hand} {outcome} {taken}, lands in {wait:F2} s");
            if (seen) air.Add(b);
            else Land(b, false);
        }

        static float Swing(Combatant a, BlowKind kind, BlowHand hand, out Missile missile)
        {
            missile = Missile.None;
            if (a.Pc != null)
            {
                if (a.Pc.Person == null) return 0f;
                if (kind == BlowKind.Shot) missile = Missile.Arrow;
                return a.Pc.Person.Strike(kind, hand);
            }
            NpcVisual nv = a.Npc != null ? a.Npc.GetComponent<NpcVisual>() : null;
            return nv != null ? nv.Strike(kind, hand, out missile) : 0f;
        }

        void Update()
        {
            float now = Time.time;
            for (int i = air.Count - 1; i >= 0; i--)
            {
                Blow b = air[i];
                if (b.d == null || b.v == null)
                {
                    if (b.flying != null) Destroy(b.flying.gameObject);
                    air.RemoveAt(i);
                    continue;
                }
                if (b.flying != null) Fly(b, now);
                if (!b.guarded && now >= b.lands - (b.outcome == BlowOutcome.Dodge ? DodgeLead : GuardLead))
                {
                    b.guarded = true;
                    if (b.outcome == BlowOutcome.Block || b.outcome == BlowOutcome.Parry || b.outcome == BlowOutcome.Dodge)
                    {
                        if (Person(b.d) is PersonBody p) p.Defend(b.outcome);
                        else if (Creature(b.d) is NpcVisual n) n.Defend(b.outcome, From(b));
                    }
                }
                if (now < b.lands) continue;
                air.RemoveAt(i);
                Land(b, true);
            }
        }

        static Vector3 From(Blow b) => b.a != null ? b.a.transform.position : b.d.transform.position + b.d.transform.forward;

        /// <summary>The weapon is there: give back the damage, and let everything that shows it happen at once.</summary>
        void Land(Blow b, bool seen)
        {
            if (b.flying != null) Destroy(b.flying.gameObject);
            b.v.Release(b.taken);
            if (b.taken > 0) Vitals.Pop(b.v, -b.taken, b.by);
            bool hit = b.outcome == BlowOutcome.Hit || b.outcome == BlowOutcome.Crit;
            bool killed = b.v.ShownDead && b.taken > 0;
            float share = b.taken / (float)Mathf.Max(1, b.v.MaxHealth.Value);
            PersonBody person = Person(b.d);
            NpcVisual creature = person == null ? Creature(b.d) : null;
            if (hit && b.taken > 0)
            {
                bool crit = b.outcome == BlowOutcome.Crit;
                if (person != null) person.Struck(share, crit, From(b), killed);
                else if (creature != null) creature.Struck(share, crit, From(b), killed);
                if (seen)
                {
                    float pause = crit || killed ? BigPause : Pause;
                    if (b.kind != BlowKind.Shot) Freeze(b.a, pause);
                    Freeze(b.d, pause);
                }
            }
            if (!seen) return;
            if (hit && b.taken > 0) Sparks(b, b.outcome == BlowOutcome.Crit ? 14 : 6, Warm);
            else if (b.outcome == BlowOutcome.Parry) { Sparks(b, 14, Steel); if (b.kind != BlowKind.Shot) Freeze(b.a, 0.05f); }
            else if (b.outcome == BlowOutcome.Block) { Sparks(b, 8, Steel); if (b.kind != BlowKind.Shot) Freeze(b.a, 0.05f); }
        }

        static void Freeze(Combatant c, float seconds)
        {
            if (Person(c) is PersonBody p) p.Freeze(seconds);
            else if (Creature(c) is NpcVisual n) n.Freeze(seconds);
        }

        static PersonBody Person(Combatant c)
        {
            if (c == null) return null;
            if (c.Pc != null) return c.Pc.Person;
            NpcVisual n = Creature(c);
            return n != null ? n.Person : null;
        }

        static NpcVisual Creature(Combatant c) => c != null && c.Npc != null ? c.Npc.GetComponent<NpcVisual>() : null;

        // ---- Sparks where it lands ----

        static readonly Color32 Warm = new Color32(0xE8, 0xB8, 0x7A, 255), Steel = new Color32(0xFF, 0xE2, 0xA0, 255);

        static void Sparks(Blow b, int count, Color32 colour)
        {
            SpellFx fx = SpellFx.Instance;
            if (fx == null) return;
            Bounds body = SpellFx.BodyBounds(b.d.transform);
            Vector3 to = From(b) - b.d.transform.position; to.y = 0f;
            Vector3 dir = to.sqrMagnitude > 0.01f ? to.normalized : b.d.transform.forward;
            Vector3 at = new Vector3(b.d.transform.position.x, Mathf.Lerp(body.min.y, body.max.y, 0.68f), b.d.transform.position.z)
                + dir * Mathf.Clamp(Mathf.Min(body.extents.x, body.extents.z), 0.15f, 0.6f);
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            for (int i = SpellFx.Count(count); i > 0; i--)
                SpellFx.Emit(fx.Sparks, at + Random.insideUnitSphere * 0.05f,
                    dir * Random.Range(0.3f, 1.8f) + side * Random.Range(-2.2f, 2.2f) + Vector3.up * Random.Range(0.2f, 2.4f),
                    Random.Range(0.02f, 0.045f), Random.Range(0.14f, 0.32f), colour);
        }

        // ---- What flies ----

        static float Speed(Missile m) => m == Missile.Arrow ? 45f : m == Missile.Spear ? 26f : 22f;

        void Fly(Blow b, float now)
        {
            if (now < b.leaves) return;
            if (!b.flying.gameObject.activeSelf)
            {
                b.flying.gameObject.SetActive(true);
                Transform hand = Person(b.a) is PersonBody p && p.Human != null ? p.Hand(true) : null;
                b.from = hand != null ? hand.position : b.a != null ? b.a.transform.position + Vector3.up * 1.4f : b.d.transform.position + Vector3.up * 1.4f;
            }
            // Ones that miss go past the shoulder.
            Vector3 to = b.d.transform.position + Vector3.up * 1.1f;
            if (b.outcome == BlowOutcome.Miss || b.outcome == BlowOutcome.Dodge) to += Vector3.Cross(Vector3.up, (to - b.from).normalized) * 0.6f + Vector3.up * 0.2f;
            float k = Mathf.Clamp01((now - b.leaves) / Mathf.Max(0.02f, b.lands - b.leaves));
            float arc = Vector3.Distance(b.from, to) * 0.03f;
            Vector3 At(float t) => Vector3.Lerp(b.from, to, t) + Vector3.up * (4f * arc * t * (1f - t));
            b.flying.position = At(k);
            Vector3 dir = At(Mathf.Min(1f, k + 0.05f)) - At(Mathf.Max(0f, k - 0.05f));
            if (dir.sqrMagnitude > 1e-6f) b.flying.rotation = Quaternion.LookRotation(dir);
        }

        static Transform Make(Missile m)
        {
            var root = new GameObject("Missile " + m).transform;
            if (m == Missile.Ember) Part(root, PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.11f, RebornWear.Eye());
            else
            {
                float len = m == Missile.Spear ? 1.5f : 0.7f, thick = m == Missile.Spear ? 0.034f : 0.016f;
                Part(root, PrimitiveType.Cube, Vector3.zero, new Vector3(thick, thick, len), Stuff(Missile.Arrow, new Color32(0x6B, 0x4A, 0x32, 255)));
                Part(root, PrimitiveType.Cube, Vector3.forward * (len * 0.5f), new Vector3(thick * 1.9f, thick * 0.8f, len * 0.13f), Stuff(Missile.Spear, new Color32(0x8C, 0x8A, 0x82, 255)));
            }
            root.gameObject.SetActive(false);
            return root;
        }

        static Material Stuff(Missile key, Color c)
        {
            if (!stuffs.TryGetValue(key, out Material m) || m == null) stuffs[key] = m = Look.Make(c, 0.2f, Look.Kind.Person);
            return m;
        }

        static void Part(Transform root, PrimitiveType t, Vector3 at, Vector3 size, Material m)
        {
            GameObject go = GameObject.CreatePrimitive(t);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(root, false);
            go.transform.localPosition = at;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = m;
        }
    }
}
