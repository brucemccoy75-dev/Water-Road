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
    /// - In the editor: the same panel, so one editor can Host and a build can Join.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class NetworkBootstrap : MonoBehaviour
    {
        public const ushort DefaultPort = 7770;

        [SerializeField] private NetworkManager networkManager;

        private string address = "127.0.0.1";
        private string status = "";
        private bool panelOpen = true;

        public static bool IsHeadless =>
#if UNITY_SERVER
            true;
#else
            Application.isBatchMode;
#endif

        private void Awake()
        {
            if (networkManager == null) networkManager = GetComponent<NetworkManager>();
            Tugboat tugboat = networkManager.TransportManager.Transport as Tugboat;

            string[] args = Environment.GetCommandLineArgs();
            ushort port = DefaultPort;
            string connectTo = null;
            bool forceServer = false;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i].ToLowerInvariant();
                string next = i + 1 < args.Length ? args[i + 1] : null;
                if (a == "-port" && ushort.TryParse(next, out ushort p)) port = p;
                else if (a == "-server") forceServer = true;
                else if (a == "-connect") connectTo = next != null && !next.StartsWith("-") ? next : "127.0.0.1";
            }
            if (tugboat != null) tugboat.SetPort(port);

            if (IsHeadless) Application.targetFrameRate = 60;

            networkManager.ServerManager.OnServerConnectionState += s =>
                Log($"server {s.ConnectionState} on port {port}");
            networkManager.ClientManager.OnClientConnectionState += s =>
            {
                Log($"client {s.ConnectionState}");
                if (s.ConnectionState == LocalConnectionState.Stopped) panelOpen = true;
            };
            networkManager.ServerManager.OnRemoteConnectionState += (conn, s) =>
                Log($"player {conn.ClientId} {s.ConnectionState}");

            if (IsHeadless || forceServer)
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
            if (IsHeadless || !panelOpen) return;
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
