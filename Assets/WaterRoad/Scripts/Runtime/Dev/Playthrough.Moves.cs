using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.AI;
using WaterRoad.Combat;
using WaterRoad.Data;
using WaterRoad.Net;
using WaterRoad.World;

namespace WaterRoad
{
    /// <summary>
    /// The playthrough bot's legs and hands: walking the NavMesh and noticing when it is stuck, fighting and
    /// timing the fights, resting, dressing, and coming back from the dead.
    /// </summary>
    public sealed partial class Playthrough
    {
        /// <summary>No headway along the path for this long is a snag; still none after three tries to shake loose, stuck.</summary>
        const float SnagSeconds = 5f;
        const float FreezeSeconds = 150f;

        static PlayerCharacter Me => PlayerCharacter.Local;
        static PlayerView View => PlayerView.Current;
        static Vector3 Here => Me.transform.position;
        static PlayerMotor Motor => Me.GetComponent<PlayerMotor>();
        static Combatant Mine => Me.GetComponent<Combatant>();
        static bool DownNow => Me != null && Me.Vitals.Dead.Value;
        /// <summary>Dead, and until ComeBack has dealt with it: you wake at the stone within seconds, and a death
        /// nobody looked at in time would go uncounted (and its sickness unrested).</summary>
        static bool Dead => DownNow || fell;
        static bool fell;
        static int Level => Me != null ? Me.Level.Value : 1;
        static float Flat(Vector3 a, Vector3 b) { a.y = 0; b.y = 0; return Vector3.Distance(a, b); }

        bool god, wasDead, arrived;
        string lastKiller = "something";
        string beaten;   // the last enemy won against, by its def id
        int lastLevel = 1;
        float lastStirred, readyUntil, nextAbility, nextSkin;
        Vector3 stirredAt;
        readonly Dictionary<string, float> cooldowns = new Dictionary<string, float>();
        readonly Dictionary<int, float> leaveAlone = new Dictionary<int, float>();      // enemies given up on, until when
        readonly Dictionary<NpcSpawner, float> lookedAt = new Dictionary<NpcSpawner, float>();
        readonly List<string> pressed = new List<string>();      // skills used in the fight now on
        readonly HashSet<string> wontWear = new HashSet<string>();

        static Npc[] npcs = new Npc[0];
        static float npcsAt = -1f;
        static Npc[] Npcs()
        {
            if (Time.time - npcsAt > 0.4f || Time.time < npcsAt) { npcs = FindObjectsByType<Npc>(); npcsAt = Time.time; }
            return npcs;
        }

        static bool Living(Npc n) => n != null && n.Vitals != null && n.Combatant != null && n.IsSpawned && !n.Vitals.Dead.Value;

        void OnCooldown(string id, float s) => cooldowns[id] = Time.time + s;
        void OnReadying(string name, float s) => readyUntil = s > 0 ? Time.time + s + 0.2f : 0f;

        int waves;   // the basement's, as announced
        void OnChat(ChatMessage m)
        {
            if (m.Text == null) return;
            Match k;
            if ((k = Regex.Match(m.Text, @"\(Wave (\d+) of (\d+)\.\)")).Success)
            {
                waves++;
                if (int.Parse(k.Groups[1].Value) > int.Parse(k.Groups[2].Value)) Note("snag", "The basement counts its waves wrong", $"The message says \"{k.Value}\".", true);
            }
            if ((k = Regex.Match(m.Text, @"^You were killed by (.+)\.$")).Success) lastKiller = k.Groups[1].Value;
            else if (leg != null && (k = Regex.Match(m.Text, @"^You gain (\d+) experience")).Success) { leg.xp += int.Parse(k.Groups[1].Value); lastStirred = Time.realtimeSinceStartup; }
            else if (leg != null && m.Text.StartsWith("You have slain ")) { leg.kills++; lastStirred = Time.realtimeSinceStartup; }
        }

        // ---- Every frame: deaths, levels, a run gone quiet, a lost connection ----

        private void Update()
        {
            if (!running || over) return;
            float now = Time.realtimeSinceStartup;
            if (Me == null)
            {
                Note("exception", "Lost the character: the connection to the server dropped", "The server may have crashed: see the server log.");
                Finish();
                return;
            }
            if (DownNow && !wasDead) { fell = true; StartCoroutine(RecordDeath()); }
            wasDead = DownNow;
            if (Level != lastLevel)
            {
                if (Level > lastLevel) rep.levels.Add(new PlaythroughReport.LevelRow { level = Level, at = Clock, leg = leg?.title ?? "" });
                lastLevel = Level;
            }
            if (Cutscenes.Cutscene.Playing || Flat(Here, stirredAt) > 3f || Me.Vitals.InCombat.Value || Me.Vitals.Sitting.Value || leg?.id == "intro") { stirredAt = Here; lastStirred = now; }
            if (now - lastStirred > FreezeSeconds)
            {
                lastStirred = now;
                Note("softlock", $"Nothing happened for {FreezeSeconds:F0} seconds", "No movement, fight, rest or experience while on: " + (leg?.title ?? "?"), true);
            }
            if (now < nextSave) return;
            nextSave = now + 5f;
            if (Hud.IsOpen(Hud.Window.Log)) Hud.Close(Hud.Window.Log);   // it opens itself for a new thread and hides every screenshot
            rep.seconds = Clock;
            rep.level = Level;
            rep.Save(ReportFile);
        }

        IEnumerator RecordDeath()
        {
            var d = new PlaythroughReport.DeathRow { at = Clock, x = Here.x, z = Here.z, leg = leg?.title ?? "", level = Level, assisted = god };
            if (leg != null) leg.deaths++;
            rep.deaths.Add(d);
            yield return new WaitForSeconds(0.6f);   // the killer's name comes by chat
            d.cause = lastKiller;
            Say($"died to {d.cause} at ({d.x:F0}, {d.z:F0})");
        }

        /// <summary>Dead: wait for the stone, shut the dream, sit out the sickness.</summary>
        IEnumerator ComeBack()
        {
            Motor.BotGoal = null;
            float until = Time.time + 20f;
            while (DownNow && Time.time < until) yield return null;
            if (DownNow)
            {
                Note("softlock", "Died and never woke at a stone", "Still dead after 20 s.", true);
                yield return Assist("/heal");
                yield return new WaitForSeconds(5f);
                if (DownNow) { Finish(); while (true) yield return null; }
            }
            fell = false;
            yield return new WaitForSeconds(1.5f);
            Hud.CloseFlash();
            yield return Rest(Rules.RebirthSeconds(Level));
        }

        // ---- Walking ----

        /// <summary>A spot given only as x and z, put on the ground there.</summary>
        static Vector3 Grounded(Vector3 p) { float g = Water.GroundY(p); if (!float.IsNegativeInfinity(g)) p.y = g; return p; }

        static Vector3 OnFoot(Vector3 p) => NavMesh.SamplePosition(p, out NavMeshHit h, 6f, Water.LandMask) ? h.position + Vector3.up * 0.2f : p;

        static float PathLength(Vector3[] c) { float n = 0; for (int i = 1; i < c.Length; i++) n += Vector3.Distance(c[i - 1], c[i]); return n; }

        /// <summary>The next corner worth steering for: the first more than a step away.</summary>
        static Vector3 NextCorner(Vector3[] corners, Vector3 to)
        {
            for (int i = 1; i < corners.Length; i++) if (Flat(corners[i], Here) > 1.6f) return corners[i];
            return to;
        }

        bool FindWay(Vector3 to, NavMeshPath path)
        {
            // From what is underfoot if it can be walked: the nearest ground within 4 m can be a bridge deck overhead.
            if (!(NavMesh.SamplePosition(Here, out NavMeshHit a, 0.6f, Water.LandMask) || NavMesh.SamplePosition(Here, out a, 4f, Water.LandMask)) || !NavMesh.SamplePosition(to, out NavMeshHit b, 6f, Water.LandMask)) return false;
            return NavMesh.CalculatePath(a.position, b.position, Water.LandMask, path) && path.corners.Length > 0;
        }

        /// <summary>Walks to a place, fighting whatever attacks on the way. Sets <see cref="arrived"/>; ends early on
        /// death or when the time is up.</summary>
        IEnumerator Go(Vector3 to, float stop, float seconds)
        {
            arrived = false;
            if (Me.Vitals.Sitting.Value) { PlayerActions.Local.CmdSit(false); yield return new WaitForSeconds(0.4f); }
            var path = new NavMeshPath();
            Vector3[] corners = new Vector3[0];
            float until = Time.time + seconds, nextPath = 0f, best = float.MaxValue, headway = Time.time, mark = Time.time;
            int shakes = 0;
            float begun = Time.time;
            while (!Dead && Time.time < until && !TimeUp)
            {
                if (sceneOver > begun)
                {
                    // A cutscene came between, and may have moved us: none of its time counts against this walk.
                    until += sceneOver - Mathf.Max(begun, headway); begun = Time.time;
                    headway = mark = Time.time; best = float.MaxValue; nextPath = 0f; shakes = 0;
                }
                if (Flat(Here, to) <= stop && Mathf.Abs(Here.y - to.y) < 5f) { arrived = true; break; }
                Combatant on = AttackerOnMe();
                if (on != null)
                {
                    rep.walking += Time.time - mark;
                    yield return Fight(on, 300f);   // a named one takes minutes alone; a fight going nowhere ends itself after 25 s
                    if (!Dead && AttackerOnMe() == null) yield return Rest();
                    mark = headway = Time.time; best = float.MaxValue; nextPath = 0f;
                    continue;
                }
                if (Time.time >= nextPath)
                {
                    nextPath = Time.time + 0.5f;
                    if (!FindWay(to, path))
                    {
                        if (!NavMesh.SamplePosition(to, out NavMeshHit _, 6f, Water.LandMask))
                        {
                            // The goal's fault, not this spot's: jumping there would drop the bot through the ground.
                            Note("bot", $"The bot was sent to a place with no walkable ground: ({to.x:F0}, {to.y:F0}, {to.z:F0})", "It gave up on this walk.", true);
                            yield return new WaitForSeconds(1f);   // callers try again at once
                            break;
                        }
                        Note("stuck", "No footing here to walk from", $"The bot was at ({Here.x:F0}, {Here.y:F1}, {Here.z:F0}), off the walkable ground, on its way to ({to.x:F0}, {to.z:F0}).", true);
                        assists++; rep.cheats++;
                        Motor.Teleport(OnFoot(to), 0f);
                        yield return new WaitForSeconds(1f);
                        continue;
                    }
                    corners = path.corners;
                    float left = PathLength(corners);
                    if (left < best - 1.5f) { best = left; headway = Time.time; if (shakes > 0) shakes = 0; }
                    // The path ends short: walk it anyway, and only complain at the end of it.
                    if (path.status == NavMeshPathStatus.PathPartial && Flat(corners[corners.Length - 1], Here) < 2f)
                    {
                        Note("stuck", "No way through on foot", $"The walkable ground ends at ({Here.x:F0}, {Here.y:F1}, {Here.z:F0}), {Flat(Here, to):F0} m short of ({to.x:F0}, {to.z:F0}).", true);
                        assists++; rep.cheats++;
                        Motor.Teleport(OnFoot(to), 0f);
                        yield return new WaitForSeconds(1f);
                        best = float.MaxValue; headway = Time.time;
                        continue;
                    }
                }
                // The dungeon's stairs down aren't on the NavMesh, only a link past them: from their top step the way found
                // leads back to the link's start, and the bot dithered on the lip. In front of them (north), just walk down.
                Vector3 aim = Here.y - to.y > 2f && DungeonLayout.Inside(Here) && Mathf.Abs(Here.x - to.x) < 3f && Here.z > to.z && Here.z - to.z < 7.5f ? to : NextCorner(corners, to);
                Motor.BotWalk = false;
                Motor.BotGoal = aim;
                if (Time.time - headway > SnagSeconds)
                {
                    shakes++;
                    headway = Time.time;
                    if (shakes >= 4)
                    {
                        Note("stuck", "Stuck: could not walk on", $"Held toward ({aim.x:F0}, {aim.y:F1}, {aim.z:F0}) for {SnagSeconds * 4:F0} s, with jumps and sidesteps, and got nowhere.", true);
                        assists++; rep.cheats++;
                        Vector3 on2 = Here + (aim - Here).normalized * Mathf.Min(8f, Vector3.Distance(aim, Here));
                        Motor.Teleport(OnFoot(on2), Motor.Yaw);
                        shakes = 0; best = float.MaxValue;
                        yield return new WaitForSeconds(0.5f);
                        continue;
                    }
                    if (shakes == 1) Note("snag", "Caught on something for a few seconds", $"On the way toward ({aim.x:F0}, {aim.z:F0}).");
                    // Shake loose: jump, then a step to one side, then the other.
                    Vector3 side = Quaternion.Euler(0, shakes == 2 ? 80f : shakes == 3 ? -80f : 0f, 0) * (aim - Here).normalized * 5f;
                    Motor.BotJump = true;
                    float t = Time.time + 1.2f;
                    while (Time.time < t && !Dead) { Motor.BotGoal = Here + side; yield return null; }
                    nextPath = 0f;
                }
                yield return null;
            }
            if (Me != null) Motor.BotGoal = null;
            rep.walking += Time.time - mark;
        }

        /// <summary>Walk up to something and press E on it, as the prompt would.</summary>
        IEnumerator PressE(string id)
        {
            IInteractable i = Interactables.Find(id);
            if (i == null) { Note("softlock", "Nothing there to use: " + id, "The scene has no such thing for the client to press E on."); yield break; }
            yield return Go(i.Position, Mathf.Max(1.8f, i.Range * 0.6f), 240f);
            if (!arrived) yield break;
            PlayerActions.Local.CmdInteract(id);
            yield return new WaitForSeconds(1.2f);
        }

        // ---- Fighting ----

        Combatant AttackerOnMe()
        {
            Combatant mine = Mine;
            return Npcs().Where(n => Living(n) && n.Combatant.TargetCombatant == mine && !LeftAlone(n) && Flat(n.transform.position, Here) < 32f && Mathf.Abs(n.transform.position.y - Here.y) < 6f)
                .OrderBy(n => Flat(n.transform.position, Here)).Select(n => n.Combatant).FirstOrDefault();
        }

        bool LeftAlone(Npc n) => leaveAlone.TryGetValue(n.GetInstanceID(), out float t) && Time.time < t;

        /// <summary>Fights one enemy to the end and writes the fight down. The clock starts at the first blow
        /// either way, so walking up to it doesn't count.</summary>
        IEnumerator Fight(Combatant c, float seconds)
        {
            if (c == null || c.Npc == null) yield break;
            Npc foe = c.Npc;
            string defId = foe.DefId.Value;
            var row = new PlaythroughReport.FightRow { enemy = foe.DisplayName, enemyLevel = foe.Level.Value, level = Level, leg = leg?.title ?? "", at = Clock, assisted = god, hpStart = Me.Vitals.HealthFraction };
            if (Me.Vitals.Sitting.Value) PlayerActions.Local.CmdSit(false);
            PlayerActions.Local.CmdTarget(foe.NetworkObject);
            yield return new WaitForSeconds(0.3f);
            var path = new NavMeshPath();
            Vector3[] corners = new Vector3[0];
            float t0 = Time.time, until = t0 + seconds, first = -1f, moved = Time.time, nextPath = 0f, nextSwing = 0f;
            int foeHp = c.Vitals.Health.Value, myHp = Me.Vitals.Health.Value;
            string result = "gave up";
            pressed.Clear();
            while (Time.time < until)
            {
                if (Dead) { result = "died"; break; }
                if (sceneOver > t0) { result = "vanished"; break; }   // a cutscene ended the fight
                if (foe == null || !foe.IsSpawned) { result = "vanished"; break; }
                if (c.Vitals.Dead.Value) { result = "won"; break; }
                if (c.Vitals.Health.Value != foeHp || Me.Vitals.Health.Value < myHp)
                {
                    if (first < 0f) first = Time.time;
                    if (c.Vitals.Health.Value != foeHp) moved = Time.time;
                }
                foeHp = c.Vitals.Health.Value; myHp = Me.Vitals.Health.Value;
                int on = Npcs().Count(n => Living(n) && n.Combatant.TargetCombatant == Mine && Flat(n.transform.position, Here) < 30f);
                row.attackers = Mathf.Max(row.attackers, on);
                if (Time.time - moved > 25f) break;   // not a scratch on it in 25 s: out of reach, or it went home

                Combatant mine = Mine;
                if (Time.time > nextSwing)
                {
                    nextSwing = Time.time + 1f;
                    if (mine.Target.Value != foe.NetworkObject) PlayerActions.Local.CmdTarget(foe.NetworkObject);
                    else if (!mine.Attacking.Value) PlayerActions.Local.CmdAutoAttack(true);
                }
                bool windup = foe.Fx != null && foe.Fx.Has(EffectIds.WindupBeam);
                float d = Flat(foe.transform.position, Here);
                if (Time.time < readyUntil) Motor.BotGoal = null;
                else if (d > 2.2f)
                {
                    if (Time.time >= nextPath) { nextPath = Time.time + 0.4f; corners = FindWay(foe.transform.position, path) ? path.corners : new Vector3[0]; }
                    Motor.BotGoal = NextCorner(corners, foe.transform.position);
                }
                else Motor.BotGoal = null;
                UseSkills(c, d, windup);
                yield return null;
            }
            if (Me != null) Motor.BotGoal = null;
            row.result = result;
            row.skills = string.Join(", ", pressed);
            row.seconds = first < 0f ? 0f : Time.time - first;
            row.hpEnd = Me != null ? Me.Vitals.HealthFraction : 0f;
            rep.fighting += Time.time - t0;
            if (first >= 0f) rep.fights.Add(row);
            if (result == "won") beaten = defId;
            Say($"fight {row.enemy} L{row.enemyLevel} at my L{row.level}: {result} in {row.seconds:F1} s, health {row.hpStart:P0} to {row.hpEnd:P0}, {row.attackers} on me, skills: {(row.skills == "" ? "none" : row.skills)}");
            if (result == "gave up")
            {
                if (foe != null) leaveAlone[foe.GetInstanceID()] = Time.time + 60f;
                PlayerActions.Local.CmdTarget(null);
                if (first >= 0f || (foe != null && foe.Combatant.TargetCombatant == Mine))
                    Note("snag", "A fight that would not end: " + row.enemy, "Nothing could hurt it for 25 s, or it ran past its time. It may be out of reach.", true);
            }
            yield return new WaitForSeconds(0.6f);
        }

        /// <summary>What a sensible player presses, best first.</summary>
        void UseSkills(Combatant foe, float distance, bool windup)
        {
            if (Time.time < nextAbility || Time.time < readyUntil) return;
            Vitals v = Me.Vitals;
            float hp = v.HealthFraction, energy = (float)v.Energy.Value / Mathf.Max(1, v.MaxEnergy.Value), theirs = foe.Vitals.HealthFraction;
            string pick =
                hp < 0.45f && Can("med_kit") ? "med_kit" :
                hp < 0.4f && Can("field_mend") ? "field_mend" :
                hp < 0.5f && Can("mend") ? "mend" :
                windup && Can("galvanic_snare", foe, distance) ? "galvanic_snare" :
                hp < 0.7f && Can("brace") ? "brace" :
                Time.time > nextSkin && Can("charge_skin") ? "charge_skin" :
                theirs > 0.5f && hp > 0.6f && Can("warcry") ? "warcry" :
                theirs > 0.5f && Can("electrify", foe, distance) ? "electrify" :
                Can("spark", foe, distance) ? "spark" :
                Can("kick", foe, distance) ? "kick" :
                energy < 0.2f && hp > 0.8f && Can("recharge") ? "recharge" : null;
            if (pick == null) return;
            if (pick == "charge_skin") nextSkin = Time.time + 170f;
            PlayerActions.Local.CmdUseAbility(pick);
            pressed.Add(pick);
            nextAbility = Time.time + 1.3f;
            cooldowns[pick] = Time.time + 1.5f;   // until the server's own cooldown arrives
        }

        bool Can(string id, Combatant foe = null, float distance = 0f)
        {
            if (!View.abilities.Contains(id)) return false;
            if (cooldowns.TryGetValue(id, out float t) && Time.time < t) return false;
            if (cooldowns.TryGetValue("", out float g) && Time.time < g) return false;
            AbilityDef d = GameData.Get().Ability(id);
            if (d == null || Me.Vitals.Energy.Value < Mathf.CeilToInt(Me.Vitals.MaxEnergy.Value * d.cost)) return false;
            return foe == null || (distance <= d.range && Combatant.Sees(Mine, foe));
        }

        // ---- Hunting ----

        /// <summary>One hunt: the nearest enemy that fits, or a walk to where the world keeps them. Ends after one
        /// fight, so the caller can look at how things stand.</summary>
        IEnumerator HuntOne(Func<string, bool> wanted, int minLevel, int maxLevel, float maxX, float budget, Vector3? centre = null, float range = 9999f)
        {
            yield return CloseDialogs();
            yield return SpendPoints();
            yield return DressUp();
            yield return Rest();
            if (Dead) yield break;
            Vector3 mid = centre ?? Here;
            bool Fits(Vector3 p) => p.x < maxX && Flat(p, mid) < range && !Monolith.InSafeZone(p) && !DungeonLayout.Inside(p) && (p.z > WorldLayout.RiverZ(p.x)) == (Here.z > WorldLayout.RiverZ(Here.x));
            Npc prey = Npcs().Where(n => Living(n) && wanted(n.DefId.Value) && n.Level.Value >= minLevel && n.Level.Value <= maxLevel && !LeftAlone(n)
                    && string.IsNullOrEmpty(n.NameOverride.Value) && n.Combatant.TargetCombatant == null && Fits(n.transform.position) && Flat(n.transform.position, Here) < 90f)
                .OrderBy(n => Flat(n.transform.position, Here)).FirstOrDefault();
            if (prey != null)
            {
                yield return Go(prey.transform.position, 16f, 40f);
                if (Dead) yield break;
                if (!Living(prey)) yield break;
                if (arrived) yield return Fight(prey.Combatant, 90f);
                else leaveAlone[prey.GetInstanceID()] = Time.time + 60f;
                yield break;
            }
            // Nobody in sight: the spawn points are in the scene, so go where they live, the nearest not just looked at.
            NpcSpawner den = NpcSpawner.All.Where(s => s != null && wanted(s.enemyId) && s.maxLevel >= minLevel && s.minLevel <= maxLevel && string.IsNullOrEmpty(s.nameOverride) && Fits(s.transform.position)
                    && (!lookedAt.TryGetValue(s, out float t) || Time.time - t > 75f))
                .OrderBy(s => Flat(s.transform.position, Here)).FirstOrDefault();
            if (den == null) { yield return new WaitForSeconds(3f); yield break; }
            lookedAt[den] = Time.time;
            yield return Go(den.transform.position, 14f, Mathf.Clamp(budget, 10f, 180f));
        }

        // ---- Resting, points and gear ----

        /// <summary>Sits until fit to fight, or for at least the seconds given; gets up if something comes.</summary>
        IEnumerator Rest(float atLeast = 0f)
        {
            Vitals v = Me.Vitals;
            float Energy() => (float)v.Energy.Value / Mathf.Max(1, v.MaxEnergy.Value);
            if (god || Dead || (atLeast <= 0f && v.HealthFraction > 0.65f && Energy() > 0.3f)) yield break;
            float t0 = Time.time, until = t0 + Mathf.Max(90f, atLeast);
            Motor.BotGoal = null;
            float nextSit = 0f;
            while (Time.time < until && !Dead && AttackerOnMe() == null)
            {
                if (Time.time - t0 >= atLeast && v.HealthFraction >= 0.92f && Energy() >= 0.7f) break;
                if (!v.Sitting.Value && !v.InCombat.Value && Time.time > nextSit) { PlayerActions.Local.CmdSit(true); nextSit = Time.time + 2f; }
                yield return new WaitForSeconds(0.25f);
            }
            if (!Dead && v.Sitting.Value) { PlayerActions.Local.CmdSit(false); yield return new WaitForSeconds(0.4f); }
            rep.resting += Time.time - t0;
        }

        IEnumerator SpendPoints()
        {
            string[] want = classId == Classes.Warrior ? new[] { "STR", "CON" } : new[] { "INT", "CON" };
            for (int i = 0; i < 12 && Me.UnspentStats.Value > 0; i++)
            {
                PlayerActions.Local.CmdSpendStat(Array.IndexOf(Stats.Names, want[i % 2]));
                yield return new WaitForSeconds(0.3f);
            }
        }

        float Worth(ItemDef d)
        {
            if (d == null) return 0f;
            float stats = 0f;
            for (int i = 0; i < 6; i++) stats += d.stats[i];
            Stats me = Me.Stats.Value;
            float swing = d.damageType == DamageType.Physical ? me.STR : me.INT;
            return d.Dps * 10f * (1f + 0.03f * (swing - 10f)) + d.armour + d.block * 40f + stats * 2f + d.light;
        }

        /// <summary>Puts on anything in the bag better than what is worn in its place. No bows (the bot fights close)
        /// and no second weapon.</summary>
        IEnumerator DressUp()
        {
            yield return PutOnBetter();
            // With the gear side nearly full, throw away spare plain gear, as a player would: a full side loses what plain things drop next.
            if (BagUsed >= Bags.GearSlots) Note("snag", "The gear bag was full", $"All {Bags.GearSlots} slots used at level {Level}: plain gear found now is left behind. The bot throws away spare gear from here.");
            if (SlotsUsed(true) >= Bags.MaterialSlots) Note("snag", "The materials bag was full", $"All {Bags.MaterialSlots} slots used at level {Level}: plain materials found now are left behind.");
            GameData gd = GameData.Get();
            while (!Dead && BagUsed > Bags.GearSlots - 6)
            {
                PlayerView.Slot spare = View.bag.FirstOrDefault(b => gd.Item(b.item) is ItemDef d && d.Equippable && !Bags.Kept(d));
                if (spare.item == null) yield break;
                int before = BagUsed;
                PlayerActions.Local.CmdItem("destroy", spare.slot, null);
                yield return new WaitForSeconds(0.5f);
                if (BagUsed >= before) yield break;
            }
        }

        /// <summary>Slots used on one side of the bag.</summary>
        static int SlotsUsed(bool materials) => View.bag.Count(b => b.item != null && b.count > 0 && Bags.TryParse(b.slot, out bool m, out _) && m == materials);
        static int BagUsed => SlotsUsed(false);   // the gear side

        IEnumerator PutOnBetter()
        {
            GameData gd = GameData.Get();
            for (int guard = 0; guard < 12 && !Dead; guard++)
            {
                PlayerView.Slot best = default;
                foreach (PlayerView.Slot b in View.bag)
                {
                    ItemDef d = gd.Item(b.item);
                    if (d == null || !d.Equippable || d.slot == EquipSlot.Implant || d.ranged || wontWear.Contains(b.item)) continue;
                    ItemDef worn = View.equipped.Where(e => e.slot.StartsWith("eq:" + d.slot)).Select(e => gd.Item(e.item)).OrderBy(Worth).FirstOrDefault();
                    if (worn == null || Worth(d) > Worth(worn) + 0.5f) { best = b; break; }
                }
                if (best.item == null) yield break;
                ItemDef put = gd.Item(best.item);
                PlayerActions.Local.CmdItem("equip", best.slot, put.slot == EquipSlot.MainHand ? "eq:MainHand" : null);
                yield return new WaitForSeconds(0.7f);
                // Not on (it doesn't go there, or needs something the bot hasn't got): don't ask again.
                if (!View.equipped.Any(e => e.item == best.item)) wontWear.Add(best.item);
            }
        }
    }
}
