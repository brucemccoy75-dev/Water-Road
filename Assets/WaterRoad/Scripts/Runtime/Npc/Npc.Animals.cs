using FishNet.Object;
using UnityEngine;
using UnityEngine.AI;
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

        /// <summary>One of the meadow's wolves: hunts the newcomers' animals too, and only growls at people until one hits it.</summary>
        public bool WildHunter => Spawner != null && Spawner.wildHunters;

        /// <summary>The one a pack follows: the first of its spawner's still alive (itself, for the leader).</summary>
        Npc PackLeader()
        {
            foreach (Npc n in All)
                if (n.Spawner == Spawner && n.Mind != State.Dead) return n;
            return this;
        }

        /// <summary>Walking the beat behind the leader: a few steps back and to one side, each its own place. False
        /// when this one leads (or the leader is busy with a kill), so it walks the beat itself.</summary>
        bool KeepWithPack()
        {
            Npc lead = PackLeader();
            if (lead == this || lead.Mind != State.Idle) return false;
            Home = lead.Home;   // leashes and comes back to where the pack is, not where it was born
            patrolAt = lead.patrolAt;
            int place = 0;
            foreach (Npc n in All)
            {
                if (n == this) break;
                if (n != lead && n.Spawner == Spawner && n.Mind != State.Dead) place++;
            }
            float side = place % 2 == 0 ? 1f : -1f;
            Vector3 spot = lead.transform.position - lead.transform.forward * (3f + place * 1.5f) + lead.transform.right * (side * 2.5f);
            float off = (transform.position - spot).sqrMagnitude;
            if (off < 2f * 2f) return true;
            agent.speed = off > 12f * 12f ? Def.runSpeed * 0.8f : Def.walkSpeed * 1.25f;   // left behind: a lope to catch up
            if (NavMesh.SamplePosition(spot, out NavMeshHit h, 3f, Mask) && !Monolith.InSafeZone(h.position)) agent.SetDestination(h.position);
            return true;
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
                if (n == this || n.Mind == State.Dead || n.Mind == State.Returning || n.Calm && !WildHunter || !Feud(Def, n.Def)) continue;
                if (n.Brain != null || n.IsCompanion) continue;   // somebody's lesson (Ruth's tutorial boar), or somebody's friend
                if (n.Def.waterOnly || Monolith.InSafeZone(n.transform.position)) continue;
                float d = (n.transform.position - transform.position).sqrMagnitude;
                if (d < bestD) { bestD = d; best = n; }
            }
            if (best == null) return false;
            Debug.Log($"[WaterRoad] hunt: {DisplayName} L{Level.Value} ({(Spawner != null ? Spawner.name : "loose")}) goes for {best.DisplayName} L{best.Level.Value} at {best.transform.position:F0}");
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
