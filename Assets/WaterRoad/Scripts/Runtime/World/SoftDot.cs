using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>A soft round dot texture and a particle material using it (vertex colour, alpha blended),
    /// generated at run time, so sparks and bubbles are round rather than square.</summary>
    public static class SoftDot
    {
        static Texture2D tex;
        static Material mat;

        public static Texture2D Texture()
        {
            if (tex != null) return tex;
            const int n = 64;
            tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "SoftDot" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.SmoothStep(0f, 1f, a) * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }

        public static Material Material()
        {
            if (mat != null) return mat;
            Material baseMat = Resources.Load<Material>("Lightning");
            mat = baseMat != null ? new Material(baseMat) : new Material(Shader.Find("Sprites/Default"));
            mat.name = "SoftDot";
            mat.mainTexture = Texture();
            mat.color = Color.white;
            return mat;
        }
    }
}
