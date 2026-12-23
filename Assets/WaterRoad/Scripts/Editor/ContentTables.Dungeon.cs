using WaterRoad.Data;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// The Reborn dungeon under the hill (GameServer.Dungeon.cs): its dead, its people, the Librarian,
    /// Ezra, and what they leave. Floors: the Cellars 6-7, the Stacks 7-8 (the Librarian 9), the
    /// Basement 8-9 (Ezra 10). Commons have plain names; only the two bosses' rares are named.
    /// Skeleton bodies are KayKit's CC0 skeletons (Resources/Dungeon, made by Build World).
    /// </summary>
    public static partial class ContentTables
    {
        static EnemyDef Skel(string dir, string id, string name, string model, int color)
        {
            var e = E(dir, id, name, "skeletons", EnemyShape.Humanoid, color, 1f);
            e.model = model; e.talkForms = null; e.risesFromFloor = false;
            e.immunePoison = true; e.immuneBleed = true; e.resistPoison = 0; e.resistShock = 0; e.resistFire = 0; e.resistNanite = 0;
            e.disposition = Disposition.Hostile; e.aggression = 4; e.courage = 10; e.social = 2; e.cunning = 2;   // notice you at 12 m; only a neighbour joins
            e.walkSpeed = 1.5f; e.runSpeed = 4.4f; e.canParry = false; e.xpScale = 1f; e.weakTo = DamageType.Physical;
            return e;
        }

        public static EnemyDef[] DungeonEnemies(string dir)
        {
            var minion = Skel(dir, "bone_minion", "risen skeleton", "Skeleton_Minion", 0xD9D2BC);
            minion.healthScale = 0.9f; minion.damageMin = 2; minion.damageMax = 6; minion.attackDelay = 2.4f; minion.armour = 10;
            minion.behaviour = Tactic.Melee; minion.risesFromFloor = true;
            minion.considerText = "Old bones, held together by nothing you can see. It turns its head toward you a moment before the rest of it follows.";

            var guard = Skel(dir, "bone_guard", "skeleton guard", "Skeleton_Warrior", 0xC9C1A8);
            guard.healthScale = 1.25f; guard.damageMin = 3; guard.damageMax = 7; guard.attackDelay = 2.8f; guard.armour = 26;
            guard.behaviour = Tactic.Melee; guard.canParry = true; guard.risesFromFloor = true;
            guard.considerText = "Somebody's armour, still being worn. Whoever was inside it is mostly gone.";

            var archer = Skel(dir, "bone_archer", "skeleton archer", "Skeleton_Rogue", 0xCFC7AE);
            archer.healthScale = 0.85f; archer.damageMin = 3; archer.damageMax = 6; archer.attackDelay = 2.8f; archer.armour = 10;
            archer.behaviour = Tactic.Ranged; archer.rangedRange = 18f; archer.cunning = 6; archer.risesFromFloor = true;
            archer.considerText = "It draws and looses with no breath to hold. Its hands remember what its head forgot.";

            var mage = Skel(dir, "bone_mage", "skeleton mage", "Skeleton_Mage", 0xBDB59C);
            mage.healthScale = 0.8f; mage.damageMin = 3; mage.damageMax = 7; mage.attackDelay = 3.0f; mage.armour = 6;
            mage.behaviour = Tactic.Ranged; mage.rangedRange = 16f; mage.damageType = DamageType.Fire; mage.resistFire = 30; mage.cunning = 7;
            mage.considerText = "A skeleton in a rotten hat, with a staff that burns cold at the tip. The Reborn taught it one trick.";

            var reader = Skel(dir, "bone_reader", "bound reader", "Skeleton_Bare", 0xA89F86);
            reader.healthScale = 0.9f; reader.damageMin = 2; reader.damageMax = 6; reader.attackDelay = 2.4f; reader.armour = 8;
            reader.behaviour = Tactic.Melee; reader.risesFromFloor = true;
            reader.considerText = "It was sitting at a reading desk, holding a book open, a moment ago. It has kept its place with one finger.";

            var shade = E(dir, "pale_shade", "pale shade", "shades", EnemyShape.Humanoid, 0xB8C8D6, 1f);
            shade.model = "shade"; shade.talkForms = null; shade.risesFromFloor = false;
            shade.healthScale = 0.8f; shade.damageMin = 3; shade.damageMax = 7; shade.attackDelay = 2.4f; shade.armour = 0;
            shade.damageType = DamageType.Nanite; shade.walkSpeed = 1.3f; shade.runSpeed = 4.6f; shade.behaviour = Tactic.Melee;
            shade.disposition = Disposition.Hostile; shade.aggression = 4; shade.courage = 10; shade.social = 0; shade.cunning = 3;
            shade.immuneRoot = true; shade.immuneSlow = true; shade.immunePoison = true; shade.immuneBleed = true; shade.resistNanite = 40; shade.weakTo = DamageType.Shock;
            shade.considerText = "Someone caught halfway between dying and waking. You can see the wall through them. They can see you, and they want to be somewhere.";

            var rat = E(dir, "cellar_rat", "cellar rat", "rats", EnemyShape.Wolf, 0x4A4540, 1.3f);
            rat.model = "rat"; rat.talkForms = null; rat.risesFromFloor = false;
            rat.healthScale = 0.45f; rat.damageMin = 1; rat.damageMax = 4; rat.attackDelay = 1.8f; rat.armour = 0; rat.xpScale = 0.5f;
            rat.walkSpeed = 1.8f; rat.runSpeed = 5.2f; rat.behaviour = Tactic.Melee; rat.disposition = Disposition.Hostile;
            rat.aggression = 3; rat.courage = 4; rat.social = 2; rat.cunning = 5;
            rat.considerText = "Fat and bold, and not afraid of the dark or of you. They eat well down here. Better not to think about what.";

            var surgeon = E(dir, "reborn_surgeon", "Reborn surgeon", "reborn", EnemyShape.Robed, 0x4A2E5C, 1f);
            surgeon.model = "suit_robe"; surgeon.talkForms = null; surgeon.risesFromFloor = false;
            surgeon.healthScale = 1.1f; surgeon.damageMin = 3; surgeon.damageMax = 7; surgeon.attackDelay = 2.6f; surgeon.armour = 14;
            surgeon.walkSpeed = 2.0f; surgeon.runSpeed = 5.2f; surgeon.behaviour = Tactic.Melee; surgeon.disposition = Disposition.Hostile;
            surgeon.aggression = 4; surgeon.courage = 7; surgeon.social = 3; surgeon.cunning = 6; surgeon.canParry = true;
            surgeon.considerText = "One of the Reborn, sleeves rolled to the elbow, red eyes calm. Somebody who woke on the bank like you did, and found work down here that needs steady hands.";

            // The Librarian: a man, Reborn, who keeps the stacks (GameServer.Dungeon.cs). Level 9, a small group.
            var lib = E(dir, "librarian", "the Librarian", "reborn", EnemyShape.Robed, 0x5A4A6A, 1.1f);
            lib.model = "suit_robe"; lib.talkForms = null; lib.risesFromFloor = false;
            lib.healthScale = 6f; lib.damageMin = 3; lib.damageMax = 7; lib.attackDelay = 2.8f; lib.armour = 22; lib.xpScale = 4f;
            lib.walkSpeed = 1.6f; lib.runSpeed = 3.8f; lib.behaviour = Tactic.Melee; lib.disposition = Disposition.Hostile;
            lib.aggression = 3; lib.courage = 10; lib.social = 0; lib.cunning = 6; lib.canParry = true;
            lib.immuneStun = true; lib.immuneRoot = true; lib.resistNanite = 20;
            lib.considerText = "A thin man in a purple robe gone grey at the cuffs, with ink on his fingers and red light in his eyes. He has read everything down here twice and thinks you are probably going to touch something.";

            // Ezra: the Reborn's prophet, and the cat in the basement. Level 10, a full group. Four bodies.
            var ezra = E(dir, "ezra", "Ezra", "ezra", EnemyShape.Humanoid, 0x3B224A, 1f);
            ezra.model = null; ezra.talkForms = "cat,woman"; ezra.risesFromFloor = false;
            ezra.healthScale = 24f; ezra.damageMin = 4; ezra.damageMax = 9; ezra.attackDelay = 2.6f; ezra.armour = 30; ezra.xpScale = 8f;
            ezra.walkSpeed = 1.6f; ezra.runSpeed = 3.8f; ezra.behaviour = Tactic.Melee; ezra.disposition = Disposition.Hostile;
            ezra.aggression = 0; ezra.courage = 10; ezra.social = 0; ezra.cunning = 6; ezra.canParry = false;
            ezra.immuneStun = true; ezra.immuneRoot = true; ezra.immunePoison = true; ezra.immuneBleed = true; ezra.immuneSlow = false;
            ezra.resistNanite = 40; ezra.resistShock = 0; ezra.weakTo = DamageType.Physical;
            ezra.considerText = "Whatever you are looking at, it is looking back, and it is not worried.";

            return new[] { minion, guard, archer, mage, reader, shade, rat, surgeon, lib, ezra };
        }

        static void ItemsDungeon()
        {
            // Read with Examine: the Librarian's list, and the books his stacks are full of.
            I("phrase_list", "Phrase list", ItemKind.Curious, EquipSlot.None, 0xDDD2B0,
                "A sheet of good paper in the Librarian's small, careful hand, headed DOORS. Most lines are crossed out. What is left:\n" +
                "\"Open up.\" (the iron door past the stacks)\n\"Let the river in.\" (?)\n\"Rest now.\" (the long room. Do NOT say this to the long room.)\n\"Who keeps the keeper?\" (upstairs. Never worked.)\n" +
                "At the bottom, smaller: They are not passwords. The doors are listening for a voice that means it.");
            I("hint_book_stones", "Damp book", ItemKind.Curious, EquipSlot.None, 0x5A4632,
                "Notes on the stones, in several hands. Every stone takes anyone; a stone a people holds still takes you, and you wake among them. The broken stone under the north mountains does not hum like the others. In the margin, in red: \"It hums for one man. Break the man's hold and it is only a stone.\"");
            I("hint_book_river", "Swollen ledger", ItemKind.Curious, EquipSlot.None, 0x4A3A2A,
                "A ledger of arrivals. Names and eras at first, then only tally marks, thousands of them. On the last page: \"The river has a source. Everyone who went up it to look woke at a stone we know, except one, and he left us a word: captain.\"");
            I("hint_book_ezra", "Book with a cracked spine", ItemKind.Curious, EquipSlot.None, 0x3B2A4A,
                "A Reborn's diary. \"The prophet keeps a cat. Nobody has seen the prophet and the cat in one room. Brother Aul swears he saw the cat in the basement and the prophet on the stair at the same moment. Brother Aul has been moved to the lab.\"");
            I("hint_book_lab", "Stained notebook", ItemKind.Curious, EquipSlot.None, 0x4A3A3A,
                "Lab notes. \"Between dying and waking there are some seconds when a person is nowhere. If you are quick, you can catch them there, and they do not go on to the stone.\" Underlined: \"She showed us how. She did not show us why it works. Do not ask her why it works.\"");
            I("hint_book_eyes", "Prayer book", ItemKind.Curious, EquipSlot.None, 0x3B224A,
                "A Reborn prayer book, thin. \"The gift of night sight is the first gift. It glows; do not be ashamed. We are not to look into each other's eyes in the dark. We are not to ask who else can see what we see.\"");

            // Commons from the dead and the Reborn below (plain names).
            var mace = W("rusted_mace", "Rusted mace", 11, 19, 2.8f, 0x6E5A48, "A flanged iron mace, rusted brown. Still heavy where it counts.");
            mace.itemLevel = 8;
            var cap = Ar("iron_cap", "Iron cap", EquipSlot.Head, 5, 0x5D6673, "A plain iron cap, dented, with a leather lining that someone has replaced more than once.");
            cap.itemLevel = 7;
            var shirt = Ar("mail_shirt", "Mail shirt", EquipSlot.Chest, 12, 0x5D6673, "A shirt of iron rings, heavy and cold, mended with wire in three places.");
            shirt.itemLevel = 8; shirt.stats = S(con: 1);
            var greaves = Ar("iron_greaves", "Iron greaves", EquipSlot.Legs, 8, 0x5D6673, "Iron shin plates on leather straps.");
            greaves.itemLevel = 8;
            var boots = Ar("hobnail_boots", "Hobnail boots", EquipSlot.Feet, 4, 0x4A3A2A, "Boots with iron nails in the soles. Loud on stone.");
            boots.itemLevel = 7;
            var ring = I("tarnished_ring", "Tarnished ring", ItemKind.Armour, EquipSlot.Ring, 0x8C8A82, "A plain ring gone dark. It was somebody's.");
            ring.itemLevel = 8; ring.stats = S(str: 1, con: 1);

            // More from below (12-13 items pass). Leans Inventor: INT, WIS and DEX, and typed blades.
            var sleeves = Ar("mail_sleeves", "Mail sleeves", EquipSlot.Arms, 3, 0x5D6673, "Iron rings on padded sleeves. Someone's arms filled these for a long time.");
            sleeves.itemLevel = 7; sleeves.stats = S(wis: 1);
            var belt = I("tool_belt", "Tool belt", ItemKind.Armour, EquipSlot.Waist, 0x4A3A2A, "A leather belt with loops for tools that are not there. The loops are very small.");
            belt.itemLevel = 7; belt.stats = S(dex: 1, intel: 1);
            var obow = W("old_bow", "Old bow", 9, 15, 2.8f, 0x4A3A2A, "A yew bow gone dark with damp. It still pulls true.");
            obow.itemLevel = 7; obow.ranged = true; obow.range = 25f;
            var saw = W("bone_saw", "Bone saw", 7, 12, 2.0f, 0x8C8A82, "A short saw with very fine teeth, wiped very clean.");
            saw.itemLevel = 7; saw.stats = S(intel: 1);
            var gauntlets = Ar("iron_gauntlets", "Iron gauntlets", EquipSlot.Hands, 4, 0x5D6673, "Plated iron gloves, cold, with the knuckles worn bright.");
            gauntlets.itemLevel = 8; gauntlets.stats = S(dex: 1);
            var cloak = Ar("grey_cloak", "Grey cloak", EquipSlot.Back, 2, 0xB8C8D6, "Thin grey cloth that never quite dries. You can almost see through it.");
            cloak.itemLevel = 8; cloak.stats = S(wis: 1);
            var kite = Ar("iron_shield", "Iron shield", EquipSlot.OffHand, 7, 0x5D6673, "A heavy kite shield, its paint long gone. Somebody's mark was on it once.");
            kite.itemLevel = 8; kite.block = 0.15f;
            var staff = W("burnt_staff", "Burnt staff", 12, 22, 3.2f, 0x2B2D33, "A blackened staff, cold at the scorched tip. The skeleton mages hold it the way they were taught.");
            staff.itemLevel = 8; staff.damageType = DamageType.Fire; staff.range = 3.2f; staff.stats = S(intel: 1);

            // Rares from the middle floors, 1% each.
            var lancet = W("auls_lancet", "Aul's Lancet", 8, 14, 1.6f, 0x2B2D33, "A thin blade sharpened on both edges, initials scratched near the grip. Brother Aul was moved to the lab. This is what came back out.");
            lancet.itemLevel = 8; lancet.rare = true; lancet.damageType = DamageType.Nanite; lancet.stats = S(dex: 1, intel: 1, wis: 1);
            var bell = I("long_room_bell", "Long Room Bell", ItemKind.Armour, EquipSlot.Neck, 0xB8C8D6, "A small iron bell on a cord, its clapper wrapped in cloth. The shades drift toward it. Do not unwrap it in the long room.");
            bell.itemLevel = 8; bell.rare = true; bell.stats = S(wis: 2, luck: 1); bell.resistNanite = 8;

            // Ultra rares: a few percent from the bosses (GameServer.Dungeon.cs).
            var index = I("the_index", "The Index", ItemKind.Armour, EquipSlot.Charm, 0xC9B46A, "A slim book with no title, in the Librarian's hand. It lists every book in the stacks, and three that are not there yet.");
            index.itemLevel = 9; index.rare = true; index.ultra = true; index.stats = S(intel: 4, wis: 2);
            var rod = W("catching_rod", "The Catching Rod", 14, 24, 2.0f, 0x3B224A, "A black rod with a loop of the same stuff at the end, made for catching something that is between one place and another. It is very light. It does not feel empty.");
            rod.itemLevel = 10; rod.rare = true; rod.ultra = true; rod.damageType = DamageType.Nanite; rod.range = 3.2f; rod.stats = S(intel: 3, wis: 2);
            var eye = I("first_eye", "First Eye", ItemKind.Armour, EquipSlot.Neck, 0xE0402A, "A bead of red glass, deeper than the others, on a cord of grey felt. The first of them got their eyes from this. Wear it and you see the room as it is.");
            eye.itemLevel = 10; eye.rare = true; eye.ultra = true; eye.stats = S(intel: 2, wis: 3, luck: 1);

            // The Librarian's.
            var glass = I("reading_glass", "Reading Glass", ItemKind.Armour, EquipSlot.Charm, 0xC9B46A, "The Librarian's lens, on a cord. Through it the damp pages are almost dry.");
            glass.itemLevel = 9; glass.rare = true; glass.boss = true; glass.stats = S(intel: 2, wis: 2);
            var robe = Ar("archivist_robe", "Archivist's Robe", EquipSlot.Chest, 17, 0x5A4A6A, "Purple once, grey now, padded at the elbows from years of leaning on desks. There are pockets inside the pockets.");
            robe.itemLevel = 9; robe.rare = true; robe.boss = true; robe.stats = S(intel: 2, wis: 1);

            // Ezra's.
            var needle = W("ezra_needle", "Ezra's Needle", 12, 21, 2.0f, 0x2B2D33, "A long black needle she dropped when she stopped being stone. It is not metal and not glass, and it is always the temperature of your hand.");
            needle.itemLevel = 10; needle.rare = true; needle.boss = true; needle.damageType = DamageType.Nanite; needle.stats = S(dex: 2, intel: 1);
            var heart = I("stone_heart", "Stone Heart", ItemKind.Armour, EquipSlot.Charm, 0x6E6B66, "A fist of mossy stone from the golem's chest. Sometimes it is warm, and then it is not.");
            heart.itemLevel = 10; heart.rare = true; heart.boss = true; heart.stats = S(con: 3, wis: 1);
            var hood = Ar("watcher_hood", "Watcher's Hood", EquipSlot.Head, 8, 0x3B224A, "The hood of the empty robe. Inside it is darker than it should be.");
            hood.itemLevel = 10; hood.rare = true; hood.boss = true; hood.stats = S(wis: 2, intel: 1);
            var collar = I("grey_collar", "Grey Collar", ItemKind.Armour, EquipSlot.Neck, 0x5E5C58, "A cat's collar, grey felt, with a bell that does not ring. It fits you.");
            collar.itemLevel = 10; collar.rare = true; collar.boss = true; collar.stats = S(dex: 2, luck: 2);
        }

        /// <summary>Who drops what below the hill (the bosses' rares and the hint books are rolled by the server).</summary>
        static LootEntry[] DungeonLoot(string id) => id switch
        {
            "bone_minion" => new[] { new LootEntry("bone", 0.5f), new LootEntry("rusted_mace", 0.03f), new LootEntry("tarnished_ring", 0.02f) },
            "bone_guard" => new[] { new LootEntry("bone", 0.4f), new LootEntry("dark_iron", 0.2f), new LootEntry("iron_cap", 0.06f), new LootEntry("mail_shirt", 0.05f),
                new LootEntry("iron_greaves", 0.05f), new LootEntry("rusted_mace", 0.05f), new LootEntry("mail_sleeves", 0.05f), new LootEntry("iron_gauntlets", 0.05f),
                new LootEntry("iron_shield", 0.04f) },
            "bone_archer" => new[] { new LootEntry("bone", 0.4f), new LootEntry("hobnail_boots", 0.05f), new LootEntry("old_bow", 0.06f), new LootEntry("reeds", 0.2f, 1, 2) },
            "bone_mage" => new[] { new LootEntry("bone", 0.4f), new LootEntry("tarnished_ring", 0.05f), new LootEntry("burnt_staff", 0.06f), new LootEntry("hint_book_stones", 0.03f) },
            "bone_reader" => new[] { new LootEntry("bone", 0.3f), new LootEntry("hint_book_river", 0.05f), new LootEntry("hint_book_eyes", 0.05f) },
            "pale_shade" => new[] { new LootEntry("hint_book_lab", 0.04f), new LootEntry("grey_cloak", 0.06f), new LootEntry("long_room_bell", 0.01f) },
            "cellar_rat" => new[] { new LootEntry("bone", 0.2f) },
            "reborn_surgeon" => new[] { new LootEntry("salvage", 0.2f), new LootEntry("dark_iron", 0.2f), new LootEntry("iron_cap", 0.04f), new LootEntry("mail_shirt", 0.04f),
                new LootEntry("hobnail_boots", 0.05f), new LootEntry("tool_belt", 0.05f), new LootEntry("bone_saw", 0.05f), new LootEntry("bitter_tea", 0.05f),
                new LootEntry("auls_lancet", 0.01f), new LootEntry("hint_book_lab", 0.06f), new LootEntry("hint_book_ezra", 0.03f) },
            "librarian" => new[] { new LootEntry("bone", 1f) },
            _ => null,
        };
    }
}
