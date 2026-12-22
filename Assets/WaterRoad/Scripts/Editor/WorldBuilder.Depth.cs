using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using WaterRoad.World;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// Depth (Bruce 12-17, "the flatness really makes our world look fake"):
    ///  - the relief (World/Relief.cs) laid on the old ground, kept off the river, the paths, the
    ///    bridges and every set piece by a mask worked out once per build;
    ///  - a valley wall far beyond the playable mountains, so the haze has something to swallow;
    ///  - the Sea carried on out past the map to the horizon.
    /// </summary>
    public static partial class WorldBuilder
    {
        const float KeepCell = 4f;
        static float[,] keep;
        static bool reliefReady;
        static int reliefMoved;

        /// <summary>1 where the relief may change the ground, 0 where it must leave it alone (before the shore).</summary>
        static float KeepAt(float x, float z)
        {
            float k = 1f;
            var q = new Vector2(x, z);
            foreach (var (c, r) in exclusions)
            {
                float d = Vector2.Distance(q, c);
                if (d < r + 30f) k = Mathf.Min(k, SS(r, r + 30f, d));
                if (k <= 0f) return 0f;
            }
            // The bridge ends: level ground both sides of every crossing.
            foreach (float bx in Wilds.PlankBridgeX) k = Mathf.Min(k, SS(45f, 90f, Vector2.Distance(q, new Vector2(bx, WorldLayout.RiverZ(bx)))));
            k = Mathf.Min(k, SS(45f, 90f, Vector2.Distance(q, new Vector2(Wilds.BridgeX, WorldLayout.RiverZ(Wilds.BridgeX)))));
            // Watch Hill, Greg's rock and the way between them have their own shapes.
            // Watch Hill: clear of the hill's own foot, which reaches 96-118 m out (30 m east, to the cliff).
            Vector2 dh = q - Wilds.HillTop;
            float foot = Mathf.Max(Wilds.HillReach(Mathf.Atan2(dh.y, dh.x)), 55f);
            k = Mathf.Min(k, SS(foot + 5f, foot + 30f, dh.magnitude));
            k = Mathf.Min(k, SS(80f, 115f, Vector2.Distance(q, Wilds.Rock)));
            k = Mathf.Min(k, SS(30f, 60f, Vector2.Distance(q, Wilds.BridgeHill)));
            // The Reborn town and its hill.
            k = Mathf.Min(k, SS(30f, 60f, RebornRectDistance(x, z)));
            k = Mathf.Min(k, SS(40f, 70f, Vector2.Distance(q, RbHill)));
            // The bench trail up Watch Hill and the waystation.
            k = Mathf.Min(k, SS(20f, 45f, Vector2.Distance(q, Wilds.Waystation)));
            return k;
        }

        static float SS(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        /// <summary>Works out the keep mask. Call after every exclusion that should shape the land is in.</summary>
        static void PrepareRelief()
        {
            reliefReady = false;
            reliefMoved = 0;
            int nx = Mathf.CeilToInt(WorldLayout.SizeX / KeepCell) + 1, nz = Mathf.CeilToInt(WorldLayout.SizeZ / KeepCell) + 1;
            keep = new float[nx, nz];
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                    keep[i, j] = KeepAt(i * KeepCell, j * KeepCell);
            reliefReady = true;
            Debug.Log($"[WaterRoad] relief mask ready ({nx}x{nz}, {exclusions.Count} set pieces kept flat)");
        }

        static float Keep(float x, float z)
        {
            float fx = Mathf.Clamp(x / KeepCell, 0f, keep.GetLength(0) - 1.001f), fz = Mathf.Clamp(z / KeepCell, 0f, keep.GetLength(1) - 1.001f);
            int i = (int)fx, j = (int)fz;
            float u = fx - i, v = fz - j;
            return Mathf.Lerp(Mathf.Lerp(keep[i, j], keep[i + 1, j], u), Mathf.Lerp(keep[i, j + 1], keep[i + 1, j + 1], u), v);
        }

        /// <summary>1 inside the temple ground on the south bank (the forest's swells go quiet there).</summary>
        static float RuinZone(float x, float z)
        {
            float inX = SS(880f, 930f, x) * (1f - SS(1320f, 1370f, x));
            float inZ = 1f - SS(WorldLayout.RiverZ(x) - 70f, WorldLayout.RiverZ(x) - 35f, z);
            return inX * inZ;
        }

        /// <summary>Metres the relief adds at a point (0 until the mask is ready).</summary>
        static float ReliefAdd(float x, float z)
        {
            if (!reliefReady) return 0f;
            float k = Keep(x, z);
            if (k <= 0f) return 0f;
            float p = Relief.Plains(x);
            float shore = WorldLayout.ShoreDistance(x, z);
            float add = 0f;
            if (p < 1f)
            {
                float sw = Relief.Swells(x, z);
                if (sw < 0f) sw *= 0.55f;   // dells shallower than the rises: no ponds in the woods
                add += sw * (1f - p) * SS(30f, 110f, shore) * (1f - 0.7f * RuinZone(x, z));
            }
            float meadow = Wilds.Meadow(x, z);
            if (meadow > 0f) add += Relief.MeadowRoll(x, z) * meadow * SS(20f, 60f, shore) * OffRaidView(x, z);   // the rolling meadow (12-22)
            if (p > 0f) add += Relief.Badlands(x, z) * SS(24f, 60f, shore);
            return add * k;
        }

        /// <summary>The relief, never sinking the ground into the water that lies under the whole valley.</summary>
        static float ApplyRelief(float h, float x, float z)
        {
            float add = ReliefAdd(x, z);
            if (add >= 0f) return h + add;
            return Mathf.Max(h + add, Mathf.Min(h, WorldLayout.WaterLevel + 1.6f));
        }

        /// <summary>Moves a spawn point off a cliff face, a butte top or a ruin, to the nearest open ground.</summary>
        static Vector3 OffCliff(Terrain terrain, Vector3 p, string name)
        {
            bool Bad(Vector3 q) =>
                terrain.terrainData.GetSteepness(q.x / WorldLayout.SizeX, q.z / WorldLayout.SizeZ) > 30f
                || Relief.OnCliff(q.x, q.z) || InRuin(q.x, q.z, 4f);
            if (WorldLayout.ShoreDistance(p.x, p.z) < 14f || !Bad(p)) return p;   // the river's own (eels, the banks) stay put
            for (float r = 6f; r <= 90f; r += 6f)
                for (int a = 0; a < 16; a++)
                {
                    float ang = a * Mathf.PI / 8f + r * 0.1f;
                    var q = new Vector3(p.x + Mathf.Cos(ang) * r, 0f, p.z + Mathf.Sin(ang) * r);
                    if (WorldLayout.ShoreDistance(q.x, q.z) < 10f || WorldLayout.EdgeDistance(q.x, q.z) < WorldLayout.WallInset + 8f) continue;
                    q.y = terrain.SampleHeight(q);
                    if (Bad(q)) continue;
                    reliefMoved++;
                    Debug.Log($"[WaterRoad] spawn {name} moved {r:0} m off a cliff or ruin to ({q.x:0}, {q.z:0})");
                    return q;
                }
            Debug.LogWarning($"[WaterRoad] spawn {name} stands on a cliff or ruin and found no open ground near ({p.x:0}, {p.z:0})");
            return p;
        }

        // ---- The far valley ----

        /// <summary>Ground height beyond the map: the edge mountains carry on and climb into a great valley wall.</summary>
        static float BackdropHeight(float x, float z)
        {
            float cx = Mathf.Clamp(x, 1f, WorldLayout.SizeX - 1f), cz = Mathf.Clamp(z, 1f, WorldLayout.SizeZ - 1f);
            float h0 = Height(cx, cz);
            float ox = Mathf.Max(0f, Mathf.Max(-x, x - WorldLayout.SizeX)), oz = Mathf.Max(0f, Mathf.Max(-z, z - WorldLayout.SizeZ));
            float outD = Mathf.Sqrt(ox * ox + oz * oz);
            float r = Mathf.PerlinNoise(x * 0.0011f + 5.1f, z * 0.0011f + 9.7f);
            float ridge = 1f - Mathf.Abs(Mathf.PerlinNoise(x * 0.0042f + 1.3f, z * 0.0042f + 2.9f) * 2f - 1f);
            float fbm = Mathf.PerlinNoise(x * 0.012f, z * 0.012f) * 0.6f + Mathf.PerlinNoise(x * 0.03f + 3f, z * 0.03f + 7f) * 0.4f;
            float far = 150f + SS(250f, 1300f, outD) * (220f + 480f * r * r) + ridge * 70f + fbm * 50f;
            // Spurs and gullies (Bruce 12-20, "the skyline mountains look weird"): ridged noise in four octaves,
            // so the wall breaks into buttresses and ravines instead of one smooth grey curtain.
            far += BackdropRidges(x, z) * SS(80f, 500f, outD) * (0.6f + 0.6f * r);
            return Mathf.Lerp(h0, Mathf.Max(h0, far), SS(0f, 200f, outD));
        }

        static float BackdropRidges(float x, float z)
        {
            float sum = 0f, amp = 95f, f = 0.0055f;
            float wx = x + (Mathf.PerlinNoise(x * 0.0021f + 7.7f, z * 0.0021f + 3.1f) - 0.5f) * 260f;   // warped: no grid
            float wz = z + (Mathf.PerlinNoise(x * 0.0021f + 1.9f, z * 0.0021f + 8.4f) - 0.5f) * 260f;
            float weight = 1f;
            for (int o = 0; o < 3; o++)   // a fourth octave (19 m) on the 20 m mesh only made spikes
            {
                float n = 1f - Mathf.Abs(Mathf.PerlinNoise(wx * f + 13.1f * o, wz * f + 5.3f * o) * 2f - 1f);
                n *= n;
                sum += n * amp * weight;
                weight = Mathf.Clamp01(n * 1.6f);   // finer ridges ride on the bigger ones
                amp *= 0.42f; f *= 2.1f;
            }
            return sum - 40f;
        }

        /// <summary>0 over the open Sea (south-west, where there is no far shore), 1 elsewhere.</summary>
        static float NotSea(float x, float z) => 1f - (1f - SS(450f, 900f, x)) * (1f - SS(300f, 500f, z));

        /// <summary>True: no far-valley mesh; the sky shader paints the far ranges (Bruce 12-20, "the mountains
        /// still look crazy"). False brings back the 3D valley wall.</summary>
        static readonly bool PaintedSkyline = true;

        static void BuildBackdrop(Camera cam)
        {
            if (PaintedSkyline) { BuildSeaBeyond(cam); return; }
            const float cell = 20f;   // finer (12-20): the ridges need it
            float x0 = -1520f, x1 = 3520f, z0 = -1400f, z1 = 2200f;   // cell edges on the map edges
            int nx = Mathf.RoundToInt((x1 - x0) / cell) + 1, nz = Mathf.RoundToInt((z1 - z0) / cell) + 1;
            var verts = new Vector3[nx * nz];
            var cols = new Color[nx * nz];
            Color rock = Hex(0x707A84), rockWarm = Hex(0x8A8174), snow = Hex(0xBFC7D1), green = Hex(0x4E5E3E);
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    float x = x0 + i * cell, z = z0 + j * cell;
                    float h = BackdropHeight(x, z);
                    float sea = NotSea(x, z);
                    bool inside = x > -cell && x < WorldLayout.SizeX + cell && z > -cell && z < WorldLayout.SizeZ + cell;
                    // The far mountains slope down and sink under the Sea (12-17 fix: cells used to be cut off half way
                    // up where the Sea began, leaving a slab hanging in the sky seen from the Waking Stone).
                    if (!inside) h = Mathf.Lerp(WorldLayout.WaterLevel - 40f, h, SS(0.1f, 0.9f, sea));
                    verts[j * nx + i] = new Vector3(x, h, z);
                }
            // Colours once every height is known: rock, green low down, and snow only where it can lie (gentle
            // ground high up, a ragged line), streaked down the gullies instead of one pale band along the top.
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    Vector3 v = verts[j * nx + i];
                    float x = v.x, z = v.z, h = v.y;
                    float gx = (verts[j * nx + Mathf.Min(i + 1, nx - 1)].y - verts[j * nx + Mathf.Max(i - 1, 0)].y) / (2f * cell);
                    float gz = (verts[Mathf.Min(j + 1, nz - 1) * nx + i].y - verts[Mathf.Max(j - 1, 0) * nx + i].y) / (2f * cell);
                    float steep = Mathf.Sqrt(gx * gx + gz * gz);
                    float n = Mathf.PerlinNoise(x * 0.004f, z * 0.004f), n2 = Mathf.PerlinNoise(x * 0.03f + 5f, z * 0.03f + 2f);
                    Color c = Color.Lerp(rock, rockWarm, n);
                    c *= 0.86f + 0.22f * n2;
                    c = Color.Lerp(green, c, SS(120f, 260f, h + (n2 - 0.5f) * 60f));
                    float snowy = SS(680f, 800f, h + (n - 0.5f) * 140f + (n2 - 0.5f) * 60f) * (1f - SS(0.55f, 1.1f, steep));
                    c = Color.Lerp(c, snow, snowy);
                    cols[j * nx + i] = c;
                }
            // Only the cells that lie outside the map (the terrain covers the rest) and above the Sea.
            var tris = new System.Collections.Generic.List<int>();
            for (int j = 0; j < nz - 1; j++)
                for (int i = 0; i < nx - 1; i++)
                {
                    float x = x0 + i * cell, z = z0 + j * cell;
                    bool inside = x >= 0f && x + cell <= WorldLayout.SizeX && z >= 0f && z + cell <= WorldLayout.SizeZ;
                    if (inside) continue;
                    // Skip only cells wholly under the water (the Sea planes and the River cover them).
                    float top = Mathf.Max(Mathf.Max(verts[j * nx + i].y, verts[j * nx + i + 1].y), Mathf.Max(verts[(j + 1) * nx + i].y, verts[(j + 1) * nx + i + 1].y));
                    if (top < WorldLayout.WaterLevel - 1f) continue;
                    int a = j * nx + i, b = a + 1, c = a + nx, d = c + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            var mesh = new Mesh { name = "Backdrop", indexFormat = IndexFormat.UInt32 };
            mesh.vertices = verts;
            mesh.colors = cols;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            string path = $"{Dir}/Meshes/Backdrop.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) { EditorUtility.CopySerialized(mesh, existing); mesh = existing; }
            else AssetDatabase.CreateAsset(mesh, path);

            var go = new GameObject("Far Valley");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = BackdropMaterial();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.isStatic = true;
            BuildSeaBeyond(cam);
            Debug.Log($"[WaterRoad] far valley: {tris.Count / 3} triangles");
        }

        static void BuildSeaBeyond(Camera cam)
        {
            // The Sea runs on past the map's south-west corner to the horizon.
            if (riverMaterial != null)
            {
                var m = riverMaterial;
                SeaPlane("Open Sea West", new Vector3(-1750f, WorldLayout.WaterLevel, -1750f), new Vector2(3500f, 5250f), m);   // x -3500..0, z -4375..875
                SeaPlane("Open Sea South", new Vector3(375f, WorldLayout.WaterLevel, -1750f), new Vector2(750f, 3500f), m);           // x 0..750, z -3500..0
            }
            if (cam != null) cam.farClipPlane = 4200f;
        }

        static void SeaPlane(string name, Vector3 centre, Vector2 size, Material m)
        {
            var p = GameObject.CreatePrimitive(PrimitiveType.Plane);
            p.name = name;
            Object.DestroyImmediate(p.GetComponent<Collider>());
            p.transform.position = centre;
            p.transform.localScale = new Vector3(size.x / 10f, 1f, size.y / 10f);
            var r = p.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            p.isStatic = true;
        }

        static Material BackdropMaterial()
        {
            var shader = Shader.Find("WaterRoad/Backdrop");
            var m = AssetDatabase.LoadAssetAtPath<Material>(Dir + "/Backdrop.mat");
            if (m == null || m.shader != shader)
            {
                if (m != null) AssetDatabase.DeleteAsset(Dir + "/Backdrop.mat");
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, Dir + "/Backdrop.mat");
            }
            return m;
        }
    }
}
