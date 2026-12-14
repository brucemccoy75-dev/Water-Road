using System.Collections.Generic;
using UnityEngine;

namespace WaterRoad
{
    /// <summary>
    /// TEST ONLY (branch modular-humans): the reduced versions of each Quaternius part mesh, built by
    /// ModularHumansBuilder.ImportSlim from Blender's decimation (Tools/slim_parts.py). A ModularHuman that
    /// holds one of these equips every piece at all three levels under one LODGroup, keyed by the original
    /// mesh, so swapping parts works exactly as before.
    /// </summary>
    [CreateAssetMenu(menuName = "Water Road/Modular Human LODs")]
    public sealed class ModularHumanLods : ScriptableObject
    {
        public const int Levels = 3;
        /// <summary>Screen height (fraction of the view) below which each level hands on: mid, game, far.</summary>
        public float[] transitions = { 0.45f, 0.09f, 0.008f };

        [System.Serializable]
        public class Entry
        {
            public Mesh source;
            public Mesh[] levels = new Mesh[Levels];
        }

        public List<Entry> entries = new List<Entry>();
        Dictionary<Mesh, Mesh[]> map;

        public Mesh[] Find(Mesh source)
        {
            if (source == null) return null;
            if (map == null || map.Count != entries.Count)
            {
                map = new Dictionary<Mesh, Mesh[]>();
                foreach (Entry e in entries) if (e.source != null) map[e.source] = e.levels;
            }
            return map.TryGetValue(source, out Mesh[] l) ? l : null;
        }

        public void Set(Mesh source, Mesh[] levels)
        {
            entries.RemoveAll(e => e.source == source);
            entries.Add(new Entry { source = source, levels = levels });
            map = null;
        }
    }
}
