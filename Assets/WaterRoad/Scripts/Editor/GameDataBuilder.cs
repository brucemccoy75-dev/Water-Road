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

            var modern = Asset<EraDef>($"{Dir}/Eras/Modern.asset");
            modern.id = "modern";
            modern.displayName = "Modern";
            modern.statAdjust = new Stats { STR = -2, CON = -2, DEX = 0, INT = 4, WIS = 2, LUCK = 0 };
            modern.traitName = "Schooled";
            modern.traitText = "+10% skill XP.";
            modern.blurb = "Learns and crafts faster; softer in a fight.";

            var building = Asset<ExpertiseDef>($"{Dir}/Expertises/Building.asset");
            building.id = "building";
            building.displayName = "Building";
            building.energyName = "Grit";
            building.energyColor = new Color32(0xE2, 0xA0, 0x3A, 255); // amber
            building.crafts = "lean-tos, walls, rafts, bridges";
            building.fightsWith = "tanking and barricades";

            var electronics = Asset<ExpertiseDef>($"{Dir}/Expertises/Electronics.asset");
            electronics.id = "electronics";
            electronics.displayName = "Electronics";
            electronics.energyName = "Charge";
            electronics.energyColor = new Color32(0x3A, 0x9E, 0xF0, 255); // electric blue
            electronics.crafts = "batteries, lamps, salvage parts";
            electronics.fightsWith = "stuns and chain shocks";

            var data = Asset<GameData>(Registry);
            data.eras = new[] { stone, modern };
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

            foreach (Object o in new Object[] { stone, modern, building, electronics, data }) EditorUtility.SetDirty(o);
            foreach (var e in data.enemies) EditorUtility.SetDirty(e);
            AssetDatabase.SaveAssets();
            Debug.Log("[WaterRoad] game data built");
            return data;
        }

        static partial void BuildMoreContent(GameData data);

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
