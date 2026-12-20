using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// The effect textures, painted in code once at start-up (no art files to keep in step): a soft glow with a
    /// hot centre, a tight spark, a four-point flare for flash frames, a ring for shockwaves, a smoke puff, a
    /// line profile for bolts (u along, v across) and a tiling noise (R low, G mid, B fbm for erosion, A fine).
    /// White in RGB, the shape in alpha: the material and the vertex colour give the hue.
    /// </summary>
    public static class FxTextures
    {
        public static Texture2D Glow, Spark, Flare, Ring, Smoke, Line, Chain, Noise;

        public static void Ensure()
        {
            if (Glow != null) return;
            Noise = MakeNoise(128);
            Glow = Radial("FxGlow", 64, r => Mathf.Clamp01(0.55f * Mathf.Exp(-r * r * 7f) + 0.45f * Mathf.Exp(-r * r * 40f)) * Edge(r));
            Spark = Radial("FxSpark", 32, r => Mathf.Clamp01(Mathf.Exp(-r * r * 22f) + 0.25f * Mathf.Exp(-r * r * 4f)) * Edge(r));
            Ring = Radial("FxRing", 128, r =>
            {
                float d = (r - 0.82f) / 0.07f;
                float inner = r < 0.82f ? 0.12f * Mathf.Pow(r / 0.82f, 3f) : 0f;
                return Mathf.Clamp01(Mathf.Exp(-d * d) + inner) * Edge(r);
            });
            Flare = Paint("FxFlare", 64, (x, y) =>
            {
                float r = Mathf.Sqrt(x * x + y * y);
                float star = Mathf.Exp(-Mathf.Abs(x) * 28f) * Mathf.Exp(-Mathf.Abs(y) * 2.6f) + Mathf.Exp(-Mathf.Abs(y) * 28f) * Mathf.Exp(-Mathf.Abs(x) * 2.6f);
                float u = (x + y) * 0.7071f, v = (x - y) * 0.7071f;
                star += 0.35f * (Mathf.Exp(-Mathf.Abs(u) * 34f) * Mathf.Exp(-Mathf.Abs(v) * 5f) + Mathf.Exp(-Mathf.Abs(v) * 34f) * Mathf.Exp(-Mathf.Abs(u) * 5f));
                return Mathf.Clamp01(star + Mathf.Exp(-r * r * 30f)) * Edge(r);
            });
            Smoke = Paint("FxSmoke", 64, (x, y) =>
            {
                float r = Mathf.Sqrt(x * x + y * y);
                float n = SampleNoise(Noise, x * 0.5f + 0.5f, y * 0.5f + 0.5f, 2);
                float body = Mathf.Clamp01(1f - Mathf.SmoothStep(0.25f, 1f, r + (n - 0.5f) * 0.35f));
                return body * (0.55f + 0.45f * n);
            });
            Line = new Texture2D(4, 64, TextureFormat.RGBA32, false) { name = "FxLine", wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[4 * 64];
            for (int y = 0; y < 64; y++)
            {
                float v = (y + 0.5f) / 64f * 2f - 1f;
                float a = Mathf.Clamp01(0.7f * Mathf.Exp(-v * v * 30f) + 0.3f * Mathf.Exp(-v * v * 5f)) * Edge(Mathf.Abs(v));
                for (int x = 0; x < 4; x++) px[y * 4 + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            Line.SetPixels32(px);
            Line.Apply(false, true);

            // Chain (Recharge's scale): links along u, one seen face on (an oval ring) and one edge on (a thin bar),
            // repeating; line renderers in Tile mode set how long a pair is.
            Chain = new Texture2D(64, 16, TextureFormat.RGBA32, true) { name = "FxChain", wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            var cp = new Color32[64 * 16];
            for (int y = 0; y < 16; y++)
            {
                float v = (y + 0.5f) / 16f * 2f - 1f;
                for (int x = 0; x < 64; x++)
                {
                    float u = (x + 0.5f) / 64f;
                    float da = u - 0.25f; if (da > 0.5f) da -= 1f;
                    float ax = da / 0.3f, ay = v / 0.75f;
                    float ra = Mathf.Sqrt(ax * ax + ay * ay);
                    float ring = Mathf.Exp(-((ra - 0.78f) / 0.2f) * ((ra - 0.78f) / 0.2f));
                    float db = u - 0.75f; if (db < -0.5f) db += 1f;
                    float bar = Mathf.Exp(-(v / 0.22f) * (v / 0.22f)) * (1f - Mathf.SmoothStep(0.8f, 1f, Mathf.Abs(db) / 0.3f));
                    float a = Mathf.Clamp01(Mathf.Max(ring, bar)) * Edge(Mathf.Abs(v));
                    cp[y * 64 + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            Chain.SetPixels32(cp);
            Chain.Apply(true, true);
        }

        static float Edge(float r) => 1f - Mathf.SmoothStep(0.85f, 1f, r);

        static Texture2D Radial(string name, int size, System.Func<float, float> alpha) =>
            Paint(name, size, (x, y) => alpha(Mathf.Sqrt(x * x + y * y)));

        /// <summary>x and y run -1..1 across the texture.</summary>
        static Texture2D Paint(string name, int size, System.Func<float, float, float> alpha)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float fx = (x + 0.5f) / size * 2f - 1f, fy = (y + 0.5f) / size * 2f - 1f;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha(fx, fy)) * 255f));
                }
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        // ---- Tiling value noise ----

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 2147483647);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }

        static float Value(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            int ax = ((x0 % period) + period) % period, ay = ((y0 % period) + period) % period;
            int bx = (ax + 1) % period, by = (ay + 1) % period;
            float a = Hash(ax, ay, seed), b = Hash(bx, ay, seed), c = Hash(ax, by, seed), d = Hash(bx, by, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Fbm(float u, float v, int basePeriod, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            int p = basePeriod;
            for (int o = 0; o < octaves; o++)
            {
                sum += Value(u * p, v * p, p, seed + o * 17) * amp;
                norm += amp; amp *= 0.5f; p *= 2;
            }
            return sum / norm;
        }

        static Texture2D MakeNoise(int size)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { name = "FxNoise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float r = Fbm(u, v, 4, 2, 1), g = Fbm(u, v, 8, 2, 5);
                    float b = Fbm(u, v, 4, 5, 9);
                    b = Mathf.Clamp01((b - 0.5f) * 1.8f + 0.5f);   // spread it so erosion sweeps evenly
                    float a = Fbm(u, v, 16, 2, 13);
                    px[y * size + x] = new Color32((byte)(r * 255f), (byte)(g * 255f), (byte)(b * 255f), (byte)(a * 255f));
                }
            t.SetPixels32(px);
            t.Apply(true, false);
            return t;
        }

        static float SampleNoise(Texture2D t, float u, float v, int channel)
        {
            Color c = t.GetPixelBilinear(u, v);
            return channel == 0 ? c.r : channel == 1 ? c.g : channel == 2 ? c.b : c.a;
        }
    }
}
