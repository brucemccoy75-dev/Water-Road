using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace WaterRoad.Data
{
    /// <summary>
    /// What only the owning player needs to see about their character: ranks, hotbar, bag,
    /// equipment, Discovery Log. The server sends it as JSON whenever it changes.
    /// </summary>
    [Serializable]
    public sealed class PlayerView
    {
        [Serializable] public struct Rank { public string expertise; public int rank; public bool learning; }
        [Serializable] public struct Slot { public string slot; public string item; public int count; }
        [Serializable] public struct LogEntry { public string id; public string kind; public string title; public string source; public string step; public string hint; public bool done; public string text; }

        public List<Rank> ranks = new List<Rank>();
        public int expertisePoints;            // unspent
        public string[] hotbar = new string[6];
        public List<string> abilities = new List<string>();   // known ability and Echo ids
        public List<Slot> bag = new List<Slot>();
        public List<Slot> equipped = new List<Slot>();
        public List<LogEntry> log = new List<LogEntry>();
        public List<string> recipes = new List<string>();     // recipe ids this character can craft
        public int rations;                    // waiting in the bound monolith's cylinder

        public static PlayerView Current { get; private set; } = new PlayerView();
        public static event Action Changed;

        public byte[] ToBytes() => Encoding.UTF8.GetBytes(JsonUtility.ToJson(this));

        public static void Receive(byte[] bytes)
        {
            Current = JsonUtility.FromJson<PlayerView>(Encoding.UTF8.GetString(bytes)) ?? new PlayerView();
            Changed?.Invoke();
        }

        public int RankOf(string expertise)
        {
            foreach (Rank r in ranks) if (r.expertise == expertise) return r.rank;
            return -1;
        }
    }
}
