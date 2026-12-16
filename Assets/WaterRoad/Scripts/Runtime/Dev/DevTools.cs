using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using WaterRoad.Combat;

namespace WaterRoad
{
    /// <summary>
    /// The testing tools on the client: the F10 panel (buttons from DevTools/panel.json), hotkeys,
    /// the client-side commands (/fly, /speed, /bots ...), and the bot launcher. Made at start-up
    /// by itself, so no scene needs it. A companion bot (-companion on the command line) gets the
    /// Companion brain instead of the panel.
    /// </summary>
    public sealed class DevTools : MonoBehaviour
    {
        public static DevTools Instance { get; private set; }

        bool panelOpen;
        Vector2 scroll;
        readonly HashSet<string> toggles = new HashSet<string>();   // client-remembered on/off (god)
        BotLauncher launcher;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance != null) return;
#if UNITY_SERVER
            return;
#else
            var go = new GameObject("DevTools");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<DevTools>();
            if (Companion.Requested) go.AddComponent<Companion>();
#endif
        }

        private void Awake()
        {
            launcher = new BotLauncher();
            DevConfig.ForceReload();
            RegisterAll();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            launcher?.KillAll();
        }

        private void OnApplicationQuit() => launcher?.KillAll();

        // ---- Commands ----

        void RegisterAll()
        {
            DevCommands.Register("fly", "/fly [on|off]", "Fly through anything. Space up, Ctrl down, Shift faster.", p =>
            {
                PlayerMotor.DevFly = p.Length > 1 ? p[1] == "on" : !PlayerMotor.DevFly;
                Hud.Note(PlayerMotor.DevFly ? "Flying. Space rises, Ctrl sinks, Shift is faster. /fly again to land." : "Landed (no fall damage this once).");
            });
            DevCommands.Register("speed", "/speed [x]", "Move x times faster (1 is normal). No number: 1 <-> 3.", p =>
            {
                PlayerMotor.DevSpeed = Mathf.Clamp(p.Length > 1 ? DevCommands.Num(p, 1, 1f) : (PlayerMotor.DevSpeed > 1f ? 1f : 3f), 0.25f, 20f);
                Hud.Note($"Speed x{PlayerMotor.DevSpeed:0.##}.");
            });
            DevCommands.Register("dev", "/dev", "Open the dev panel and list every test command.", p =>
            {
                panelOpen = true;
                foreach (var e in DevCommands.All) Hud.Note($"{e.Usage} - {e.Help}");
                PlayerActions.Local?.CmdChat("/devhelp");
            });
            DevCommands.Register("devpanel", "/devpanel", "Open or close the dev panel (also F10).", p => panelOpen = !panelOpen);
            DevCommands.Register("devreload", "/devreload", "Re-read DevTools/panel.json and bots.json now.", p =>
            {
                DevConfig.ForceReload();
                Hud.Note($"Reloaded: {DevConfig.Panel.buttons.Length} buttons, {DevConfig.Bots.roles.Length} bot roles.");
            });
            DevCommands.Register("god", "/god", "No damage taken (toggle; asks the server).", p =>
            {
                if (!toggles.Remove("god")) toggles.Add("god");
                PlayerActions.Local?.CmdChat("/god");
            });
            launcher.Register();
        }

        // ---- Per frame ----

        private void Update()
        {
            DevConfig.Tick();
            launcher.Tick();
            if (Companion.Active) return;
            Keyboard kb = Keyboard.current;
            if (kb == null || Hud.Typing || PlayerCharacter.Local == null) return;
            if (Pressed(kb, DevConfig.Panel.key, Key.F10)) panelOpen = !panelOpen;
            foreach (var hk in DevConfig.Panel.hotkeys)
                if (Pressed(kb, hk.key, Key.None)) DevCommands.Send(hk.cmd);
        }

        static bool Pressed(Keyboard kb, string name, Key fallback)
        {
            Key k = Enum.TryParse(name, true, out Key parsed) ? parsed : fallback;
            return k != Key.None && kb[k].wasPressedThisFrame;
        }

        // ---- The panel ----

        private void OnGUI()
        {
            if (NetworkBootstrap.IsHeadless || Companion.Active || Hud.Hidden) return;
            if (!panelOpen || PlayerCharacter.Local == null) { Hud.DevPanelRect = Rect.zero; return; }
            var buttons = DevConfig.Panel.buttons;
            Rect r = new Rect(Screen.width - 342, 90, 330, Mathf.Min(Screen.height - 160, 600));
            Hud.DevPanelRect = r;
            GUI.color = new Color(1, 1, 1, 0.96f);
            GUI.Box(r, GUIContent.none);
            GUI.Box(r, GUIContent.none);
            GUI.color = Color.white;
            GUILayout.BeginArea(new Rect(r.x + 8, r.y + 6, r.width - 16, r.height - 12));
            GUILayout.BeginHorizontal();
            GUILayout.Label($"<b>Dev tools</b>  ({DevConfig.Panel.key})");
            if (GUILayout.Button("x", GUILayout.Width(24))) panelOpen = false;
            GUILayout.EndHorizontal();
            scroll = GUILayout.BeginScrollView(scroll);

            string row = null;
            bool inRow = false;
            foreach (var b in buttons)
            {
                if (b.row != row || string.IsNullOrEmpty(b.row))
                {
                    if (inRow) GUILayout.EndHorizontal();
                    // "Fight" then "Fight2": a second line under the same heading.
                    string title = (b.row ?? "").TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
                    if (title.Length > 0 && title != (row ?? "").TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9')) GUILayout.Label("<b>" + title + "</b>");
                    row = b.row;
                    GUILayout.BeginHorizontal();
                    inRow = true;
                }
                if (GUILayout.Button(Label(b))) DevCommands.Send(b.cmd);
                if (string.IsNullOrEmpty(b.row)) { GUILayout.EndHorizontal(); inRow = false; row = null; }
            }
            if (inRow) GUILayout.EndHorizontal();

            GUILayout.Space(6);
            launcher.DrawStatus();
            GUILayout.Label("<size=10>Buttons and keys: StreamingAssets/DevTools/panel.json. Bots: bots.json. Both reload while the game runs. /dev lists every command.</size>");
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        string Label(DevConfig.PanelButton b)
        {
            switch (b.toggle)
            {
                case "fly": return b.label + (PlayerMotor.DevFly ? " (on)" : "");
                case "speed": return b.label + (PlayerMotor.DevSpeed != 1f ? $" (x{PlayerMotor.DevSpeed:0.#})" : "");
                case null: case "": return b.label;
                default: return b.label + (toggles.Contains(b.toggle) ? " (on)" : "");
            }
        }
    }
}
