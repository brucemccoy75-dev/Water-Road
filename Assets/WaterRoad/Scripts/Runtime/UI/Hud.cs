using System.Collections.Generic;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;
using UnityEngine.InputSystem;
using WaterRoad.Combat;
using WaterRoad.Data;
using WaterRoad.Net;
using WaterRoad.World;

namespace WaterRoad
{
    /// <summary>
    /// The in-game HUD (IMGUI until the art pass): health, energy and XP bars, effects with
    /// timers, toasts, the interact prompt, chat, and the dark fade on death with the clue flash.
    /// Keys: E interact, X sit, Enter chat.
    /// </summary>
    public sealed partial class Hud : MonoBehaviour
    {
        [SerializeField] private NetworkManager networkManager;
        [SerializeField] private Texture2D mapTexture;   // top-down picture of the valley, from the world builder

        /// <summary>True while the chat line (or any text field) has the keyboard.</summary>
        public static bool Typing { get => typing || BugReports.NoteOpen; private set => typing = value; }
        static bool typing;
        /// <summary>True while the mouse is over one of our windows (so right-drag does not turn the camera).</summary>
        public static bool PointerOverWindow { get; private set; }

        static readonly Color DangerRed = new Color32(0xB5, 0x43, 0x2F, 255);
        static readonly Color FogWhite = new Color32(0xDD, 0xE3, 0xDC, 255);
        static readonly Color Ink = new Color32(0x2B, 0x2D, 0x33, 255);
        static readonly Color Gold = new Color32(0xE2, 0xB6, 0x5A, 255);

        GameData data;
        readonly List<(ChatKind kind, string text)> chat = new List<(ChatKind, string)>();
        string chatLine = "";
        bool chatOpen, focusChat;
        string toast; float toastUntil;

        // Death: fade to dark (white until 12-16), hold (with the flash text if one played), fade back.
        float fade;              // 0..1 white
        /// <summary>How far the death fade covers the screen, 0..1 (StoneWakeFx waits for it to lift).</summary>
        public static float ScreenFade { get; private set; }
        float fadeHoldUntil;
        string flashTitle, flashText;
        bool flashShowing;

        readonly List<Rect> windowRects = new List<Rect>();
        static Texture2D white;

        private void Awake()
        {
            if (networkManager == null) networkManager = GetComponent<NetworkManager>();
            data = GameData.Get();
            networkManager.ClientManager.OnClientConnectionState += OnClientState;
            PlayerActions.Toast += ShowToast;
            PlayerActions.Died += OnDied;
            PlayerActions.Flash += OnDied;
            AwakeWindows();
            if (mapTexture != null) MapTexture = mapTexture;
            LoadLayout();
            BuildModern();
        }

        private void OnDestroy()
        {
            UnhookFloats();
            PlayerActions.Toast -= ShowToast;
            PlayerActions.Died -= OnDied;
            PlayerActions.Flash -= OnDied;
            if (ring != null) Destroy(ring.transform.parent.gameObject);
            if (networkManager == null) return;
            networkManager.ClientManager.OnClientConnectionState -= OnClientState;
            networkManager.ClientManager.UnregisterBroadcast<ChatMessage>(OnChat);
            DestroyWindows();
        }

        void OnClientState(ClientConnectionStateArgs s)
        {
            if (s.ConnectionState == LocalConnectionState.Started) networkManager.ClientManager.RegisterBroadcast<ChatMessage>(OnChat);
            else if (s.ConnectionState == LocalConnectionState.Stopped)
            {
                networkManager.ClientManager.UnregisterBroadcast<ChatMessage>(OnChat);
                chat.Clear();
                fade = 0; flashShowing = false;
            }
        }

        /// <summary>Every chat line this client receives (the companion bots listen here).</summary>
        public static event System.Action<ChatMessage> ChatArrived;

        /// <summary>A local note in the chat box (client-side tools).</summary>
        public static void Note(string text)
        {
            if (instance == null) { Debug.Log("[WaterRoad] " + text); return; }
            instance.chat.Add((ChatKind.System, text));
            if (instance.chat.Count > 60) instance.chat.RemoveAt(0);
        }

        void OnChat(ChatMessage m, Channel channel)
        {
            ChatArrived?.Invoke(m);
            string line = string.IsNullOrEmpty(m.From) ? m.Text : $"{m.From}: {m.Text}";
            chat.Add((m.Kind, line));
            if (chat.Count > 60) chat.RemoveAt(0);
            OnChatLine(m);
        }

        public void ShowToast(string text)
        {
            toast = text;
            toastUntil = Time.unscaledTime + 4.5f;
        }

        void OnDied(string title, string text)
        {
            fadeHoldUntil = Time.unscaledTime + 2.2f;
            flashTitle = title;
            flashText = text;
            flashShowing = !string.IsNullOrEmpty(text);
        }

        private void Update()
        {
            PlayerCharacter me = PlayerCharacter.Local;
            Keyboard kb = Keyboard.current;

            // Fade: towards white while held, back when released.
            bool hold = Time.unscaledTime < fadeHoldUntil || flashShowing;
            fade = Mathf.MoveTowards(fade, hold ? 1f : 0f, Time.unscaledDeltaTime / (hold ? 0.7f : 1.2f));
            ScreenFade = fade;

            if (me == null || kb == null) { Typing = false; UpdateModern(); return; }
            IntroUpdate(me, kb);
            UpdateModern();
            if (IntroPlaying) return;

            if (flashShowing && fade >= 1f && !BugReports.NoteOpen && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
                flashShowing = false;

            if (!Typing)
            {
                if (kb.enterKey.wasPressedThisFrame && !flashShowing && !Modern) { chatOpen = true; focusChat = true; }
                else if (kb.eKey.wasPressedThisFrame) TryInteract();
                else if (kb.xKey.wasPressedThisFrame && me.Vitals != null) PlayerActions.Local?.CmdSit(!me.Vitals.Sitting.Value);
                UpdateKeys(kb);
            }
            UpdateWindows();
        }

        public static void TryInteract()
        {
            PlayerCharacter me = PlayerCharacter.Local;
            if (me == null || PlayerActions.Local == null) return;
            IInteractable i = Interactables.Nearest(me.transform.position);
            if (i != null) PlayerActions.Local.CmdInteract(i.InteractId);
        }

        // ---- Drawing ----

        /// <summary>Bot "hud off": nothing of the HUD is drawn (windows, bars, plates, floats, ring, map,
        /// chat, the dev panel), for clean screenshots. "hud on" brings it back.</summary>
        public static bool Hidden;
        readonly List<MeshRenderer> hiddenPlates = new List<MeshRenderer>();
        float nextHideScan;

        // While hidden, the world-space nameplates (TextMesh "Nameplate", which the modern HUD only swaps
        // for its own plates while it is showing) are switched off too; the old HUD gets them back after.
        private void LateUpdate()
        {
            if (Hidden)
            {
                if (Time.unscaledTime < nextHideScan) return;
                nextHideScan = Time.unscaledTime + 0.2f;
                foreach (TextMesh tm in FindObjectsByType<TextMesh>(FindObjectsSortMode.None))
                {
                    if (tm.gameObject.name != "Nameplate") continue;
                    var r = tm.GetComponent<MeshRenderer>();
                    if (r != null && r.enabled) { r.enabled = false; hiddenPlates.Add(r); }
                }
            }
            else if (hiddenPlates.Count > 0)
            {
                if (!Modern) foreach (MeshRenderer r in hiddenPlates) if (r != null) r.enabled = true;
                hiddenPlates.Clear();
            }
        }

        private void OnGUI()
        {
            if (NetworkBootstrap.IsHeadless || Hidden) return;
            if (white == null) { white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply(); }
            if (Modern) GUI.skin = Skin();
            GUI.skin.label.wordWrap = true;
            windowRects.Clear();

            PlayerCharacter me = PlayerCharacter.Local;
            if (me != null)
            {
                if (!Modern)
                {
                    DrawVitals(me);
                    DrawPrompt(me);
                    DrawChat();
                }
                // The windows are drawn at the player's size (and follow the screen's height).
                // The windows are laid out in points and drawn in pixels (Hud.Scale.cs), so text is sharp.
                Z = Modern ? GuiScale : 1f;
                DrawGame(me);
                Z = 1f;
                if (!Modern) DrawToast();
            }
            DrawFade();

            Vector2 mouse = Event.current.mousePosition;
            if (Event.current.type == EventType.Repaint)
            {
                bool over = DevPanelRect.Contains(mouse) || BugReports.Covers(mouse) || PointerOverHud || moving != null || sizing != null;
                Vector2 scaled = mouse / (Modern ? GuiScale : 1f);
                foreach (Rect r in windowRects) if (r.Contains(scaled)) over = true;
                PointerOverWindow = over;
            }
        }

        /// <summary>The F10 dev panel's rectangle (zero when closed), so clicks on it do not turn the camera.</summary>
        public static Rect DevPanelRect;

        /// <summary>Remember a window's rectangle so mouse look ignores drags over it.</summary>
        void Covers(Rect r) => windowRects.Add(r);

        /// <summary>A painted icon, scaled to fit the rectangle.</summary>
        static void Pic(Rect r, Texture tex, float alpha)
        {
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(S(r), tex, ScaleMode.ScaleToFit);
            GUI.color = old;
        }

        static void Fill(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(S(r), white);
            GUI.color = old;
        }

        static void Bar(Rect r, float frac, Color c, string label)
        {
            Fill(r, new Color(0.1f, 0.1f, 0.12f, 0.75f));
            Fill(new Rect(r.x + 1, r.y + 1, (r.width - 2) * Mathf.Clamp01(frac), r.height - 2), c);
            var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 13, fontStyle = FontStyle.Bold };
            style.normal.textColor = new Color(0.08f, 0.08f, 0.1f, 0.9f);
            // Through UI.Label (scaled), like the fills above: a raw GUI.Label put the text away from its bar at any HUD size but 100%.
            UI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), label, style);
            style.normal.textColor = FogWhite;
            UI.Label(r, label, style);
        }

        void DrawVitals(PlayerCharacter me)
        {
            Vitals v = me.Vitals;
            ExpertiseDef ex = data != null ? data.Expertise(me.Expertise.Value) : null;
            Rect box = new Rect(12, 12, 290, 96);
            Covers(box);
            GUI.Box(box, GUIContent.none);
            GUI.Label(new Rect(20, 16, 280, 20), $"<b>{me.CharacterName.Value}</b>   level {me.Level.Value}  {EraName(me.Era.Value)} {(ex != null ? ex.displayName : "")}");
            Bar(new Rect(20, 38, 274, 18), v.HealthFraction, DangerRed, $"Health {v.Health.Value} / {v.MaxHealth.Value}");
            float ef = v.MaxEnergy.Value > 0 ? (float)v.Energy.Value / v.MaxEnergy.Value : 0;
            Bar(new Rect(20, 58, 274, 18), ef, ex != null ? ex.energyColor : Gold, $"{(ex != null ? ex.energyName : "Energy")} {v.Energy.Value} / {v.MaxEnergy.Value}");
            int need = Rules.XpToNext(me.Level.Value);
            float xf = me.Level.Value >= Rules.MaxLevel ? 1f : (float)me.Xp.Value / need;
            Bar(new Rect(20, 80, 274, 12), xf, new Color32(0x8F, 0xA0, 0x7A, 255),
                me.Level.Value >= Rules.MaxLevel ? "max level" : $"XP {me.Xp.Value} / {need}");
            string state = v.Dead.Value ? "dead" : v.Sitting.Value ? "sitting" : v.InCombat.Value ? "in combat" : "";
            if (Monolith.InSafeZone(me.transform.position)) state = (state.Length > 0 ? state + ", " : "") + "safe zone";
            if (state.Length > 0) GUI.Label(new Rect(20, 110, 280, 20), $"<i>{state}</i>");
        }

        void DrawEffects(PlayerCharacter me)
        {
            StatusEffects fx = me.Effects;
            if (fx == null) return;
            float x = 20;
            foreach (EffectState e in fx.All())
            {
                if (e.Id == EffectIds.Readying) continue;
                float left = fx.Remaining(e);
                string time = left < 0 ? "" : left >= 60 ? $"{Mathf.CeilToInt(left / 60f)}m" : $"{Mathf.CeilToInt(left)}s";
                string mag = e.Id == EffectIds.Rebirth ? $" -{e.Magnitude:P0}" : "";
                Rect r = new Rect(x, 134, 112, 38);
                Fill(r, EffectIds.IsHarmful(e.Id) ? new Color(0.45f, 0.18f, 0.14f, 0.8f) : new Color(0.18f, 0.3f, 0.22f, 0.8f));
                GUI.Label(new Rect(r.x + 4, r.y + 2, r.width - 8, r.height), $"{EffectIds.Name(e.Id)}{mag}\n{time}");
                x += 116;
            }
        }

        void DrawPrompt(PlayerCharacter me)
        {
            if (me.Vitals.Dead.Value || IsOpen(Window.Dialog)) return;
            IInteractable i = Interactables.Nearest(me.transform.position);
            if (i == null) return;
            string prompt = i.Prompt;
            if (string.IsNullOrEmpty(prompt)) return;
            var style = new GUIStyle(GUI.skin.box) { fontSize = 14, alignment = TextAnchor.MiddleCenter };
            GUI.Box(new Rect(Screen.width / 2f - 220, Screen.height * 0.62f, 440, 30), prompt, style);
        }

        void DrawToast()
        {
            if (toast == null || Time.unscaledTime > toastUntil) return;
            var style = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            float a = Mathf.Clamp01(toastUntil - Time.unscaledTime);
            style.normal.textColor = new Color(FogWhite.r, FogWhite.g, FogWhite.b, a);
            Rect r = new Rect(Screen.width / 2f - 360, 90, 720, 60);
            Fill(r, new Color(0.1f, 0.1f, 0.12f, 0.55f * a));
            GUI.Label(r, toast, style);
        }

        static Color ChatColor(ChatKind k) => k switch
        {
            ChatKind.Say => FogWhite,
            ChatKind.Combat => new Color(0.95f, 0.72f, 0.62f),
            ChatKind.Loot => new Color(0.75f, 0.9f, 0.6f),
            ChatKind.Xp => Gold,
            ChatKind.Slip => new Color32(0x5F, 0xE3, 0xE0, 255),
            ChatKind.Story => new Color(0.85f, 0.8f, 1f),
            _ => new Color(0.8f, 0.85f, 0.9f),
        };

        void DrawChat()
        {
            float w = 460, h = 170;
            Rect box = new Rect(12, Screen.height - h - 44, w, h);
            Fill(box, new Color(0.08f, 0.08f, 0.1f, 0.45f));
            var style = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true, richText = false };
            float y = box.yMax - 4;
            for (int i = chat.Count - 1; i >= 0 && y > box.y + 4; i--)
            {
                var content = new GUIContent(chat[i].text);
                float lh = style.CalcHeight(content, w - 12);
                y -= lh;
                if (y < box.y) break;
                style.normal.textColor = ChatColor(chat[i].kind);
                GUI.Label(new Rect(box.x + 6, y, w - 12, lh), content, style);
            }

            Rect line = new Rect(12, Screen.height - 40, w, 24);
            if (chatOpen)
            {
                Covers(line);
                GUI.SetNextControlName("chat");
                chatLine = GUI.TextField(line, chatLine, 240);
                if (focusChat) { GUI.FocusControl("chat"); focusChat = false; }
                Event e = Event.current;
                if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter))
                {
                    if (chatLine.Trim().Length > 0 && !DevCommands.TryRun(chatLine)) PlayerActions.Local?.CmdChat(chatLine);
                    chatLine = "";
                    chatOpen = false;
                    GUI.FocusControl(null);
                    e.Use();
                }
                else if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
                {
                    chatOpen = false; chatLine = ""; GUI.FocusControl(null); e.Use();
                }
                Typing = GUI.GetNameOfFocusedControl() == "chat" || focusChat;
            }
            else
            {
                Typing = TypingInWindow;
                var hint = new GUIStyle(GUI.skin.label) { fontSize = 13 };
                hint.normal.textColor = new Color(0.8f, 0.82f, 0.78f, 0.8f);
                GUI.Label(line, HelpLine, hint);
            }
        }

        static readonly Color DeathDark = new Color(0.035f, 0.035f, 0.045f), DeathInk = new Color(0.93f, 0.9f, 0.82f);

        /// <summary>How black the screen is while you go from one floor of the Reborn house to another, 0..1 (DungeonMood).</summary>
        public static float Blackout;

        void DrawFade()
        {
            if (Blackout > 0.001f) Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, Blackout));
            if (fade <= 0.001f) return;
            // Bruce 12-16: dark, not white, so the mouse shows on the flash screen.
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(DeathDark.r, DeathDark.g, DeathDark.b, fade));
            if (!flashShowing || fade < 0.95f) return;
            var title = new GUIStyle(GUI.skin.label) { fontSize = 26, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Italic };
            title.normal.textColor = DeathInk;
            var body = new GUIStyle(GUI.skin.label) { fontSize = 19, alignment = TextAnchor.UpperCenter, wordWrap = true };
            body.normal.textColor = DeathInk;
            float w = Mathf.Min(760, Screen.width - 80);
            float textH = body.CalcHeight(new GUIContent(flashText), w);
            float top = Mathf.Max(16f, (Screen.height - (56 + textH + 90)) / 2f);
            GUI.Label(new Rect((Screen.width - w) / 2, top, w, 40), flashTitle, title);
            GUI.Label(new Rect((Screen.width - w) / 2, top + 56, w, textH + 4), flashText, body);
            float below = Mathf.Min(top + 56 + textH + 24, Screen.height - 70);
            var hint = new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.MiddleCenter };
            hint.normal.textColor = new Color(DeathInk.r, DeathInk.g, DeathInk.b, 0.6f);
            GUI.Label(new Rect(0, below, Screen.width, 24), "Press Enter to wake", hint);
            if (GUI.Button(new Rect(Screen.width / 2f - 60, below + 28, 120, 28), "Wake")) flashShowing = false;
        }

        string EraName(string id) => data != null && data.Era(id) != null ? data.Era(id).displayName : id;
    }
}
