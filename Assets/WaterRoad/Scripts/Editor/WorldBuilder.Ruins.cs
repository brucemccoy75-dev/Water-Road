using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using WaterRoad.World;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// The temple ruins on the south bank east of the Reborn town (Bruce 12-17): stepped temples in the
    /// old style of the southern Americas, older than anyone in the valley and taken by the forest. A
    /// paved causeway runs from the old log bridge to the Great Temple's stair. The models come from
    /// Art/Blender/ruins.py (Art/Ruins.fbx); empties named Grow_* on them mark ledges for plants.
    /// Also the Plains' hoodoos (rock pillars) at Relief.Hoodoos.
    /// </summary>
    public static partial class WorldBuilder
    {
        const string RuinsFbx = "Assets/WaterRoad/Art/Ruins.fbx";

        struct RuinSite
        {
            public string mesh, id, label;
            public Vector2 c;       // the model's origin
            public float yaw;       // 0: stair faces +z; the temples face west (12-17: north faces were always backlit, the sun is in the south)
            public Vector2 pad;     // centre of the levelled ground (pulled towards the stair)
            public float inner, outer, keepOut;   // pad radii; keepOut: no trees or spawns inside
        }

        static RuinSite Site(string mesh, string id, string label, float x, float z, float yaw, float padShift, float inner, float outer, float keepOut) =>
            new RuinSite { mesh = mesh, id = id, label = label, c = new Vector2(x, z), yaw = yaw,
                pad = new Vector2(x, z) + new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad)) * padShift, inner = inner, outer = outer, keepOut = keepOut };

        /// <summary>Clear of trail_d and the Moss Lantern Glade, the first Plains camp, the stalkers and the wolves.</summary>
        static readonly RuinSite[] RuinSites =
        {
            Site("Ruin_GreatTemple", "ruin_great", "the Great Temple", 1075f, 200f, -90f, 10f, 50f, 72f, 44f),
            Site("Ruin_TwinTemple", "ruin_twin", "the Twin Stairs", 1290f, 180f, -86f, 10f, 50f, 72f, 42f),
            Site("Ruin_StepTemple", "ruin_step", null, 1165f, 195f, -97f, 8f, 30f, 50f, 25f),
            Site("Ruin_RoundTemple", "ruin_round", null, 1150f, 292f, -105f, 6f, 19f, 34f, 16f),
            Site("Ruin_Ballcourt", "ruin_court", "the Sunken Court", 958f, 228f, 4f, 0f, 22f, 38f, 20f),
            Site("Ruin_Altar", "ruin_altar_e", null, 1250f, 255f, 20f, 0f, 8f, 16f, 8f),
            Site("Ruin_Altar", "ruin_altar_w", null, 925f, 160f, -15f, 0f, 8f, 16f, 8f),
        };

        static Vector2 CausewayStart => new Vector2(Wilds.BridgeX, WorldLayout.RiverZ(Wilds.BridgeX) - 30f);
        static Vector2 CausewayEnd => RuinSites[0].c + new Vector2(Mathf.Sin(RuinSites[0].yaw * Mathf.Deg2Rad), Mathf.Cos(RuinSites[0].yaw * Mathf.Deg2Rad)) * 53f;   // the Great Temple's stair foot

        static void RuinsExclusions()
        {
            foreach (var s in RuinSites) exclusions.Add((s.c, s.keepOut));
            Vector2 a = CausewayStart, b = CausewayEnd;
            float len = Vector2.Distance(a, b);
            for (float t = 0f; t <= len; t += 7f) exclusions.Add((Vector2.Lerp(a, b, t / len), 6f));
        }

        static float RuinsFlatten(float h, float x, float z)
        {
            if (x < 880f || x > 1350f) return h;
            foreach (var s in RuinSites) h = Flatten(h, x, z, new Vector3(s.pad.x, 0, s.pad.y), s.inner, s.outer, -1f);
            return h;
        }

        /// <summary>True inside a ruin's footprint (or on the causeway), give or take margin metres.</summary>
        static bool InRuin(float x, float z, float margin)
        {
            var q = new Vector2(x, z);
            foreach (var s in RuinSites) if (Vector2.Distance(q, s.c) < s.keepOut + margin) return true;
            SegT(CausewayStart, CausewayEnd, q, out float d);
            return d < 5f + margin;
        }

        static GameObject RuinPiece(string mesh, Transform root, Vector3 p, float yaw, float scale = 1f, bool collide = true)
        {
            var go = ArtPiece(RuinsFbx, mesh, root);
            if (go == null) return null;
            go.transform.SetPositionAndRotation(p, Quaternion.Euler(0, yaw, 0));
            go.transform.localScale = Vector3.one * scale;
            var mf = go.GetComponent<MeshFilter>();
            if (collide && mf != null) go.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            foreach (var t in go.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;
            return go;
        }

        static void BuildRuins(Terrain terrain, WoodKit kit)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(RuinsFbx) == null)
            {
                Debug.LogWarning($"[WaterRoad] {RuinsFbx} missing: run Art/Blender/ruins.py in Blender first. No ruins built.");
                return;
            }
            var root = new GameObject("Temple Ruins").transform;
            var rng = new System.Random(Seed + 1217);
            float R() => (float)rng.NextDouble();
            var placed = new List<GameObject>();
            Vector3 Ground3(Vector2 q, float sink = 0f) { var p = new Vector3(q.x, 0, q.y); p.y = terrain.SampleHeight(p) - sink; return p; }

            // The temples.
            foreach (var s in RuinSites)
            {
                var go = RuinPiece(s.mesh, root, Ground3(s.c, s.mesh == "Ruin_Altar" ? 0.15f : 0.45f), s.yaw);
                if (go == null) continue;
                go.name = s.id;
                placed.Add(go);
                if (s.label != null) AddWorldMarker(go, s.id, s.label, s.keepOut + 10f).discoverable = true;
            }

            // The causeway from the log bridge to the Great Temple's stair: paving, broken in places, columns either side.
            Vector2 a = CausewayStart, b = CausewayEnd;
            Vector2 dir = (b - a).normalized, side = new Vector2(dir.y, -dir.x);
            float len = Vector2.Distance(a, b), yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
            int segs = 0, cols = 0;
            for (float t = 4f; t < len - 2f; t += 8f)
            {
                Vector2 q = a + dir * t;
                if (R() < 0.18f)   // a gap: the slabs are gone, only rubble
                {
                    if (R() < 0.5f) placed.Add(RuinPiece("Ruin_Rubble", root, Ground3(q + side * (R() * 4f - 2f), 0.3f), R() * 360f, 0.6f));
                    continue;
                }
                Vector3 p0 = Ground3(q - dir * 4f), p1 = Ground3(q + dir * 4f);
                var seg = RuinPiece("Ruin_CausewaySeg", root, (p0 + p1) * 0.5f - Vector3.up * 0.12f, yaw + (R() - 0.5f) * 4f);
                if (seg != null) seg.transform.rotation = Quaternion.LookRotation(p1 - p0) * Quaternion.Euler(0, (R() - 0.5f) * 4f, 0);
                segs++;
            }
            for (float t = 10f; t < len - 8f; t += 16f)
                for (int sgn = -1; sgn <= 1; sgn += 2)
                {
                    Vector2 q = a + dir * t + side * (sgn * 7.5f);
                    float roll = R();
                    string m = roll < 0.55f ? "Ruin_Column" : roll < 0.82f ? "Ruin_ColumnBroken" : "Ruin_ColumnFallen";
                    float y = m == "Ruin_ColumnFallen" ? R() * 360f : yaw + (R() - 0.5f) * 10f;
                    var col = RuinPiece(m, root, Ground3(q, 0.2f), y);
                    if (col != null && m == "Ruin_Column" && R() < 0.4f)
                        col.transform.rotation *= Quaternion.Euler((R() - 0.5f) * 10f, 0, (R() - 0.5f) * 10f);   // leaning
                    placed.Add(col);
                    cols++;
                }
            // Guardians at the bridgehead, facing the river; stelae along the way.
            for (int sgn = -1; sgn <= 1; sgn += 2)
                placed.Add(RuinPiece("Ruin_SerpentHead", root, Ground3(a + dir * 2f + side * (sgn * 6.5f), 0.1f), yaw + 180f));
            foreach (float t in new[] { 0.3f, 0.55f, 0.8f })
            {
                int sgn = R() < 0.5f ? -1 : 1;
                placed.Add(RuinPiece("Ruin_Stela", root, Ground3(a + dir * (len * t) + side * (sgn * 10.5f), 0.1f), yaw + 90f * sgn + (R() - 0.5f) * 20f));
            }

            // Broken walls and rubble among the trees.
            int walls = 0;
            for (int tries = 0; tries < 400 && walls < 26; tries++)
            {
                float x = 905f + R() * 420f;
                float z = 140f + R() * Mathf.Max(10f, WorldLayout.RiverZ(x) - 60f - 140f);
                if (Excluded(x, z) || InRuin(x, z, 4f) || Wilds.TrailDistance(x, z) < 6f) continue;
                if (Vector2.Distance(new Vector2(x, z), Wilds.FindGlade("glade_moss").c) < 40f) continue;
                if (terrain.terrainData.GetSteepness(x / WorldLayout.SizeX, z / WorldLayout.SizeZ) > 24f) continue;
                bool rubble = walls % 3 == 2;
                placed.Add(RuinPiece(rubble ? "Ruin_Rubble" : "Ruin_Wall", root, Ground3(new Vector2(x, z), 0.25f), R() * 360f, 0.8f + R() * 0.5f));
                exclusions.Add((new Vector2(x, z), rubble ? 4f : 7f));
                walls++;
            }

            // Plants on the ledges, then a thick ring of trees round each temple.
            int plants = 0, ring = 0;
            var bushes = Or(kit.bush, kit.fern);
            var ferns = Or(kit.fern, kit.bush);
            var trees = Or(kit.broad, kit.canopy);
            var big = Or(kit.canopy, kit.broad);
            var sockets = new List<Transform>();
            foreach (var go in placed)
            {
                if (go == null) continue;
                foreach (var t in go.GetComponentsInChildren<Transform>())
                    if (t.name.StartsWith("Grow_")) sockets.Add(t);
            }
            foreach (var t in sockets)
            {
                float roll = R();
                GameObject proto = roll < 0.45f ? Pick(bushes, rng) : roll < 0.72f ? Pick(ferns, rng) : Pick(trees, rng);
                float sc = roll < 0.72f ? 0.8f + R() * 0.6f : 0.5f + R() * 0.35f;
                if (proto != null) { Place(proto, root, t.position - Vector3.up * 0.1f, R() * 360f, sc); plants++; }
                Object.DestroyImmediate(t.gameObject);
            }
            foreach (var s in RuinSites)
            {
                int n = Mathf.RoundToInt(s.keepOut * 0.9f);
                for (int i = 0; i < n * 3 && n > 0; i++)
                {
                    float ang = R() * Mathf.PI * 2f, r = s.keepOut + 2f + R() * 24f;
                    var q = s.c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
                    if (Excluded(q.x, q.y) || InRuin(q.x, q.y, 2f) || Wilds.TrailDistance(q.x, q.y) < 4f || WorldLayout.ShoreDistance(q.x, q.y) < 22f) continue;
                    if (terrain.terrainData.GetSteepness(q.x / WorldLayout.SizeX, q.y / WorldLayout.SizeZ) > 32f) continue;
                    Place(R() < 0.5f ? Pick(big, rng) : Pick(trees, rng), root, Ground3(q, 0.15f), R() * 360f, 0.9f + R() * 0.5f);
                    exclusions.Add((q, 2.6f));
                    ring++;
                    if (--n <= 0) break;
                }
            }

            // Hoodoos on the Plains.
            int hoodoos = 0;
            var hoodooRoot = new GameObject("Hoodoos").transform;
            foreach (var (c, count) in Relief.Hoodoos)
            {
                int n = count;
                for (int i = 0; i < count * 6 && n > 0; i++)
                {
                    var q = c + new Vector2(R() * 2f - 1f, R() * 2f - 1f) * 22f;
                    if (Excluded(q.x, q.y) || WorldLayout.ShoreDistance(q.x, q.y) < 20f) continue;
                    if (terrain.terrainData.GetSteepness(q.x / WorldLayout.SizeX, q.y / WorldLayout.SizeZ) > 26f) continue;
                    RuinPiece($"Hoodoo_{(char)('A' + rng.Next(5))}", hoodooRoot, Ground3(q, 0.4f), R() * 360f, 0.9f + R() * 0.8f);
                    exclusions.Add((q, 4.5f));
                    n--; hoodoos++;
                }
            }
            Debug.Log($"[WaterRoad] ruins: {RuinSites.Length} temples, causeway {len:0} m ({segs} slabs, {cols} columns), {walls} walls, {plants} ledge plants, {ring} ring trees, {hoodoos} hoodoos");
        }
    }
}
