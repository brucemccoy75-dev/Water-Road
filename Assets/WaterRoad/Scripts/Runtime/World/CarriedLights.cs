using System.Collections.Generic;
using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// A carried light (the Light slot, 12-17): a pool of light round its carrier, drawn by Water Road's own
    /// shaders (Shaders/WRCarry.hlsl) instead of a Unity point light, whose inverse-square falloff lit the
    /// top of the carrier's head and hardly any ground. Reach and brightness grow with the item's strength
    /// (+1 candle, +2 torch, +3 orb). It fades by day and stays full at night and below ground.
    /// </summary>
    public sealed class CarriedLight : MonoBehaviour
    {
        public Color color = Color.white;   // gamma
        public float reach = 6f;            // metres from the flame to the pool's edge
        public float brightness = 1f;
        public bool flicker = true;
        float seed;

        void OnEnable() { seed = Random.value * 100f; CarriedLights.Add(this); }
        void OnDisable() => CarriedLights.Remove(this);

        /// <summary>Strength 1-3 to reach, brightness and colour.</summary>
        public void Set(int strength)
        {
            int k = Mathf.Clamp(strength, 1, 3);
            reach = k == 1 ? 6.5f : k == 2 ? 10f : 13.5f;
            brightness = k == 1 ? 0.9f : k == 2 ? 1.25f : 1.5f;
            color = k >= 3 ? new Color(0.80f, 0.76f, 1f) : k == 2 ? new Color(1f, 0.70f, 0.42f) : new Color(1f, 0.85f, 0.62f);
            flicker = k < 3;   // a flame wavers; the orb never does
        }

        /// <summary>This frame's flame (with any flicker) and colour x brightness, linear.</summary>
        internal void Now(float dark, out Vector4 pos, out Vector4 col)
        {
            float b = brightness, r = reach;
            if (flicker)
            {
                float t = Time.time * 7f + seed;
                float w = 0.1f * Mathf.PerlinNoise(t, seed) + 0.06f * Mathf.Sin(t * 2.3f);
                b *= 0.9f + w;
                r *= 0.97f + w * 0.3f;
            }
            Vector3 p = transform.position;
            pos = new Vector4(p.x, p.y, p.z, r);
            Color c = color.linear * (b * dark);
            col = new Vector4(c.r, c.g, c.b, 0f);
        }
    }

    /// <summary>Hands the eight carried lights nearest the camera to the shaders once a frame. Client only.</summary>
    public static class CarriedLights
    {
        const int Max = 8;
        static readonly List<CarriedLight> all = new List<CarriedLight>();
        static readonly Vector4[] posSlots = new Vector4[Max], colSlots = new Vector4[Max];
        static readonly List<(float d, CarriedLight l)> pick = new List<(float, CarriedLight)>();
        static readonly int PosId = Shader.PropertyToID("_WRCarryPos"), ColId = Shader.PropertyToID("_WRCarryCol"), CountId = Shader.PropertyToID("_WRCarryCount");
        static Runner runner;

        internal static void Add(CarriedLight l)
        {
            if (!all.Contains(l)) all.Add(l);
            if (runner == null && Application.isPlaying)
            {
                var go = new GameObject("Carried Lights") { hideFlags = HideFlags.HideAndDontSave };
                Object.DontDestroyOnLoad(go);
                runner = go.AddComponent<Runner>();
            }
        }

        internal static void Remove(CarriedLight l) => all.Remove(l);

        /// <summary>How much a carried light shows: faint at noon, full at night and below ground.</summary>
        static float Dark() => Mathf.Max(1f - 0.8f * DayNight.Daylight, DungeonMood.Below);

        static void Push()
        {
            all.RemoveAll(l => l == null);
            Camera cam = Camera.main;
            Vector3 c = cam != null ? cam.transform.position : Vector3.zero;
            pick.Clear();
            foreach (var l in all) if (l.isActiveAndEnabled) pick.Add(((l.transform.position - c).sqrMagnitude, l));
            pick.Sort((a, b) => a.d.CompareTo(b.d));
            int n = Mathf.Min(Max, pick.Count);
            float dark = Dark();
            for (int i = 0; i < Max; i++)
            {
                if (i < n) pick[i].l.Now(dark, out posSlots[i], out colSlots[i]);
                else { posSlots[i] = new Vector4(0f, -999f, 0f, 0.1f); colSlots[i] = Vector4.zero; }
            }
            Shader.SetGlobalVectorArray(PosId, posSlots);
            Shader.SetGlobalVectorArray(ColId, colSlots);
            Shader.SetGlobalFloat(CountId, n);
        }

        sealed class Runner : MonoBehaviour
        {
            void LateUpdate() => Push();
            void OnDestroy()
            {
                Shader.SetGlobalFloat(CountId, 0f);
                if (runner == this) runner = null;
            }
        }
    }
}
