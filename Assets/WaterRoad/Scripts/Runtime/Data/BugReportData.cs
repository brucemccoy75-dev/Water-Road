using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

namespace WaterRoad.Data
{
    /// <summary>
    /// The server's half of a bug report: everything that makes the character who they are at that moment
    /// (the save record), plus what stood around them. The same data puts a tester back into that moment
    /// (GameServer.Report.cs).
    /// </summary>
    [Serializable]
    public sealed class BugState
    {
        [Serializable] public struct Effect { public string id; public float magnitude; public float secondsLeft; }
        [Serializable] public struct Flag { public string key; public string value; }
        [Serializable] public struct Rank { public string expertise; public int rank; }

        /// <summary>An enemy, animal or person near the player.</summary>
        [Serializable]
        public sealed class Creature
        {
            public string id = "", name = "", mind = "";
            public int level, health, maxHealth;
            public Vector3 position;
            public float distance;
            /// <summary>One of an ordinary spawner's: another of the same kind can stand in for it. Not bosses or named people.</summary>
            public bool ordinary;
        }

        public string name = "", era = "", expertise = "", bound = "", hotbar = "";
        public int level = 1;
        public long xp;
        public int[] allocated = new int[6];
        public bool introSeen;
        public long lastDawn;
        public Vector3 position;
        public float yaw;
        public string zone = "";
        public int health, maxHealth, energy, maxEnergy;
        public bool dead, sitting, inCombat;
        public float hour;                                  // 0-24, dawn is 6
        public List<Effect> effects = new List<Effect>();
        public List<PlayerView.Slot> items = new List<PlayerView.Slot>();   // "bag3", "eq:MainHand"...
        public List<Rank> ranks = new List<Rank>();
        public List<Flag> flags = new List<Flag>();         // quests, log, choices, purse
        public bool hasTarget;
        public Creature target = new Creature();
        public List<Creature> near = new List<Creature>();
        public string log = "";                             // the server's last 30 s (kept in its own file, not in report.json)

        public byte[] Pack()
        {
            byte[] raw = Encoding.UTF8.GetBytes(JsonUtility.ToJson(this));
            using var ms = new MemoryStream();
            using (var gz = new GZipStream(ms, System.IO.Compression.CompressionLevel.Optimal, true)) gz.Write(raw, 0, raw.Length);
            return ms.ToArray();
        }

        public static BugState Unpack(byte[] data)
        {
            if (data == null || data.Length == 0) return null;
            const int max = 4 * 1024 * 1024;
            using var gz = new GZipStream(new MemoryStream(data), CompressionMode.Decompress);
            using var ms = new MemoryStream();
            var buffer = new byte[16384];
            for (int n; (n = gz.Read(buffer, 0, buffer.Length)) > 0;)
            {
                ms.Write(buffer, 0, n);
                if (ms.Length > max) throw new InvalidDataException("bug report state is too large");
            }
            return JsonUtility.FromJson<BugState>(Encoding.UTF8.GetString(ms.ToArray()));
        }
    }

    /// <summary>report.json in a report's folder. The screenshot and the logs are files beside it.</summary>
    [Serializable]
    public sealed class BugReport
    {
        public const int CurrentFormat = 1;
        public int format = CurrentFormat;
        public string id = "";              // the folder's name
        public string time = "";            // local time with offset
        public string note = "";
        public string build = "";           // commit and build time of the client (build.txt beside the exe)
        public int protocol;                // PlayerView.Build
        public bool hasServer;              // false: no answer from the server (login screen, lost connection)
        public BugState server = new BugState();

        // The client's half.
        public Vector3 position;            // where the player's own screen had them (movement is owner-side)
        public Vector3 cameraPosition;
        public Vector3 cameraAngles;
        public float viewYaw, viewPitch, viewDistance;
        public bool flying;
        public float stamina, maxStamina;
        public bool swimming;
        public float fps;
        public string screen = "";
        public List<string> windows = new List<string>();
        public List<string> quests = new List<string>();    // open quests as the log words them
    }
}
