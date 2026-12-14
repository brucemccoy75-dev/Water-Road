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
        /// <summary>Gathering teaches a little (Bruce 12-14): 2 x level per node, a fifth of an even kill's XP
        /// (10 x level); the first time you gather a kind of thing, triple.</summary>
        public static int GatherXp(int level, bool first) => 2 * Mathf.Max(1, level) * (first ? 3 : 1);

        /// <summary>Rebirth Sickness lasts level + 10 seconds: 11 s at level 1, 60 s at 50.</summary>
        public static float RebirthSeconds(int level) => Mathf.Max(1, level) + 10f;
        /// <summary>Expertise points a character of this level has earned (1 per level after 1).</summary>
        public static int ExpertisePoints(int level) => Mathf.Max(0, level - 1);
        /// <summary>Stat points a character of this level has earned (+1 stat per level after 1).</summary>
        public static int StatPoints(int level) => Mathf.Max(0, level - 1);

        /// <summary>Health: 60 at level 1 with CON 10, growing a little faster than a line; CON counts as an effective stat (Balance).</summary>
        public static int MaxHealth(int level, int con) => Balance.PlayerHealth(level, con);
        /// <summary>Energy pool (Grit or Charge): 100, +8 a level, +2 per WIS point (design call).</summary>
        public static int MaxEnergy(int level, int wis) => Mathf.Max(40, 100 + 8 * (level - 1) + 2 * (wis - 10));

        /// <summary>Stamina (sprinting, swimming; later climbing): 100 at STR and DEX 10, +2 a STR point,
        /// +3 a DEX point, 60 to 260 (Bruce 12-14: "base it on dex and str").</summary>
        public static float MaxStamina(int str, int dex) => Mathf.Clamp(100f + 2f * (str - 10) + 3f * (dex - 10), 60f, 260f);
        /// <summary>Stamina back per second while walking or standing: 12 at 10/10, faster with DEX, a little with STR.</summary>
        public static float StaminaRegen(int str, int dex) => Mathf.Clamp(12f + 0.2f * (str - 10) + 0.35f * (dex - 10), 7f, 30f);

        /// <summary>Stats scaled by a fraction (Rebirth Sickness), rounded, never below 1.</summary>
        public static Stats Scale(Stats s, float factor)
        {
            var r = new Stats();
            for (int i = 0; i < 6; i++) r[i] = Mathf.Max(1, Mathf.RoundToInt(s[i] * factor));
            return r;
        }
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
