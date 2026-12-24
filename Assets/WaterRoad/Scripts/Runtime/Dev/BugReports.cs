using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using FishNet;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;
using UnityEngine.InputSystem;
using WaterRoad.Data;
using WaterRoad.Net;
using WaterRoad.World;

namespace WaterRoad
{
    /// <summary>
    /// F8: a bug report (Bruce 12-22). It takes the screenshot first, then asks for an optional note, and leaves
    /// a folder in the reports folder: screenshot.png, report.json (place, level, gear, target, quests, camera),
    /// report.md (the same for people), log-client.txt and log-server.txt (the last 30 s). report.json is written
    /// last, so a folder that has one is complete.
    ///
    /// The F10 panel lists the reports. Go puts you there with the state the report had (dev server); nothing is
    /// saved while you are there, and Put me back returns your own character (Server/GameServer.Report.cs).
    /// A status.txt in a report's folder (say "fixed in abc1234") shows beside it in the list.
    /// Chat: /bug [note], /reports [go n|back|folder].
    /// </summary>
    public sealed class BugReports : MonoBehaviour
    {
        public static BugReports Instance { get; private set; }

        const float LogSeconds = 30f, ServerWait = 3f;
        const int ListMost = 8;

        /// <summary>The note box has the keyboard (and for a moment after, so its Enter or Esc does nothing else).</summary>
        public static bool NoteOpen => Instance != null && (Instance.noteOpen || Time.unscaledTime < Instance.keysBackAt);
        public static bool Covers(Vector2 mouse) => Instance != null && (Instance.noteRect.Contains(mouse) || Instance.bannerRect.Contains(mouse));

        // The report being made.
        BugReport making;
        string makingFolder, serverLog = "";
        bool noteComing, noteOpen, focusNote, answered;
        string note = "";
        float keysBackAt, askedAt;

        // Visiting one.
        BugReport visiting, asked;

        Rect noteRect, bannerRect;
        NetworkManager hooked;
        float fps = 60f;

        private void Awake()
        {
            Instance = this;
            DevCommands.Register("bug", "/bug [note]", "Save a bug report now with this note (F8 asks for the note).", p =>
            {
                // For test scripts: /bug open is F8, /bug save [note] is its Enter.
                if (p.Length == 2 && p[1] == "open") Begin(true, "");
                else if (p.Length > 1 && p[1] == "save" && noteOpen) { note = string.Join(" ", p.Skip(2)); CloseNote(); }
                else Begin(false, string.Join(" ", p.Skip(1)));
            });
            DevCommands.Register("reports", "/reports [go n|back|folder]", "List bug reports (1 is the newest), go to one, come back, or open the folder.", p =>
            {
                string verb = p.Length > 1 ? p[1].ToLowerInvariant() : "";
                List<BugReport> list = Listed(true);
                if (verb == "back") GoBack();
                else if (verb == "folder") OpenFolder();
                else if (verb == "go")
                {
                    int n = (int)DevCommands.Num(p, 2, 1f);
                    if (n < 1 || n > list.Count) Hud.Note($"There is no report {n}: {list.Count} listed.");
                    else Go(list[n - 1]);
                }
                else if (list.Count == 0) Hud.Note($"No bug reports yet in {Folder}.");
                else for (int i = 0; i < list.Count; i++) Hud.Note($"{i + 1}. {RowText(list[i])}");
            });
            Hud.ChatArrived += OnChat;
        }

        private void OnDestroy()
        {
            Hud.ChatArrived -= OnChat;
            Hook(null);
            if (Instance == this) Instance = null;
        }

        private void OnApplicationQuit()
        {
            if (making != null) Finish();   // quit with the note box open: keep what there is
        }

        static void OnChat(ChatMessage m) => RecentLog.Add("chat " + (string.IsNullOrEmpty(m.From) ? "" : m.From + ": ") + m.Text);

        // ---- The connection ----

        void Hook(NetworkManager nm)
        {
            if (nm == hooked) return;
            if (hooked != null)
            {
                hooked.ClientManager.OnClientConnectionState -= OnConnection;
                hooked.ClientManager.UnregisterBroadcast<BugStateReply>(OnState);
                hooked.ClientManager.UnregisterBroadcast<BugVisitReply>(OnVisit);
            }
            hooked = nm;
            if (nm == null) return;
            nm.ClientManager.OnClientConnectionState += OnConnection;
            nm.ClientManager.RegisterBroadcast<BugStateReply>(OnState);
            nm.ClientManager.RegisterBroadcast<BugVisitReply>(OnVisit);
        }

        void OnConnection(ClientConnectionStateArgs s)
        {
            if (s.ConnectionState == LocalConnectionState.Stopped) visiting = asked = null;   // the server forgets a visit at logout
        }

        // ---- Making one ----

        private void Update()
        {
            fps = Mathf.Lerp(fps, 1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime), 0.05f);
            Hook(InstanceFinder.NetworkManager);
            if (NetworkBootstrap.IsHeadless) return;

            Keyboard kb = Keyboard.current;
            if (kb != null && DevTools.Pressed(kb, DevConfig.Panel.reportKey, Key.F8))
            {
                if (noteOpen) CloseNote();
                // The chat line has the keyboard, or a cutscene takes keys as "skip": no box, just the report.
                else if (making == null) Begin(PlayerCharacter.Local != null && !Hud.Typing && !Hud.IntroPlaying, "");
            }

            if (making != null && !noteComing && !noteOpen && (answered || Time.unscaledTime > askedAt + ServerWait)) Finish();
        }

        void Begin(bool askNote, string text)
        {
            if (making != null) { Hud.Note("Still writing the last report."); return; }
            try
            {
                string id = DateTime.Now.ToString("yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture);
                makingFolder = Path.Combine(Folder, id);
                for (int k = 2; Directory.Exists(makingFolder); k++) makingFolder = Path.Combine(Folder, id + "-" + k);
                Directory.CreateDirectory(makingFolder);
                making = Look(Path.GetFileName(makingFolder));
                making.note = text.Trim();
                File.WriteAllText(Path.Combine(makingFolder, "log-client.txt"), RecentLog.Last(LogSeconds));
                ScreenCapture.CaptureScreenshot(Path.Combine(makingFolder, "screenshot.png"));   // this frame, before the box shows
            }
            catch (Exception e)
            {
                making = null;
                Hud.Note($"Could not write a report in {Folder}: {e.Message}");
                Debug.LogWarning("[WaterRoad] bug report failed: " + e);
                return;
            }
            serverLog = "";
            askedAt = Time.unscaledTime;
            bool online = hooked != null && hooked.IsClientStarted && PlayerCharacter.Local != null;
            answered = !online;
            if (online) hooked.ClientManager.Broadcast(new BugStateRequest { Id = making.id });
            noteComing = askNote;
            if (askNote) StartCoroutine(OpenNote());
        }

        IEnumerator OpenNote()
        {
            keysBackAt = Time.unscaledTime + 1f;   // the keys are the box's from now on
            yield return null;
            yield return null;
            noteComing = false;
            if (making == null) yield break;
            note = "";
            noteOpen = focusNote = true;
        }

        void OnState(BugStateReply m, Channel channel)
        {
            if (making == null || m.Id != making.id) return;
            try
            {
                making.server = BugState.Unpack(m.State);
                making.hasServer = making.server != null;
            }
            catch (Exception e) { Debug.LogWarning("[WaterRoad] bug report: the server's answer was unreadable: " + e.Message); }
            if (making.server == null) making.server = new BugState();
            serverLog = making.server.log;
            making.server.log = "";
            answered = true;
        }

        /// <summary>What this client knows right now.</summary>
        BugReport Look(string id)
        {
            var r = new BugReport
            {
                id = id, time = DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture),
                build = BuildStamp, protocol = PlayerView.Build, fps = Mathf.Round(fps),
                screen = $"{Screen.width}x{Screen.height} {Screen.fullScreenMode}, quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}",
            };
            Camera cam = Camera.main;
            if (cam != null) { r.cameraPosition = cam.transform.position; r.cameraAngles = cam.transform.eulerAngles; }
            PlayerCharacter me = PlayerCharacter.Local;
            if (me == null) return r;
            r.position = me.transform.position;
            Vector3 view = me.GetComponent<PlayerMotor>().View;
            r.viewYaw = view.x; r.viewPitch = view.y; r.viewDistance = view.z;
            r.flying = PlayerMotor.DevFly;
            r.stamina = PlayerMotor.Stamina; r.maxStamina = PlayerMotor.MaxStamina; r.swimming = PlayerMotor.Swimming;
            foreach (Hud.Window w in Enum.GetValues(typeof(Hud.Window))) if (Hud.IsOpen(w)) r.windows.Add(w.ToString());
            foreach (PlayerView.LogEntry e in PlayerView.Current.log)
                if (!e.done && !string.IsNullOrEmpty(e.step)) r.quests.Add($"{e.title}: {e.step}");
            return r;
        }

        void CloseNote()
        {
            if (!noteOpen) return;
            noteOpen = false;
            noteRect = Rect.zero;
            keysBackAt = Time.unscaledTime + 0.2f;
            if (making != null) making.note = note.Trim();
        }

        void ThrowAway()
        {
            string folder = makingFolder;
            CloseNote();
            making = null;
            try { Directory.Delete(folder, true); }
            catch (Exception e) { Debug.LogWarning("[WaterRoad] bug report not deleted: " + e.Message); }
            Hud.Note("Report thrown away.");
        }

        void Finish()
        {
            BugReport r = making;
            making = null;
            noteOpen = false;
            try
            {
                if (serverLog.Length > 0) File.WriteAllText(Path.Combine(makingFolder, "log-server.txt"), serverLog);
                File.WriteAllText(Path.Combine(makingFolder, "report.md"), Words(r));
                string json = Path.Combine(makingFolder, "report.json");
                File.WriteAllText(json + ".tmp", JsonUtility.ToJson(r, true));
                File.Move(json + ".tmp", json);
                Hud.Note($"Bug report saved: {r.id}{(r.note.Length > 0 ? " \"" + r.note + "\"" : "")}{(r.hasServer || PlayerCharacter.Local == null ? "" : " (no answer from the server: screenshot, place and log only)")}");
                Debug.Log($"[WaterRoad] bug report {makingFolder} server {r.hasServer}");
            }
            catch (Exception e)
            {
                Hud.Note($"Could not finish the report in {makingFolder}: {e.Message}");
                Debug.LogWarning("[WaterRoad] bug report failed: " + e);
            }
            nextList = 0f;
        }

        static string Words(BugReport r)
        {
            BugState s = r.server;
            var sb = new System.Text.StringBuilder();
            void Line(string t) => sb.Append(t).Append('\n');
            string At(Vector3 v) => string.Format(CultureInfo.InvariantCulture, "({0:F1}, {1:F1}, {2:F1})", v.x, v.y, v.z);
            Line($"# Bug report {r.id}\n");
            Line(r.note.Length > 0 ? $"> {r.note.Replace("\n", "\n> ")}\n" : "No note.\n");
            Line("![screenshot](screenshot.png)\n");
            Line($"- When: {r.time}, build {r.build}, {r.fps:F0} fps, {r.screen}");
            Line($"- Where: {At(r.position)}{(r.hasServer ? $" in {s.zone}, {HourText(s.hour)} game time" : "")}; camera {At(r.cameraPosition)} facing {r.cameraAngles.y:F0}, down {r.viewPitch:F0}");
            if (r.hasServer)
            {
                Line($"- Who: {s.name}, level {s.level} {s.era} {(s.expertise.Length > 0 ? s.expertise : "no class")}, xp {s.xp}, bound to {(s.bound.Length > 0 ? s.bound : "nothing")}");
                Line($"- Health {s.health}/{s.maxHealth}, energy {s.energy}/{s.maxEnergy}{(s.dead ? ", dead" : "")}{(s.inCombat ? ", in combat" : "")}{(s.sitting ? ", sitting" : "")}{(r.swimming ? ", swimming" : "")}{(r.flying ? ", flying (dev)" : "")}");
                Line("- Target: " + (s.hasTarget ? $"{s.target.name} ({s.target.id}) level {s.target.level}, {s.target.health}/{s.target.maxHealth}, {s.target.distance:F1} m away, {s.target.mind}" : "none"));
                Line("- Wearing: " + Join(s.items.Where(i => i.slot.StartsWith("eq:")).Select(i => $"{i.slot.Substring(3)} {i.item}")));
                Line("- Bag: " + Join(s.items.Where(i => !i.slot.StartsWith("eq:")).Select(i => $"{i.item} x{i.count}")));
                Line("- Effects: " + Join(s.effects.Select(e => $"{e.id} {e.magnitude:0.##}{(e.secondsLeft >= 0 ? $" {e.secondsLeft:F0} s" : "")}")));
            }
            Line("- Quests: " + Join(r.quests));
            Line("- Open windows: " + Join(r.windows));
            if (r.hasServer && s.near.Count > 0)
            {
                Line("\n## Near\n");
                foreach (BugState.Creature n in s.near) Line($"- {n.name} ({n.id}) level {n.level}, {n.health}/{n.maxHealth}, {n.mind}, {n.distance:F1} m at {At(n.position)}");
            }
            Line("\nThe last 30 seconds: log-client.txt and log-server.txt. Go there in game: F10, Bug reports, Go.");
            return sb.ToString();
        }

        static string Join(IEnumerable<string> parts)
        {
            string s = string.Join(", ", parts);
            return s.Length > 0 ? s : "none";
        }

        static string HourText(float h) => $"{Mathf.FloorToInt(h):00}:{Mathf.FloorToInt(h % 1f * 60f):00}";

        static string buildStamp;
        /// <summary>build.txt beside the exe, written by the build (WaterRoadBuilds).</summary>
        static string BuildStamp
        {
            get
            {
                if (buildStamp != null) return buildStamp;
                if (Application.isEditor) return buildStamp = "editor";
                try { buildStamp = File.ReadAllText(Path.Combine(Path.GetDirectoryName(Application.dataPath), "build.txt")).Trim(); }
                catch (IOException) { buildStamp = "unknown"; }
                return buildStamp;
            }
        }

        // ---- The folder ----

        /// <summary>-reports DIR on the command line, else reportsFolder in panel.json, else Documents/Water Road/Reports.</summary>
        public static string Folder
        {
            get
            {
                string[] args = Environment.GetCommandLineArgs();
                int i = Array.IndexOf(args, "-reports");
                if (i >= 0 && i + 1 < args.Length) return Path.GetFullPath(args[i + 1]);
                string set = DevConfig.Panel.reportsFolder;
                if (!string.IsNullOrWhiteSpace(set))
                {
                    string full = Path.GetFullPath(Environment.ExpandEnvironmentVariables(set));
                    if (Directory.Exists(Path.GetDirectoryName(full))) return full;
                }
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Water Road", "Reports");
            }
        }

        static void OpenFolder()
        {
            string f = Folder;
            Directory.CreateDirectory(f);
            Application.OpenURL(new Uri(f).AbsoluteUri);
        }

        readonly Dictionary<string, BugReport> read = new Dictionary<string, BugReport>();   // by folder; reports don't change once written
        List<BugReport> listed = new List<BugReport>();
        readonly Dictionary<string, string> status = new Dictionary<string, string>();       // by report id
        float nextList;

        /// <summary>The newest reports, newest first.</summary>
        List<BugReport> Listed(bool now)
        {
            if (!now && Time.unscaledTime < nextList) return listed;
            nextList = Time.unscaledTime + 4f;
            var list = new List<BugReport>();
            try
            {
                if (Directory.Exists(Folder))
                    foreach (string dir in Directory.GetDirectories(Folder).OrderByDescending(d => d, StringComparer.Ordinal))
                    {
                        if (list.Count >= ListMost) break;
                        if (!read.TryGetValue(dir, out BugReport r))
                        {
                            string json = Path.Combine(dir, "report.json");
                            if (!File.Exists(json)) continue;
                            try { r = JsonUtility.FromJson<BugReport>(File.ReadAllText(json)); }
                            catch (ArgumentException e) { Debug.LogWarning($"[WaterRoad] {json}: {e.Message}"); }
                            if (r != null) r.id = Path.GetFileName(dir);
                            read[dir] = r;
                        }
                        if (r == null) continue;
                        list.Add(r);
                        string st = Path.Combine(dir, "status.txt");
                        status[r.id] = File.Exists(st) ? (File.ReadLines(st).FirstOrDefault() ?? "").Trim() : "";
                    }
            }
            catch (IOException e) { Debug.LogWarning("[WaterRoad] bug reports: " + e.Message); }
            return listed = list;
        }

        string RowText(BugReport r)
        {
            string when = r.id.Length >= 15 ? $"{r.id.Substring(5, 5)} {r.id.Substring(11, 2)}:{r.id.Substring(13, 2)}" : r.id;
            string st = status.TryGetValue(r.id, out string x) && x.Length > 0 ? $" [{x}]" : "";
            return $"{when}{(r.hasServer ? $" L{r.server.level}" : "")}{st} {(r.note.Length > 0 ? r.note.Replace('\n', ' ') : "no note")}";
        }

        // ---- Going there ----

        void Go(BugReport r)
        {
            if (making != null) { Hud.Note("Finish the report you are writing first."); return; }
            if (hooked == null || !hooked.IsClientStarted || PlayerCharacter.Local == null) return;
            if (!r.hasServer) { Hud.Note("That report has no character state in it (the server never answered)."); return; }
            Vector3 was = r.server.position;
            r.server.position = r.position;    // where the player's own screen had them
            byte[] state = r.server.Pack();
            r.server.position = was;
            // The transport drops a client that sends more than 20 KB at once.
            if (state.Length > 18000) { Hud.Note("That report's state is too big to send."); return; }
            asked = r;
            hooked.ClientManager.Broadcast(new BugVisitRequest { State = state });
        }

        void GoBack()
        {
            if (hooked == null || !hooked.IsClientStarted) return;
            if (visiting == null) { Hud.Note("You are not in a bug report."); return; }
            asked = null;
            hooked.ClientManager.Broadcast(new BugVisitRequest { Back = true });
        }

        void OnVisit(BugVisitReply m, Channel channel)
        {
            if (!m.Ok) { Hud.Note(m.Message); asked = null; return; }
            BugReport r = asked;
            asked = null;
            visiting = m.Visiting ? r : null;
            PlayerMotor.DevFly = visiting != null && visiting.flying;
            if (visiting == null) { Hud.Note("Back to your own character, as you left it."); return; }
            Hud.Note($"You are at bug report {visiting.id}. Nothing here is saved; F10 or the banner puts you back.");
            StartCoroutine(SetView(visiting));
        }

        /// <summary>After the teleport has arrived (it points the camera along the body).</summary>
        static IEnumerator SetView(BugReport r)
        {
            yield return new WaitForSecondsRealtime(0.25f);
            PlayerCharacter me = PlayerCharacter.Local;
            if (me != null) me.GetComponent<PlayerMotor>().View = new Vector3(r.viewYaw, r.viewPitch, r.viewDistance);
        }

        // ---- Drawing ----

        /// <summary>The F10 panel's section.</summary>
        public void DrawPanel()
        {
            GUILayout.Label("<b>Bug reports</b>");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button($"Report ({DevConfig.Panel.reportKey})")) Begin(true, "");
            if (GUILayout.Button("Open folder")) OpenFolder();
            GUILayout.EndHorizontal();
            if (visiting != null && GUILayout.Button("Put me back")) GoBack();
            List<BugReport> list = Listed(false);
            if (list.Count == 0) GUILayout.Label("<size=10>None yet.</size>");
            foreach (BugReport r in list)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Go", GUILayout.Width(34))) Go(r);
                GUILayout.Label(Plain(RowText(r)));
                GUILayout.EndHorizontal();
            }
        }

        /// <summary>A note is shown as typed, not as rich text.</summary>
        static string Plain(string s) => s.Replace("<", "<\u200B");

        private void OnGUI()
        {
            if (NetworkBootstrap.IsHeadless) return;
            GUI.depth = noteOpen ? -950 : 0;   // over any open window (Bruce 12-23): lower is in front, and gets the mouse and keys first
            float z = Mathf.Max(1f, Screen.height / 1080f);
            if (visiting != null && !Hud.Hidden) DrawBanner(z);
            else bannerRect = Rect.zero;
            if (noteOpen) DrawNote(z);
        }

        static string Short(string s, int most) => s.Length <= most ? s : s.Substring(0, most - 3) + "...";

        static GUIStyle Sized(GUIStyle s, float z, int size, bool wrap = false) =>
            new GUIStyle(s) { fontSize = Mathf.RoundToInt(size * z), wordWrap = wrap };

        static void Back(Rect r)
        {
            Color old = GUI.color;
            GUI.color = new Color(0.08f, 0.08f, 0.1f, 0.94f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        void DrawBanner(float z)
        {
            // On top of the chat box: the top middle belongs to the compass, the target, toasts and place names.
            Rect chat = Hud.ChatRect;
            float w = Mathf.Min(440f * z, Screen.width - 20f), h = 46f * z;
            bannerRect = new Rect(chat.x, Mathf.Max(0f, chat.y - h - 6f * z), w, h);
            Back(bannerRect);
            GUIStyle text = Sized(GUI.skin.label, z, 14, true);
            text.alignment = TextAnchor.MiddleLeft;
            text.richText = false;
            text.normal.textColor = new Color(0.95f, 0.85f, 0.55f);
            GUI.Label(new Rect(bannerRect.x + 10f * z, bannerRect.y, w - 140f * z, h), Short("In a bug report, nothing is saved: " + RowText(visiting), 84), text);
            if (GUI.Button(new Rect(bannerRect.xMax - 122f * z, bannerRect.y + 8f * z, 116f * z, h - 16f * z), "Put me back", Sized(GUI.skin.button, z, 14))) GoBack();
        }

        void DrawNote(float z)
        {
            Event e = Event.current;
            if (e.type == EventType.KeyDown)
            {
                if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter || e.character == '\n') { e.Use(); CloseNote(); return; }
                if (e.keyCode == KeyCode.Escape) { e.Use(); note = ""; CloseNote(); return; }
            }
            float w = Mathf.Min(560f * z, Screen.width - 20f), h = 172f * z, pad = 14f * z;
            noteRect = new Rect((Screen.width - w) / 2f, Screen.height * 0.3f, w, h);
            Back(noteRect);
            GUI.Label(new Rect(noteRect.x + pad, noteRect.y + 8f * z, w - 2 * pad, 26f * z), "What's wrong here? (optional)", Sized(GUI.skin.label, z, 17));
            GUI.SetNextControlName("bugnote");
            note = GUI.TextArea(new Rect(noteRect.x + pad, noteRect.y + 38f * z, w - 2 * pad, 74f * z), note, 500, Sized(GUI.skin.textArea, z, 15, true));
            if (focusNote) { GUI.FocusControl("bugnote"); focusNote = false; }
            GUIStyle b = Sized(GUI.skin.button, z, 14);
            float y = noteRect.yMax - 44f * z, bw = (w - 2 * pad - 16f * z) / 3f;
            if (GUI.Button(new Rect(noteRect.x + pad, y, bw, 32f * z), "Save (Enter)", b)) CloseNote();
            else if (GUI.Button(new Rect(noteRect.x + pad + bw + 8f * z, y, bw, 32f * z), "Save, no note (Esc)", b)) { note = ""; CloseNote(); }
            else if (GUI.Button(new Rect(noteRect.x + pad + 2 * (bw + 8f * z), y, bw, 32f * z), "Throw away", b)) ThrowAway();
        }
    }
}
