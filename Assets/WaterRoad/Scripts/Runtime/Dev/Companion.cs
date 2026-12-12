using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using FishNet.Object;
using UnityEngine;
using WaterRoad.Combat;
using WaterRoad.Data;
using WaterRoad.Net;

namespace WaterRoad
{
    /// <summary>
    /// A companion bot's brain: a real client (usually headless) that plays one character beside
    /// a leader. It skips the intro, runs its role's setup, accepts the leader's invite, follows
    /// in a fan behind them, fights what the group fights by its role, uses abilities by its
    /// rules, sits to recover, and comes back after dying. Orders arrive by group chat.
    /// Everything tunable is in DevTools/bots.json; the rule words are in Check below.
    ///   -companion LeaderName -role tank
    /// </summary>
    public sealed class Companion : MonoBehaviour
    {
        public static bool Requested => Array.IndexOf(Environment.GetCommandLineArgs(), "-companion") >= 0;
        public static bool Active { get; private set; }

        string leaderName, roleName;
        DevConfig.BotRole role;
        List<Rule> rules = new List<Rule>();

        bool following = true, aggressive = true, setupDone, setupRunning;
        Vector3 stayAt;
        int slot;
        Combatant fight, forced;
        float leaderSeen, nextThink, nextAbility, nextAttackCmd, nextTeleport, readyUntil, progressAt, nextLeaderTp;
        Vector3 progressPos;
        bool wasDead, resting;
        readonly Dictionary<string, float> cooldowns = new Dictionary<string, float>();
        readonly HashSet<string> group = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> warned = new HashSet<string>();
        Npc[] npcs = new Npc[0];
        float npcsAt;

        static void Log(string m) => Debug.Log("[WaterRoad] companion: " + m);

        private void Awake()
        {
            Active = true;
            string[] a = Environment.GetCommandLineArgs();
            leaderName = Arg(a, "-companion");
            roleName = Arg(a, "-role") ?? "striker";
            PlayerActions.Cooldown += (id, s) => cooldowns[id] = Time.time + s;
            PlayerActions.Readying += (n, s) => readyUntil = s > 0 ? Time.time + s + 0.2f : 0f;
            Hud.ChatArrived += OnChat;
            DevConfig.Reloaded += LoadRole;
            LoadRole();
            leaderSeen = Time.time;
            StartCoroutine(Begin());
        }

        private void OnDestroy() { Active = false; Hud.ChatArrived -= OnChat; DevConfig.Reloaded -= LoadRole; }

        static string Arg(string[] a, string key)
        {
            int i = Array.IndexOf(a, key);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }

        void LoadRole()
        {
            var cfg = DevConfig.Bots;
            role = cfg.Role(roleName) ?? new DevConfig.BotRole { name = roleName };
            rules = role.rules.Select(Rule.Parse).Where(r => r != null).ToList();
            slot = 0;
            if (PlayerCharacter.Local != null) slot = Math.Max(0, Array.FindIndex(cfg.names, n => string.Equals(n, PlayerCharacter.Local.CharacterName.Value, StringComparison.OrdinalIgnoreCase)));
            Log($"role {role.name}: {rules.Count} rules");
        }

        // ---- Getting into the world ----

        IEnumerator Begin()
        {
            while (PlayerCharacter.Local == null || PlayerActions.Local == null) yield return null;
            LoadRole();
            Log($"in the world as {PlayerCharacter.Local.CharacterName.Value}, following {leaderName} as {role.name}");
            float until = Time.time + 6f;
            while (PlayerView.Current.receivedAt <= 0f && Time.time < until) yield return null;
            if (!PlayerView.Current.introSeen) { PlayerActions.Local.CmdIntroDone(); Log("intro skipped"); }
            yield return new WaitForSeconds(1f);
            until = Time.time + 30f;
            while (Leader() == null && Time.time < until) yield return null;
            yield return RunSetup();
        }

        IEnumerator RunSetup()
        {
            if (setupRunning) yield break;
            setupRunning = true;
            PlayerCharacter leader = Leader();
            int level = leader != null ? leader.Level.Value : PlayerCharacter.Local.Level.Value;
            int rank = Mathf.Clamp(1 + (level - 1) / 3, 1, 3);   // expertise rank to match: 1 at 1-3, 2 at 4-6, 3 from 7
            string script = (role.setup ?? "").Replace("{level}", level.ToString(CultureInfo.InvariantCulture))
                .Replace("{rank}", rank.ToString(CultureInfo.InvariantCulture)).Replace("{leader}", leaderName);
            Log("setup: " + script);
            yield return BotScript.RunLines(script, SetupCommand);
            setupDone = true;
            setupRunning = false;
            Log($"setup done: level {PlayerCharacter.Local.Level.Value}, abilities {string.Join(",", PlayerView.Current.abilities)}");
        }

        /// <summary>Setup words beyond BotScript's: gear a,b (give if missing, then equip),
        /// spendall CON,STR (spend every stat point round the list).</summary>
        IEnumerator SetupCommand(string cmd, string[] p)
        {
            switch (cmd)
            {
                case "gear": return Gear(p.Length > 1 ? p[1].Split(',') : new string[0]);
                case "spendall": return SpendAll(p.Length > 1 ? p[1].Split(',') : new[] { "CON" });
            }
            return null;
        }

        IEnumerator Gear(string[] items)
        {
            foreach (string item in items)
            {
                PlayerView v = PlayerView.Current;
                if (v.equipped.Any(s => s.item == item)) continue;
                if (!v.bag.Any(s => s.item == item))
                {
                    PlayerActions.Local.CmdChat("/give " + item);
                    yield return new WaitForSeconds(0.8f);
                }
                IEnumerator e = BotScript.Extra?.Invoke("equip", new[] { "equip", item });
                if (e != null) yield return e;
            }
        }

        IEnumerator SpendAll(string[] stats)
        {
            for (int i = 0, guard = 0; PlayerCharacter.Local.UnspentStats.Value > 0 && guard < 80; i++, guard++)
            {
                int stat = Array.IndexOf(Stats.Names, stats[i % stats.Length].Trim().ToUpperInvariant());
                if (stat < 0) yield break;
                PlayerActions.Local.CmdSpendStat(stat);
                yield return new WaitForSeconds(0.25f);
            }
        }

        // ---- Orders and the group ----

        void OnChat(ChatMessage m)
        {
            PlayerCharacter me = PlayerCharacter.Local;
            if (me == null || m.Text == null) return;
            string myName = me.CharacterName.Value;
            if (m.Kind == ChatKind.System)
            {
                if (m.Text.StartsWith(leaderName + " invites you", StringComparison.OrdinalIgnoreCase))
                {
                    Log("invited; joining");
                    PlayerActions.Local.CmdChat("/join");
                }
                int open = m.Text.IndexOf(" joins the group (", StringComparison.Ordinal);
                if (open >= 0)
                {
                    int start = open + " joins the group (".Length, end = m.Text.IndexOf(')', start);
                    if (end > start)
                    {
                        group.Clear();
                        foreach (string n in m.Text.Substring(start, end - start).Split(',')) group.Add(n.Trim());
                        Log("group: " + string.Join(", ", group));
                    }
                }
                return;
            }
            if (m.Kind != ChatKind.Say || !string.Equals(m.From, leaderName, StringComparison.OrdinalIgnoreCase) || !m.Text.StartsWith("(group) ")) return;
            string[] w = m.Text.Substring(8).Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (w.Length < 2) return;
            string who = w[0].ToLowerInvariant();
            if (who != "bots" && who != "all" && !string.Equals(who, myName, StringComparison.OrdinalIgnoreCase) && !string.Equals(who, role.name, StringComparison.OrdinalIgnoreCase)) return;
            Obey(w[1].ToLowerInvariant(), w.Skip(2).ToArray());
        }

        void Obey(string order, string[] rest)
        {
            Log("order: " + order);
            PlayerActions act = PlayerActions.Local;
            switch (order)
            {
                case "follow": following = true; forced = null; break;
                case "stay": case "hold": following = false; stayAt = PlayerCharacter.Local.transform.position; break;
                case "attack":
                {
                    Combatant lt = LeaderCombatant()?.TargetCombatant;
                    if (lt != null && lt.Npc != null) { forced = lt; aggressive = true; }
                    break;
                }
                case "passive": aggressive = false; forced = null; StopFighting(); break;
                case "aggressive": aggressive = true; break;
                case "come": act.CmdChat("/tpto " + leaderName); break;
                case "rest": Sit(true); break;
                case "setup": StartCoroutine(RunSetup()); break;
                case "status":
                {
                    PlayerCharacter me = PlayerCharacter.Local;
                    string t = fight != null ? fight.DisplayName : "nothing";
                    act.CmdChat($"/p {role.name}, L{me.Level.Value}, hp {Mathf.RoundToInt(me.Vitals.HealthFraction * 100)}%, energy {me.Vitals.Energy.Value}/{me.Vitals.MaxEnergy.Value}, {(following ? "following" : "staying")}, {(aggressive ? "aggressive" : "passive")}, fighting {t}");
                    break;
                }
                case "dismiss": case "bye":
                    act.CmdChat("/leave");
                    Invoke(nameof(Quit), 1f);
                    break;
                default:
                    act.CmdChat($"/p I don't know \"{order}\". I know follow, stay, attack, passive, aggressive, come, rest, status, setup, dismiss.");
                    break;
            }
        }

        void Quit() { Log("leaving"); Application.Quit(); }

        // ---- Thinking ----

        private void Update()
        {
            PlayerCharacter me = PlayerCharacter.Local;
            if (me == null || PlayerActions.Local == null || Time.time < nextThink) return;
            nextThink = Time.time + 0.2f;
            var motor = me.GetComponent<PlayerMotor>();
            var cfg = DevConfig.Bots;

            PlayerCharacter leader = Leader();
            if (leader != null) leaderSeen = Time.time;
            else if (Time.time - leaderSeen > cfg.leaderGoneQuitSeconds) { Log($"{leaderName} is gone"); Quit(); return; }

            if (me.Vitals.Dead.Value)
            {
                if (!wasDead) { Log("died"); PlayerActions.Local.CmdChat("/p Down! I'll be back."); }
                wasDead = true; fight = null; forced = null; resting = false;
                motor.BotGoal = null; motor.FaceTarget = null;
                return;
            }
            if (wasDead) { wasDead = false; Log("back on my feet"); nextTeleport = Time.time + 2f; }
            if (!setupDone || leader == null) { motor.BotGoal = null; return; }

            if (Time.time < readyUntil) { motor.BotGoal = null; return; }   // readying: stand still

            Combatant target = ChooseTarget(me, leader);
            if (target != fight)
            {
                Log(target != null ? $"fighting {target.DisplayName} ({Vector3.Distance(target.transform.position, me.transform.position):F0} m)" : "no enemies");
                fight = target;
            }

            if (fight != null) Fight(me, motor);
            else Idle(me, leader, motor);

            UseAbilities(me);
            Unstick(me, leader, motor);
        }

        void Fight(PlayerCharacter me, PlayerMotor motor)
        {
            if (resting) Sit(false);
            Combatant mine = me.GetComponent<Combatant>();
            if (mine.Target.Value != fight.NetworkObject) PlayerActions.Local.CmdTarget(fight.NetworkObject);
            if (!mine.Attacking.Value && Time.time > nextAttackCmd) { PlayerActions.Local.CmdAutoAttack(true); nextAttackCmd = Time.time + 1f; }
            Vector3 to = fight.transform.position - me.transform.position; to.y = 0;
            float d = to.magnitude, range = Mathf.Max(1.6f, role.range);
            if (d > range + 0.5f) { motor.BotGoal = fight.transform.position - to.normalized * (range * 0.75f); motor.BotWalk = false; }
            else motor.BotGoal = null;
            motor.FaceTarget = fight.transform;
        }

        void StopFighting()
        {
            fight = null;
            Combatant mine = PlayerCharacter.Local != null ? PlayerCharacter.Local.GetComponent<Combatant>() : null;
            if (mine != null && mine.Attacking.Value) PlayerActions.Local.CmdAutoAttack(false);
        }

        void Idle(PlayerCharacter me, PlayerCharacter leader, PlayerMotor motor)
        {
            Combatant mine = me.GetComponent<Combatant>();
            if (mine.Attacking.Value && Time.time > nextAttackCmd) { PlayerActions.Local.CmdAutoAttack(false); nextAttackCmd = Time.time + 1f; }
            motor.FaceTarget = null;
            var cfg = DevConfig.Bots;

            Vector3 home = following ? Slot(leader) : stayAt;
            float toHome = Flat(me.transform.position, home);
            float toLeader = Flat(me.transform.position, leader.transform.position);
            bool leaderMoving = LeaderSpeed(leader) > 0.6f;

            // Recover when the group is standing still.
            Vitals v = me.Vitals;
            if (!resting && !leaderMoving && !v.InCombat.Value && toLeader < cfg.follow.distance * 3f &&
                (v.HealthFraction < cfg.rest.healthBelow || (float)v.Energy.Value / Mathf.Max(1, v.MaxEnergy.Value) < cfg.rest.energyBelow))
                Sit(true);
            if (resting)
            {
                bool full = v.HealthFraction >= cfg.rest.standAt && (float)v.Energy.Value / Mathf.Max(1, v.MaxEnergy.Value) >= cfg.rest.standAt;
                if (full || (following && toLeader > cfg.follow.distance * 3f)) Sit(false);
                else { motor.BotGoal = null; return; }
            }

            if (following && toLeader > cfg.follow.teleportBeyond && Time.time > nextTeleport) { Teleport("too far behind"); return; }
            bool go = following ? (toHome > 1.5f && (leaderMoving || toLeader > cfg.follow.distance * 1.8f)) : toHome > 1.5f;
            if (go) { motor.BotGoal = home; motor.BotWalk = toHome < cfg.follow.walkWithin && LeaderSpeed(leader) < 5f; }
            else motor.BotGoal = null;
        }

        Vector3 Slot(PlayerCharacter leader)
        {
            var f = DevConfig.Bots.follow;
            float[] angles = f.slotAngles != null && f.slotAngles.Length > 0 ? f.slotAngles : new[] { 135f, 225f };
            int k = slot % angles.Length;
            float dist = f.distance + (k / 2) * 1f;
            Vector3 dir = Quaternion.Euler(0, leader.transform.eulerAngles.y + angles[k], 0) * Vector3.forward;
            return leader.transform.position + dir * dist;
        }

        Vector3 lastLeaderPos; float lastLeaderAt, leaderSpeed;
        float LeaderSpeed(PlayerCharacter leader)
        {
            float dt = Time.time - lastLeaderAt;
            if (dt >= 0.5f)
            {
                leaderSpeed = lastLeaderAt > 0 ? Flat(leader.transform.position, lastLeaderPos) / dt : 0f;
                lastLeaderPos = leader.transform.position;
                lastLeaderAt = Time.time;
            }
            return leaderSpeed;
        }

        void Sit(bool sit)
        {
            Vitals v = PlayerCharacter.Local.Vitals;
            if (v.Sitting.Value == sit) { resting = sit; return; }
            PlayerActions.Local.CmdSit(sit);
            resting = sit;
            Log(sit ? "resting" : "up");
        }

        void Teleport(string why)
        {
            nextTeleport = Time.time + 10f;
            Log($"teleporting to {leaderName} ({why})");
            PlayerActions.Local.CmdChat("/tpto " + leaderName);
        }

        void Unstick(PlayerCharacter me, PlayerCharacter leader, PlayerMotor motor)
        {
            var f = DevConfig.Bots.follow;
            if (!motor.BotGoal.HasValue) { progressAt = Time.time; progressPos = me.transform.position; return; }
            if (Flat(me.transform.position, progressPos) > 0.8f) { progressAt = Time.time; progressPos = me.transform.position; return; }
            float stuck = Time.time - progressAt;
            if (stuck > f.stuckSeconds * 0.4f && UnityEngine.Random.value < 0.25f) motor.BotJump = true;
            if (stuck > f.stuckSeconds && Time.time > nextTeleport && Flat(me.transform.position, leader.transform.position) > 10f)
            {
                Teleport("stuck");
                progressAt = Time.time;
            }
        }

        // ---- Who to fight ----

        PlayerCharacter Leader() =>
            FindObjectsByType<PlayerCharacter>().FirstOrDefault(p => string.Equals(p.CharacterName.Value, leaderName, StringComparison.OrdinalIgnoreCase));

        Combatant LeaderCombatant() => Leader()?.GetComponent<Combatant>();

        bool InGroup(Combatant c)
        {
            if (c == null || c.Pc == null) return false;
            string n = c.Pc.CharacterName.Value;
            return string.Equals(n, leaderName, StringComparison.OrdinalIgnoreCase) || c.Pc == PlayerCharacter.Local || group.Contains(n);
        }

        Npc[] Npcs()
        {
            if (Time.time - npcsAt > 0.5f) { npcs = FindObjectsByType<Npc>(); npcsAt = Time.time; }
            return npcs;
        }

        /// <summary>Enemies fighting someone in the group, plus whatever the leader is attacking.</summary>
        List<Combatant> Hostiles(PlayerCharacter leader, float range)
        {
            Combatant lc = leader.GetComponent<Combatant>();
            Combatant leaderTarget = lc != null && lc.Attacking.Value ? lc.TargetCombatant : null;
            var list = new List<Combatant>();
            foreach (Npc n in Npcs())
            {
                if (n == null || n.Combatant == null || !n.Combatant.Alive) continue;
                if (Flat(n.transform.position, leader.transform.position) > range) continue;
                if (n.Combatant == leaderTarget || n.Combatant == forced || InGroup(n.Combatant.TargetCombatant)) list.Add(n.Combatant);
            }
            return list;
        }

        Combatant ChooseTarget(PlayerCharacter me, PlayerCharacter leader)
        {
            var c = DevConfig.Bots.combat;
            if (forced != null && !forced.Alive) forced = null;
            Combatant mine = me.GetComponent<Combatant>();
            if (!aggressive)
            {
                // Passive: only hit back at what is hitting me.
                return Npcs().Where(n => n != null && n.Combatant != null && n.Combatant.Alive && n.Combatant.TargetCombatant == mine)
                    .Select(n => n.Combatant).OrderBy(x => Flat(x.transform.position, me.transform.position)).FirstOrDefault();
            }
            List<Combatant> hostiles = Hostiles(leader, Mathf.Max(c.assistRange, c.defendRange));
            hostiles.RemoveAll(h => Flat(h.transform.position, leader.transform.position) > c.chaseLimit);
            if (hostiles.Count == 0) return null;
            if (forced != null && hostiles.Contains(forced)) return forced;

            Combatant lc = leader.GetComponent<Combatant>();
            Combatant leaderTarget = lc != null && lc.Attacking.Value ? lc.TargetCombatant : null;
            switch (role.targeting)
            {
                case "peel":
                {
                    // A tank: pull whatever is on someone else, the leader first; keep what is on me.
                    Combatant onOther = hostiles.Where(h => h.TargetCombatant != null && h.TargetCombatant != mine)
                        .OrderBy(h => h.TargetCombatant == lc ? 0 : 1).ThenBy(h => Flat(h.transform.position, me.transform.position)).FirstOrDefault();
                    if (onOther != null) return onOther;
                    if (fight != null && hostiles.Contains(fight)) return fight;
                    return leaderTarget != null && hostiles.Contains(leaderTarget) ? leaderTarget : Nearest(hostiles, me);
                }
                case "weakest":
                    return hostiles.OrderBy(h => h.Vitals.HealthFraction).First();
                default:   // assist: the leader's target, else stay on mine, else the nearest
                    if (leaderTarget != null && hostiles.Contains(leaderTarget)) return leaderTarget;
                    if (fight != null && hostiles.Contains(fight)) return fight;
                    return Nearest(hostiles, me);
            }
        }

        static Combatant Nearest(List<Combatant> list, PlayerCharacter me) =>
            list.OrderBy(h => Flat(h.transform.position, me.transform.position)).FirstOrDefault();

        static float Flat(Vector3 a, Vector3 b) { a.y = 0; b.y = 0; return Vector3.Distance(a, b); }

        // ---- Abilities by rule ----

        void UseAbilities(PlayerCharacter me)
        {
            if (Time.time < nextAbility || Time.time < readyUntil || rules.Count == 0) return;
            if (cooldowns.TryGetValue("", out float gcd) && Time.time < gcd) return;
            PlayerLeaderCache = Leader();
            foreach (Rule r in rules)
            {
                AbilityDef d = GameData.Get().Ability(r.Ability);
                if (d == null) { Warn("no ability " + r.Ability); continue; }
                if (!PlayerView.Current.abilities.Contains(d.id)) continue;
                if (cooldowns.TryGetValue(d.id, out float until) && Time.time < until) continue;
                if (me.Vitals.Energy.Value < Mathf.CeilToInt(me.Vitals.MaxEnergy.Value * d.cost)) continue;
                if (d.target == AbilityTarget.Enemy && (fight == null || Flat(fight.transform.position, me.transform.position) > d.range)) continue;
                if (!r.Conditions.All(cond => Check(cond, me))) continue;
                Log($"use {d.id} ({r.Source})");
                PlayerActions.Local.CmdUseAbility(d.id);
                nextAbility = Time.time + DevConfig.Bots.combat.abilityGap;
                cooldowns[d.id] = Time.time + 1f;   // until the server's real cooldown arrives
                return;
            }
        }

        PlayerCharacter PlayerLeaderCache;

        void Warn(string m) { if (warned.Add(m)) Log(m); }

        /// <summary>The rule words. "not" in front of any of them turns it round.</summary>
        bool Check(Cond c, PlayerCharacter me)
        {
            if (c.Not) return !CheckWord(c, me);
            return CheckWord(c, me);
        }

        bool CheckWord(Cond c, PlayerCharacter me)
        {
            Vitals v = me.Vitals;
            Combatant mine = me.GetComponent<Combatant>();
            float en = (float)v.Energy.Value / Mathf.Max(1, v.MaxEnergy.Value);
            PlayerCharacter leader = PlayerLeaderCache;
            List<Combatant> hostiles = leader != null ? Hostiles(leader, DevConfig.Bots.combat.defendRange) : new List<Combatant>();
            switch (c.Word)
            {
                case "always": return true;
                case "fighting": return fight != null;
                case "healthbelow": return v.HealthFraction < c.Value;
                case "healthabove": return v.HealthFraction > c.Value;
                case "energybelow": return en < c.Value;
                case "energyabove": return en > c.Value;
                case "leaderhealthbelow": return leader != null && leader.Vitals.HealthFraction < c.Value;
                case "grouphealthbelow":
                    return FindObjectsByType<PlayerCharacter>().Any(p => InGroup(p.GetComponent<Combatant>()) && !p.Vitals.Dead.Value && p.Vitals.HealthFraction < c.Value &&
                                                                    Flat(p.transform.position, me.transform.position) < 12f);
                case "targethealthabove": return fight != null && fight.Vitals.HealthFraction > c.Value;
                case "targethealthbelow": return fight != null && fight.Vitals.HealthFraction < c.Value;
                case "targetonme": return fight != null && fight.TargetCombatant == mine;
                case "targetwindup": return fight != null && fight.Fx != null && (fight.Fx.Has(EffectIds.WindupBeam) || fight.Fx.Has(EffectIds.WindupRecall));
                case "enemyonme": return hostiles.Any(h => h.TargetCombatant == mine);
                case "enemyonleader": return leader != null && hostiles.Any(h => h.TargetCombatant != null && h.TargetCombatant.Pc == leader);
                case "enemiesnear": return hostiles.Count(h => Flat(h.transform.position, me.transform.position) < 10f) >= c.Value;
                case "enemiesongroup": return hostiles.Count >= c.Value;
                case "chance": return UnityEngine.Random.value < c.Value;
            }
            Warn("unknown rule word " + c.Word);
            return false;
        }

        struct Cond { public string Word; public float Value; public bool Not; }

        sealed class Rule
        {
            public string Ability, Source;
            public List<Cond> Conditions = new List<Cond>();

            /// <summary>"taunt if not targetOnMe and targetHealthAbove 0.2"; no "if" means always.</summary>
            public static Rule Parse(string text)
            {
                if (string.IsNullOrWhiteSpace(text)) return null;
                string[] halves = text.Split(new[] { " if " }, 2, StringSplitOptions.None);
                var r = new Rule { Ability = halves[0].Trim(), Source = text.Trim() };
                if (halves.Length > 1)
                    foreach (string part in halves[1].Split(new[] { " and " }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        string[] w = part.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        if (w.Length == 0) continue;
                        var c = new Cond();
                        int i = 0;
                        if (w[0].ToLowerInvariant() == "not" && w.Length > 1) { c.Not = true; i = 1; }
                        c.Word = w[i].ToLowerInvariant();
                        c.Value = i + 1 < w.Length && float.TryParse(w[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? f : 0f;
                        r.Conditions.Add(c);
                    }
                return r;
            }
        }
    }
}
