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
    /// Greg, the last fight of the MVP (reworked 12-14): a group fight in his tent at the back of his town,
    /// on the rock east of Watch Hill that only his bridge reaches. He fights with his two Commanders, one
    /// camp: touch one and all three come. Ordinary fight mechanics, with two things to watch:
    ///   The Commanders' backstab is brutal (2.6 times the damage from behind, EnemyDef.backstab),
    ///     and they never stop working round behind whoever they are on. Keep them in front of you, snare
    ///     them, or put them down first.
    ///   Every 20 s Greg Readies the Creed (4 s). If nobody breaks it (an Inventor's snare or stun), the camp
    ///     chants: Greg and every bandit near him strike faster and harder for 15 s.
    /// Under 40% he comes on faster. Immune to stun, root, slow, poison and bleed (a stun or snare only breaks
    /// the Readying). A wipe resets the three of them through the normal leash. He is back in about 30
    /// minutes. His bandits wake at the broken stone under the north mountains and walk home over the bridge.
    /// </summary>
    public sealed partial class GameServer
    {
        public const string GregId = "greg";
        const float CreedSeconds = 15f;

        sealed class GregState
        {
            public int phase = 1;
            public float baseDelay;
            public float nextCreed, nextSwing;
            public bool creed;              // readying the Creed
            public float windupEnds, creedUntil;
        }

        readonly Dictionary<Npc, GregState> gregs = new Dictionary<Npc, GregState>();

        void GregTick()
        {
            foreach (Npc n in Npc.All)
                if (n != null && n.Brain == null && n.DefId.Value == GregId)
                {
                    var st = new GregState { baseDelay = n.Combatant.Gear.Delay };
                    gregs[n] = st;
                    n.Vitals.Floor = 0;
                    n.Brain = npc => GregBrain(npc, st);
                }
            foreach (Npc dead in gregs.Keys.Where(k => k == null).ToList()) gregs.Remove(dead);
        }

        bool GregBrain(Npc g, GregState st)
        {
            if (g.Mind == Npc.State.Dead) return false;
            float t = Time.time;
            if (g.Mind != Npc.State.Engaged)
            {
                if (st.phase != 1 || st.creed) { Log($"greg disengages at {g.Vitals.HealthFraction:P0}"); ResetGreg(g, st); }
                return false;
            }

            if (st.phase == 1 && g.Vitals.HealthFraction < 0.4f)
            {
                st.phase = 2;
                st.baseDelay *= 0.8f;
                Log($"greg phase 2 at {g.Vitals.HealthFraction:P0}");
                GregSay(g, "Greg is bleeding and does not seem to mind. \"You think this ends when I fall. I've fallen more times than you've eaten.\" He comes on faster.");
            }
            if (st.nextCreed == 0)
            {
                st.nextCreed = t + 12f; st.nextSwing = t + 6f;
                GregSay(g, "Greg doesn't get up from his chair right away. \"The stones give you a shirt and a ration. I give them a reason, and a hot meal.\" Either side of him, his Commanders are already moving to get behind you.");
            }
            g.Combatant.Gear.Delay = st.baseDelay * (t < st.creedUntil ? 0.7f : 1f);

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
                GregSay(g, "Greg lowers his spear and draws breath: he is Readying the Creed. 4 seconds. (Snare or stun him to break it!)");
                Log("greg windup creed");
                return true;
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

        void ResetGreg(Npc g, GregState st)
        {
            if (st.phase == 2) st.baseDelay /= 0.8f;
            st.phase = 1;
            st.creed = false;
            st.nextCreed = 0;
            st.creedUntil = 0;
            g.Vitals.Floor = 0;
            g.Fx.Remove(EffectIds.WindupBeam);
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
        /// <summary>The G-Spear, Greg's own electric spear: a rare with a roll of its own (Bruce 12-14).</summary>
        const string GSpear = "g_spear";
        const float GSpearChance = 0.15f;

        /// <summary>2 or 3 drops, rolled need or greed: need if you can wear it and it beats what you have on.</summary>
        void GregRewards(List<Session> members)
        {
            int count = Random.Range(2, 4);
            var drops = GregLoot.OrderBy(_ => Random.value).Take(count).ToList();
            if (Random.value < GregUltraChance) drops.Add(GregUltras[Random.Range(0, GregUltras.Length)]);
            if (Random.value < GSpearChance) drops.Add(GSpear);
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
            foreach (Session o in Playing) Tell(o, $"On the rock past Watch Hill the bandits stop chanting, all at once. {owner.Name}'s group has put Greg down in his own tent. He will be back. They always are. But not today.", ChatKind.Story);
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

        /// <summary>Dev (/fell): take Greg down, as a group would (the kill, the ending and the loot).</summary>
        bool GregCommand(Session s, string cmd)
        {
            if (!devMode || cmd != "fell") return false;
            foreach (Npc g in gregs.Keys.Where(k => k != null && k.Mind != Npc.State.Dead).ToList())
            {
                Log($"/fell: {g.DisplayName} at {g.Vitals.Health.Value}/{g.Vitals.MaxHealth.Value} ({100f * g.Vitals.Health.Value / Mathf.Max(1, g.Vitals.MaxHealth.Value):0}%)");
                g.AddHate(CombatantOf(s), 5f);
                g.Vitals.TakeDamage(9999999, s.Player.gameObject);
            }
            return true;
        }
    }
}
