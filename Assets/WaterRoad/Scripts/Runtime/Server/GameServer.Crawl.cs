using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using WaterRoad.Combat;
using WaterRoad.Data;
using WaterRoad.Net;
using WaterRoad.World;

namespace WaterRoad.Server
{
    /// <summary>
    /// Dungeon crawls (Bruce 12-14). At the hill door you choose Normal (the dungeon as it always was)
    /// or Crawl, with special rules:
    ///   - nothing that falls gets up again until the crawl ends (dungeon spawners stop respawning);
    ///   - a kill counter on screen: killed / everything in the dungeon, and the completion %;
    ///   - everything under the hill has 10% more health (no XP penalty since 12-14, Bruce);
    ///   - rewards: at half way some XP, at 100% a bigger XP bonus, a crawler's cache (one dungeon rare
    ///     for each crawler, a small ultra chance) and a server-wide line with the time it took.
    ///
    /// There is one dungeon in the world, so a crawl is a shared state, not a private copy: a crawl can
    /// only begin when nobody is under the hill. Starting one wakes the whole dungeon fresh (every
    /// spawner refilled, at +10% health). Anyone who goes down while it runs is in it (the door says so
    /// and offers to join), and the counter is shared. Once nobody has been under the hill for five
    /// minutes the crawl ends and the dungeon goes back to normal respawns. Each character may start a
    /// crawl once an hour (joining one is free), so a fresh dungeon is not a way to skip boss timers.
    ///
    /// What counts: everything the dungeon's spawners put there (the Librarian included) and Ezra,
    /// when she is home. Raised dead and the basement's waves are summoned, not counted.
    /// </summary>
    public sealed partial class GameServer
    {
        public const string CrawlDialog = "crawl:hill";
        const float CrawlXpScale = 1f, CrawlHealthScale = 1.1f;
        const float CrawlEmptySeconds = 300f;          // nobody under the hill this long: the crawl is over
        const double CrawlStartCooldownMinutes = 60;   // per character, for starting (not joining)
        const float CrawlHalfXp = 0.03f, CrawlClearXp = 0.10f;   // of the XP to the crawler's next level
        const float CrawlUltraChance = 0.05f;

        sealed class CrawlRun
        {
            public bool active;
            public int total, killed;
            public int deaths;   // crawlers who died under the hill during it (Bruce 12-14: track deaths too)
            public float startedAt, emptySince = -1f, clearedAt = -1f;
            public bool ezraCounts, ezraCounted, halfDone;
            public string startedBy;
            public readonly HashSet<NpcSpawner> spawners = new HashSet<NpcSpawner>();
            public readonly HashSet<long> crawlers = new HashSet<long>();   // character ids that were in it
            public bool Cleared => clearedAt >= 0f;
            public float Seconds => (Cleared ? clearedAt : Time.time) - startedAt;
        }

        readonly CrawlRun crawl = new CrawlRun();

        // ---- The rules, as the rest of the server asks for them ----

        /// <summary>Health multiplier for something spawning at this point.</summary>
        public float CrawlHealthAt(Vector3 p) => crawl.active && DungeonLayout.Inside(p) ? CrawlHealthScale : 1f;

        /// <summary>XP multiplier for a kill at this point.</summary>
        float CrawlXpAt(Vector3 p) => crawl.active && DungeonLayout.Inside(p) ? CrawlXpScale : 1f;

        IEnumerable<Session> UnderTheHill => Playing.Where(o => o.Character != null && DungeonLayout.Inside(o.Player.transform.position));

        /// <summary>Crawlers still around to be rewarded: under the hill, or dead and on their way back.</summary>
        IEnumerable<Session> Crawlers => Playing.Where(o => o.Character != null && crawl.crawlers.Contains(o.Character.Id)
            && (o.Vitals.Dead.Value || DungeonLayout.Inside(o.Player.transform.position)));

        // ---- The hill door ----

        /// <summary>E on the hill door: the Normal / Crawl choice. True when the dialog took over the stairs.</summary>
        bool HillDoor(Session s, DungeonStairs st)
        {
            int below = UnderTheHill.Count();
            var sb = new StringBuilder();
            var options = new List<(string, string)>();
            if (crawl.active)
            {
                sb.Append($"Chalk on the door frame, fresh: a tally. Someone is crawling the dungeon below ({CrawlLine()}).\n\n");
                sb.Append(CrawlRules());
                options.Add(("crawl:join", "Go down and join the crawl."));
            }
            else if (below > 0)
            {
                sb.Append("Behind the door there is no hall, only a stair going down. Voices far below, and the scrape of boots on wet stone: others are already down there.\n\nA crawl can only begin when nobody is under the hill.");
                options.Add(("crawl:normal", "Go down."));
            }
            else
            {
                sb.Append("Behind the door there is no hall, only a stone stair going down into the dark, a long way further than the house is tall. Nobody is below.\n\n");
                sb.Append("<b>Normal</b>: the dungeon as it is. What you kill comes back in time.\n\n");
                sb.Append("<b>Crawl</b>: the whole dungeon wakes fresh, and you try to clear it.\n");
                sb.Append(CrawlRules());
                string wait = CrawlWait(s);
                if (wait != null) sb.Append($"\n\n<color=#ff9a4a>You started a crawl not long ago: you can start another in {wait}.</color>");
                options.Add(("crawl:normal", "Normal: go down."));
                if (wait == null) options.Add(("crawl:start", "Crawl: wake the dungeon and clear it."));
            }
            options.Add(("bye", "Not now."));
            AppendOptions(s, CrawlDialog, sb, options);
            s.Actions.TargetDialog(s.Conn, $"{CrawlDialog}|the Reborn house", sb.ToString());
            return true;
        }

        static string CrawlRules() =>
            "  - Nothing you kill gets up again until the crawl is over.\n" +
            "  - Everything down there has 10% more health.\n" +
            "  - A tally on screen counts the dead. Clear it all for a crawler's cache.";

        string CrawlLine() => $"{crawl.killed} / {crawl.total}, {CrawlPercent()}%{(crawl.deaths > 0 ? $", {Deaths(crawl.deaths)}" : "")}";

        static string Deaths(int n) => n == 1 ? "1 death" : $"{n} deaths";

        /// <summary>A crawler died under the hill: the crawl counts it, and everyone in it sees the tally.</summary>
        void CrawlDeath(Session s, string zone)
        {
            if (!crawl.active || crawl.Cleared || zone != "underground" || s.Character == null) return;
            crawl.crawlers.Add(s.Character.Id);
            crawl.deaths++;
            foreach (Session m in Crawlers.ToList()) SendState(m);
        }

        int CrawlPercent() => crawl.total > 0 ? Mathf.FloorToInt(100f * crawl.killed / crawl.total) : 0;

        /// <summary>How long until this character may start another crawl, or null if they may now.</summary>
        static string CrawlWait(Session s)
        {
            string at = Flag(s, "crawl_started");
            if (at == null || !long.TryParse(at, out long ticks)) return null;
            System.TimeSpan left = new System.DateTime(ticks, System.DateTimeKind.Utc).AddMinutes(CrawlStartCooldownMinutes) - System.DateTime.UtcNow;
            if (left <= System.TimeSpan.Zero) return null;
            return $"{Mathf.CeilToInt((float)left.TotalMinutes)} min";
        }

        bool CrawlChoice(Session s, string talker, string option)
        {
            if (talker != CrawlDialog) return false;
            if (option == "bye") return true;
            if (!(Interactables.Find("stairs:hill") is DungeonStairs door) || s.Player == null
                || Flat(door.Position - s.Player.transform.position) > door.Range + 4f) return true;
            switch (option)
            {
                case "crawl:start":
                    if (crawl.active || UnderTheHill.Any() || CrawlWait(s) != null) { HillDoor(s, door); return true; }   // someone beat them to it
                    StartCrawl(s);
                    GoDown(s);
                    return true;
                case "crawl:join":
                    if (!crawl.active) { HillDoor(s, door); return true; }
                    GoDown(s);
                    return true;
                case "crawl:normal":
                    if (crawl.active) { HillDoor(s, door); return true; }   // a crawl began while they read
                    GoDown(s);
                    return true;
            }
            return true;
        }

        void GoDown(Session s)
        {
            WorldMarker to = WorldMarker.Find(DungeonLayout.Landing(0));
            if (to == null) { Tell(s, "The stairs go down into rubble. (This way is not built yet.)"); return; }
            Teleport(s, to.transform.position + Vector3.up * 0.2f, to.transform.eulerAngles.y);
            Toast(s, crawl.active ? $"The Cellars. Crawl: {CrawlLine()}" : "The Cellars");
            if (crawl.active)
            {
                crawl.crawlers.Add(s.Character.Id);
                Tell(s, $"You are in the crawl: {CrawlLine()}.", ChatKind.Story);
            }
            Log($"{s.Name} goes down the hill stairs ({(crawl.active ? "crawl" : "normal")})");
            SendState(s);
        }

        // ---- Starting and ending ----

        void StartCrawl(Session s)
        {
            // Whatever the basement was doing, it starts over (the players who woke it are gone).
            if (basement.stage == Basement.Waves || basement.stage == Basement.Cat || basement.stage == Basement.Fight)
                ResetBasement(basement, 0f);
            foreach (LibrarianState st in librarians.Values) ClearList(st.adds);
            librarians.Clear();

            crawl.active = true;
            crawl.killed = 0;
            crawl.deaths = 0;
            crawl.startedAt = Time.time;
            crawl.emptySince = -1f;
            crawl.clearedAt = -1f;
            crawl.halfDone = false;
            crawl.ezraCounted = false;
            crawl.startedBy = s.Name;
            crawl.crawlers.Clear();
            crawl.spawners.Clear();

            // Clear everything under the hill, then wake it all fresh: CrawlHealthAt gives each +10%.
            foreach (Npc n in Npc.All.Where(n => n != null && DungeonLayout.Inside(n.transform.position)).ToList())
            {
                n.CancelInvoke();
                networkManager.ServerManager.Despawn(n.gameObject);
            }
            foreach (NpcSpawner sp in NpcSpawner.All.Where(sp => sp != null && DungeonLayout.Inside(sp.transform.position)))
            {
                sp.Refill();
                sp.NoRespawn = true;
                crawl.spawners.Add(sp);
            }
            // Ezra counts if she is home (or about to be): not while she is away after being caught.
            crawl.ezraCounts = basement.stage == Basement.Idle || (basement.stage == Basement.Gone && basement.wakeAt - Time.time < 120f);
            crawl.total = crawl.spawners.Sum(sp => sp.count) + (crawl.ezraCounts ? 1 : 0);

            SetFlag(s, "crawl_started", System.DateTime.UtcNow.Ticks.ToString());
            Tell(s, $"The dungeon wakes. Crawl: 0 / {crawl.total}.{(crawl.ezraCounts ? "" : " (The basement is quiet: whatever lives there is away, and is not counted.)")}", ChatKind.Story);
            Log($"{s.Name} starts a crawl: {crawl.spawners.Count} spawners, total {crawl.total}, ezra {(crawl.ezraCounts ? "in" : "away")}");
        }

        /// <summary>The crawl is over: alive ones lose the extra health, the dead start their timers again.</summary>
        void EndCrawl(string why)
        {
            if (!crawl.active) return;
            crawl.active = false;
            foreach (NpcSpawner sp in crawl.spawners) if (sp != null) sp.ResumeRespawns();
            foreach (Npc n in Npc.All.Where(n => n != null && n.Mind != Npc.State.Dead && n.Def != null && DungeonLayout.Inside(n.transform.position)))
            {
                n.HealthScale = 1f;
                n.Vitals.SetPools(CombatRules.NpcHealth(n.Def, n.Level.Value), n.Vitals.MaxEnergy.Value, false);
            }
            Log($"crawl ends ({why}): {crawl.killed}/{crawl.total} in {crawl.Seconds:F0} s, {Deaths(crawl.deaths)}");
            foreach (Session o in Playing.Where(o => o.Character != null && crawl.crawlers.Contains(o.Character.Id))) SendState(o);
            crawl.spawners.Clear();
            crawl.crawlers.Clear();
        }

        void CrawlTick()
        {
            if (!crawl.active) return;
            bool anyone = false;
            foreach (Session o in UnderTheHill)
            {
                anyone = true;
                // Woke at the Cellar Stone, or came down some other way: in the crawl all the same.
                if (crawl.crawlers.Add(o.Character.Id)) { Tell(o, $"You are in a crawl: {CrawlLine()}.", ChatKind.Story); SendState(o); }
            }
            if (anyone) { crawl.emptySince = -1f; return; }
            if (crawl.emptySince < 0f) crawl.emptySince = Time.time;
            else if (Time.time - crawl.emptySince > CrawlEmptySeconds) EndCrawl("nobody below");
        }

        // ---- Counting ----

        public void CrawlSpawnedDied(NpcSpawner sp)
        {
            if (crawl.active && crawl.spawners.Contains(sp)) CrawlCount();
        }

        void CrawlEzraCaught()
        {
            if (!crawl.active || !crawl.ezraCounts || crawl.ezraCounted) return;
            crawl.ezraCounted = true;
            CrawlCount();
        }

        void CrawlCount()
        {
            if (crawl.Cleared) return;
            crawl.killed = Mathf.Min(crawl.total, crawl.killed + 1);
            List<Session> here = Crawlers.ToList();
            if (!crawl.halfDone && crawl.killed * 2 >= crawl.total)
            {
                crawl.halfDone = true;
                foreach (Session m in here)
                {
                    Tell(m, "Half the dungeon lies still. The tally on the door frame upstairs gets a line through it.", ChatKind.Story);
                    AddXp(m, Mathf.RoundToInt(Rules.XpToNext(m.Pc.Level.Value) * CrawlHalfXp), "crawl half");
                }
            }
            if (crawl.killed >= crawl.total) CrawlCleared(here);
            foreach (Session m in here) SendState(m);
        }

        void CrawlCleared(List<Session> here)
        {
            crawl.clearedAt = Time.time;
            int secs = Mathf.RoundToInt(crawl.Seconds);
            string time = $"{secs / 60}:{secs % 60:00}";
            string[] rares = LibrarianRares.Concat(EzraRares).ToArray();
            string[] ultras = LibrarianUltras.Concat(EzraUltras).ToArray();
            foreach (Session m in here)
            {
                Toast(m, $"Crawl cleared in {time}{(crawl.deaths == 0 ? ", deathless!" : $", {Deaths(crawl.deaths)}.")}");
                Tell(m, "Nothing under the hill moves. In a niche by the stairs, where there was nothing before, a crawler's cache is waiting for each of you.", ChatKind.Story);
                AddXp(m, Mathf.RoundToInt(Rules.XpToNext(m.Pc.Level.Value) * CrawlClearXp), "crawl cleared");
                // Each crawler's own cache: one of the dungeon's rares, and a small chance at an ultra.
                string id = rares[Random.Range(0, rares.Length)];
                if (Random.value < CrawlUltraChance) id = ultras[Random.Range(0, ultras.Length)];
                ItemDef d = data.Item(id);
                if (d != null)
                {
                    AddItem(m, id, 1);
                    Tell(m, $"In your cache: {d.displayName}.", ChatKind.Loot);
                    if (d.ultra) TellAll($"{m.Name} has found {AOrAn(d.displayName)}, an ultra rare!", ChatKind.Loot);
                }
                int clears = int.TryParse(Flag(m, "crawl_clears"), out int c) ? c : 0;
                SetFlag(m, "crawl_clears", (clears + 1).ToString());
                if (!int.TryParse(Flag(m, "crawl_best"), out int best) || secs < best) SetFlag(m, "crawl_best", secs.ToString());
                Save(m, "crawl cleared");
            }
            string names = here.Count > 0 ? string.Join(", ", here.Select(m => m.Name)) : "Someone";
            TellAll($"{names} cleared the dungeon under the Reborn town on a crawl, in {time}{(crawl.deaths == 0 ? " without a death" : $" with {Deaths(crawl.deaths)}")}.", ChatKind.Story);
            Log($"crawl cleared in {secs} s by {names}, {Deaths(crawl.deaths)}");
        }

        // ---- What the client sees ----

        void FillViewCrawl(Session s, PlayerView v)
        {
            if (!crawl.active || s.Character == null || !crawl.crawlers.Contains(s.Character.Id)) return;
            v.crawl = true;
            v.crawlKilled = crawl.killed;
            v.crawlTotal = crawl.total;
            v.crawlSeconds = crawl.Seconds;
            v.crawlCleared = crawl.Cleared;
            v.crawlDeaths = crawl.deaths;
        }

        // ---- Testing ----

        /// <summary>Dev: /crawl [start | end | status | kill n]</summary>
        bool CrawlCommand(Session s, string cmd, string[] p)
        {
            if (!devMode || cmd != "crawl") return false;
            string a = p.Length > 1 ? p[1] : "status";
            switch (a)
            {
                case "start":
                    EndCrawl("restarted");
                    SetFlag(s, "crawl_started", null);
                    StartCrawl(s);
                    crawl.crawlers.Add(s.Character.Id);
                    SendState(s);
                    return true;
                case "end":
                    EndCrawl("dev");
                    Tell(s, "The crawl is over; the dungeon is normal again.");
                    return true;
                case "kill":   // count n kills without fighting (default: all that are left)
                {
                    if (!crawl.active) { Tell(s, "No crawl."); return true; }
                    int n = p.Length > 2 && int.TryParse(p[2], out int k) ? k : crawl.total - crawl.killed;
                    crawl.crawlers.Add(s.Character.Id);
                    for (int i = 0; i < n && !crawl.Cleared; i++) CrawlCount();
                    return true;
                }
            }
            Tell(s, crawl.active
                ? $"Crawl by {crawl.startedBy}: {CrawlLine()}, {crawl.Seconds:F0} s, {crawl.spawners.Count} spawners, Ezra {(crawl.ezraCounts ? (crawl.ezraCounted ? "caught" : "counted") : "away")}, {crawl.crawlers.Count} crawlers, {UnderTheHill.Count()} below."
                : $"No crawl. {UnderTheHill.Count()} below. /crawl start|end|kill [n]");
            return true;
        }
    }
}
