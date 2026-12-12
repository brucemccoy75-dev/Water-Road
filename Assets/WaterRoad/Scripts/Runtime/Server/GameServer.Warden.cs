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
    /// Milestone 8: the Warden, the group boss at the broken site, in three phases.
    ///   1 (100-60%): heavy sweeps on the tank; every 20 s it winds up Sample Beam (3 s) on a random
    ///     non-tank, which hits hard unless an Electronics control (snare or stun) interrupts it.
    ///   2 (60-30%): the pods crack and release 2 Husks every 30 s.
    ///   3 (under 30%): Recall Protocol (4 s): if not interrupted it heals 15% and every Husk fully.
    ///     It also attacks 25% faster.
    /// Immune to stun, root, slow, poison and bleed (a stun or snare only breaks a wind-up); weak to shock.
    /// A wipe resets it through the normal leash; it respawns about every 30 minutes.
    /// </summary>
    public sealed partial class GameServer
    {
        public const string WardenId = "warden";

        sealed class WardenState
        {
            public int phase = 1;
            public float baseDelay;
            public float nextBeam, nextPods, nextRecall, nextSweep;
            public string windup;          // "beam" / "recall" / null
            public float windupEnds;
            public Combatant beamTarget;
            public readonly List<Npc> adds = new List<Npc>();
        }

        readonly Dictionary<Npc, WardenState> wardens = new Dictionary<Npc, WardenState>();

        void WardenTick()
        {
            foreach (Npc n in Npc.All)
                if (n != null && n.Brain == null && n.DefId.Value == WardenId)
                {
                    var st = new WardenState { baseDelay = n.Combatant.Gear.Delay };
                    wardens[n] = st;
                    n.Brain = npc => WardenBrain(npc, st);
                }
            foreach (Npc dead in wardens.Keys.Where(k => k == null).ToList()) wardens.Remove(dead);
        }

        bool WardenBrain(Npc w, WardenState st)
        {
            if (w.Mind == Npc.State.Dead) { ClearAdds(st); return false; }
            if (w.Mind != Npc.State.Engaged)
            {
                if (st.phase != 1) Log($"warden disengages at {w.Vitals.HealthFraction:P0}");
                if (st.phase != 1 || st.adds.Count > 0 || st.windup != null) ResetWarden(w, st);
                return false;
            }

            float t = Time.time;
            float frac = w.Vitals.HealthFraction;
            int phase = frac > 0.6f ? 1 : frac > 0.3f ? 2 : 3;
            if (phase != st.phase)
            {
                st.phase = phase;
                Log($"warden phase {phase} at {frac:P0}");
                if (phase == 2) { WardenSay(w, "Panels slide open along the Warden's flanks. Somewhere behind it, pods begin to crack."); st.nextPods = t + 2f; }
                if (phase == 3)
                {
                    WardenSay(w, "The Warden's lens flares white. It moves faster now, and a calm voice says: \"Recall protocol available.\"");
                    w.Combatant.Gear.Delay = st.baseDelay * 0.8f;
                    st.nextRecall = t + 4f;
                }
            }
            if (st.nextBeam == 0) { st.nextBeam = t + 12f; st.nextSweep = t + 6f; }
            st.adds.RemoveAll(a => a == null || a.Mind == Npc.State.Dead);

            // A wind-up in progress: hold still, then resolve.
            if (st.windup != null)
            {
                w.Combatant.Attacking.Value = false;
                if (t < st.windupEnds) return true;
                ResolveWindup(w, st);
                w.Combatant.Attacking.Value = true;
                return false;
            }

            Combatant tank = w.Combatant.TargetCombatant;
            if (t >= st.nextSweep && tank != null)
            {
                st.nextSweep = t + 10f;
                Sweep(w);
            }
            if (phase == 1 && t >= st.nextBeam)
            {
                st.nextBeam = t + 20f;
                var others = w.Hate.Keys.Where(c => c != null && c.Alive && c.IsPlayer && c != tank
                    && (c.transform.position - w.transform.position).sqrMagnitude < 40f * 40f).ToList();
                Combatant victim = others.Count > 0 ? others[Random.Range(0, others.Count)] : null;
                if (victim != null) StartWindup(w, st, "beam", 3f, victim);
            }
            if (phase >= 2 && t >= st.nextPods)
            {
                st.nextPods = t + 35f;
                ReleasePods(w, st);
            }
            if (phase == 3 && t >= st.nextRecall)
            {
                st.nextRecall = t + 22f;
                StartWindup(w, st, "recall", 4f, null);
            }
            return false;
        }

        void StartWindup(Npc w, WardenState st, string kind, float seconds, Combatant target)
        {
            st.windup = kind;
            st.windupEnds = Time.time + seconds;
            st.beamTarget = target;
            w.Fx.Add(kind == "beam" ? EffectIds.WindupBeam : EffectIds.WindupRecall, 1f, seconds);
            if (kind == "beam")
            {
                string who = DisplayName(target.gameObject);
                WardenSay(w, $"The Warden turns its lens on {who}. Sample Beam in 3 seconds. (Snare or stun it to interrupt!)");
                Session ts = SessionOf(target);
                if (ts != null) ts.Actions.TargetToast(ts.Conn, "The Warden is aiming at YOU");
            }
            else WardenSay(w, "The Warden folds in on itself: Recall Protocol in 4 seconds. (Snare or stun it to interrupt!)");
            Log($"warden windup {kind}{(target != null ? " on " + DisplayName(target.gameObject) : "")}");
        }

        void ResolveWindup(Npc w, WardenState st)
        {
            string kind = st.windup;
            st.windup = null;
            if (kind == "beam")
            {
                Combatant c = st.beamTarget;
                if (c != null && c.Alive && (c.transform.position - w.transform.position).sqrMagnitude < 45f * 45f)
                {
                    int dmg = Mathf.RoundToInt(c.Vitals.MaxHealth.Value * 0.35f);
                    c.Vitals.TakeDamage(dmg, w.gameObject);
                    WardenSay(w, $"The Sample Beam burns through {DisplayName(c.gameObject)} for {dmg}.");
                    Log($"warden beam hits {DisplayName(c.gameObject)} for {dmg}");
                }
            }
            else if (kind == "recall")
            {
                int heal = Mathf.RoundToInt(w.Vitals.MaxHealth.Value * 0.15f);
                w.Vitals.Heal(heal);
                foreach (Npc a in st.adds) if (a != null && a.Mind != Npc.State.Dead) a.Vitals.Heal(99999);
                WardenSay(w, "Recall Protocol completes. The Warden's plating knits back together, and the Husks straighten up, whole again.");
                Log($"warden recall heals {heal}");
            }
        }

        /// <summary>A stun or snare from Electronics breaks a wind-up instead of landing. True if it did.</summary>
        bool WardenInterrupt(Session s, Combatant target, AbilityDef d)
        {
            if (target.Npc == null || !wardens.TryGetValue(target.Npc, out WardenState st) || st.windup == null) return false;
            if (d.expertise != "electronics") return false;
            string kind = st.windup;
            st.windup = null;
            target.Fx.Remove(EffectIds.WindupBeam);
            target.Fx.Remove(EffectIds.WindupRecall);
            target.Attacking.Value = true;
            WardenSay(target.Npc, $"{s.Name}'s {d.displayName} jams the Warden's {(kind == "beam" ? "Sample Beam" : "Recall Protocol")}!");
            Log($"{s.Name} interrupts warden {kind} with {d.id}");
            return true;
        }

        void Sweep(Npc w)
        {
            Vector3 fwd = w.transform.forward;
            int hit = 0;
            foreach (Session o in Playing)
            {
                if (o.Vitals.Dead.Value) continue;
                Vector3 d = o.Player.transform.position - w.transform.position; d.y = 0;
                if (d.magnitude > 4.5f || Vector3.Dot(d.normalized, fwd) < 0.2f) continue;
                int dmg = Mathf.RoundToInt(Random.Range(w.Def.damageMin, w.Def.damageMax + 1) * CombatRules.NpcDamageScale(w.Level.Value));
                var oc = CombatantOf(o);
                dmg = Mathf.RoundToInt(dmg * (1f - Mathf.Clamp(oc.Gear.Armour / 400f, 0f, 0.5f)));
                o.Vitals.TakeDamage(dmg, w.gameObject);
                Tell(o, $"The Warden's sweep hits you for {dmg}.", ChatKind.Combat);
                hit++;
            }
            if (hit > 1) WardenSay(w, $"The Warden sweeps through {hit} of you.");
        }

        void ReleasePods(Npc w, WardenState st)
        {
            EnemyDef husk = data.Enemy("husk");
            var pods = WorldMarker.All.Where(m => m.id.StartsWith("warden_pod")).OrderBy(_ => Random.value).Take(2).ToList();
            var players = w.Hate.Keys.Where(c => c != null && c.Alive && c.IsPlayer).ToList();
            foreach (WorldMarker pod in pods)
            {
                Npc a = SpawnNpc(husk, 9, pod.transform.position, null, "warden_adds");
                st.adds.Add(a);
                if (players.Count > 0) a.AddHate(players[Random.Range(0, players.Count)], 5f, false);
            }
            WardenSay(w, "Two pods split open. Husks stumble out, wet and unfinished.");
            Log($"warden releases {pods.Count} husks");
        }

        void ClearAdds(WardenState st)
        {
            foreach (Npc a in st.adds) if (a != null && a.Mind != Npc.State.Dead && a.IsServerInitialized) a.Despawn();
            st.adds.Clear();
        }

        void ResetWarden(Npc w, WardenState st)
        {
            ClearAdds(st);
            st.phase = 1;
            st.windup = null;
            st.nextBeam = 0;
            w.Combatant.Gear.Delay = st.baseDelay;
            Log("warden resets");
        }

        void WardenSay(Npc w, string text)
        {
            foreach (Session o in Playing)
                if ((o.Player.transform.position - w.transform.position).sqrMagnitude < 70f * 70f) Tell(o, text, ChatKind.Story);
        }

        // ---- The finale ----

        static readonly string[] WardenLoot = { "sampling_arm", "architect_plate", "warden_lens", "null_band", "lattice_greaves" };

        /// <summary>2 or 3 drops, rolled need or greed: need if you can wear it and it beats what you have on.</summary>
        void WardenRewards(List<Session> members)
        {
            int count = Random.Range(2, 4);
            foreach (string id in WardenLoot.OrderBy(_ => Random.value).Take(count))
            {
                ItemDef d = data.Item(id);
                if (d == null) continue;
                var rolls = members.Select(m => (m, need: Needs(m, d), roll: Random.Range(1, 101))).ToList();
                var winner = rolls.OrderByDescending(r => r.need).ThenByDescending(r => r.roll).First();
                foreach (Session m in members)
                    Tell(m, $"{d.displayName}: " + string.Join(", ", rolls.Select(r => $"{r.m.Name} {(r.need ? "need" : "greed")} {r.roll}")) + $". {winner.m.Name} wins it.", ChatKind.Loot);
                AddItem(winner.m, id, 1);
                Log($"warden loot {id} -> {winner.m.Name} ({(winner.need ? "need" : "greed")} {winner.roll})");
            }
        }

        bool Needs(Session s, ItemDef d)
        {
            if (!d.Equippable) return false;
            string slot = d.slot == EquipSlot.Ring ? "Ring1" : d.slot.ToString();
            ItemDef worn = ItemAt(s, "eq:" + slot);
            if (worn == null) return true;
            if (d.slot == EquipSlot.MainHand) return d.Dps > worn.Dps;
            return d.armour + d.stats.STR + d.stats.CON + d.stats.DEX + d.stats.INT + d.stats.WIS + d.stats.LUCK
                 > worn.armour + worn.stats.STR + worn.stats.CON + worn.stats.DEX + worn.stats.INT + worn.stats.WIS + worn.stats.LUCK;
        }

        partial void OnKillStoryMore(Session owner, List<Session> members, Npc npc)
        {
            if (npc.DefId.Value != WardenId) return;
            Log($"the Warden falls to {string.Join(", ", members.Select(m => m.Name))}");
            foreach (Session o in Playing) Tell(o, $"Far down the valley, something heavy stops humming. {owner.Name}'s group has brought down the Warden.", ChatKind.Story);
            WardenRewards(members);
        }

        partial void OnQuestFinished(Session s, QuestDef q)
        {
            if (q.id != "where_carvings") return;
            s.Actions.TargetFlash(s.Conn, "Error Rate Acceptable",
                "The Warden's lens dims. In the dark behind it, for one second, you are somewhere else: a white room with no walls, and rows of sleepers that are all you.\n\n" +
                "A calm voice, close, not unkind, not speaking to you:\n\n\"Sample restored. Error rate acceptable.\"\n\n" +
                "You wake by the broken site. The river is still running. Nobody made you any promises.\n\n" +
                "(This is the end of the Water Road MVP. Thank you for playing.)");
            Log($"{s.Name} completes the MVP story");
        }

    }
}
