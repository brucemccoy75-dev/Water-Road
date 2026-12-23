using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// The Reborn's walled estate on the south bank (Bruce 12-23): the great gate by the river, a hedge maze you
    /// have to solve, the yard behind it and the iron-grown house. Shared by the world builder and the game, so the
    /// hedges, the pond's eels and the blank on the map all agree. The numbers are in EstateLayout.Data.cs.
    /// </summary>
    public static partial class EstateLayout
    {
        public static Vector2 World(Vector2 map) => new Vector2(OriginX - map.x, OriginZ + map.y);
        public static Vector2 World(float mx, float my) => new Vector2(OriginX - mx, OriginZ + my);
        public static Vector2 Map(float x, float z) => new Vector2(OriginX - x, z - OriginZ);
        public static Vector2 Map(Vector3 p) => Map(p.x, p.z);

        /// <summary>The middle of the clock tower, the thing you steer by.</summary>
        public static Vector2 TowerAt => World(Tower);

        static bool In(Vector4 r, Vector2 m, float grow = 0f) => m.x > r.x - grow && m.x < r.z + grow && m.y > r.y - grow && m.y < r.w + grow;

        public static bool InMaze(float x, float z, float grow = 0f) => In(Maze, Map(x, z), grow);
        public static bool InMaze(Vector3 p) => InMaze(p.x, p.z);

        /// <summary>Metres outside the fence line; negative inside it.</summary>
        public static float Distance(float x, float z)
        {
            Vector2 m = Map(x, z);
            // Far off: the box is close enough, and quick (the terrain asks this for every point of the valley).
            float bx = Mathf.Max(-m.x, m.x - 190f), by = Mathf.Max(-m.y, m.y - 200f);
            if (bx > 80f || by > 80f) return Mathf.Max(bx, by);
            float best = float.MaxValue;
            bool inside = false;
            for (int i = 0, j = Boundary.Length - 1; i < Boundary.Length; j = i++)
            {
                Vector2 a = Boundary[j], b = Boundary[i], ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(m - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
                best = Mathf.Min(best, (a + ab * t - m).sqrMagnitude);
                if (a.y > m.y != b.y > m.y && m.x < (b.x - a.x) * (m.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            float d = Mathf.Sqrt(best);
            return inside ? -d : d;
        }

        public static bool Inside(Vector3 p) => Distance(p.x, p.z) < 0f;

        /// <summary>On the gate's side of the maze or in it: the player still has to find the way.</summary>
        public static bool BeforeYard(Vector3 p) => Inside(p) && Map(p).y > Maze.y;

        /// <summary>How much of the wild grass may grow here: 1 outside the fence, a third on the yard's lawns (kept, once), a
        /// trace among the graves and in the court, none under glass. Something short grows where the long grass doesn't.</summary>
        public static float WildGrass(float x, float z)
        {
            float outside = Distance(x, z);
            if (outside > 0f && Vector2.Distance(Map(x, z), Gate) < 26f) return 0.06f;   // the ground before the gate is worn bare
            if (outside > 0f) return Mathf.Lerp(0.3f, 1f, Mathf.InverseLerp(6f, 20f, outside));   // trodden along the fence, so the gate shows
            Vector2 m = Map(x, z);
            if (In(Glass, m, 1f)) return 0f;
            if (In(Graves, m, 3f) || In(new Vector4(100f, 34f, 164f, 92f), m, 2f)) return 0.06f;
            return 0.3f;
        }

        /// <summary>Low mist lies among the graves and round the pond, 0..1.</summary>
        public static float Mist(float x, float z)
        {
            Vector2 m = Map(x, z);
            float gx = Mathf.Max(Graves.x - m.x, m.x - Graves.z, 0f), gy = Mathf.Max(Graves.y - m.y, m.y - Graves.w, 0f);
            float d = Mathf.Min(new Vector2(gx, gy).magnitude, Mathf.Max(0f, PondDistance(x, z) - PondRadius));
            return Mathf.Clamp01(1f - d / 14f);
        }

        public static float PondDistance(float x, float z) => Vector2.Distance(Map(x, z), Pond);

        /// <summary>The line the trees keep clear of, so the top of the tower shows from the Waking Stone.</summary>
        public static bool InTowerView(float x, float z)
        {
            if (x < 540f) return false;   // the Sea and the open meadow
            var from = new Vector2(150f, 484f);
            Vector2 to = TowerAt - from, q = new Vector2(x, z) - from;
            float along = Vector2.Dot(q, to.normalized);
            return along < to.magnitude && Mathf.Abs(q.x * to.y - q.y * to.x) / to.magnitude < 9f;
        }
    }
}
