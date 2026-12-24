using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using WaterRoad.World;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// The water (rewritten 12-17, "Make the river water look great"). One surface still covers the whole
    /// map at the water level (river, Sea, ponds), but it is now a real mesh: a metre apart along the
    /// river's channel, where the rapids raise standing waves, and 20 m apart everywhere else, stitched
    /// column by column so there are no cracks. The shader (Shaders/River.shader) reads the current and
    /// the rapids from World/Water.cs through World/RiverLook.cs. Its ripple and foam textures are baked
    /// here, from code. The Ruin Rapids' boulders are set in the channel too.
    /// </summary>
    public static partial class WorldBuilder
    {
        static Material riverMaterial;

        /// <summary>Half the dense band either side of the river's middle (the water reaches ~22-26 m).</summary>
        const float WaterBand = 34f;

        static void BuildWater()
        {
            var shader = Shader.Find("WaterRoad/River");
            var m = AssetDatabase.LoadAssetAtPath<Material>(Dir + "/Water.mat");
            if (m == null || m.shader != shader)
            {
                if (m != null) AssetDatabase.DeleteAsset(Dir + "/Water.mat");
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, Dir + "/Water.mat");
            }
            m.SetTexture("_RippleTex", BakeRippleTexture());
            m.SetTexture("_FoamTex", BakeFoamTexture());
            m.SetVector("_Absorb", new Vector4(0.55f, 0.16f, 0.2f, 0f));     // red goes first: deep water is green-teal
            m.SetColor("_Scatter", new Color(0.05f, 0.16f, 0.15f, 1f));
            m.SetColor("_Foam", new Color(0.92f, 0.95f, 0.95f, 1f));
            m.SetFloat("_Ripple", 0.22f);
            m.SetFloat("_Spec", 9f);
            EditorUtility.SetDirty(m);
            riverMaterial = m;

            var root = new GameObject("River");
            root.AddComponent<RiverLook>();
            const float chunk = 100f;
            int verts = 0;
            for (float x0 = 0f; x0 < WorldLayout.SizeX - 0.01f; x0 += chunk)
            {
                Mesh mesh = WaterChunk(x0, Mathf.Min(WorldLayout.SizeX, x0 + chunk));
                verts += mesh.vertexCount;
                string path = $"{Dir}/Meshes/Water_{x0:0000}.asset";
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (existing != null) { EditorUtility.CopySerialized(mesh, existing); mesh = existing; }
                else AssetDatabase.CreateAsset(mesh, path);
                var go = new GameObject($"Water {x0:0}");
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = true;
                go.isStatic = true;
            }
            Debug.Log($"[WaterRoad] water: {verts} vertices in {Mathf.CeilToInt(WorldLayout.SizeX / chunk)} pieces");
        }

        /// <summary>Column spacing along x: a metre in the rapids (standing waves), two elsewhere.</summary>
        static float WaterStep(float x) => Water.RapidAt(x) > 0.001f || Water.RapidAt(x + 2f) > 0.001f ? 1f : 2f;

        /// <summary>The z positions of one column's vertices: every 20 m across the map, every metre near the river.</summary>
        static List<float> WaterColumn(float x)
        {
            var zs = new List<float>();
            float mid = WorldLayout.RiverZ(x), lo = Mathf.Max(0f, mid - WaterBand), hi = Mathf.Min(WorldLayout.SizeZ, mid + WaterBand);
            for (float z = 0f; z < lo - 2f; z += 20f) zs.Add(z);
            zs.Add(lo);
            for (float k = Mathf.Ceil(lo - mid + 0.001f); mid + k < hi; k += 1f) zs.Add(mid + k);
            zs.Add(hi);
            float first = Mathf.Ceil((hi + 2f) / 20f) * 20f;
            for (float z = first; z < WorldLayout.SizeZ; z += 20f) zs.Add(z);
            if (zs[zs.Count - 1] < WorldLayout.SizeZ) zs.Add(WorldLayout.SizeZ);
            return zs;
        }

        static Mesh WaterChunk(float x0, float x1)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var cols = new List<float> { x0 };
            for (float x = x0; x < x1 - 0.01f;) { x = Mathf.Min(x1, x + WaterStep(x)); cols.Add(x); }
            int prevStart = -1, prevCount = 0;
            foreach (float x in cols)
            {
                List<float> zs = WaterColumn(x);
                int start = verts.Count;
                float y = Water.SurfaceY(x);
                foreach (float z in zs) verts.Add(new Vector3(x, y, z));
                if (prevStart >= 0)
                {
                    // Zip the two columns together: always step along whichever side's next vertex is nearer.
                    int i = 0, j = 0;
                    while (i < prevCount - 1 || j < zs.Count - 1)
                    {
                        bool stepLeft = j >= zs.Count - 1 || (i < prevCount - 1 && verts[prevStart + i + 1].z <= verts[start + j + 1].z);
                        if (stepLeft) { tris.Add(prevStart + i); tris.Add(prevStart + i + 1); tris.Add(start + j); i++; }
                        else { tris.Add(prevStart + i); tris.Add(start + j + 1); tris.Add(start + j); j++; }
                    }
                }
                prevStart = start; prevCount = zs.Count;
            }
            var mesh = new Mesh { name = $"Water_{x0:0000}" };
            mesh.indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            var normals = new Vector3[verts.Count];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            mesh.normals = normals;
            Bounds b = mesh.bounds; b.Expand(new Vector3(0f, 4f, 0f)); mesh.bounds = b;   // room for the waves
            return mesh;
        }

        /// <summary>Rocks on the river's bed (Bruce 12-23): singly and in clusters, half sunk, low enough to swim over. No
        /// colliders: they are only there to be seen through the water.</summary>
        static void DressRiverBed(Terrain terrain, WoodKit kit)
        {
            if (kit.rocks == null) return;
            var root = new GameObject("River Bed").transform;
            var rng = new System.Random(Seed + 1224);
            float R() => (float)rng.NextDouble();
            int n = 0;
            for (float x = 70f; x < WorldLayout.SizeX - WorldLayout.WallInset; x += 3.2f + R() * 4f)
            {
                float across = (R() + R() - 1f) * 19f;
                int cluster = R() < 0.35f ? 2 + rng.Next(3) : 1;
                for (int k = 0; k < cluster; k++)
                {
                    float px = x + (k == 0 ? 0f : (R() - 0.5f) * 3.5f), pz = WorldLayout.RiverZ(px) + across + (k == 0 ? 0f : (R() - 0.5f) * 3.5f);
                    float bed = terrain.SampleHeight(new Vector3(px, 0f, pz)), deep = WorldLayout.WaterLevel - bed;
                    float sc = 0.35f + R() * R() * 1.1f, yaw = R() * 360f;
                    GameObject proto = Pick(kit.rocks, rng);
                    if (deep < 0.7f) continue;
                    var go = Place(proto, root, new Vector3(px, bed - 0.12f - sc * 0.2f, pz), yaw, sc);
                    foreach (Collider c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                    // Whatever its shape, its top stays well under the surface.
                    float top = float.MinValue;
                    foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, r.bounds.max.y);
                    float over = top - (WorldLayout.WaterLevel - 0.35f);
                    if (over > 0f) go.transform.position += Vector3.down * over;
                    n++;
                }
            }
            Debug.Log($"[WaterRoad] river bed: {n} rocks");
        }

        // ---- Baked textures: no downloads ----

        /// <summary>Ripples: a sum of sine waves that tile, slopes in RG, height in B.</summary>
        static Texture2D BakeRippleTexture()
        {
            const int N = 256;
            var rnd = new System.Random(7);
            var waves = new List<(int kx, int ky, float p, float a)>();
            for (int i = 0; i < 24; i++)
            {
                int k = 2 + rnd.Next(14);
                double ang = rnd.NextDouble() * Mathf.PI * 2;
                int kx = Mathf.RoundToInt((float)System.Math.Cos(ang) * k), ky = Mathf.RoundToInt((float)System.Math.Sin(ang) * k);
                waves.Add((kx, ky, (float)rnd.NextDouble() * 6.28f, 1f / Mathf.Pow(Mathf.Sqrt(kx * kx + ky * ky) + 1f, 1.1f)));
            }
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float h = 0, dx = 0, dy = 0;
                    foreach (var w in waves)
                    {
                        float ph = 2f * Mathf.PI * (w.kx * x + w.ky * y) / N + w.p;
                        h += w.a * Mathf.Sin(ph); dx += w.a * Mathf.Cos(ph) * w.kx; dy += w.a * Mathf.Cos(ph) * w.ky;
                    }
                    px[y * N + x] = new Color32(B(128 + dx * 16), B(128 + dy * 16), B(128 + h * 90), 255);
                }
            return SaveTexture(px, N, "WaterRipples");
        }

        /// <summary>Foam: R clumps of bubbly foam, G thin lace, B a slow patch noise (phase jitter). All tile.</summary>
        static Texture2D BakeFoamTexture()
        {
            const int N = 256;
            var rnd = new System.Random(3);
            var pts = new List<Vector3>();
            for (int i = 0; i < 140; i++) pts.Add(new Vector3((float)rnd.NextDouble() * N, (float)rnd.NextDouble() * N, 2.5f + (float)rnd.NextDouble() * 7f));
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float f1 = 1e9f, f2 = 1e9f;
                    foreach (var p in pts)
                        for (int oy = -1; oy <= 1; oy++)
                            for (int ox = -1; ox <= 1; ox++)
                            {
                                float q = Mathf.Sqrt((x - p.x - ox * N) * (x - p.x - ox * N) + (y - p.y - oy * N) * (y - p.y - oy * N)) / p.z;
                                if (q < f1) { f2 = f1; f1 = q; } else if (q < f2) f2 = q;
                            }
                    float patch = TileFbm(x / (float)N, y / (float)N);
                    float bub = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.85f, Mathf.Min(f1, 1f)));
                    float lace = Mathf.Pow(1f - Mathf.Min(1f, (f2 - f1) * 1.4f), 2.2f);
                    float v = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.75f, patch)) * (0.45f + 0.55f * bub);
                    px[y * N + x] = new Color32(B(v * 255), B(lace * 255), B(patch * 255), 255);
                }
            return SaveTexture(px, N, "WaterFoam");
        }

        static byte B(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v), 0, 255);

        static float TileHash(int x, int y) { float s = Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.5453f; return s - Mathf.Floor(s); }

        /// <summary>Value noise that wraps every <c>period</c> cells.</summary>
        static float TileNoise(float x, float y, int period)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy, ux = fx * fx * (3 - 2 * fx), uy = fy * fy * (3 - 2 * fy);
            int M(int v) => ((v % period) + period) % period;
            float a = TileHash(M(ix), M(iy)), b = TileHash(M(ix + 1), M(iy)), c = TileHash(M(ix), M(iy + 1)), d = TileHash(M(ix + 1), M(iy + 1));
            return a + (b - a) * ux + (c - a) * uy + (a - b - c + d) * ux * uy;
        }

        static float TileFbm(float u, float v)
        {
            float s = 0f, amp = 0.5f; int f = 4;
            for (int i = 0; i < 4; i++) { s += amp * TileNoise(u * f, v * f, f); f *= 2; amp *= 0.5f; }
            return s;
        }

        static Texture2D SaveTexture(Color32[] px, int n, string name)
        {
            string path = $"{Dir}/Textures/{name}.asset";
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { name = name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            tex.SetPixels32(px);
            tex.Apply(true, false);
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(tex, path);
            return tex;
        }

        // ---- The Ruin Rapids: boulders in the channel ----

        static void BuildRapids(Terrain terrain)
        {
            var root = new GameObject("Rapids");
            root.AddComponent<RapidsSpray>();
            int i = 0;
            foreach (Vector3 b in Water.Boulders)
            {
                Vector3 c = Water.BoulderAt(b);
                float bed = terrain.SampleHeight(c) + terrain.GetPosition().y;
                float r = b.z, top = WorldLayout.WaterLevel + r * 0.45f, bottom = bed - 0.4f;
                GameObject rock = ArtPiece(RocksFbx, $"Rock_{i % 3}", root.transform, $"Boulder {i}");
                if (rock == null)
                {
                    rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    rock.name = $"Boulder {i}";
                    Object.DestroyImmediate(rock.GetComponent<Collider>());
                    rock.transform.SetParent(root.transform, false);
                    rock.GetComponent<Renderer>().sharedMaterial = Mat("Rock", StoneGrey, 0.2f);
                }
                // Fit the rock to its spot: about 2r across, from under the bed to just above the water.
                Mesh mesh = rock.GetComponent<MeshFilter>().sharedMesh;
                Bounds mb = mesh.bounds;
                float sx = 2f * r / Mathf.Max(mb.size.x, 0.01f), sz = 2f * r * 0.85f / Mathf.Max(mb.size.z, 0.01f);
                float sy = (top - bottom) / Mathf.Max(mb.size.y, 0.01f);
                rock.transform.localScale = new Vector3(sx, sy, sz);
                rock.transform.rotation = Quaternion.Euler(0f, (i * 73) % 360, 0f);
                // Put the scaled mesh's bottom on 'bottom' (rotation about y keeps heights).
                rock.transform.position = new Vector3(c.x, bottom - mb.min.y * sy, c.z);
                // Recentre on x/z: the mesh's pivot may not be its middle.
                Vector3 off = rock.GetComponent<Renderer>().bounds.center - rock.transform.position; off.y = 0f;
                rock.transform.position -= off;
                rock.AddComponent<MeshCollider>().sharedMesh = mesh;
                rock.isStatic = true;
                i++;
            }
            Debug.Log($"[WaterRoad] rapids: {i} boulders in the Ruin Rapids");
        }
    }
}
