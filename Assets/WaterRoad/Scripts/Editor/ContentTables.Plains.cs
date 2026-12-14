using WaterRoad.Data;

namespace WaterRoad.EditorTools
{
    /// <summary>What Greg keeps (2 or 3 of these, need or greed, and a small chance of an ultra rare), and what his Chosen wear.</summary>
    public static partial class ContentTables
    {
        static partial void ItemsPlains()
        {
            var arm = W("sampling_arm", "Sampling arm", 19, 31, 3.0f, 0x2B2D33, "Greg's weapon: a jointed arm of architect metal prised out of the broken stone's wreck. It still twitches toward living things.");
            arm.rare = true; arm.boss = true; arm.damageType = DamageType.Shock; arm.stats = S(str: 2, intel: 2);
            var plate = Ar("architect_plate", "Architect plate", EquipSlot.Chest, 22, 0x2B2D33, "A curved panel from the wreck round the broken stone, which Greg wore strapped to his chest. Seamless. Warm.");
            plate.rare = true; plate.boss = true; plate.stats = S(con: 3); plate.resistNanite = 15;
            var lens = I("warden_lens", "Dark lens", ItemKind.Armour, EquipSlot.Charm, 0x5FE3E0, "A lens Greg kept on a cord and called the stone's eye. Dark now. Sometimes it lights for a moment when you're not looking at it.");
            lens.rare = true; lens.boss = true; lens.stats = S(intel: 2, wis: 3);
            var band = I("null_band", "Null band", ItemKind.Armour, EquipSlot.Ring, 0x5D6673, "A ring of no metal you know. Your pulse is quieter with it on.");
            band.rare = true; band.boss = true; band.stats = S(con: 2, luck: 2); band.resistNanite = 10;
            var greaves = Ar("lattice_greaves", "Lattice greaves", EquipSlot.Legs, 14, 0x3A3F46, "Leg plates woven from architect wire. They flex with you, a little ahead of you.");
            greaves.rare = true; greaves.boss = true; greaves.stats = S(con: 2, dex: 2);

            // Greg's own, added 12-13: warrior gear, and two ultra rares (GameServer.Greg.cs rolls them).
            var banner = Ar("chosen_banner", "Chosen Banner", EquipSlot.Back, 4, 0x8A5A3A, "The rag Greg's bandits rally to, worn as a cloak. Every one of them has bled on it, and every one of them came back.");
            banner.itemLevel = 12; banner.rare = true; banner.boss = true; banner.stats = S(str: 2, con: 2);
            var helm = Ar("creed_helm", "Creed Helm", EquipSlot.Head, 9, 0x5D6673, "A pot helm beaten out of salvage, with the creed scratched round the brim: TAKE. KEEP. COME BACK.");
            helm.itemLevel = 12; helm.rare = true; helm.boss = true; helm.stats = S(str: 2, con: 2);
            var fists = Ar("takers_fists", "Taker's Fists", EquipSlot.Hands, 7, 0x3A3F46, "Heavy gloves plated over the knuckles with architect metal. Greg never knocked.");
            fists.itemLevel = 12; fists.rare = true; fists.boss = true; fists.stats = S(str: 3, dex: 1);
            var splinter = W("the_splinter", "The Splinter", 18, 30, 2.2f, 0x2B2D33, "A long shard of the broken stone itself, its glyphs dead, bound to a grip of wire. It is the only thing on the river that has ever cut a monolith. Greg made sure of that.");
            splinter.itemLevel = 12; splinter.rare = true; splinter.ultra = true; splinter.stats = S(str: 4, con: 2);
            var tally = I("gregs_tally", "Greg's Tally", ItemKind.Armour, EquipSlot.Ring, 0x8C8A82, "A thick steel ring notched all the way round, then again over the notches, and again. One notch a death. He stopped counting. The ring did not.");
            tally.itemLevel = 12; tally.rare = true; tally.ultra = true; tally.stats = S(str: 3, con: 3, luck: 1);

            // Greg's camp (the Chosen, levels 6 to 10): plain warrior gear, STR and CON.
            var hood = Ar("chain_hood", "Chain hood", EquipSlot.Head, 5, 0x5D6673, "A hood of welded chain links, too many of them the wrong size.");
            hood.itemLevel = 8; hood.stats = S(str: 1);
            var vest = Ar("scrap_vest", "Scrap plate vest", EquipSlot.Chest, 13, 0x5D6673, "Salvage plates bolted to a canvas vest. Loud, heavy, and it works.");
            vest.itemLevel = 9; vest.stats = S(con: 1);
            var bracers = Ar("riveted_bracers", "Riveted bracers", EquipSlot.Arms, 3, 0x8C8A82, "Two strips of steel riveted round the forearms.");
            bracers.itemLevel = 7; bracers.stats = S(str: 1);
            var gloves = Ar("padded_gloves", "Padded gloves", EquipSlot.Hands, 4, 0x6B4A32, "Thick gloves stuffed with reed. Good for holding on.");
            gloves.itemLevel = 8; gloves.stats = S(con: 1);
            var trousers = Ar("plated_trousers", "Plated trousers", EquipSlot.Legs, 9, 0x5D6673, "Canvas trousers with steel plates sewn over the thighs and shins.");
            trousers.itemLevel = 9; trousers.stats = S(con: 1);
            var toes = Ar("steel_toe_boots", "Steel-toe boots", EquipSlot.Feet, 5, 0x3A3F46, "Work boots with steel in the toes. Kicks like a mule.");
            toes.itemLevel = 9; toes.stats = S(str: 1);
            var door = Ar("door_shield", "Door shield", EquipSlot.OffHand, 7, 0x8C8A82, "The door of something with wheels, handle and all.");
            door.itemLevel = 9; door.block = 0.18f; door.stats = S(con: 1);
            var club = W("spiked_club", "Spiked club", 13, 23, 3.2f, 0x6B4A32, "A heavy club driven full of nails.");
            club.itemLevel = 8; club.stats = S(str: 1);
            var xbow = W("heavy_crossbow", "Heavy crossbow", 12, 20, 3.4f, 0x5D6673, "A crossbow with a steel spring for a bow. Slow to load, and it hits hard.");
            xbow.itemLevel = 9; xbow.ranged = true; xbow.range = 25f;
            var wbelt = I("wide_belt", "Wide belt", ItemKind.Armour, EquipSlot.Waist, 0x6B4A32, "A wide leather belt, the kind lifters wear.");
            wbelt.itemLevel = 8; wbelt.stats = S(str: 1, con: 1);
            var nut = I("nut_ring", "Nut ring", ItemKind.Armour, EquipSlot.Ring, 0x8C8A82, "A big steel nut, worn as a ring. Half of Greg's bandits wear one.");
            nut.itemLevel = 9; nut.stats = S(str: 1, con: 1);
        }
    }
}
