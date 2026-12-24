using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WaterRoad.Combat;
using WaterRoad.Data;
using WaterRoad.Net;
using WaterRoad.World;

namespace WaterRoad.Server
{
    /// <summary>
    /// Other people out in the Waking Meadow (Bruce 12-23): newcomers like you, each on their own patch, bringing down
    /// boars, deer and rabbits with whatever the kit gave them, and sitting down to get their breath back between
    /// fights. They are friendly, can't be fought and don't die (the last point of health stays). They leave alone
    /// anything a player is fighting, Ruth's lesson and the wolves, and they stand idle while nobody is near.
    /// </summary>
    public sealed partial class GameServer
    {
        const string FolkId = "companion_hunter";   // "companion...": beasts fight back when one of these hits them (Npc.AddHate)
        const float FolkReach = 26f, FolkAwake = 110f;

        sealed class MeadowPerson
        {
            public string name, wears;
            public Vector2 at;
            public Npc npc;
            public Combatant foe;
            public float restUntil, nextLook, nextWord, foeSince;
        }

        // Each between two or three herds (WorldBuilder.Meadow.cs), and off the two that Ruth's hunt starts with.
        static readonly MeadowPerson[] Folk =
        {
            new MeadowPerson { name = "Quintus", wears = "sharpened_stick|cloth_shirt|cloth_wraps", at = new Vector2(238, 566) },
            new MeadowPerson { name = "Marjorie", wears = "sharpened_stick|cloth_shirt|cloth_pants|cloth_wraps", at = new Vector2(258, 506) },
            new MeadowPerson { name = "Ansa", wears = "sharpened_stick|cloth_pants", at = new Vector2(186, 634) },
            new MeadowPerson { name = "Delroy", wears = "sharpened_stick|cloth_shirt|cloth_pants", at = new Vector2(300, 600) },
            new MeadowPerson { name = "Ilka", wears = "sharpened_stick|cloth_shirt|cloth_pants|cloth_wraps", at = new Vector2(128, 598) },
        };

        static readonly string[] FolkWords =
        {
            "\"Stand still, will you? Just stand still!\"",
            "\"I was a dentist!\" The stick comes down. \"I was a dentist!\"",
            "\"That's two. That's two and I still don't know what day it is.\"",
            "\"Mind that one, it kicks.\"",
            "\"She said three of each. Three of each and then what?\"",
            "\"You get used to it. That's what frightens me.\"",
        };

        float nextFolkTick;

        void MeadowFolkTick()
        {
            if (Time.time < nextFolkTick) return;
            nextFolkTick = Time.time + 2f;
            foreach (MeadowPerson p in Folk)
            {
                if (p.npc != null && p.npc.IsServerInitialized) continue;
                if (!SomebodyNear(p.at, FolkAwake)) continue;
                EnemyDef def = data.Enemy(FolkId);
                if (def == null) return;
                float y = Water.GroundY(new Vector3(p.at.x, 0f, p.at.y));
                if (float.IsNegativeInfinity(y) || !UnityEngine.AI.NavMesh.SamplePosition(new Vector3(p.at.x, y, p.at.y), out var hit, 6f, Water.LandMask)) continue;
                Npc n = SpawnNpc(def, 2, hit.position, null, null, p.name);
                n.Form.Value = "companion";
                n.Carried.Value = p.wears;
                n.Vitals.Floor = 1;
                MeadowPerson me = p;
                n.Brain = x => FolkBrain(me);
                p.npc = n;
                p.foe = null;
                p.restUntil = Time.time + Random.Range(1f, 5f);
                Log($"{p.name} is out in the meadow at ({hit.position.x:F0},{hit.position.z:F0})");
            }
        }

        bool SomebodyNear(Vector2 at, float within)
        {
            foreach (Session s in Playing)
                if (s.Player != null && (new Vector2(s.Player.transform.position.x, s.Player.transform.position.z) - at).sqrMagnitude < within * within) return true;
            return false;
        }

        bool FolkBrain(MeadowPerson p)
        {
            Npc me = p.npc;
            if (me == null) return true;
            Combatant mine = me.Combatant;
            float t = Time.time;
            if (p.foe != null && (!FolkMay(p.foe.Npc, mine) || t - p.foeSince > 45f))
            {
                p.foe = null;
                mine.SetTarget(null);
                me.CompanionStop();
                p.restUntil = t + Random.Range(7f, 16f);
            }
            if (p.foe == null)
            {
                if (me.Vitals.Health.Value < me.Vitals.MaxHealth.Value) me.Vitals.Health.Value++;   // like regeneration: Heal would throw up a +1 every tick
                Vector3 home = new Vector3(p.at.x, me.transform.position.y, p.at.y);
                if (t < p.restUntil)
                {
                    if (!me.CompanionMoving && !me.Vitals.InCombat.Value && !me.Vitals.Sitting.Value) me.Vitals.SetSitting(true);
                    return true;
                }
                if (t < p.nextLook) return true;
                p.nextLook = t + 1.5f;
                if (me.Vitals.Sitting.Value) me.Vitals.SetSitting(false);
                if (!SomebodyNear(p.at, FolkAwake)) return true;
                Npc best = null; float bd = float.MaxValue;
                foreach (Npc n in Npc.All)
                {
                    if (!FolkMay(n, mine) || Flat(n.transform.position - home) > FolkReach) continue;
                    float d = Flat(n.transform.position - me.transform.position) + Random.Range(0f, 8f);
                    if (d < bd) { bd = d; best = n; }
                }
                if (best == null)
                {
                    if (Flat(me.transform.position - home) > 4f) me.CompanionGo(home, me.Def.walkSpeed, 1f);
                    return true;
                }
                p.foe = best.Combatant;
                p.foeSince = t;
                FolkSay(p);
            }
            if (mine.TargetCombatant != p.foe) mine.Engage(p.foe);
            float reach = mine.Gear.Range - 0.4f;
            if (mine.DistanceTo(p.foe) > reach) me.CompanionGo(p.foe.transform.position, me.Def.runSpeed, Mathf.Max(1f, reach - 0.4f));
            else { me.CompanionStop(); me.CompanionFace(p.foe.transform.position); }
            return true;
        }

        /// <summary>A plain beast of the meadow, alive, that nobody else is fighting.</summary>
        static bool FolkMay(Npc n, Combatant mine)
        {
            if (n == null || n.Def == null || !n.Def.animal || n.Brain != null || n.Combatant == null || !n.Combatant.Alive) return false;
            if (n.Def.id != "feral_boar" && n.Def.id != "deer" && n.Def.id != "rabbit") return false;
            if (n.Mind == Npc.State.Returning || n.Mind == Npc.State.Dead) return false;
            foreach (Combatant c in n.Haters) if (c != null && c != mine) return false;
            return n.Combatant.TargetCombatant == null || n.Combatant.TargetCombatant == mine;
        }

        void FolkSay(MeadowPerson p)
        {
            if (Time.time < p.nextWord || Random.value > 0.5f) return;
            p.nextWord = Time.time + Random.Range(45f, 90f);
            string line = FolkWords[Random.Range(0, FolkWords.Length)];
            foreach (Session o in Playing)
                if (o.Player != null && (o.Player.transform.position - p.npc.transform.position).sqrMagnitude < 18f * 18f) Tell(o, $"{p.name}: {line}", ChatKind.Say);
        }
    }
}
