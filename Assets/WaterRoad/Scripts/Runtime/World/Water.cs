using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// The valley's water for people in it: how deep it is where you stand, whether you swim, and
    /// the river's current. One flat surface at WorldLayout.WaterLevel covers the river, the Sea and
    /// the ponds; it only counts over the terrain (the dungeon lies off the map, below it).
    ///
    /// The current (Bruce 12-14): too strong to swim across. In the river's deep channel it carries
    /// you downstream (west, to the sea: Bruce 12-24) and throws you back toward the bank you came from, faster than anyone
    /// swims, so the only ways over are the bridges. Plain arithmetic, nothing simulated: no fps cost.
    /// </summary>
    public static class Water
    {
        /// <summary>Waist deep on a 1.8 m person: deeper than this, you swim.</summary>
        public const float SwimDepth = 1.1f;
        /// <summary>Where a swimmer's feet hang below the surface (head and shoulders out).</summary>
        public const float FloatDepth = 1.35f;
        /// <summary>NavMesh area for deep water: land animals and people keep out of it, eels don't.</summary>
        public const int NavArea = 3;
        public static int LandMask => ~(1 << NavArea);

        /// <summary>Strongest push back toward your own bank, and downstream, in m/s (the best swimmer
        /// manages about 4).</summary>
        public const float PushBack = 5.2f, Downstream = 3.2f;
        /// <summary>Half the river channel the current runs in, from the middle (the deep part).</summary>
        public const float ChannelHalf = 22f;

        public static bool OnMap(Vector3 p) =>
            p.x > 0f && p.x < WorldLayout.SizeX && p.z > 0f && p.z < WorldLayout.SizeZ && p.y > -4f;

        /// <summary>Height of the terrain under p, or -inf off the map.</summary>
        public static float GroundY(Vector3 p)
        {
            Terrain land = Terrain.activeTerrain;
            if (land == null || !OnMap(p)) return float.NegativeInfinity;
            return land.SampleHeight(p) + land.GetPosition().y;
        }

        /// <summary>How deep the water is over the ground at p (0 on dry land or off the map).</summary>
        public static float Depth(Vector3 p)
        {
            // Off the map (the dungeon lies below it, off its edge) there is no river: GroundY is -inf
            // there, and the difference would read as bottomless water (swimming, drowning and murky
            // fog in the dungeon).
            float g = GroundY(p);
            return float.IsNegativeInfinity(g) ? 0f : Mathf.Max(0f, WorldLayout.WaterLevel - g);
        }

        /// <summary>Is someone with their feet at p swimming (for bodies we only see: other players)?</summary>
        public static bool Swimming(Vector3 feet) =>
            feet.y < WorldLayout.WaterLevel - SwimDepth + 0.25f && Depth(feet) > 0.75f;

        /// <summary>The river's pull on a swimmer at p, in m/s (zero outside the channel).</summary>
        public static Vector3 Current(Vector3 p)
        {
            if (!OnMap(p) || p.x < WorldLayout.MouthX) return Vector3.zero;
            float dz = p.z - WorldLayout.RiverZ(p.x);
            float a = Mathf.Abs(dz);
            if (a > ChannelHalf) return Vector3.zero;
            // Flat out in the middle, easing off toward the banks.
            float k = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5f, ChannelHalf, a));
            // Downstream: along the river's line, west, dying away into the sea.
            float slope = (WorldLayout.RiverZ(p.x + 1f) - WorldLayout.RiverZ(p.x - 1f)) * 0.5f;
            Vector3 along = new Vector3(-1f, 0f, -slope).normalized;
            Vector3 across = new Vector3(along.z, 0f, -along.x);   // toward +z (north)
            float side = dz >= 0f ? 1f : -1f;                         // back to the bank you are on
            float mouth = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WorldLayout.MouthX, WorldLayout.MouthX + 90f, p.x));
            return along * (Downstream * (0.35f + 0.65f * k) * mouth) + across * (side * PushBack * k);
        }
            // ---- The river's look (12-17, "Make the river water look great"): World/RiverLook.cs hands these to
        // the shaders (Shaders/WRWater.hlsl). The swim current above is unchanged by them. ----

        /// <summary>A stretch of rapids: water runs white from x1 down to x0, building up over the first
        /// <c>ramp</c> metres (the river flows toward -x). Strength 0..1.</summary>
        public readonly struct Rapid
        {
            public readonly float x0, x1, strength, ramp;
            public readonly string name;
            public Rapid(string name, float x0, float x1, float strength, float ramp) { this.name = name; this.x0 = x0; this.x1 = x1; this.strength = strength; this.ramp = ramp; }
        }

        /// <summary>The boulder run below the ruins
        /// (between the log bridge and the plank bridge at 1335).</summary>
        public static readonly Rapid[] Rapids =
        {
            new Rapid("the Ruin Rapids", 1150f, 1290f, 0.85f, 25f),
        };

        /// <summary>A step down in the river's surface (none yet: the valley's water is one height). For the
        /// bigger river past level 10: x where it drops, how far (m), and half the length of the slope.</summary>
        public static readonly Vector3[] Ledges = new Vector3[0];

        /// <summary>The boulders standing in the Ruin Rapids: (x, metres across from the river's middle, radius).
        /// The world builder sets a rock on each; the shader bends the current round them.</summary>
        public static readonly Vector3[] Boulders = MakeBoulders();

        static Vector3[] MakeBoulders()
        {
            var rnd = new System.Random(1290);
            var list = new System.Collections.Generic.List<Vector3>();
            int guard = 0;
            while (list.Count < 16 && guard++ < 400)
            {
                float x = 1165f + (float)rnd.NextDouble() * 110f;
                float across = ((float)rnd.NextDouble() * 2f - 1f) * 13f;
                float r = 0.7f + (float)rnd.NextDouble() * 0.9f;
                bool clear = true;
                foreach (var b in list)
                    if (new Vector2(b.x - x, b.y - across).magnitude < b.z + r + 3.5f) { clear = false; break; }
                if (clear) list.Add(new Vector3(x, across, r));
            }
            return list.ToArray();
        }

        /// <summary>A boulder's centre in the world (on the water line).</summary>
        public static Vector3 BoulderAt(Vector3 b) => new Vector3(b.x, WorldLayout.WaterLevel, WorldLayout.RiverZ(b.x) + b.y);

        /// <summary>The water's surface height at x: the level, stepped down at each ledge (Ledges). The
        /// swim and drowning code still reads WorldLayout.WaterLevel; switch it to this when the first
        /// ledge goes in.</summary>
        public static float SurfaceY(float x)
        {
            float y = WorldLayout.WaterLevel;
            foreach (var l in Ledges) y -= l.y * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(l.x - l.z, l.x + l.z, x));
            return y;
        }

        /// <summary>0..1: how hard the water runs at x beyond the plain current (the shader's WR_Rapid).</summary>
        public static float RapidAt(float x)
        {
            float r = 0f;
            foreach (var q in Rapids)
            {
                float k = q.strength * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(q.x0, q.x0 + 30f, x))
                        * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(q.x1 - Mathf.Max(q.ramp, 0.02f), q.x1 + 0.01f, x)));
                r = Mathf.Max(r, k);
            }
            return r;
        }
    }
}
