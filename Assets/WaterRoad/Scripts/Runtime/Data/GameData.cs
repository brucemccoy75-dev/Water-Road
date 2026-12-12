using System;
using UnityEngine;

namespace WaterRoad.Data
{
    /// <summary>Everything content-side the game looks up by id. Lives at Resources/GameData.</summary>
    public sealed class GameData : ScriptableObject
    {
        public EraDef[] eras;
        public ExpertiseDef[] expertises;
        public EnemyDef[] enemies = Array.Empty<EnemyDef>();

        static GameData instance;
        public static GameData Get()
        {
            if (instance == null) instance = Resources.Load<GameData>("GameData");
            return instance;
        }

        public EraDef Era(string id) => Array.Find(eras, e => e.id == id);
        public ExpertiseDef Expertise(string id) => Array.Find(expertises, e => e.id == id);
        public EnemyDef Enemy(string id) => Array.Find(enemies, e => e.id == id);
    }
}
