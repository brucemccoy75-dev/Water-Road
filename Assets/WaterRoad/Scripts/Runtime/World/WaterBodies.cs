using System.Collections.Generic;
using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// Bodies in the water this frame, for the river shader (12-14): it draws bank foam wherever something
    /// pokes up through the surface, which put a white band round a swimmer's hips. The nearest eight
    /// people in the water are handed to Shaders/River.shader (_WRBodies) and get no foam ring. Client only.
    /// </summary>
    public static class WaterBodies
    {
        static readonly Dictionary<Object, (Vector3 pos, float at)> bodies = new Dictionary<Object, (Vector3, float)>();
        static readonly Vector4[] slots = new Vector4[8];
        static readonly List<(float d, Vector3 p)> pick = new List<(float, Vector3)>();
        static readonly List<Object> gone = new List<Object>();
        static readonly int BodiesId = Shader.PropertyToID("_WRBodies"), CountId = Shader.PropertyToID("_WRBodyCount");

        /// <summary>A body's feet this frame: remembered while they are under the surface.</summary>
        public static void Note(Object who, Vector3 feet)
        {
            if (feet.y < WorldLayout.WaterLevel - 0.05f && Water.Depth(feet) > 0.05f) bodies[who] = (feet, Time.time);
            else bodies.Remove(who);
        }

        /// <summary>Once a frame (the local camera): send the nearest to the shader.</summary>
        public static void Push()
        {
            gone.Clear();
            foreach (var kv in bodies) if (kv.Key == null || Time.time - kv.Value.at > 0.5f) gone.Add(kv.Key);
            foreach (var g in gone) bodies.Remove(g);
            Camera cam = Camera.main;
            Vector3 c = cam != null ? cam.transform.position : Vector3.zero;
            pick.Clear();
            foreach (var kv in bodies) pick.Add(((kv.Value.pos - c).sqrMagnitude, kv.Value.pos));
            pick.Sort((a, b) => a.d.CompareTo(b.d));
            int n = Mathf.Min(slots.Length, pick.Count);
            for (int i = 0; i < slots.Length; i++) slots[i] = i < n ? (Vector4)pick[i].p : new Vector4(0f, -999f, 0f, 0f);
            Shader.SetGlobalVectorArray(BodiesId, slots);
            Shader.SetGlobalFloat(CountId, n);
        }
    }
}
