using System.Collections.Generic;
using System.IO;
using UnityEngine;
using WaterRoad.Data;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// Items, recipes and loot. Every equippable item has an item level (where a player can first get
    /// it) and is held to the budget in Balance (docs/BALANCE.md): Water Road > Check Balance.
    /// Commons have plain names (cloth pants, leather boots); only rares get names of their own.
    /// </summary>
    public static partial class ContentTables
    {
        static string itemDir;
        static readonly List<ItemDef> items = new List<ItemDef>();

        static ItemDef I(string id, string name, ItemKind kind, EquipSlot slot, int color, string desc, int stack = 1)
        {
            Directory.CreateDirectory(itemDir + "/Items");
            var i = GameDataBuilder.Asset<ItemDef>($"{itemDir}/Items/{id}.asset");
            i.id = id; i.displayName = name; i.kind = kind; i.slot = slot; i.color = Hex(color); i.description = desc; i.stack = stack;
            i.damageMin = i.damageMax = 0; i.armour = 0; i.block = 0; i.stats = default; i.rare = false; i.ranged = false;
            i.resistShock = i.resistFire = i.resistPoison = i.resistNanite = 0; i.itemLevel = 0; i.boss = false; i.ultra = false; i.crafted = false; i.useEffect = null; i.special = null; i.startsQuest = null; i.light = 0;
            i.damageType = DamageType.Physical; i.range = 2.8f; i.delay = 2.6f;
            items.Add(i);
            return i;
        }

        static ItemDef W(string id, string name, int min, int max, float delay, int color, string desc)
        {
            var w = I(id, name, ItemKind.Weapon, EquipSlot.MainHand, color, desc);
            w.damageMin = min; w.damageMax = max; w.delay = delay;
            return w;
        }

        static ItemDef Ar(string id, string name, EquipSlot slot, int armour, int color, string desc)
        {
            var a = I(id, name, ItemKind.Armour, slot, color, desc);
            a.armour = armour;
            return a;
        }

        static Stats S(int str = 0, int con = 0, int dex = 0, int intel = 0, int wis = 0, int luck = 0) =>
            new Stats { STR = str, CON = con, DEX = dex, INT = intel, WIS = wis, LUCK = luck };

        public static ItemDef[] Items(string dir)
        {
            itemDir = dir;
            items.Clear();

            // Materials
            I("wood", "Driftwood", ItemKind.Material, EquipSlot.None, 0x6B4A32, "Bleached branches the river leaves on its banks. Always the same few shapes.", 20);
            I("stone", "Flint stone", ItemKind.Material, EquipSlot.None, 0x8C8A82, "A fist of grey flint that splits clean.", 20);
            I("reeds", "Reeds", ItemKind.Material, EquipSlot.None, 0x8FA07A, "Long reeds from the river's edge. Good for cord, mats and thatch.", 20);
            I("copper_ore", "Copper ore", ItemKind.Material, EquipSlot.None, 0xB87333, "Green-streaked ore from the mountain foot.", 20);
            I("salvage", "Salvage", ItemKind.Material, EquipSlot.None, 0x5D6673, "Smooth, seamless pieces of something that was never made by hands. Found at the far edge of the Plains.", 20);
            I("boar_hide", "Boar hide", ItemKind.Material, EquipSlot.None, 0x7A5A40, "Bristly and thick.", 20);
            I("wolf_pelt", "Wolf pelt", ItemKind.Material, EquipSlot.None, 0x7A7E80, "Warm, grey, and still smells of the den.", 20);
            I("rabbit_fur", "Rabbit fur", ItemKind.Material, EquipSlot.None, 0x9A8468, "Soft and thin. It would line a hood or a pair of gloves.", 20);
            I("deer_hide", "Deer hide", ItemKind.Material, EquipSlot.None, 0x8A6A4A, "Light, supple hide. Good leather, if someone knew how.", 20);
            I("bear_pelt", "Bear pelt", ItemKind.Material, EquipSlot.None, 0x5A4030, "Heavy enough to sleep under. It took a lot to get it off its owner.", 20);
            I("bone", "Bone", ItemKind.Material, EquipSlot.None, 0xDDE3DC, "Clean bone. Everything out here is clean, somehow.", 20);
            I("eel_organ", "Eel organ", ItemKind.Material, EquipSlot.None, 0x3E7C7A, "It still tingles when you hold it.", 20);
            I("charcoal", "Charcoal", ItemKind.Material, EquipSlot.None, 0x2B2D33, "Black and light, from an old fire in the Charcoal Clearing. Nobody remembers lighting it.", 20);
            I("lantern_moss", "Lantern moss", ItemKind.Material, EquipSlot.None, 0x7FD0B0, "A rare moss that glows faintly after dark. It only grows in one glade in the south woods.", 20);
            I("stalker_hide", "Stalker hide", ItemKind.Material, EquipSlot.None, 0xB59A5A, "Tawny and supple, the colour of the grass.", 20);

            // Consumables
            var rxp = I("ration_xp", "XP ration", ItemKind.Ration, EquipSlot.None, 0x5FE3E0, "A dawn ration from a monolith: +25% experience for 30 minutes.", 5);
            rxp.useEffect = "ration_xp"; rxp.useMagnitude = 0.25f; rxp.useSeconds = 1800;
            var rsp = I("ration_speed", "Speed ration", ItemKind.Ration, EquipSlot.None, 0x5FE3E0, "A dawn ration from a monolith: +15% move speed for 30 minutes.", 5);
            rsp.useEffect = "ration_speed"; rsp.useMagnitude = 0.15f; rsp.useSeconds = 1800;
            var rrc = I("ration_recovery", "Recovery ration", ItemKind.Ration, EquipSlot.None, 0x5FE3E0, "A dawn ration from a monolith: +50% health and energy regeneration for 30 minutes.", 5);
            rrc.useEffect = "ration_recovery"; rrc.useMagnitude = 0.5f; rrc.useSeconds = 1800;
            var cell = I("eel_cell", "Eel cell", ItemKind.Battery, EquipSlot.None, 0x3E7C7A, "An eel organ wired to copper. Restores 20% energy.", 10);
            cell.useEffect = "battery"; cell.useMagnitude = 0.2f;
            var bat = I("battery", "Battery", ItemKind.Battery, EquipSlot.None, 0x3A3F46, "Copper and salvage. Restores 35% energy.", 10);
            bat.useEffect = "battery"; bat.useMagnitude = 0.35f;
            var lean = I("lean_to", "Lean-to kit", ItemKind.Placeable, EquipSlot.None, 0x6B4A32, "Put up a lean-to for 10 minutes. Sitting under it heals and restores like a monolith (but nothing stops enemies coming in).", 3);
            lean.useEffect = "lean_to"; lean.useSeconds = 600;
            var braced = I("braced_wall", "Copper-braced wall", ItemKind.Placeable, EquipSlot.None, 0xB87333, "A wall section braced with copper. Stands for 45 seconds; enemies must go around.", 3);
            braced.useEffect = "braced_wall"; braced.useSeconds = 45;

            // Weapons (main hand). Bare hands are 3-7 every 2.4 s.
            W("sharpened_stick", "Sharpened stick", 4, 8, 2.4f, 0x6B4A32, "A driftwood branch scraped to a point.");
            W("rusty_bar", "Iron bar", 5, 10, 2.6f, 0x8A5A3A, "A length of iron, pitted with rust. Iron? Here?");
            W("flint_hatchet", "Flint hatchet", 5, 9, 2.6f, 0x8C8A82, "Flint lashed to driftwood with reed cord.");
            var spear = W("stone_spear", "Stone spear", 7, 13, 2.8f, 0x8C8A82, "A long reach and a flint head.");
            spear.range = 3.4f;
            W("rusty_sword", "Old sword", 8, 15, 2.6f, 0x8A5A3A, "Someone, somewhere, made this on purpose.");
            var axe = W("copper_axe", "Copper axe", 10, 17, 2.6f, 0xB87333, "Soft metal, but sharp, and it rings when it hits.");
            var baton = W("copper_baton", "Wire baton", 7, 12, 2.4f, 0xB87333, "Wire wound round a battery. Hits with a shock; Husks hate it.");
            baton.damageType = DamageType.Shock;
            var club = W("wolf_tooth_club", "Wolf-tooth club", 12, 21, 2.8f, 0xDDE3DC, "The Den Mother's teeth set in heavy wood. It feels hungry.");
            club.rare = true; club.stats = S(str: 2);
            W("raider_machete", "Machete", 10, 17, 2.6f, 0x8C8A82, "A broad blade with a taped grip.");
            W("bone_glaive", "Bone glaive", 12, 21, 3.0f, 0xDDE3DC, "A long blade of bone on a pole. Nobody you know made it.").range = 3.4f;
            var fang = W("stalker_fang", "Stalker-fang knife", 12, 20, 2.2f, 0xB59A5A, "Quick and quiet. It always seems to find the gap.");
            fang.rare = true; fang.stats = S(dex: 2, luck: 1);
            var bow = W("hunting_bow", "Short bow", 9, 16, 3.0f, 0x6B4A32, "A bow one of Greg's people carried. Shoots from 25 m.");
            bow.ranged = true; bow.range = 25f;

            // Off hand
            var bark = Ar("bark_shield", "Bark shield", EquipSlot.OffHand, 4, 0x6B4A32, "Layers of bark and hide on a driftwood frame.");
            bark.block = 0.12f;
            var buckler = Ar("raider_buckler", "Metal buckler", EquipSlot.OffHand, 6, 0x8C8A82, "A hubcap, or something that wants to be one.");
            buckler.block = 0.15f;

            // Armour
            // The dawn pile: what a greeter hands every new arrival. Plain cloth, nobody's seen it arrive.
            Ar("cloth_shirt", "Cloth shirt", EquipSlot.Chest, 4, 0xC9BFA8, "Plain undyed cloth, folded, your size. There is a pile of them by the stone every dawn.");
            Ar("cloth_pants", "Cloth pants", EquipSlot.Legs, 3, 0xC9BFA8, "Plain undyed cloth with a drawstring. Everybody starts in a pair.");
            Ar("cloth_wraps", "Cloth wraps", EquipSlot.Feet, 1, 0xC9BFA8, "Strips of cloth to bind round your feet. Better than the stones.");
            Ar("hide_cap", "Hide cap", EquipSlot.Head, 3, 0x7A5A40, "Boar hide, stitched with reed.");
            var mask = Ar("welding_mask", "Welding mask", EquipSlot.Head, 4, 0x3A3F46, "Salvage and smoked glass. Sparks don't scare you.");
            mask.resistShock = 12;
            Ar("fur_wrap", "Fur wrap", EquipSlot.Chest, 6, 0x7A7E80, "Wolf pelts over the shoulders.");
            Ar("work_jacket", "Canvas jacket", EquipSlot.Chest, 9, 0x5D6673, "Canvas, with a name tag torn off.").stats = S(con: 1);
            Ar("stalker_vest", "Hide vest", EquipSlot.Chest, 10, 0xB59A5A, "Supple, quiet, tough.").stats = S(dex: 1);
            Ar("bone_bracers", "Bone bracers", EquipSlot.Arms, 2, 0xDDE3DC, "Rib bones bound in rows.").stats = S(con: 1);
            Ar("hide_wraps", "Hide wraps", EquipSlot.Hands, 2, 0x7A5A40, "Strips of hide round the knuckles.");
            Ar("work_gloves", "Leather gloves", EquipSlot.Hands, 3, 0x8A5A3A, "Leather gloves, worn soft.").stats = S(dex: 1);
            var gaunt = Ar("galvanic_gauntlets", "Coil gloves", EquipSlot.Hands, 3, 0xB87333, "Copper coils over the wrist. Your fingers hum.");
            gaunt.stats = S(intel: 2); gaunt.resistShock = 15;
            Ar("hide_leggings", "Hide leggings", EquipSlot.Legs, 4, 0x7A5A40, "Boar hide, a bit stiff.");
            Ar("cargo_pants", "Canvas pants", EquipSlot.Legs, 6, 0x5D6673, "So many pockets. All empty.");
            Ar("reed_sandals", "Reed sandals", EquipSlot.Feet, 2, 0x8FA07A, "Woven reed soles.");
            Ar("boots", "Leather boots", EquipSlot.Feet, 4, 0x3A3F46, "Real boots, laced, your size. Whose?").stats = S(dex: 1);
            Ar("reed_cloak", "Reed cloak", EquipSlot.Back, 2, 0x8FA07A, "Sheds rain. Not that it ever rains.").stats = S(wis: 1);

            // Hidden slots
            var tal = I("bone_talisman", "Bone necklace", ItemKind.Armour, EquipSlot.Neck, 0xDDE3DC, "A carved knuckle bone on sinew.");
            tal.stats = S(luck: 1);
            var tags = I("dog_tags", "Dog tags", ItemKind.Armour, EquipSlot.Neck, 0x8C8A82, "Stamped with a name that is almost yours.");
            tags.rare = true; tags.stats = S(con: 1, wis: 1, luck: 1);
            I("wire_ring", "Copper ring", ItemKind.Armour, EquipSlot.Ring, 0xB87333, "Copper wire twisted tight.").stats = S(intel: 1);
            I("bone_ring", "Bone ring", ItemKind.Armour, EquipSlot.Ring, 0xDDE3DC, "Cut from a single knuckle.").stats = S(str: 1);
            I("rope_belt", "Rope belt", ItemKind.Armour, EquipSlot.Waist, 0x8FA07A, "Plaited reed. Holds things.").stats = S(con: 1);

            ItemsMore();
            SetItemLevels();
            return items.ToArray();
        }

        static partial void ItemsMore();

        /// <summary>
        /// Where a player can first get each equippable item: the level of the enemy that drops it, or
        /// the level its crafting rank becomes affordable (rank r costs r points, a point a level, so
        /// rank 1 at level 1, rank 2 at 3, rank 3 at 6, rank 4 at 10). The budget follows this number.
        /// </summary>
        static readonly Dictionary<string, int> ItemLevels = new Dictionary<string, int>
        {
            // Main hand
            ["sharpened_stick"] = 1, ["flint_hatchet"] = 1, ["rusty_bar"] = 2, ["stone_spear"] = 3, ["copper_baton"] = 3,
            ["rusty_sword"] = 4, ["copper_axe"] = 6, ["wolf_tooth_club"] = 6, ["raider_machete"] = 6, ["hunting_bow"] = 6,
            ["bone_glaive"] = 7, ["stalker_fang"] = 8, ["sampling_arm"] = 12,
            // Off hand and armour
            ["bark_shield"] = 3, ["raider_buckler"] = 6, ["hide_cap"] = 1, ["welding_mask"] = 6, ["fur_wrap"] = 3,
            ["work_jacket"] = 6, ["stalker_vest"] = 6, ["architect_plate"] = 12, ["bone_bracers"] = 3, ["hide_wraps"] = 1,
            ["work_gloves"] = 6, ["galvanic_gauntlets"] = 6, ["hide_leggings"] = 3, ["cargo_pants"] = 6, ["lattice_greaves"] = 12,
            ["reed_sandals"] = 1, ["boots"] = 6, ["reed_cloak"] = 1, ["cloth_shirt"] = 1, ["cloth_pants"] = 1, ["cloth_wraps"] = 1,
            // Rings, neck, waist, charm
            ["bone_talisman"] = 3, ["dog_tags"] = 6, ["wire_ring"] = 1, ["bone_ring"] = 3, ["rope_belt"] = 6,
            ["warden_lens"] = 12, ["null_band"] = 12,
        };

        static void SetItemLevels()
        {
            foreach (ItemDef i in items)
                if (i.Equippable && (ItemLevels.TryGetValue(i.id, out int lv) || RebornItemLevels.TryGetValue(i.id, out lv) || BanditItemLevels.TryGetValue(i.id, out lv))) i.itemLevel = lv;
        }

        static readonly List<RecipeDef> recipes = new List<RecipeDef>();

        static void R(string expertise, int rank, string output, int count, params (string item, int n)[] inputs)
        {
            Directory.CreateDirectory(itemDir + "/Recipes");
            var r = GameDataBuilder.Asset<RecipeDef>($"{itemDir}/Recipes/{output}.asset");
            r.id = output; r.expertise = expertise; r.rank = rank; r.output = output; r.count = count;
            r.inputs = System.Array.ConvertAll(inputs, x => new ItemCount(x.item, x.n));
            recipes.Add(r);
            ItemDef made = items.Find(x => x.id == output);
            if (made != null) { made.crafted = true; UnityEditor.EditorUtility.SetDirty(made); }
        }

        public static RecipeDef[] Recipes(string dir)
        {
            itemDir = dir;
            recipes.Clear();
            // Building
            R("building", 1, "sharpened_stick", 1, ("wood", 2));
            R("building", 1, "flint_hatchet", 1, ("wood", 2), ("stone", 2), ("reeds", 1));
            R("building", 1, "hide_cap", 1, ("boar_hide", 2), ("reeds", 1));
            R("building", 1, "hide_wraps", 1, ("boar_hide", 1), ("reeds", 2));
            R("building", 1, "reed_cloak", 1, ("reeds", 5));
            R("building", 1, "reed_sandals", 1, ("reeds", 3));
            R("building", 2, "stone_spear", 1, ("wood", 3), ("stone", 2), ("reeds", 2));
            R("building", 2, "bark_shield", 1, ("wood", 4), ("boar_hide", 1));
            R("building", 2, "hide_leggings", 1, ("boar_hide", 3), ("reeds", 1));
            R("building", 2, "fur_wrap", 1, ("wolf_pelt", 3), ("reeds", 1));
            R("building", 2, "bone_bracers", 1, ("bone", 3), ("reeds", 1));
            R("building", 2, "lean_to", 1, ("wood", 5), ("reeds", 4));
            R("building", 3, "copper_axe", 1, ("wood", 2), ("copper_ore", 3), ("stone", 1));
            R("building", 3, "braced_wall", 1, ("wood", 4), ("stone", 3), ("copper_ore", 2));
            R("building", 3, "stalker_vest", 1, ("stalker_hide", 3), ("bone", 2));
            R("building", 3, "rope_belt", 1, ("reeds", 6), ("bone", 1));
            // Electronics
            R("electronics", 1, "eel_cell", 1, ("eel_organ", 1), ("copper_ore", 1));
            R("electronics", 1, "battery", 2, ("copper_ore", 1), ("salvage", 1));
            R("electronics", 1, "wire_ring", 1, ("copper_ore", 2));
            R("electronics", 2, "copper_baton", 1, ("wood", 1), ("copper_ore", 2), ("eel_cell", 1));
            R("electronics", 2, "welding_mask", 1, ("salvage", 2), ("copper_ore", 1));
            R("electronics", 3, "galvanic_gauntlets", 1, ("salvage", 3), ("copper_ore", 3), ("battery", 1));
            return recipes.ToArray();
        }

        /// <summary>Who drops what. Gear is mostly from enemies; crafting fills the gaps.</summary>
        public static void Loot(EnemyDef[] enemies)
        {
            foreach (EnemyDef e in enemies)
            {
                e.loot = e.id switch
                {
                    "feral_boar" => new[] { new LootEntry("boar_hide", 0.7f), new LootEntry("bone", 0.3f), new LootEntry("rusty_bar", 0.08f, 1, 1, 2),
                        new LootEntry("rusty_sword", 0.04f, 1, 1, 4), new LootEntry("hide_wraps", 0.03f), new LootEntry("bone_ring", 0.02f, 1, 1, 3) },
                    "grey_wolf" => new[] { new LootEntry("wolf_pelt", 0.6f), new LootEntry("bone", 0.4f), new LootEntry("bone_talisman", 0.04f), new LootEntry("carved_bone", 0.04f),
                        new LootEntry("rusty_bar", 0.05f), new LootEntry("rusty_sword", 0.04f, 1, 1, 4), new LootEntry("fur_wrap", 0.03f, 1, 1, 4) },
                    "rabbit" => new[] { new LootEntry("rabbit_fur", 0.7f), new LootEntry("bone", 0.2f) },
                    "deer" => new[] { new LootEntry("deer_hide", 0.7f), new LootEntry("bone", 0.4f), new LootEntry("carved_bone", 0.02f), new LootEntry("hide_wraps", 0.03f) },
                    "brown_bear" => new[] { new LootEntry("bear_pelt", 0.8f), new LootEntry("bone", 0.6f, 1, 2), new LootEntry("bone_talisman", 0.06f),
                        new LootEntry("fur_wrap", 0.05f), new LootEntry("bone_ring", 0.04f) },
                    "river_eel" => new[] { new LootEntry("eel_organ", 0.7f), new LootEntry("copper_ore", 0.1f) },
                    "hollow_mother" => new[] { new LootEntry("eel_organ", 1f, 3, 5), new LootEntry("lantern_moss", 0.6f, 1, 2), new LootEntry("bone_talisman", 0.3f), new LootEntry("bone_glaive", 0.12f) },
                    "raider" => new[] { new LootEntry("salvage", 0.3f), new LootEntry("copper_ore", 0.25f), new LootEntry("raider_machete", 0.07f),
                        new LootEntry("rusty_sword", 0.08f), new LootEntry("work_jacket", 0.07f), new LootEntry("work_gloves", 0.07f),
                        new LootEntry("cargo_pants", 0.07f), new LootEntry("boots", 0.07f), new LootEntry("raider_buckler", 0.06f),
                        new LootEntry("riveted_bracers", 0.05f), new LootEntry("chain_hood", 0.05f, 1, 1, 8), new LootEntry("padded_gloves", 0.05f, 1, 1, 8),
                        new LootEntry("spiked_club", 0.05f, 1, 1, 8), new LootEntry("wide_belt", 0.04f, 1, 1, 8), new LootEntry("scrap_vest", 0.04f, 1, 1, 9),
                        new LootEntry("plated_trousers", 0.04f, 1, 1, 9), new LootEntry("steel_toe_boots", 0.04f, 1, 1, 9), new LootEntry("door_shield", 0.04f, 1, 1, 9),
                        new LootEntry("nut_ring", 0.03f, 1, 1, 9), new LootEntry("bone_glaive", 0.03f, 1, 1, 8), new LootEntry("dog_tags", 0.015f) },
                    "raider_archer" => new[] { new LootEntry("salvage", 0.3f), new LootEntry("hunting_bow", 0.08f), new LootEntry("reeds", 0.4f, 1, 3),
                        new LootEntry("work_gloves", 0.06f), new LootEntry("boots", 0.06f), new LootEntry("heavy_crossbow", 0.05f, 1, 1, 9),
                        new LootEntry("chain_hood", 0.04f, 1, 1, 8), new LootEntry("nut_ring", 0.03f, 1, 1, 9), new LootEntry("dog_tags", 0.015f) },
                    "plains_stalker" => new[] { new LootEntry("stalker_hide", 0.6f), new LootEntry("bone", 0.5f), new LootEntry("stalker_fang", 0.03f) },
                    "husk" => new[] { new LootEntry("salvage", 0.5f, 1, 2), new LootEntry("welding_mask", 0.04f), new LootEntry("copper_ore", 0.2f) },
                    _ => DungeonLoot(e.id) ?? e.loot,
                };
                RebornLoot(e);
                BanditLoot(e);
            }
        }
    }
}
