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
        /// <summary>The river's wading shelf along both banks (the whole bed was this, wadeable, until 12-14).</summary>
        public const float ShelfBed = 7.8f;
        /// <summary>The channel's bed: 2.4 m under the surface, over your head, so you swim there (and the
        /// current takes you: World/Water.cs). Deepest within 6 m of the middle, back to the shelf by 15 m.</summary>
        public const float RiverBed = 6.6f;
        public static float ChannelCut(float x, float z) =>
            (ShelfBed - RiverBed) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6f, 15f, Mathf.Abs(z - RiverZ(x)))));
        public const float GroundBase = 12f;

        public const float ForestEnd = 1100f;      // x where the Plains begin
        public const float MountainBand = 140f;    // mountains rise within this many metres of an edge
        public const float WallInset = 95f;        // invisible walls this far in from each edge

        /// <summary>The Landing: the one town, where the meadow meets the woods, 200 m east of Ruth (Bruce 12-24; until
        /// then the Edge at x 930 and a hamlet at the Ford). Its hearth is 62 m north of the river's middle.</summary>
        public const float VillageX = 330f;
        public static bool InVillage(Vector3 p, float r = 34f) =>
            (new Vector2(p.x, p.z) - new Vector2(VillageX, RiverZ(VillageX) + 62f)).sqrMagnitude < r * r;
        public const float StartX = 110f;
        /// <summary>The Waking Camp's firepit, beside the Waking Stone: Ruth's fire and her hut, a few steps from where you wake.</summary>
        public const float CampX = 136f;
        /// <summary>Where new arrivals wake: right by the Waking Stone, between it and the water.</summary>
        public const float WakeX = 146f;

        /// <summary>Monoliths along the north bank: 3 in the Forest, 2 in the Plains. (A sixth, broken, stands
        /// under the north mountains and is held by Greg's Chosen: the world builder places it.)</summary>
        public static readonly float[] MonolithX = { 150f, 500f, 850f, 1250f, 1650f };
        public static readonly string[] MonolithNames =
            { "the Waking Stone", "the Ford Stone", "the Pine Stone", "the Grass Stone", "the Far Stone" };

        /// <summary>The Sea: at the west end, where everyone wakes, the river's far (south) side opens
        /// into wide water to the mountains, so from the start it reads as an ocean with no far shore.
        /// Full width until SeaEnd, gone by SeaEnd + SeaFade. The west end is open sea too (Bruce 12-24; a great
        /// wall stood there until then): the river comes from the east and runs out into it.</summary>
        public const float SeaEnd = 420f, SeaFade = 160f;
        /// <summary>The river's mouth: its current dies away into the sea from MouthX + 90 down to here.</summary>
        public const float MouthX = 20f;
        /// <summary>The invisible wall off the west beach, where wading turns to swimming.</summary>
        public const float WestWall = 84f;

        /// <summary>The west coast: 1 on dry land (from about x 108), 0 out where the sea bed lies. The beach between
        /// wanders; steeper ground falls away over a longer stretch, so the mountains end in headlands, not a cut.</summary>
        public static float WestLand(float x, float z)
        {
            float wob = (Mathf.PerlinNoise(z * 0.021f + 7.7f, 3.3f) - 0.5f) * 12f + (Mathf.PerlinNoise(z * 0.09f + 1.4f, 8.1f) - 0.5f) * 4f;
            float head = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SizeZ - MountainBand - 10f, SizeZ - 40f, z));
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Mathf.Lerp(58f, 6f, head), 106f, x + wob));
        }

        /// <summary>1 where the Sea is full, 0 east of it.</summary>
        public static float Sea(float x) => 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SeaEnd, SeaEnd + SeaFade, x));

        /// <summary>Distance from the water's middle that the banks are shaped by: the river's own on the
        /// north side, and pushed out by the Sea on the south side.</summary>
        public static float ShoreDistance(float x, float z)
        {
            float dz = z - RiverZ(x);
            return dz >= 0f ? dz : Mathf.Max(0f, -dz - Sea(x) * 420f);
        }

        public static float RiverZ(float x) => 400f + 60f * Mathf.Sin(x / 300f) + 25f * Mathf.Sin(x / 97f);

        public static Vector3 OnBank(float x, float offset) => new Vector3(x, 0, RiverZ(x) + offset);

        public static string BiomeAt(Vector3 p) => p.x < ForestEnd ? "forest" : "plains";
        public static string BiomeName(string biome) => biome == "plains" ? "the Plains" : "the Starting Forest";

        /// <summary>Distance to the nearest map edge (the mountains are within MountainBand of it).</summary>
        public static float EdgeDistance(float x, float z) => Mathf.Min(Mathf.Min(x, SizeX - x), Mathf.Min(z, SizeZ - z));
        /// <summary>The same, but the west edge doesn't count: there is sea there, no mountains.</summary>
        public static float MountainDistance(float x, float z) => Mathf.Min(SizeX - x, Mathf.Min(z, SizeZ - z));
    }
}
