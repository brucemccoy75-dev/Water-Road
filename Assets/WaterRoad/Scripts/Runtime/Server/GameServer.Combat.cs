using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using FishNet.Object;
using UnityEngine;
using WaterRoad.Combat;
using WaterRoad.Data;
using WaterRoad.Net;

namespace WaterRoad.Server
{
    /// <summary>
    /// Milestone 4: targeting, auto-attack, NPC spawning, kill XP (con colours, groups split by
    /// level with +10% per extra member), level ups and stat points, combat messages.
    /// </summary>
    public sealed partial class GameServer
    {
        bool combatHooked;

        void HookCombat()
        {
            if (combatHooked) return;
            combatHooked = true;
            CombatEvents.Tell = (c, text) => { if (c != null && c.IsPlayer) Tell(SessionOf(c), text, ChatKind.Combat); };
            CombatEvents.Swung = OnSwung;
            CombatEvents.Hit = OnHitSystems;
            Npc.Killed += OnNpcKilled;
            Combatant.WantsAutoAttackWhenHit = WantsAutoAttackWhenHit;
        }

        public Session SessionOf(Combatant c)
        {
            if (c == null || c.Pc == null) return null;
            foreach (Session s in sessions.Values) if (s.Pc == c.Pc) return s;
            return null;
        }

        public Combatant CombatantOf(Session s) => s?.Player != null ? s.Player.GetComponent<Combatant>() : null;

        void CombatOnSpawned(Session s)
        {
            HookCombat();
            Combatant c = CombatantOf(s);
            c.Gear = CombatGear.BareHands;
            ApplyGear(s);
        }

        /// <summary>A dead or departed player leaves every hate list at once and stops fighting.</summary>
        void CombatOnGone(Session s)
        {
            Combatant c = CombatantOf(s);
            if (c == null) return;
            foreach (Npc n in Npc.All.ToList()) n.RemoveHate(c);
            if (c.IsServerInitialized) c.SetTarget(null);
        }

        // ---- Spawning ----

        public Npc SpawnNpc(EnemyDef def, int level, Vector3 pos, NpcSpawner spawner, string camp, string nameOverride = null)
        {
            NetworkObject nob = networkManager.GetPooledInstantiated(npcPrefab, pos, Quaternion.Euler(0, Random.Range(0, 360f), 0), true);
            Npc npc = nob.GetComponent<Npc>();
            npc.ServerSetup(def, level, pos, spawner, camp, nameOverride);
            npc.HealthScale = CrawlHealthAt(pos);
            npc.GetComponent<Vitals>().Floor = 0;
            networkManager.ServerManager.Spawn(nob);
            return npc;
        }

        public NetworkObject SpawnExtra(string prefabName, Vector3 pos, Quaternion rot)
        {
            NetworkObject prefab = extraPrefabs?.FirstOrDefault(p => p != null && p.name == prefabName);
            if (prefab == null) { Log($"no extra prefab {prefabName}"); return null; }
            NetworkObject nob = networkManager.GetPooledInstantiated(prefab, pos, rot, true);
            networkManager.ServerManager.Spawn(nob);
            return nob;
        }

        // ---- Targeting and auto-attack ----

        public void SetTarget(PlayerActions a, NetworkObject target)
        {
            Session s = SessionOf(a);
            if (s == null) return;
            Combatant me = CombatantOf(s);
            Combatant t = target != null ? target.GetComponent<Combatant>() : null;
            if (t == me || (t != null && t.Vitals.Protected) || me.Vitals.Protected) t = null;
            if (t != null && (t.transform.position - me.transform.position).sqrMagnitude > 80f * 80f) t = null;
            me.SetTarget(t);
            if (t != null && t.Npc != null)
            {
                Con con = CombatRules.Consider(me.Level, t.Level);
                Tell(s, $"{t.DisplayName} (level {t.Level}) {CombatRules.ConText(con)}.", ChatKind.Combat);
            }
        }

        public void AutoAttack(PlayerActions a, bool on)
        {
            Session s = SessionOf(a);
            if (s == null || s.Vitals.Dead.Value) return;
            Combatant me = CombatantOf(s);
            Combatant t = me.TargetCombatant;
            if (!on) { me.Attacking.Value = false; return; }
            if (t == null || !t.Alive) { Tell(s, "You need a target first (Tab or click one).", ChatKind.Combat); return; }
            if (t.IsPlayer) { Tell(s, "Water Road is no place for fighting each other.", ChatKind.Combat); return; }
            if (t.Npc != null && t.Npc.Def != null && t.Npc.Def.disposition == Disposition.Friendly) { Tell(s, "They mean you no harm.", ChatKind.Combat); return; }
            if (t.Npc != null && NpcTalk.Talks(t.Npc)) { Tell(s, "Not like that. Try talking (E).", ChatKind.Combat); return; }
            if (s.Vitals.Sitting.Value) s.Vitals.SetSitting(false);
            me.Engage(t);
        }

        void OnSwung(Combatant a, Combatant d, string outcome, int dmg)
        {
            string behind = CombatRules.LastFromBehind && (outcome == "hit" || outcome == "crit") ? " from behind" : "";
            if (a.IsPlayer)
            {
                string text = outcome switch
                {
                    "hit" => $"You hit {Det(d)}{behind} for {dmg}.",
                    "crit" => $"You score a critical hit on {Det(d)}{behind} for {dmg}!",
                    "miss" => $"You try to hit {Det(d)}, but miss.",
                    _ => $"{Cap(Det(d))} {outcome}{(outcome == "dodge" ? "s" : "s")} your attack.",
                };
                Tell(SessionOf(a), text, ChatKind.Combat);
            }
            if (d.IsPlayer)
            {
                string who = Cap(Det(a));
                string text = outcome switch
                {
                    "hit" => $"{who} {a.Npc?.HitPhrase ?? "hits you"}{behind} for {dmg}.",
                    "crit" => $"{who} lands a crushing blow on you{behind} for {dmg}!",
                    "miss" => $"{who} tries to hit you, but misses.",
                    _ => $"You {outcome} {Det(a)}'s attack.",
                };
                Tell(SessionOf(d), text, ChatKind.Combat);
            }
        }

        static string Det(Combatant c) => c.IsPlayer ? c.DisplayName : (c.Npc != null && !string.IsNullOrEmpty(c.Npc.NameOverride.Value) ? c.DisplayName : "the " + c.DisplayName.ToLowerInvariant());
        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        // ---- Kills and XP ----

        void OnNpcKilled(Npc npc, Combatant killer)
        {
            // Bruce 12-14: a dead enemy is nobody's target any more (Tab or the next one to come at you picks a new one).
            foreach (Session p in Playing)
            {
                Combatant pc = CombatantOf(p);
                if (pc != null && pc.TargetCombatant == npc.Combatant) pc.SetTarget(null);
            }
            if (npc.IsCompanion) { CompanionDied(npc); return; }
            // The kill belongs to whoever hated-most did the work (and their group); a companion's work is its leader's.
            var credit = npc.Hate.Where(kv => kv.Key != null).Select(kv => (who: CreditOf(kv.Key), hate: kv.Value)).Where(x => x.who != null && x.who.IsPlayer)
                             .OrderByDescending(x => x.hate).Select(x => x.who).FirstOrDefault()
                         ?? (CreditOf(killer) is Combatant k && k.IsPlayer ? k : null);
            Log($"{npc.DisplayName} L{npc.Level.Value} killed by {(credit != null ? credit.DisplayName : "nobody")}");
            if (credit == null) return;
            Session owner = SessionOf(credit);
            if (owner == null) return;

            List<Session> members = GroupOf(owner).Where(m => m.Player != null && !m.Vitals.Dead.Value &&
                (m.Player.transform.position - npc.transform.position).sqrMagnitude < 100f * 100f).ToList();
            if (members.Count == 0) return;   // no XP or loot for the dead

            // XP: computed against the group's highest level, split by level, +10% per extra member.
            int highest = members.Max(m => m.Pc.Level.Value);
            float pool = CombatRules.KillXp(highest, npc.Level.Value, npc.Def.xpScale) * (1f + 0.1f * (members.Count - 1)) * CrawlXpAt(npc.transform.position);
            int levelSum = members.Sum(m => m.Pc.Level.Value);
            foreach (Session m in members)
            {
                int share = Mathf.RoundToInt(pool * m.Pc.Level.Value / levelSum);
                Tell(m, $"You have slain {Det(npc.Combatant)}!", ChatKind.Combat);
                if (share > 0) AddXp(m, share, "kill");
                else Tell(m, "That fight taught you nothing new.", ChatKind.Xp);
            }
            OnKillSystems(owner, members, npc);
        }

        /// <summary>Kills feed loot (6) and quests (7).</summary>
        partial void OnKillSystems(Session owner, List<Session> members, Npc npc);

        public void AddXp(Session s, int amount, string source)
        {
            if (amount <= 0 || s.Pc == null) return;
            if (s.Effects.Has(EffectIds.RationXp)) amount = Mathf.RoundToInt(amount * 1.25f);
            if (s.Pc.Level.Value >= Rules.MaxLevel) { Tell(s, $"You gain {amount} experience (max level).", ChatKind.Xp); LootPop(s, $"+{amount} XP", true); return; }
            s.Character.Xp += amount;
            Tell(s, $"You gain {amount} experience.", ChatKind.Xp);
            LootPop(s, $"+{amount} XP", true);
            bool levelled = false;
            int before = s.Character.Level;
            while (s.Character.Level < Rules.MaxLevel && s.Character.Xp >= Rules.XpToNext(s.Character.Level))
            {
                s.Character.Xp -= Rules.XpToNext(s.Character.Level);
                s.Character.Level++;
                levelled = true;
            }
            if (s.Character.Level >= Rules.MaxLevel) s.Character.Xp = 0;
            s.Pc.Xp.Value = s.Character.Xp;
            if (levelled)
            {
                s.Pc.Level.Value = s.Character.Level;
                s.Pc.UnspentStats.Value = Rules.StatPoints(s.Character.Level) - Spent(s.Character.Allocated);
                s.Pc.Recompute(true);
                OnLevelSystems(s);
                Toast(s, $"You are now level {s.Character.Level}! You have a stat point to spend (C).");
                LearnSkillsAtLevel(s, before, s.Character.Level);
                TellAll($"{s.Name} has reached level {s.Character.Level}.");
                Log($"{s.Name} reached level {s.Character.Level} ({source})");
                Save(s, "level up");
            }
            Log($"{s.Name} +{amount} xp ({source}) -> L{s.Character.Level} {s.Character.Xp}");
        }

        partial void OnLevelSystems(Session s);

        static int Spent(Stats a) { int n = 0; for (int i = 0; i < 6; i++) n += a[i]; return n; }

        public void SpendStat(PlayerActions a, int stat)
        {
            Session s = SessionOf(a);
            if (s == null || stat < 0 || stat > 5) return;
            if (Rules.StatPoints(s.Character.Level) - Spent(s.Character.Allocated) <= 0) { Tell(s, "You have no stat points to spend."); return; }
            Stats al = s.Character.Allocated;
            al[stat] += 1;
            s.Character.Allocated = al;
            s.Pc.Stats.Value = s.Character.TotalStats(data);
            s.Pc.UnspentStats.Value = Rules.StatPoints(s.Character.Level) - Spent(al);
            s.Pc.Recompute(false);
            Tell(s, $"{Stats.Names[stat]} is now {s.Pc.Stats.Value[stat]}.");
            Save(s, "stat");
        }

        // ---- Groups ----

        readonly Dictionary<Session, List<Session>> groups = new Dictionary<Session, List<Session>>();
        readonly Dictionary<Session, Session> invites = new Dictionary<Session, Session>();

        public List<Session> GroupOf(Session s) => groups.TryGetValue(s, out var g) ? g : new List<Session> { s };

        void LeaveGroup(Session s)
        {
            if (!groups.TryGetValue(s, out var g)) return;
            g.Remove(s);
            groups.Remove(s);
            foreach (Session m in g) Tell(m, $"{s.Name} has left the group.");
            if (g.Count == 1) groups.Remove(g[0]);
            SendState(s);
            foreach (Session m in g) SendState(m);
        }

        // ---- Gear hook (milestone 6 fills it) ----

        partial void ApplyGearItems(Session s, Combatant c);

        public void ApplyGear(Session s)
        {
            Combatant c = CombatantOf(s);
            if (c == null) return;
            c.Gear = CombatGear.BareHands;
            ApplyGearItems(s, c);
        }

        // ---- Commands ----

        bool CombatCommand(Session s, string cmd, string[] p)
        {
            switch (cmd)
            {
                case "invite":
                {
                    Session other = p.Length > 1 ? Playing.FirstOrDefault(x => string.Equals(x.Name, p[1], System.StringComparison.OrdinalIgnoreCase)) : null;
                    if (other == null || other == s) { Tell(s, "Invite whom? /invite Name"); return true; }
                    if (GroupOf(s).Count >= 5) { Tell(s, "A group holds five at most."); return true; }
                    invites[other] = s;
                    Tell(other, $"{s.Name} invites you to a group. Type /join to accept.");
                    Tell(s, $"You invite {other.Name}.");
                    return true;
                }
                case "join":
                {
                    if (!invites.TryGetValue(s, out Session leader) || leader.Player == null) { Tell(s, "Nobody has invited you."); return true; }
                    invites.Remove(s);
                    LeaveGroup(s);
                    if (!groups.TryGetValue(leader, out var g)) { g = new List<Session> { leader }; groups[leader] = g; }
                    if (g.Count >= 5) { Tell(s, "That group is full."); return true; }
                    g.Add(s);
                    groups[s] = g;
                    foreach (Session m in g) { Tell(m, $"{s.Name} joins the group ({string.Join(", ", g.Select(x => x.Name))})."); SendState(m); }
                    return true;
                }
                case "leave":
                    LeaveGroup(s);
                    Tell(s, "You are on your own.");
                    return true;
                case "group":
                    Tell(s, "Group: " + string.Join(", ", GroupOf(s).Select(x => $"{x.Name} ({x.Pc.Level.Value})")));
                    return true;
            }
            if (!devMode) return false;
            switch (cmd)
            {
                case "xp":
                    AddXp(s, p.Length > 1 && int.TryParse(p[1], out int x) ? x : 100, "command");
                    return true;
                case "level":
                {
                    int lv = Mathf.Clamp(p.Length > 1 && int.TryParse(p[1], out int l) ? l : s.Character.Level + 1, 1, Rules.MaxLevel);
                    int was = s.Character.Level;
                    s.Character.Level = lv; s.Character.Xp = 0;
                    s.Pc.Level.Value = lv; s.Pc.Xp.Value = 0;
                    s.Pc.UnspentStats.Value = Rules.StatPoints(lv) - Spent(s.Character.Allocated);
                    s.Pc.Recompute(true);
                    EnsureHotbar(s);
                    OnLevelSystems(s);
                    Tell(s, $"You are level {lv}.");
                    if (lv > was) LearnSkillsAtLevel(s, was, lv);
                    return true;
                }
                case "spawn":
                {
                    EnemyDef def = p.Length > 1 ? data.Enemy(p[1]) : null;
                    if (def == null) { Tell(s, "Spawn what? " + string.Join(", ", data.enemies.Select(e => e.id))); return true; }
                    int lv = p.Length > 2 && int.TryParse(p[2], out int l) ? l : 1;
                    float ahead = p.Length > 4 && float.TryParse(p[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float far) ? far : 12f;
                    Vector3 at = s.Player.transform.position + s.Player.transform.forward * ahead;
                    if (UnityEngine.AI.NavMesh.SamplePosition(at, out var hit, 8f, UnityEngine.AI.NavMesh.AllAreas)) at = hit.position;
                    Npc spawned = SpawnNpc(def, lv, at, null, null);
                    // "/spawn wolf 8 root": never moves (a still target for effect looks)
                    bool rooted = p.Length > 3 && p[3] == "root" && spawned != null;
                    if (rooted) spawned.DevHeld = true;
                    Log($"spawned {def.id} L{lv} near {s.Name}{(rooted ? ", rooted" : "")}");
                    return true;
                }
                case "kill":
                {
                    Combatant t = CombatantOf(s).TargetCombatant;
                    if (t != null && t.Npc != null) { t.Npc.AddHate(CombatantOf(s), 1f); t.Vitals.Die(s.Player.gameObject); }
                    return true;
                }
                case "npcs":
                {
                    Vector3 me = s.Player.transform.position;
                    var near = Npc.All.OrderBy(n => (n.transform.position - me).sqrMagnitude).Take(6)
                        .Select(n => $"{n.DisplayName} L{n.Level.Value} {n.Mind} hp {n.Vitals.Health.Value}/{n.Vitals.MaxHealth.Value}{(string.IsNullOrEmpty(n.Carried.Value) ? "" : " carrying " + n.Carried.Value.Replace("|", "+"))} at {Vector3.Distance(n.transform.position, me):F0}m");
                    string line = $"{Npc.All.Count} npcs; nearest: " + string.Join("; ", near);
                    Log(line);
                    Tell(s, line);
                    return true;
                }
            }
            return false;
        }
    }
}
