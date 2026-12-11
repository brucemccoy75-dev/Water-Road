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
    /// Client screens after connecting: log in or create an account, pick or create a character,
    /// then a small character sheet while playing and an Esc menu to log out.
    /// Plain IMGUI for now; the real UI comes with the art pass.
    /// Unattended tests: -login user:pass (creates the account if needed) and
    /// -character Name:era:expertise (creates it if missing, then plays it).
    /// </summary>
    public sealed class ClientFlow : MonoBehaviour
    {
        [SerializeField] private NetworkManager networkManager;

        enum Screen { Offline, Login, Characters, Playing }
        Screen screen = Screen.Offline;

        string username = "", password = "", message = "";
        CharacterSummary[] characters = Array.Empty<CharacterSummary>();
        string newName = "";
        int eraIndex, expertiseIndex;
        bool menuOpen, waiting;
        GameData data;

        // Test automation
        string autoUser, autoPass, autoChar, autoEra, autoExp;
        int autoStep;

        private void Awake()
        {
            if (networkManager == null) networkManager = GetComponent<NetworkManager>();
            data = GameData.Get();
            networkManager.ClientManager.OnClientConnectionState += OnClientState;
            ReadTestArgs();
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
                else if (args[i] == "-character")
                {
                    string[] p = args[i + 1].Split(':');
                    if (p.Length == 3) { autoChar = p[0]; autoEra = p[1]; autoExp = p[2]; }
                }
            }
        }

        void OnClientState(ClientConnectionStateArgs s)
        {
            if (s.ConnectionState == LocalConnectionState.Started)
            {
                networkManager.ClientManager.RegisterBroadcast<AccountState>(OnAccountState);
                screen = Screen.Login;
                message = "";
                if (autoUser != null) { username = autoUser; password = autoPass; SendLogin(false); autoStep = 1; }
            }
            else if (s.ConnectionState == LocalConnectionState.Stopped)
            {
                networkManager.ClientManager.UnregisterBroadcast<AccountState>(OnAccountState);
                screen = Screen.Offline;
                menuOpen = false;
            }
        }

        void OnAccountState(AccountState s, Channel channel)
        {
            waiting = false;
            message = s.Message ?? "";
            if (s.Characters != null) characters = s.Characters;
            if (s.Ok && screen == Screen.Login) screen = Screen.Characters;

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
                    networkManager.ClientManager.Broadcast(new CreateCharacterRequest { Name = autoChar, Era = autoEra, Expertise = autoExp });
                }
            }
        }

        void SendLogin(bool create)
        {
            waiting = true;
            message = "";
            networkManager.ClientManager.Broadcast(new LoginRequest { Username = username, Password = password, CreateAccount = create });
        }

        void Play(long id)
        {
            waiting = true;
            networkManager.ClientManager.Broadcast(new PlayRequest { CharacterId = id });
            screen = Screen.Playing;
            message = "";
        }

        private void Update()
        {
            if (screen != Screen.Playing) return;
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) menuOpen = !menuOpen;
            if (PlayerCharacter.Local != null) waiting = false;
        }

        // ---- Screens ----

        private void OnGUI()
        {
            if (NetworkBootstrap.IsHeadless) return;
            GUI.skin.label.wordWrap = true;
            switch (screen)
            {
                case Screen.Login: LoginScreen(); break;
                case Screen.Characters: CharacterScreen(); break;
                case Screen.Playing: PlayingScreen(); break;
            }
        }

        static Rect Centered(float w, float h) => new Rect((UnityEngine.Screen.width - w) / 2, (UnityEngine.Screen.height - h) / 2, w, h);

        void LoginScreen()
        {
            GUILayout.BeginArea(Centered(320, 230), GUI.skin.box);
            GUILayout.Label("<b>Water Road</b>");
            GUILayout.Label("Username");
            username = GUILayout.TextField(username, 20);
            GUILayout.Label("Password");
            password = GUILayout.PasswordField(password, '*', 64);
            GUI.enabled = !waiting;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Log in")) SendLogin(false);
            if (GUILayout.Button("Create account")) SendLogin(true);
            GUILayout.EndHorizontal();
            GUI.enabled = true;
            if (message.Length > 0) GUILayout.Label(message);
            if (GUILayout.Button("Disconnect")) networkManager.ClientManager.StopConnection();
            GUILayout.EndArea();
        }

        void CharacterScreen()
        {
            GUILayout.BeginArea(Centered(560, 470), GUI.skin.box);
            GUILayout.Label($"<b>Characters</b> - {username}");
            if (characters.Length == 0) GUILayout.Label("No characters yet. Make one below.");
            foreach (var c in characters)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{c.Name}, level {c.Level} {EraName(c.Era)} {ExpertiseName(c.Expertise)}", GUILayout.Width(400));
                GUI.enabled = !waiting;
                if (GUILayout.Button("Play")) Play(c.Id);
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(12);
            GUILayout.Label("<b>New character</b>");
            GUILayout.BeginHorizontal();
            GUILayout.Label("Name", GUILayout.Width(80));
            newName = GUILayout.TextField(newName, 16);
            GUILayout.EndHorizontal();
            if (data != null)
            {
                eraIndex = Toolbar("Era", eraIndex, Array.ConvertAll(data.eras, e => e.displayName));
                expertiseIndex = Toolbar("Expertise", expertiseIndex, Array.ConvertAll(data.expertises, e => e.displayName));
                EraDef era = data.eras[eraIndex];
                Stats s = Stats.All(Data.Stats.Base) + era.statAdjust;
                GUILayout.Label(StatLine(s));
                GUILayout.Label($"{era.traitName}: {era.traitText}");
                ExpertiseDef ex = data.expertises[expertiseIndex];
                GUILayout.Label($"{ex.displayName}: crafts {ex.crafts}; fights with {ex.fightsWith}. Energy: {ex.energyName}.");
                GUI.enabled = !waiting;
                if (GUILayout.Button("Create"))
                {
                    waiting = true;
                    networkManager.ClientManager.Broadcast(new CreateCharacterRequest { Name = newName, Era = era.id, Expertise = ex.id });
                }
                GUI.enabled = true;
            }
            if (message.Length > 0) GUILayout.Label(message);
            if (GUILayout.Button("Log out")) networkManager.ClientManager.StopConnection();
            GUILayout.EndArea();
        }

        void PlayingScreen()
        {
            PlayerCharacter me = PlayerCharacter.Local;
            if (me == null)
            {
                GUI.Label(Centered(200, 30), "Waking up...");
                return;
            }
            ExpertiseDef ex = data != null ? data.Expertise(me.Expertise.Value) : null;
            GUILayout.BeginArea(new Rect(12, 12, 300, 140), GUI.skin.box);
            GUILayout.Label($"<b>{me.CharacterName.Value}</b>  level {me.Level.Value} {EraName(me.Era.Value)}");
            GUILayout.Label($"{(ex != null ? ex.displayName : me.Expertise.Value)} - energy: {(ex != null ? ex.energyName : "")}");
            GUILayout.Label($"XP {me.Xp.Value} / {Rules.XpToNext(me.Level.Value)}");
            GUILayout.Label(StatLine(me.Stats.Value));
            GUILayout.EndArea();
            GUI.Label(new Rect(12, UnityEngine.Screen.height - 28, 600, 24), "WASD move, Shift run, Space jump, right mouse look, Esc menu");

            if (!menuOpen) return;
            GUILayout.BeginArea(Centered(220, 110), GUI.skin.box);
            if (GUILayout.Button("Resume")) menuOpen = false;
            if (GUILayout.Button("Log out")) networkManager.ClientManager.StopConnection();
            if (GUILayout.Button("Quit game")) Application.Quit();
            GUILayout.EndArea();
        }

        static int Toolbar(string label, int index, string[] options)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(80));
            index = GUILayout.Toolbar(index, options);
            GUILayout.EndHorizontal();
            return index;
        }

        static string StatLine(Stats s)
        {
            var parts = new string[6];
            for (int i = 0; i < 6; i++) parts[i] = $"{Data.Stats.Names[i]} {s[i]}";
            return string.Join("   ", parts);
        }

        string EraName(string id) => data != null && data.Era(id) != null ? data.Era(id).displayName : id;
        string ExpertiseName(string id) => data != null && data.Expertise(id) != null ? data.Expertise(id).displayName : id;
    }
}
