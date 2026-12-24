using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using WaterRoad.Combat;
using WaterRoad.Data;
using WaterRoad.Net;
using WaterRoad.World;

namespace WaterRoad
{
    /// <summary>
    /// The bot playthrough (Bruce 12-22), run on demand by Tools/playthrough.ps1: a real client plays a
    /// brand new character through the first hour with the same calls a player's keys make. Ruth and her
    /// tutorial, Maud's work in the town, the Ford Stone, the hunting round it, the bridge, the Reborn town, and the dungeon to Ezra.
    ///
    /// It plays honestly: walks, fights, rests, dies and walks back. Only when it cannot get on (a step that
    /// never completes, a spot it can't leave, the same stretch killing it three times) does it use a test
    /// command to get past, and it writes down why. Those notes are the report (PlaythroughReport).
    ///
    ///   -playthrough full|quick|story -report FOLDER [-class inventor|warrior] [-minutes 75]
    ///
    /// quick shortens the hunting and sets the level each part expects, to walk the whole route sooner.
    /// story goes where the story leads and asks everyone everything (Playthrough.Story.cs). Every run keeps a record of
    /// what the game told the player, story.md (StoryRecord.cs).
    /// This file is the route; how it moves and fights is in Playthrough.Moves.cs.
    /// </summary>
    public sealed partial class Playthrough : MonoBehaviour
    {
        public static bool Requested => Array.IndexOf(Environment.GetCommandLineArgs(), "-playthrough") >= 0;

        const string Line = "where";
        const float StepBudget = 240f, HuntBudget = 900f;

        readonly PlaythroughReport rep = new PlaythroughReport();
        PlaythroughReport.Leg leg;
        string folder;
        float minutes = 75f, startedAt, nextSave;
        bool quick, running, over;
        string classId = Classes.Inventor;

        // ---- Start, save, finish ----

        private void Awake()
        {
            string[] a = Environment.GetCommandLineArgs();
            story = Arg(a, "-playthrough") == "story";
            quick = story || Arg(a, "-playthrough") == "quick";
            folder = Arg(a, "-report") ?? Path.Combine(Application.persistentDataPath, "playthrough");
            Directory.CreateDirectory(folder);
            if (float.TryParse(Arg(a, "-minutes"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float m)) minutes = m;
            if (Arg(a, "-class") == "warrior") classId = Classes.Warrior;
            rep.mode = story ? "story" : quick ? "quick" : "full";
            rep.cls = classId == Classes.Warrior ? "warrior" : "inventor";
            rep.build = PlayerView.Build.ToString();
            rep.started = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            Application.runInBackground = true;
            Application.logMessageReceived += OnLog;
            PlayerActions.Cooldown += OnCooldown;
            PlayerActions.Readying += OnReadying;
            Hud.ChatArrived += OnChat;
            rep.Save(ReportFile);
            StoryRecord.Begin(gameObject, folder);
            StartCoroutine(Guard(Run()));
        }

        private void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
            PlayerActions.Cooldown -= OnCooldown;
            PlayerActions.Readying -= OnReadying;
            Hud.ChatArrived -= OnChat;
        }

        string ReportFile => Path.Combine(folder, "run.json");

        static string Arg(string[] a, string key)
        {
            int i = Array.IndexOf(a, key);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }

        static void Say(string m) => Debug.Log("[WaterRoad] playthrough: " + m);

        float Clock => running ? Time.realtimeSinceStartup - startedAt : 0f;
        bool TimeUp => Clock > minutes * 60f;

        /// <summary>Runs a routine and everything it yields, so an exception anywhere in the bot is
        /// reported and the run still ends properly (Unity would drop the coroutine without a word).</summary>
        IEnumerator Guard(IEnumerator root)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                // A cutscene has the screen: whatever the bot was doing waits, as a player would.
                if (Cutscenes.Cutscene.Playing && !watching) { watching = true; stack.Push(WatchScene()); continue; }   // set here: nothing in WatchScene runs before its first step
                object next = null;
                bool more;
                try { more = stack.Peek().MoveNext(); if (more) next = stack.Peek().Current; }
                catch (Exception e)
                {
                    watching = false;
                    Debug.LogException(e);
                    Note("bot", "The bot itself broke and stopped", e.ToString());
                    EndLeg("failed", "the bot broke here");
                    Finish();
                    yield break;
                }
                if (!more) { stack.Pop(); continue; }
                if (next is IEnumerator inner) { stack.Push(inner); continue; }
                yield return next;
            }
        }

        void Finish()
        {
            if (over) return;
            over = true;
            rep.seconds = Clock;
            if (Me != null) rep.level = Me.Level.Value;
            rep.Save(ReportFile);
            Say($"done: {rep.issues.Count} issues, {rep.fights.Count} fights, {rep.deaths.Count} deaths, level {rep.level}");
            Invoke(nameof(Quit), 1.5f);
        }

        void Quit() => Application.Quit();

        // ---- Notes ----

        /// <summary>Writes an issue down, once per kind, title and place (12 m); again just counts up.</summary>
        PlaythroughReport.Issue Note(string kind, string title, string detail = "", bool shot = false)
        {
            Vector3 p = Me != null ? Me.transform.position : Vector3.zero;
            bool placed = kind == "stuck" || kind == "snag";
            var old = rep.issues.FirstOrDefault(i => i.kind == kind && i.title == title && (!placed || Flat(new Vector3(i.x, 0, i.z), p) < 12f));
            if (old != null) { old.count++; return old; }
            var issue = new PlaythroughReport.Issue { kind = kind, title = title, detail = detail, leg = leg?.title ?? "", at = Clock, x = p.x, y = p.y, z = p.z };
            if (shot)
            {
                issue.shot = $"issue-{rep.issues.Count + 1}.png";
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, issue.shot));
            }
            rep.issues.Add(issue);
            Say($"ISSUE {kind}: {title} {detail}");
            rep.Save(ReportFile);
            return issue;
        }

        void OnLog(string text, string trace, LogType type)
        {
            if (over || (type != LogType.Exception && type != LogType.Assert)) return;
            string first = (text ?? "").Split('\n')[0];
            string where = (trace ?? "").Split('\n').FirstOrDefault(l => l.Contains("WaterRoad")) ?? (trace ?? "").Split('\n')[0];
            string title = $"{first} ({where.Trim()})";
            var old = rep.issues.FirstOrDefault(i => i.kind == "exception" && i.title == title);
            if (old != null) { old.count++; return; }   // may come every frame: no logging from here
            Vector3 p = Me != null ? Me.transform.position : Vector3.zero;
            rep.issues.Add(new PlaythroughReport.Issue { kind = "exception", title = title, detail = trace ?? "", leg = leg?.title ?? "", at = Clock, x = p.x, y = p.y, z = p.z });
        }

        void Begin(string id, string title)
        {
            leg = new PlaythroughReport.Leg { id = id, title = title, start = Clock, levelIn = Level };
            rep.legs.Add(leg);
            assists = 0;
            Say($"{Clock:F0} s, level {Level}: {title}");
            rep.Save(ReportFile);
        }

        void EndLeg(string result = null, string note = null)
        {
            if (leg == null || leg.result != "running") return;
            leg.seconds = Clock - leg.start;
            leg.levelOut = Level;
            leg.result = result ?? (assists > 0 ? "assisted" : "ok");
            if (note != null) leg.note = note;
            Say($"{leg.title}: {leg.result} in {leg.seconds:F0} s {leg.note}");
            rep.Save(ReportFile);
        }

        /// <summary>A test command to get past something. Every use counts and marks the leg.</summary>
        int assists;
        IEnumerator Assist(string command)
        {
            assists++; rep.cheats++;
            Say("assist: " + command);
            PlayerActions.Local.CmdChat(command);
            yield return new WaitForSeconds(1f);
        }

        IEnumerator God(bool on)
        {
            if (god == on || (!on && stayGod)) yield break;
            god = on;
            if (on) yield return Assist("/god");
            else { PlayerActions.Local.CmdChat("/god"); yield return new WaitForSeconds(0.5f); }
        }

        // ---- The route ----

        IEnumerator Run()
        {
            float until = Time.realtimeSinceStartup + 120f;
            while ((Me == null || PlayerActions.Local == null || View.receivedAt <= 0f) && Time.realtimeSinceStartup < until) yield return null;
            startedAt = Time.realtimeSinceStartup;
            running = true;
            if (Me == null) { Note("softlock", "Never got into the world", "No character two minutes after the client started: login, creation or connection."); Finish(); yield break; }
            rep.levels.Add(new PlaythroughReport.LevelRow { level = Level, at = 0f, leg = "start" });
            PlayerMotor.BotTires = true;   // running costs stamina, as it does for a player

            yield return Intro();
            if (story)
            {
                yield return StoryRoute();
                rep.finished = !TimeUp;
                rep.timeUp = TimeUp;
                Finish();
                yield break;
            }
            yield return FirstQuest();
            if (!TimeUp) yield return Ford();
            if (!TimeUp) yield return HuntToLevel("hunt_ford", "Hunting round the Ford, to level 4", 4, 1500f, 500f);
            if (!TimeUp) yield return Assist("/wendz open");   // the raid comes last here (RaidAtTheStone), so nobody can take the bot over
            if (!TimeUp) yield return Trek("bridge", "Over the Ford Bridge", Grounded(new Vector3(Wilds.FordX, 0f, WorldLayout.RiverZ(Wilds.FordX) - 45f)), 6f);
            if (!TimeUp) yield return Trek("town", "Through the maze to the door of the Reborn house", StairsPosition("hill"), 3f);
            if (!TimeUp) yield return HouseGround();
            if (!TimeUp) yield return HouseUpstairs();
            if (!TimeUp) yield return HouseTop();
            if (!TimeUp) yield return HouseUnder();
            if (!TimeUp) yield return DeepRoom();
            yield return God(false);
            if (!TimeUp) yield return RaidAtTheStone();
            rep.finished = !TimeUp;
            rep.timeUp = TimeUp;
            Finish();
        }

        IEnumerator Intro()
        {
            Begin("intro", "The opening and the arrival");
            float until = Time.time + 100f;
            while (!View.introSeen && Time.time < until) yield return null;
            if (!View.introSeen)
            {
                Note("softlock", "The opening never handed over to the game", "100 s after it began the character had still not finished the intro.", true);
                assists++; rep.cheats++;
                PlayerActions.Local.CmdIntroDone();
                yield return new WaitForSeconds(2f);
            }
            EndLeg();
        }

        // ---- Cutscenes: sat through, then on with it ----

        bool watching;
        int scenesSeen;
        float sceneOver = -1f;   // when the last one ended

        /// <summary>Sits through a cutscene and makes sure control really comes back: the HUD, the keys, the
        /// camera, and legs that walk.</summary>
        IEnumerator WatchScene()
        {
            float t0 = Time.realtimeSinceStartup;
            int finished = Cutscenes.Cutscene.Finished;
            Motor.BotGoal = null;
            Say("a cutscene plays: watching");
            while (Cutscenes.Cutscene.Playing && Time.realtimeSinceStartup - t0 < 120f) yield return null;
            if (Cutscenes.Cutscene.Playing)
            {
                Note("softlock", "A cutscene never ended", $"Still playing after 120 s, at shot {Cutscenes.Cutscene.Current.ShotId}. The bot skipped it.", true);
                assists++; rep.cheats++;
                Cutscenes.Cutscene.Skip();
                float t = Time.realtimeSinceStartup + 5f;
                while (Cutscenes.Cutscene.Playing && Time.realtimeSinceStartup < t) yield return null;
            }
            float took = Time.realtimeSinceStartup - t0;
            yield return new WaitForSeconds(2f);
            string wrong = Hud.IntroPlaying ? "the keys are still off" : Hud.Hidden ? "the HUD is still hidden" : PlayerMotor.Director != null ? "the camera is still the scene's" : null;
            yield return CloseDialogs();
            if (Me.Vitals.Sitting.Value) { PlayerActions.Local.CmdSit(false); yield return new WaitForSeconds(0.6f); }
            Vector3 from = Here;
            for (int i = 0; i < 4 && !Dead && Flat(Here, from) < 1.5f; i++)
            {
                float t = Time.time + 1.5f;
                while (Time.time < t && !Dead && Flat(Here, from) < 1.5f) { Motor.BotGoal = from + Quaternion.Euler(0, i * 90f, 0) * Vector3.forward * 4f; yield return null; }
            }
            Motor.BotGoal = null;
            if (!Dead && Flat(Here, from) < 1.5f) wrong = (wrong == null ? "" : wrong + ", and ") + "the body doesn't walk";
            if (wrong != null) Note("softlock", "Control never came back after a cutscene", $"The scene was over for some seconds and {wrong}.", true);
            scenesSeen++;
            if (leg != null) leg.note = (leg.note == "" || leg.note == null ? "" : leg.note + "; ") + $"a cutscene played, {took:F0} s";
            Say($"the cutscene is over after {took:F0} s ({(Cutscenes.Cutscene.Finished > finished ? "ended" : "did not end")}), control {(wrong == null ? "is back" : "is NOT back: " + wrong)}");
            sceneOver = Time.time;
            lastStirred = Time.realtimeSinceStartup;
            watching = false;
        }

        /// <summary>The raid's cutscene plays near the Waking Stone from level 4, and the route doesn't lead back there.
        /// So it comes last, where Wendz can't change the fights measured before it. The bot is put down a walk away.</summary>
        IEnumerator RaidAtTheStone()
        {
            Monolith stone = Monolith.Find("forest_1");
            if (scenesSeen > 0 || Level < 4 || stone == null) yield break;
            if (Dead) yield return ComeBack();
            Begin("raid", "Back to the Waking Stone: the raid");
            if (Quest("stop_ezra").id == null) { Motor.Teleport(OnFoot(Grounded(new Vector3(Wilds.FordX, 0f, WorldLayout.RiverZ(Wilds.FordX) + 26f))), 0f); }
            float t0 = Time.time;
            while (Quest("stop_ezra").id == null && Time.time - t0 < 15f) yield return null;
            Motor.Teleport(OnFoot(Grounded(stone.transform.position + new Vector3(110f, 0f, 20f))), 0f);
            yield return new WaitForSeconds(6f);
            for (int i = 0; i < 3 && scenesSeen == 0 && !TimeUp; i++)
            {
                yield return Go(OnFoot(Grounded(stone.transform.position + new Vector3(12f, 0f, 0f))), 6f, 120f);
                if (Dead) yield return ComeBack();
                float t = Time.time + 10f;
                while (scenesSeen == 0 && Time.time < t) yield return null;
            }
            if (scenesSeen == 0) Note("softlock", "The raid's cutscene never played", $"At level {Level}, walked to the Waking Stone. The quest is at \"{Quest("stop_ezra").step}\".", true);
            EndLeg(null, scenesSeen > 0 ? leg.note : "no cutscene");
        }

        // ---- "Where Are We?": whatever its steps are, in the order the log gives them ----

        static PlayerView.LogEntry Quest(string id) => View.log.FirstOrDefault(l => l.id == id && l.kind == "quest");

        IEnumerator FirstQuest()
        {
            string step = null;
            float since = 0f;
            int tries = 0;
            while (!TimeUp)
            {
                var q = Quest(Line);
                if (q.done) break;
                string now = q.id == null ? "none" : q.stepId ?? "";
                if (now != step)
                {
                    EndLeg();
                    step = now; since = Time.time; tries = 0;
                    if (step == "none") Begin("quest_none", "Waiting for the first quest");
                    else Begin("quest_" + step, "Quest: " + Regex.Replace(q.step ?? step, @" \([^)]*\)$", ""));
                }
                bool hunting = step == "hunt" || step.StartsWith("Collect:") || step.StartsWith("Kill:");
                float budget = hunting ? (quick ? 420f : HuntBudget) : StepBudget;
                if (Time.time - since > budget)
                {
                    Note("softlock", $"Quest step never completed: {q.step}", $"The bot worked on it for {budget:F0} s ({tries} tries) and \"{q.title}\" did not move on. Step id {step}.", true);
                    yield return Assist(step == "none" ? "/quest " + Line : $"/quest {Line} step");
                    since = Time.time;   // if even that doesn't move it, it is noted again (counted), and Run's clock ends it
                    continue;
                }
                tries++;
                if (story && step == "hunt" && !kitSeen) { yield return AfterKit(); since = Time.time; }
                yield return DoStep(step, budget - (Time.time - since));
                if (Dead) yield return ComeBack();
                yield return new WaitForSeconds(0.5f);
            }
            EndLeg();
        }

        IEnumerator DoStep(string step, float budget)
        {
            int colon = step.IndexOf(':');
            string kind = colon > 0 ? step.Substring(0, colon) : step, target = colon > 0 ? step.Substring(colon + 1) : "";
            switch (kind)
            {
                case "none": yield return new WaitForSeconds(1f); break;
                case "Talk": yield return TalkStep(target); break;
                case "reward": yield return TalkStep("greeter_1"); break;
                case "Bind": yield return Bind(string.IsNullOrEmpty(target) ? "forest_1" : target); break;
                case "gear": yield return CloseDialogs(); yield return DressUp(); yield return new WaitForSeconds(2f); break;
                case "spark": yield return SparkTheBoar(); break;
                case "hunt":
                {
                    // "(deer 1/3, boar 2/3)" at the end of the step's text: whichever is still short.
                    var m = Regex.Match(Quest(Line).step ?? "", @"deer (\d+)/(\d+), boar (\d+)/(\d+)");
                    bool deer = !m.Success || int.Parse(m.Groups[1].Value) < int.Parse(m.Groups[2].Value);
                    bool boar = !m.Success || int.Parse(m.Groups[3].Value) < int.Parse(m.Groups[4].Value);
                    var ids = new List<string>();
                    if (deer) ids.Add("deer");
                    if (boar) ids.Add("feral_boar");
                    yield return HuntOne(e => ids.Contains(e), 1, Level + 1, 450f, budget);
                    break;
                }
                case "Collect":
                    // Hides come off boars; anything else is a step this bot hasn't been taught.
                    if (target == "boar_hide") yield return HuntOne(e => e == "feral_boar", 1, Level + 1, 450f, budget);
                    else yield return Untaught(step);
                    break;
                case "Kill": yield return HuntOne(e => e == target, 1, Level + 2, 2000f, budget); break;
                case "Go":
                {
                    WorldMarker mk = WorldMarker.Find(target);
                    Monolith st = mk == null ? Monolith.Find(target) : null;
                    if (mk == null && st == null) { Note("softlock", "A quest step points at a place that isn't there", "Marker " + target); yield return Untaught(step); break; }
                    yield return Go(mk != null ? mk.transform.position : st.transform.position, mk != null ? Mathf.Max(2f, mk.radius * 0.5f) : 5f, budget);
                    yield return new WaitForSeconds(2f);
                    break;
                }
                default: yield return Untaught(step); break;
            }
        }

        IEnumerator Untaught(string step)
        {
            Note("bot", "The bot doesn't know this quest step yet: " + step, "Skipped with a test command. Teach it in Playthrough.DoStep.");
            yield return Assist($"/quest {Line} step");
        }

        /// <summary>Talk to someone and take the reply that moves the first quest on.</summary>
        IEnumerator TalkStep(string who)
        {
            // Ruth speaks first when you wake: give her a moment before walking up and pressing E.
            float until = Time.time + 6f;
            while (Hud.OpenDialogTalker != who && Time.time < until && who == "greeter_1" && Level == 1 && View.abilities.Count == 0) yield return null;
            if (Hud.OpenDialogTalker != who)
            {
                yield return CloseDialogs();
                yield return PressE("talk:" + who);
            }
            for (int i = 0; i < 6 && Hud.OpenDialogTalker == who; i++)
            {
                List<string> replies = Hud.OpenDialogOptions();
                string pick = replies.Contains("ruth:w:" + classId) ? "ruth:w:" + classId
                    : replies.FirstOrDefault(r => r == "q:" + Line) ?? replies.FirstOrDefault(r => r.StartsWith("ruth:w:"));
                if (pick == null) { yield return CloseDialogs(); yield break; }
                yield return new WaitForSeconds(1.5f);   // reads a little
                Say("reply " + pick);
                Hud.PickReply(pick);
                yield return new WaitForSeconds(1.2f);
            }
        }

        IEnumerator CloseDialogs()
        {
            for (int i = 0; i < 3 && Hud.OpenDialogTalker != null; i++)
            {
                if (Hud.OpenDialogOptions().Contains("bye")) Hud.PickReply("bye"); else Hud.Close(Hud.Window.Dialog);
                yield return new WaitForSeconds(0.5f);
            }
        }

        IEnumerator Bind(string stone)
        {
            yield return CloseDialogs();
            yield return PressE("monolith:" + stone);
            yield return new WaitForSeconds(1.5f);
        }

        IEnumerator SparkTheBoar()
        {
            yield return CloseDialogs();
            Npc boar = Npcs().Where(n => Living(n) && n.DisplayName == "a wild boar").OrderBy(n => Flat(n.transform.position, Here)).FirstOrDefault();
            if (boar == null) { yield return new WaitForSeconds(2f); yield break; }
            yield return Go(boar.transform.position, 12f, 60f);
            if (!Living(boar)) yield break;
            PlayerActions.Local.CmdTarget(boar.NetworkObject);
            yield return new WaitForSeconds(0.5f);
            PlayerActions.Local.CmdUseAbility("spark");
            yield return new WaitForSeconds(6f);
        }

        // ---- The town and the Ford Stone ----

        IEnumerator Ford()
        {
            Begin("ford", "Take Maud's work in the town, bind at the Ford Stone");
            if (Quest("maud_hides").id == null)
            {
                yield return PressE("talk:builder");
                if (Hud.OpenDialogOptions().Contains("job:builder")) { Hud.PickReply("job:builder"); yield return new WaitForSeconds(1.5f); }
                if (Quest("maud_hides").id == null)
                    Note("softlock", "Maud gave no work", "Talked to the builder in the town; no job reply, or taking it started no quest.", true);
            }
            yield return CloseDialogs();
            yield return Bind("forest_2");
            if (Me.BoundMonolith.Value != "forest_2")
                Note("softlock", "Could not bind to the Ford Stone", "Pressed E at it and stayed bound to " + (Me.BoundMonolith.Value ?? "nowhere"), true);
            yield return CloseDialogs();
            EndLeg();
        }

        // ---- Levels ----

        /// <summary>Hunts what is worth fighting within range of here until the level is reached. Falling short
        /// is a pace note, and the level is then set so the rest of the route still gets played.</summary>
        IEnumerator HuntToLevel(string id, string title, int level, float budget, float range)
        {
            if (Level >= level) yield break;
            Begin(id, title);
            Vector3 centre = Here;
            float until = Time.time + (quick ? 180f : budget), t0 = Time.time;
            int xp0 = rep.legs.Sum(l => l.xp);
            while (Level < level && Time.time < until && !TimeUp)
            {
                yield return HuntOne(e => Huntable(e), Mathf.Max(1, Level - 1), Level + 1, centre.x + range, until - Time.time, centre, range);
                if (Dead) yield return ComeBack();
            }
            if (Level < level)
            {
                float perMinute = (rep.legs.Sum(l => l.xp) - xp0) / Mathf.Max(0.1f, (Time.time - t0) / 60f);
                int need = 0;
                for (int l = Level; l < level; l++) need += Rules.XpToNext(l);
                need -= (int)Me.Xp.Value;
                if (!quick) Note("pace", $"Not level {level} after {(Time.time - t0) / 60f:F0} minutes of hunting", $"Reached level {Level} at {perMinute:F0} XP a minute; {need} XP short, about {need / Mathf.Max(1f, perMinute):F0} minutes more.");
                yield return Assist("/level " + level);
                EndLeg(quick ? "ok" : "assisted", $"set to level {level} ({perMinute:F0} XP a minute before that)");
                yield return SpendPoints();
                yield break;
            }
            EndLeg();
        }

        static bool Huntable(string enemy)
        {
            EnemyDef d = GameData.Get().Enemy(enemy);
            return d != null && !d.waterOnly && d.disposition != Disposition.Friendly && (d.group ?? "") != "reborn" && !enemy.StartsWith("reborn") && !enemy.Contains("skeleton");
        }

        // ---- A stretch of road or dungeon: three deaths on it and it needs help ----

        IEnumerator Trek(string id, string title, Vector3 to, float stop, float budget = 900f)
        {
            Begin(id, title);
            yield return Reach(to, stop, budget);
            EndLeg();
        }

        IEnumerator Reach(Vector3 to, float stop, float budget)
        {
            int died = 0;
            int floor = DungeonLayout.FloorAt(to)?.index ?? -1;
            float until = Time.time + budget;
            while (!TimeUp)
            {
                // Woke at a stone on another floor (or up top): the way back down was played already.
                if (floor >= 0 && FloorNow != floor) yield return BackToFloor(floor);
                yield return Rest();
                yield return DressUp();
                yield return Go(to, stop, Mathf.Max(20f, until - Time.time));
                if (arrived) break;
                if (Dead)
                {
                    died++;
                    string by = lastKiller;
                    yield return ComeBack();
                    if (died >= (quick ? 2 : 3) && !god) { Wall(died, by); yield return God(true); }
                    until = Time.time + budget;   // the whole stretch over again, from the stone
                    continue;
                }
                if (Time.time < until) continue;
                Note("softlock", "Could not get there in time", $"{budget:F0} s to reach ({to.x:F0}, {to.y:F0}, {to.z:F0}) and still {Flat(Here, to):F0} m away.", true);
                assists++; rep.cheats++;
                Motor.Teleport(OnFoot(to), 0f);
                yield return new WaitForSeconds(1f);
                break;
            }
            yield return God(false);
        }

        void Wall(int died, string by) =>
            Note("wall", $"Died {died} times on: {leg.title}", $"Last to {by}, at level {Level}. The bot went on unhurtable from here, so this stretch's later fights don't count for balance.");

        // ---- The dungeon ----

        static DungeonStairs Stairs(string to) => Interactables.All.OfType<DungeonStairs>().FirstOrDefault(s => s.to == to);
        static Vector3 StairsPosition(string id) => Interactables.Find("stairs:" + id) is DungeonStairs s ? s.transform.position : new Vector3(738f, 0f, 250f);
        int FloorNow => DungeonLayout.FloorAt(Here)?.index ?? -1;

        /// <summary>Walks to a stairway and takes it; notes it if the other side isn't the floor it should be.</summary>
        IEnumerator TakeStairs(string to, int floor)
        {
            DungeonStairs st = Stairs(to);
            if (st == null) { Note("softlock", "No stairs lead to " + to); }
            else
            {
                // The front door stands 3 m behind where the walkable ground ends: E reaches it from there.
                yield return Reach(st.transform.position, st.id == "hill" ? 3.3f : 2.5f, 900f);
                for (int i = 0; i < 3 && FloorNow != floor && !Dead; i++)
                {
                    PlayerActions.Local.CmdInteract(st.InteractId);
                    yield return new WaitForSeconds(1.5f);
                    if (Hud.OpenDialogOptions().Contains("crawl:normal")) { Hud.PickReply("crawl:normal"); yield return new WaitForSeconds(2f); }
                }
            }
            if (Dead) yield return ComeBack();
            if (FloorNow == floor || TimeUp) yield break;
            Note("softlock", $"The stairs didn't lead to {DungeonLayout.Floors[floor].name}", $"Pressed E three times at the stairs and stayed at ({Here.x:F0}, {Here.y:F0}, {Here.z:F0}).", true);
            yield return Assist("/dng " + floor);
        }

        IEnumerator QuickLevel(int level) { if (quick && Level < level) { yield return Assist("/level " + level); yield return SpendPoints(); } }

        IEnumerator HouseGround()
        {
            yield return QuickLevel(5);
            Begin("house", "The house, ground floor: the hall and the cloakroom");
            yield return Look(DungeonLayout.HillLanding);   // the porch: the story only moves on for someone who stands there a second
            yield return TakeStairs(DungeonLayout.Landing(DungeonLayout.Ground), DungeonLayout.Ground);
            yield return Reach(DungeonLayout.CellarStone, 4f, 120f);
            yield return Bind(DungeonLayout.CellarStoneId);
            if (Me.BoundMonolith.Value != DungeonLayout.CellarStoneId) Note("softlock", "Could not bind to the Cloakroom Stone", "", true);
            yield return Look("curio_house_hall", "curio_house_dining");
            yield return Touch("house:card");
            yield return Look("curio_house_servants", "curio_house_music", "curio_house_hunt");
            yield return TakeStairs(DungeonLayout.Landing(DungeonLayout.Upper), DungeonLayout.Upper);
            EndLeg();
        }

        IEnumerator HouseUpstairs()
        {
            yield return QuickLevel(5);
            Begin("gallery", "The house, upstairs: the portrait gallery to the back stair");
            yield return Look("curio_house_gallery", "curio_house_nursery");
            yield return Touch("house:toy_ball");
            yield return Touch("house:closet", 4);
            yield return Look("curio_house_sick");
            yield return TakeStairs(DungeonLayout.Landing(DungeonLayout.Top), DungeonLayout.Top);
            EndLeg();
        }

        /// <summary>The top floor: the words off the Librarian, the key off the clock warden, and down the hatch.</summary>
        IEnumerator HouseTop()
        {
            yield return QuickLevel(5);
            Begin("top", "The house, top floor: the Librarian, the clock and the hatch");
            yield return Look("curio_house_nursery2", "curio_dungeon_stacks");
            beaten = null;
            Vector3 desk = DungeonLayout.Spot("librarian");
            yield return Reach(desk, 8f, 900f);
            yield return Boss("librarian", DungeonLayout.Top, desk, () => beaten == "librarian" || View.Count("phrase_list") > 0);
            if (beaten == "librarian" && View.Count("phrase_list") == 0)
                Note("snag", "The Librarian's list of phrases was lost", $"He fell, and no list came into the bag ({SlotsUsed(true)} of {Bags.MaterialSlots} material slots used), though quest things should always fit. The door should still open to the words.");
            else if (View.Count("phrase_list") == 0)
            {
                Note("softlock", "The Librarian's list of phrases never came", "Without it the iron door stays shut and the way down is closed.", true);
                yield return Assist("/dng words");
            }
            yield return Look("curio_house_map", "curio_house_still");
            Vector3 clock = DungeonLayout.Spot("clock");
            yield return Reach(clock, 8f, 900f);
            yield return Boss("reborn_warden", DungeonLayout.Top, clock, () => EstateState.Has(EstateState.Key));
            if (!EstateState.Has(EstateState.Key))
            {
                Note("softlock", "The clock warden's key never came", "Without it the hearth stays shut and the way down is closed.", true);
                yield return Assist("/dng key");
            }
            yield return TakeStairs(DungeonLayout.FromHatch, DungeonLayout.Ground);
            yield return Look("curio_house_chapel");
            yield return TakeStairs(DungeonLayout.Landing(DungeonLayout.Under), DungeonLayout.Under);
            EndLeg();
        }

        /// <summary>Behind the hearth: the workroom, the door that wants the words, and the boards over the still water.</summary>
        IEnumerator HouseUnder()
        {
            yield return QuickLevel(6);
            Begin("under", "Under the house: the workroom, the iron door and the still water");
            Vector3 inside = DungeonLayout.Spot("word_in");
            yield return Look(DungeonLayout.Landing(DungeonLayout.Under), "curio_dungeon_lab");
            if (Talker.Find(DungeonLayout.LabDoor) is Talker door)
            {
                yield return Reach(DungeonLayout.Spot("word_out"), 1.5f, 900f);
                PlayerActions.Local.CmdInteract(door.InteractId);
                yield return new WaitForSeconds(1.2f);
                if (Hud.OpenDialogOptions().Contains("dng:openup")) Hud.PickReply("dng:openup");
                yield return new WaitForSeconds(2f);
            }
            if (Flat(Here, inside) > 4f)
            {
                Note("softlock", "The iron door didn't open to the words", $"Said \"Open up\" and stayed at ({Here.x:F0}, {Here.z:F0}).", true);
                yield return Assist("/dng lab");
            }
            labOpen = true;
            yield return Reach(DungeonLayout.In("way"), 2f, 600f);
            EndLeg();
        }

        /// <summary>After a death: back in from the Cloakroom Stone. The walk back was played once already, so it is skipped.</summary>
        bool labOpen;
        IEnumerator BackToFloor(int floor)
        {
            Say("back to floor " + floor);
            // The iron door shuts behind you: once it has been opened honestly, start again inside it.
            PlayerActions.Local.CmdChat(floor == DungeonLayout.Under && labOpen ? "/dng lab" : "/dng " + floor);
            yield return new WaitForSeconds(2f);
        }

        /// <summary>A named fight: kill it, up to two honest tries, then with help.</summary>
        IEnumerator Boss(string enemy, int floor, Vector3 near, Func<bool> done)
        {
            int died = 0;
            float until = Time.time + 600f;
            while (!done() && Time.time < until && !TimeUp)
            {
                if (Dead)
                {
                    died++;
                    string by = lastKiller;
                    yield return ComeBack();
                    if (died >= 2 && !god) { Wall(died, by); yield return God(true); }
                }
                if (FloorNow != floor) { yield return BackToFloor(floor); yield return Rest(); }
                Npc n = Npcs().Where(x => Living(x) && x.DefId.Value == enemy).OrderBy(x => Flat(x.transform.position, Here)).FirstOrDefault();
                if (n == null || Flat(n.transform.position, Here) > 14f) { yield return Go(n != null ? n.transform.position : near, 8f, 120f); if (Dead) continue; }
                if (n != null && Living(n)) yield return Fight(n.Combatant, 240f);
                yield return new WaitForSeconds(1f);
                if (n == null && Time.time > until - 480f) break;   // it isn't there
            }
            yield return God(false);
        }

        // ---- The deep room: the waves, the cat, Ezra ----

        static Npc Ezra() => Npcs().FirstOrDefault(n => Living(n) && n.DefId.Value == "ezra");

        IEnumerator DeepRoom()
        {
            yield return QuickLevel(6);
            Begin("deep", "The deep room: the waves, the cat, Ezra");
            Vector3 middle = DungeonLayout.Spot("ezra");
            int died = 0;
            float until = Time.time + 1200f;
            bool met = false;
            while (Time.time < until && !TimeUp)
            {
                if (Dead)
                {
                    died++;
                    string by = lastKiller;
                    yield return ComeBack();
                    if (died >= 2 && !god) { Wall(died, by); yield return God(true); }
                }
                if (FloorNow != DungeonLayout.Under) { yield return BackToFloor(DungeonLayout.Under); yield return Rest(); }
                Npc e = Ezra();
                string form = e != null ? e.Form.Value : null;
                if (e != null && form != "cat") { met = true; break; }   // her fight is being redesigned (Bruce 12-22): this is far enough
                Combatant on = AttackerOnMe();
                if (on != null) { yield return Fight(on, 120f); continue; }
                if (form == "cat")
                {
                    yield return Rest();
                    yield return PressE("npc:ezra");
                    if (Hud.OpenDialogOptions().Contains("ezra:pet")) Hud.PickReply("ezra:pet");
                    yield return new WaitForSeconds(3f);
                    if (Ezra() is Npc still && still.Form.Value == "cat") Note("softlock", "The cat didn't turn into Ezra", "Talked to it and called it over.", true);
                    continue;
                }
                // One of a wave can give up and stand where it rose. The next wave waits for it, so go and find it.
                Npc left = Npcs().Where(n => Living(n) && !LeftAlone(n) && !n.DefId.Value.StartsWith("companion") && DungeonLayout.InDeep(n.transform.position))
                    .OrderBy(n => Flat(n.transform.position, Here)).FirstOrDefault();
                if (left != null)
                {
                    if (waves > 0 && left.Combatant.TargetCombatant == null) Note("snag", "A wave enemy gave up and stood waiting", "The next wave only comes once it is dead, so a player has to go and look for it.");
                    yield return Rest();
                    yield return Go(left.transform.position, 12f, 60f);
                    if (!Dead && Living(left)) yield return Fight(left.Combatant, 120f);
                    continue;
                }
                if (Flat(Here, middle) > 10f) { yield return Go(middle, 6f, 120f); continue; }
                yield return new WaitForSeconds(1f);   // between waves
            }
            yield return God(false);
            if (!met)
            {
                if (!TimeUp) Note("softlock", "The deep room never got to the cat and Ezra", $"20 minutes in the room, {died} deaths.", true);
                EndLeg("failed");
                yield break;
            }
            Say("Ezra has appeared");
            EndLeg(null, "Ezra's fight is left out: it is being redesigned");
        }
    }
}
