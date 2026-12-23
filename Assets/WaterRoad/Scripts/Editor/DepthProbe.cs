using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using WaterRoad.World;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// Walkability check for the depth pass (12-17): NavMesh on the causeway, the temple stair and the
    /// butte ramps, and land paths (no swimming) to the places players must still reach.
    /// Batch: Unity -batchmode -quit -executeMethod WaterRoad.EditorTools.DepthProbe.Run
    /// </summary>
    public static class DepthProbe
    {
        static readonly StringBuilder sb = new StringBuilder();

        [MenuItem("Water Road/Check Depth Walkability")]
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/WaterRoad/Scenes/World.unity");
            Physics.SyncTransforms();
            sb.Clear();
            int land = Water.LandMask;

            Vector2 village = new Vector2(WorldLayout.VillageX, WorldLayout.RiverZ(WorldLayout.VillageX) + 62f);
            Vector2 gate = new Vector2(700f, 408f);   // just outside the estate's great gate
            Vector2 causeA = new Vector2(Wilds.BridgeX, WorldLayout.RiverZ(Wilds.BridgeX) - 30f), causeB = Front(1075f, 200f, -90f, 53f);   // the temples face west since 12-17

            // Coverage along lines (horizontal search 1.2 m, any height).
            Coverage("causeway", causeA, causeB, 3f);
            Coverage("Great Temple stair", Front(1075f, 200f, -90f, 56f), Front(1075f, 200f, -90f, 12f), 1f);
            Coverage("Twin Stairs stair", Front(1290f, 180f, -86f, 56f), Front(1290f, 180f, -86f, 16f), 1f);
            var b = Relief.Buttes[0];
            Vector2 rampDir = new Vector2(Mathf.Cos(b.rampDeg * Mathf.Deg2Rad), Mathf.Sin(b.rampDeg * Mathf.Deg2Rad));
            float run = b.h / Mathf.Tan(Relief.RampSlopeDeg * Mathf.Deg2Rad);
            Vector2 rampFoot = b.c + rampDir * (b.r * 0.7f + run + 4f), rampTop = b.c + rampDir * (b.r * 0.5f);
            Coverage("butte 1215,560 ramp", rampFoot, rampTop, 3f);
            Wilds.Trail hill = null;
            foreach (var t in Wilds.Trails) if (t.bench) hill = t;
            int on = 0;
            foreach (var p in hill.pts) if (Sample(p, 1.5f, out _)) on++;
            Log($"Watch Hill trail: {on}/{hill.pts.Length} centreline points on NavMesh");

            // Paths on land (water area excluded).
            Path("village -> Reborn gate (outside)", village, gate, land);
            Path("Reborn gate -> through the maze -> the house door", gate, EstateLayout.World(EstateLayout.Door) + new Vector2(0f, 9f), land);
            Path("Reborn gate -> the sundial", gate, EstateLayout.World(EstateLayout.Sundial) + new Vector2(4f, 0f), land);
            Path("maze way out -> the glasshouse", EstateLayout.World(EstateLayout.MazeOut) - new Vector2(0f, 6f), EstateLayout.World(122f, 12f), land);
            Path("maze way out -> the graveyard", EstateLayout.World(EstateLayout.MazeOut) - new Vector2(0f, 6f), EstateLayout.World(78f, 24f), land);
            Vector2 fordS = new Vector2(Wilds.FordX, WorldLayout.RiverZ(Wilds.FordX) - 34f);
            Path("ford bridge south end -> Reborn gate", fordS, gate, land);
            Path("log bridge south end -> Reborn gate", causeA, gate, land);
            for (float x = 980f; x >= 800f; x -= 30f)
                if (EstateLayout.Distance(x, WorldLayout.RiverZ(x) - 40f) > 0f)
                    Path($"log bridge south end -> south bank ({x:0},{WorldLayout.RiverZ(x) - 40f:0})", causeA, new Vector2(x, WorldLayout.RiverZ(x) - 40f), land);
            Path("village -> Watch Hill trailhead", village, Wilds.HillTrailhead, land);
            Path("village -> Plains (1300,450)", village, new Vector2(1300f, 450f), land);
            Path("village -> over the log bridge (x 1010)", village, causeA, land);
            Path("log bridge -> causeway end", causeA, causeB, land);
            Path("causeway end -> Great Temple top", causeB, Front(1075f, 200f, -90f, 5f), land);
            Path("Twin Stairs foot -> top", Front(1290f, 180f, -86f, 58f), Front(1290f, 180f, -86f, 8f), land);
            Path("butte ramp foot -> butte 1215,560 top", rampFoot, b.c, land);
            for (int i = 0; i < Relief.Buttes.Length; i++)
            {
                var bb = Relief.Buttes[i];
                Top(bb.c, out Vector3 bt); Top(bb.c + new Vector2(bb.r * 3f, 0f), out Vector3 bg);
                Log($"butte {bb.c.x:0},{bb.c.y:0}: top {bt.y:0.0} m, ground beside {bg.y:0.0} m (designed {bb.h:0} m)");
                Vector2 d = new Vector2(Mathf.Cos(bb.rampDeg * Mathf.Deg2Rad), Mathf.Sin(bb.rampDeg * Mathf.Deg2Rad));
                float rr = bb.h / Mathf.Tan(Relief.RampSlopeDeg * Mathf.Deg2Rad);
                Path($"butte {bb.c.x:0},{bb.c.y:0} ramp foot -> top", bb.c + d * (bb.r * 0.7f + rr + 6f), bb.c, land);
            }
            foreach (float x in Wilds.PlankBridgeX)
                Path($"plank bridge x {x:0}: north -> south bank", new Vector2(x, WorldLayout.RiverZ(x) + 34f), new Vector2(x, WorldLayout.RiverZ(x) - 34f), land);
            Path("Watch Hill trail start -> summit", hill.pts[0], hill.pts[hill.pts.Length - 1], land);
            Path("Watch Hill summit -> over Greg's bridge", Wilds.BridgeHill + new Vector2(-6f, 0f), Wilds.BridgeRock + new Vector2(12f, 0f), land);
            Path("village -> Watch Hill summit", village, Wilds.HillTop, land);
            Profile("Great Temple stair", Front(1075f, 200f, -90f, 58f), Front(1075f, 200f, -90f, 16f));
            Blockers("Great Temple stair line", Front(1075f, 200f, -90f, 58f), Front(1075f, 200f, -90f, 16f));
            Profile("Step Temple stair", Front(1165f, 195f, -97f, 34f), Front(1165f, 195f, -97f, 4f));
            Blockers("Step Temple stair line", Front(1165f, 195f, -97f, 34f), Front(1165f, 195f, -97f, 4f));
            Blockers("Twin Stairs east line", new Vector2(1230.1f, 197.4f), new Vector2(1279.9f, 193.9f));
            Blockers("bot line x 1335 (392 -> 336)", new Vector2(1335f, 392f), new Vector2(1335f, 336f));
            Blockers("bot line x 1765 (389 -> 334)", new Vector2(1765f, 389f), new Vector2(1765f, 334f));
            Blockers("bot line x 1010 (396 -> 334)", new Vector2(1010f, 396f), new Vector2(1010f, 334f));
            Debug.Log("[WaterRoad] depth probe\n" + sb);
        }

        static Vector2 Front(float x, float z, float yaw, float dist) =>
            new Vector2(x, z) + new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad)) * dist;

        static void Log(string s) => sb.AppendLine(s);

        static bool Top(Vector2 q, out Vector3 hit)
        {
            if (Physics.Raycast(new Vector3(q.x, 400f, q.y), Vector3.down, out RaycastHit h, 800f, ~0, QueryTriggerInteraction.Ignore)) { hit = h.point; return true; }
            hit = new Vector3(q.x, 0f, q.y); return false;
        }

        static bool Sample(Vector2 q, float radius, out NavMeshHit nh)
        {
            Top(q, out Vector3 p);
            if (NavMesh.SamplePosition(p, out nh, 3f, NavMesh.AllAreas))
                return new Vector2(nh.position.x - q.x, nh.position.z - q.y).magnitude <= radius;
            return false;
        }

        static void Coverage(string name, Vector2 a, Vector2 b, float step)
        {
            float len = Vector2.Distance(a, b);
            int n = Mathf.Max(1, Mathf.RoundToInt(len / step)), hit = 0;
            var missing = new StringBuilder();
            float y0 = 0f, y1 = 0f;
            for (int i = 0; i <= n; i++)
            {
                Vector2 q = Vector2.Lerp(a, b, i / (float)n);
                if (Sample(q, 1.2f, out NavMeshHit nh)) { hit++; if (i == 0) y0 = nh.position.y; y1 = nh.position.y; }
                else if (missing.Length < 200) missing.Append($" ({q.x:0},{q.y:0})");
            }
            Log($"{name}: NavMesh at {hit}/{n + 1} points, height {y0:0.0} -> {y1:0.0}{(missing.Length > 0 ? "; missing at" + missing : "")}");
        }

        /// <summary>What a person-sized capsule walking this line (on the ground) touches.</summary>
        static void Blockers(string name, Vector2 a, Vector2 b)
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            var o = new StringBuilder();
            float len = Vector2.Distance(a, b);
            for (float t = 0f; t <= len; t += 0.5f)
            {
                Vector2 q = Vector2.Lerp(a, b, t / len);
                Top(q, out Vector3 g);
                foreach (var c in Physics.OverlapCapsule(g + Vector3.up * 0.6f, g + Vector3.up * 1.6f, 0.35f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (c is TerrainCollider) continue;
                    string path = c.transform.parent != null ? c.transform.parent.name + "/" + c.name : c.name;
                    if (seen.Add(path)) o.Append($" {path}@({q.x:0},{q.y:0.0},y {g.y:0.0})");
                }
            }
            Log($"{name}: touches{(o.Length > 0 ? o.ToString() : " nothing")}");
        }

        /// <summary>Terrain height and the topmost collider's height along a line, every metre.</summary>
        static void Profile(string name, Vector2 a, Vector2 b)
        {
            var o = new StringBuilder();
            var terrain = Terrain.activeTerrain;
            float len = Vector2.Distance(a, b);
            for (float t = 0f; t <= len; t += 1f)
            {
                Vector2 q = Vector2.Lerp(a, b, t / len);
                float th = terrain != null ? terrain.SampleHeight(new Vector3(q.x, 0f, q.y)) + terrain.transform.position.y : 0f;
                string what = Physics.Raycast(new Vector3(q.x, 400f, q.y), Vector3.down, out RaycastHit h, 800f, ~0, QueryTriggerInteraction.Ignore) ? $"{h.point.y:0.00} {h.collider.name}" : "none";
                o.Append($"\n   ({q.x:0.0},{q.y:0.0}) terrain {th:0.00} top {what}");
            }
            Log($"{name} profile:{o}");
        }

        static void Path(string name, Vector2 a, Vector2 b, int mask)
        {
            Top(a, out Vector3 pa); Top(b, out Vector3 pb);
            if (!NavMesh.SamplePosition(pa, out NavMeshHit ha, 6f, mask)) { Log($"FAIL {name}: no NavMesh near start ({a.x:0},{a.y:0})"); return; }
            if (!NavMesh.SamplePosition(pb, out NavMeshHit hb, 6f, mask)) { Log($"FAIL {name}: no NavMesh near end ({b.x:0},{b.y:0}) y {pb.y:0.0}"); return; }
            var path = new NavMeshPath();
            NavMesh.CalculatePath(ha.position, hb.position, mask, path);
            float len = 0f;
            for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            bool ok = path.status == NavMeshPathStatus.PathComplete;
            Log($"{(ok ? "ok  " : "FAIL")} {name}: {path.status}, {len:0} m, end height {hb.position.y:0.0}");
        }
    }
}
