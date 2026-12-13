using System.IO;
using UnityEditor;
using UnityEngine;
using WaterRoad.Data;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// Writes the MVP's Eras and Expertises (numbers from the design doc) as assets, and the
    /// GameData registry at Resources/GameData. Existing assets are updated in place, so ids and
    /// references survive. Water Road > Build Game Data.
    /// </summary>
    public static partial class GameDataBuilder
    {
        const string Dir = "Assets/WaterRoad/Data";
        const string Registry = "Assets/WaterRoad/Resources/GameData.asset";

        [MenuItem("Water Road/Build Game Data")]
        public static GameData Build()
        {
            Directory.CreateDirectory(Dir + "/Eras");
            Directory.CreateDirectory(Dir + "/Expertises");
            Directory.CreateDirectory(Path.GetDirectoryName(Registry));

            var stone = Asset<EraDef>($"{Dir}/Eras/StoneAge.asset");
            stone.id = "stone_age";
            stone.displayName = "Stone Age";
            stone.statAdjust = new Stats { STR = 4, CON = 3, DEX = 1, INT = -4, WIS = -1, LUCK = 0 };
            stone.traitName = "Thick Hide";
            stone.traitText = "10% less physical damage.";
            stone.blurb = "Hits harder and shrugs off more; slower to learn.";
            stone.year = "40,000 BC"; stone.playable = true;

            // The middle of the timeline: shown on the creation screen, not playable yet (no death flashes written).
            var bronze = Era("bronze_age", "Bronze Age", "1500 BC", new Stats { STR = 3, CON = 2, DEX = 1, INT = -2, WIS = -1 },
                "Hard Labour", "Health comes back 10% faster out of a fight.", "Strong backs and hard hands.");
            var classical = Era("classical", "Classical", "100 AD", new Stats { STR = 2, CON = 1, DEX = 1, INT = -1, WIS = 0 },
                "Drilled", "5% more block.", "Soldiers, roads and drill.");
            var medieval = Era("medieval", "Medieval", "1300", new Stats { STR = 1, CON = 1, DEX = 0, INT = 0, WIS = 1 },
                "Stubborn", "Stuns and roots on you last 20% less.", "Even between body and book.");
            var industrial = Era("industrial", "Industrial", "1890", new Stats { STR = 0, CON = -1, DEX = 1, INT = 2, WIS = 1 },
                "Machinist", "Crafting has a 10% chance to keep one material.", "Steam, gears and the first wires.");

            var modern = Asset<EraDef>($"{Dir}/Eras/Modern.asset");
            modern.id = "modern";
            modern.displayName = "Modern";
            modern.statAdjust = new Stats { STR = -2, CON = -2, DEX = 0, INT = 4, WIS = 2, LUCK = 0 };
            modern.traitName = "Schooled";
            modern.traitText = "+10% skill XP.";
            modern.blurb = "Learns and crafts faster; softer in a fight.";
            modern.year = "2020"; modern.playable = true;

            var building = Asset<ExpertiseDef>($"{Dir}/Expertises/Building.asset");
            building.id = "building";
            building.displayName = "Warrior";   // id stays "building" (saved in the database)
            building.energyName = "Grit";
            building.energyColor = new Color32(0xE2, 0xA0, 0x3A, 255); // amber
            building.crafts = "lean-tos, walls, rafts, bridges";
            building.fightsWith = "Stands in front: takes the hits, holds the enemy's attention and keeps the others alive.";

            var electronics = Asset<ExpertiseDef>($"{Dir}/Expertises/Electronics.asset");
            electronics.id = "electronics";
            electronics.displayName = "Inventor";   // id stays "electronics"
            electronics.energyName = "Charge";
            electronics.energyColor = new Color32(0x3A, 0x9E, 0xF0, 255); // electric blue
            electronics.crafts = "batteries, lamps, salvage parts";
            electronics.fightsWith = "Fights with stored lightning: shocks from range, pins enemies in place, chains through groups.";

            var data = Asset<GameData>(Registry);
            data.eras = new[] { stone, bronze, classical, medieval, industrial, modern };   // timeline order
            data.expertises = new[] { building, electronics };
            data.enemies = ContentTables.Enemies(Dir);
            data.abilities = ContentTables.Abilities(Dir);
            foreach (var a in data.abilities) EditorUtility.SetDirty(a);
            data.items = ContentTables.Items(Dir);
            data.recipes = ContentTables.Recipes(Dir);
            ContentTables.Loot(data.enemies);
            foreach (var i in data.items) EditorUtility.SetDirty(i);
            foreach (var r in data.recipes) EditorUtility.SetDirty(r);
            BuildMoreContent(data);

            foreach (Object o in new Object[] { stone, bronze, classical, medieval, industrial, modern, building, electronics, data }) EditorUtility.SetDirty(o);
            foreach (var e in data.enemies) EditorUtility.SetDirty(e);
            AssetDatabase.SaveAssets();
            Debug.Log("[WaterRoad] game data built");
            return data;
        }

        static partial void BuildMoreContent(GameData data);

        static EraDef Era(string id, string name, string year, Stats adjust, string trait, string traitText, string blurb)
        {
            var e = Asset<EraDef>($"{Dir}/Eras/{name.Replace(" ", "")}.asset");
            e.id = id; e.displayName = name; e.year = year; e.playable = false; e.statAdjust = adjust;
            e.traitName = trait; e.traitText = traitText; e.blurb = blurb;
            return e;
        }

        public static T Asset<T>(string path) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null) return a;
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }
    }
}
