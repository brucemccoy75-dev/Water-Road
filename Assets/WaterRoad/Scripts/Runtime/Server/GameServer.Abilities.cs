using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using FishNet.Object;
using UnityEngine;
using WaterRoad.Combat;
using WaterRoad.Data;
using WaterRoad.Net;
using WaterRoad.World;

namespace WaterRoad.Server
{
    /// <summary>
    /// Milestone 5: expertise ranks and points, the two trainers, the hotbar, and every ability
    /// (cost, readying with interrupts, cooldowns, the 1.2 s global cooldown, what it does).
    /// </summary>
    public sealed partial class GameServer
    {
        public const float GlobalCooldown = 1.2f;
        public const int MaxRank = 3;
        public static readonly string[] ExpertiseIds = { "building", "electronics" };

        public sealed partial class Session
        {
            public readonly Dictionary<string, float> Cooldowns = new Dictionary<string, float>();
            public float GcdUntil;
            public Coroutine ReadyRoutine;
            public Coroutine GatherRoutine;
            public bool Interrupted;
            public string ReadyingId;
        }

        // ---- Ranks and points ----

        static int RankCost(int rank) => rank;                       // rank 1, 2, 3 cost 1, 2, 3 points
        static int CumulativeCost(int rank) => rank * (rank + 1) / 2;

        public int RankOf(Session s, string expertise) =>
            s.Character.ExpertiseRanks.TryGetValue(expertise, out int r) ? r : -1;

        /// <summary>A point per level, level 1's included; the level 1 point is rank 1 of the starting expertise.</summary>
        public int ExpertisePoints(Session s)
        {
            int spent = s.Character.ExpertiseRanks.Values.Sum(r => CumulativeCost(Mathf.Max(0, r)));
            return s.Character.Level - spent;
        }

        void AbilitiesOnSpawned(Session s)
        {
            // Everyone wakes knowing the basics of their own expertise.
            if (RankOf(s, s.Character.Expertise) < 1) s.Character.ExpertiseRanks[s.Character.Expertise] = 1;
            EnsureHotbar(s);
            SendState(s);
        }

        string[] Hotbar(Session s)
        {
            string[] bar = (s.Character.Hotbar ?? "").Split('|');
            if (bar.Length != 6) System.Array.Resize(ref bar, 6);
            for (int i = 0; i < 6; i++) bar[i] ??= "";
            return bar;
        }

        void SetHotbarRaw(Session s, string[] bar) => s.Character.Hotbar = string.Join("|", bar);

        /// <summary>New abilities go in the first empty slots; ones the character no longer knows come off.</summary>
        void EnsureHotbar(Session s)
        {
            string[] bar = Hotbar(s);
            for (int i = 0; i < 6; i++)
            {
                AbilityDef d = data.Ability(bar[i]);
                if (d != null && !Knows(s, d)) bar[i] = "";
            }
            foreach (AbilityDef d in KnownAbilities(s))
            {
                if (bar.Contains(d.id)) continue;
                if (s.Character.Flags.ContainsKey("hotbar_removed:" + d.id)) continue;
                int free = System.Array.IndexOf(bar, "");
                if (free < 0) break;
                bar[free] = d.id;
            }
            SetHotbarRaw(s, bar);
        }

        public IEnumerable<AbilityDef> KnownAbilities(Session s) => data.abilities.Where(d => Knows(s, d)).OrderBy(d => d.expertise == "echo" ? 1 : 0).ThenBy(d => d.rank);

        bool Knows(Session s, AbilityDef d)
        {
            if (d.expertise == "echo") return EchoKnown(s, d.id);
            return RankOf(s, d.expertise) >= d.rank;
        }

        public void SetHotbar(PlayerActions a, int slot, string entry)
        {
            Session s = SessionOf(a);
            if (s == null || slot < 0 || slot > 5) return;
            string[] bar = Hotbar(s);
            entry ??= "";
            if (entry.Length > 0 && data.Ability(entry) == null && !IsHotbarItem(s, entry)) return;
            if (bar[slot].Length > 0 && entry.Length == 0) s.Character.Flags["hotbar_removed:" + bar[slot]] = "1";
            if (entry.Length > 0)
            {
                s.Character.Flags.Remove("hotbar_removed:" + entry);
                int old = System.Array.IndexOf(bar, entry);
                if (old >= 0) bar[old] = bar[slot];
            }
            bar[slot] = entry;
            SetHotbarRaw(s, bar);
            SendState(s);
        }

        public void UseSlot(PlayerActions a, int slot)
        {
            Session s = SessionOf(a);
            if (s == null || slot < 0 || slot > 5) return;
            string entry = Hotbar(s)[slot];
            if (string.IsNullOrEmpty(entry)) return;
            if (data.Ability(entry) != null) UseAbility(a, entry);
            else UseHotbarItem(s, entry);
        }

        // ---- Trainers ----

        Talker TrainerFor(string expertise) => Interactables.All.OfType<Talker>().FirstOrDefault(t => t.trainsExpertise == expertise);

        bool NearTalker(Session s, Talker t) => t != null && s.Player != null &&
            Vector3.Distance(s.Player.transform.position, t.transform.position) <= Talker.TalkRange + 2.5f;

        public void Train(PlayerActions a, string expertise)
        {
            Session s = SessionOf(a);
            if (s == null) return;
            Talker t = TrainerFor(expertise);
            if (!NearTalker(s, t)) { Tell(s, $"Only the {(expertise == "building" ? "Builder" : "Tinkerer")} in the village can train you in that."); return; }
            TrainRank(s, t, expertise);
        }

        void TrainRank(Session s, Talker t, string expertise)
        {
            int rank = RankOf(s, expertise);
            ExpertiseDef ex = data.Expertise(expertise);
            if (rank < 0) { Say(s, t, $"You don't know the first thing about {ex.displayName} yet. Ask me to teach you."); return; }
            if (rank >= MaxRank) { Say(s, t, "There's nothing more I can show you. You're as good as I am. Better, maybe."); return; }
            int cost = RankCost(rank + 1);
            int pts = ExpertisePoints(s);
            if (pts < cost) { Say(s, t, $"Rank {rank + 1} takes {cost} expertise point{(cost > 1 ? "s" : "")} and you have {pts}. Come back when you've lived a little more."); return; }
            s.Character.ExpertiseRanks[expertise] = rank + 1;
            var learned = data.abilities.Where(d => d.expertise == expertise && d.rank == rank + 1).Select(d => d.displayName).ToList();
            EnsureHotbar(s);
            Save(s, "train");
            SendState(s);
            string what = learned.Count > 0 ? " You learn " + string.Join(" and ", learned) + "." : "";
            Toast(s, $"{ex.displayName} rank {rank + 1}.{what}");
            Tell(s, $"{t.displayName} trains you to {ex.displayName} rank {rank + 1}.{what}", ChatKind.Xp);
            Log($"{s.Name} trained {expertise} to rank {rank + 1}");
            TalkTo(s, t);
        }

        /// <summary>Learning the other expertise: the trainer's task first, then it starts at rank 0.</summary>
        static readonly Dictionary<string, (string enemy, int count, string ask, string why)> LearnTasks = new Dictionary<string, (string, int, string, string)>
        {
            ["building"] = ("feral_boar", 4, "Bring down four feral boars along the bank.", "Hide for lashings, sinew for binding. Nothing stands up here without them."),
            ["electronics"] = ("river_eel", 3, "Kill three river eels.", "Their bellies hold a charge. Don't ask me how I know. That's the first lesson."),
        };

        string LearnKey(string expertise) => "learn:" + expertise;

        public int LearnProgress(Session s, string expertise) =>
            s.Character.Flags.TryGetValue(LearnKey(expertise), out string v) && int.TryParse(v, out int n) ? n : -1;

        void LearnOnKill(Session s, Npc npc)
        {
            foreach (var kv in LearnTasks)
            {
                int p = LearnProgress(s, kv.Key);
                if (p < 0 || p >= kv.Value.count || npc.DefId.Value != kv.Value.enemy) continue;
                s.Character.Flags[LearnKey(kv.Key)] = (p + 1).ToString();
                Tell(s, $"{(kv.Key == "building" ? "Builder's" : "Tinkerer's")} task: {p + 1}/{kv.Value.count}.", ChatKind.Story);
                if (p + 1 >= kv.Value.count) Toast(s, $"Return to the {(kv.Key == "building" ? "Builder" : "Tinkerer")} in the village.");
                SendState(s);
            }
        }

        bool TalkTrainer(Session s, Talker t, string option)
        {
            string ex = t.trainsExpertise;
            if (string.IsNullOrEmpty(ex)) return false;
            ExpertiseDef def = data.Expertise(ex);
            switch (option)
            {
                case "train": TrainRank(s, t, ex); return true;
                case "learn":
                {
                    if (RankOf(s, ex) >= 0) { TalkTo(s, t); return true; }
                    var task = LearnTasks[ex];
                    int p = LearnProgress(s, ex);
                    if (p < 0)
                    {
                        s.Character.Flags[LearnKey(ex)] = "0";
                        Say(s, t, $"You want to learn {def.displayName}? Everyone does, once they've seen what it can do. Fine. {task.ask} {task.why}{LearnMaterialsText(ex)}");
                        Tell(s, $"New task from {t.displayName}: {task.ask}", ChatKind.Story);
                        SendState(s);
                        return true;
                    }
                    if (p < task.count) { Say(s, t, $"{task.ask} You're at {p} of {task.count}."); return true; }
                    if (!TakeLearnMaterials(s, ex, out string missing)) { Say(s, t, $"Good work out there. Now I need {missing}."); return true; }
                    s.Character.ExpertiseRanks[ex] = 0;
                    s.Character.Flags.Remove(LearnKey(ex));
                    AddXp(s, 60 * s.Character.Level, "learning task");
                    Save(s, "learned");
                    SendState(s);
                    Say(s, t, $"That'll do. You know enough {def.displayName} to be dangerous to yourself. Rank 1 costs a point whenever you're ready.");
                    Log($"{s.Name} learned {ex}");
                    return true;
                }
                case "abilities":
                {
                    var sb = new StringBuilder($"{def.displayName}: {def.fightsWith}\n");
                    foreach (AbilityDef d in data.abilities.Where(d => d.expertise == ex).OrderBy(d => d.rank))
                        sb.Append($"\nRank {d.rank}  <b>{d.displayName}</b>  ({Mathf.RoundToInt(d.cost * 100)}% {def.energyName}, {(d.readying > 0 ? d.readying + " s to ready" : "instant")}, {d.cooldown} s)\n{d.description}\n");
                    Dialog(s, t, sb.ToString(), ("back", "Back"));
                    return true;
                }
                case "back": TalkTo(s, t); return true;
            }
            return false;
        }

        void TalkTrainerOpen(Session s, Talker t, StringBuilder text, List<(string, string)> options)
        {
            string ex = t.trainsExpertise;
            ExpertiseDef def = data.Expertise(ex);
            int rank = RankOf(s, ex);
            int pts = ExpertisePoints(s);
            if (rank < 0)
            {
                int p = LearnProgress(s, ex);
                options.Add(("learn", p < 0 ? $"Teach me {def.displayName}." : $"About your task ({p}/{LearnTasks[ex].count})."));
            }
            else if (rank < MaxRank)
            {
                int cost = RankCost(rank + 1);
                text.Append($"\n\nYou are {def.displayName} rank {rank}. Rank {rank + 1} costs {cost} point{(cost > 1 ? "s" : "")}; you have {pts}.");
                if (pts >= cost) options.Add(("train", $"Train {def.displayName} rank {rank + 1}."));
            }
            else text.Append($"\n\nYou've mastered {def.displayName}.");
            options.Add(("abilities", "What can you teach?"));
        }

        // ---- Abilities ----

        public void UseAbility(PlayerActions a, string abilityId)
        {
            Session s = SessionOf(a);
            AbilityDef d = data.Ability(abilityId);
            if (s == null || d == null || s.Vitals.Dead.Value) return;
            if (!Knows(s, d)) { Tell(s, $"You don't know {d.displayName}."); return; }
            if (s.Effects.Stunned) { Tell(s, "You can't act while stunned.", ChatKind.Combat); return; }
            if (s.ReadyRoutine != null) { Tell(s, $"You are already readying {data.Ability(s.ReadyingId)?.displayName}.", ChatKind.Combat); return; }
            if (Time.time < s.GcdUntil) return;
            if (s.Cooldowns.TryGetValue(d.id, out float until) && Time.time < until)
            { Tell(s, $"{d.displayName} is ready again in {Mathf.CeilToInt(until - Time.time)} s.", ChatKind.Combat); return; }
            int cost = EnergyCost(s, d);
            if (s.Vitals.Energy.Value < cost) { Tell(s, $"Not enough {EnergyName(s)} for {d.displayName}.", ChatKind.Combat); return; }
            Combatant me = CombatantOf(s);
            Combatant target = null;
            if (d.target == AbilityTarget.Enemy && !ValidEnemy(s, me, d, out target)) return;
            if (s.Vitals.Sitting.Value) s.Vitals.SetSitting(false);

            s.GcdUntil = Time.time + GlobalCooldown;
            s.Actions.TargetCooldown(s.Conn, "", GlobalCooldown);
            if (d.readying > 0f) s.ReadyRoutine = StartCoroutine(Readying(s, me, d, target));
            else Fire(s, me, d, target);
        }

        int EnergyCost(Session s, AbilityDef d) => Mathf.CeilToInt(s.Vitals.MaxEnergy.Value * d.cost);
        string EnergyName(Session s) => data.Expertise(s.Character.Expertise)?.energyName ?? "energy";

        bool ValidEnemy(Session s, Combatant me, AbilityDef d, out Combatant target)
        {
            target = me.TargetCombatant;
            if (target == null || !target.Alive || target.Npc == null) { Tell(s, $"{d.displayName} needs an enemy target.", ChatKind.Combat); return false; }
            if (target.Npc.Def != null && target.Npc.Def.disposition == Disposition.Friendly) { Tell(s, "They mean you no harm.", ChatKind.Combat); return false; }
            if (!me.InReach(target, d.range)) { Tell(s, $"Your target is too far away for {d.displayName}.", ChatKind.Combat); return false; }
            if (Combatant.SafeBetween(me, target)) { Tell(s, "The monolith's calm holds: no fighting across its safe zone.", ChatKind.Combat); return false; }
            if (!LineOfSight(me, target)) { Tell(s, "You can't see your target.", ChatKind.Combat); return false; }
            return true;
        }

        static bool LineOfSight(Combatant a, Combatant b)
        {
            Vector3 from = a.transform.position + Vector3.up * 1.5f, to = b.transform.position + Vector3.up * 0.8f;
            foreach (RaycastHit h in Physics.RaycastAll(from, to - from, Vector3.Distance(from, to), ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.GetComponentInParent<Combatant>() != null) continue;
                if (h.collider is TerrainCollider) return false;
                if (h.collider.GetComponentInParent<Placed>() != null) return false;
            }
            return true;
        }

        IEnumerator Readying(Session s, Combatant me, AbilityDef d, Combatant target)
        {
            s.ReadyingId = d.id;
            s.Interrupted = false;
            s.Actions.TargetReadying(s.Conn, d.displayName, d.readying);
            s.Effects.Add(EffectIds.Readying, 0f, d.readying);
            Vector3 start = s.Player.transform.position;
            float end = Time.time + d.readying;
            string fail = null;
            while (Time.time < end)
            {
                yield return null;
                if (s.Player == null || s.Vitals.Dead.Value) { fail = ""; break; }
                if (s.Effects.Stunned) { fail = "You are stunned and lose your focus."; break; }
                if (s.Interrupted) { fail = $"You are hit and lose your focus on {d.displayName}."; break; }
                if ((s.Player.transform.position - start).sqrMagnitude > 1f) { fail = $"You move and lose your focus on {d.displayName}."; break; }
            }
            if (fail == null && target != null && (!target.Alive || !me.InReach(target, d.range + 3f))) fail = $"Your target slipped away before {d.displayName} was ready.";
            if (fail == null && s.Vitals.Energy.Value < EnergyCost(s, d)) fail = $"Not enough {EnergyName(s)}.";
            s.ReadyRoutine = null;
            s.ReadyingId = null;
            if (s.Player == null) yield break;
            s.Effects.Remove(EffectIds.Readying);
            s.Actions.TargetReadying(s.Conn, "", 0f);
            if (fail != null)
            {
                if (fail.Length > 0) Tell(s, fail, ChatKind.Combat);
                s.Cooldowns[d.id] = Time.time + 2f;   // a short lockout so a failed ready isn't spammed
                s.Actions.TargetCooldown(s.Conn, d.id, 2f);
                yield break;
            }
            Fire(s, me, d, target);
        }

        void CancelReadying(Session s)
        {
            if (s.ReadyRoutine == null) return;
            StopCoroutine(s.ReadyRoutine);
            s.ReadyRoutine = null;
            s.ReadyingId = null;
            if (s.Effects != null) s.Effects.Remove(EffectIds.Readying);
            if (s.Actions != null && s.Conn != null) s.Actions.TargetReadying(s.Conn, "", 0f);
        }

        /// <summary>Taking damage while readying rolls an interrupt check against CON.</summary>
        void OnHitSystems(Combatant defender, Combatant attacker, int damage)
        {
            if (defender.IsPlayer)
            {
                Session s = SessionOf(defender);
                if (s != null && s.GatherRoutine != null) s.Interrupted = true;   // any hit stops gathering
                else if (s != null && s.ReadyRoutine != null)
                {
                    int con = defender.Stats.CON;
                    float failChance = Mathf.Clamp(0.45f - 0.02f * (con - 10), 0.1f, 0.8f);
                    if (Random.value < failChance) s.Interrupted = true;
                }
            }
            // Galvanic Snare: damage breaks the root once it has held 2 s.
            if (defender.Fx != null && defender.Fx.Has(EffectIds.Root) && attacker != null)
            {
                float total = defender.Fx.Magnitude(EffectIds.Root);
                if (total > 0 && defender.Fx.Remaining(EffectIds.Root) <= total - 2f)
                {
                    defender.Fx.Remove(EffectIds.Root);
                    if (attacker.IsPlayer) Tell(SessionOf(attacker), $"The snare on {Det(defender)} breaks.", ChatKind.Combat);
                }
            }
        }

        /// <summary>What the body shows for an ability: a cast for anything not physical, a strike or a
        /// shot for a physical one at an enemy, nothing for a physical one on yourself (brace, warcry).</summary>
        static string BodyAction(Combatant me, AbilityDef d)
        {
            bool enemy = d.target == AbilityTarget.Enemy;
            if (d.damageType != DamageType.Physical || d.expertise == "echo") return enemy ? "cast" : "castall";
            if (!enemy) return null;
            return me.Gear.Ranged ? "shoot" : me.Gear.Parry ? "swing" : "punch";
        }

        void Fire(Session s, Combatant me, AbilityDef d, Combatant target)
        {
            if (!s.Vitals.SpendEnergy(EnergyCost(s, d))) { Tell(s, $"Not enough {EnergyName(s)}.", ChatKind.Combat); return; }
            s.Cooldowns[d.id] = Time.time + d.cooldown;
            s.Actions.TargetCooldown(s.Conn, d.id, d.cooldown);
            s.Vitals.MarkCombat();
            Log($"{s.Name} uses {d.id}" + (target != null ? $" on {target.DisplayName}" : ""));
            string body = BodyAction(me, d);
            if (body != null) s.Actions.RpcAct(body);
            int level = s.Pc.Level.Value;
            Vector3 pos = s.Player.transform.position;
            Vector3 fwd = s.Player.transform.forward; fwd.y = 0; fwd.Normalize();

            switch (d.id)
            {
                case "taunt":
                    target.Npc.Taunt(me);
                    Tell(s, $"You taunt {Det(target)}. It has eyes only for you.", ChatKind.Combat);
                    if (!me.Attacking.Value) me.Engage(target);
                    break;
                case "brace":
                    s.Effects.Add(EffectIds.Brace, d.magnitude, d.duration);
                    Tell(s, "You set your feet and brace.", ChatKind.Combat);
                    break;
                case "warcry":
                {
                    s.Effects.Add(EffectIds.Warcry, d.magnitude, d.duration);
                    int n = 0;
                    foreach (Npc npc in Npc.All)
                        if (npc.Mind == Npc.State.Engaged && (npc.transform.position - pos).sqrMagnitude < d.radius * d.radius)
                        { npc.AddHate(me, d.hate * level, false); n++; }
                    Tell(s, n > 0 ? $"You roar. {n} enem{(n == 1 ? "y turns" : "ies turn")} toward you." : "You roar at the trees.", ChatKind.Combat);
                    TellNear(pos, 25f, $"{s.Name} lets out a warcry!", s);
                    break;
                }
                case "quick_wall":
                {
                    Vector3 at = pos + fwd * 3f;
                    at.y = Ground(at).y;
                    NetworkObject wall = SpawnExtra("Barricade", at, Quaternion.LookRotation(fwd));
                    if (wall != null) wall.GetComponent<Placed>().lifetime = d.duration;
                    Tell(s, "You throw up a barricade.", ChatKind.Combat);
                    break;
                }
                case "fortify":
                {
                    int n = 0;
                    foreach (Session o in Playing)
                        if (!o.Vitals.Dead.Value && (o.Player.transform.position - pos).sqrMagnitude < d.radius * d.radius)
                        {
                            o.Effects.Add(EffectIds.Fortify, d.magnitude, d.duration);
                            if (o != s) Tell(o, $"{s.Name} fortifies you.", ChatKind.Combat);
                            n++;
                        }
                    Tell(s, $"You fortify {(n > 1 ? $"yourself and {n - 1} other{(n > 2 ? "s" : "")}" : "yourself")}.", ChatKind.Combat);
                    break;
                }
                case "spark":
                    SpellDamage(s, me, target, d, "Spark");
                    if (!me.Attacking.Value && target.Alive) me.Engage(target);
                    break;
                case "galvanic_snare":
                    if (Control(s, me, target, d, EffectIds.Root, d.duration, "snared")) target.Npc?.AddHate(me, d.hate * level, false);
                    if (!me.Attacking.Value && target.Alive) me.Engage(target);
                    break;
                case "lamp_of_clarity":
                {
                    Vector3 at = Ground(pos + fwd * 1.2f);
                    NetworkObject lamp = SpawnExtra("Lamp", at, Quaternion.identity);
                    if (lamp != null) { var pl = lamp.GetComponent<Placed>(); pl.lifetime = d.duration; pl.auraRadius = d.radius; pl.auraMagnitude = d.magnitude; }
                    Tell(s, "You set down the lamp. Its light hums.", ChatKind.Combat);
                    OnLampPlaced(s, at);
                    break;
                }
                case "arc_chain":
                {
                    var hit = new List<Combatant> { target };
                    Vector3 from = target.transform.position;
                    foreach (Npc npc in Npc.All.OrderBy(n => (n.transform.position - from).sqrMagnitude))
                    {
                        if (hit.Count >= 3) break;
                        if (npc.Combatant == target || !npc.Combatant.Alive || npc.Def.disposition == Disposition.Friendly) continue;
                        if ((npc.transform.position - from).sqrMagnitude > d.radius * d.radius) break;
                        hit.Add(npc.Combatant);
                        from = npc.transform.position;
                    }
                    for (int i = 0; i < hit.Count; i++)
                    {
                        SpellDamage(s, me, hit[i], d, i == 0 ? "Arc Chain" : "The arc");
                        if (i == 0 && hit[i].Alive) Control(s, me, hit[i], d, EffectIds.Stun, d.duration, "stunned");
                    }
                    if (!me.Attacking.Value && target.Alive) me.Engage(target);
                    break;
                }
                default:
                    UseEcho(s, me, d, target);
                    break;
            }
        }

        /// <summary>Damage from an ability: base roll scaled by level and INT, through resists, can crit.</summary>
        int SpellDamage(Session s, Combatant me, Combatant target, AbilityDef d, string what, bool echo = false)
        {
            float dmg = Random.Range(d.damageMin, d.damageMax + 1) * (1f + 0.08f * (me.Level - 1)) * (1f + 0.03f * ((echo ? me.Stats.WIS : me.Stats.INT) - 10));
            if (me.Fx.Has(EffectIds.Warcry)) dmg *= 1.3f;
            bool crit = Random.value < CombatRules.CritChance(me);
            if (crit) dmg *= 2f;
            float before = dmg;
            dmg = d.damageType == DamageType.Physical ? dmg * (1f - CombatRules.Mitigation(CombatRules.EffectiveArmour(target), me.Level)) : CombatRules.ResistedDamage(me, target, dmg, d.damageType, echo);
            if (dmg <= 0f) { Tell(s, $"{Cap(Det(target))} resists your {d.displayName}.", ChatKind.Combat); target.Npc?.AddHate(me, 2f); return 0; }
            int taken = target.ReceiveDamage(me, Mathf.Max(1, Mathf.RoundToInt(dmg)), d.damageType);
            string partial = d.damageType != DamageType.Physical && dmg < before * 0.6f ? " (partly resisted)" : "";
            Tell(s, $"{what} {(crit ? "crits" : "hits")} {Det(target)} for {taken}{partial}.", ChatKind.Combat);
            return taken;
        }

        /// <summary>A control effect lands, lands at half duration, or is resisted; immunities first.</summary>
        bool Control(Session s, Combatant me, Combatant target, AbilityDef d, string effect, float seconds, string verb)
        {
            if (WardenInterrupt(s, target, d)) return true;
            EnemyDef def = target.Npc != null ? target.Npc.Def : null;
            bool immune = def != null && (effect == EffectIds.Stun && def.immuneStun || effect == EffectIds.Root && def.immuneRoot || effect == EffectIds.Slow && def.immuneSlow);
            if (immune) { Tell(s, $"{Cap(Det(target))} is immune to being {verb}.", ChatKind.Combat); return false; }
            ResistResult r = CombatRules.CheckResist(me, target, d.damageType == DamageType.Physical ? DamageType.Shock : d.damageType, false);
            if (r == ResistResult.Resisted) { Tell(s, $"{Cap(Det(target))} shrugs it off.", ChatKind.Combat); target.Npc?.AddHate(me, 2f); return false; }
            if (r == ResistResult.Partial) seconds *= 0.5f;
            target.Fx.Add(effect, effect == EffectIds.Root ? seconds : 1f, seconds, me.NetworkObject.ObjectId);
            Tell(s, $"{Cap(Det(target))} is {verb} for {seconds:0.#} s{(r == ResistResult.Partial ? " (partly resisted)" : "")}.", ChatKind.Combat);
            return true;
        }

        void TellNear(Vector3 p, float radius, string text, Session except = null)
        {
            foreach (Session o in Playing)
                if (o != except && (o.Player.transform.position - p).sqrMagnitude < radius * radius) Tell(o, text, ChatKind.Combat);
        }

        // ---- Dialog ----

        /// <summary>Send a dialog: the talker's id and name, the text, and options as id/label pairs.</summary>
        public void Dialog(Session s, Talker t, string text, params (string id, string label)[] options)
        {
            var sb = new StringBuilder(text);
            foreach (var o in options) sb.Append($"\n@{o.id} {o.label}");
            s.Actions.TargetDialog(s.Conn, $"{t.id}|{t.displayName}", sb.ToString());
        }

        void Say(Session s, Talker t, string text) => Dialog(s, t, text, ("back", "Back"), ("bye", "Goodbye."));

        public void TalkTo(Session s, Talker t)
        {
            var text = new StringBuilder(Greeting(s, t));
            var options = new List<(string, string)>();
            if (!string.IsNullOrEmpty(t.trainsExpertise)) TalkTrainerOpen(s, t, text, options);
            TalkOpenMore(s, t, text, options);
            // The replies anyone can always give.
            if (t.role == "Waking") options.Add(("ask:calm", "Easy. You're all right. Breathe."));
            else
            {
                options.Add(("ask:who", "Who are you?"));
                options.Add(("ask:place", "What is this place?"));
                options.Add(("ask:advice", "What should I be doing?"));
            }
            options.Add(("bye", "Goodbye."));
            Dialog(s, t, text.ToString(), options.ToArray());
        }

        string Greeting(Session s, Talker t)
        {
            string g = TalkGreeting(s, t);
            if (!string.IsNullOrEmpty(g)) return g;
            return t.id switch
            {
                "builder" => $"{t.displayName} doesn't stop working while she talks. \"Another one off the bank? Sit by the fire later. First: can you lift? Can you dig? Then you can build. Walls keep things out, and out there there's a lot of out.\"",
                "tinkerer" => $"{t.displayName} has a coil of something copper half wound around one hand. \"You're new. You've got that look, like the sky owes you an explanation. It doesn't. But the eels have current in them, and current is a start.\"",
                _ => $"{t.displayName} looks at you.",
            };
        }

        public void DialogChoice(PlayerActions a, string talker, string option)
        {
            Session s = SessionOf(a);
            if (s == null) return;
            Talker t = Talker.Find(talker);
            if (t == null || !NearTalker(s, t)) return;
            if (option == "bye") return;
            if (option.StartsWith("ask:")) { Say(s, t, Answer(t, option.Substring(4))); return; }
            if (TalkTrainer(s, t, option)) return;
            if (TalkChoiceMore(s, t, option)) return;
            TalkTo(s, t);
        }

        /// <summary>What each person says to the standing questions (who, place, advice; calm for the newly woken).</summary>
        static string Answer(Talker t, string about)
        {
            if (about == "calm")
                return $"{t.displayName} looks at you properly for the first time. \"Am I? Are you?\" A long breath. \"There's smoke up the bank. People. I'll go when my legs remember how.\"";
            switch (t.id + ":" + about)
            {
                case "builder:who": return "\"Maud Ashby. I laid brick for thirty years, then I woke up here with no bricks. So I'm learning mud and timber. It's the same job. Things fall down unless somebody minds.\"";
                case "builder:place": return "\"A riverbank with a village on it, because we put one there. Past that, I don't ask. The stone feeds us at dawn and I've stopped wondering who cooks.\"";
                case "builder:advice": return "\"Gather driftwood on the bank and reeds by the water. Learn to build from me, and put a roof over yourself before you go looking for trouble. The boars in the trees are trouble enough to start with.\"";
                case "tinkerer:who": return "\"Tomas Reyes. I fixed radios, then phones, then things that didn't have names yet. Here I fix eels.\" He grins. \"It's a living.\"";
                case "tinkerer:place": return "\"Honestly? Something built. Look at the stones: no tool marks, no weathering, and they hum at a steady pitch. Nature isn't that tidy. But don't quote me by the stones.\"";
                case "tinkerer:advice": return "\"Catch an eel or two, bring me copper if you find it, and I'll show you how to make a spark do what you want. And bind yourself to the stone before you wander. You wake where you're bound.\"";
                case "elder:who": return "\"Oru. I was old before your people had a word for old. I have died here more times than I have fingers, and I wake by the same stone each time, and the fire is always this warm.\"";
                case "elder:place": return "\"The river runs one way and does not end. I walked it for a season. The stones are always the same distance apart. A hunter knows a made thing from a grown thing.\"";
                case "elder:advice": return "\"Eat what the stone gives at dawn. Learn a craft from the two by the wall. And when you die, listen to what you dream. Then come and tell me.\"";
                case "dana:who": return "\"Dana Whitfield. Structural engineer. I know what load paths look like and I know what rendering shortcuts look like, and I am telling you this place is full of the second kind.\"";
                case "dana:place": return "\"Count the tree shapes. There are about nine. Watch the river: the ripples repeat. Somebody built this cheaply and well, which is the worst combination.\"";
                case "dana:advice": return "\"Keep a log. Write down everything that's wrong. One odd thing is a mistake. Ten odd things are a design.\"";
            }
            return about switch
            {
                "who" => $"\"{t.displayName}. I woke on the bank like everyone else.\"",
                "place" => "\"The river. That's all anyone calls it.\"",
                _ => "\"Stay near the stone until you've got something to hit things with.\"",
            };
        }

        void InteractTalk(Session s, Talker t)
        {
            if (s.Vitals.Dead.Value) return;
            TalkTo(s, t);
        }

        // ---- State ----

        public void SendState(PlayerActions a) => SendState(SessionOf(a));

        public void SendState(Session s)
        {
            if (s == null || s.Actions == null || s.Character == null) return;
            var v = new PlayerView();
            foreach (string ex in ExpertiseIds)
            {
                int r = RankOf(s, ex);
                if (r >= 0) v.ranks.Add(new PlayerView.Rank { expertise = ex, rank = r });
                else if (LearnProgress(s, ex) >= 0) v.ranks.Add(new PlayerView.Rank { expertise = ex, rank = -1, learning = true });
            }
            v.expertisePoints = ExpertisePoints(s);
            v.hotbar = Hotbar(s);
            v.abilities = KnownAbilities(s).Select(d => d.id).ToList();
            v.build = PlayerView.Build;
            v.party = GroupOf(s).Where(m => m != s).Select(m => m.Name).ToList();
            FillViewMore(s, v);
            s.Actions.TargetState(s.Conn, v.ToBytes());
        }
    }
}
