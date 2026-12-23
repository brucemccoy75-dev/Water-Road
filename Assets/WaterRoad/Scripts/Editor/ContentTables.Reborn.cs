using System.Collections.Generic;
using WaterRoad.Data;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// The Reborn bank (levels 3 to 5; the dungeon under it is 6 to 9): the Reborn themselves in purple robes with red eyes, the bound
    /// skeletons some of them raise (Summon Corpse, from their level 4), the skeletons that walk the bank
    /// on their own, and what they carry. All of it is held to the curve: Water Road > Check Balance.
    /// Commons have plain names; the two rares come from the Stair Keeper (and, rarely, a warden).
    /// </summary>
    public static partial class ContentTables
    {
        static EnemyDef[] RebornEnemies(string dir)
        {
            // People who woke like anyone, banded together early and found they could do things nobody should.
            // Social 3 and lower aggression (Bruce 12-14, no crowd control yet): a Reborn fights alone or with
            // its pair and doesn't shout the street awake; kin within 6 m still join.
            var acolyte = E(dir, "reborn_acolyte", "Reborn acolyte", "reborn", EnemyShape.Robed, 0x6E3C94, 1f);
            acolyte.healthScale = 0.95f; acolyte.damageMin = 2; acolyte.damageMax = 6; acolyte.attackDelay = 2.5f; acolyte.armour = 8;
            acolyte.walkSpeed = 2.0f; acolyte.runSpeed = 5.4f; acolyte.behaviour = Tactic.Melee; acolyte.disposition = Disposition.Hostile;
            acolyte.aggression = 4; acolyte.courage = 7; acolyte.social = 3; acolyte.cunning = 6;
            acolyte.considerText = "A purple robe, a hood, and under it a face like anyone's, except for the eyes. They glow a dull red, and they do not blink as often as they should.";

            acolyte.model = "suit_robe";   // what they wear: RebornWear (Bruce 12-23)

            var adept = E(dir, "reborn_adept", "Reborn adept", "reborn", EnemyShape.Robed, 0x5C3082, 1f);
            adept.healthScale = 0.85f; adept.damageMin = 3; adept.damageMax = 6; adept.attackDelay = 2.8f; adept.armour = 6;
            adept.walkSpeed = 2.0f; adept.runSpeed = 5.2f; adept.behaviour = Tactic.Ranged; adept.rangedRange = 16f;
            adept.disposition = Disposition.Hostile; adept.damageType = DamageType.Fire;
            adept.aggression = 4; adept.courage = 6; adept.social = 3; adept.cunning = 8;
            adept.considerText = "Holds one hand out a little from the body, palm down, as if over a stove. The air above the palm wavers.";

            adept.model = "suit_robe";

            var warden = E(dir, "reborn_warden", "Reborn warden", "reborn", EnemyShape.Robed, 0x7E4A98, 1.08f);
            warden.healthScale = 1.1f; warden.damageMin = 3; warden.damageMax = 7; warden.attackDelay = 2.6f; warden.armour = 16;
            warden.walkSpeed = 2.1f; warden.runSpeed = 5.5f; warden.behaviour = Tactic.Melee; warden.disposition = Disposition.Hostile;
            warden.aggression = 5; warden.courage = 8; warden.social = 3; warden.cunning = 6; warden.canParry = true;
            warden.considerText = "Iron plates under the robe, and a heavy cleaver it holds like a tool it uses every day. It has died before. It did not mind.";

            warden.model = "suit_iron";

            // The named one at the stairs: a warden who never leaves the top step. A hard fight for one level 5.
            var keeper = E(dir, "reborn_keeper", "Reborn keeper", "reborn", EnemyShape.Robed, 0x47265E, 1.2f);
            keeper.healthScale = 2.4f; keeper.damageMin = 4; keeper.damageMax = 8; keeper.attackDelay = 2.8f; keeper.armour = 22;
            keeper.walkSpeed = 1.9f; keeper.runSpeed = 5.0f; keeper.behaviour = Tactic.Melee; keeper.disposition = Disposition.Hostile;
            keeper.aggression = 6; keeper.courage = 10; keeper.social = 9; keeper.cunning = 7; keeper.canParry = true; keeper.xpScale = 2.5f;
            keeper.immuneStun = true;
            keeper.considerText = "It stands at the head of the stairs and has not moved since you arrived. The red in its eyes is brighter than the others', and steadier.";

            keeper.model = "suit_iron";

            // The rare one (Bruce 12-23): now and then it stands where another of them should (NpcSpawner.rareEnemyId).
            // Bare hands, no armour, quicker than the rest, and worth a little more.
            var penitent = E(dir, "reborn_penitent", "Reborn penitent", "reborn", EnemyShape.Robed, 0x6B3594, 1.04f);
            penitent.healthScale = 1.15f; penitent.damageMin = 3; penitent.damageMax = 7; penitent.attackDelay = 2.2f; penitent.armour = 0;
            penitent.walkSpeed = 1.6f; penitent.runSpeed = 5.7f; penitent.behaviour = Tactic.Melee; penitent.disposition = Disposition.Hostile;
            penitent.aggression = 6; penitent.courage = 10; penitent.social = 2; penitent.cunning = 3; penitent.xpScale = 1.3f;
            penitent.model = "suit_bound";
            penitent.considerText = "No robe on this one. Purple rope is wound round its arms and chest and throat, and over its eyes, and some of the strands are lit from inside. The eyes burn through all the same. You cannot see where the rope ends, or who tied it.";

            // The glasshouse's people (Bruce 12-23): they look after the purple flowers, with a pruning hook.
            var botanist = E(dir, "reborn_botanist", "Reborn botanist", "reborn", EnemyShape.Robed, 0x5A6A3C, 1f);
            botanist.healthScale = 0.9f; botanist.damageMin = 2; botanist.damageMax = 6; botanist.attackDelay = 2.2f; botanist.armour = 6;
            botanist.walkSpeed = 1.7f; botanist.runSpeed = 5.2f; botanist.behaviour = Tactic.Melee; botanist.disposition = Disposition.Hostile;
            botanist.aggression = 4; botanist.courage = 7; botanist.social = 3; botanist.cunning = 6;
            botanist.model = "suit_robe";
            botanist.considerText = "Soil under the nails, a hooked knife for cuttings, and a robe stained green to the elbow. It was talking to the flowers. When you came in, they stopped listening to it and looked at you.";

            // The black pond's eels (Bruce 12-23): "low hp but bite fast". They come in threes to fives, so each bite is small.
            var screamer = E(dir, "screaming_eel", "screaming eel", "screamers", EnemyShape.Eel, 0x8A7AA0, 0.95f);
            screamer.healthScale = 0.22f; screamer.damageMin = 1; screamer.damageMax = 2; screamer.attackDelay = 1.0f; screamer.armour = 0;
            screamer.walkSpeed = 2.0f; screamer.runSpeed = 5.4f; screamer.behaviour = Tactic.Melee; screamer.disposition = Disposition.Hostile;
            screamer.aggression = 6; screamer.courage = 10; screamer.social = 6; screamer.cunning = 2; screamer.waterOnly = true; screamer.resistShock = -20;
            screamer.xpScale = 0.3f;
            screamer.considerText = "Thin as rope and all mouth. It lifts its head out of the black water and screams, high and human, and something answers it from below.";

            // Skeletons: the dead of this bank, walking. No blood to spill and no breath to stop; fire takes them.
            var skeleton = E(dir, "skeleton", "skeleton", "skeletons", EnemyShape.Skeleton, 0xDDD6C4, 1f);
            skeleton.healthScale = 0.85f; skeleton.damageMin = 2; skeleton.damageMax = 6; skeleton.attackDelay = 2.4f; skeleton.armour = 6;
            skeleton.walkSpeed = 1.5f; skeleton.runSpeed = 4.6f; skeleton.behaviour = Tactic.Melee; skeleton.disposition = Disposition.Hostile;
            skeleton.aggression = 6; skeleton.courage = 10; skeleton.social = 3; skeleton.cunning = 2;
            skeleton.immuneBleed = true; skeleton.immunePoison = true; skeleton.weakTo = DamageType.Fire;
            skeleton.model = "Skeleton_Town";   // the CGTrader model when it is there, else NpcVisual's own bones
            skeleton.considerText = "Clean bones, wired together by nothing at all. Two pinpricks of red where the eyes were. It turns its skull to follow you a moment before the rest of it turns.";

            var bound = E(dir, "bound_skeleton", "bound skeleton", "skeletons", EnemyShape.Skeleton, 0xC9C0AA, 0.92f);
            bound.healthScale = 0.55f; bound.damageMin = 1; bound.damageMax = 4; bound.attackDelay = 2.4f; bound.armour = 4;
            bound.walkSpeed = 2.0f; bound.runSpeed = 5.6f; bound.behaviour = Tactic.Melee; bound.disposition = Disposition.Hostile;
            bound.aggression = 7; bound.courage = 10; bound.social = 2; bound.cunning = 3; bound.xpScale = 0.4f;
            bound.immuneBleed = true; bound.immunePoison = true; bound.weakTo = DamageType.Fire;
            bound.model = "Skeleton_Bound";
            bound.considerText = "It walks a step behind one of the Reborn, the way a dog does. When its master looks at you, so does it.";

            return new[] { acolyte, adept, warden, keeper, penitent, botanist, screamer, skeleton, bound };
        }

        static partial void ItemsReborn()
        {
            // Commons: what the Reborn wear and carry. Plain names.
            Ar("purple_robe", "Purple robe", EquipSlot.Chest, 7, 0x4A2A5C, "Heavy purple cloth, well made, with no seam you can find. It smells faintly of hot iron.");
            Ar("purple_hood", "Purple hood", EquipSlot.Head, 3, 0x4A2A5C, "A deep hood. Pull it forward and the world narrows to a lit circle.");
            Ar("iron_bracers", "Iron bracers", EquipSlot.Arms, 3, 0x3E3B40, "Two cuffs of dark iron, each one piece. Warm when you put them on, and they stay warm.");
            I("iron_ring", "Iron ring", ItemKind.Armour, EquipSlot.Ring, 0x3E3B40, "A plain band of dark iron. Not cast, not forged: just a ring.").stats = S(str: 1);
            W("iron_cleaver", "Iron cleaver", 8, 14, 2.6f, 0x3E3B40, "A heavy square blade of the Reborn's iron. There is a weld bead down the spine that holds nothing together.");
            W("iron_staff", "Iron staff", 11, 19, 3.2f, 0x3E3B40, "A length of dark iron, warm at one end. The adepts carry them and rarely seem to need them.").range = 3.2f;

            // Rares: from the Stair Keeper.
            var hook = W("grave_hook", "Grave hook", 15, 26, 3.2f, 0x2A1834, "The Stair Keeper's weapon: a long iron hook for dragging things up from below. Whatever it dragged, it did not use the stairs.");
            hook.rare = true; hook.stats = S(str: 1, wis: 1); hook.range = 3.2f;
            var eye = I("ember_eye", "Ember eye", ItemKind.Armour, EquipSlot.Neck, 0xE0402A, "A bead of red glass on an iron chain. Wear it and the dark gets thinner at the edges, the way it must for them.");
            eye.rare = true; eye.stats = S(intel: 1, wis: 1, luck: 1);

            // More of what the bank wears (12-13 items pass). Leans Inventor: INT and WIS, and blades of the
            // Reborn's warm iron that burn (typed damage scales with INT, and the bank's skeletons hate fire).
            Ar("purple_trousers", "Purple trousers", EquipSlot.Legs, 5, 0x4A2A5C, "Purple cloth like the robes, with no seam. The knees are worn pale from kneeling on stone.");
            Ar("felt_boots", "Felt boots", EquipSlot.Feet, 3, 0x3B2A40, "Thick felt with soft soles. The Reborn make no sound on their own floors.");
            I("purple_sash", "Purple sash", ItemKind.Armour, EquipSlot.Waist, 0x5C3082, "A long purple sash, knotted the same way every time. Somebody taught them that knot.").stats = S(intel: 1);
            var knife = W("iron_knife", "Iron knife", 4, 7, 1.5f, 0x3E3B40, "One piece of dark iron, blade and grip together. The spine is warm, and what it cuts smokes a little.");
            knife.damageType = DamageType.Fire;
            Ar("iron_mitts", "Iron mitts", EquipSlot.Hands, 3, 0x3E3B40, "Iron gloves with no joints you can see, and yet the fingers bend. Sparks slide off them.").resistShock = 8;
            Ar("iron_disc", "Iron disc", EquipSlot.OffHand, 5, 0x3E3B40, "A round shield pressed from a single sheet. Knock on it and it rings far too long.").block = 0.15f;
            var bbow = W("bone_bow", "Bone bow", 6, 11, 2.8f, 0xDDD6C4, "Long bones bound with sinew. The string is not sinew, and nobody can say what it is.");
            bbow.ranged = true; bbow.range = 25f;
            I("dark_iron", "Dark iron scrap", ItemKind.Material, EquipSlot.None, 0x3E3B40, "Offcuts of the Reborn's iron, still warm. Nobody on the bank knows how to work it. Yet.", 20);
            I("purple_cloth", "Purple cloth", ItemKind.Material, EquipSlot.None, 0x4A2A5C, "A bolt end of seamless purple cloth. It will not fray, however you cut it.", 20);

            var plate = Ar("weldless_plate", "Weldless Plate", EquipSlot.Chest, 12, 0x2E2A33, "A breastplate with no rivet, seam or weld, as if it grew. The wardens wear theirs under the robe. This one has a name scratched inside: AUL.");
            plate.rare = true; plate.stats = S(con: 1, intel: 1);
            var key = I("keepers_key", "Keeper's Key", ItemKind.Armour, EquipSlot.Charm, 0x2A1834, "A heavy iron key with no teeth. It fits no lock on the bank. Somebody once asked who keeps the keeper.");
            key.rare = true; key.stats = S(intel: 1, wis: 1, luck: 1);
            I("sealed_box", "Sealed iron box", ItemKind.Curious, EquipSlot.None, 0x3E3B40,
                "A box of one piece of iron: no lid, no hinge, no seam. Something slides inside when you tilt it, soft, like paper. The Reborn keeper carried it as if it mattered.");
            var tea = I("bitter_tea", "Bitter tea", ItemKind.Ration, EquipSlot.None, 0x5A2E2A, "Leaves steeped dark in an iron cup. The Reborn drink it before they go below. For ten minutes the dark gets thinner, the way it must for them.", 5);
            tea.useEffect = "night_sight"; tea.useMagnitude = 1f; tea.useSeconds = 600;

            // The one thing the Reborn write down.
            I("stamped_tin", "Stamped tin", ItemKind.Curious, EquipSlot.None, 0x7A746F,
                "A sheet of iron thin as paper, stamped, not written: THE STONE GAVE YOU BACK. WE GIVE YOU MORE. On the back, scratched small in another hand: she was here before the first of us. she is here now. which one is she.");
        }

        static readonly Dictionary<string, int> RebornItemLevels = new Dictionary<string, int>
        {
            ["purple_robe"] = 4, ["purple_hood"] = 4, ["iron_bracers"] = 5, ["iron_ring"] = 4,
            ["iron_cleaver"] = 4, ["iron_staff"] = 5, ["grave_hook"] = 7, ["ember_eye"] = 7,
            ["purple_trousers"] = 4, ["felt_boots"] = 4, ["purple_sash"] = 4, ["iron_knife"] = 4, ["iron_mitts"] = 5,
            ["iron_disc"] = 5, ["bone_bow"] = 5, ["weldless_plate"] = 6, ["keepers_key"] = 7,
        };

        static void RebornLoot(EnemyDef e)
        {
            e.loot = e.id switch
            {
                "reborn_acolyte" => new[] { new LootEntry("bone", 0.3f), new LootEntry("copper_ore", 0.2f), new LootEntry("purple_cloth", 0.2f), new LootEntry("purple_robe", 0.06f),
                    new LootEntry("purple_hood", 0.07f), new LootEntry("purple_trousers", 0.06f), new LootEntry("felt_boots", 0.06f), new LootEntry("iron_knife", 0.05f),
                    new LootEntry("iron_ring", 0.04f), new LootEntry("iron_cleaver", 0.05f, 1, 1, 4), new LootEntry("rusty_sword", 0.04f, 1, 1, 4), new LootEntry("stamped_tin", 0.05f) },
                "reborn_adept" => new[] { new LootEntry("copper_ore", 0.2f), new LootEntry("purple_cloth", 0.2f), new LootEntry("iron_staff", 0.07f), new LootEntry("purple_robe", 0.06f),
                    new LootEntry("purple_hood", 0.06f), new LootEntry("purple_trousers", 0.05f), new LootEntry("purple_sash", 0.06f), new LootEntry("iron_ring", 0.05f),
                    new LootEntry("bitter_tea", 0.05f), new LootEntry("stamped_tin", 0.06f) },
                "reborn_warden" => new[] { new LootEntry("copper_ore", 0.25f), new LootEntry("dark_iron", 0.25f), new LootEntry("iron_cleaver", 0.08f), new LootEntry("iron_bracers", 0.07f),
                    new LootEntry("iron_mitts", 0.07f), new LootEntry("iron_disc", 0.06f), new LootEntry("purple_robe", 0.06f), new LootEntry("iron_ring", 0.05f),
                    new LootEntry("ember_eye", 0.01f, 1, 1, 5), new LootEntry("weldless_plate", 0.01f, 1, 1, 5), new LootEntry("stamped_tin", 0.05f) },
                "reborn_keeper" => new[] { new LootEntry("iron_bracers", 0.5f), new LootEntry("purple_robe", 0.4f), new LootEntry("iron_cleaver", 0.3f),
                    new LootEntry("keepers_key", 0.15f), new LootEntry("sealed_box", 0.25f), new LootEntry("dark_iron", 0.6f, 1, 3) },
                "reborn_penitent" => new[] { new LootEntry("purple_cloth", 0.5f, 1, 2), new LootEntry("dark_iron", 0.3f), new LootEntry("purple_sash", 0.12f), new LootEntry("iron_bracers", 0.08f),
                    new LootEntry("iron_ring", 0.08f), new LootEntry("bitter_tea", 0.1f), new LootEntry("stamped_tin", 0.12f), new LootEntry("ember_eye", 0.02f, 1, 1, 5) },
                "reborn_botanist" => new[] { new LootEntry("purple_cloth", 0.2f), new LootEntry("bitter_tea", 0.15f, 1, 2), new LootEntry("iron_knife", 0.1f), new LootEntry("purple_hood", 0.06f),
                    new LootEntry("purple_robe", 0.05f), new LootEntry("purple_sash", 0.06f), new LootEntry("felt_boots", 0.06f), new LootEntry("iron_ring", 0.04f), new LootEntry("stamped_tin", 0.05f) },
                "screaming_eel" => new[] { new LootEntry("eel_organ", 0.2f) },
                "skeleton" => new[] { new LootEntry("bone", 0.7f, 1, 2), new LootEntry("rusty_bar", 0.05f), new LootEntry("bone_ring", 0.04f),
                    new LootEntry("bone_bracers", 0.04f), new LootEntry("bone_talisman", 0.03f), new LootEntry("bone_bow", 0.05f), new LootEntry("iron_knife", 0.03f),
                    new LootEntry("rusty_sword", 0.04f, 1, 1, 4) },
                "bound_skeleton" => new[] { new LootEntry("bone", 0.4f) },
                _ => e.loot,
            };
        }
    }
}
