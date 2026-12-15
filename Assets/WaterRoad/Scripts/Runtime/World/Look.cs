using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// Materials on Water Road's stylized lit shader (Shaders/Stylized.shader): palette colour,
    /// a soft darkening toward the base, a rim light (stronger for people) and optional wind sway.
    /// Falls back to URP Lit if the shader is missing.
    /// </summary>
    public static class Look
    {
        public const string ShaderName = "WaterRoad/Stylized";

        public static Shader Shader()
        {
            var s = UnityEngine.Shader.Find(ShaderName);
            return s != null ? s : UnityEngine.Shader.Find("Universal Render Pipeline/Lit");
        }

        /// <summary>Kinds of thing, each with its own rim, base gradient and sway.</summary>
        public enum Kind { Prop, Person, Foliage, Shrub, Architect }

        public static void Apply(Material m, Kind kind)
        {
            if (m == null) return;
            if (m.shader == null || m.shader.name != ShaderName)
            {
                Shader s = UnityEngine.Shader.Find(ShaderName);
                if (s == null) return;
                // Keep what the material had.
                Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
                Texture t = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                float smooth = m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : 0.2f;
                Color em = m.HasProperty("_EmissionColor") && m.IsKeywordEnabled("_EMISSION") ? m.GetColor("_EmissionColor") : Color.black;
                float cut = m.HasProperty("_AlphaClip") && m.GetFloat("_AlphaClip") > 0.5f && m.HasProperty("_Cutoff") ? m.GetFloat("_Cutoff") : 0f;
                m.shader = s;
                m.SetColor("_BaseColor", c);
                if (t != null) m.SetTexture("_BaseMap", t);
                m.SetFloat("_Smoothness", smooth);
                m.SetColor("_EmissionColor", em);
                m.SetFloat("_Cutoff", cut);
            }
            switch (kind)
            {
                case Kind.Person:
                    // A faint rim only, like props: the old 0.55 read as a glowing outline (Bruce 12-15).
                    m.SetFloat("_RimStrength", 0.12f); m.SetFloat("_RimPower", 3.5f);
                    m.SetFloat("_GradeHeight", 1.8f); m.SetFloat("_GradeDark", 0.24f); m.SetFloat("_Sway", 0f);
                    break;
                case Kind.Foliage:
                    m.SetFloat("_RimStrength", 0.12f); m.SetFloat("_RimPower", 3f);
                    m.SetFloat("_GradeHeight", 9f); m.SetFloat("_GradeDark", 0.3f); m.SetFloat("_Sway", 0.14f);
                    break;
                case Kind.Shrub:
                    m.SetFloat("_RimStrength", 0.12f); m.SetFloat("_RimPower", 3f);
                    m.SetFloat("_GradeHeight", 1.2f); m.SetFloat("_GradeDark", 0.3f); m.SetFloat("_Sway", 4f);
                    break;
                case Kind.Architect:
                    m.SetFloat("_RimStrength", 0.3f); m.SetFloat("_RimPower", 4f);
                    m.SetColor("_RimColor", new Color32(0x5F, 0xF2, 0xFF, 255));
                    m.SetFloat("_GradeHeight", 6f); m.SetFloat("_GradeDark", 0.2f); m.SetFloat("_Sway", 0f);
                    break;
                default:
                    m.SetFloat("_RimStrength", 0.15f); m.SetFloat("_RimPower", 3.5f);
                    m.SetFloat("_GradeHeight", 3f); m.SetFloat("_GradeDark", 0.22f); m.SetFloat("_Sway", 0f);
                    break;
            }
            m.enableInstancing = true;
        }

        /// <summary>Settle a textured person material into the world: matte, colours muted toward the earthy
        /// palette, fabric grain and dirt over flat painted areas.</summary>
        public static void BlendIn(Material m, float mute, float grime, float smoothness = 0.04f)
        {
            if (m == null) return;
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Mute", mute);
            m.SetFloat("_Grime", grime);
        }

        public static Material Make(Color c, float smooth, Kind kind)
        {
            var m = new Material(Shader());
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            Apply(m, kind);
            return m;
        }
    }
}
