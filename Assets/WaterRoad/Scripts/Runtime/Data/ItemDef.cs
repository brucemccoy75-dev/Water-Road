using System;
using UnityEngine;

namespace WaterRoad.Data
{
    public enum ItemKind { Weapon, Armour, Material, Ration, Battery, Placeable, Curious, Quest }

    public enum EquipSlot { None, Head, Chest, Arms, Hands, Legs, Feet, Back, MainHand, OffHand, Neck, Ring, Waist, Charm, Implant, Light }

    /// <summary>
    /// One item. Every item is unique with fixed stats: a Rusty Bar is always a Rusty Bar. Rarity
    /// is where it drops and how often, not a quality roll.
    /// </summary>
    [CreateAssetMenu(menuName = "Water Road/Item")]
    public sealed class ItemDef : ScriptableObject
    {
        public string id;
        public string displayName;
        public ItemKind kind;
        public EquipSlot slot;
        public int stack = 1;
        public Color color = Color.gray;
        public bool rare;
        public int itemLevel;             // where a player can first get it; the budget (Balance) is set by this
        public bool boss;                 // a boss's drop: rare budget x1.3 instead of x1.25
        public bool ultra;                // ultra rare (always also rare): budget x1.5 and 2 more stat points
        public bool crafted;              // made by a recipe (set by Build Game Data)
        [TextArea] public string description;

        [Header("Weapon")]
        public int damageMin, damageMax;
        public float delay = 2.6f;
        public float range = 2.8f;
        public bool ranged;
        public DamageType damageType = DamageType.Physical;

        [Header("Defence")]
        public int armour;
        [Range(0, 1)] public float block;
        public int resistShock, resistFire, resistPoison, resistNanite;

        [Header("Stats and use")]
        public Stats stats;               // STR, CON... added while worn
        public string useEffect;          // ration_xp, battery...
        public float useMagnitude;
        public float useSeconds;
        public string special;            // a rare's small special effect id (code)
        public string startsQuest;        // curious objects: the quest it opens when examined

        [Header("Light (the Light slot)")]
        [Range(0, 3)] public int light;   // 1 a dim candle, 2 a torch, 3 an orb: carried, it lights the dark round you

        /// <summary>Weapons that take both hands: bows and crossbows, staffs, spears and pole blades (Dual Wield, Bruce 12-15).
        /// Kept as a list here so old item assets need no new field.</summary>
        static readonly System.Collections.Generic.HashSet<string> TwoHandedIds = new System.Collections.Generic.HashSet<string>
        {
            "stone_spear", "short_spear", "g_spear", "bone_glaive", "burnt_staff", "iron_staff", "grave_hook", "sampling_arm",
        };

        public bool IsWeapon => slot == EquipSlot.MainHand && damageMax > 0;
        public bool TwoHanded => IsWeapon && (ranged || range > 3.1f || TwoHandedIds.Contains(id));
        /// <summary>A one-handed weapon: the kind a Warrior with Dual Wield can carry in the off hand.</summary>
        public bool OneHanded => IsWeapon && !TwoHanded;

        public bool Stackable => stack > 1;
        public bool Equippable => slot != EquipSlot.None;
        /// <summary>The welcome kit's comfort snack (Beat 2): a Quest item you can still eat from the bag.</summary>
        public bool Edible => id == "warm_cookie" || id == "honey_nut_cake";
        public float Dps => damageMax > 0 ? (damageMin + damageMax) * 0.5f / Mathf.Max(0.5f, delay) : 0f;

        /// <summary>What a trader pays for one, in silver (100 silver is a gold). 0: nobody will buy it
        /// (quest things, curious objects). Gear by item level and rarity; materials and food a little.</summary>
        public int SellValue
        {
            get
            {
                if (kind == ItemKind.Quest || kind == ItemKind.Curious) return 0;
                if (!Equippable) return kind == ItemKind.Material ? 1 : kind == ItemKind.Placeable ? 6 : 3;
                int lv = Mathf.Max(1, itemLevel);
                int v = 4 + 3 * lv + lv * lv / 2;          // a level 1 common 7s, level 5 31s, level 10 84s
                if (ultra) v *= 12; else if (boss) v *= 6; else if (rare) v *= 4;
                if (light > 0) v += 6 * light;
                return v;
            }
        }

        public string StatLine()
        {
            var sb = new System.Text.StringBuilder();
            if (damageMax > 0) sb.Append($"{damageMin}-{damageMax} {(damageType == DamageType.Physical ? "" : damageType.ToString().ToLower() + " ")}damage, {delay:0.0} s{(ranged ? $", {range:0} m" : "")}. ");
            if (armour > 0) sb.Append($"Armour {armour}. ");
            if (light > 0) sb.Append($"Light +{light}. ");
            if (block > 0) sb.Append($"Block {block:P0}. ");
            if (resistShock > 0) sb.Append($"Shock resist {resistShock}. ");
            if (resistFire > 0) sb.Append($"Fire resist {resistFire}. ");
            if (resistPoison > 0) sb.Append($"Poison resist {resistPoison}. ");
            if (resistNanite > 0) sb.Append($"Nanite resist {resistNanite}. ");
            for (int i = 0; i < 6; i++) if (stats[i] != 0) sb.Append($"{(stats[i] > 0 ? "+" : "")}{stats[i]} {Stats.Names[i]}. ");
            return sb.ToString().Trim();
        }
    }

    /// <summary>
    /// The two sides of the bag (Bruce 12-22): Gear (anything you wear) and Materials (crafting stuff, food,
    /// batteries, kits, trinkets, quest things), 24 slots each. Slots are "bag0".. and "bagm0"..; numbers past
    /// the size are spill-over, used only by things that must never be lost to a full bag (Kept).
    /// </summary>
    public static class Bags
    {
        public const int GearSlots = 24, MaterialSlots = 24;
        const string GearKey = "bag", MaterialKey = "bagm";

        public static bool IsMaterial(ItemDef d) => !d.Equippable;
        public static int Size(bool materials) => materials ? MaterialSlots : GearSlots;
        public static string Slot(bool materials, int i) => (materials ? MaterialKey : GearKey) + i;
        public static string Name(bool materials) => materials ? "materials bag" : "gear bag";

        public static bool TryParse(string slot, out bool materials, out int i)
        {
            materials = false; i = -1;
            if (slot == null || !slot.StartsWith(GearKey)) return false;
            materials = slot.StartsWith(MaterialKey);
            return int.TryParse(slot.Substring((materials ? MaterialKey : GearKey).Length), out i) && i >= 0;
        }

        /// <summary>Always picked up, even with that side full: quest things, curious objects and rares.</summary>
        public static bool Kept(ItemDef d) => d.kind == ItemKind.Quest || d.kind == ItemKind.Curious || d.rare || d.boss || d.ultra;
    }

    /// <summary>Gold and silver (Bruce 12-14): one number of silver, 100 to the gold.</summary>
    public static class Money
    {
        public const int SilverPerGold = 100;

        /// <summary>"2g 15s", "40s", "3g".</summary>
        public static string Format(long silver)
        {
            if (silver <= 0) return "0s";
            long g = silver / SilverPerGold, s = silver % SilverPerGold;
            return g > 0 ? (s > 0 ? $"{g}g {s}s" : $"{g}g") : $"{s}s";
        }

        /// <summary>The same in words, for chat: "2 gold and 15 silver".</summary>
        public static string Words(long silver)
        {
            long g = silver / SilverPerGold, s = silver % SilverPerGold;
            if (g > 0 && s > 0) return $"{g} gold and {s} silver";
            return g > 0 ? $"{g} gold" : $"{s} silver";
        }
    }

    [Serializable]
    public struct ItemCount
    {
        public string item;
        public int count;
        public ItemCount(string item, int count) { this.item = item; this.count = count; }
    }
}
