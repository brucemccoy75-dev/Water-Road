using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using FishNet;
using FishNet.Transporting.Tugboat;
using UnityEngine;
using WaterRoad.Net;
using Debug = UnityEngine.Debug;

namespace WaterRoad
{
    /// <summary>
    /// /bots add [n] [role]: starts companion bots. Each one is the game client run again without
    /// graphics (-batchmode -nographics), logged in as its own character, joining this server; it
    /// runs Companion, follows you and fights with you. You invite them automatically; orders go
    /// by group chat (/bots follow ...). They are killed when this client quits.
    /// </summary>
    public sealed class BotLauncher
    {
        sealed class Bot
        {
            public string Name, Role;
            public Process Proc;
            public bool Joined;
            public float NextInvite, Started;
        }

        readonly List<Bot> bots = new List<Bot>();
        float nextTick;

        public void Register()
        {
            DevCommands.Register("bots", "/bots add [n] [role] | list | dismiss | <order>",
                "Companion bots. Orders: follow, stay, attack, passive, aggressive, come, rest, status, setup, dismiss.", Bots);
            DevCommands.Register("bot", "/bot <name> <order>", "An order to one bot (same orders as /bots).", p =>
            {
                if (p.Length < 3) { Hud.Note("Usage: /bot <name> <order>"); return; }
                Order(p[1], string.Join(" ", p.Skip(2)));
            });
            Hud.ChatArrived += OnChat;
        }

        void Bots(string[] p)
        {
            string verb = p.Length > 1 ? p[1].ToLowerInvariant() : "list";
            switch (verb)
            {
                case "add":
                {
                    int n = p.Length > 2 && int.TryParse(p[2], out int k) ? Mathf.Clamp(k, 1, 4) : 1;
                    string role = p.Length > 3 ? p[3] : p.Length > 2 && !int.TryParse(p[2], out _) ? p[2] : null;
                    for (int i = 0; i < n; i++) Add(role);
                    return;
                }
                case "list":
                    if (bots.Count == 0) { Hud.Note("No bots. /bots add 3 makes a group: tank, striker, archer."); return; }
                    foreach (Bot b in bots) Hud.Note($"{b.Name} ({b.Role}) {(b.Joined ? "in your group" : "joining")} {Health(b.Name)}");
                    return;
                case "dismiss":
                case "bye":
                    Order("bots", "dismiss");
                    foreach (Bot b in bots) b.Started = -1f;   // killed in a few seconds if still there
                    killAt = Time.unscaledTime + 5f;
                    return;
                default:
                    Order("bots", string.Join(" ", p.Skip(1)));
                    return;
            }
        }

        float killAt = -1f;

        static void Order(string who, string order) => PlayerActions.Local?.CmdChat($"/p {who} {order}");

        void Add(string role)
        {
            PlayerCharacter me = PlayerCharacter.Local;
            if (me == null) { Hud.Note("Get into the world first."); return; }
            var cfg = DevConfig.Bots;
            if (bots.Count >= 4) { Hud.Note("Four bots at most (a group is five)."); return; }
            role = role ?? cfg.addOrder[bots.Count % Math.Max(1, cfg.addOrder.Length)];
            DevConfig.BotRole r = cfg.Role(role);
            if (r == null) { Hud.Note("bots.json has no roles."); return; }

            var taken = new HashSet<string>(UnityEngine.Object.FindObjectsByType<PlayerCharacter>().Select(pc => pc.CharacterName.Value), StringComparer.OrdinalIgnoreCase);
            string name = cfg.names.FirstOrDefault(x => !taken.Contains(x) && bots.All(b => b.Name != x));
            if (name == null) { Hud.Note("Out of bot names (bots.json names)."); return; }

            string exe = ClientExe();
            if (!File.Exists(exe)) { Hud.Note("No client build at " + exe + ". Build the client first."); return; }
            string logs = LogFolder();
            Directory.CreateDirectory(logs);

            var tug = InstanceFinder.TransportManager?.Transport as Tugboat;
            string address = tug != null ? tug.GetClientAddress() : "127.0.0.1";
            ushort port = NetworkBootstrap.Port;
            string window = cfg.headless ? "-batchmode -nographics" : "-screen-fullscreen 0 -screen-width 480 -screen-height 270";
            string args = $"{window} -connect {address} -port {port} -login bot{name.ToLowerInvariant()}:{cfg.password} " +
                          $"-character {name}:{r.era}:{r.expertise} -companion {me.CharacterName.Value} -role {r.name} " +
                          $"-logFile \"{Path.Combine(logs, "bot-" + name.ToLowerInvariant() + ".log")}\"";
            try
            {
                var psi = new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(exe) };
                Process proc = Process.Start(psi);
                bots.Add(new Bot { Name = name, Role = r.name, Proc = proc, Started = Time.unscaledTime, NextInvite = Time.unscaledTime + 3f });
                Hud.Note($"{name} the {r.name} is on the way (takes about 10 s).");
                Debug.Log($"[WaterRoad] dev: launched bot {name} ({r.name}) pid {proc.Id}: {args}");
            }
            catch (Exception e) { Hud.Note("Could not start a bot: " + e.Message); }
        }

        public void Tick()
        {
            if (Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + 0.5f;
            if (killAt > 0 && Time.unscaledTime > killAt) { killAt = -1f; KillAll(); return; }
            for (int i = bots.Count - 1; i >= 0; i--)
            {
                Bot b = bots[i];
                if (b.Proc == null || b.Proc.HasExited)
                {
                    Hud.Note($"{b.Name} has left.");
                    bots.RemoveAt(i);
                    continue;
                }
                if (b.Joined || PlayerActions.Local == null || Time.unscaledTime < b.NextInvite) continue;
                if (FindPlayer(b.Name) == null) continue;
                b.NextInvite = Time.unscaledTime + 8f;
                PlayerActions.Local.CmdChat("/invite " + b.Name);
            }
        }

        void OnChat(ChatMessage m)
        {
            if (m.Kind != ChatKind.System || m.Text == null) return;
            foreach (Bot b in bots)
                if (m.Text.StartsWith(b.Name + " joins the group")) b.Joined = true;
        }

        public void KillAll()
        {
            foreach (Bot b in bots)
            {
                try { if (b.Proc != null && !b.Proc.HasExited) b.Proc.Kill(); } catch { }
            }
            bots.Clear();
        }

        public void DrawStatus()
        {
            GUILayout.Label("<b>Bots</b>" + (bots.Count == 0 ? "  (none - Add bot above or /bots add 3)" : ""));
            foreach (Bot b in bots.ToList())
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{b.Name}, {b.Role}: {(b.Joined ? Health(b.Name) : "joining...")}");
                if (GUILayout.Button("x", GUILayout.Width(24))) Order(b.Name, "dismiss");
                GUILayout.EndHorizontal();
            }
        }

        static PlayerCharacter FindPlayer(string name) =>
            UnityEngine.Object.FindObjectsByType<PlayerCharacter>().FirstOrDefault(pc => string.Equals(pc.CharacterName.Value, name, StringComparison.OrdinalIgnoreCase));

        static string Health(string name)
        {
            PlayerCharacter pc = FindPlayer(name);
            if (pc == null || pc.Vitals == null) return "out of sight";
            if (pc.Vitals.Dead.Value) return "dead";
            return $"L{pc.Level.Value} hp {Mathf.RoundToInt(pc.Vitals.HealthFraction * 100)}% en {pc.Vitals.Energy.Value}";
        }

        static string ClientExe()
        {
#if UNITY_EDITOR
            return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "Client", "WaterRoad.exe"));
#else
            return Process.GetCurrentProcess().MainModule.FileName;
#endif
        }

        static string LogFolder()
        {
#if UNITY_EDITOR
            return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "Logs"));
#else
            string beside = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(ClientExe()), "..", "Logs"));
            return Directory.Exists(beside) ? beside : Path.Combine(Application.persistentDataPath, "BotLogs");
#endif
        }
    }
}
