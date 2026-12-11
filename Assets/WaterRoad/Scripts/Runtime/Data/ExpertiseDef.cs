using System;
using UnityEngine;

namespace WaterRoad.Data
{
    [CreateAssetMenu(menuName = "Water Road/Expertise")]
    public sealed class ExpertiseDef : ScriptableObject
    {
        public string id;              // saved in the database: never rename
        public string displayName;
        public string energyName;      // Grit for Building, Charge for Electronics
        public Color energyColor = Color.white;
        [TextArea] public string crafts;
        [TextArea] public string fightsWith;
    }
}
