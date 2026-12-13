using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// How a biome's ground is shaded by WaterRoad/Ground: how far paint edges fray, how tightly layers
    /// interlock by height, how strongly relief is lit, the damp rim where living ground meets bare, and
    /// the knobs a low-colour biome leans on (blue in the hollows, sheen on ice and wet rock, sparkle on
    /// snow). The valley uses one; an icy biome later is a second asset with its own values and layers.
    /// </summary>
    [CreateAssetMenu(menuName = "Water Road/Ground Profile", fileName = "GroundProfile")]
    public sealed class GroundProfile : ScriptableObject
    {
        [Header("Edges")]
        [Tooltip("How far (m) paint borders wander at fine scale, so they fray instead of following the 1 m paint grid.")]
        [Range(0f, 2f)] public float fray = 0.65f;
        [Tooltip("How much each layer's own height (clumps, pebbles, joints) decides who wins at a border.")]
        [Range(0f, 2f)] public float heightBlend = 1.4f;
        [Tooltip("How soft the border is once height has decided it. Small = crisp, interlocking edges.")]
        [Range(0.02f, 1f)] public float heightDepth = 0.07f;
        [Tooltip("Darkening of bare ground right at a living edge (damp soil under the grass line).")]
        [Range(0f, 0.5f)] public float rimDark = 0.18f;
        [Range(1f, 6f)] public float rimWidth = 2.4f;

        [Header("Surface")]
        [Range(0f, 1.5f)] public float textureStrength = 0.9f;
        [Tooltip("Strength of the per-layer relief (normal + cavity AO) maps.")]
        [Range(0f, 2f)] public float normalStrength = 1f;
        [Tooltip("Ambient colour in hollows. White = none; pale blue for snow.")]
        public Color cavityTint = Color.white;
        [Tooltip("Sun glint per layer (0-3 in xyzw), for ice or wet rock.")]
        public Vector4 sheenA = Vector4.zero;
        [Tooltip("Sun glint for layers 4-5 (xy).")]
        public Vector4 sheenB = Vector4.zero;
        public float sheenPower = 40f;
        [Tooltip("Tiny glints on sunlit bare (non-living) ground: snow.")]
        [Range(0f, 4f)] public float sparkle = 0f;

        [Header("Distance")]
        public float farStart = 45f;
        public float farEnd = 140f;

        public void Apply(Material m)
        {
            if (m == null) return;
            m.SetFloat("_Fray", fray);
            m.SetFloat("_HeightBlend", heightBlend);
            m.SetFloat("_HeightDepth", heightDepth);
            m.SetFloat("_RimDark", rimDark);
            m.SetFloat("_RimWidth", rimWidth);
            m.SetFloat("_TextureStrength", textureStrength);
            m.SetFloat("_NormalStrength", normalStrength);
            m.SetColor("_CavityTint", cavityTint);
            m.SetVector("_SheenA", sheenA);
            m.SetVector("_SheenB", sheenB);
            m.SetFloat("_SheenPower", sheenPower);
            m.SetFloat("_Sparkle", sparkle);
            m.SetFloat("_FarStart", farStart);
            m.SetFloat("_FarEnd", farEnd);
        }
    }
}
