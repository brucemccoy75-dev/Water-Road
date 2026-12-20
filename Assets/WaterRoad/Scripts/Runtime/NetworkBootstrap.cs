using System;
using FishNet.Managing;
using FishNet.Transporting;
using FishNet.Transporting.Tugboat;
using UnityEngine;

namespace WaterRoad
{
    /// <summary>
    /// Starts FishNet in the right role.
    /// - Dedicated server build (or -server on the command line): starts the server, no UI.
    /// - Client build: shows a small connect panel (address + Join / Host), or joins at once
    ///   with -connect [address]. -port N overrides the port on both sides.
    /// - The server listens on this PC only (127.0.0.1 / ::1) by default, so Windows Firewall never asks
    ///   about it (Bruce 12-20). -lan listens on every network card (LAN / multiplayer later), or
    ///   -bind ADDRESS on one address. WATERROAD_LAN=1 in the environment does the same as -lan.
    /// - In the editor: the same panel, so one editor can Host and a build can Join.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class NetworkBootstrap : MonoBehaviour
    {
        public const ushort DefaultPort = 7770;

        [SerializeField] private NetworkManager networkManager;

        private string address = "127.0.0.1";

        /// <summary>The login screen (ClientFlow) draws the connect controls itself; this hides the old panel.</summary>
        public static bool PanelHidden;
        public static NetworkBootstrap Instance { get; private set; }
        public string Address { get => address; set => address = string.IsNullOrWhiteSpace(value) ? "127.0.0.1" : value.Trim(); }
        public string Status => status;
        public void JoinAddress() => Join();
        public void HostHere() => Host();
        private string status = "";
        private bool panelOpen = true;

        public static bool IsHeadless =>
#if UNITY_SERVER
            true;
#else
            Application.isBatchMode;
#endif

        /// <summary>The server port this instance uses (the companion bots join on it).</summary>
        public static ushort Port { get; private set; } = DefaultPort;

        /// <summary>The address the server listens on: "127.0.0.1" (this PC only, the default),
        /// "" (every network card, -lan) or one address (-bind ADDRESS).</summary>
        public static string ListenAddress { get; private set; } = LoopbackV4;
        public const string LoopbackV4 = "127.0.0.1";
        public const string LoopbackV6 = "::1";
        public static bool LocalOnly => ListenAddress == LoopbackV4;

        static bool IsServerBuild =>
#if UNITY_SERVER
            true;
#else
            false;
#endif

        private void Awake()
        {
            if (networkManager == null) networkManager = GetComponent<NetworkManager>();
            Instance = this;
            Tugboat tugboat = networkManager.TransportManager.Transport as Tugboat;

            string[] args = Environment.GetCommandLineArgs();
            ushort port = DefaultPort;
            string connectTo = null;
            bool forceServer = false;
            string listen = Environment.GetEnvironmentVariable("WATERROAD_LAN") == "1" ? "" : LoopbackV4;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i].ToLowerInvariant();
                string next = i + 1 < args.Length ? args[i + 1] : null;
                if (a == "-port" && ushort.TryParse(next, out ushort p)) port = p;
                else if (a == "-server") forceServer = true;
                else if (a == "-lan") listen = "";
                else if (a == "-bind" && next != null && !next.StartsWith("-")) listen = next.Trim() == "0.0.0.0" ? "" : next.Trim();
                else if (a == "-connect") connectTo = next != null && !next.StartsWith("-") ? next : "127.0.0.1";
                else if (a == "-quitafter" && float.TryParse(next, out float secs)) Invoke(nameof(QuitNow), secs);
            }
            if (tugboat != null) tugboat.SetPort(port);
            Port = port;
            ListenAddress = listen;
            if (tugboat != null)
            {
                // Empty = any address. Loopback on both stacks keeps the socket off the network,
                // which is what stops the firewall prompt for every new build folder.
                // -bind on one address keeps the other stack on loopback.
                bool v6 = listen.Contains(":");
                tugboat.SetServerBindAddress(listen == "" ? "" : v6 ? LoopbackV4 : listen, IPAddressType.IPv4);
                tugboat.SetServerBindAddress(listen == "" ? "" : v6 ? listen : LoopbackV6, IPAddressType.IPv6);
            }
            // We start the server ourselves (with the port above); FishNet's own headless
            // auto-start would restart it a moment later.
            networkManager.ServerManager.SetStartOnHeadless(false);

            if (IsHeadless) Application.targetFrameRate = connectTo != null ? 30 : 60;

            networkManager.ServerManager.OnServerConnectionState += s =>
                Log($"server {s.ConnectionState} on port {port}, listening on {(listen == "" ? "all networks (-lan)" : listen == LoopbackV4 ? "this PC only (127.0.0.1, ::1)" : listen)}");
            networkManager.ClientManager.OnClientConnectionState += s =>
            {
                Log($"client {s.ConnectionState}");
                if (s.ConnectionState == LocalConnectionState.Stopped) panelOpen = true;
            };
            networkManager.ServerManager.OnRemoteConnectionState += (conn, s) =>
                Log($"player {conn.ClientId} {s.ConnectionState}");

            // A batch-mode client build given -connect is a companion bot (Runtime/Dev): a client.
            if ((IsHeadless && (connectTo == null || IsServerBuild)) || forceServer)
            {
                panelOpen = false;
                networkManager.ServerManager.StartConnection();
            }
            else if (connectTo != null)
            {
                panelOpen = false;
                address = connectTo;
                Join();
            }
        }

        /// <summary>-quitafter N: a clean exit (disconnects first) for unattended tests.</summary>
        private void QuitNow()
        {
            Log("quitting (-quitafter)");
            if (networkManager.ClientManager.Started) networkManager.ClientManager.StopConnection();
            if (networkManager.ServerManager.Started) networkManager.ServerManager.StopConnection(true);
            Application.Quit();
        }

        private void Log(string msg)
        {
            status = msg;
            Debug.Log($"[WaterRoad] {msg}");
        }

        private void Join()
        {
            networkManager.ClientManager.StartConnection(address);
        }

        private void Host()
        {
            networkManager.ServerManager.StartConnection();
            networkManager.ClientManager.StartConnection("127.0.0.1");
        }

        private void OnGUI()
        {
            if (IsHeadless || !panelOpen || PanelHidden) return;
            bool running = networkManager.ClientManager.Started || networkManager.ServerManager.Started;
            if (running) return;

            GUILayout.BeginArea(new Rect(20, 20, 260, 170), GUI.skin.box);
            GUILayout.Label("Water Road - test plane");
            GUILayout.Label("Server address");
            address = GUILayout.TextField(address);
            if (GUILayout.Button("Join")) Join();
            if (GUILayout.Button("Host (server + play)")) Host();
            if (!string.IsNullOrEmpty(status)) GUILayout.Label(status);
            GUILayout.EndArea();
        }
    }
}
