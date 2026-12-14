using FishNet.Object;
using UnityEngine;
using WaterRoad.Combat;
using WaterRoad.Data;
using WaterRoad.World;

namespace WaterRoad
{
    /// <summary>
    /// Beasts among themselves (Bruce 12-13): wolves go for any other kind of animal they come
    /// across, and the two fight to the death (no fleeing, no howling off). Wolves also Howl once a
    /// fight, and every wolf close by hits harder for a while. Server only, apart from the howl's
    /// animation.
    /// </summary>
    public sealed partial class Npc
    {
        /// <summary>How far a hunting wolf picks up prey (m); wider than it notices people.</summary>
        public const float ScentRange = 24f;
        /// <summary>Pack Howl: wolves within this many metres of the howler hit this much harder for this long.</summary>
        public const float HowlRadius = 18f, HowlBonus = 0.2f, HowlSeconds = 15f;

        bool howled;
        float nextHunt;

        /// <summary>Two kinds of beast that fight when they meet: one hunts animals, the other is one, and not the same kind.</summary>
        public static bool Feud(EnemyDef a, EnemyDef b) =>
            a != null && b != null && a.animal && b.animal && a.group != b.group && (a.huntsAnimals || b.huntsAnimals);

        /// <summary>Locked in a fight with another beast: no running away from that.</summary>
        bool Feuding
        {
            get
            {
                foreach (var kv in hate) if (kv.Key != null && !kv.Key.IsPlayer) return true;
                return false;
            }
        }

        /// <summary>Fed: a wolf that has just made a kill leaves the herds alone for a minute or two.</summary>
        void Sated() => nextHunt = Mathf.Max(nextHunt, Time.time + Random.Range(60f, 120f));

        /// <summary>An idle hunter looks for prey every couple of seconds and goes for the nearest. True if it started a hunt.</summary>
        bool Hunt()
        {
            if (!Def.huntsAnimals || Calm || Master != null || walkingHome || Time.time < nextHunt) return false;
            nextHunt = Time.time + 2f;
            if (Monolith.InSafeZone(transform.position)) return false;
            Npc best = null; float bestD = ScentRange * ScentRange;
            foreach (Npc n in All)
            {
                if (n == this || n.Mind == State.Dead || n.Mind == State.Returning || n.Calm || !Feud(Def, n.Def)) continue;
                if (n.Def.waterOnly || Monolith.InSafeZone(n.transform.position)) continue;
                float d = (n.transform.position - transform.position).sqrMagnitude;
                if (d < bestD) { bestD = d; best = n; }
            }
            if (best == null) return false;
            AddHate(best.Combatant, 1f);
            best.AddHate(Combatant, 1f);   // it knows at once: no free first bites
            return true;
        }

        /// <summary>Pack Howl: once a fight, the wolf throws its head back and the pack's blood rises.</summary>
        void Howl(Combatant target)
        {
            howled = true;
            int n = 0;
            foreach (Npc k in All)
            {
                if (k.Mind == State.Dead || k.Def == null || k.Def.group != Def.group) continue;
                if ((k.transform.position - transform.position).sqrMagnitude > HowlRadius * HowlRadius) continue;
                k.Fx.Add(EffectIds.Howl, HowlBonus, HowlSeconds);
                n++;
            }
            RpcAct("howl");
            foreach (var kv in hate)
                if (kv.Key != null) CombatEvents.Tell?.Invoke(kv.Key, n > 1 ? $"{TheName} howls, and the pack's blood rises!" : $"{TheName} howls!");
            Debug.Log($"[WaterRoad] howl: {DisplayName} L{Level.Value} lifts {n} wolves");
        }

        /// <summary>Every client: play a one-off action on the body (the howl).</summary>
        [ObserversRpc]
        void RpcAct(string what)
        {
            var nv = GetComponent<NpcVisual>();
            if (nv != null) nv.Act(what);
        }
    }
}
