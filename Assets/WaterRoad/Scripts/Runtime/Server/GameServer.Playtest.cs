using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using WaterRoad.Combat;
using WaterRoad.World;

namespace WaterRoad.Server
{
    /// <summary>
    /// The playtest log (Bruce 12-22): quietly writes down where players die, linger, get stuck, fight and
    /// bind, one JSON line each, for Tools/heatmap.ps1 to draw over the valley map. One file per server run,
    /// in a folder beside the save ("waterroad-playtest"), made when the first player comes in. It stays on
    /// this PC. Trouble writing it switches it off for the run; it never disturbs the game.
    ///
    /// Every line has t (UTC) and e (what); a player's also has who, lv, x, y, z, zone, and bot when it is a
    /// companion bot. The kinds of line:
    ///   world  the stones, named places and dungeon floors of this build, for the map
    ///   in/out a character comes and goes
    ///   stay   secs spent within a couple of metres of here; still = how long they have been here in all
    ///   fight  secs, result (won, died, left), foes ("grey wolf L3"), hp left in percent
    ///   death  by, bylv, test (killed by a test command)
    ///   stuck  secs spent pushing without moving, end (freed, moved = teleported, died, quit)
    ///   bind   stone
    /// </summary>
    public sealed partial class GameServer
    {
        const float StayTick = 2f, StayRadius = 2f, StayChunk = 60f, FightTick = 0.25f, StuckRadius = 4f, PlayFlush = 5f;

        /// <summary>What one player is in the middle of: written down when it ends.</summary>
        sealed class PlayTrack
        {
            public Vector3 Anchor; public string AnchorZone; public float Secs, Still; public bool Staying;
            public bool Fighting; public float FightStart; public Vector3 FightAt; public int Kills;
            public float LastKill = float.NegativeInfinity;
            public readonly List<string> Foes = new List<string>();
            public bool Stuck; public float StuckSecs; public Vector3 StuckAt;
        }

        readonly Dictionary<Session, PlayTrack> tracks = new Dictionary<Session, PlayTrack>();
        StreamWriter playLog;
        bool playLogOff;
        float nextStay, nextFight, nextPlayFlush;

        // ---- Hooks ----

        void PlaytestIn(Session s)
        {
            tracks[s] = new PlayTrack();
            PlayLine(s, "in", s.Player.transform.position);
        }

        void PlaytestOut(Session s)
        {
            if (!tracks.TryGetValue(s, out PlayTrack t)) return;
            tracks.Remove(s);
            if (s.Player == null) return;
            EndStay(s, t);
            EndFight(s, t, "left", 0f);
            EndStuck(s, t, "quit");
            PlayLine(s, "out", s.Player.transform.position);
            FlushPlayLog();
        }

        void PlaytestDeath(Session s, GameObject killer, string cause)
        {
            if (!tracks.TryGetValue(s, out PlayTrack t)) return;
            Npc by = killer != null ? killer.GetComponent<Npc>() : null;
            if (by != null) AddFoe(t, by);
            EndStay(s, t);
            EndFight(s, t, "died", 0f);
            EndStuck(s, t, "died");
            PlayLine(s, "death", s.Player.transform.position, ("by", by != null ? by.DisplayName : cause),
                ("bylv", by != null ? by.Level.Value : 0), ("test", cause == "a test command"));
        }

        void PlaytestKill(List<Session> members, Npc npc)
        {
            foreach (Session m in members)
                if (tracks.TryGetValue(m, out PlayTrack t))
                {
                    if (!t.Fighting) ClearOldKills(t);
                    AddFoe(t, npc);
                    t.Kills++;
                    t.LastKill = Time.time;
                }
        }

        /// <summary>A kill with the first blow comes just before FightStep sees the fight: it belongs to that fight.</summary>
        static void ClearOldKills(PlayTrack t)
        {
            if (Time.time - t.LastKill <= 2f * FightTick) return;
            t.Kills = 0;
            t.Foes.Clear();
        }

        void PlaytestBind(Session s, Monolith m) => PlayLine(s, "bind", s.Player.transform.position, ("stone", m.displayName));

        /// <summary>Before a teleport (stairs, the map, a test command): what was going on here ends here.</summary>
        void PlaytestMoved(Session s)
        {
            if (!tracks.TryGetValue(s, out PlayTrack t)) return;
            EndStay(s, t);
            EndStuck(s, t, "moved");
        }

        /// <summary>The client pushed for this many seconds without getting anywhere (PlayerMotor.Stuck.cs).</summary>
        public void ReportStuck(PlayerActions a, float seconds)
        {
            Session s = SessionOf(a);
            if (s == null || s.Player == null || s.Vitals.Dead.Value || !tracks.TryGetValue(s, out PlayTrack t)) return;
            // Owner-reported, so clamp it.
            seconds = float.IsNaN(seconds) ? 0f : Mathf.Clamp(seconds, 0f, 10f);
            Vector3 p = s.Player.transform.position;
            if (t.Stuck && Vector3.Distance(p, t.StuckAt) > StuckRadius) EndStuck(s, t, "freed");
            if (!t.Stuck) { t.Stuck = true; t.StuckAt = p; t.StuckSecs = 0f; }
            t.StuckSecs += seconds;
        }

        // ---- Per frame ----

        void PlaytestTick()
        {
            if (tracks.Count == 0) return;
            float now = Time.time;
            if (now >= nextFight)
            {
                nextFight = now + FightTick;
                foreach (var kv in tracks) if (kv.Key.Player != null && !kv.Key.Vitals.Dead.Value) FightStep(kv.Key, kv.Value, now);
            }
            if (now >= nextStay)
            {
                nextStay = now + StayTick;
                foreach (var kv in tracks) if (kv.Key.Player != null && !kv.Key.Vitals.Dead.Value) StayStep(kv.Key, kv.Value);
            }
            if (now >= nextPlayFlush) { nextPlayFlush = now + PlayFlush; FlushPlayLog(); }
        }

        void StayStep(Session s, PlayTrack t)
        {
            Vector3 p = s.Player.transform.position;
            if (t.Stuck && Vector3.Distance(p, t.StuckAt) > StuckRadius) EndStuck(s, t, "freed");
            if (t.Staying && Vector3.Distance(p, t.Anchor) > StayRadius) EndStay(s, t);
            if (!t.Staying) { t.Staying = true; t.Anchor = p; t.Secs = t.Still = 0f; }
            t.Secs += StayTick; t.Still += StayTick;
            // A long stop is written a minute at a time, so a crash loses little.
            if (t.Secs >= StayChunk) WriteStay(s, t);
        }

        void EndStay(Session s, PlayTrack t) { WriteStay(s, t); t.Staying = false; }

        void WriteStay(Session s, PlayTrack t)
        {
            if (t.Staying && t.Secs > 0f) PlayLine(s, "stay", t.Anchor, ("secs", t.Secs), ("still", t.Still));
            t.Secs = 0f;
        }

        void FightStep(Session s, PlayTrack t, float now)
        {
            bool fighting = s.Vitals.InCombat.Value;
            if (fighting && !t.Fighting) { t.Fighting = true; t.FightStart = now; t.FightAt = s.Player.transform.position; ClearOldKills(t); }
            if (!t.Fighting) return;
            Combatant target = CombatantOf(s)?.TargetCombatant;
            if (fighting && target != null && target.Npc != null && target.Alive && target.Vitals.InCombat.Value) AddFoe(t, target.Npc);
            // Combat lasts a few seconds past the last blow: take them off again.
            if (!fighting) EndFight(s, t, t.Kills > 0 ? "won" : "left", Vitals.CombatTimeout);
        }

        static void AddFoe(PlayTrack t, Npc n)
        {
            string foe = $"{n.DisplayName} L{n.Level.Value}";
            if (t.Foes.Count < 8 && !t.Foes.Contains(foe)) t.Foes.Add(foe);
        }

        void EndFight(Session s, PlayTrack t, string result, float tail)
        {
            if (!t.Fighting) return;
            t.Fighting = false;
            if (t.Foes.Count == 0) return;   // hurt by a fall or a test command: no fight
            PlayLine(s, "fight", t.FightAt, ("secs", Mathf.Max(0f, Time.time - t.FightStart - tail)), ("result", result),
                ("kills", t.Kills), ("foes", string.Join(", ", t.Foes)), ("hp", Mathf.RoundToInt(s.Vitals.HealthFraction * 100f)));
        }

        void EndStuck(Session s, PlayTrack t, string end)
        {
            if (!t.Stuck) return;
            t.Stuck = false;
            PlayLine(s, "stuck", t.StuckAt, ("secs", t.StuckSecs), ("end", end));
            Log($"{s.Name} was stuck {t.StuckSecs:F0} s at ({t.StuckAt.x:F0},{t.StuckAt.z:F0}), {end}");
        }

        // ---- The file ----

        /// <summary>A companion bot (/bots add): its account is "bot" and its character's name (BotLauncher).</summary>
        static bool IsBotSession(Session s) => string.Equals(s.Username, "bot" + s.Name, StringComparison.OrdinalIgnoreCase);

        void PlayLine(Session s, string what, Vector3 at, params (string key, object value)[] more)
        {
            if (s.Visiting || !OpenPlayLog()) return;   // inside a bug report (GameServer.Report.cs): not play
            var sb = StartLine(what);
            Field(sb, "who", s.Name); Field(sb, "lv", s.Character.Level);
            Field(sb, "x", at.x); Field(sb, "y", at.y); Field(sb, "z", at.z);
            Field(sb, "zone", DungeonLayout.FloorAt(at)?.id ?? WorldLayout.BiomeAt(at));
            if (IsBotSession(s)) Field(sb, "bot", true);
            foreach (var (key, value) in more) Field(sb, key, value);
            WritePlayLine(sb);
        }

        bool OpenPlayLog()
        {
            if (playLog != null) return true;
            if (playLogOff || db == null) return false;
            try
            {
                string folder = Path.ChangeExtension(db.Path, null) + "-playtest";
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, DateTime.Now.ToString("yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture) + ".jsonl");
                playLog = new StreamWriter(path, true, new UTF8Encoding(false));
                Debug.Log($"[WaterRoad] playtest log {path}");
            }
            catch (Exception e) { PlayLogFailed(e); return false; }
            WritePlayLine(WorldLine());
            return playLog != null;
        }

        /// <summary>The places as this build has them, so the map's labels never go out of date.</summary>
        static StringBuilder WorldLine()
        {
            var sb = StartLine("world");
            Field(sb, "w", WorldLayout.SizeX); Field(sb, "h", WorldLayout.SizeZ);
            string Place(string name, Vector3 p) => "{" + $"\"name\":{Json(name)},\"x\":{Json(p.x)},\"y\":{Json(p.y)},\"z\":{Json(p.z)}" + "}";
            sb.Append(",\"stones\":[").Append(string.Join(",", Monolith.All.Select(m => Place(m.displayName, m.transform.position)))).Append(']');
            sb.Append(",\"places\":[").Append(string.Join(",", WorldMarker.All.Select(m => Place(m.displayName, m.transform.position)))).Append(']');
            sb.Append(",\"cell\":").Append(Json(DungeonLayout.Cell));
            sb.Append(",\"floors\":[").Append(string.Join(",", DungeonLayout.Floors.Select(f =>
                "{" + $"\"id\":{Json(f.id)},\"name\":{Json(f.name)},\"x\":{Json(f.Corner.x)},\"z\":{Json(f.Corner.z)},\"rows\":[{string.Join(",", f.Rows().Select(r => Json(r)))}]" + "}"))).Append(']');
            return sb;
        }

        static StringBuilder StartLine(string what) =>
            new StringBuilder("{\"t\":\"").Append(DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.f'Z'", CultureInfo.InvariantCulture)).Append("\",\"e\":").Append(Json(what));

        static void Field(StringBuilder sb, string key, object value) => sb.Append(",\"").Append(key).Append("\":").Append(Json(value));

        static string Json(object v)
        {
            switch (v)
            {
                case null: return "null";
                case bool b: return b ? "true" : "false";
                case int i: return i.ToString(CultureInfo.InvariantCulture);
                case float f: return float.IsNaN(f) || float.IsInfinity(f) ? "0" : f.ToString("0.#", CultureInfo.InvariantCulture);
            }
            var sb = new StringBuilder("\"");
            foreach (char c in v.ToString())
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c < ' ') sb.Append(' ');
                else sb.Append(c);
            return sb.Append('"').ToString();
        }

        void WritePlayLine(StringBuilder sb)
        {
            if (playLog == null) return;
            try { playLog.WriteLine(sb.Append('}').ToString()); }
            catch (Exception e) { PlayLogFailed(e); }
        }

        void FlushPlayLog()
        {
            if (playLog == null) return;
            try { playLog.Flush(); }
            catch (Exception e) { PlayLogFailed(e); }
        }

        void PlayLogFailed(Exception e)
        {
            playLogOff = true;
            Debug.LogWarning($"[WaterRoad] playtest log off for this run: {e.Message}");
            try { playLog?.Dispose(); } catch (Exception) { }
            playLog = null;
        }

        /// <summary>The server is closing: finish what everyone was in the middle of.</summary>
        void ClosePlayLog()
        {
            foreach (Session s in tracks.Keys.ToList()) PlaytestOut(s);
            tracks.Clear();
            if (playLog == null) return;
            try { playLog.Dispose(); }
            catch (Exception e) { PlayLogFailed(e); }
            playLog = null;
        }
    }
}
