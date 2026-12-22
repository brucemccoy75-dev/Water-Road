using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// The valley's relief (Bruce 12-17, "Give the world depth"): the land used to vary by about 4 m
    /// away from the mountains, so nothing stood in front of anything else. Three additions, all laid
    /// on top of the old ground by WorldBuilder.Height and faded out near the river, the paths and the
    /// set pieces (WorldBuilder.Depth.cs builds that mask):
    ///  - the opening forest: long swells and dells (8 to 11 m, about 180 m apart, never steep);
    ///  - the Plains: badlands. Hand-placed buttes and mesas with sheer walls over scree, each with one
    ///    walkable ramp to the top; a broken red cliff wall along the far (south) bank;
    ///  - the south bank east of the Reborn town: terraced ground under the temple ruins.
    /// Hoodoos and the ruins themselves are models (Art/Blender/ruins.py), not terrain.
    /// </summary>
    public static class Relief
    {
        public struct Butte
        {
            public Vector2 c;
            public float r, h, rampDeg;
            public bool twoTier;
        }

        static Butte B(float x, float z, float r, float h, bool two, float rampDeg) =>
            new Butte { c = new Vector2(x, z), r = r, h = h, twoTier = two, rampDeg = rampDeg };

        /// <summary>Clear of the camps, Stones, Watch Hill, Greg's rock, the husks and the stalkers' grass.
        /// rampDeg: the way the ramp runs out from the rim (0 = +x, 90 = +z).</summary>
        public static readonly Butte[] Buttes =
        {
            B(1215f, 560f, 34f, 34f, false, 250f),
            B(1300f, 628f, 44f, 42f, true, 250f),
            B(1388f, 655f, 24f, 30f, false, 230f),
            B(1700f, 660f, 30f, 36f, false, 180f),   // clear of Greg's rock and the tor at 1540,650 (12-17)
            B(1834f, 468f, 26f, 28f, false, 200f),
            B(1432f, 205f, 30f, 32f, false, 80f),
            B(1850f, 230f, 30f, 30f, true, 110f),
        };

        /// <summary>Hoodoo clusters (rock pillars, models): centre and how many.</summary>
        public static readonly (Vector2 c, int n)[] Hoodoos =
        {
            (new Vector2(1292f, 505f), 7), (new Vector2(1866f, 566f), 6), (new Vector2(1250f, 668f), 5), (new Vector2(1640f, 230f), 5),
        };

        public const float RampSlopeDeg = 24f;

        static float SS(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }
        static float N(float x, float z) => Mathf.PerlinNoise(x, z);
        static float Fbm(float x, float z, float seed, int oct)
        {
            float s = 0f, a = 1f, t = 0f, f = 1f;
            for (int o = 0; o < oct; o++) { s += N(x * f + seed + o * 17.3f, z * f + seed * 0.7f + o * 9.1f) * a; t += a; a *= 0.5f; f *= 2f; }
            return s / t;
        }

        /// <summary>1 on the Plains, 0 in the forest.</summary>
        public static float Plains(float x) => SS(WorldLayout.ForestEnd - 40f, WorldLayout.ForestEnd + 80f, x);

        /// <summary>The opening forest's swells and dells (metres, about -9 to +13).</summary>
        public static float Swells(float x, float z)
        {
            float sw = (Fbm(x * 0.0055f, z * 0.0055f, 71f, 3) - 0.5f) * 24f;
            float rid = 1f - Mathf.Abs(Fbm(x * 0.009f, z * 0.009f, 72f, 3) * 2f - 1f);
            return sw + rid * rid * rid * 9f;
        }

        /// <summary>The Waking Meadow's own roll on top of the swells (12-22): rounded knolls 55 to 75 m apart, 0 to
        /// about 6 m, only ever upward so no hollow sinks to the water that lies under the valley.</summary>
        public static float MeadowRoll(float x, float z)
        {
            float bend = (N(x * 0.012f + 4.1f, z * 0.012f + 27.3f) - 0.5f) * 5f;   // so the rolls are not rows
            float a = 0.5f + 0.5f * Mathf.Sin(x * 0.088f + z * 0.034f + bend);
            float b = 0.5f + 0.5f * Mathf.Sin(z * 0.097f - x * 0.029f + bend * 0.8f + 1.7f);
            return (a * 0.45f + b * 0.55f) * 6f * (0.7f + 0.6f * N(x * 0.02f + 9f, z * 0.02f + 2f));
        }

        /// <summary>The butte's rim in this direction: a lobed circle with a little noise.</summary>
        static float RimRadius(in Butte b, float ang, float x, float z) =>
            b.r * (1f + 0.16f * Mathf.Sin(3f * ang + b.c.x) + 0.09f * Mathf.Sin(5f * ang + b.c.y) + (N(x * 0.05f, z * 0.05f) - 0.5f) * 0.2f);

        public static float ButteHeight(in Butte b, float x, float z, out float wall)
        {
            wall = 0f;
            float dx = x - b.c.x, dz = z - b.c.y;
            float dd = Mathf.Sqrt(dx * dx + dz * dz);
            if (dd > b.r * 1.4f + b.h / Mathf.Tan(RampSlopeDeg * Mathf.Deg2Rad) + 20f) return 0f;
            float ang = Mathf.Atan2(dz, dx);
            float rr = RimRadius(b, ang, x, z);
            wall = 1f - SS(rr - 1.6f, rr + 1.6f, dd);
            float talus = Mathf.Clamp01(1f - (dd - rr) / 14f) * 0.28f;
            float top = b.h * Mathf.Max(wall, talus);
            if (b.twoTier)
            {
                float inner = 1f - SS(rr * 0.55f - 1.4f, rr * 0.55f + 1.4f, dd);
                top = top * 0.62f + b.h * 0.38f * inner;
            }
            // The ramp: a 6 m wide road at a steady 24 degrees from the rim down and out. It leaves the top
            // at the rim in its own direction (the inner rim on a two-tier mesa), so it meets the top flush:
            // starting it at a fixed 0.7 r left a sheer step of up to 5 m where the rim bulged out (12-17).
            float ra = b.rampDeg * Mathf.Deg2Rad;
            float along = dx * Mathf.Cos(ra) + dz * Mathf.Sin(ra);
            float across = Mathf.Abs(-dx * Mathf.Sin(ra) + dz * Mathf.Cos(ra));
            float w = 0f;
            if (along > 0f && across < 7f)
            {
                float rim = RimRadius(b, ra, b.c.x + Mathf.Cos(ra) * b.r, b.c.y + Mathf.Sin(ra) * b.r);
                float start = (b.twoTier ? rim * 0.55f : rim) - 1.6f;
                float run = b.h / Mathf.Tan(RampSlopeDeg * Mathf.Deg2Rad);
                float rampH = b.h * (1f - Mathf.Clamp01((along - start) / run));
                w = 1f - SS(3.2f, 6.5f, across);
                top = Mathf.Max(top, rampH * w);
                if (w > 0.5f) wall *= 1f - w;
            }
            top += wall * (1f - w) * (N(x * 0.11f + 3f, z * 0.11f) - 0.5f) * 2.4f;   // a broken rim (smooth where the ramp arrives)
            return top;
        }

        /// <summary>The Plains' badlands, before the keep-out mask (metres).</summary>
        public static float Badlands(float x, float z)
        {
            float h = 0f;
            for (int i = 0; i < Buttes.Length; i++) h = Mathf.Max(h, ButteHeight(Buttes[i], x, z, out _));
            // The far (south) bank: a broken cliff wall 125-145 m back from the water, gaps where the noise dips.
            float dz = WorldLayout.RiverZ(x) - z;
            if (dz > 0f)
            {
                float on = SS(0.38f, 0.5f, Fbm(x * 0.006f, 3.1f, 85f, 2));
                float wallH = SS(122f, 140f, dz) * 22f * on * (0.8f + 0.4f * N(x * 0.02f, z * 0.02f));
                wallH *= SS(1340f, 1390f, x);   // west of here the south bank belongs to the temple ruins
                // A pass behind each plank bridge, so the far bank is never boxed in.
                for (int i = 1; i < Wilds.PlankBridgeX.Length; i++) wallH *= SS(28f, 60f, Mathf.Abs(x - Wilds.PlankBridgeX[i]));
                h = Mathf.Max(h, wallH);
            }
            return h * Plains(x);
        }

        /// <summary>True on or right under a cliff face (a butte wall), where nothing should spawn.</summary>
        public static bool OnCliff(float x, float z)
        {
            for (int i = 0; i < Buttes.Length; i++)
            {
                float hgt = ButteHeight(Buttes[i], x, z, out float wall);
                if (wall > 0.05f && wall < 0.95f) return true;
                if (hgt > 3f && wall >= 0.95f) return true;   // on top: reachable, but no camps up there
            }
            return false;
        }
    }
}
