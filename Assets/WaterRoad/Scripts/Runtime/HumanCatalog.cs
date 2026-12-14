using System.Collections.Generic;
using UnityEngine;

namespace WaterRoad
{
    /// <summary>
    /// Everything a player body is built from at runtime, written by Water Road > Build Human Catalog
    /// (HumanCatalogBuilder) from the Quaternius CC0 parts: the bare rig of each sex (skeleton + Humanoid
    /// avatar), every part as its game and far level meshes with its bone order, the materials, and the mean
    /// colour of each texture (so a tint lands on the colour it names). Resources/Humans/HumanCatalog.
    /// </summary>
    public sealed class HumanCatalog : ScriptableObject
    {
        [System.Serializable]
        public class Part
        {
            public string key;           // "M/Head", "F/Ranger/Torso", "Hair/Hair_Long"
            public Mesh[] levels;        // game level, far level
            public string[] bones;
            public bool hasHands;        // arms pieces: the hands are part of the piece
            public float[] mids;         // outfit pieces: mean linear luminance the piece samples in each colour texture
        }

        public GameObject maleRig, femaleRig;
        public List<Part> parts = new List<Part>();
        public Material skinMale, skinFemale, hair1, hair2, eye;
        public Material[] ranger = new Material[3], peasant = new Material[3];
        public Color skinMean = Color.gray, hairMean = Color.gray;
        public Color[] rangerMean = new Color[3], peasantMean = new Color[3];
        /// <summary>LOD switch points (screen height): game level down to this, far level down to the next.</summary>
        public float[] transitions = { 0.08f, 0.004f };

        Dictionary<string, Part> map;
        static HumanCatalog loaded;
        static bool looked;

        public static HumanCatalog Get()
        {
            if (!looked) { looked = true; loaded = Resources.Load<HumanCatalog>("Humans/HumanCatalog"); }
            return loaded;
        }

        public Part Find(string key)
        {
            if (map == null || map.Count != parts.Count)
            {
                map = new Dictionary<string, Part>();
                foreach (Part p in parts) if (p != null && p.key != null) map[p.key] = p;
            }
            return map.TryGetValue(key, out Part r) ? r : null;
        }

        public Material Outfit(string outfit, int tex) =>
            (outfit == "Ranger" ? ranger : peasant)[Mathf.Clamp(tex - 1, 0, 2)];

        public Color OutfitMean(string outfit, int tex) =>
            (outfit == "Ranger" ? rangerMean : peasantMean)[Mathf.Clamp(tex - 1, 0, 2)];
    }
}
