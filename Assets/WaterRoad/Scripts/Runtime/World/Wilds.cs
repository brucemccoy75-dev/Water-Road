using System.Collections.Generic;
using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// The shape of the woods and the hill, shared by the world builder (carving, paint, tree
    /// density, set pieces) and the game (canopy darkness, the minimap's walked trails, the pond
    /// eels). Everything here is a pure function of fixed numbers, so server and client agree.
    ///
    /// Trails are loops that leave the bank path and come back to it, each ending near a monolith:
    /// you can always turn round, or keep going and come out at the river. Clearings sit on the
    /// trails; landmarks stand above the canopy so you can steer by them.
    /// </summary>
    public static class Wilds
    {
        public const float TrailWidth = 4.5f;          // two abreast
        public const float FordX = 590f;               // the Sea is gone by here, so the far bank is close
        public const float BridgeX = 1010f;
        /// <summary>Plank bridges (12-14): the river can't be swum, so these and the log bridge are the
        /// only ways over. The Ford's is the road to the Reborn town; two more cross into the Plains' far side.</summary>
        public static readonly float[] PlankBridgeX = { FordX, 1335f, 1765f };

        /// <summary>Every way over the river: the marker at the middle of each bridge.</summary>
        public static readonly string[] BridgeMarkers = { "ford", "log_bridge", "bridge_1335", "bridge_1765" };

        public sealed class Trail
        {
            public string id, name;
            public Vector2[] pts;     // centreline, about a metre apart
            public float[] along;     // metres from the start at each point
            public bool bench;        // cut into the hill at a steady grade
            public float Length => along[along.Length - 1];
        }

        public sealed class Glade
        {
            public string id, name;
            public Vector2 c;
            public float r;
            public Glade(string id, string name, float x, float z, float r) { this.id = id; this.name = name; c = new Vector2(x, z); this.r = r; }
        }

        public enum Zone { River, Edge, Wood, Deep, Glade, Plains, Hill }

        // The loops start and end on the bank path: the Halo Walk ends and the Bone Tree loop begins at the Ford
        // (x 500); the Charcoal loop leaves it past the Pine Stone, where the old settlers lived until 12-24;
        // the South Woods trail comes back over the bridge just east of there.
        /// <summary>The bank path's centreline at x.</summary>
        public static Vector2 B(float x) => new Vector2(x, WorldLayout.RiverZ(x) + 24f);
        static Vector2 South(float x, float off) => new Vector2(x, WorldLayout.RiverZ(x) - off);
        static Vector2 V(float x, float z) => new Vector2(x, z);

        public static Vector2 Village => new Vector2(WorldLayout.VillageX, WorldLayout.RiverZ(WorldLayout.VillageX) + 62f);
        public static Vector2 Halo => new Vector2(392f, WorldLayout.RiverZ(392f) + 112f);

        // ---- Landmarks you steer by ----
        public static readonly Vector2 BoneTree = new Vector2(835f, 628f);
        public static readonly Vector2 Mast = new Vector2(760f, 175f);
        public static readonly Vector2 HillTop = new Vector2(1478f, 540f);
        public const float HillHeight = 60f;
        /// <summary>The plunge pool at the foot of the hill's east cliff.</summary>
        public static readonly Vector2 Pool = new Vector2(1524f, 540f);
        public const float PoolRadius = 14f;

        public static readonly Glade[] Glades =
        {
            new Glade("glade_stones", "the Stone Ring", 318f, 610f, 36f),
            new Glade("glade_halo", "the Halo Glade", 412f, 545f, 30f),
            new Glade("glade_perfect", "the Too-Perfect Glade", 700f, 590f, 42f),
            new Glade("glade_charcoal", "the Charcoal Clearing", 985f, 555f, 38f),
            new Glade("glade_hollow", "the Drowned Hollow", 640f, 250f, 46f),
            new Glade("glade_moss", "the Moss Lantern Glade", 912f, 235f, 34f),
        };

        public static Glade FindGlade(string id)
        {
            foreach (var g in Glades) if (g.id == id) return g;
            return null;
        }

        /// <summary>The Drowned Hollow's pond (the eels' second home).</summary>
        public static Vector2 HollowPond => Glades[4].c + new Vector2(6f, 4f);
        public const float HollowPondRadius = 17f;

        /// <summary>Gaps kept in the tree line so a landmark shows from a clearing: (glade, landmark).</summary>
        public static readonly (int glade, Vector2 at)[] Sightlines =
        {
            (0, new Vector2(150f, 484f)), (1, new Vector2(500f, 468f)), (2, BoneTree), (3, BoneTree),
            (4, Mast), (5, Mast), (5, BoneTree), (3, HillTop),
        };

        // ---- The Waking Meadow (Bruce 12-22) ----

        /// <summary>Where the meadow gives way to the woods (its other sides are the great wall in the west, the
        /// north wall and the river).</summary>
        public const float MeadowEnd = 288f;
        /// <summary>Nothing past here is meadow, however far the tree line wanders.</summary>
        public const float MeadowMaxX = 345f;

        /// <summary>1 in the rolling meadow round the Waking Stone, 0 in the woods. A plain rectangle with one soft
        /// side: the tree line wanders and blends over about 40 m, and bows out round the Stone Ring so the
        /// ring keeps its trees.</summary>
        public static float Meadow(float x, float z)
        {
            if (x > MeadowMaxX || z < WorldLayout.RiverZ(x)) return 0f;
            float wander = (Mathf.PerlinNoise(z * 0.022f + 12.7f, x * 0.012f + 4.4f) - 0.5f) * 26f
                         + (Mathf.PerlinNoise(x * 0.06f + 31.2f, z * 0.06f + 8.9f) - 0.5f) * 16f;
            float m = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-20f, 20f, x - MeadowEnd - wander));
            if (m <= 0f) return 0f;
            Glade ring = Glades[0];
            return m * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ring.r + 4f, ring.r + 24f, Vector2.Distance(new Vector2(x, z), ring.c)));
        }

        // ---- Trails ----

        static Trail[] trails;
        public static IReadOnlyList<Trail> Trails { get { Build(); return trails; } }

        static void Build()
        {
            if (trails != null) return;
            var list = new List<Trail>
            {
                Make("trail_a", "the Halo Walk", false,
                    B(175f), V(205f, 503f), V(211f, 546f), V(255f, 563f), V(300f, 578f), V(318f, 610f), V(352f, 596f),
                    V(412f, 545f), V(470f, 600f), V(530f, 560f), B(505f)),
                Make("trail_b", "the Bone Tree loop", false,
                    B(520f), V(590f, 530f), V(655f, 575f), V(700f, 590f), V(750f, 586f), V(800f, 604f), V(835f, 611f),
                    V(860f, 580f), V(850f, 520f), B(860f)),
                Make("trail_c", "the Charcoal loop", false,
                    B(912f), V(924f, 468f), V(934f, 508f), V(985f, 555f), V(1050f, 600f), V(1090f, 560f), V(1110f, 500f), B(1120f)),
                Make("trail_d", "the South Woods", false,
                    // Past the Drowned Hollow the trail keeps to the woods behind the Reborn's estate, by the mast, and
                    // comes out at the Moss Lantern Glade. The way to their gate is trail_e.
                    B(FordX), South(FordX, 0f), South(FordX, 26f), V(578f, 350f), V(560f, 292f), V(632f, 238f), V(690f, 182f),
                    V(775f, 181f), V(850f, 178f), V(912f, 235f), V(950f, 285f), South(BridgeX, 30f), South(BridgeX, 0f), B(BridgeX)),
                HillTrail(),
                Make("trail_e", "the River Road", false,
                    // From the Ford bridge along the bank to the estate's great gate.
                    South(FordX, 26f), V(618f, 424f), V(660f, 420f), V(688f, 416f), V(700f, 404f)),
            };
            trails = list.ToArray();
        }

        static Trail Make(string id, string name, bool bench, params Vector2[] ctrl)
        {
            var pts = new List<Vector2>();
            for (int i = 0; i < ctrl.Length - 1; i++)
            {
                Vector2 p0 = ctrl[Mathf.Max(0, i - 1)], p1 = ctrl[i], p2 = ctrl[i + 1], p3 = ctrl[Mathf.Min(ctrl.Length - 1, i + 2)];
                int n = Mathf.Max(2, Mathf.CeilToInt(Vector2.Distance(p1, p2)));
                for (int k = 0; k < n; k++) pts.Add(CatmullRom(p0, p1, p2, p3, k / (float)n));
            }
            pts.Add(ctrl[ctrl.Length - 1]);
            var along = new float[pts.Count];
            for (int i = 1; i < pts.Count; i++) along[i] = along[i - 1] + Vector2.Distance(pts[i - 1], pts[i]);
            return new Trail { id = id, name = name, pts = pts.ToArray(), along = along, bench = bench };
        }

        static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        /// <summary>The old trail up Watch Hill: from the bank path to a pair of leaning posts, then five
        /// switchbacks across the south face, each leg a little higher and shorter, to the summit.</summary>
        static Trail HillTrail()
        {
            var c = new List<Vector2> { B(1415f), V(1428f, 430f) };
            Vector2 A(float r, float deg) => HillTop + new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad)) * r;
            // (radius, from angle, to angle): south is -90.
            (float r, float a0, float a1)[] legs = { (88f, -112f, -64f), (72f, -66f, -148f), (56f, -144f, -64f), (40f, -66f, -146f), (25f, -140f, -72f) };
            foreach (var (r, a0, a1) in legs)
            {
                int n = Mathf.Max(3, Mathf.CeilToInt(Mathf.Abs(a1 - a0) / 14f));
                for (int k = 0; k <= n; k++) c.Add(A(r, Mathf.Lerp(a0, a1, k / (float)n)));
            }
            c.Add(A(9f, -88f));
            return Make("trail_h", "the Watch Hill trail", true, c.ToArray());
        }

        /// <summary>Where the climb starts (the leaning posts) and the turns of the switchbacks.</summary>
        public static Vector2 HillTrailhead => V(1428f, 430f);
        public static Vector2 Waystation => HillTop + new Vector2(Mathf.Cos(-158f * Mathf.Deg2Rad), Mathf.Sin(-158f * Mathf.Deg2Rad)) * 66f;

        // ---- Distance to the nearest trail (a hash grid of segments) ----

        const float Cell = 16f;
        static Dictionary<long, List<(int t, int i)>> grid;

        static long Key(int cx, int cz) => ((long)cx << 32) ^ (uint)cz;

        static void BuildGrid()
        {
            if (grid != null) return;
            Build();
            grid = new Dictionary<long, List<(int, int)>>();
            for (int t = 0; t < trails.Length; t++)
            {
                Vector2[] p = trails[t].pts;
                for (int i = 0; i < p.Length - 1; i++)
                {
                    Vector2 a = p[i], b = p[i + 1];
                    int x0 = Mathf.FloorToInt(Mathf.Min(a.x, b.x) / Cell), x1 = Mathf.FloorToInt(Mathf.Max(a.x, b.x) / Cell);
                    int z0 = Mathf.FloorToInt(Mathf.Min(a.y, b.y) / Cell), z1 = Mathf.FloorToInt(Mathf.Max(a.y, b.y) / Cell);
                    for (int cx = x0; cx <= x1; cx++)
                        for (int cz = z0; cz <= z1; cz++)
                        {
                            long k = Key(cx, cz);
                            if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<(int, int)>();
                            l.Add((t, i));
                        }
                }
            }
        }

        /// <summary>Metres to the nearest trail centreline (capped at 16), which trail and how far along it.</summary>
        public static float TrailDistance(float x, float z, out int trail, out float along)
        {
            BuildGrid();
            trail = -1; along = 0f;
            float best = Cell * Cell;
            int cx = Mathf.FloorToInt(x / Cell), cz = Mathf.FloorToInt(z / Cell);
            var q = new Vector2(x, z);
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (!grid.TryGetValue(Key(cx + dx, cz + dz), out var l)) continue;
                    foreach (var (t, i) in l)
                    {
                        Vector2 a = trails[t].pts[i], b = trails[t].pts[i + 1], ab = b - a;
                        float u = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
                        float d = (a + ab * u - q).sqrMagnitude;
                        if (d < best) { best = d; trail = t; along = Mathf.Lerp(trails[t].along[i], trails[t].along[i + 1], u); }
                    }
                }
            return Mathf.Sqrt(best);
        }

        public static float TrailDistance(float x, float z) => TrailDistance(x, z, out _, out _);

        // ---- Watch Hill ----

        /// <summary>How far the hill reaches from its summit in this direction: a long gentle south face for
        /// the trail, a short west side down to the raiders, the north run into the mountains, the east a cliff.</summary>
        public static float HillReach(float ang)
        {
            float s = Mathf.Sin(ang), c = Mathf.Cos(ang);
            float south = Mathf.Max(0f, -s), north = Mathf.Max(0f, s), east = Mathf.Max(0f, c), west = Mathf.Max(0f, -c);
            return (south * south * 118f + north * north * 96f + east * east * 30f + west * west * 104f);
        }

        /// <summary>Metres the hill adds to the ground at a point (before the trail's bench and the pool).</summary>
        public static float HillLift(float x, float z)
        {
            Vector2 d = new Vector2(x, z) - HillTop;
            float dist = d.magnitude;
            if (dist > 130f) return 0f;
            float ang = Mathf.Atan2(d.y, d.x);
            float reach = HillReach(ang);
            float u = dist / Mathf.Max(1f, reach);
            if (u >= 1f) return 0f;
            // A broad dome with a flattish crown, and crags: rougher high up.
            float dome = Mathf.Pow(1f - u * u, 1.7f);
            // The east side keeps its height out to a sheer drop: the cliff over the plunge pool.
            float eastW = Mathf.InverseLerp(0.55f, 0.85f, Mathf.Cos(ang));
            if (eastW > 0f)
            {
                float cliff = u < 0.8f ? 1f - 0.35f * u * u : Mathf.Lerp(1f - 0.35f * 0.64f, 0f, Mathf.InverseLerp(0.8f, 0.9f, u));
                dome = Mathf.Lerp(dome, cliff, eastW);
            }
            float crag = (Mathf.PerlinNoise(x * 0.045f + 300f, z * 0.045f + 90f) - 0.5f) * 7f * (1f - u) + (Mathf.PerlinNoise(x * 0.11f, z * 0.11f) - 0.5f) * 2.5f * (1f - u);
            float top = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(14f, 6f, dist));   // a level summit for the stones
            float h = HillHeight * dome + crag * (1f - top);
            return Mathf.Max(0f, h);
        }

        /// <summary>The pool basin under the cliff: metres to dig below the water line (0 outside).</summary>
        public static float PoolDepth(float x, float z)
        {
            float d = Vector2.Distance(new Vector2(x, z), Pool);
            if (d > PoolRadius + 6f) return 0f;
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PoolRadius - 4f, PoolRadius + 6f, d));
        }

        // ---- Greg's rock: the outcrop east of Watch Hill that only his bridge reaches (Bruce 12-14) ----

        /// <summary>The middle of the rock, a sheer-sided outcrop past the plunge pool. Greg's town stands on it.</summary>
        public static readonly Vector2 Rock = new Vector2(1594f, 552f);
        /// <summary>Ground height on top of the rock (absolute), a little under the bridge's hill end.</summary>
        public const float RockTop = 66f;
        /// <summary>Where the bridge leaves Watch Hill (just east of the summit stones) and where it lands on the rock.</summary>
        public static readonly Vector2 BridgeHill = new Vector2(1491f, 546f);
        public static readonly Vector2 BridgeRock = new Vector2(1556f, 551f);
        public const float BridgeHalf = 1.7f;
        /// <summary>Greg's tent at the back (east end) of the town: he and his two Commanders wait inside.</summary>
        public static readonly Vector2 GregTent = new Vector2(1624f, 553f);

        /// <summary>How far the rock's edge is from its middle in this direction: an oval (50 m east-west,
        /// 40 m north-south) with a ragged rim.</summary>
        public static float RockRadius(float ang)
        {
            float c = Mathf.Cos(ang), s = Mathf.Sin(ang);
            float r = 1f / Mathf.Sqrt(c * c / (50f * 50f) + s * s / (40f * 40f));
            float rag = (Mathf.PerlinNoise(c * 1.4f + 5.3f, s * 1.4f + 9.1f) - 0.5f) * 0.16f + (Mathf.PerlinNoise(c * 4f + 1.7f, s * 4f + 3.3f) - 0.5f) * 0.06f;
            return r * (1f + rag);
        }

        /// <summary>1 on top of the rock, 0 off it; the cliff between is about three metres wide, so its sides are sheer.</summary>
        public static float RockWeight(float x, float z)
        {
            Vector2 d = new Vector2(x, z) - Rock;
            float m = d.magnitude;
            if (m > 62f) return 0f;
            float u = m / RockRadius(Mathf.Atan2(d.y, d.x));
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.975f, 1.035f, u));
        }

        /// <summary>Greg's lagoon (Bruce 12-19, the sea-temple picture): tidal water and wet rock shelves round the
        /// west foot of the rock, the gorge the bridge crosses. 1 in the lagoon, 0 outside it.</summary>
        public static float LagoonWeight(float x, float z)
        {
            Vector2 d = new Vector2(x, z) - Rock;
            float m = d.magnitude;
            if (m > 90f) return 0f;
            float ang = Mathf.Atan2(d.y, d.x);
            float a = Mathf.Abs(Mathf.DeltaAngle(ang * Mathf.Rad2Deg, 182f));
            float arc = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(48f, 72f, a));
            float e = m - RockRadius(ang);
            if (e < -2f) return 0f;
            return arc * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(16f, 28f, e)));
        }

        /// <summary>On the rock, at least margin metres in from its edge.</summary>
        public static bool OnRock(float x, float z, float margin = 0f)
        {
            Vector2 d = new Vector2(x, z) - Rock;
            return d.magnitude < RockRadius(Mathf.Atan2(d.y, d.x)) * 0.975f - margin;
        }

        // ---- Zones, density, canopy ----

        // ---- Where the woods give way: the transition band and the mountain foot ----

        /// <summary>Half the width of the band where the forest thins out into the Plains.</summary>
        public const float BandHalf = 110f;

        /// <summary>0 in the woods, 1 out on the Plains. The band is about 220 m wide and its line is
        /// ragged at two scales (a wander and long tongues), so the forest edge is never straight.</summary>
        public static float Openness(float x, float z)
        {
            if (x < WorldLayout.ForestEnd - BandHalf - 160f) return 0f;
            if (x > WorldLayout.ForestEnd + BandHalf + 160f) return 1f;
            float e = x - WorldLayout.ForestEnd
                    - (Mathf.PerlinNoise(x * 0.02f, z * 0.02f) - 0.5f) * 90f
                    - (Mathf.PerlinNoise(z * 0.013f + 3.1f, x * 0.002f + 8.7f) - 0.5f) * 130f;
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-BandHalf, BandHalf, e));
        }

        /// <summary>1 in the middle of the transition band, 0 deep in the woods or out on the Plains.</summary>
        public static float Band(float x, float z)
        {
            float o = Openness(x, z);
            return 4f * o * (1f - o);
        }

        /// <summary>0 in the valley, rising to 1 at the wall where the woods meet the mountains (ragged).</summary>
        public static float MountainFoot(float x, float z)
        {
            float e = Mathf.Min(z, WorldLayout.SizeZ - z) + (Mathf.PerlinNoise(x * 0.025f + 41f, z * 0.025f + 17f) - 0.5f) * 40f;
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WorldLayout.WallInset + 5f, WorldLayout.MountainBand + 45f, e));
        }

        /// <summary>The kept views of Watch Hill from where the trees thin out: off the bank path and
        /// off the Charcoal loop's far bend, a wedge that widens towards the hill.</summary>
        public static bool InHillView(float x, float z)
        {
            var q = new Vector2(x, z);
            foreach (Vector2 from in HillViewFrom)
            {
                Vector2 d = HillTop - from;
                float len = d.magnitude;
                float t = Vector2.Dot(q - from, d / len);
                if (t < 0f || t > len - 60f) continue;
                float off = Vector2.Distance(q, from + d / len * t);
                if (off < 9f + t * 0.07f) return true;
            }
            return false;
        }

        static readonly Vector2[] HillViewFrom = { B(1040f), B(1110f), V(1090f, 560f) };

        public static bool InForest(float x, float z) => Openness(x, z) < 0.5f;

        /// <summary>0 outside clearings, 1 well inside one; the edge is ragged.</summary>
        public static float GladeAmount(float x, float z, out Glade glade)
        {
            glade = null;
            float best = 0f;
            foreach (var g in Glades)
            {
                Vector2 d = new Vector2(x, z) - g.c;
                float m = d.magnitude;
                if (m > g.r * 1.4f) continue;
                float ang = Mathf.Atan2(d.y, d.x);
                float ragged = 1f + (Mathf.PerlinNoise(Mathf.Cos(ang) * 1.6f + g.c.x * 0.01f, Mathf.Sin(ang) * 1.6f + g.c.y * 0.01f) - 0.5f) * 0.45f;
                float v = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.82f, 1.02f, m / (g.r * ragged)));
                if (v > best) { best = v; glade = g; }
            }
            return best;
        }

        public static Zone ZoneAt(float x, float z)
        {
            if (GladeAmount(x, z, out _) > 0.5f) return Zone.Glade;
            if (Vector2.Distance(new Vector2(x, z), HillTop) < 110f && HillLift(x, z) > 4f) return Zone.Hill;
            if (!InForest(x, z)) return Zone.Plains;
            float r = WorldLayout.ShoreDistance(x, z);
            if (r < 20f) return Zone.River;
            if (r < 70f) return Zone.Edge;
            return r < 170f ? Zone.Wood : Zone.Deep;
        }

        /// <summary>How dense the woods are by distance from the water (before trails and clearings):
        /// a light edge wood with gaps, the wood, and the deepwood at its thickest.</summary>
        public static float ZoneDensity(float x, float z)
        {
            float r = WorldLayout.ShoreDistance(x, z);
            if (r < 17f) return 0f;
            float d = Mathf.Lerp(0.55f, 0.82f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(55f, 90f, r)));
            d = Mathf.Lerp(d, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(150f, 190f, r)));
            if (r < 75f && Mathf.PerlinNoise(x * 0.028f + 13f, z * 0.028f + 51f) < 0.36f) d *= 0.2f;   // gaps in the edge wood
            return d;
        }

        /// <summary>0 inside r of a cleared spot, 1 past far: no roof of leaves there, so no dark.</summary>
        static float OpenSky(float x, float z, float cx, float cz, float r, float far) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(r, far, Vector2.Distance(new Vector2(x, z), new Vector2(cx, cz))));

        /// <summary>How closed-in it feels here, 0 (open sky) to 1 (deepwood): drives the darkness and fog.</summary>
        public static float Canopy(float x, float z)
        {
            float open = Openness(x, z);
            if (open > 0.97f) return 0f;
            float r = WorldLayout.ShoreDistance(x, z);
            float c = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(22f, 60f, r)) * 0.55f + Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(90f, 190f, r)) * 0.45f;
            c *= 1f - GladeAmount(x, z, out _);
            c *= OpenSky(x, z, WorldLayout.VillageX, WorldLayout.RiverZ(WorldLayout.VillageX) + 62f, 38f, 62f);   // the Landing's cleared ground
            c *= OpenSky(x, z, 585f, WorldLayout.RiverZ(585f) + 92f, 9f, 20f);   // the burned clearing
            // The dark lifts across the band as the trees thin, so leaving the woods is stepping into light;
            // it lifts a little at the mountain foot too.
            float edge = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.8f, open));
            edge *= 1f - 0.45f * MountainFoot(x, z);
            // Open sky over the meadow, and over the estate: nothing taller than a hedge grows inside its fence.
            return Mathf.Clamp01(c * edge * (1f - Meadow(x, z)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-6f, 14f, EstateLayout.Distance(x, z))));
        }

        /// <summary>Inside a kept view toward a landmark, just past a clearing's edge.</summary>
        public static bool InSightline(float x, float z)
        {
            var q = new Vector2(x, z);
            foreach (var (gi, at) in Sightlines)
            {
                Glade g = Glades[gi];
                Vector2 d = q - g.c, toward = at - g.c;
                float m = d.magnitude;
                if (m < g.r * 0.8f || m > g.r + 55f) continue;
                if (Vector2.Angle(d, toward) < 7f) return true;
            }
            return false;
        }

        /// <summary>Is this point in the Drowned Hollow's pond or the estate's (for the eels that live there)?</summary>
        public static bool InPond(Vector3 p, float margin) => Vector2.Distance(new Vector2(p.x, p.z), HollowPond) < HollowPondRadius - 3f + margin
            || EstateLayout.PondDistance(p.x, p.z) < EstateLayout.PondRadius - 3f + margin;
    }
}
