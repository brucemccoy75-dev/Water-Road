using UnityEngine;

namespace WaterRoad.Data
{
    /// <summary>
    /// The two classes and the rules around them (12-13 redesign). The saved ids stay "building"
    /// (shown as Warrior) and "electronics" (shown as Inventor), so old characters keep working.
    /// A new character has no class ("") until the first touch of a stone. Skills come with levels:
    /// no points, no trainers. Recipes are open to both classes and unlock by level.
    /// </summary>
    public static class Classes
    {
        public const string Warrior = "building";
        public const string Inventor = "electronics";
        public static readonly string[] Ids = { Warrior, Inventor };

        public static bool IsClass(string id) => id == Warrior || id == Inventor;

        /// <summary>Skills another class learns too (Bruce 12-15): id, the other class, the level it comes at there.</summary>
        public static readonly (string id, string cls, int level)[] Shared = { ("kick", Inventor, 4) };

        /// <summary>Is this a skill of that class (its own, or shared with it)?</summary>
        public static bool ForClass(AbilityDef d, string classId)
        {
            if (d == null || string.IsNullOrEmpty(classId)) return false;
            if (d.expertise == classId) return true;
            foreach (var sh in Shared) if (sh.id == d.id && sh.cls == classId) return true;
            return false;
        }

        /// <summary>The level a skill comes at for a class (a shared skill can come later for the other class).</summary>
        public static int SkillLevel(AbilityDef d, string classId)
        {
            if (d != null && d.expertise != classId)
                foreach (var sh in Shared) if (sh.id == d.id && sh.cls == classId) return sh.level;
            return SkillLevel(d);
        }

        /// <summary>The level a class skill is learned at.</summary>
        public static int SkillLevel(AbilityDef d)
        {
            if (d == null) return 99;
            if (d.level > 0) return d.level;
            switch (d.id)
            {
                case "taunt": return 1;
                case "kick": return 1;
                case "brace": return 2;
                case "bait": return 2;
                case "warcry": return 3;
                case "quick_wall": return 5;
                case "field_mend": return 6;
                case "dual_wield": return 6;
                case "fortify": return 7;
                case "spark": return 1;
                case "recharge": return 1;
                case "galvanic_snare": return 2;
                case "charge_skin": return 3;
                case "med_kit": return 3;
                case "lamp_of_clarity": return 4;
                case "electrify": return 5;
                case "arc_chain": return 6;
            }
            return RankLevel(d.rank);
        }

        /// <summary>Old rank 1, 2, 3 (recipes and old assets) to the level that now unlocks it.</summary>
        public static int RankLevel(int rank) => rank <= 1 ? 1 : rank == 2 ? 3 : 6;

        public static bool KnowsSkill(string classId, int level, AbilityDef d) =>
            d != null && d.expertise != "echo" && ForClass(d, classId) && level >= SkillLevel(d, classId);

        /// <summary>Which class an era's body leans to: below 0 Warrior, above 0 Inventor (INT+WIS against STR+CON).</summary>
        public static int Lean(Stats adjust) => (adjust.INT + adjust.WIS) - (adjust.STR + adjust.CON);

        /// <summary>The class an era suits, or null when it suits both.</summary>
        public static string Suits(EraDef era)
        {
            if (era == null) return null;
            int l = Lean(era.statAdjust);
            return l <= -2 ? Warrior : l >= 2 ? Inventor : null;
        }

        /// <summary>What each stat feeds, in the order of Stats.Names, with its colour (creation screen).</summary>
        public static readonly string[] StatFeeds =
        {
            "Warrior weapon hits",
            "Health, so you can hold the line longer",
            "Hit, dodge, parry and run speed",
            "Inventor shocks: Spark, Electrify, Arc Chain, Charge Skin",
            "Grit or Charge pool, and Echoes like Mend",
            "Crits, better drops, death flashes",
        };

        public static readonly string[] StatColours = { "#ff7a5c", "#ffa24a", "#e9d38a", "#5ff2ff", "#c9a6ff", "#ffd65a" };

        public static readonly Color WarriorColour = new Color32(0xFF, 0x9A, 0x4A, 255);
        public static readonly Color InventorColour = new Color32(0x5F, 0xD8, 0xFF, 255);
    }
}
