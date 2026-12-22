using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using FishNet.Connection;
using FishNet.Transporting;
using UnityEngine;
using WaterRoad.Combat;
using WaterRoad.Data;
using WaterRoad.Net;
using WaterRoad.World;

namespace WaterRoad.Server
{
    /// <summary>
    /// The server's side of bug reports (F8, Runtime/Dev/BugReports.cs). It answers with the character's whole
    /// state, and on a dev server it can put a player into a report: same place, level, gear, quests, health and
    /// hour, with an enemy like the one they were fighting. While someone visits a report nothing about their
    /// character is saved, so going back (or logging out) returns exactly the character they left.
    ///
    /// Not restored: the rest of the world. Bosses, crawls, companions' bodies and other enemies stay as they are now.
    /// </summary>
    public sealed partial class GameServer
    {
        const float ReportLogSeconds = 30f, ReportNearMetres = 60f, SameEnemyMetres = 40f;
        const int ReportNearMost = 25;

        public sealed partial class Session
        {
            /// <summary>In a bug report (dev): the character is not saved until they go back.</summary>
            public bool Visiting;
            public float HourBeforeVisit;
            public Npc VisitNpc;            // the stand-in enemy put there for them...
            public int VisitNpcObject;      // ...and its object id: bodies are pooled, so another may wear it later
        }

        void RegisterReports(bool on)
        {
            var sm = networkManager.ServerManager;
            if (on) { sm.RegisterBroadcast<BugStateRequest>(OnBugStateRequest); sm.RegisterBroadcast<BugVisitRequest>(OnBugVisit); }
            else { sm.UnregisterBroadcast<BugStateRequest>(OnBugStateRequest); sm.UnregisterBroadcast<BugVisitRequest>(OnBugVisit); }
        }

        void OnBugStateRequest(NetworkConnection conn, BugStateRequest msg, Channel channel)
        {
            if (!sessions.TryGetValue(conn, out Session s) || s.Player == null || s.Character == null) return;
            BugState st = CaptureState(s);
            Log($"bug report from {s.Name} at ({st.position.x:F1},{st.position.y:F1},{st.position.z:F1})");
            networkManager.ServerManager.Broadcast(conn, new BugStateReply { Id = msg.Id, State = st.Pack() });
        }

        BugState CaptureState(Session s)
        {
            CharacterRecord c = s.Character;
            Vector3 me = s.Player.transform.position;
            var st = new BugState
            {
                name = c.Name, era = c.Era ?? "", expertise = c.Expertise ?? "", bound = c.BoundMonolith ?? "", hotbar = c.Hotbar ?? "",
                level = c.Level, xp = c.Xp, introSeen = c.IntroSeen, lastDawn = c.LastDawn,
                position = me, yaw = s.Player.transform.eulerAngles.y,
                zone = DungeonLayout.FloorAt(me)?.name ?? WorldLayout.BiomeName(WorldLayout.BiomeAt(me)),
                health = s.Vitals.Health.Value, maxHealth = s.Vitals.MaxHealth.Value,
                energy = s.Vitals.Energy.Value, maxEnergy = s.Vitals.MaxEnergy.Value,
                dead = s.Vitals.Dead.Value, sitting = s.Vitals.Sitting.Value, inCombat = s.Vitals.InCombat.Value,
                hour = DayNight.Hour,
                log = RecentLog.Last(ReportLogSeconds),
            };
            for (int i = 0; i < 6; i++) st.allocated[i] = c.Allocated[i];
            foreach (EffectState e in s.Effects.All())
                st.effects.Add(new BugState.Effect { id = e.Id, magnitude = e.Magnitude, secondsLeft = s.Effects.Remaining(e) });
            foreach (var kv in c.Items.OrderBy(k => k.Key))
                if (kv.Value.count > 0) st.items.Add(new PlayerView.Slot { slot = kv.Key, item = kv.Value.item, count = kv.Value.count });
            foreach (var kv in c.ExpertiseRanks) st.ranks.Add(new BugState.Rank { expertise = kv.Key, rank = kv.Value });
            foreach (var kv in c.Flags.OrderBy(k => k.Key)) st.flags.Add(new BugState.Flag { key = kv.Key, value = kv.Value });

            Combatant target = CombatantOf(s)?.TargetCombatant;
            st.hasTarget = target != null;
            if (target != null) st.target = Describe(target, me);
            foreach (Npc n in Npc.All.Where(n => n != null && Vector3.Distance(n.transform.position, me) <= ReportNearMetres)
                .OrderBy(n => Vector3.Distance(n.transform.position, me)).Take(ReportNearMost))
                st.near.Add(Describe(n.Combatant, me));
            return st;
        }

        static BugState.Creature Describe(Combatant c, Vector3 from)
        {
            Npc n = c.Npc;
            return new BugState.Creature
            {
                id = n != null ? n.DefId.Value ?? "" : "player", name = c.DisplayName ?? "", mind = n != null ? n.Mind.ToString() : "",
                level = c.Level, health = c.Vitals.Health.Value, maxHealth = c.Vitals.MaxHealth.Value,
                position = c.transform.position, distance = Vector3.Distance(c.transform.position, from),
                ordinary = n != null && n.Brain == null && !n.IsCompanion && string.IsNullOrEmpty(n.NameOverride.Value),
            };
        }

        // ---- Visiting a report (dev) ----

        void OnBugVisit(NetworkConnection conn, BugVisitRequest msg, Channel channel)
        {
            if (!sessions.TryGetValue(conn, out Session s) || s.Player == null || s.Character == null) return;
            string wrong = !devMode ? "Going to a bug report needs a server started with -dev."
                : s.Vitals.Dead.Value ? "Wait until you wake, then try again." : null;
            BugState st = null;
            if (wrong == null && !msg.Back)
            {
                try { st = BugState.Unpack(msg.State); }
                catch (System.Exception e) { Debug.LogWarning("[WaterRoad] bug report state unreadable: " + e.Message); }
                if (st == null) wrong = "That report has no character state in it.";
            }
            if (wrong == null)
            {
                if (msg.Back) LeaveReport(s); else VisitReport(s, st);
            }
            networkManager.ServerManager.Broadcast(conn, new BugVisitReply { Ok = wrong == null, Visiting = s.Visiting, Message = wrong ?? "" });
        }

        void VisitReport(Session s, BugState st)
        {
            if (!s.Visiting)
            {
                Save(s, "before visiting a bug report");
                PlaytestOut(s);   // a visit is not play: the playtest log stops here and starts again on the way back
                db.Frozen.Add(s.Character.Id);
                s.Visiting = true;
                s.HourBeforeVisit = DayNight.Hour;
            }
            CharacterRecord mine = s.Character;
            var c = new CharacterRecord
            {
                Id = mine.Id, AccountId = mine.AccountId, Name = mine.Name,
                Era = data.Era(st.era) != null ? st.era : mine.Era, Expertise = st.expertise ?? "",
                Level = Mathf.Clamp(st.level, 1, Rules.MaxLevel), Xp = st.xp,
                BoundMonolith = string.IsNullOrEmpty(st.bound) ? null : st.bound,
                HasPosition = true, Position = st.position, Yaw = st.yaw,
                LastDawn = st.lastDawn, IntroSeen = st.introSeen, Hotbar = st.hotbar,
            };
            for (int i = 0; i < 6 && i < st.allocated.Length; i++) c.Allocated[i] = st.allocated[i];
            foreach (BugState.Rank r in st.ranks) c.ExpertiseRanks[r.expertise] = r.rank;
            foreach (BugState.Flag f in st.flags) c.Flags[f.key] = f.value;
            foreach (PlayerView.Slot i in st.items)
                if (data.Item(i.item) != null) c.Items[i.slot] = new ItemCount(i.item, i.count);
                else Tell(s, $"This build has no item called {i.item}: left out.");
            SortBags(c);

            SetHour(s, st.hour);
            Become(s, c);
            foreach (BugState.Effect e in st.effects)
                if (e.id != EffectIds.Readying && (e.secondsLeft < 0f || e.secondsLeft > 0.2f)) s.Effects.Add(e.id, e.magnitude, e.secondsLeft);   // below 0: no end
            s.Pc.Recompute(true);
            s.Vitals.Health.Value = Mathf.Clamp(st.health, 1, s.Vitals.MaxHealth.Value);
            s.Vitals.Energy.Value = Mathf.Clamp(st.energy, 0, s.Vitals.MaxEnergy.Value);
            if (st.hasTarget) CombatantOf(s).SetTarget(StandIn(s, st.target));
            Log($"{s.Name} visits a bug report: L{c.Level} at ({st.position.x:F1},{st.position.y:F1},{st.position.z:F1}), hp {s.Vitals.Health.Value}, " +
                $"target {CombatantOf(s).TargetCombatant?.DisplayName ?? "none"}; not saving until they go back");
        }

        void LeaveReport(Session s)
        {
            if (!s.Visiting) return;
            CharacterRecord c = db.LoadCharacter(s.Character.AccountId, s.Character.Id);
            if (c == null) return;
            SortBags(c);
            SetHour(s, s.HourBeforeVisit);
            Become(s, c);
            RestoreEffects(s);
            s.Pc.Recompute(true);
            s.Visiting = false;
            db.Frozen.Remove(c.Id);
            PlaytestIn(s);
            Log($"{s.Name} is back from the bug report: L{c.Level} at ({c.Position.x:F1},{c.Position.z:F1})");
        }

        /// <summary>The player in the world takes on this record, as if they had logged in with it, without a new body.</summary>
        void Become(Session s, CharacterRecord c)
        {
            ClearVisitNpc(s);
            if (s.GatherRoutine != null) { StopCoroutine(s.GatherRoutine); s.GatherRoutine = null; }
            OnLogoutSystems(s);
            if (tutorialBoars.TryGetValue(s, out Npc boar))
            {
                if (boar != null && boar.IsServerInitialized && !boar.Vitals.Dead.Value) boar.Despawn();
                tutorialBoars.Remove(s);
            }
            welcomeAt.Remove(s);
            drowning.Remove(s);
            s.Cooldowns.Clear();
            s.GcdUntil = 0f;
            s.Vitals.SetSitting(false);
            s.Effects.ClearAll();

            s.Character = c;
            s.Pc.ServerSetup(c, data);
            CombatOnSpawned(s);
            AbilitiesOnSpawned(s);
            Teleport(s, c.Position, c.Yaw);
            Npc.GiveArrivalGrace(CombatantOf(s), 4f);
            StoryOnSpawned(s);
        }

        /// <summary>The enemy the report had targeted: one of its kind that is already near, or (ordinary ones only) a new one.</summary>
        Combatant StandIn(Session s, BugState.Creature was)
        {
            Npc near = Npc.All.Where(n => n != null && !n.Vitals.Dead.Value && n.DefId.Value == was.id && n.DisplayName == was.name
                    && (!was.ordinary || n.Level.Value == was.level))   // the wrong level would be another fight
                .OrderBy(n => Vector3.Distance(n.transform.position, was.position)).FirstOrDefault();
            if (near != null && Vector3.Distance(near.transform.position, was.position) <= SameEnemyMetres) return near.Combatant;
            EnemyDef def = was.ordinary ? data.Enemy(was.id) : null;
            if (def == null) return null;
            Npc made = SpawnNpc(def, was.level, was.position, null, null);
            if (made == null) return null;
            if (was.health > 0) made.Vitals.Health.Value = Mathf.Clamp(was.health, 1, made.Vitals.MaxHealth.Value);
            s.VisitNpc = made;
            s.VisitNpcObject = made.ObjectId;
            return made.Combatant;
        }

        void ClearVisitNpc(Session s)
        {
            Npc n = s.VisitNpc;
            s.VisitNpc = null;
            if (n == null || !n.IsServerInitialized || n.ObjectId != s.VisitNpcObject || n.Spawner != null) return;
            n.CancelInvoke();
            networkManager.ServerManager.Despawn(n.gameObject);
        }

        void SetHour(Session s, float hour)
        {
            int m = Mathf.FloorToInt(Mathf.Repeat(hour, 24f) * 60f);
            Command(s, string.Format(CultureInfo.InvariantCulture, "/time {0}:{1:00} quiet", m / 60, m % 60));
        }
    }
}
