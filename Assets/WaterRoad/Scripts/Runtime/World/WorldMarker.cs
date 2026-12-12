using System.Collections.Generic;
using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// A named place: quest steps send players here ("go to", "use an item at"), and the first
    /// visit to a place marked discoverable is a discovery (XP and a Discovery Log entry).
    /// Static scenery, identical on server and client.
    /// </summary>
    public sealed class WorldMarker : MonoBehaviour
    {
        public string id;
        public string displayName;
        public float radius = 8f;
        public bool discoverable;

        static readonly List<WorldMarker> all = new List<WorldMarker>();
        public static IReadOnlyList<WorldMarker> All => all;

        private void OnEnable() { if (!all.Contains(this)) all.Add(this); }
        private void OnDisable() => all.Remove(this);

        public static WorldMarker Find(string id)
        {
            foreach (var m in all) if (m.id == id) return m;
            return null;
        }

        public bool Contains(Vector3 p)
        {
            Vector3 d = p - transform.position; d.y = 0;
            return d.magnitude <= radius;
        }
    }
}
