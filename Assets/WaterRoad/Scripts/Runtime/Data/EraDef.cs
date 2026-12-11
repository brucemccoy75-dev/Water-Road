using System;
using UnityEngine;

namespace WaterRoad.Data
{
    [CreateAssetMenu(menuName = "Water Road/Era")]
    public sealed class EraDef : ScriptableObject
    {
        public string id;              // saved in the database: never rename
        public string displayName;
        public Stats statAdjust;
        public string traitName;
        [TextArea] public string traitText;
        [TextArea] public string blurb;
    }
}
