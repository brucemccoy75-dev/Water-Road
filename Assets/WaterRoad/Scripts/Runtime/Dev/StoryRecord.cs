using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using WaterRoad.Data;
using WaterRoad.Net;

namespace WaterRoad
{
    /// <summary>Words the opening writes on the screen, for whoever is keeping a record (StoryRecord). Nobody listening: nothing happens.</summary>
    public static class StoryFeed
    {
        public static event Action<string> Screen;
        public static void Say(string text) { if (!string.IsNullOrWhiteSpace(text)) Screen?.Invoke(text.Trim()); }
    }

    /// <summary>
    /// Everything the game tells a player, in the order they meet it, written to story.md beside the playthrough's
    /// report, with pictures (Bruce 12-23: does the story come across?). Someone who knows nothing about the game then
    /// reads only that and says what they think is going on: Tools/story-reader.md.
    ///
    /// So it writes down what is on the player's screen and nothing else: no ids, no quest step names, no notes about
    /// what a scene is meant to show. Cutscene shots are pictures and their spoken lines. Lines already read once are
    /// left out when they come again.
    /// </summary>
    public sealed class StoryRecord : MonoBehaviour
    {
        string folder, file;
        readonly HashSet<string> said = new HashSet<string>();
        readonly HashSet<string> met = new HashSet<string>();
        readonly Dictionary<string, string> threads = new Dictionary<string, string>();
        readonly Queue<(float at, string name)> pictures = new Queue<(float, string)>();
        int picture;
        float nextIntroPicture, begun;
        string zone, shot, line, compass;
        bool introOn, sceneOn, late, toldOfDeath;
        readonly List<ChatMessage> unseen = new List<ChatMessage>();   // chat that came while a film hid it: read afterwards
        int level;

        public static StoryRecord Begin(GameObject on, string folder)
        {
            var r = on.AddComponent<StoryRecord>();
            r.folder = folder;
            r.file = Path.Combine(folder, "story.md");
            File.WriteAllText(r.file, "# What the player saw, heard and read, in order\n", new UTF8Encoding(false));
            r.begun = Time.realtimeSinceStartup;
            return r;
        }

        private void OnEnable()
        {
            StoryFeed.Screen += OnScreen;
            Hud.DialogOpened += OnDialog;
            Hud.ReplyPicked += OnReply;
            Hud.ChatArrived += OnChat;
            PlayerActions.Toast += OnToast;
            PlayerActions.Died += OnDied;
            PlayerActions.Flash += OnDream;
            PlayerView.Changed += OnView;
        }

        private void OnDisable()
        {
            StoryFeed.Screen -= OnScreen;
            Hud.DialogOpened -= OnDialog;
            Hud.ReplyPicked -= OnReply;
            Hud.ChatArrived -= OnChat;
            PlayerActions.Toast -= OnToast;
            PlayerActions.Died -= OnDied;
            PlayerActions.Flash -= OnDream;
            PlayerView.Changed -= OnView;
        }

        // ---- Writing ----

        static string Plain(string s) => Regex.Replace(s ?? "", @"</?(b|i|size|color)[^>]*>", "").Replace("\r", "").Trim();

        void Write(string text)
        {
            try { File.AppendAllText(file, "\n" + text + "\n", new UTF8Encoding(false)); }
            catch (IOException e) { Debug.LogWarning("[WaterRoad] story record: " + e.Message); }
        }

        /// <summary>True the first time these words come.</summary>
        bool Fresh(string text) => said.Add(Regex.Replace(text, @"\s+", " "));

        /// <summary>A picture of the screen a moment from now, named in the text here.</summary>
        void Picture(float wait = 0.1f)
        {
            string name = $"story-{++picture:000}.png";
            pictures.Enqueue((Time.realtimeSinceStartup + wait, name));
            Write($"[picture: {name}]");
        }

        // ---- What comes in ----

        void OnScreen(string text) => Write("On the screen: `" + Plain(text) + "`");

        void OnDialog()
        {
            string who = Hud.OpenDialogSpeaker ?? "Someone", role = Hud.OpenDialogRole, text = Plain(Hud.OpenDialogText);
            if (Fresh(who + ": " + text)) Write($"**{who}**{(string.IsNullOrEmpty(role) ? "" : $" ({role})")}: {text}");
            if (met.Add(who)) Picture(1.2f);
            var labels = Hud.OpenDialogLabels().Where(l => Fresh("reply " + who + " " + l)).ToList();
            if (labels.Count > 0) Write("Replies you can give: " + string.Join(" | ", labels));
        }

        void OnReply(string id, string label) { if (id != "bye" && id != "back") Write("You: " + Plain(label)); }

        void OnChat(ChatMessage m)
        {
            string text = Plain(m.Text);
            if (text == "" || text.StartsWith("/")) return;
            if (Hud.IntroPlaying || Cutscenes.Cutscene.Current != null) { unseen.Add(m); return; }
            // The bot's own dream is brought on by a test command: a player only sees that they died.
            if (text.StartsWith("You were killed by "))
            {
                bool test = text.Contains("test command");
                if (!test || !toldOfDeath) Write(test ? "You die." : text);
                toldOfDeath = false;
                return;
            }
            if (m.Kind == ChatKind.System || m.Kind == ChatKind.Combat) return;
            if (m.Kind == ChatKind.Xp && text.Contains(" experience")) return;
            // Bag keeping, one line for every pelt: not story.
            if (m.Kind == ChatKind.Loot && Regex.IsMatch(text, @"^You (equip|take off|sell|buy|throw|hand|loot|get|receive|gather|pick|find|craft|make|need both)|left behind|picks up|pick up| wins it")) return;
            if (Regex.IsMatch(text, @"\d+/\d+")) return;
            if (!string.IsNullOrEmpty(m.From)) text = m.From + ": " + text;
            if (Fresh(text)) Write(text);
            if (text.StartsWith("New in your Discovery Log")) Picture();
        }

        void OnToast(string text) { text = Plain(text); if (text != "" && Fresh("toast " + text)) Write("Banner: " + text); }

        void OnDied(string title, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            Write("You die.");   // the chat's own line about it comes after the dream
            toldOfDeath = true;
            OnDream(title, text);
        }

        void OnDream(string title, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            Write($"The screen goes dark. **{Plain(title)}**\n\n{Plain(text)}");
            Picture(1.5f);
        }

        /// <summary>The Discovery Log, as it changes.</summary>
        void OnView()
        {
            PlayerView v = PlayerView.Current;
            foreach (PlayerView.LogEntry e in v.log)
            {
                if (e.kind == "quest")
                {
                    string step = Regex.Replace(e.step ?? "", @"\s*\([^()]*\d+/\d+[^()]*\)$", "");
                    string now = e.done ? "done" : step + "\n" + e.hint;
                    bool known = threads.TryGetValue(e.id, out string was);
                    if (known && was == now) continue;
                    threads[e.id] = now;
                    if (e.done) Write($"Discovery Log, thread finished: **{e.title}**.{(string.IsNullOrEmpty(e.text) ? "" : " " + Plain(e.text))}");
                    else Write($"Discovery Log, {(known ? "next step" : "new thread")}: **{e.title}**. {Plain(step)}{(string.IsNullOrEmpty(e.hint) ? "" : " (" + Plain(e.hint) + ")")}");
                    continue;
                }
                if (e.kind == "flash" || threads.ContainsKey(e.kind + e.id)) continue;   // a dream was read in full when it came
                threads[e.kind + e.id] = "";
                string part = e.kind == "place" ? "Places" : e.kind == "slip" ? "Things that were wrong" : e.kind == "note" ? "Notes" : "";
                Write($"Discovery Log, {part}: **{e.title}**{(e.kind == "slip" && !string.IsNullOrEmpty(e.source) ? $" ({e.source})" : "")}. {Plain(e.text)}");
            }
            if (v.compass && v.compassLabel != compass)
            {
                compass = v.compassLabel;
                if (!string.IsNullOrEmpty(compass)) Write("Your compass points to: " + compass);
            }
        }

        // ---- Every frame: the opening, cutscenes, places, pictures ----

        private void Update()
        {
            float now = Time.realtimeSinceStartup;
            if (pictures.Count > 0 && now >= pictures.Peek().at && !late)
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, pictures.Dequeue().name));
                late = true;   // one a frame: a second in the same frame would replace the first
            }
            else late = false;

            var scene = Cutscenes.Cutscene.Current;
            bool intro = scene == null && Hud.IntroPlaying;
            if (intro != introOn)
            {
                introOn = intro;
                Write(intro ? "## A film begins" : "(The film ends. You can move.)");
                nextIntroPicture = now + 1.5f;
            }
            if (intro && now >= nextIntroPicture) { nextIntroPicture = now + 2.5f; Picture(0f); }

            if ((scene != null) != sceneOn)
            {
                sceneOn = scene != null;
                shot = line = null;
                Write(sceneOn ? "## A film begins" : "(The film ends. You can move.)");
            }
            if (scene != null)
            {
                if (scene.ShotId != shot && scene.ShotId != "")
                {
                    shot = scene.ShotId;
                    // Each shot early and late, so a move or something changing in it shows.
                    Picture(scene.ShotLength * 0.25f);
                    if (scene.ShotLength > 2.5f) Picture(scene.ShotLength * 0.8f);
                }
                if (scene.Spoken != null && scene.Spoken != line)
                {
                    line = scene.Spoken;
                    Write(string.IsNullOrEmpty(scene.SpokenBy) ? Plain(line) : $"**{scene.SpokenBy}**: {Plain(line)}");
                }
                return;
            }
            if (intro) return;
            if (unseen.Count > 0)
            {
                ChatMessage[] waiting = unseen.ToArray();
                unseen.Clear();
                foreach (ChatMessage m in waiting) OnChat(m);
            }
            if (PlayerCharacter.Local == null) return;

            int l = PlayerCharacter.Local.Level.Value;
            if (l != level) { if (level > 0 && l > level) Write($"(You are level {l} now.)"); level = l; }
            string at = Hud.ZoneTitle;
            if (at != null && at != zone)
            {
                zone = at;
                if (Fresh("zone " + at)) { Write($"## {at}\n\n({(now - begun) / 60f:F0} minutes in)"); Picture(1.5f); }
                else Write($"(You are back in: {at.Split('\n')[0]})");
            }
        }
    }

    public sealed partial class Hud
    {
        /// <summary>A talk window opened (read it with the OpenDialog accessors), and the reply picked in it: id, words.</summary>
        public static event Action DialogOpened;
        public static event Action<string, string> ReplyPicked;

        public static string OpenDialogSpeaker => instance != null ? instance.dialogSpeaker : null;
        public static string OpenDialogText => instance != null ? instance.dialogText : null;
        public static string OpenDialogRole => instance != null && World.Talker.Find(instance.dialogTalker) is World.Talker t && !t.IsWaker ? t.role : null;
        public static List<string> OpenDialogLabels() => instance == null ? new List<string>() : instance.dialogOptions.Where(o => o.id != "bye" && o.id != "back").Select(o => o.label).ToList();

        /// <summary>The big words when you walk into a place, and the small ones under them.</summary>
        public static string ZoneTitle => instance == null || instance.lastZone == null || instance.zoneTitle == null ? null
            : instance.zoneTitle.text + (string.IsNullOrEmpty(instance.zoneSub.text) ? "" : "\n" + instance.zoneSub.text);
    }
}
