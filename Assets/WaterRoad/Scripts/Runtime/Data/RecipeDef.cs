using System;
using UnityEngine;

namespace WaterRoad.Data
{
    /// <summary>A recipe belongs to an expertise and a rank. Crafting happens anywhere.</summary>
    [CreateAssetMenu(menuName = "Water Road/Recipe")]
    public sealed class RecipeDef : ScriptableObject
    {
        public string id;
        public string expertise;
        public int rank = 1;
        public ItemCount[] inputs = Array.Empty<ItemCount>();
        public string output;
        public int count = 1;
    }
}
