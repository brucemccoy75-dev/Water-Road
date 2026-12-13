using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using WaterRoad.World;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// The ground pass: ground that looks grown, not stitched.
    ///  - Softer ground textures, 8 to 12 m tiles, with a height map in alpha (no pebble print).
    ///  - A finer, noise-roughened paint map, so layer edges wander instead of following a grid.
    ///  - The WaterRoad/Ground terrain shader: height blends, anti-tiling, the large colour drift
    ///    shared with the grass, and a fade to flat colour with distance.
    ///  - Knee-high grass and ground cover as GPU-instanced terrain details, placed by zone: short
    ///    grass on the Plains, lush grass in the glades, tall drifts, flower drifts, reeds on the bank
    ///    and moss tufts on the forest floor. Nothing on trails, paths, set pieces or rock.
    ///  - Cloud shadows (a sun cookie) and the run-time GroundLife and AmbientLife components.
    /// Everything is generated from code and the seed, like the rest of the world.
    /// </summary>
    public static partial class WorldBuilder
    {
        const string GroundDir = Dir + "/Ground";
        public const int GroundAlphaRes = 2048;
        const int DetailRes = 1024, DetailPatch = 32;
        public const float GrassDistance = 75f;

        // ---- Ground textures ----

        /// <summary>Drop-in for <c>Layer()</c>: the same six names, a softer texture with height in alpha,
        /// and bigger tiles. Grass-bearing layers are pulled toward the grass root colour, so the ground
        /// between clumps reads as more grass, not as yellow floor.</summary>
        static TerrainLayer GroundLayer(string name, Color color, float variation)
        {
            Directory.CreateDirectory(GroundDir);
            Color c = color;
            float tile = 9f;
            switch (name)
            {
                case "DryGrass": c = Color.Lerp(color, Hex(0x666A34), 0.62f); tile = 11f; break;
                case "Sage": c = Color.Lerp(color, Hex(0x5E6A3C), 0.35f); tile = 11f; break;
                case "Moss": c = Color.Lerp(color, DeepPine, 0.15f); tile = 9f; break;
                case "PineLitter": tile = 8f; break;
                case "Earth": c = Color.Lerp(color, Hex(0x67645C), 0.8f); tile = 7f; break;   // greyish: the warm sun and grade turn it a worn brown (the ochre came out orange)
                case "Slate": tile = 12f; break;
            }
            string texPath = $"{GroundDir}/{name}.png";
            const int N = 512;
            int seed = name.Length * 31 + name[0] + 7;
            var px = new Color[N * N];
            var ht = new float[N * N];
            // Soft blotches at three scales; height starts from the same noise.
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N, v = y / (float)N;
                    float n = TileNoise(u * 3, v * 3, 3, seed) * 0.5f + TileNoise(u * 9, v * 9, 9, seed + 1) * 0.32f + TileNoise(u * 27, v * 27, 27, seed + 2) * 0.18f;
                    float k = 1f + (n - 0.5f) * variation * 2.4f;
                    px[y * N + x] = new Color(c.r * k, c.g * k, c.b * k, 1f);
                    ht[y * N + x] = n * 0.5f;
                }
            var rnd = new System.Random(seed);
            float R() => (float)rnd.NextDouble();
            void Dab(float cx, float cy, float r, Color col, float a, float h)
            {
                int ir = Mathf.CeilToInt(r) + 1;
                for (int dy = -ir; dy <= ir; dy++)
                    for (int dx = -ir; dx <= ir; dx++)
                    {
                        float d = Mathf.Sqrt(dx * dx + dy * dy) / r;
                        if (d >= 1f) continue;
                        float w = (1f - d * d) * a;
                        int ix = ((Mathf.RoundToInt(cx) + dx) % N + N) % N, iy = ((Mathf.RoundToInt(cy) + dy) % N + N) % N;
                        int i = iy * N + ix;
                        px[i] = Color.Lerp(px[i], col, w);
                        ht[i] = Mathf.Max(ht[i], h * (1f - d * d));
                    }
            }
            bool grass = name == "Moss" || name == "DryGrass" || name == "Sage";
            if (grass)
            {
                // Low-contrast tufts: soft clusters, a little lighter, high in the height map
                // (so grass wins the blend at its tufts and dirt shows between; kept below Earth's stones).
                for (int i = 0; i < 520; i++)
                {
                    float cx = R() * N, cy = R() * N, s = 3f + R() * 6f;
                    float shade = 1.04f + R() * 0.1f;
                    Dab(cx, cy, s, new Color(c.r * shade, c.g * shade, c.b * shade), 0.45f, 0.5f + R() * 0.2f);
                }
                for (int i = 0; i < 260; i++)
                {
                    float shade = 0.86f + R() * 0.06f;
                    Dab(R() * N, R() * N, 2f + R() * 4f, new Color(c.r * shade, c.g * shade, c.b * shade), 0.4f, 0.2f);
                }
            }
            else if (name == "PineLitter")
            {
                for (int i = 0; i < 900; i++)
                {
                    float ang = R() * Mathf.PI, len = 4 + R() * 7, x0 = R() * N, y0 = R() * N;
                    float shade = R() < 0.5f ? 1.1f : 0.85f;
                    var col = new Color(c.r * shade, c.g * shade, c.b * shade);
                    for (float t = 0; t < len; t += 0.7f)
                        Dab(x0 + Mathf.Cos(ang) * t, y0 + Mathf.Sin(ang) * t, 1.1f, col, 0.3f, 0.5f);
                }
            }
            else if (name == "Earth")
            {
                for (int i = 0; i < ht.Length; i++) ht[i] += 0.15f;   // grass tufts no longer polka-dot bare ground
                // A few soft stones, low contrast: high in the height map so they poke through grass edges.
                for (int i = 0; i < 70; i++)
                {
                    float cx = R() * N, cy = R() * N, r = 2.5f + R() * 5f;
                    Dab(cx + 1.2f, cy - 1.2f, r, c * 0.82f, 0.35f, 0f);
                    Dab(cx, cy, r, Color.Lerp(c, StoneGrey, 0.45f) * (1.0f + R() * 0.08f), 0.55f, 0.85f + R() * 0.15f);
                }
            }
            else if (name == "Slate")
            {
                for (int y = 0; y < N; y++)
                {
                    float band = TileNoise(y / 24f, 0, 21, seed + 5);
                    for (int x = 0; x < N; x++)
                    {
                        int i = y * N + x;
                        px[i] *= 0.93f + band * 0.12f;
                        ht[i] = 0.4f + band * 0.5f;
                    }
                }
            }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true);
            for (int i = 0; i < px.Length; i++) px[i].a = Mathf.Clamp01(ht[i]);
            tex.SetPixels(px);
            tex.Apply(true);
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath);
            var imp = (TextureImporter)AssetImporter.GetAtPath(texPath);
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.filterMode = FilterMode.Trilinear;
            imp.anisoLevel = 4;
            imp.alphaSource = TextureImporterAlphaSource.FromInput;
            imp.alphaIsTransparency = false;
            imp.SaveAndReimport();

            var layer = Asset($"{Dir}/{name}.terrainlayer", () => new TerrainLayer());
            layer.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            layer.tileSize = new Vector2(tile, tile);
            layer.smoothness = 0f;
            layer.metallic = 0f;
            EditorUtility.SetDirty(layer);
            groundAvg[name] = c;
            return layer;
        }

        static readonly Dictionary<string, Color> groundAvg = new Dictionary<string, Color>();

        // ---- Paint map ----

        /// <summary>Breaks the paint map's edges: every pixel takes its weights from a spot nudged by
        /// two scales of noise (about 3 m and 0.8 m), so borders between grass, litter, earth and rock
        /// wander and fray instead of following the grid. Call on the finished alpha array.</summary>
        static void RoughenAlpha(float[,,] alpha)
        {
            int rz = alpha.GetLength(0), rx = alpha.GetLength(1), n = alpha.GetLength(2);
            var src = (float[,,])alpha.Clone();
            float mx = WorldLayout.SizeX / (rx - 1), mz = WorldLayout.SizeZ / (rz - 1);   // metres per pixel
            for (int zi = 0; zi < rz; zi++)
            {
                float z = zi * mz;
                for (int xi = 0; xi < rx; xi++)
                {
                    float x = xi * mx;
                    float ox = (Mathf.PerlinNoise(x * 0.16f + 3.1f, z * 0.16f + 9.4f) - 0.5f) * 6f + (Mathf.PerlinNoise(x * 0.7f + 1.3f, z * 0.7f + 5.2f) - 0.5f) * 1.6f;
                    float oz = (Mathf.PerlinNoise(x * 0.16f + 41.7f, z * 0.16f + 2.6f) - 0.5f) * 6f + (Mathf.PerlinNoise(x * 0.7f + 17.9f, z * 0.7f + 8.8f) - 0.5f) * 1.6f;
                    int sx = Mathf.Clamp(Mathf.RoundToInt((x + ox) / mx), 0, rx - 1);
                    int sz = Mathf.Clamp(Mathf.RoundToInt((z + oz) / mz), 0, rz - 1);
                    for (int i = 0; i < n; i++) alpha[zi, xi, i] = src[sz, sx, i];
                }
            }
        }

        // ---- The terrain material ----

        /// <summary>The WaterRoad/Ground material for this terrain, bound to its paint maps and layers.
        /// The terrain should draw with instancing off (the shader reads the mesh, not the heightmap).</summary>
        static Material GroundMaterial(Terrain terrain)
        {
            TerrainData td = terrain.terrainData;
            Shader shader = Shader.Find("WaterRoad/Ground");
            if (shader == null)
            {
                Debug.LogWarning("[WaterRoad] WaterRoad/Ground shader missing, keeping URP Terrain/Lit");
                return terrain.materialTemplate;
            }
            string path = Dir + "/Ground.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            BindGround(m, td);
            var layers = td.terrainLayers;
            var tileA = new Vector4(8, 8, 8, 8);
            var tileB = new Vector4(8, 8, 8, 8);
            for (int i = 0; i < layers.Length && i < 6; i++)
            {
                TerrainLayer l = layers[i];
                m.SetTexture("_L" + i, l.diffuseTexture);
                float tile = l.tileSize.x;
                if (i < 4) tileA[i] = tile; else tileB[i - 4] = tile;
                Color avg = groundAvg.TryGetValue(l.name, out Color a) ? a : AverageColour(l.diffuseTexture);
                m.SetColor("_Avg" + i, avg);
            }
            m.SetVector("_TileA", tileA);
            m.SetVector("_TileB", tileB);
            // Which layers are alive (take the green-gold drift): Moss, PineLitter (a little), DryGrass,
            // Earth (a little), Slate (no), Sage.
            m.SetVector("_LiveA", new Vector4(1f, 0.35f, 1f, 0f));
            m.SetVector("_LiveB", new Vector4(0f, 1f, 0f, 0f));
            EditorUtility.SetDirty(m);
            terrain.materialTemplate = m;
            terrain.drawInstanced = false;
            terrain.basemapDistance = 20000f;   // the shader fades to flat colour itself
            return m;
        }

        public static void BindGround(Material m, TerrainData td)
        {
            Texture2D c0 = td.alphamapTextureCount > 0 ? td.GetAlphamapTexture(0) : null;
            Texture2D c1 = td.alphamapTextureCount > 1 ? td.GetAlphamapTexture(1) : null;
            if (c0 != null) m.SetTexture("_Ctrl0", c0);
            if (c1 != null) m.SetTexture("_Ctrl1", c1);
        }

        static Color AverageColour(Texture2D t)
        {
            if (t == null) return Color.grey;
            string p = AssetDatabase.GetAssetPath(t);
            var copy = new Texture2D(2, 2);
            if (string.IsNullOrEmpty(p) || !copy.LoadImage(File.ReadAllBytes(p))) return Color.grey;
            Color[] px = copy.GetPixels(copy.mipmapCount - 1);
            Object.DestroyImmediate(copy);
            return px.Length > 0 ? px[0] : Color.grey;
        }

        // ---- Grass and ground cover ----

        enum Cover { Short, Lush, Tall, FlowerYellow, FlowerWhite, FlowerPurple, Reeds, Moss }

        /// <summary>Plants the grass and ground cover as terrain details. Reads the finished paint map,
        /// so grass grows where the ground is grass and never on earth, paths, trails or rock.</summary>
        static void PaintGrass(Terrain terrain)
        {
            Directory.CreateDirectory(GroundDir);
            TerrainData td = terrain.terrainData;
            var protos = new List<DetailPrototype>
            {
                Proto("GrassShort", ClumpMesh(9, 0.42f, 0.05f, 0.2f, 11, Color.white), GrassMat("GrassShort", 0x55652C, 0xC2BC72, 0xC2A260, 0.3f, 0.28f), 0.8f, 1.25f),
                Proto("GrassLush", ClumpMesh(12, 0.55f, 0.055f, 0.22f, 23, Color.white), GrassMat("GrassLush", 0x3F5A2C, 0x90A955, 0xB9B060, 0.15f, 0.3f), 0.8f, 1.3f),
                Proto("GrassTall", ClumpMesh(10, 0.75f, 0.045f, 0.24f, 37, Color.white), GrassMat("GrassTall", 0x6B6A35, 0xD8C67E, 0xC9A458, 0.45f, 0.38f), 0.8f, 1.2f),
                Proto("FlowerYellow", FlowerMesh(5, Hex(0xE8C547), 41), FlowerMat("Flower"), 0.8f, 1.2f),
                Proto("FlowerWhite", FlowerMesh(6, Hex(0xEDE8DA), 43), FlowerMat("Flower"), 0.8f, 1.2f),
                Proto("FlowerPurple", FlowerMesh(4, Hex(0x8E6BB5), 47), FlowerMat("Flower"), 0.8f, 1.2f),
                Proto("Reeds", ReedMesh(53), FlowerMat("Reed"), 0.8f, 1.25f),
                Proto("MossTuft", ClumpMesh(14, 0.11f, 0.045f, 0.28f, 59, Color.white), GrassMat("MossTuft", 0x2E4630, 0x6F8A45, 0x6B4A32, 0.25f, 0.05f), 0.8f, 1.6f),
            };
            td.detailPrototypes = protos.ToArray();
            td.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
            td.SetDetailResolution(DetailRes, DetailPatch);
            td.RefreshPrototypes();

            int ar = td.alphamapResolution;
            float[,,] alpha = td.GetAlphamaps(0, 0, ar, ar);
            int nl = alpha.GetLength(2);
            int count = protos.Count;
            var maps = new int[count][,];
            for (int i = 0; i < count; i++) maps[i] = new int[DetailRes, DetailRes];
            var rnd = new System.Random(Seed + 404);
            float cellX = WorldLayout.SizeX / DetailRes, cellZ = WorldLayout.SizeZ / DetailRes;
            float cellArea = cellX * cellZ;
            int Round(float v) { int k = Mathf.FloorToInt(v); return k + (rnd.NextDouble() < v - k ? 1 : 0); }
            long planted = 0;

            for (int zi = 0; zi < DetailRes; zi++)
            {
                float nz = (zi + 0.5f) / DetailRes, z = nz * WorldLayout.SizeZ;
                int az = Mathf.Clamp(Mathf.RoundToInt(nz * (ar - 1)), 0, ar - 1);
                for (int xi = 0; xi < DetailRes; xi++)
                {
                    float nx = (xi + 0.5f) / DetailRes, x = nx * WorldLayout.SizeX;
                    int ax = Mathf.Clamp(Mathf.RoundToInt(nx * (ar - 1)), 0, ar - 1);
                    float h = td.GetInterpolatedHeight(nx, nz);
                    float shore = WorldLayout.ShoreDistance(x, z);
                    float wMoss = alpha[az, ax, 0], wLitter = alpha[az, ax, 1], wDry = alpha[az, ax, 2];
                    float wEarth = alpha[az, ax, 3], wRock = alpha[az, ax, 4], wSage = nl > 5 ? alpha[az, ax, 5] : 0f;

                    // Reeds first: the wet band at the water's edge, in clumps, feet at the waterline (not standing
                    // out in the river, where the water's shore foam lit every submerged stem white).
                    if (shore > 8.5f && shore < 15f && h > WorldLayout.WaterLevel - 0.1f && h < WorldLayout.WaterLevel + 2.6f && wRock < 0.3f)
                    {
                        float clump = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.48f, 0.7f, Mathf.PerlinNoise(x * 0.05f + 3f, z * 0.05f + 77f)));
                        float band = 1f - Mathf.Abs(shore - 11.5f) / 3.5f;
                        maps[(int)Cover.Reeds][zi, xi] = Round(clump * band * 1.6f * cellArea);
                    }
                    if (h < WorldLayout.WaterLevel + 0.4f) continue;
                    float slope = td.GetSteepness(nx, nz);
                    if (slope > 34f) continue;
                    if (GroundExcluded(x, z)) continue;

                    // Bare ground (earth, paths, trails, mud) and rock keep grass off, with a frayed edge.
                    float bare = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.22f, 0.55f, wEarth + wRock * 1.5f));
                    float allow = (1f - bare) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(24f, 34f, slope)));
                    if (allow <= 0.01f) continue;
                    float canopy = Wilds.Canopy(x, z);
                    float glade = Wilds.GladeAmount(x, z, out _);
                    float sun = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.72f, canopy));
                    float grassy = Mathf.Clamp01(wDry + wSage);
                    bool hillView = Wilds.InHillView(x, z);

                    // Short grass: wherever the ground is dry grass or sage and the sky is open (Plains, edge).
                    // Sunny moss (the bank, open wood) takes the green lush grass instead: the gold short
                    // grass on green moss read as straw scattered on a lawn.
                    float shortG = grassy * 4.2f;
                    shortG *= allow * Mathf.Lerp(0.15f, 1f, sun) * (1f - glade);
                    // Lush grass in the glades, thinning at their edges.
                    float lush = glade * allow * 6.5f + wMoss * sun * (1f - glade) * 2.2f * allow;
                    // Tall drifts on the Plains and in the band, kept out of the kept views of Watch Hill.
                    float drift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 0.78f, Mathf.PerlinNoise(x * 0.012f + 50f, z * 0.012f + 20f)));
                    float tall = hillView ? 0f : drift * grassy * allow * sun * 2.2f;
                    shortG *= 1f - drift * 0.6f;
                    // Flowers in drifts, one colour per drift, mostly in glades and on the Plains.
                    float fl = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.68f, 0.82f, Mathf.PerlinNoise(x * 0.022f + 9f, z * 0.022f + 31f)));
                    float flowers = fl * allow * sun * (glade * 0.9f + grassy * 0.35f);
                    float pick = Mathf.PerlinNoise(x * 0.006f + 70f, z * 0.006f + 5f);
                    Cover flower = pick < 0.42f ? Cover.FlowerYellow : pick < 0.62f ? Cover.FlowerWhite : Cover.FlowerPurple;
                    // Moss tufts on the shaded forest floor, in cushions.
                    float cushion = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.7f, Mathf.PerlinNoise(x * 0.09f + 13f, z * 0.09f + 3f)));
                    float moss = (wMoss + wLitter * 0.3f) * (1f - sun * 0.7f) * (1f - glade) * cushion * allow * 2.2f;

                    int a = Round(shortG * cellArea), b = Round(lush * cellArea), c = Round(tall * cellArea);
                    int d = Round(flowers * 0.9f * cellArea), e = Round(moss * cellArea);
                    maps[(int)Cover.Short][zi, xi] = a;
                    maps[(int)Cover.Lush][zi, xi] = b;
                    maps[(int)Cover.Tall][zi, xi] = c;
                    maps[(int)flower][zi, xi] = d;
                    maps[(int)Cover.Moss][zi, xi] = e;
                    planted += a + b + c + d + e;
                }
            }
            for (int i = 0; i < count; i++) td.SetDetailLayer(0, 0, i, maps[i]);
            terrain.detailObjectDistance = GrassDistance;
            terrain.detailObjectDensity = 1f;
            terrain.drawTreesAndFoliage = true;
            EditorUtility.SetDirty(td);
            Debug.Log($"[WaterRoad] ground cover: {planted:N0} grass clumps, flowers, reeds and moss tufts in {count} layers");
        }

        static bool GroundExcluded(float x, float z)
        {
            var p = new Vector2(x, z);
            foreach (var (c, r) in exclusions)
                if ((p - c).sqrMagnitude < r * r * 0.7f) return true;
            return false;
        }

        static DetailPrototype Proto(string name, Mesh mesh, Material mat, float minScale, float maxScale)
        {
            string meshPath = $"{GroundDir}/{name}.asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (old != null) { old.Clear(); EditorUtility.CopySerialized(mesh, old); mesh = old; }
            else AssetDatabase.CreateAsset(mesh, meshPath);
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{GroundDir}/{name}.prefab");
            Object.DestroyImmediate(go);
            return new DetailPrototype
            {
                usePrototypeMesh = true,
                prototype = prefab,
                renderMode = DetailRenderMode.VertexLit,
                useInstancing = true,
                minWidth = minScale, maxWidth = maxScale,
                minHeight = minScale, maxHeight = maxScale,
                noiseSpread = 0.35f,
                healthyColor = Color.white, dryColor = Color.white,
                alignToGround = 0.6f,
                positionJitter = 1f,
                useDensityScaling = true,
            };
        }

        static Material GrassMat(string name, int root, int tip, int dry, float dryAmount, float wind)
        {
            Material m = GroundMat(name);
            m.SetColor("_BaseColor", Hex(root));
            m.SetColor("_TipColor", Hex(tip));
            m.SetColor("_DryColor", Hex(dry));
            m.SetFloat("_DryAmount", dryAmount);
            m.SetFloat("_UseMacro", 1f);
            m.SetFloat("_WindStrength", wind);
            m.SetFloat("_FadeDistance", GrassDistance);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Flowers and reeds carry their own colours in the mesh; the material is white.</summary>
        static Material FlowerMat(string name)
        {
            Material m = GroundMat(name);
            m.SetColor("_BaseColor", Color.white * 0.85f);
            m.SetColor("_TipColor", Color.white);
            m.SetFloat("_DryAmount", 0f);
            m.SetFloat("_UseMacro", 0.25f);
            m.SetFloat("_WindStrength", name == "Reed" ? 0.2f : 0.25f);
            m.SetFloat("_GustBright", 0.05f);
            m.SetFloat("_FadeDistance", GrassDistance);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material GroundMat(string name)
        {
            Shader shader = Shader.Find("WaterRoad/Grass");
            string path = $"{GroundDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            if (shader != null) m.shader = shader;
            m.enableInstancing = true;
            return m;
        }

        // ---- Meshes (vertex colour rgb = colour, alpha = height up the plant) ----

        sealed class MeshB
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Color> c = new List<Color>();
            public readonly List<int> t = new List<int>();
            public int Add(Vector3 p, Vector3 nn, Color col) { v.Add(p); n.Add(nn); c.Add(col); return v.Count - 1; }
            public void Tri(int a, int b, int d) { t.Add(a); t.Add(b); t.Add(d); }
            public Mesh Build(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetTriangles(t, 0);
                m.RecalculateBounds();
                return m;
            }

            /// <summary>A tapered blade from base, rising h, leaning by lean at the tip, w wide at the root.</summary>
            public void Blade(Vector3 basePos, Vector3 side, Vector3 lean, float h, float w, Color rgb, float hStart = 0f, float hEnd = 1f)
            {
                Vector3 face = Vector3.Cross(side, Vector3.up).normalized;
                float[] rows = { 0f, 0.4f, 0.75f };
                int prevL = -1, prevR = -1;
                foreach (float r in rows)
                {
                    Vector3 mid = basePos + Vector3.up * (h * r) + lean * (r * r);
                    float hw = w * 0.5f * (1f - r * 0.8f);
                    float a = Mathf.Lerp(hStart, hEnd, r);
                    int l = Add(mid - side * hw, face, new Color(rgb.r, rgb.g, rgb.b, a));
                    int rr = Add(mid + side * hw, face, new Color(rgb.r, rgb.g, rgb.b, a));
                    if (prevL >= 0) { Tri(prevL, l, rr); Tri(prevL, rr, prevR); }
                    prevL = l; prevR = rr;
                }
                int tip = Add(basePos + Vector3.up * h + lean, face, new Color(rgb.r, rgb.g, rgb.b, hEnd));
                Tri(prevL, tip, prevR);
            }

            /// <summary>Two crossed quads (a flower head or a cattail), centred at p.</summary>
            public void Cross(Vector3 p, float wide, float tallness, Color rgb, float a)
            {
                for (int k = 0; k < 2; k++)
                {
                    Vector3 s = (k == 0 ? Vector3.right : Vector3.forward) * wide * 0.5f;
                    Vector3 up = Vector3.up * tallness * 0.5f;
                    Vector3 nn = k == 0 ? Vector3.forward : Vector3.right;
                    var col = new Color(rgb.r, rgb.g, rgb.b, a);
                    int i0 = Add(p - s - up, nn, col), i1 = Add(p + s - up, nn, col), i2 = Add(p + s + up, nn, col), i3 = Add(p - s + up, nn, col);
                    Tri(i0, i1, i2); Tri(i0, i2, i3);
                }
            }
        }

        static Mesh ClumpMesh(int blades, float h, float w, float radius, int seed, Color rgb)
        {
            var rnd = new System.Random(seed);
            float R() => (float)rnd.NextDouble();
            var b = new MeshB();
            for (int i = 0; i < blades; i++)
            {
                float ang = R() * Mathf.PI * 2f, rr = radius * Mathf.Sqrt(R());
                var basePos = new Vector3(Mathf.Cos(ang) * rr, 0f, Mathf.Sin(ang) * rr);
                float face = R() * Mathf.PI;
                var side = new Vector3(Mathf.Cos(face), 0f, Mathf.Sin(face));
                // Outer blades lean outward more, so the clump reads as a tuft.
                Vector3 outward = rr > 0.001f ? basePos / rr : Vector3.forward;
                float bh = h * (0.65f + R() * 0.45f);
                Vector3 lean = (outward * (0.25f + rr / radius * 0.35f) + new Vector3(R() - 0.5f, 0, R() - 0.5f) * 0.3f) * bh;
                float shade = 0.88f + R() * 0.2f;
                b.Blade(basePos, side, lean, bh, w * (0.8f + R() * 0.4f), rgb * shade);
            }
            return b.Build("Clump");
        }

        static Mesh FlowerMesh(int stems, Color petal, int seed)
        {
            var rnd = new System.Random(seed);
            float R() => (float)rnd.NextDouble();
            var b = new MeshB();
            Color stem = Hex(0x5B7232);
            for (int i = 0; i < stems; i++)
            {
                float ang = R() * Mathf.PI * 2f, rr = 0.16f * Mathf.Sqrt(R());
                var basePos = new Vector3(Mathf.Cos(ang) * rr, 0f, Mathf.Sin(ang) * rr);
                float face = R() * Mathf.PI;
                var side = new Vector3(Mathf.Cos(face), 0f, Mathf.Sin(face));
                float h = 0.28f + R() * 0.2f;
                var lean = new Vector3(R() - 0.5f, 0, R() - 0.5f) * 0.1f;
                b.Blade(basePos, side, lean, h, 0.018f, stem, 0f, 0.9f);
                float shade = 0.9f + R() * 0.15f;
                b.Cross(basePos + lean + Vector3.up * h, 0.07f + R() * 0.04f, 0.05f, petal * shade, 1f);
            }
            // A few leaves at the base, so a flower drift sits in green.
            for (int i = 0; i < 4; i++)
            {
                float ang = R() * Mathf.PI * 2f;
                var side = new Vector3(Mathf.Cos(ang + 1.57f), 0, Mathf.Sin(ang + 1.57f));
                var lean = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * 0.12f;
                b.Blade(Vector3.zero, side, lean, 0.14f, 0.05f, Hex(0x4F6B3A), 0f, 0.5f);
            }
            return b.Build("Flowers");
        }

        static Mesh ReedMesh(int seed)
        {
            var rnd = new System.Random(seed);
            float R() => (float)rnd.NextDouble();
            var b = new MeshB();
            Color green = Hex(0x6E7A3E), brown = Hex(0x5A3F26);
            for (int i = 0; i < 8; i++)
            {
                float ang = R() * Mathf.PI * 2f, rr = 0.2f * Mathf.Sqrt(R());
                var basePos = new Vector3(Mathf.Cos(ang) * rr, 0f, Mathf.Sin(ang) * rr);
                float face = R() * Mathf.PI;
                var side = new Vector3(Mathf.Cos(face), 0f, Mathf.Sin(face));
                float h = 1.0f + R() * 0.6f;
                var lean = (basePos.normalized * 0.12f + new Vector3(R() - 0.5f, 0, R() - 0.5f) * 0.1f) * h;
                b.Blade(basePos, side, lean, h, 0.04f, green * (0.85f + R() * 0.25f));
                if (i < 3)
                {
                    // A cattail head three quarters of the way up.
                    float t = 0.8f;
                    Vector3 at = basePos + Vector3.up * (h * t) + lean * (t * t);
                    b.Cross(at, 0.045f, 0.16f, brown, t);
                }
            }
            return b.Build("Reeds");
        }

        // ---- Cloud shadows and the run-time pieces ----

        /// <summary>Soft cloud shadows: a tiling noise cookie on the sun, 420 m across, that GroundLife
        /// scrolls downwind. Never fully dark: the deepest shadow keeps about 60% of the sunlight.</summary>
        static void CloudShadows(Light sun)
        {
            Directory.CreateDirectory(GroundDir);
            string path = $"{GroundDir}/CloudCookie.png";
            const int N = 256;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N, v = y / (float)N;
                    float n = TileNoise(u * 4, v * 4, 4, 91) * 0.6f + TileNoise(u * 8, v * 8, 8, 92) * 0.28f + TileNoise(u * 16, v * 16, 16, 93) * 0.12f;
                    float cloud = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.48f, 0.68f, n));
                    float lit = 1f - cloud * 0.4f;
                    px[y * N + x] = new Color(lit, lit, lit, lit);
                }
            tex.SetPixels(px);
            tex.Apply(false);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.sRGBTexture = false;
            imp.mipmapEnabled = false;
            imp.SaveAndReimport();
            sun.cookie = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            var data = sun.GetComponent<UniversalAdditionalLightData>();
            if (data == null) data = sun.gameObject.AddComponent<UniversalAdditionalLightData>();
            data.lightCookieSize = new Vector2(420f, 420f);
            data.lightCookieOffset = Vector2.zero;
        }

        /// <summary>The ground pass after the scatter: grass, cloud shadows, and the run-time wind and life.
        /// Hook: call once from Build() after ScatterWoods, with the NetworkManager-free host object.</summary>
        static void BuildGround(Terrain terrain, Light sun)
        {
            PaintGrass(terrain);
            CloudShadows(sun);
            var host = new GameObject("Ground Life");
            var life = host.AddComponent<GroundLife>();
            var so = new SerializedObject(life);
            so.FindProperty("terrain").objectReferenceValue = terrain;
            so.FindProperty("sun").objectReferenceValue = sun;
            so.ApplyModifiedPropertiesWithoutUndo();
            var amb = host.AddComponent<AmbientLife>();
            var aso = new SerializedObject(amb);
            aso.FindProperty("spriteMaterial").objectReferenceValue = LifeSprites();
            aso.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>A 4-frame cut-out sprite sheet (wings open, wings closed, a leaf, spare) and its
        /// particle material, white so the particles' own colours tint it.</summary>
        static Material LifeSprites()
        {
            Directory.CreateDirectory(GroundDir);
            string path = $"{GroundDir}/LifeSprites.png";
            const int F = 64, W = F * 4;
            var tex = new Texture2D(W, F, TextureFormat.RGBA32, true);
            var px = new Color[W * F];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(1, 1, 1, 0);
            void Ellipse(int frame, float cx, float cy, float rx, float ry, float rot, float shade)
            {
                float cr = Mathf.Cos(rot), sr = Mathf.Sin(rot);
                for (int y = 0; y < F; y++)
                    for (int x = 0; x < F; x++)
                    {
                        float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                        float u = (dx * cr + dy * sr) / rx, v = (-dx * sr + dy * cr) / ry;
                        if (u * u + v * v > 1f) continue;
                        int i = y * W + frame * F + x;
                        px[i] = new Color(shade, shade, shade, 1f);
                    }
            }
            // Frame 0: wings open (four lobes and a dark body). Frame 1: wings nearly closed.
            Ellipse(0, 20, 38, 13, 10, 0.5f, 1f); Ellipse(0, 44, 38, 13, 10, -0.5f, 1f);
            Ellipse(0, 23, 22, 9, 7, -0.4f, 0.9f); Ellipse(0, 41, 22, 9, 7, 0.4f, 0.9f);
            Ellipse(0, 32, 30, 2.5f, 13, 0f, 0.25f);
            Ellipse(1, 27, 36, 5, 12, 0.15f, 0.95f); Ellipse(1, 37, 36, 5, 12, -0.15f, 0.95f);
            Ellipse(1, 32, 30, 2.5f, 13, 0f, 0.25f);
            // Frame 2: a leaf with a darker midrib.
            Ellipse(2, 32, 34, 11, 22, 0.35f, 1f);
            Ellipse(2, 32, 34, 1.2f, 21, 0.35f, 0.7f);
            tex.SetPixels(px);
            tex.Apply(true);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.alphaIsTransparency = true;
            imp.mipMapsPreserveCoverage = true;
            imp.alphaTestReferenceValue = 0.5f;
            imp.SaveAndReimport();

            string matPath = $"{GroundDir}/LifeSprites.mat";
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, matPath); }
            if (sh != null) m.shader = sh;
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
