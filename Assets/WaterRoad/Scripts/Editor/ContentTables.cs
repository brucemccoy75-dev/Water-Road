using System.IO;
using UnityEditor;
using UnityEngine;
using WaterRoad.Data;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// The MVP's content as tables, written into ScriptableObject assets by Build Game Data.
    /// Balance by editing the assets (or these tables and rebuilding); no code reads these numbers directly.
    /// </summary>
    public static partial class ContentTables
    {
        static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        static EnemyDef E(string dir, string id, string name, string group, EnemyShape shape, int color, float size)
        {
            Directory.CreateDirectory(dir + "/Enemies");
            var e = GameDataBuilder.Asset<EnemyDef>($"{dir}/Enemies/{id}.asset");
            e.id = id; e.displayName = name; e.group = group; e.shape = shape; e.color = Hex(color); e.size = size;
            return e;
        }

        public static EnemyDef[] Enemies(string dir)
        {
            // Starting Forest (levels 1 to 5)
            var boar = E(dir, "feral_boar", "feral boar", "boars", EnemyShape.Boar, 0x7A5A40, 1f);
            boar.healthScale = 1f; boar.damageMin = 2; boar.damageMax = 6; boar.attackDelay = 2.4f; boar.armour = 4;
            boar.walkSpeed = 2f; boar.runSpeed = 5f; boar.behaviour = Tactic.Melee; boar.disposition = Disposition.Wary;
            boar.aggression = 4; boar.courage = 4; boar.social = 3; boar.cunning = 2;
            boar.considerText = "Bristling, low to the ground, all tusk and temper.";
            boar.animal = true;

            var wolf = E(dir, "grey_wolf", "grey wolf", "wolves", EnemyShape.Wolf, 0x7A7E80, 0.95f);
            wolf.healthScale = 0.85f; wolf.damageMin = 2; wolf.damageMax = 5; wolf.attackDelay = 2.0f; wolf.armour = 2;
            wolf.walkSpeed = 2.4f; wolf.runSpeed = 6.2f; wolf.behaviour = Tactic.Pack; wolf.disposition = Disposition.Hostile;
            wolf.aggression = 7; wolf.courage = 6; wolf.social = 8; wolf.cunning = 7;
            wolf.considerText = "Lean and patient. Where there is one, there are more.";
            wolf.animal = true; wolf.huntsAnimals = true; wolf.howl = true;   // goes for any other beast; Pack Howl (Npc.Animals.cs)

            // The rest of the woods (Bruce 12-13): rabbits 1-2, deer 2-4, bears 6-7, grazing in the same
            // fields as the boars. Wolves hunt every one of them.
            var rabbit = E(dir, "rabbit", "rabbit", "rabbits", EnemyShape.Rabbit, 0x9A8468, 0.4f);
            rabbit.healthScale = 0.55f; rabbit.damageMin = 1; rabbit.damageMax = 3; rabbit.attackDelay = 2.0f; rabbit.armour = 0;
            rabbit.walkSpeed = 1.6f; rabbit.runSpeed = 6.5f; rabbit.behaviour = Tactic.Melee; rabbit.disposition = Disposition.Fearful;
            rabbit.aggression = 0; rabbit.courage = 1; rabbit.social = 0; rabbit.cunning = 3; rabbit.xpScale = 0.6f; rabbit.animal = true;
            rabbit.considerText = "Ears up, nose going. It has already decided which way it will run.";

            var deer = E(dir, "deer", "deer", "deer", EnemyShape.Deer, 0x8A6A4A, 1.15f);
            deer.healthScale = 0.9f; deer.damageMin = 2; deer.damageMax = 6; deer.attackDelay = 2.4f; deer.armour = 2;
            deer.walkSpeed = 1.8f; deer.runSpeed = 7f; deer.behaviour = Tactic.Melee; deer.disposition = Disposition.Neutral;
            deer.aggression = 0; deer.courage = 3; deer.social = 2; deer.cunning = 4; deer.animal = true;
            deer.considerText = "It lifts its head from the grass and watches you, chewing. It will not start anything.";

            var bear = E(dir, "brown_bear", "brown bear", "bears", EnemyShape.Bear, 0x5A4030, 1.6f);
            bear.healthScale = 1.6f; bear.damageMin = 4; bear.damageMax = 9; bear.attackDelay = 2.8f; bear.armour = 10;
            bear.walkSpeed = 1.7f; bear.runSpeed = 5.8f; bear.behaviour = Tactic.Melee; bear.disposition = Disposition.Wary;
            bear.aggression = 5; bear.courage = 9; bear.social = 0; bear.cunning = 4; bear.xpScale = 1.6f; bear.animal = true;
            bear.immuneInterrupt = true;
            bear.considerText = "It is bigger than you thought, and it has stopped eating to look at you.";

            var eel = E(dir, "river_eel", "river eel", "eels", EnemyShape.Eel, 0x2F5D58, 1.1f);
            eel.healthScale = 0.9f; eel.damageMin = 2; eel.damageMax = 7; eel.attackDelay = 2.6f; eel.armour = 0;
            eel.walkSpeed = 1.6f; eel.runSpeed = 4.2f; eel.behaviour = Tactic.Melee; eel.disposition = Disposition.Hostile;
            eel.aggression = 3; eel.courage = 8; eel.social = 2; eel.cunning = 3; eel.waterOnly = true; eel.resistShock = -20;
            eel.considerText = "A long dark shape under the surface.";

            // Plains (levels 6 to 10)
            // Greg's Bandits (Bruce 12-14; the ids stay "raider" for saves and spawners): rogues with spears and
            // knives. Low health, hard hits, and a backstab (+80%) when one gets behind you, which they work at.
            var raider = E(dir, "raider", "bandit", "raiders", EnemyShape.Humanoid, 0x8A5A3A, 1f);
            raider.healthScale = 0.7f; raider.damageMin = 4; raider.damageMax = 8; raider.attackDelay = 2.2f; raider.armour = 10;
            raider.walkSpeed = 2.3f; raider.runSpeed = 6.0f; raider.behaviour = Tactic.Melee; raider.disposition = Disposition.Hostile;
            raider.aggression = 6; raider.courage = 8; raider.social = 3; raider.cunning = 8; raider.canParry = false;
            raider.backstab = 0.8f;
            raider.considerText = "One of Greg's bandits: a knife, a spear, a red sash, and no wasted movement. Well fed. Keep it where you can see it.";

            var archer = E(dir, "raider_archer", "bandit skirmisher", "raiders", EnemyShape.Humanoid, 0x6E6A4A, 1f);
            archer.healthScale = 0.6f; archer.damageMin = 4; archer.damageMax = 8; archer.attackDelay = 2.8f; archer.armour = 8;
            archer.walkSpeed = 2.3f; archer.runSpeed = 5.8f; archer.behaviour = Tactic.Ranged; archer.rangedRange = 18f;
            archer.disposition = Disposition.Hostile; archer.aggression = 6; archer.courage = 7; archer.social = 3; archer.cunning = 8;
            archer.considerText = "One of Greg's bandits, with a bundle of short throwing spears over one shoulder and a knife for when they run out.";

            var stalker = E(dir, "plains_stalker", "plains stalker", "stalkers", EnemyShape.Stalker, 0xB59A5A, 1.1f);
            stalker.healthScale = 1.0f; stalker.damageMin = 3; stalker.damageMax = 8; stalker.attackDelay = 2.2f; stalker.armour = 8;
            stalker.walkSpeed = 2.0f; stalker.runSpeed = 6.8f; stalker.behaviour = Tactic.Pack; stalker.disposition = Disposition.Hostile;
            stalker.aggression = 5; stalker.courage = 5; stalker.social = 4; stalker.cunning = 8;
            stalker.considerText = "The grass moves against the wind.";

            var husk = E(dir, "husk", "husk", "husks", EnemyShape.Husk, 0xB8BDB2, 1f);
            husk.healthScale = 1.2f; husk.damageMin = 3; husk.damageMax = 7; husk.attackDelay = 2.8f; husk.armour = 12;
            husk.walkSpeed = 1.6f; husk.runSpeed = 3.6f; husk.behaviour = Tactic.Melee; husk.disposition = Disposition.Hostile;
            husk.aggression = 6; husk.courage = 10; husk.social = 0; husk.cunning = 1; husk.damageType = DamageType.Physical;
            husk.resistNanite = 30; husk.weakTo = DamageType.Shock;
            husk.considerText = "A person who woke wrong. The face has not finished deciding whose it is.";

            // Greg: the MVP's last fight, a man and not a machine (GameServer.Greg.cs). Level 12, a group.
            // Greg's people are Bandits now; he fights in his tent at the back of their town over the bridge.
            var greg = E(dir, "greg", "Greg", "raiders", EnemyShape.Humanoid, 0xC9BFA8, 1.25f);
            greg.healthScale = 10f; greg.damageMin = 2; greg.damageMax = 5; greg.attackDelay = 3.0f; greg.armour = 40;
            greg.walkSpeed = 1.8f; greg.runSpeed = 3.6f; greg.behaviour = Tactic.Melee; greg.disposition = Disposition.Hostile;
            greg.aggression = 4; greg.courage = 10; greg.social = 0; greg.cunning = 4; greg.xpScale = 6f;   // fought with his two Commanders (ContentTables.Bandits)
            greg.immuneStun = true; greg.immuneRoot = true; greg.immuneSlow = true; greg.immunePoison = true; greg.immuneBleed = true;
            greg.weakTo = DamageType.Shock; greg.resistNanite = 0; greg.resistFire = 0; greg.canParry = true;
            greg.considerText = "He looks at you the way a man looks at weather. He has died more often than you have eaten, and it has taught him one thing.";

            // The Drowned Hollow's eel: a group fight in the south woods' pond (5 players).
            var mother = E(dir, "hollow_mother", "the Hollow Mother", "eels", EnemyShape.Eel, 0x1F3F3B, 2.4f);
            mother.healthScale = 7f; mother.damageMin = 4; mother.damageMax = 10; mother.attackDelay = 2.8f; mother.armour = 16;
            mother.walkSpeed = 1.8f; mother.runSpeed = 4.4f; mother.behaviour = Tactic.Melee; mother.disposition = Disposition.Hostile;
            mother.aggression = 5; mother.courage = 10; mother.social = 6; mother.cunning = 5; mother.waterOnly = true; mother.resistShock = -10;
            mother.xpScale = 5f; mother.immuneStun = true; mother.immuneRoot = true;
            mother.considerText = "The pond is not as deep as it is long. Neither is she.";

            var all = new System.Collections.Generic.List<EnemyDef> { boar, wolf, rabbit, deer, bear, eel, raider, archer, stalker, husk, greg, mother };
            all.AddRange(RebornEnemies(dir));
            all.AddRange(DungeonEnemies(dir));
            all.AddRange(BanditEnemies(dir));
            all.AddRange(CompanionEnemies(dir));
            return all.ToArray();
        }
    }
}
