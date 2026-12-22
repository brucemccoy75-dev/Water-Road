using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace WaterRoad
{
    /// <summary>
    /// Client-side testing commands. Type them in chat like server commands: a line whose first
    /// word is registered here runs on this client; anything else goes to the server as before.
    /// Add one with Register(name, usage, help, run) from anywhere (DevTools.RegisterAll has the
    /// built-in set). /dev lists both sides.
    /// </summary>
    public static class DevCommands
    {
        public sealed class Entry
        {
            public string Name, Usage, Help;
            public Action<string[]> Run;
        }

        static readonly Dictionary<string, Entry> all = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);

        public static IEnumerable<Entry> All => all.Values.OrderBy(e => e.Name);

        public static void Register(string name, string usage, string help, Action<string[]> run) =>
            all[name] = new Entry { Name = name, Usage = usage, Help = help, Run = run };

        /// <summary>Runs a "/cmd args" line here if it is ours. False: send it to the server.</summary>
        public static bool TryRun(string line)
        {
            line = (line ?? "").Trim();
            if (!line.StartsWith("/")) return false;
            string[] p = line.Substring(1).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (p.Length == 0 || !all.TryGetValue(p[0], out Entry e)) return false;
            try { e.Run(p); }
            catch (Exception ex) { Hud.Note($"/{p[0]} failed: {ex.Message}"); Debug.LogException(ex); }
            return true;
        }

        /// <summary>Runs a line from a button or a bot: ours here, the rest to the server.</summary>
        public static void Send(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return;
            foreach (string part in line.Split(';'))
            {
                string one = part.Trim();
                if (one.Length == 0) continue;
                if (!TryRun(one)) PlayerActions.Local?.CmdChat(one);
            }
        }

        public static float Num(string[] p, int i, float fallback) =>
            i < p.Length && float.TryParse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : fallback;
    }

    /// <summary>
    /// The editable side of the testing tools: StreamingAssets/DevTools/*.json, re-read whenever a
    /// file changes (check every 2 s), so a running game picks up an edit. In a build the files are
    /// in WaterRoad_Data/StreamingAssets/DevTools; in the editor, Assets/StreamingAssets/DevTools.
    /// </summary>
    public static class DevConfig
    {
        public static string Folder => Path.Combine(Application.streamingAssetsPath, "DevTools");

        public static PanelFile Panel { get; private set; } = new PanelFile();
        public static BotsFile Bots { get; private set; } = new BotsFile();
        public static event Action Reloaded;

        static DateTime panelStamp, botsStamp;
        static float nextCheck;

        public static void Tick()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 2f;
            bool changed = false;
            changed |= Load("panel.json", ref panelStamp, json => Panel = JsonUtility.FromJson<PanelFile>(json));
            changed |= Load("bots.json", ref botsStamp, json => Bots = JsonUtility.FromJson<BotsFile>(json));
            if (changed) Reloaded?.Invoke();
        }

        public static void ForceReload() { panelStamp = botsStamp = default; nextCheck = 0; Tick(); }

        static bool Load(string file, ref DateTime stamp, Action<string> parse)
        {
            string path = Path.Combine(Folder, file);
            try
            {
                if (!File.Exists(path)) return false;
                DateTime t = File.GetLastWriteTimeUtc(path);
                if (t == stamp) return false;
                stamp = t;
                parse(File.ReadAllText(path));
                Debug.Log($"[WaterRoad] dev: loaded {file}");
                return true;
            }
            catch (Exception e)
            {
                Hud.Note($"{file} has a mistake in it: {e.Message}");
                Debug.LogWarning($"[WaterRoad] dev: {file}: {e.Message}");
                return false;
            }
        }

        // ---- File shapes (JsonUtility: plain fields, arrays rather than dictionaries) ----

        [Serializable] public sealed class PanelFile
        {
            public string key = "F10";
            public string reportKey = "F8";
            /// <summary>Where bug reports go (%NAME% is an environment variable). Used if its parent folder exists; else Documents/Water Road/Reports.</summary>
            public string reportsFolder = "";
            public PanelButton[] buttons = new PanelButton[0];
            public PanelKey[] hotkeys = new PanelKey[0];
        }

        /// <summary>A button: what it says, and the command line(s) it sends, ;-separated.
        /// row groups buttons onto one line; "toggle" names a client flag to show on/off.</summary>
        [Serializable] public sealed class PanelButton { public string label; public string cmd; public string row; public string toggle; }
        [Serializable] public sealed class PanelKey { public string key; public string cmd; }

        [Serializable] public sealed class BotsFile
        {
            public string[] names = { "Ada", "Brann", "Cole", "Dara", "Eli", "Fay", "Gus", "Hana" };
            public string password = "riverbot";
            public string[] addOrder = { "tank", "striker", "archer", "support" };
            public bool headless = true;
            public FollowTuning follow = new FollowTuning();
            public CombatTuning combat = new CombatTuning();
            public RestTuning rest = new RestTuning();
            public float leaderGoneQuitSeconds = 90f;
            public BotRole[] roles = new BotRole[0];

            public BotRole Role(string name) =>
                roles.FirstOrDefault(r => string.Equals(r.name, name, StringComparison.OrdinalIgnoreCase)) ?? roles.FirstOrDefault();
        }

        [Serializable] public sealed class FollowTuning
        {
            public float distance = 3.5f;        // how close to keep to the leader
            public float[] slotAngles = { 125f, 235f, 95f, 265f };   // where each bot stands, degrees clockwise from the leader's facing
            public float walkWithin = 7f;        // walk (not run) when this close to the slot
            public float teleportBeyond = 80f;   // /tpto the leader past this (dev server)
            public float stuckSeconds = 5f;      // no progress this long: jump, then teleport
        }

        [Serializable] public sealed class CombatTuning
        {
            public float assistRange = 35f;      // fight the leader's target within this of the leader
            public float defendRange = 25f;      // and anything attacking the group within this
            public float abilityGap = 1.3f;      // seconds between abilities
            public float chaseLimit = 45f;       // give up a chase this far from the leader
        }

        [Serializable] public sealed class RestTuning
        {
            public float healthBelow = 0.55f;
            public float energyBelow = 0.3f;
            public float standAt = 0.95f;
        }

        /// <summary>A kind of bot. setup runs once in the world (BotScript commands; {level} is the
        /// leader's level). rules: "ability if condition and condition", first that passes fires.</summary>
        [Serializable] public sealed class BotRole
        {
            public string name;
            public string era = "modern";
            public string expertise = "building";
            public float range = 2.2f;           // where it stands from its target
            public string targeting = "assist";  // assist | peel (take enemies off the others) | weakest
            public string setup = "";
            public string[] rules = new string[0];
        }
    }
}
