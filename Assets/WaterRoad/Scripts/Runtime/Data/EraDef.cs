using System;
using UnityEngine;

namespace WaterRoad.Data
{
    [CreateAssetMenu(menuName = "Water Road/Era")]
    public sealed class EraDef : ScriptableObject
    {
        public string id;              // saved in the database: never rename
        public string displayName;
        public string year;            // the label under its stop on the creation timeline
        public bool playable = true;   // false: shown faded on the timeline ("not yet woken")
        public Stats statAdjust;
        public string traitName;
        [TextArea] public string traitText;
        [TextArea] public string blurb;
    }
}
