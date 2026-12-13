using System.Collections.Generic;
using WaterRoad.Data;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// The Reborn bank (levels 3 to 7): the Reborn themselves in purple robes with red eyes, the bound
    /// skeletons some of them raise (Summon Corpse, from their level 4), the skeletons that walk the bank
    /// on their own, and what they carry. All of it is held to the curve: Water Road > Check Balance.
    /// Commons have plain names; the two rares come from the Stair Keeper (and, rarely, a warden).
    /// </summary>
    public static partial class ContentTables
    {
        static EnemyDef[] RebornEnemies(string dir)
        {
            // People who woke like anyone, banded together early and found they could do things nobody should.
            var acolyte = E(dir, "reborn_acolyte", "Reborn acolyte", "reborn", EnemyShape.Robed, 0x4A2A5C, 1f);
            acolyte.healthScale = 0.95f; acolyte.damageMin = 2; acolyte.damageMax = 6; acolyte.attackDelay = 2.5f; acolyte.armour = 8;
            acolyte.walkSpeed = 2.0f; acolyte.runSpeed = 5.4f; acolyte.behaviour = Tactic.Melee; acolyte.disposition = Disposition.Hostile;
            acolyte.aggression = 5; acolyte.courage = 7; acolyte.social = 7; acolyte.cunning = 6;
            acolyte.considerText = "A purple robe, a hood, and under it a face like anyone's, except for the eyes. They glow a dull red, and they do not blink as often as they should.";

            var adept = E(dir, "reborn_adept", "Reborn adept", "reborn", EnemyShape.Robed, 0x3A2148, 1f);
            adept.healthScale = 0.85f; adept.damageMin = 3; adept.damageMax = 6; adept.attackDelay = 2.8f; adept.armour = 6;
            adept.walkSpeed = 2.0f; adept.runSpeed = 5.2f; adept.behaviour = Tactic.Ranged; adept.rangedRange = 16f;
            adept.disposition = Disposition.Hostile; adept.damageType = DamageType.Fire;
            adept.aggression = 6; adept.courage = 6; adept.social = 7; adept.cunning = 8;
            adept.considerText = "Holds one hand out a little from the body, palm down, as if over a stove. The air above the palm wavers.";

            var warden = E(dir, "reborn_warden", "Reborn warden", "reborn", EnemyShape.Robed, 0x55305F, 1.08f);
            warden.healthScale = 1.1f; warden.damageMin = 3; warden.damageMax = 7; warden.attackDelay = 2.6f; warden.armour = 16;
            warden.walkSpeed = 2.1f; warden.runSpeed = 5.5f; warden.behaviour = Tactic.Melee; warden.disposition = Disposition.Hostile;
            warden.aggression = 7; warden.courage = 8; warden.social = 8; warden.cunning = 6; warden.canParry = true;
            warden.considerText = "Iron plates under the robe, and a heavy cleaver it holds like a tool it uses every day. It has died before. It did not mind.";

            // The named one at the stairs: a warden who never leaves the top step. A hard fight for one level 7.
            var keeper = E(dir, "reborn_keeper", "Reborn keeper", "reborn", EnemyShape.Robed, 0x2A1834, 1.2f);
            keeper.healthScale = 2.4f; keeper.damageMin = 4; keeper.damageMax = 8; keeper.attackDelay = 2.8f; keeper.armour = 22;
            keeper.walkSpeed = 1.9f; keeper.runSpeed = 5.0f; keeper.behaviour = Tactic.Melee; keeper.disposition = Disposition.Hostile;
            keeper.aggression = 6; keeper.courage = 10; keeper.social = 9; keeper.cunning = 7; keeper.canParry = true; keeper.xpScale = 2.5f;
            keeper.immuneStun = true;
            keeper.considerText = "It stands at the head of the stairs and has not moved since you arrived. The red in its eyes is brighter than the others', and steadier.";

            // Skeletons: the dead of this bank, walking. No blood to spill and no breath to stop; fire takes them.
            var skeleton = E(dir, "skeleton", "skeleton", "skeletons", EnemyShape.Skeleton, 0xDDD6C4, 1f);
            skeleton.healthScale = 0.85f; skeleton.damageMin = 2; skeleton.damageMax = 6; skeleton.attackDelay = 2.4f; skeleton.armour = 6;
            skeleton.walkSpeed = 1.5f; skeleton.runSpeed = 4.6f; skeleton.behaviour = Tactic.Melee; skeleton.disposition = Disposition.Hostile;
            skeleton.aggression = 6; skeleton.courage = 10; skeleton.social = 3; skeleton.cunning = 2;
            skeleton.immuneBleed = true; skeleton.immunePoison = true; skeleton.weakTo = DamageType.Fire;
            skeleton.considerText = "Clean bones, wired together by nothing at all. Two pinpricks of red where the eyes were. It turns its skull to follow you a moment before the rest of it turns.";

            var bound = E(dir, "bound_skeleton", "bound skeleton", "skeletons", EnemyShape.Skeleton, 0xC9C0AA, 0.92f);
            bound.healthScale = 0.55f; bound.damageMin = 1; bound.damageMax = 4; bound.attackDelay = 2.4f; bound.armour = 4;
            bound.walkSpeed = 2.0f; bound.runSpeed = 5.6f; bound.behaviour = Tactic.Melee; bound.disposition = Disposition.Hostile;
            bound.aggression = 7; bound.courage = 10; bound.social = 2; bound.cunning = 3; bound.xpScale = 0.4f;
            bound.immuneBleed = true; bound.immunePoison = true; bound.weakTo = DamageType.Fire;
            bound.considerText = "It walks a step behind one of the Reborn, the way a dog does. When its master looks at you, so does it.";

            return new[] { acolyte, adept, warden, keeper, skeleton, bound };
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

            // The one thing the Reborn write down.
            I("stamped_tin", "Stamped tin", ItemKind.Curious, EquipSlot.None, 0x7A746F,
                "A sheet of iron thin as paper, stamped, not written: THE STONE GAVE YOU BACK. WE GIVE YOU MORE. On the back, scratched small in another hand: she was here before the first of us. she is here now. which one is she.");
        }

        static readonly Dictionary<string, int> RebornItemLevels = new Dictionary<string, int>
        {
            ["purple_robe"] = 4, ["purple_hood"] = 4, ["iron_bracers"] = 5, ["iron_ring"] = 4,
            ["iron_cleaver"] = 4, ["iron_staff"] = 5, ["grave_hook"] = 7, ["ember_eye"] = 7,
        };

        static void RebornLoot(EnemyDef e)
        {
            e.loot = e.id switch
            {
                "reborn_acolyte" => new[] { new LootEntry("bone", 0.3f), new LootEntry("copper_ore", 0.2f), new LootEntry("purple_robe", 0.06f),
                    new LootEntry("purple_hood", 0.07f), new LootEntry("iron_ring", 0.04f), new LootEntry("iron_cleaver", 0.05f, 1, 1, 4),
                    new LootEntry("rusty_sword", 0.04f, 1, 1, 4), new LootEntry("stamped_tin", 0.05f) },
                "reborn_adept" => new[] { new LootEntry("copper_ore", 0.2f), new LootEntry("iron_staff", 0.07f), new LootEntry("purple_robe", 0.06f),
                    new LootEntry("purple_hood", 0.06f), new LootEntry("iron_ring", 0.05f), new LootEntry("stamped_tin", 0.06f) },
                "reborn_warden" => new[] { new LootEntry("copper_ore", 0.25f), new LootEntry("iron_cleaver", 0.08f), new LootEntry("iron_bracers", 0.07f),
                    new LootEntry("purple_robe", 0.06f), new LootEntry("iron_ring", 0.05f), new LootEntry("ember_eye", 0.01f, 1, 1, 6),
                    new LootEntry("stamped_tin", 0.05f) },
                "reborn_keeper" => new[] { new LootEntry("iron_bracers", 0.5f), new LootEntry("purple_robe", 0.4f), new LootEntry("iron_cleaver", 0.3f) },
                "skeleton" => new[] { new LootEntry("bone", 0.7f, 1, 2), new LootEntry("rusty_bar", 0.05f), new LootEntry("bone_ring", 0.04f),
                    new LootEntry("bone_bracers", 0.04f), new LootEntry("bone_talisman", 0.03f), new LootEntry("rusty_sword", 0.04f, 1, 1, 4) },
                "bound_skeleton" => new[] { new LootEntry("bone", 0.4f) },
                _ => e.loot,
            };
        }
    }
}
