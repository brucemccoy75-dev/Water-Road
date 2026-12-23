using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Object;
using FishNet.Transporting;
using UnityEngine;
using WaterRoad.Combat;
using WaterRoad.Data;
using WaterRoad.Net;

namespace WaterRoad.Server
{
    /// <summary>
    /// Server side of accounts and characters: login, character creation, spawning the chosen
    /// character, and saving it (on logout/disconnect and every 60 s). Owns the SQLite file.
    /// </summary>
    public sealed partial class GameServer : MonoBehaviour
    {
        [SerializeField] private NetworkManager networkManager;
        [SerializeField] private NetworkObject playerPrefab;
        [SerializeField] private Transform[] spawns;
        [SerializeField] private float autosaveSeconds = 60f;
        [SerializeField] private NetworkObject npcPrefab;
        [SerializeField] private NetworkObject[] extraPrefabs;   // barricades, lamps (milestone 5)

        public bool Running => db != null;

        public sealed partial class Session
        {
            public long AccountId;
            public string Username;
            public NetworkConnection Conn;
            public CharacterRecord Character;
            public NetworkObject Player;
            public PlayerCharacter Pc;
            public PlayerActions Actions;
            public WaterRoad.Combat.Vitals Vitals;
            public WaterRoad.Combat.StatusEffects Effects;
            public string Name => Character != null ? Character.Name : Username;
        }

        public static GameServer Instance { get; private set; }

        readonly Dictionary<NetworkConnection, Session> sessions = new Dictionary<NetworkConnection, Session>();
        SaveDatabase db;
        GameData data;
        bool devMode;
        public SaveDatabase Db => db;
        public GameData Data => data;
        public NetworkManager Net => networkManager;
        float nextAutosave;
        int nextSpawn;

        static readonly Regex AccountName = new Regex("^[A-Za-z0-9_]{3,20}$");
        static readonly Regex CharacterName = new Regex("^[A-Za-z][a-z]{2,15}$");

        private void Awake()
        {
            if (networkManager == null) networkManager = GetComponent<NetworkManager>();
            Instance = this;
            data = GameData.Get();
            devMode = System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a == "-dev") || Application.isEditor;
            CombatRules.LogHits = devMode;
            networkManager.ServerManager.OnServerConnectionState += OnServerState;
            networkManager.ServerManager.OnRemoteConnectionState += OnRemoteState;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (networkManager != null)
            {
                networkManager.ServerManager.OnServerConnectionState -= OnServerState;
                networkManager.ServerManager.OnRemoteConnectionState -= OnRemoteState;
            }
            CloseDatabase();
        }

        private void OnApplicationQuit() => CloseDatabase();

        void OnServerState(ServerConnectionStateArgs s)
        {
            var sm = networkManager.ServerManager;
            if (s.ConnectionState == LocalConnectionState.Started && db == null)
            {
                db = new SaveDatabase();
                Debug.Log($"[WaterRoad] save file {db.Path} (sqlite {Sqlite.Version})");
                sm.RegisterBroadcast<LoginRequest>(OnLogin);
                sm.RegisterBroadcast<CreateCharacterRequest>(OnCreateCharacter);
                sm.RegisterBroadcast<PlayRequest>(OnPlay);
                RegisterReports(true);
                nextAutosave = Time.unscaledTime + autosaveSeconds;
            }
            else if (s.ConnectionState == LocalConnectionState.Stopping || s.ConnectionState == LocalConnectionState.Stopped)
            {
                CloseDatabase();
            }
        }

        void CloseDatabase()
        {
            if (db == null) return;
            SaveAll("shutdown");
            ClosePlayLog();
            var sm = networkManager != null ? networkManager.ServerManager : null;
            if (sm != null)
            {
                sm.UnregisterBroadcast<LoginRequest>(OnLogin);
                sm.UnregisterBroadcast<CreateCharacterRequest>(OnCreateCharacter);
                sm.UnregisterBroadcast<PlayRequest>(OnPlay);
                RegisterReports(false);
            }
            db.Dispose();
            db = null;
        }

        void OnRemoteState(NetworkConnection conn, RemoteConnectionStateArgs s)
        {
            if (s.ConnectionState != RemoteConnectionState.Stopped) return;
            if (!sessions.TryGetValue(conn, out Session session)) return;
            OnLogout(session);
            ClearVisitNpc(session);
            Save(session, "logout");
            if (session.Character != null) db?.Frozen.Remove(session.Character.Id);   // back to their own character next login
            sessions.Remove(conn);
            Debug.Log($"[WaterRoad] {session.Username} logged out");
            if (session.Visiting && db != null && session.Player != null)   // the clock is everyone's, and saved: don't leave it at the report's hour
            {
                SetHour(session, session.HourBeforeVisit);
                Log($"{session.Name} left while in a bug report: the clock is back at {World.DayNight.HourText}");
            }
        }

        private void Update()
        {
            if (db == null) return;
            ServerTick();
            if (Time.unscaledTime >= nextAutosave)
            {
                nextAutosave = Time.unscaledTime + autosaveSeconds;
                SaveAll("autosave");
            }
        }

        // ---- Handlers ----

        void OnLogin(NetworkConnection conn, LoginRequest msg, Channel channel)
        {
            string user = (msg.Username ?? "").Trim();
            string pass = msg.Password ?? "";
            if (sessions.ContainsKey(conn)) { Reply(conn, false, "Already logged in."); return; }
            if (!AccountName.IsMatch(user)) { Reply(conn, false, "Username: 3 to 20 letters, numbers or _."); return; }
            if (pass.Length < 4) { Reply(conn, false, "Password: at least 4 characters."); return; }

            // CreateAccount: log in, or make the account when the name is new (the login screen's one Enter button).
            long id = db.CheckLogin(user, pass);
            bool made = false;
            if (id == 0 && msg.CreateAccount)
            {
                id = db.CreateAccount(user, pass);
                if (id == 0) { Reply(conn, false, "Wrong password for that name."); return; }
                made = true;
                Debug.Log($"[WaterRoad] account created: {user}");
            }
            if (id == 0) { Reply(conn, false, "Wrong name or password."); return; }
            if (sessions.Values.Any(x => x.AccountId == id)) { Reply(conn, false, "That account is already playing."); return; }

            sessions[conn] = new Session { AccountId = id, Username = db.AccountName(id), Conn = conn };
            Debug.Log($"[WaterRoad] {user} logged in (connection {conn.ClientId})");
            Reply(conn, true, made ? $"New account made for {user}." : "");
        }

        void OnCreateCharacter(NetworkConnection conn, CreateCharacterRequest msg, Channel channel)
        {
            if (!sessions.TryGetValue(conn, out Session s) || s.Character != null) return;
            string name = (msg.Name ?? "").Trim();
            if (name.Length > 0) name = char.ToUpperInvariant(name[0]) + name.Substring(1).ToLowerInvariant();
            if (!CharacterName.IsMatch(name)) { Reply(conn, false, "Name: 3 to 16 letters, no spaces."); return; }
            EraDef era = data.Era(msg.Era);
            if (era == null || !era.playable) { Reply(conn, false, "Pick a time you lived in."); return; }
            // No class at creation: it is chosen at the first stone. Test clients may still name one.
            string cls = msg.Expertise ?? "";
            if (cls.Length > 0 && !Classes.IsClass(cls)) { Reply(conn, false, "No such class."); return; }
            if (db.ListCharacters(s.AccountId).Count >= 6) { Reply(conn, false, "Six characters is the limit."); return; }
            if (db.NameTaken(name)) { Reply(conn, false, $"{name} is already taken."); return; }

            // The look picked on the creation screen; anything unreadable gets the default for the name.
            HumanLook look = HumanLook.From(msg.Look, name);
            db.CreateCharacter(s.AccountId, name, msg.Era, cls, look.Encode());
            Debug.Log($"[WaterRoad] {s.Username} created {name} ({msg.Era}, {(cls.Length > 0 ? cls : "no class yet")}, look {look.Encode()})");
            Reply(conn, true, $"{name} is ready.");
        }

        void OnPlay(NetworkConnection conn, PlayRequest msg, Channel channel)
        {
            if (!sessions.TryGetValue(conn, out Session s) || s.Character != null) return;
            CharacterRecord c = db.LoadCharacter(s.AccountId, msg.CharacterId);
            if (c == null) { Reply(conn, false, "No such character."); return; }
            s.Character = c;

            Vector3 pos; Quaternion rot;
            if (c.HasPosition) { pos = SafeInHouse(c.Position) + Vector3.up * 0.1f; rot = Quaternion.Euler(0, c.Yaw, 0); }
            else NextSpawn(out pos, out rot);

            NetworkObject nob = networkManager.GetPooledInstantiated(playerPrefab, pos, rot, true);
            s.Player = nob;
            s.Pc = nob.GetComponent<PlayerCharacter>();
            s.Actions = nob.GetComponent<PlayerActions>();
            s.Vitals = nob.GetComponent<WaterRoad.Combat.Vitals>();
            s.Effects = nob.GetComponent<WaterRoad.Combat.StatusEffects>();
            s.Pc.ServerSetup(c, data);
            networkManager.ServerManager.Spawn(nob, conn);
            networkManager.SceneManager.AddOwnerToDefaultScene(nob);
            OnSpawned(s);
            Debug.Log($"[WaterRoad] {s.Username} plays {c.Name} at ({pos.x:F1},{pos.y:F1},{pos.z:F1})");
        }

        // ---- Helpers ----

        void Reply(NetworkConnection conn, bool ok, string message)
        {
            var state = new AccountState { Ok = ok, Message = message };
            if (sessions.TryGetValue(conn, out Session s))
            {
                state.Username = s.Username;
                state.Characters = db.ListCharacters(s.AccountId).ToArray();
            }
            networkManager.ServerManager.Broadcast(conn, state);
        }

        public Session SessionOf(PlayerActions a)
        {
            if (a == null || a.Owner == null) return null;
            return sessions.TryGetValue(a.Owner, out Session s) && s.Actions == a ? s : null;
        }

        public IEnumerable<Session> Playing => sessions.Values.Where(x => x.Player != null);

        void NextSpawn(out Vector3 pos, out Quaternion rot)
        {
            if (SpawnByRuth(out pos, out rot)) return;
            if (spawns == null || spawns.Length == 0) { pos = Vector3.up; rot = Quaternion.identity; return; }
            Transform t = spawns[nextSpawn++ % spawns.Length];
            pos = t.position; rot = t.rotation;
        }

        public void Save(Session s, string why)
        {
            if (db == null || s.Character == null || s.Visiting) return;   // in a bug report: nothing is kept
            if (s.Player != null)
            {
                s.Character.HasPosition = true;
                s.Character.Position = s.Player.transform.position;
                s.Character.Yaw = s.Player.transform.eulerAngles.y;
            }
            BeforeSave(s);
            db.SaveCharacter(s.Character);
            Debug.Log($"[WaterRoad] saved {s.Character.Name} ({why}) at ({s.Character.Position.x:F1},{s.Character.Position.z:F1})");
        }

        void SaveAll(string why)
        {
            foreach (Session s in sessions.Values) Save(s, why);
        }
    }
}
