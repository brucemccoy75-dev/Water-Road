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

        // The panel's place and size, dragged by its title bar and sized by its corner grip
        // (Bruce 12-17), kept in PlayerPrefs. Unset (x < 0): the old spot on the right edge.
        const string PrefKey = "wr.devpanel.";
        Rect place = new Rect(-1, 90, 330, 600);
        bool placeLoaded;
        bool dragging, sizing;
        Vector2 grabOffset;

        // The time-of-day slider: the hour the slider shows while it is held, and when /time was last sent.
        float? heldHour;
        float lastTimeSent = -1f;
        string lastHourSent;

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
            else go.AddComponent<BugReports>();
            if (Playthrough.Requested) go.AddComponent<Playthrough>();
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
            DevCommands.Register("devpanel", "/devpanel [reset]", "Open or close the dev panel (also F10). reset: back to the right edge.", p =>
            {
                if (p.Length > 1 && p[1] == "reset") { ResetPlace(); panelOpen = true; Hud.Note("Dev panel moved back to the right edge."); }
                else panelOpen = !panelOpen;
            });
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
            DevCommands.Register("fx", "/fx [ability] [times] [gap]", "FX Lab: play an ability's effect (charge, release, impact) at your target, or a spot ahead. No server.", p =>
            {
                string id = p.Length > 1 ? p[1].ToLowerInvariant() : "spark";
                if (!WaterRoad.World.SpellFx.Has(id)) { Hud.Note($"No effect for {id}. Effects: {string.Join(", ", WaterRoad.World.SpellFx.WithEffects)}."); return; }
                WaterRoad.World.SpellFx.Lab(id, (int)DevCommands.Num(p, 2, 1f), DevCommands.Num(p, 3, 1.8f));
            });
            DevCommands.Register("fxspeed", "/fxspeed [x]", "Effects run x times as fast (0.1 is slow motion; only the effects). No number: 1.", p =>
            {
                WaterRoad.World.SpellFx.Speed = Mathf.Clamp(DevCommands.Num(p, 1, 1f), 0.02f, 4f);
                Hud.Note($"Effects at x{WaterRoad.World.SpellFx.Speed:0.##}.");
            });
            DevCommands.Register("fxstats", "/fxstats [seconds]", "Most live effect particles and lights over a few seconds (the budget is 300 a cast).", p =>
            {
                if (WaterRoad.World.SpellFx.Instance != null) WaterRoad.World.SpellFx.Instance.StartCoroutine(WaterRoad.World.SpellFx.Instance.Stats(DevCommands.Num(p, 1, 3f)));
            });
            DevCommands.Register("wake", "/wake", "Play the stone download on your target, or on you. No server.", p =>
            {
                PlayerCharacter me = PlayerCharacter.Local;
                if (me == null) return;
                var cb = me.GetComponent<Combat.Combatant>();
                Transform who = cb != null && cb.Target.Value != null ? cb.Target.Value.transform : me.transform;
                WaterRoad.World.StoneWakeFx.Play(who, false);
            });
            DevCommands.Register("sweep", "/sweep [seed]", "Play the rare cyan corpse sweeps on your target (it stays hidden after). No server.", p =>
            {
                PlayerCharacter me = PlayerCharacter.Local;
                var cb = me != null ? me.GetComponent<Combat.Combatant>() : null;
                if (cb == null || cb.Target.Value == null) { Hud.Note("Target something first."); return; }
                WaterRoad.World.CorpseSweepFx.Play(cb.Target.Value.transform, p.Length > 1 ? (int)DevCommands.Num(p, 1, 1f) : UnityEngine.Random.Range(1, int.MaxValue));
            });
            DevCommands.Register("zap", "/zap", "The cyan slip, now, in what every Reborn near you holds. No server.", p =>
            {
                int n = 0;
                foreach (var v in UnityEngine.Object.FindObjectsByType<NpcVisual>(FindObjectsSortMode.None))
                    if (v.Zap != null) { v.Zap.Zap(); n++; }
                Hud.Note($"{n} armed Reborn, {WaterRoad.World.GearZapFx.Played} zaps so far.");
                Debug.Log($"[WaterRoad] zap: {n} armed, {WaterRoad.World.GearZapFx.Played} played");
            });
            DevCommands.Register("fxq", "/fxq low|medium|high", "Effects quality (also Options > Graphics).", p =>
            {
                string q = p.Length > 1 ? p[1].ToLowerInvariant() : "high";
                WaterRoad.World.SpellFx.Quality = q.StartsWith("l") ? 0 : q.StartsWith("m") ? 1 : 2;
                Hud.Note($"Effects quality {WaterRoad.World.SpellFx.QualityNames[WaterRoad.World.SpellFx.Quality]}.");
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

        internal static bool Pressed(Keyboard kb, string name, Key fallback)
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
            Rect r = PanelRect();
            Hud.DevPanelRect = r;
            GUI.color = new Color(1, 1, 1, 0.96f);
            GUI.Box(r, GUIContent.none);
            GUI.Box(r, GUIContent.none);
            GUI.color = Color.white;
            DragAndSize(r);
            GUILayout.BeginArea(new Rect(r.x + 8, r.y + 6, r.width - 16, r.height - 12));
            GUILayout.BeginHorizontal();
            GUILayout.Label($"<b>Dev tools</b>  ({DevConfig.Panel.key})  <size=10>drag here to move</size>");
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

            DrawTimeOfDay();
            if (BugReports.Instance != null) BugReports.Instance.DrawPanel();

            GUILayout.Space(6);
            launcher.DrawStatus();
            GUILayout.Label("<size=10>Buttons and keys: StreamingAssets/DevTools/panel.json. Bots: bots.json. Both reload while the game runs. /dev lists every command.</size>");
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            // The corner grip.
            GUI.Label(new Rect(r.xMax - 16, r.yMax - 16, 14, 14), "<size=11>//</size>");
        }

        // ---- Moving and sizing the panel ----

        const float MinW = 260f, MinH = 200f, HeaderH = 26f, Grip = 18f;

        Rect PanelRect()
        {
            if (!placeLoaded)
            {
                placeLoaded = true;
                place = new Rect(PlayerPrefs.GetFloat(PrefKey + "x", -1f), PlayerPrefs.GetFloat(PrefKey + "y", 90f),
                                 PlayerPrefs.GetFloat(PrefKey + "w", 330f), PlayerPrefs.GetFloat(PrefKey + "h", 600f));
            }
            Rect r = place;
            if (r.x < 0) r.x = Screen.width - r.width - 12;        // never moved: the right edge, as before
            // Keep it on the screen whatever the resolution.
            r.width = Mathf.Clamp(r.width, MinW, Mathf.Max(MinW, Screen.width - 8));
            r.height = Mathf.Clamp(r.height, MinH, Mathf.Max(MinH, Screen.height - 8));
            r.x = Mathf.Clamp(r.x, 0, Mathf.Max(0, Screen.width - r.width));
            r.y = Mathf.Clamp(r.y, 0, Mathf.Max(0, Screen.height - r.height));
            return r;
        }

        void DragAndSize(Rect r)
        {
            Event e = Event.current;
            Rect header = new Rect(r.x, r.y, r.width - 34, HeaderH);   // leaves the x button alone
            Rect grip = new Rect(r.xMax - Grip, r.yMax - Grip, Grip, Grip);
            // A drag whose button-up went to someone else (another OnGUI used it, or it happened outside the
            // window) must not stay live, or the next drag anywhere would fling the panel.
            if ((dragging || sizing) && e.type == EventType.Repaint && Mouse.current != null && !Mouse.current.leftButton.isPressed)
                EndDrag();
            switch (e.type)
            {
                case EventType.MouseDown when e.button == 0:
                    dragging = sizing = false;
                    if (grip.Contains(e.mousePosition)) { sizing = true; grabOffset = new Vector2(r.xMax, r.yMax) - e.mousePosition; e.Use(); }
                    else if (header.Contains(e.mousePosition)) { dragging = true; grabOffset = e.mousePosition - r.position; e.Use(); }
                    break;
                case EventType.MouseDrag when dragging || sizing:
                    if (dragging) { place.x = e.mousePosition.x - grabOffset.x; place.y = e.mousePosition.y - grabOffset.y; place.width = r.width; place.height = r.height; }
                    else
                    {
                        place.x = r.x; place.y = r.y;
                        place.width = Mathf.Max(MinW, e.mousePosition.x + grabOffset.x - r.x);
                        place.height = Mathf.Max(MinH, e.mousePosition.y + grabOffset.y - r.y);
                    }
                    e.Use();
                    break;
            }
            if (e.rawType == EventType.MouseUp && (dragging || sizing))
            {
                EndDrag();
                if (e.type == EventType.MouseUp) e.Use();
            }
        }

        void EndDrag()
        {
            dragging = sizing = false;
            place = PanelRect();
            SavePlace();
        }

        void SavePlace()
        {
            PlayerPrefs.SetFloat(PrefKey + "x", place.x);
            PlayerPrefs.SetFloat(PrefKey + "y", place.y);
            PlayerPrefs.SetFloat(PrefKey + "w", place.width);
            PlayerPrefs.SetFloat(PrefKey + "h", place.height);
            PlayerPrefs.Save();
        }

        /// <summary>Put the panel back on the right edge (/devpanel reset).</summary>
        void ResetPlace()
        {
            place = new Rect(-1, 90, 330, Mathf.Min(Screen.height - 160, 600));
            placeLoaded = true;
            foreach (string k in new[] { "x", "y", "w", "h" }) PlayerPrefs.DeleteKey(PrefKey + k);
            PlayerPrefs.Save();
        }

        // ---- Time of day ----

        void DrawTimeOfDay()
        {
            GUILayout.Label("<b>Time of day</b>");
            // Kept inside the slider's range: at 23:59.9 a value past the end made the knob vanish.
            float shown = Mathf.Repeat(heldHour ?? World.DayNight.Hour, 24f);
            GUILayout.BeginHorizontal();
            GUILayout.Label(HourText(shown) + (World.DayNight.IsNight ? "  night" : "  day"), GUILayout.Width(84));
            float moved = GUILayout.HorizontalSlider(shown, 0f, 24f);
            GUILayout.EndHorizontal();
            if (!Mathf.Approximately(moved, shown)) heldHour = Mathf.Min(moved, 23.99f);

            // While the knob is held the sky follows a few times a second; letting go sends the last value.
            bool held = GUIUtility.hotControl != 0 && Mouse.current != null && Mouse.current.leftButton.isPressed;
            if (heldHour.HasValue)
            {
                string want = HourText(heldHour.Value);
                if (want != lastHourSent && (!held || Time.unscaledTime - lastTimeSent > 0.25f))
                {
                    DevCommands.Send("/time " + want + " quiet");
                    lastHourSent = want;
                    lastTimeSent = Time.unscaledTime;
                }
                // Let go: keep showing the chosen hour until the server's clock arrives (no snap back).
                if (!held && Event.current.type == EventType.Repaint)
                {
                    float gap = Mathf.Abs(Mathf.DeltaAngle(World.DayNight.Hour * 15f, heldHour.Value * 15f)) / 15f;
                    if (gap < 0.1f || Time.unscaledTime - lastTimeSent > 2f) { heldHour = null; lastHourSent = null; }
                }
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Dawn 6")) DevCommands.Send("/time 6:00");
            if (GUILayout.Button("Noon")) DevCommands.Send("/time 12:00");
            if (GUILayout.Button("Dusk 20")) DevCommands.Send("/time 20:00");
            if (GUILayout.Button("Midnight")) DevCommands.Send("/time 0:00");
            GUILayout.EndHorizontal();

            // Distance haze (Bruce 12-20): only on this machine, kept between runs.
            float haze = World.Atmosphere.HazeScale;
            GUILayout.BeginHorizontal();
            GUILayout.Label("Haze x" + haze.ToString("0.00"), GUILayout.Width(84));
            float hz = GUILayout.HorizontalSlider(haze, 0.2f, 3f);
            if (GUILayout.Button("1", GUILayout.Width(24))) hz = 1f;
            GUILayout.EndHorizontal();
            if (!Mathf.Approximately(hz, haze)) World.Atmosphere.HazeScale = hz;
        }

        static string HourText(float h)
        {
            h = ((h % 24f) + 24f) % 24f;
            int m = Mathf.FloorToInt(h * 60f) % (24 * 60);   // floor: 23:59.9 reads 23:59, not 00:00
            return $"{m / 60:00}:{m % 60:00}";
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
