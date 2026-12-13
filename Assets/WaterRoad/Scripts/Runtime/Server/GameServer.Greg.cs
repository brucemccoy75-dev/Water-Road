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
    /// Greg, the last fight of the MVP: a group boss at the broken stone his Chosen hold. He is a man
    /// who woke here like everyone else and concluded that if death does not stick, nothing counts.
    /// Three phases, and every one of them is people:
    ///   1 (100-60%): every 20 s he Readies the Creed (4 s). If nobody breaks it (an Electronics snare
    ///     or stun), the camp chants: Greg and every Chosen near him strike faster and harder for 15 s.
    ///   2 (60-30%): every 35 s two more wake at the stone behind him and run in: a Chosen, and a
    ///     Husk that came out of the broken stone wrong. Nobody wakes while a player stands in its ring.
    ///   3: Greg cannot die while the stone is his. At 1 health he falls for 10 s; left alone he wakes
    ///     at his stone, healed. Strike the stone three times while he is down (E on it) and his hold
    ///     breaks: he gets up one last time with nothing behind him.
    /// Immune to stun, root, slow, poison and bleed (a stun or snare only breaks the Readying).
    /// A wipe resets him through the normal leash. He is back in about 30 minutes: he wakes at his
    /// stone and the Chosen rebuild, and the settlers grumble about it.
    /// </summary>
    public sealed partial class GameServer
    {
        public const string GregId = "greg";
        const float CreedSeconds = 15f, DownSeconds = 10f, StoneRingRadius = 6f;
        const int StrikesToBreak = 3;

        sealed class GregState
        {
            public int phase = 1;
            public float baseDelay;
            public float nextCreed, nextWake, nextSwing;
            public bool creed;              // readying the Creed
            public float windupEnds, creedUntil;
            public bool down, broken;       // fallen, waiting to wake; his hold on the stone is gone
            public float downUntil;
            public int strikes;
            public readonly Dictionary<Session, float> lastStrike = new Dictionary<Session, float>();
            public readonly List<Npc> adds = new List<Npc>();
        }

        readonly Dictionary<Npc, GregState> gregs = new Dictionary<Npc, GregState>();

        void GregTick()
        {
            foreach (Npc n in Npc.All)
                if (n != null && n.Brain == null && n.DefId.Value == GregId)
                {
                    var st = new GregState { baseDelay = n.Combatant.Gear.Delay };
                    gregs[n] = st;
                    n.Vitals.Floor = ChosenStone != null ? 1 : 0;
                    n.Brain = npc => GregBrain(npc, st);
                }
            foreach (Npc dead in gregs.Keys.Where(k => k == null).ToList()) gregs.Remove(dead);
        }

        bool GregBrain(Npc g, GregState st)
        {
            if (g.Mind == Npc.State.Dead) { ClearAdds(st); return false; }
            float t = Time.time;

            // Down: he lies where he fell until the stone takes him back, or his hold is broken.
            if (st.down)
            {
                g.Combatant.Attacking.Value = false;
                g.Hold();
                if (t < st.downUntil) return true;
                GetUp(g, st);
                return false;
            }
            if (g.Mind != Npc.State.Engaged)
            {
                if (st.phase != 1) Log($"greg disengages at {g.Vitals.HealthFraction:P0}");
                if (st.phase != 1 || st.adds.Count > 0 || st.creed || st.strikes > 0 || st.broken) ResetGreg(g, st);
                return false;
            }

            float frac = g.Vitals.HealthFraction;
            int phase = frac > 0.6f ? 1 : frac > 0.3f ? 2 : 3;
            if (phase != st.phase)
            {
                // He only ever moves forward through the fight, even when the stone heals him.
                if (phase > st.phase)
                {
                    Log($"greg phase {phase} at {frac:P0}");
                    if (phase == 2) { GregSay(g, "Greg steps back toward the stone without hurrying. \"You've killed some of my people today. Go and look. They're already on their way back.\""); st.nextWake = t + 2f; }
                    if (phase == 3)
                    {
                        GregSay(g, "Greg is bleeding and does not seem to mind. \"You think this ends when I fall. I've fallen more times than you've eaten.\" He comes on faster.");
                        st.baseDelay *= 0.8f;
                    }
                    st.phase = phase;
                }
            }
            if (st.nextCreed == 0)
            {
                st.nextCreed = t + 12f; st.nextSwing = t + 6f;
                GregSay(g, "Greg doesn't raise his voice. \"The stones give you a shirt and a ration. I give you a reason.\"");
            }
            st.adds.RemoveAll(a => a == null || a.Mind == Npc.State.Dead);
            g.Combatant.Gear.Delay = st.baseDelay * (t < st.creedUntil ? 0.7f : 1f);

            // He has taken everything a man can take: down he goes.
            if (!st.broken && g.Vitals.Floor > 0 && g.Vitals.Health.Value <= g.Vitals.Floor) { Fall(g, st); return true; }

            // Readying the Creed: he stands still and speaks; then the camp answers.
            if (st.creed)
            {
                g.Combatant.Attacking.Value = false;
                g.Hold();
                if (t < st.windupEnds) return true;
                st.creed = false;
                st.creedUntil = t + CreedSeconds;
                foreach (Npc c in ChosenNear(g, 45f)) c.Fx.Add(EffectIds.Warcry, 0.3f, CreedSeconds);
                g.Fx.Add(EffectIds.Warcry, 0.3f, CreedSeconds);
                GregSay(g, $"The whole camp says it with him: {Creed} For a while, every one of them hits like they believe it.");
                Log("greg creed completes");
                g.Combatant.Attacking.Value = true;
                return false;
            }

            Combatant tank = g.Combatant.TargetCombatant;
            if (t >= st.nextSwing && tank != null)
            {
                st.nextSwing = t + 10f;
                Swing(g, t < st.creedUntil ? 1.4f : 1f);
            }
            if (t >= st.nextCreed)
            {
                st.nextCreed = t + 20f;
                st.creed = true;
                st.windupEnds = t + 4f;
                g.Fx.Add(EffectIds.WindupBeam, 1f, 4f);
                GregSay(g, "Greg lowers his blade and draws breath: he is Readying the Creed. 4 seconds. (Snare or stun him to break it!)");
                Log("greg windup creed");
                return true;
            }
            if (st.phase >= 2 && !st.broken && t >= st.nextWake)
            {
                st.nextWake = t + 35f;
                WakeAtStone(g, st);
            }
            return false;
        }

        IEnumerable<Npc> ChosenNear(Npc g, float radius) => Npc.All.Where(n => n != null && n != g && n.Mind != Npc.State.Dead && n.Def != null
            && n.Def.group == "raiders" && (n.transform.position - g.transform.position).sqrMagnitude < radius * radius);

        /// <summary>A stun or snare from Electronics breaks the Readying instead of landing. True if it did.</summary>
        bool GregInterrupt(Session s, Combatant target, AbilityDef d)
        {
            if (target.Npc == null || !gregs.TryGetValue(target.Npc, out GregState st) || !st.creed) return false;
            if (d.expertise != "electronics") return false;
            st.creed = false;
            target.Fx.Remove(EffectIds.WindupBeam);
            target.Attacking.Value = true;
            GregSay(target.Npc, $"{s.Name}'s {d.displayName} takes the words out of Greg's mouth. The camp stays quiet.");
            Log($"{s.Name} interrupts greg creed with {d.id}");
            return true;
        }

        void Swing(Npc g, float scale)
        {
            Vector3 fwd = g.transform.forward;
            int hit = 0;
            foreach (Session o in Playing)
            {
                if (o.Vitals.Dead.Value) continue;
                Vector3 d = o.Player.transform.position - g.transform.position; d.y = 0;
                if (d.magnitude > 4.5f || Vector3.Dot(d.normalized, fwd) < 0.2f) continue;
                int dmg = Mathf.RoundToInt(Random.Range(g.Def.damageMin, g.Def.damageMax + 1) * CombatRules.NpcDamageScale(g.Level.Value) * scale);
                var oc = CombatantOf(o);
                dmg = Mathf.RoundToInt(dmg * (1f - Mathf.Clamp(oc.Gear.Armour / 400f, 0f, 0.5f)));
                o.Vitals.TakeDamage(dmg, g.gameObject);
                Tell(o, $"Greg's backswing hits you for {dmg}.", ChatKind.Combat);
                hit++;
            }
            if (hit > 1) GregSay(g, $"Greg's backswing goes through {hit} of you.");
        }

        /// <summary>Two more wake at the stone and run in, unless someone is standing in its ring.</summary>
        void WakeAtStone(Npc g, GregState st)
        {
            Monolith stone = ChosenStone;
            Vector3 at = stone != null ? stone.transform.position : g.transform.position;
            if (stone != null && Playing.Any(o => !o.Vitals.Dead.Value && Flat(o.Player.transform.position - at) < StoneRingRadius))
            {
                GregSay(g, "The broken stone stirs, and stops: someone is standing in its ring. Nobody wakes.");
                Log("greg wake blocked");
                return;
            }
            var players = g.Hate.Keys.Where(c => c != null && c.Alive && c.IsPlayer).ToList();
            foreach (string id in new[] { "raider", "husk" })
            {
                EnemyDef def = data.Enemy(id);
                if (def == null) continue;
                Vector3 p = stone != null ? stone.RespawnPoint() : at + new Vector3(Random.Range(-4f, 4f), 0, Random.Range(-4f, 4f));
                if (UnityEngine.AI.NavMesh.SamplePosition(p, out UnityEngine.AI.NavMeshHit hit, 6f, UnityEngine.AI.NavMesh.AllAreas)) p = hit.position;
                Npc a = SpawnNpc(def, 9, p, null, "greg_adds");
                st.adds.Add(a);
                if (players.Count > 0) a.AddHate(players[Random.Range(0, players.Count)], 5f, false);
            }
            GregSay(g, "Behind Greg the broken stone flares. Two people wake at its foot: one of the Chosen, already reaching for a blade, and one who came back wrong. (Stand in the stone's ring to stop them waking.)");
            Log("greg wakes 2 at the stone");
        }

        void Fall(Npc g, GregState st)
        {
            st.down = true;
            st.creed = false;
            st.downUntil = Time.time + DownSeconds;
            g.Fx.Remove(EffectIds.WindupBeam);
            g.Fx.Add(EffectIds.WindupRecall, 1f, DownSeconds);
            g.Combatant.Attacking.Value = false;
            GregSay(g, $"Greg goes down on one knee, then all the way. He is smiling. Behind him the broken stone begins to hum. (Strike the stone before it takes him back: press E on it, {StrikesToBreak - st.strikes} more time{(StrikesToBreak - st.strikes == 1 ? "" : "s")}.)");
            Log($"greg falls; strikes {st.strikes}/{StrikesToBreak}");
        }

        /// <summary>The window is over: the stone takes him back healed, or it is not his any more.</summary>
        void GetUp(Npc g, GregState st)
        {
            st.down = false;
            g.Fx.Remove(EffectIds.WindupRecall);
            if (st.broken)
            {
                g.Vitals.Floor = 0;
                g.Vitals.Heal(Mathf.RoundToInt(g.Vitals.MaxHealth.Value * 0.12f));
                GregSay(g, "Greg gets up by himself, slowly, and looks back at the stone. It does nothing. For the first time he looks like a man who can lose something. \"...Oh.\"");
                Log("greg rises without his stone");
            }
            else
            {
                Monolith stone = ChosenStone;
                if (stone != null)
                {
                    Vector3 p = stone.RespawnPoint();
                    var agent = g.GetComponent<UnityEngine.AI.NavMeshAgent>();
                    if (agent != null && UnityEngine.AI.NavMesh.SamplePosition(p, out UnityEngine.AI.NavMeshHit hit, 6f, UnityEngine.AI.NavMesh.AllAreas)) agent.Warp(hit.position);
                }
                g.Vitals.Heal(Mathf.RoundToInt(g.Vitals.MaxHealth.Value * 0.4f));
                GregSay(g, "Greg is gone from where he fell. He wakes at the foot of the broken stone, whole, and brushes the dust off his knees. \"Nothing sticks. I did tell you.\"");
                Log("greg wakes at his stone, healed");
            }
            g.Combatant.Attacking.Value = true;
        }

        /// <summary>E on the broken stone while Greg is down: a blow against his hold. True if it was one.</summary>
        bool StrikeStone(Session s, Monolith m)
        {
            if (!m.held || m.id != "broken") return false;
            foreach (var kv in gregs)
            {
                Npc g = kv.Key; GregState st = kv.Value;
                if (g == null || g.Mind == Npc.State.Dead) continue;
                if (st.broken) { Tell(s, "The stone is dark where you struck it. It is nobody's now."); return true; }
                if (!st.down)
                {
                    if (g.Mind != Npc.State.Engaged) return false;   // no fight: binding works as at any stone
                    Tell(s, "The stone throws your hand off. While Greg stands, it is his.", ChatKind.Combat);
                    return true;
                }
                if (st.lastStrike.TryGetValue(s, out float last) && Time.time - last < 1f) return true;
                st.lastStrike[s] = Time.time;
                st.strikes++;
                if (st.strikes < StrikesToBreak)
                {
                    GregSay(g, $"{s.Name} strikes the broken stone. A crack of light runs up it. ({StrikesToBreak - st.strikes} more.)");
                    Log($"{s.Name} strikes the stone {st.strikes}/{StrikesToBreak}");
                    return true;
                }
                st.broken = true;
                GregSay(g, $"{s.Name} strikes the broken stone and the hum stops dead. Whatever held Greg to it has let go. Finish him.");
                Log($"{s.Name} breaks greg's hold");
                return true;
            }
            return false;
        }

        void ClearAdds(GregState st)
        {
            foreach (Npc a in st.adds) if (a != null && a.Mind != Npc.State.Dead && a.IsServerInitialized) a.Despawn();
            st.adds.Clear();
        }

        void ResetGreg(Npc g, GregState st)
        {
            ClearAdds(st);
            if (st.phase == 3) st.baseDelay /= 0.8f;
            st.phase = 1;
            st.creed = st.down = st.broken = false;
            st.strikes = 0;
            st.nextCreed = 0;
            st.creedUntil = 0;
            g.Vitals.Floor = ChosenStone != null ? 1 : 0;
            g.Fx.Remove(EffectIds.WindupBeam);
            g.Fx.Remove(EffectIds.WindupRecall);
            g.Combatant.Gear.Delay = st.baseDelay;
            Log("greg resets");
        }

        void GregSay(Npc g, string text)
        {
            foreach (Session o in Playing)
                if ((o.Player.transform.position - g.transform.position).sqrMagnitude < 70f * 70f) Tell(o, text, ChatKind.Story);
        }

        // ---- The finale ----

        static readonly string[] GregLoot = { "sampling_arm", "architect_plate", "warden_lens", "null_band", "lattice_greaves", "chosen_banner", "creed_helm", "takers_fists" };
        static readonly string[] GregUltras = { "the_splinter", "gregs_tally" };
        const float GregUltraChance = 0.1f;

        /// <summary>2 or 3 drops, rolled need or greed: need if you can wear it and it beats what you have on.</summary>
        void GregRewards(List<Session> members)
        {
            int count = Random.Range(2, 4);
            var drops = GregLoot.OrderBy(_ => Random.value).Take(count).ToList();
            if (Random.value < GregUltraChance) drops.Add(GregUltras[Random.Range(0, GregUltras.Length)]);
            foreach (string id in drops)
            {
                ItemDef d = data.Item(id);
                if (d == null) continue;
                var rolls = members.Select(m => (m, need: Needs(m, d), roll: Random.Range(1, 101))).ToList();
                var winner = rolls.OrderByDescending(r => r.need).ThenByDescending(r => r.roll).First();
                foreach (Session m in members)
                    Tell(m, $"{d.displayName}: " + string.Join(", ", rolls.Select(r => $"{r.m.Name} {(r.need ? "need" : "greed")} {r.roll}")) + $". {winner.m.Name} wins it.", ChatKind.Loot);
                AddItem(winner.m, id, 1);
                if (d.ultra) TellAll($"{winner.m.Name} has found {AOrAn(d.displayName)}, an ultra rare!", ChatKind.Loot);
                Log($"greg loot {id} -> {winner.m.Name} ({(winner.need ? "need" : "greed")} {winner.roll})");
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
            if (npc.DefId.Value != GregId) return;
            Log($"Greg falls to {string.Join(", ", members.Select(m => m.Name))}");
            foreach (Session o in Playing) Tell(o, $"Far up the valley the Chosen stop chanting, all at once. {owner.Name}'s group has broken Greg's hold on the stone. He will be back. They always are. But not today.", ChatKind.Story);
            GregRewards(members);
        }

        partial void OnQuestFinished(Session s, QuestDef q)
        {
            if (q.id != "where_carvings") return;
            s.Actions.TargetFlash(s.Conn, "Error Rate Acceptable",
                "The broken stone is cold under your hand, not warm like the others. Greg thought he ruled it. In the dark behind it, for one second, you are somewhere else: a white room with no walls, and rows of sleepers that are all you.\n\n" +
                "A calm voice, close, not unkind, not speaking to you:\n\n\"Sample restored. Error rate acceptable.\"\n\n" +
                "You wake by the broken stone. The river is still running. Nobody made you any promises, and nobody was ever running this place but the one who made it.\n\n" +
                "(This is the end of the Water Road MVP. Thank you for playing.)");
            Log($"{s.Name} completes the MVP story");
        }

        // ---- Testing ----

        /// <summary>Dev (/strike): a blow on the Chosen's stone from wherever you stand.</summary>
        bool GregCommand(Session s, string cmd)
        {
            if (!devMode) return false;
            if (cmd == "fell")
            {
                // Dev (/fell): take Greg to the ground, as a group would.
                foreach (Npc g in gregs.Keys.Where(k => k != null && k.Mind != Npc.State.Dead))
                {
                    g.AddHate(CombatantOf(s), 5f);
                    g.Vitals.TakeDamage(9999999, s.Player.gameObject);
                }
                return true;
            }
            if (cmd != "strike") return false;
            Monolith m = ChosenStone;
            if (m == null || !StrikeStone(s, m)) Tell(s, "Nothing to strike.");
            return true;
        }
    }
}
