using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// Hands the river's shape to the water and ground shaders (Shaders/WRWater.hlsl, 12-17): the level,
    /// the current, the rapids, the boulders and any ledges, from World/Water.cs. Also keeps a light tint
    /// for foam particles (the Mouth, the rapids' spray) so they go grey-blue at night instead of glowing.
    /// Client only; sits on the world's River object.
    /// </summary>
    public sealed class RiverLook : MonoBehaviour
    {
        static readonly int WaterId = Shader.PropertyToID("_WRWater"), Water2Id = Shader.PropertyToID("_WRWater2"),
            RapidsId = Shader.PropertyToID("_WRRapids"), RapidCountId = Shader.PropertyToID("_WRRapidCount"),
            RocksId = Shader.PropertyToID("_WRRocks"), RockCountId = Shader.PropertyToID("_WRRockCount"),
            LedgesId = Shader.PropertyToID("_WRLedges"), LedgeCountId = Shader.PropertyToID("_WRLedgeCount");

        /// <summary>How much of the real current the ripples show (the swim current is fast; drawn at full
        /// speed the river looks like a flood).</summary>
        const float ShownCurrent = 0.75f;

        /// <summary>Screen-space reflections on the water (Options: water quality). Off: the sky only.</summary>
        public static bool Reflections = true;

        /// <summary>What foam should be multiplied by right now: white by day, moonlit grey-blue at night.</summary>
        public static Color FoamTint = Color.white;

        private void OnEnable()
        {
            if (NetworkBootstrap.IsHeadless) { enabled = false; return; }
            Push();
        }

        /// <summary>The fixed lists: rapids, boulders, ledges.</summary>
        public static void Push()
        {
            var rapids = new Vector4[4];
            int nr = Mathf.Min(rapids.Length, Water.Rapids.Length);
            for (int i = 0; i < nr; i++) { var q = Water.Rapids[i]; rapids[i] = new Vector4(q.x0, q.x1, q.strength, q.ramp); }
            var rocks = new Vector4[24];
            int nk = Mathf.Min(rocks.Length, Water.Boulders.Length);
            for (int i = 0; i < nk; i++) { Vector3 c = Water.BoulderAt(Water.Boulders[i]); rocks[i] = new Vector4(c.x, c.z, Water.Boulders[i].z, 0f); }
            var ledges = new Vector4[4];
            int nl = Mathf.Min(ledges.Length, Water.Ledges.Length);
            for (int i = 0; i < nl; i++) ledges[i] = Water.Ledges[i];
            Shader.SetGlobalVectorArray(RapidsId, rapids);
            Shader.SetGlobalFloat(RapidCountId, nr);
            Shader.SetGlobalVectorArray(RocksId, rocks);
            Shader.SetGlobalFloat(RockCountId, nk);
            Shader.SetGlobalVectorArray(LedgesId, ledges);
            Shader.SetGlobalFloat(LedgeCountId, nl);
            Shader.SetGlobalVector(WaterId, new Vector4(WorldLayout.WaterLevel, 1f, WorldLayout.MouthWallX, Water.ChannelHalf));
        }

        private void Update()
        {
            Shader.SetGlobalVector(Water2Id, new Vector4(Water.Downstream, ShownCurrent, Reflections ? 1f : 0f, 0f));
            // Foam lit by the sky and the sun (or moon) above it.
            Light sun = RenderSettings.sun;
            Color c = RenderSettings.ambientSkyColor * 0.75f;
            if (sun != null && sun.isActiveAndEnabled)
                c += sun.color * sun.intensity * Mathf.Clamp01(-sun.transform.forward.y) * 0.8f;
            float m = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            FoamTint = m > 1f ? c / m : c;
            FoamTint.a = 1f;
        }
    }
}
