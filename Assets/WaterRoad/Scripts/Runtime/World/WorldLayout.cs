using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// The shape of the MVP valley, shared by the editor world builder and the server
    /// (zones, biome checks). The river runs along +X; the Starting Forest is the west half
    /// and the Plains the east half, with mountains on every side.
    /// </summary>
    public static class WorldLayout
    {
        public const float SizeX = 2000f;
        public const float SizeZ = 800f;
        public const float MaxHeight = 160f;

        public const float WaterLevel = 9f;
        public const float RiverBed = 7.8f;
        public const float GroundBase = 12f;

        public const float ForestEnd = 1100f;      // x where the Plains begin
        public const float MountainBand = 140f;    // mountains rise within this many metres of an edge
        public const float WallInset = 95f;        // invisible walls this far in from each edge

        public const float VillageX = 240f;
        public const float StartX = 110f;

        /// <summary>Monoliths along the north bank: 3 in the Forest, 2 in the Plains.</summary>
        public static readonly float[] MonolithX = { 150f, 500f, 850f, 1250f, 1650f };
        public static readonly string[] MonolithNames =
            { "the Waking Stone", "the Ford Stone", "the Pine Stone", "the Grass Stone", "the Far Stone" };

        public static float RiverZ(float x) => 400f + 60f * Mathf.Sin(x / 300f) + 25f * Mathf.Sin(x / 97f);

        public static Vector3 OnBank(float x, float offset) => new Vector3(x, 0, RiverZ(x) + offset);

        public static string BiomeAt(Vector3 p) => p.x < ForestEnd ? "forest" : "plains";
        public static string BiomeName(string biome) => biome == "plains" ? "the Plains" : "the Starting Forest";

        /// <summary>Distance to the nearest map edge (the mountains are within MountainBand of it).</summary>
        public static float EdgeDistance(float x, float z) => Mathf.Min(Mathf.Min(x, SizeX - x), Mathf.Min(z, SizeZ - z));
    }
}
