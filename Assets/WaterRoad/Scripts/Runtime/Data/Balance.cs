using System.Collections.Generic;
using UnityEngine;

namespace WaterRoad.Data
{
    /// <summary>
    /// The power curve for levels 1 to 50 and the item budget (docs/BALANCE.md). One place for the
    /// numbers: combat, health and XP read the curve from here, and the balance check (Water Road >
    /// Check Balance, and the EditMode test) measures every item against the budget.
    /// Target: an even-level solo fight takes 15 to 21 s at every level, and the enemy would need
    /// about 3.5 times that to kill you.
    /// </summary>
    public static class Balance
    {
        // ---- The curve ----

        /// <summary>Enemy health at a level, for health scale 1: 28 x (1 + 0.45(L-1) + 0.017(L-1)^2).</summary>
        public static float NpcHealthFactor(int level) { int x = level - 1; return 1f + 0.45f * x + 0.017f * x * x; }

        /// <summary>Enemy damage multiplier: 1 + 0.2(L-1) + 0.006(L-1)^2.</summary>
        public static float NpcDamageScale(int level) { int x = level - 1; return 1f + 0.2f * x + 0.006f * x * x; }

        /// <summary>Player damage multiplier from level alone: 1 + 0.08(L-1). Stats add on top.</summary>
        public static float PlayerLevelScale(int level) => 1f + 0.08f * (level - 1);

        /// <summary>
        /// A stat's bonus over 10, worth less as you level: (stat - 10) / (1 + (L-1)/20). A point is
        /// worth half as much at level 21 and a third at 41, so dodge and crit caps stay out of reach.
        /// </summary>
        public static float EffectiveStat(int stat, int level) => (stat - 10) / (1f + (level - 1) / 20f);

        /// <summary>Player health: 60 + 15(L-1) + 0.2(L-1)^2 + (5 + 0.5(L-1)) per effective CON.</summary>
        public static int PlayerHealth(int level, int con)
        {
            int x = level - 1;
            float hp = 60f + 15f * x + 0.2f * x * x + (5f + 0.5f * x) * EffectiveStat(con, level);
            return Mathf.Max(20, Mathf.RoundToInt(hp));
        }

        /// <summary>XP for a white-con kill: 10 x level, +6% per level past 10 (levels 1 to 10 unchanged).</summary>
        public static float KillXpBase(int enemyLevel) => 10f * enemyLevel * (1f + 0.06f * Mathf.Max(0, enemyLevel - 10));

        // ---- The item budget ----

        public const float RareFactor = 1.25f;       // a rare drop beats an on-level common by 25%
        public const float BossFactor = 1.3f;        // a boss's drops by 30%
        public const float RangedFactor = 0.8f;      // a bow's damage per second
        public const float RareArmourFactor = 1.3f;
        public const float UltraFactor = 1.5f;       // an ultra rare (a few per boss, a few % a kill) beats a common by 50%
        public const int UltraExtraStats = 2;        // and carries 2 stat points over the rare budget
        public const float Tolerance = 0.2f;         // fixed-stat items may sit 20% either side

        /// <summary>Weapon damage per second (average roll / delay) for an on-level common: 2.5 + 0.42(L-1).</summary>
        public static float WeaponDps(int itemLevel) => 2.5f + 0.42f * (itemLevel - 1);

        /// <summary>Armour of a full on-level common set: 13 + 4L (keeps mitigation near 25% against an even enemy).</summary>
        public static float SetArmour(int itemLevel) => 13f + 4f * itemLevel;

        /// <summary>Each armour slot's share of the set.</summary>
        public static float SlotShare(EquipSlot slot) => slot switch
        {
            EquipSlot.Chest => 0.26f,
            EquipSlot.Legs => 0.18f,
            EquipSlot.Head => 0.12f,
            EquipSlot.OffHand => 0.15f,      // shields also block
            EquipSlot.Feet => 0.10f,
            EquipSlot.Hands => 0.09f,
            EquipSlot.Arms => 0.08f,
            EquipSlot.Back => 0.05f,
            _ => 0f,
        };

        /// <summary>Slots that carry stats only (no armour or damage), which get a bigger stat budget.</summary>
        public static bool StatOnlySlot(EquipSlot slot) =>
            slot == EquipSlot.Neck || slot == EquipSlot.Ring || slot == EquipSlot.Waist || slot == EquipSlot.Charm || slot == EquipSlot.Implant;

        /// <summary>Stat points an item may carry. Every 8 points of resist count as 1.</summary>
        public static int StatBudget(EquipSlot slot, int itemLevel, bool rare) => StatOnlySlot(slot)
            ? (rare ? 2 + itemLevel / 4 : 1 + itemLevel / 6)
            : (rare ? 1 + itemLevel / 4 : itemLevel / 6);

        /// <summary>An item's stat budget. Crafts from rank 3 up (item level 6+) get the rare budget: crafting them is the reward.</summary>
        public static int StatBudget(ItemDef i) => StatBudget(i.slot, i.itemLevel, i.rare || i.ultra || (i.crafted && i.itemLevel >= 6))
            + (i.ultra ? UltraExtraStats : 0);

        public static int StatPoints(ItemDef i)
        {
            int n = 0;
            for (int k = 0; k < 6; k++) n += Mathf.Abs(i.stats[k]);
            return n + (i.resistShock + i.resistFire + i.resistPoison + i.resistNanite) / 8;
        }

        /// <summary>The DPS or armour this item should have, or 0 if neither applies.</summary>
        public static float Budget(ItemDef i)
        {
            float rareF = i.ultra ? UltraFactor : i.rare ? (i.boss ? BossFactor : RareFactor) : 1f;
            if (i.kind == ItemKind.Weapon) return WeaponDps(i.itemLevel) * rareF * (i.ranged ? RangedFactor : 1f);
            float share = SlotShare(i.slot);
            if (share > 0f) return SetArmour(i.itemLevel) * share * (i.ultra ? UltraFactor : i.rare ? RareArmourFactor : 1f);
            return 0f;
        }

        /// <summary>How far the item's DPS or armour sits from budget (+0.25 = 25% over). 0 when no budget applies.</summary>
        public static float Deviation(ItemDef i)
        {
            float b = Budget(i);
            if (b <= 0f) return 0f;
            float have = i.kind == ItemKind.Weapon ? i.Dps : i.armour;
            return have / b - 1f;
        }

        /// <summary>
        /// Everything wrong with one item against the budget, empty if it is fine. Armour budgets
        /// under 3 points are not checked (a point either way is already 50%).
        /// </summary>
        public static List<string> Check(ItemDef i)
        {
            var issues = new List<string>();
            if (!i.Equippable) return issues;
            if (i.itemLevel < 1) { issues.Add($"{i.id}: no item level"); return issues; }
            float b = Budget(i), dev = Deviation(i);
            bool weapon = i.kind == ItemKind.Weapon;
            if (b > 0f && (weapon || b >= 3f) && Mathf.Abs(dev) > Tolerance)
                issues.Add($"{i.id}: {(weapon ? $"{i.Dps:0.00} DPS" : $"armour {i.armour}")} is {dev:+0%;-0%} against a budget of {b:0.0} at item level {i.itemLevel}");
            int sb = StatBudget(i);
            int sp = StatPoints(i);
            if (sp > sb + 1) issues.Add($"{i.id}: {sp} stat points against a budget of {sb} at item level {i.itemLevel}");
            return issues;
        }

        /// <summary>One line per equippable item, for the balance report.</summary>
        public static string Line(ItemDef i)
        {
            string have = i.kind == ItemKind.Weapon ? $"{i.Dps:0.00} DPS" : i.armour > 0 ? $"armour {i.armour}" : "stats only";
            float b = Budget(i);
            string vs = b > 0f ? $" vs {b:0.0} ({Deviation(i):+0%;-0%})" : "";
            return $"L{i.itemLevel,-2} {i.slot,-8} {i.displayName}{(i.ultra ? " (ultra rare)" : i.rare ? " (rare)" : "")}: {have}{vs}, stats {StatPoints(i)}/{StatBudget(i)}";
        }
    }
}
