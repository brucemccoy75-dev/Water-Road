using System.Collections.Generic;
using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// A rest fire in the woods: sitting within a few metres of one recovers like sitting at a monolith
    /// (it is not a safe zone: nothing stops enemies coming in). Scenery, identical on server and client.
    /// The flame light flickers on the client.
    /// </summary>
    public sealed class RestFire : MonoBehaviour
    {
        public const float Radius = 5f;
        static readonly List<RestFire> all = new List<RestFire>();
        Light flame;
        float seed;

        private void OnEnable() { if (!all.Contains(this)) all.Add(this); }
        private void OnDisable() => all.Remove(this);

        private void Start()
        {
            flame = GetComponentInChildren<Light>();
            seed = transform.position.x * 0.37f;
        }

        public static bool Near(Vector3 p)
        {
            foreach (var f in all)
            {
                Vector3 d = f.transform.position - p; d.y = 0;
                if (d.sqrMagnitude < Radius * Radius) return true;
            }
            return false;
        }

        private void Update()
        {
            if (flame == null || NetworkBootstrap.IsHeadless) return;
            float t = Time.time * 7f + seed;
            flame.intensity = 1.6f + Mathf.PerlinNoise(t, seed) * 0.9f;
        }
    }
}
