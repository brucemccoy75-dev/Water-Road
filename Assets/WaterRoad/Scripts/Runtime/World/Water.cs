using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// The valley's water for people in it: how deep it is where you stand, whether you swim, and
    /// the river's current. One flat surface at WorldLayout.WaterLevel covers the river, the Sea and
    /// the ponds; it only counts over the terrain (the dungeon lies off the map, below it).
    ///
    /// The current (Bruce 12-14): too strong to swim across. In the river's deep channel it carries
    /// you downstream (east) and throws you back toward the bank you came from, faster than anyone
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
            feet.y < WorldLayout.WaterLevel - SwimDepth + 0.25f && Depth(feet) > SwimDepth - 0.15f;

        /// <summary>The river's pull on a swimmer at p, in m/s (zero outside the channel).</summary>
        public static Vector3 Current(Vector3 p)
        {
            if (!OnMap(p) || p.x < WorldLayout.MouthWallX) return Vector3.zero;
            float dz = p.z - WorldLayout.RiverZ(p.x);
            float a = Mathf.Abs(dz);
            if (a > ChannelHalf) return Vector3.zero;
            // Flat out in the middle, easing off toward the banks.
            float k = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5f, ChannelHalf, a));
            // Downstream: along the river's line, east.
            float slope = (WorldLayout.RiverZ(p.x + 1f) - WorldLayout.RiverZ(p.x - 1f)) * 0.5f;
            Vector3 along = new Vector3(1f, 0f, slope).normalized;
            Vector3 across = new Vector3(-along.z, 0f, along.x);   // toward +z (north)
            float side = dz >= 0f ? 1f : -1f;                         // back to the bank you are on
            return along * (Downstream * (0.35f + 0.65f * k)) + across * (side * PushBack * k);
        }
    }
}
