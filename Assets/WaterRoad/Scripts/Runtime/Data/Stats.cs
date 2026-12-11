using System;
using UnityEngine;

namespace WaterRoad.Data
{
    public enum Stat { STR, CON, DEX, INT, WIS, LUCK }

    /// <summary>The six stats. Every character starts at 10 each, plus the Era's adjustment.</summary>
    [Serializable]
    public struct Stats
    {
        public int STR, CON, DEX, INT, WIS, LUCK;
        public const int Base = 10;
        public static readonly string[] Names = { "STR", "CON", "DEX", "INT", "WIS", "LUCK" };

        public int this[int i]
        {
            get => i switch { 0 => STR, 1 => CON, 2 => DEX, 3 => INT, 4 => WIS, 5 => LUCK, _ => throw new IndexOutOfRangeException() };
            set { switch (i) { case 0: STR = value; break; case 1: CON = value; break; case 2: DEX = value; break; case 3: INT = value; break; case 4: WIS = value; break; case 5: LUCK = value; break; default: throw new IndexOutOfRangeException(); } }
        }

        public static Stats operator +(Stats a, Stats b)
        {
            var r = new Stats();
            for (int i = 0; i < 6; i++) r[i] = a[i] + b[i];
            return r;
        }

        public static Stats All(int v) => new Stats { STR = v, CON = v, DEX = v, INT = v, WIS = v, LUCK = v };
    }




    public static class Rules
    {
        public const int MaxLevel = 10;
        /// <summary>XP from this level to the next: 100 x level squared (design doc).</summary>
        public static int XpToNext(int level) => 100 * level * level;
        /// <summary>Expertise points a character of this level has earned (1 per level after 1).</summary>
        public static int ExpertisePoints(int level) => Mathf.Max(0, level - 1);
    }

    /// <summary>
    /// Hand-written FishNet serializer for Stats: the generated one produced invalid IL
    /// (the indexer seems to confuse codegen), which kicked every player at spawn.
    /// </summary>
    public static class StatsSerializer
    {
        public static void WriteStats(this FishNet.Serializing.Writer w, Stats s)
        {
            for (int i = 0; i < 6; i++) w.WriteInt32(s[i]);
        }

        public static Stats ReadStats(this FishNet.Serializing.Reader r)
        {
            var s = new Stats();
            for (int i = 0; i < 6; i++) s[i] = r.ReadInt32();
            return s;
        }
    }
}
