using System.Collections.Generic;
using UnityEngine;
using WaterRoad.Combat;
using WaterRoad.Data;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// Greg's Bandits (Bruce 12-14): his people are rogues now, with spears and knives, low health, a lot of
    /// damage, and a knife in the back if you let one behind you. Greg feeds them from stores nobody else on
    /// the river has (tinned meat, biscuit, real coffee), and their loot carries it. Also the Light slot's
    /// three lights: the welcome kit's dim candle, the bandits' torches and the Reborn's glass orbs.
    /// </summary>
    public static partial class ContentTables
    {
        static partial void ItemsBandits()
        {
            // ---- Lights (EquipSlot.Light: GearVisual carries the light, ItemDef.light is how strong) ----
            var candle = I("dim_candle", "Dim candle", ItemKind.Armour, EquipSlot.Light, 0xE8D9A8,
                "A stub of candle in a tin cup with a handle. It lights your feet and not much more. Light +1.");
            candle.light = 1;
            var torch = I("torch", "Torch", ItemKind.Armour, EquipSlot.Light, 0xC9733A,
                "A pitch-soaked torch, the kind Greg's people carry. Nobody knows where they get the pitch. Light +2.");
            torch.light = 2;
            var orb = I("glass_orb", "Glass orb", ItemKind.Armour, EquipSlot.Light, 0xB9A6E8,
                "A ball of dark glass the size of a fist with a cold light inside it that never flickers. The Reborn carry them below. Light +3.");
            orb.light = 3;

            // ---- Bandit weapons: spears and knives ----
            var spear = W("short_spear", "Short spear", 11, 20, 2.8f, 0x8C8A82, "A steel spearhead on an ash shaft, made, not found. Where is Greg getting steel?");
            spear.range = 3.2f; spear.stats = S(dex: 1);
            var knife = W("long_knife", "Long knife", 6, 10, 1.6f, 0x5D6673, "A long thin knife with a guard, good for one thing. The bandits wear them at the back of the belt.");
            knife.stats = S(dex: 1);
            var sash = I("bandit_sash", "Red sash", ItemKind.Armour, EquipSlot.Waist, 0xA8322A, "A red cloth sash. All of Greg's people wear one, knotted on the left.");
            sash.stats = S(dex: 1, luck: 1);
            var hood = Ar("bandit_hood", "Cloth mask", EquipSlot.Head, 4, 0x3A3F46, "A dark cloth hood with eye holes. Nobody has seen a bandit's face and wanted to again.");
            hood.stats = S(dex: 1);

            // ---- Greg's rare: the G-Spear (his own roll, GameServer.Greg.cs) ----
            var g = W("g_spear", "G-Spear", 21, 35, 3.0f, 0x5FE3E0, "Greg's spear: a steel shaft wound with copper, a cell in the butt, and a blade that snaps blue when it touches anything. He built it himself. Nobody else on the river could have.");
            g.range = 3.2f; g.rare = true; g.boss = true; g.damageType = DamageType.Shock; g.stats = S(str: 1, dex: 1, intel: 2);

            // ---- Greg's stores (bandit loot): small buffs for ten minutes ----
            Food("tinned_meat", "Tinned meat", 0xA85A3A, "A tin of meat with no label. Opened with a knife. Eating it: you hit 8% harder for 10 minutes.", EffectIds.FoodAttack, 0.08f);
            Food("hard_biscuit", "Hard biscuit", 0xC9A86A, "A square of ship's biscuit, hard as a roof tile. Eating it: your armour counts 10% more for 10 minutes.", EffectIds.FoodDefence, 0.10f);
            Food("black_coffee", "Black coffee", 0x3A2A20, "A stoppered flask of black coffee. Nothing on the river grows coffee. Drinking it: you move 8% faster for 10 minutes.", EffectIds.FoodSpeed, 0.08f);
            Food("small_beer", "Small beer", 0xC9A040, "A clay bottle of thin beer. Drinking it: health and energy come back 20% faster for 10 minutes.", EffectIds.FoodRecovery, 0.2f);
        }

        static void Food(string id, string name, int color, string desc, string effect, float magnitude)
        {
            var f = I(id, name, ItemKind.Ration, EquipSlot.None, color, desc, 5);
            f.useEffect = effect; f.useMagnitude = magnitude; f.useSeconds = 600;
        }

        static readonly Dictionary<string, int> BanditItemLevels = new Dictionary<string, int>
        {
            ["dim_candle"] = 1, ["glass_orb"] = 4, ["torch"] = 7,
            ["short_spear"] = 8, ["long_knife"] = 7, ["bandit_sash"] = 8, ["bandit_hood"] = 7, ["g_spear"] = 12,
        };

        /// <summary>Greg's two Commanders: they fight beside him in his tent, and their backstab is the fight.</summary>
        static EnemyDef[] BanditEnemies(string dir)
        {
            var cmd = E(dir, "bandit_commander", "bandit commander", "raiders", EnemyShape.Humanoid, 0x5A2A24, 1.1f);
            cmd.healthScale = 3.2f; cmd.damageMin = 5; cmd.damageMax = 9; cmd.attackDelay = 2.2f; cmd.armour = 26;
            cmd.walkSpeed = 2.2f; cmd.runSpeed = 6.0f; cmd.behaviour = Tactic.Melee; cmd.disposition = Disposition.Hostile;
            cmd.aggression = 5; cmd.courage = 10; cmd.social = 0; cmd.cunning = 9; cmd.canParry = true; cmd.xpScale = 2.5f;
            cmd.backstab = 1.6f;   // 2.6x from behind (bandits 1.8x): keep them in front of you, or put them down first
            cmd.considerText = "One of Greg's two Commanders. Quiet, patient, and always drifting toward your back. Do not let it get there.";
            return new[] { cmd };
        }

        static readonly LootEntry[] BanditStores =
        {
            new LootEntry("tinned_meat", 0.10f), new LootEntry("hard_biscuit", 0.10f), new LootEntry("black_coffee", 0.08f), new LootEntry("small_beer", 0.10f),
        };

        static void BanditLoot(EnemyDef e)
        {
            var extra = new List<LootEntry>();
            switch (e.id)
            {
                case "raider":
                    extra.AddRange(BanditStores);
                    extra.Add(new LootEntry("torch", 0.05f));
                    extra.Add(new LootEntry("long_knife", 0.05f, 1, 1, 7));
                    extra.Add(new LootEntry("short_spear", 0.04f, 1, 1, 8));
                    extra.Add(new LootEntry("bandit_hood", 0.04f, 1, 1, 7));
                    extra.Add(new LootEntry("bandit_sash", 0.03f, 1, 1, 8));
                    break;
                case "raider_archer":
                    extra.AddRange(BanditStores);
                    extra.Add(new LootEntry("torch", 0.05f));
                    extra.Add(new LootEntry("short_spear", 0.05f, 1, 1, 8));
                    extra.Add(new LootEntry("bandit_sash", 0.03f, 1, 1, 8));
                    break;
                case "bandit_commander":
                    e.loot = new[]
                    {
                        new LootEntry("tinned_meat", 0.5f, 1, 2), new LootEntry("black_coffee", 0.4f, 1, 2), new LootEntry("small_beer", 0.4f, 1, 2), new LootEntry("hard_biscuit", 0.4f, 1, 2),
                        new LootEntry("torch", 0.3f), new LootEntry("long_knife", 0.2f), new LootEntry("short_spear", 0.2f), new LootEntry("bandit_sash", 0.15f),
                        new LootEntry("scrap_vest", 0.1f), new LootEntry("plated_trousers", 0.1f), new LootEntry("steel_toe_boots", 0.1f),
                    };
                    return;
                case "reborn_acolyte": extra.Add(new LootEntry("glass_orb", 0.02f)); break;
                case "reborn_adept": extra.Add(new LootEntry("glass_orb", 0.04f)); break;
                case "reborn_warden": extra.Add(new LootEntry("glass_orb", 0.04f)); break;
                case "reborn_penitent": extra.Add(new LootEntry("glass_orb", 0.06f)); break;
                case "reborn_keeper": extra.Add(new LootEntry("glass_orb", 0.25f)); break;
                // Under the hill (Bruce 12-14: two clears of floor 1 and no light). The dead down there carried
                // torches for the dark; the readers and shades hold the Reborn's cold glass. About one light a floor.
                case "bone_minion": extra.Add(new LootEntry("torch", 0.06f)); break;
                case "bone_guard": extra.Add(new LootEntry("torch", 0.07f)); break;
                case "bone_archer": extra.Add(new LootEntry("torch", 0.06f)); break;
                case "bone_mage": extra.Add(new LootEntry("glass_orb", 0.05f)); extra.Add(new LootEntry("torch", 0.04f)); break;
                case "bone_reader": extra.Add(new LootEntry("glass_orb", 0.06f)); break;
                case "pale_shade": extra.Add(new LootEntry("glass_orb", 0.06f)); break;
                case "reborn_surgeon": extra.Add(new LootEntry("glass_orb", 0.06f)); extra.Add(new LootEntry("torch", 0.05f)); break;
                case "librarian": extra.Add(new LootEntry("torch", 0.5f)); break;
                case "skeleton": extra.Add(new LootEntry("torch", 0.03f)); break;
                default: return;
            }
            var all = new List<LootEntry>(e.loot ?? System.Array.Empty<LootEntry>());
            all.AddRange(extra);
            e.loot = all.ToArray();
        }
    }
}
