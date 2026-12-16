using System;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;
using UnityEngine.InputSystem;
using WaterRoad.Data;
using WaterRoad.Net;

namespace WaterRoad
{
    /// <summary>
    /// Client screens (12-13 redesign):
    /// 1. Login: name and password (prefilled with the test account) and one Enter button. It connects to
    ///    the server if needed (this PC by default) and logs in; a new name makes the account.
    /// 2. Characters: your people as cards; Play, or New character.
    /// 3. New character: a name and a point on the era timeline (older = stronger, newer = smarter), with a
    ///    coloured line per stat saying what it feeds, and how you look (body type, hair, hair colour, skin,
    ///    beard) with a live preview of the body. No class here: that is chosen at the first stone.
    /// Then an Esc menu while playing. Plain IMGUI, drawn on a 1280x720 canvas scaled to the window.
    /// Unattended tests: -login user:pass (creates the account if needed) and -character Name:era[:class]
    /// (creates it if missing, then plays it; without a class the stone asks); -look m3214 (HumanLook) for
    /// the new character, and -createshot file.png to stop on the creation screen, screenshot it, then go on.
    /// </summary>
    public sealed class ClientFlow : MonoBehaviour
    {
        // The test account the login screen starts with (Bruce, 12-13). Clear these before a public release.
        const string TestName = "ggg", TestPassword = "gggg";

        [SerializeField] private NetworkManager networkManager;

        enum Screen { Login, Characters, Create, Playing }
        Screen screen = Screen.Login;

        string username = TestName, password = TestPassword, message = "";
        CharacterSummary[] characters = Array.Empty<CharacterSummary>();
        int selected;
        string newName = "", playAfterCreate;
        int eraIndex;
        HumanLook newLook;
        bool menuOpen, waiting, connecting, loginWhenConnected, editServer;
        GameData data;

        // Test automation
        string autoUser, autoPass, autoChar, autoEra, autoExp, autoLook, createShot;
        int autoStep;

        const float W = 1280f, H = 720f;

        private void Awake()
        {
            if (networkManager == null) networkManager = GetComponent<NetworkManager>();
            data = GameData.Get();
            networkManager.ClientManager.OnClientConnectionState += OnClientState;
            NetworkBootstrap.PanelHidden = true;
            ReadTestArgs();
            eraIndex = FirstPlayableEra();
        }

        private void OnDestroy()
        {
            if (networkManager == null) return;
            networkManager.ClientManager.OnClientConnectionState -= OnClientState;
            networkManager.ClientManager.UnregisterBroadcast<AccountState>(OnAccountState);
        }

        void ReadTestArgs()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "-login")
                {
                    string[] p = args[i + 1].Split(':');
                    if (p.Length == 2) { autoUser = p[0]; autoPass = p[1]; }
                }
                else if (args[i] == "-look") autoLook = args[i + 1];
                else if (args[i] == "-createshot") createShot = args[i + 1];
                else if (args[i] == "-character")
                {
                    string[] p = args[i + 1].Split(':');
                    if (p.Length >= 2) { autoChar = p[0]; autoEra = p[1]; autoExp = p.Length > 2 ? p[2] : ""; }
                }
            }
        }

        bool Connected => networkManager.ClientManager.Started;

        void OnClientState(ClientConnectionStateArgs s)
        {
            if (s.ConnectionState == LocalConnectionState.Started)
            {
                networkManager.ClientManager.RegisterBroadcast<AccountState>(OnAccountState);
                connecting = false;
                screen = Screen.Login;
                message = "";
                if (autoUser != null) { username = autoUser; password = autoPass; SendLogin(false); autoStep = 1; }
                else if (loginWhenConnected) { loginWhenConnected = false; SendLogin(true); }
            }
            else if (s.ConnectionState == LocalConnectionState.Stopped)
            {
                networkManager.ClientManager.UnregisterBroadcast<AccountState>(OnAccountState);
                if (connecting) message = $"Can't reach the server at {Address}. Is it running?";
                connecting = false;
                loginWhenConnected = false;
                waiting = false;
                screen = Screen.Login;
                menuOpen = false;
            }
        }

        void OnAccountState(AccountState s, Channel channel)
        {
            waiting = false;
            message = s.Message ?? "";
            if (s.Characters != null) characters = s.Characters;
            if (s.Ok && screen == Screen.Login) { screen = Screen.Characters; selected = 0; }
            if (s.Ok && screen == Screen.Create)
            {
                // Made: play the new one straight away.
                int i = Array.FindIndex(characters, c => string.Equals(c.Name, playAfterCreate, StringComparison.OrdinalIgnoreCase));
                screen = Screen.Characters;
                if (i >= 0) { selected = i; Play(characters[i].Id); }
            }

            // Unattended test path: log in (or create the account), make the character, play it.
            if (autoUser == null) return;
            if (autoStep == 1 && !s.Ok) { SendLogin(true); autoStep = 2; return; }
            if (screen == Screen.Characters && autoChar != null)
            {
                int i = Array.FindIndex(characters, c => string.Equals(c.Name, autoChar, StringComparison.OrdinalIgnoreCase));
                if (i >= 0) { Play(characters[i].Id); autoUser = null; }
                else if (autoStep < 3)
                {
                    autoStep = 3;
                    if (createShot != null) StartCoroutine(CreateShotThenMake());
                    else networkManager.ClientManager.Broadcast(new CreateCharacterRequest { Name = autoChar, Era = autoEra, Expertise = autoExp, Look = autoLook });
                }
            }
        }

        /// <summary>Test path: show the creation screen filled in as the bot's character, screenshot it, make it.</summary>
        System.Collections.IEnumerator CreateShotThenMake()
        {
            OpenCreate();
            newName = autoChar;
            if (HumanLook.TryParse(autoLook, out HumanLook l)) newLook = l;
            if (data != null && data.eras != null)
                for (int i = 0; i < data.eras.Length; i++) if (data.eras[i] != null && data.eras[i].id == autoEra) eraIndex = i;
            yield return new WaitForSeconds(3f);
            ScreenCapture.CaptureScreenshot(createShot);
            Debug.Log($"[WaterRoad] bot: creation screen shot {createShot} look {newLook.Encode()}");
            yield return new WaitForSeconds(1f);
            screen = Screen.Characters;
            networkManager.ClientManager.Broadcast(new CreateCharacterRequest { Name = autoChar, Era = autoEra, Expertise = autoExp, Look = newLook.Encode() });
        }

        string Address => NetworkBootstrap.Instance != null ? NetworkBootstrap.Instance.Address : "127.0.0.1";

        /// <summary>Enter: connect first if needed, then log in (making the account if the name is new).</summary>
        void Enter()
        {
            message = "";
            if (username.Trim().Length == 0 || password.Length == 0) { message = "Name and password, please."; return; }
            if (Connected) { SendLogin(true); return; }
            if (NetworkBootstrap.Instance == null) { message = "No network here."; return; }
            connecting = true;
            loginWhenConnected = true;
            waiting = true;
            NetworkBootstrap.Instance.JoinAddress();
        }

        void SendLogin(bool createIfNew)
        {
            waiting = true;
            message = "";
            networkManager.ClientManager.Broadcast(new LoginRequest { Username = username.Trim(), Password = password, CreateAccount = createIfNew });
        }

        void Play(long id)
        {
            waiting = true;
            networkManager.ClientManager.Broadcast(new PlayRequest { CharacterId = id });
            screen = Screen.Playing;
            message = "";
        }

        void LogOut()
        {
            if (Connected) networkManager.ClientManager.StopConnection();
            screen = Screen.Login;
        }

        private void Update()
        {
            if (screen != Screen.Playing) return;
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && !Hud.Typing && !Hud.CloseTopWindow()) menuOpen = !menuOpen;
            if (PlayerCharacter.Local != null) waiting = false;
        }

        // ---- Screens ----

        GUIStyle title, big, body, small, label, card, cardOn, field, button, buttonOn, gold, stopName, stopYear;

        void Styles()
        {
            if (title != null) return;
            title = new GUIStyle(GUI.skin.label) { fontSize = 44, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, richText = true };
            title.normal.textColor = new Color(0.96f, 0.92f, 0.85f);
            big = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, richText = true };
            big.normal.textColor = title.normal.textColor;
            body = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true, richText = true };
            body.normal.textColor = new Color(0.93f, 0.89f, 0.82f);
            small = new GUIStyle(body) { fontSize = 13 };
            small.normal.textColor = new Color(0.66f, 0.6f, 0.5f);
            label = new GUIStyle(small) { fontSize = 14, fontStyle = FontStyle.Bold };
            gold = new GUIStyle(body) { fontSize = 19, fontStyle = FontStyle.Bold };
            gold.normal.textColor = new Color(1f, 0.78f, 0.35f);
            card = new GUIStyle(GUI.skin.box) { fontSize = 15, alignment = TextAnchor.UpperLeft, richText = true, wordWrap = true, padding = new RectOffset(14, 14, 12, 12) };
            card.normal.textColor = body.normal.textColor;
            cardOn = new GUIStyle(card);
            cardOn.normal.background = Solid(new Color(0.36f, 0.27f, 0.13f, 0.95f));
            cardOn.normal.textColor = Color.white;
            field = new GUIStyle(GUI.skin.textField) { fontSize = 18, padding = new RectOffset(10, 10, 8, 8) };
            button = new GUIStyle(GUI.skin.button) { fontSize = 18, fontStyle = FontStyle.Bold, richText = true };
            buttonOn = new GUIStyle(button);
            buttonOn.normal.background = buttonOn.hover.background = Solid(new Color(0.5f, 0.37f, 0.16f, 1f));
            buttonOn.normal.textColor = buttonOn.hover.textColor = Color.white;
            stopName = new GUIStyle(body) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperCenter, wordWrap = false };
            stopYear = new GUIStyle(small) { alignment = TextAnchor.UpperCenter, wordWrap = false };
        }

        static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        static void Fill(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private void OnGUI()
        {
            if (NetworkBootstrap.IsHeadless) return;
            if (screen == Screen.Playing) { if (!Hud.Hidden) PlayingScreen(); return; }
            Styles();
            float scale = Mathf.Min(UnityEngine.Screen.width / W, UnityEngine.Screen.height / H);
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3((UnityEngine.Screen.width - W * scale) / 2f, (UnityEngine.Screen.height - H * scale) / 2f, 0), Quaternion.identity, Vector3.one * scale);
            Fill(new Rect(-2000, -2000, W + 4000, H + 4000), new Color(0.08f, 0.065f, 0.05f, 0.55f));
            switch (screen)
            {
                case Screen.Login: LoginScreen(); break;
                case Screen.Characters: CharacterScreen(); break;
                case Screen.Create: CreateScreen(); break;
            }
            GUI.matrix = old;
        }

        void Panel(Rect r)
        {
            Fill(r, new Color(0.09f, 0.07f, 0.055f, 0.86f));
            Fill(new Rect(r.x, r.y, r.width, 1), new Color(1f, 0.88f, 0.7f, 0.25f));
        }

        void LoginScreen()
        {
            Rect p = new Rect((W - 420) / 2, 150, 420, editServer ? 506 : 456);
            Panel(p);
            GUI.Label(new Rect(p.x, p.y + 20, p.width, 56), "WATER ROAD", title);
            string state = Connected ? "connected" : connecting ? "connecting..." : "not connected";
            string where = Address == "127.0.0.1" || Address == "localhost" ? "this PC" : Address;
            GUI.Label(new Rect(p.x, p.y + 80, p.width, 22), $"<color=#{(Connected ? "7fe07a" : "a8987f")}>●</color> Server: {where} · {state}", new GUIStyle(small) { alignment = TextAnchor.MiddleCenter });

            float x = p.x + 30, w = p.width - 60, y = p.y + 118;
            GUI.Label(new Rect(x, y, w, 20), "Name", label);
            GUI.SetNextControlName("name");
            username = GUI.TextField(new Rect(x, y + 22, w, 40), username, 20, field);
            y += 74;
            GUI.Label(new Rect(x, y, w, 20), "Password", label);
            password = GUI.PasswordField(new Rect(x, y + 22, w, 40), password, '*', 64, field);
            y += 76;

            bool enter = Event.current.type == EventType.KeyDown && (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter);
            GUI.enabled = !waiting;
            if (GUI.Button(new Rect(x, y, w, 46), waiting ? "..." : "Enter", button) || (enter && !waiting)) Enter();
            GUI.enabled = true;
            y += 54;
            GUI.Label(new Rect(x, y, w, 40), message.Length > 0 ? $"<color=#ffb38a>{message}</color>" : "A new name gets an account made on the spot.", new GUIStyle(small) { alignment = TextAnchor.UpperCenter });
            y += 40;

            if (GUI.Button(new Rect(x, y, w / 2 - 4, 28), editServer ? "Done" : "Change server", GUI.skin.button)) editServer = !editServer;
            if (GUI.Button(new Rect(x + w / 2 + 4, y, w / 2 - 4, 28), Connected ? "Disconnect" : "Host here", GUI.skin.button))
            {
                if (Connected) networkManager.ClientManager.StopConnection();
                else { connecting = true; NetworkBootstrap.Instance?.HostHere(); }
            }
            if (editServer && NetworkBootstrap.Instance != null)
            {
                y += 36;
                GUI.Label(new Rect(x, y + 6, 70, 20), "Address", label);
                NetworkBootstrap.Instance.Address = GUI.TextField(new Rect(x + 72, y, w - 72, 30), NetworkBootstrap.Instance.Address, 60, field);
            }
            y += 36;
            // Always reachable, so a player stuck on an offline server can leave.
            if (GUI.Button(new Rect(x, y, w, 28), "Quit game", GUI.skin.button)) QuitGame();
        }

        static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void CharacterScreen()
        {
            Panel(new Rect(56, 36, W - 112, H - 64));   // a backdrop, so the small text reads over a bright sky
            GUI.Label(new Rect(80, 50, 600, 40), "Your people", big);
            GUI.Label(new Rect(80, 86, 600, 22), $"Signed in as {username}", small);
            if (GUI.Button(new Rect(W - 200, 54, 120, 34), "Log out", button)) LogOut();

            float cw = 260, ch = 120, gap = 16, x0 = 80, y0 = 130;
            int perRow = 3;
            // The selected person, standing to the right of the cards.
            if (characters.Length > 0)
            {
                CharacterSummary sel = characters[Mathf.Clamp(selected, 0, characters.Length - 1)];
                Rect view = new Rect(x0 + perRow * (cw + gap) + 20, y0, 280, 400);
                Fill(view, new Color(0.12f, 0.1f, 0.08f, 1f));
                HumanPreview prev = HumanPreview.Get();
                Texture tex = prev != null ? prev.Set(HumanLook.From(sel.Look, sel.Name), sel.Name) : null;
                if (tex != null) GUI.DrawTexture(view, tex, ScaleMode.ScaleAndCrop);
                GUI.Label(new Rect(view.x, view.yMax + 6, view.width, 24), sel.Name, new GUIStyle(body) { alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold });
            }
            for (int i = 0; i <= characters.Length; i++)
            {
                Rect r = new Rect(x0 + (i % perRow) * (cw + gap), y0 + (i / perRow) * (ch + gap), cw, ch);
                if (i == characters.Length)
                {
                    if (characters.Length < 6 && GUI.Button(r, "<size=22><b>+ New character</b></size>", button)) OpenCreate();
                    break;
                }
                CharacterSummary c = characters[i];
                ExpertiseDef cls = data != null ? data.Expertise(c.Expertise) : null;
                string clsText = cls != null ? $"<color=#{(c.Expertise == Classes.Warrior ? "ff9a4a" : "5fd8ff")}>{cls.displayName}</color>" : "<color=#a8987f>No class yet: touch the stone</color>";
                string text = $"<size=24><b>{c.Name}</b></size>\nLevel {c.Level} · {EraName(c.Era)}\n{clsText}";
                if (GUI.Button(r, text, i == selected ? cardOn : card))
                {
                    if (i == selected && Event.current.clickCount > 1) Play(c.Id);
                    selected = i;
                }
            }
            if (characters.Length == 0) GUI.Label(new Rect(x0, y0 + ch + 30, 600, 24), "No one yet. Make your first person.", body);

            if (message.Length > 0) GUI.Label(new Rect(80, H - 110, 700, 24), message, body);
            GUI.enabled = !waiting && characters.Length > 0;
            string playLabel = characters.Length > 0 ? $"Play {characters[Mathf.Clamp(selected, 0, characters.Length - 1)].Name}" : "Play";
            if (GUI.Button(new Rect(W - 300, H - 110, 220, 50), playLabel, button)) Play(characters[Mathf.Clamp(selected, 0, characters.Length - 1)].Id);
            GUI.enabled = true;
        }

        void OpenCreate()
        {
            screen = Screen.Create;
            message = "";
            newName = "";
            eraIndex = FirstPlayableEra();
            // A fresh random look each time the screen opens; the player changes what they like.
            newLook = HumanLook.Default(Guid.NewGuid().ToString());
        }

        int FirstPlayableEra()
        {
            if (data == null || data.eras == null) return 0;
            for (int i = 0; i < data.eras.Length; i++) if (data.eras[i] != null && data.eras[i].playable) return i;
            return 0;
        }

        void CreateScreen()
        {
            if (data == null || data.eras == null || data.eras.Length == 0) { GUI.Label(new Rect(80, 80, 600, 30), "No game data.", body); return; }
            eraIndex = Mathf.Clamp(eraIndex, 0, data.eras.Length - 1);
            EraDef era = data.eras[eraIndex];

            // ---- Left: the timeline, the era, the name ----
            Rect left = new Rect(40, 40, 560, 640);
            Panel(left);
            float x = left.x + 26, w = left.width - 52;
            GUI.Label(new Rect(x, left.y + 20, w, 36), "When did you live?", big);
            GUI.Label(new Rect(x, left.y + 56, w, 20), "Pick a point on the line. You can't change it later.", small);

            float lineY = left.y + 118, lx = x + 30, lw = w - 60;
            int n = data.eras.Length;
            for (int k = 0; k < 40; k++)   // the rail: red (strong) through sand to cyan (smart)
            {
                float t = k / 39f;
                Color c = t < 0.5f ? Color.Lerp(new Color(1f, 0.48f, 0.36f), new Color(0.91f, 0.83f, 0.54f), t * 2f) : Color.Lerp(new Color(0.91f, 0.83f, 0.54f), new Color(0.37f, 0.95f, 1f), (t - 0.5f) * 2f);
                Fill(new Rect(lx + lw * k / 40f, lineY - 3, lw / 40f + 1, 6), c);
            }
            for (int i = 0; i < n; i++)
            {
                EraDef e = data.eras[i];
                float cx = lx + (n == 1 ? lw / 2 : lw * i / (n - 1));
                bool on = i == eraIndex;
                float d = on ? 26 : 20;
                Fill(new Rect(cx - d / 2 - 2, lineY - d / 2 - 2, d + 4, d + 4), e.playable ? (on ? Color.white : new Color(0.8f, 0.74f, 0.64f)) : new Color(0.4f, 0.36f, 0.3f));
                Fill(new Rect(cx - d / 2, lineY - d / 2, d, d), on ? new Color(1f, 0.78f, 0.35f) : new Color(0.16f, 0.13f, 0.1f));
                Color oldc = GUI.color;
                if (!e.playable) GUI.color = new Color(1, 1, 1, 0.45f);
                stopName.normal.textColor = on ? new Color(1f, 0.78f, 0.35f) : body.normal.textColor;
                GUI.Label(new Rect(cx - 48, lineY + 20, 96, 22), e.displayName, stopName);
                GUI.Label(new Rect(cx - 48, lineY + 40, 96, 20), e.playable ? e.year : "not yet woken", stopYear);
                GUI.color = oldc;
                if (e.playable && GUI.Button(new Rect(cx - 42, lineY - 20, 84, 82), GUIContent.none, GUIStyle.none)) eraIndex = i;
            }
            GUI.Label(new Rect(x, lineY + 66, 120, 20), "<color=#ff7a5c><b>Stronger</b></color>", small);
            GUI.Label(new Rect(x + w - 120, lineY + 66, 120, 20), "<color=#5ff2ff><b>Smarter</b></color>", new GUIStyle(small) { alignment = TextAnchor.UpperRight });

            float y = lineY + 104;
            GUI.Label(new Rect(x, y, w, 26), $"{era.displayName} · {era.traitName}", gold);
            GUI.Label(new Rect(x, y + 28, w, 66), $"{era.traitText} {era.blurb}", body);

            y += 116;
            GUI.Label(new Rect(x, y, w, 20), "Name", label);
            newName = GUI.TextField(new Rect(x, y + 22, w, 40), newName, 16, field);
            y += 76;
            if (message.Length > 0) GUI.Label(new Rect(x, y, w, 24), $"<color=#ffb38a>{message}</color>", body);
            y = left.yMax - 74;
            GUI.enabled = !waiting && era.playable;
            if (GUI.Button(new Rect(x, y, 200, 48), "Wake up", button))
            {
                waiting = true;
                message = "";
                playAfterCreate = newName.Trim();
                networkManager.ClientManager.Broadcast(new CreateCharacterRequest { Name = newName, Era = era.id, Expertise = "", Look = newLook.Encode() });
            }
            GUI.enabled = true;
            if (GUI.Button(new Rect(x + 214, y, 120, 48), "Back", button)) { screen = Screen.Characters; message = ""; }

            // ---- Middle: how you look, with the body turning in front of you ----
            LookPanel(new Rect(616, 40, 300, 640));

            // ---- Right: what the body brings ----
            Rect right = new Rect(932, 40, 308, 640);
            Panel(right);
            float rx = right.x + 22, rw = right.width - 44;
            GUI.Label(new Rect(rx, right.y + 20, rw, 36), "What it brings", big);
            float sy = right.y + 70;
            var feeds = new GUIStyle(small) { fontSize = 14, wordWrap = true, richText = true };
            for (int i = 0; i < 6; i++)
            {
                int adj = era.statAdjust[i];
                string col = Classes.StatColours[i];
                string delta = adj > 0 ? $"  <color=#9fe58a>+{adj}</color>" : adj < 0 ? $"  <color=#ff9a8a>−{-adj}</color>" : "";
                GUI.Label(new Rect(rx, sy, 56, 26), $"<color={col}><b>{Data.Stats.Names[i]}</b></color>", new GUIStyle(body) { fontSize = 18 });
                GUI.Label(new Rect(rx + 52, sy, 34, 26), $"<b>{Data.Stats.Base + adj}</b>", new GUIStyle(body) { fontSize = 18, alignment = TextAnchor.UpperRight });
                GUI.Label(new Rect(rx + 98, sy + 2, rw - 98, 48), $"<color={col}>{Classes.StatFeeds[i]}</color>{delta}", feeds);
                sy += 58;
            }

            // The lean: Warrior on the left, Inventor on the right.
            sy += 14;
            float bx = rx, bw = rw;
            for (int k = 0; k < 30; k++)
            {
                float t = k / 29f;
                Color c = t < 0.5f ? Color.Lerp(Classes.WarriorColour, new Color(0.35f, 0.29f, 0.23f), t * 2f) : Color.Lerp(new Color(0.35f, 0.29f, 0.23f), Classes.InventorColour, (t - 0.5f) * 2f);
                Fill(new Rect(bx + bw * k / 30f, sy, bw / 30f + 1, 10), c);
            }
            float lean = Mathf.Clamp(Classes.Lean(era.statAdjust) / 8f, -1f, 1f);
            Fill(new Rect(bx + bw * (0.5f + lean * 0.46f) - 2, sy - 6, 4, 22), Color.white);
            GUI.Label(new Rect(bx, sy + 16, 140, 20), "<color=#ff9a4a><b>Suits Warrior</b></color>", small);
            GUI.Label(new Rect(bx + bw - 140, sy + 16, 140, 20), "<color=#5fd8ff><b>Suits Inventor</b></color>", new GUIStyle(small) { alignment = TextAnchor.UpperRight });
            GUI.Label(new Rect(rx, sy + 46, rw, 60), "Your class isn't picked here. The first stone you touch asks, and you can take either.", small);
        }

        /// <summary>The body preview and the look choices: body type, hair, hair colour, skin, beard.</summary>
        void LookPanel(Rect p)
        {
            Panel(p);
            float x = p.x + 20, w = p.width - 40;
            GUI.Label(new Rect(x, p.y + 20, w, 36), "How you look", big);
            Rect view = new Rect(x, p.y + 62, w, 300);
            Fill(view, new Color(0.12f, 0.1f, 0.08f, 1f));
            HumanPreview prev = HumanPreview.Get();
            Texture tex = prev != null ? prev.Set(newLook, string.IsNullOrEmpty(newName) ? "preview" : newName) : null;
            if (tex != null) GUI.DrawTexture(view, tex, ScaleMode.ScaleAndCrop);
            else GUI.Label(new Rect(view.x, view.y + 130, view.width, 40), "(no body models here)", new GUIStyle(small) { alignment = TextAnchor.MiddleCenter });

            float y = view.yMax + 12;
            var row = new GUIStyle(label) { alignment = TextAnchor.MiddleLeft };
            GUIStyle Toggle(bool on) => on ? buttonOn : button;

            GUI.Label(new Rect(x, y, 70, 30), "Body", row);
            if (GUI.Button(new Rect(x + 74, y, (w - 74) / 2 - 3, 30), "Man", Toggle(!newLook.Female))) newLook.Female = false;
            if (GUI.Button(new Rect(x + 74 + (w - 74) / 2 + 3, y, (w - 74) / 2 - 3, 30), "Woman", Toggle(newLook.Female))) { newLook.Female = true; newLook.Beard = false; }
            y += 38;

            GUI.Label(new Rect(x, y, 70, 30), "Hair", row);
            int hn = HumanLook.HairNames.Length;
            if (GUI.Button(new Rect(x + 74, y, 30, 30), "<", button)) newLook.Hair = (newLook.Hair + hn - 1) % hn;
            GUI.Label(new Rect(x + 108, y, w - 146, 30), HumanLook.HairNames[newLook.Hair], new GUIStyle(body) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold });
            if (GUI.Button(new Rect(x + w - 30, y, 30, 30), ">", button)) newLook.Hair = (newLook.Hair + 1) % hn;
            y += 38;

            void Swatches(string name, Color[] colours, ref int pick, string[] tips)
            {
                GUI.Label(new Rect(x, y, 70, 30), name, row);
                float sw = Mathf.Min(30f, (w - 74) / colours.Length - 4);
                for (int i = 0; i < colours.Length; i++)
                {
                    Rect r = new Rect(x + 74 + i * (sw + 4), y + (30 - sw) / 2, sw, sw);
                    Fill(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), i == pick ? Color.white : new Color(0.3f, 0.26f, 0.2f));
                    Fill(r, colours[i]);
                    if (GUI.Button(r, new GUIContent("", tips != null ? tips[i] : ""), GUIStyle.none)) pick = i;
                }
                y += 38;
            }
            int hc = newLook.HairColour, sk = newLook.Skin;
            Swatches("Colour", HumanLook.HairColours, ref hc, HumanLook.HairColourNames);
            Swatches("Skin", HumanLook.Skins, ref sk, null);
            newLook.HairColour = hc; newLook.Skin = sk;

            if (!newLook.Female)
            {
                GUI.Label(new Rect(x, y, 70, 30), "Beard", row);
                if (GUI.Button(new Rect(x + 74, y, (w - 74) / 2 - 3, 30), "None", Toggle(!newLook.Beard))) newLook.Beard = false;
                if (GUI.Button(new Rect(x + 74 + (w - 74) / 2 + 3, y, (w - 74) / 2 - 3, 30), "Beard", Toggle(newLook.Beard))) newLook.Beard = true;
            }
        }

        void PlayingScreen()
        {
            PlayerCharacter me = PlayerCharacter.Local;
            if (me == null)
            {
                GUI.Label(new Rect((UnityEngine.Screen.width - 200) / 2f, (UnityEngine.Screen.height - 30) / 2f, 200, 30), "Waking up...");
                return;
            }
            if (!menuOpen) return;
            // Sized to the screen (Bruce 12-14: "esc menu is tiny" at 2560x1600): laid out in points on a 1080-high
            // screen, every rect and font size multiplied, so the letters stay sharp (no GUI.matrix).
            float z = Mathf.Max(1f, UnityEngine.Screen.height / 1080f);
            float w = 360 * z, bh = 56 * z, gap = 12 * z, pad = 22 * z, head = 58 * z;
            float h = head + 4 * bh + 3 * gap + 2 * pad;
            var box = new Rect((UnityEngine.Screen.width - w) / 2f, (UnityEngine.Screen.height - h) / 2f, w, h);
            GUI.Box(box, GUIContent.none);
            GUI.Box(box, GUIContent.none);   // twice: the skin's box is see-through
            var headStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(30 * z), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            var btn = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(22 * z), fontStyle = FontStyle.Bold };
            GUI.Label(new Rect(box.x, box.y + pad * 0.6f, w, head), "Water Road", headStyle);
            float y = box.y + pad + head, x = box.x + pad, bw = w - 2 * pad;
            if (GUI.Button(new Rect(x, y, bw, bh), "Resume", btn)) menuOpen = false;
            y += bh + gap;
            if (GUI.Button(new Rect(x, y, bw, bh), "Options", btn)) { menuOpen = false; Hud.Toggle(Hud.Window.Options); }
            y += bh + gap;
            if (GUI.Button(new Rect(x, y, bw, bh), "Log out", btn)) LogOut();
            y += bh + gap;
            if (GUI.Button(new Rect(x, y, bw, bh), "Quit game", btn)) QuitGame();
        }

        string EraName(string id) => data != null && data.Era(id) != null ? data.Era(id).displayName : id;
    }
}
