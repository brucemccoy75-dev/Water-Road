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

        public bool Stackable => stack > 1;
        public bool Equippable => slot != EquipSlot.None;
        public float Dps => damageMax > 0 ? (damageMin + damageMax) * 0.5f / Mathf.Max(0.5f, delay) : 0f;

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

    [Serializable]
    public struct ItemCount
    {
        public string item;
        public int count;
        public ItemCount(string item, int count) { this.item = item; this.count = count; }
    }
}
