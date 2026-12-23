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
    ///  - Structured ground textures, 7 to 12 m tiles: grass clumps, pebbly cracked earth, slab rock,
    ///    needles and twigs, with real height in alpha and a relief map (normal + cavity AO).
    ///  - A finer, noise-roughened paint map, so layer edges wander instead of following a grid.
    ///  - The WaterRoad/Ground terrain shader: frayed paint edges, tight height blends, lit relief, a
    ///    damp rim at living edges, anti-tiling, the colour drift shared with the grass, and a fade to
    ///    flat colour with distance. Tuned by a GroundProfile asset (one per biome).
    ///  - Knee-high grass and ground cover as GPU-instanced terrain details, placed by zone: short
    ///    grass on the Plains, lush grass in the glades, tall drifts, flower drifts, reeds on the bank
    ///    and moss tufts on the forest floor. Nothing on trails, paths, set pieces or rock. Grass thickens
    ///    along its own edge; the Plains are tall drifts broken by short-turf openings.
    ///  - Small props as details: pebbles at earth edges and down paths, stones at the foot of rock,
    ///    twigs on the needle floor (drawn within 40 m).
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

        /// <summary>Drop-in for <c>Layer()</c>: the same six names, a structured texture with real height in
        /// alpha (grass clumps, pebbles and cracks, slab joints, needles and twigs) and a relief map (rg =
        /// normal, b = cavity AO) that the Ground shader lights, so stones and joints catch the sun. Height
        /// is contrasty on purpose: it is what makes the tight height blend interlock layers at their edges.
        /// Grass-bearing layers are pulled toward the grass root colour, so the ground between clumps reads
        /// as more grass, not as yellow floor.</summary>
        static TerrainLayer GroundLayer(string name, Color color, float variation)
        {
            Directory.CreateDirectory(GroundDir);
            Color c = color;
            float tile = 9f, relief = 0.02f;   // relief: metres of bump for the full height range
            switch (name)
            {
                case "DryGrass": c = Color.Lerp(color, Hex(0x666A34), 0.62f); tile = 11f; relief = 0.06f; break;
                case "Sage": c = Color.Lerp(color, Hex(0x5E6A3C), 0.35f); tile = 11f; relief = 0.06f; break;
                case "Moss": c = Color.Lerp(color, DeepPine, 0.15f); tile = 9f; relief = 0.07f; break;
                case "PineLitter": tile = 8f; relief = 0.035f; break;
                case "Earth": c = Color.Lerp(color, Hex(0x67645C), 0.8f); tile = 7f; relief = 0.055f; break;   // greyish: the warm sun and grade turn it a worn brown (the ochre came out orange)
                case "Slate": tile = 16f; relief = 0.1f; break;
            }
            const int N = 512;
            float mpp = tile / N;   // metres per pixel
            int seed = name.Length * 31 + name[0] + 7;
            var px = new Color[N * N];
            var ht = new float[N * N];
            int P(float featureMetres) => Mathf.Clamp(Mathf.RoundToInt(tile / featureMetres), 1, N / 2);
            float Noise(float u, float v, float featureMetres, int s) { int p = P(featureMetres); return TileNoise(u * p, v * p, p, s); }

            // Soft blotches at three scales underneath everything (the old texture, quieter).
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N, v = y / (float)N;
                    float n = TileNoise(u * 3, v * 3, 3, seed) * 0.5f + TileNoise(u * 9, v * 9, 9, seed + 1) * 0.32f + TileNoise(u * 27, v * 27, 27, seed + 2) * 0.18f;
                    float k = 1f + (n - 0.5f) * variation * 1.6f;
                    px[y * N + x] = new Color(c.r * k, c.g * k, c.b * k, 1f);
                    ht[y * N + x] = n * 0.2f;
                }

            bool grass = name == "Moss" || name == "DryGrass" || name == "Sage";
            if (grass)
            {
                // Clumps (cells of ~0.22 m, cushions of ~0.35 m for moss), fine strands, a slow hue drift between
                // yellow-green and blue-green, darker gaps; dry grass shows straw in patches.
                bool moss = name == "Moss";
                float cell = moss ? 0.35f : 0.22f, radius = moss ? 0.3f : 0.16f;
                int g = P(cell);
                float dry = name == "DryGrass" ? 0.7f : name == "Sage" ? 0.2f : 0f;
                Color warm = new Color(c.r * 1.18f, c.g * 1.05f, c.b * 0.7f), cool = new Color(c.r * 0.8f, c.g * 0.97f, c.b * 1.08f);
                Color straw = Hex(0xA89A5C);
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float u = x / (float)N, v = y / (float)N;
                        TileWorley(u, v, g, seed + 3, out float f1, out _, out _);
                        float clump = Mathf.Clamp01(1f - f1 * (tile / g) / radius);
                        if (moss) clump = Mathf.SmoothStep(0f, 1f, clump);
                        float strand = Noise(u, v, 0.03f, seed + 4);
                        float hue = Noise(u, v, 1.6f, seed + 5), patch = Noise(u, v, 0.9f, seed + 6);
                        int i = y * N + x;
                        float pv = moss ? 0.68f + patch * 0.55f : 0.85f + patch * 0.3f;
                        Color col = Color.Lerp(cool, warm, moss ? Mathf.SmoothStep(0f, 1f, hue) : hue) * ((0.66f + clump * 0.38f + (strand - 0.5f) * 0.28f) * pv);
                        if (dry > 0f)
                        {
                            float dm = Mathf.Clamp01((Noise(u, v, 0.6f, seed + 7) - 0.5f) * 3f + dry) * dry;
                            col = Color.Lerp(col, straw * (0.72f + clump * 0.35f), dm * 0.6f);
                        }
                        col.a = 1f;
                        px[i] = Color.Lerp(px[i], col, 0.85f);
                        ht[i] = Mathf.Max(ht[i], clump * 0.72f + strand * 0.25f);
                    }
            }
            else if (name == "PineLitter")
            {
                var rnd = new System.Random(seed);
                float R() => (float)rnd.NextDouble();
                void Line(float x0, float y0, float ang, float len, Color col, float a, float h, float width)
                {
                    for (float t = 0; t < len; t += 0.7f)
                    {
                        float cx = x0 + Mathf.Cos(ang) * t, cy = y0 + Mathf.Sin(ang) * t;
                        int ir = Mathf.CeilToInt(width) + 1;
                        for (int dy = -ir; dy <= ir; dy++)
                            for (int dx = -ir; dx <= ir; dx++)
                            {
                                float d = Mathf.Sqrt(dx * dx + dy * dy) / width;
                                if (d >= 1f) continue;
                                int ix = ((Mathf.RoundToInt(cx) + dx) % N + N) % N, iy = ((Mathf.RoundToInt(cy) + dy) % N + N) % N;
                                int i = iy * N + ix;
                                float wgt = (1f - d * d) * a;
                                px[i] = Color.Lerp(px[i], col, wgt);
                                ht[i] = Mathf.Max(ht[i], h * (1f - d * d));
                            }
                    }
                }
                // Needles in layers (each layer a little higher), then a few twigs on top.
                for (int i = 0; i < 1400; i++)
                {
                    float shade = R() < 0.5f ? 1.12f : 0.82f;
                    Line(R() * N, R() * N, R() * Mathf.PI, 4 + R() * 7, new Color(c.r * shade, c.g * shade, c.b * shade), 0.45f, 0.3f + R() * 0.4f, 1.1f);
                }
                Color twig = Color.Lerp(Bark, Color.black, 0.35f);
                for (int i = 0; i < 26; i++)
                    Line(R() * N, R() * N, R() * Mathf.PI, 14 + R() * 26, twig * (0.85f + R() * 0.3f), 0.85f, 0.85f + R() * 0.15f, 1.6f + R());
            }
            else if (name == "Earth")
            {
                // Packed earth: grit and mottling, pebbles (domes ~3-5 cm), a few stones, cracks in patches.
                Color pebble = Color.Lerp(StoneGrey, c, 0.35f) * 0.85f, stone = Color.Lerp(StoneGrey, c, 0.25f) * 0.82f;
                int gp = P(0.09f), gs = P(0.6f), gc = P(0.35f);
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float u = x / (float)N, v = y / (float)N;
                        int i = y * N + x;
                        float grit = Noise(u, v, 0.02f, seed + 3) * 0.5f + Noise(u, v, 0.06f, seed + 4) * 0.5f;
                        float mott = Noise(u, v, 1.2f, seed + 5);
                        Color col = px[i] * (0.86f + mott * 0.26f + (grit - 0.5f) * 0.22f);
                        float h = 0.12f + grit * 0.12f + mott * 0.08f;
                        float cu = u + (Noise(u, v, 0.5f, seed + 16) - 0.5f) * 0.9f / gc, cv = v + (Noise(u, v, 0.5f, seed + 17) - 0.5f) * 0.9f / gc;
                        TileWorley(cu, cv, gc, seed + 6, out float c1, out float c2, out _);
                        float crack = Mathf.Clamp01(1f - (c2 - c1) * (tile / gc) / 0.01f) * Mathf.Clamp01((Noise(u, v, 1.1f, seed + 7) - 0.66f) * 6f) * 0.3f;
                        col *= 1f - crack * 0.45f; h -= crack * 0.1f;
                        TileWorley(u, v, gp, seed + 8, out float p1, out _, out int pid);
                        float pr = 0.03f + CellHash(pid, seed + 9) * 0.025f;
                        float peb = CellHash(pid, seed + 10) < 0.13f ? Mathf.Clamp01(1f - Sq(p1 * (tile / gp) / pr)) : 0f;
                        if (peb > 0f)
                        {
                            col = Color.Lerp(col, pebble * (0.75f + CellHash(pid, seed + 11) * 0.45f), Mathf.Clamp01(peb * 4f));
                            h = Mathf.Max(h, 0.35f + Mathf.Sqrt(peb) * 0.55f);
                        }
                        TileWorley(u, v, gs, seed + 12, out float s1, out _, out int sid);
                        float sr = 0.06f + CellHash(sid, seed + 13) * 0.08f;
                        float st = CellHash(sid, seed + 14) < 0.04f ? Mathf.Clamp01(1f - Sq(s1 * (tile / gs) / (sr * 0.6f))) : 0f;
                        if (st > 0f)
                        {
                            col = Color.Lerp(col, stone * (0.8f + CellHash(sid, seed + 15) * 0.35f), Mathf.Clamp01(st * 5f));
                            h = Mathf.Max(h, 0.55f + Mathf.Sqrt(st) * 0.45f);
                        }
                        col.a = 1f;
                        px[i] = col; ht[i] = h;
                    }
            }
            else if (name == "Slate")
            {
                // Weathered bedrock, not paving: wobbly strata (~0.45 m and ~1.6 m layers, horizontal on cliffs,
                // where the shader maps rock from the side), a faceted ridged surface, big fracture blocks whose
                // joints show only in places, a few fine cracks, broad light/dark blotches, lichen on the highs.
                int g = P(2.6f), g2 = P(0.7f), pb = P(0.45f), pb2 = P(1.6f);
                Color lichenA = Hex(0xA9B07A), lichenB = Hex(0xC0A070), warm = Hex(0x7A7268);
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float u = x / (float)N, v = y / (float)N;
                        int i = y * N + x;
                        float wob = (Noise(u, v, 3f, seed + 3) - 0.5f) * 0.09f + (Noise(u, v, 0.8f, seed + 4) - 0.5f) * 0.02f;
                        float band = TileNoise(0.37f, (v + wob) * pb, pb, seed + 5);
                        float band2 = TileNoise(0.71f, (v + wob * 1.5f) * pb2, pb2, seed + 6);
                        float ridged = 1f - Mathf.Abs(Noise(u, v, 0.35f, seed + 7) * 2f - 1f);
                        float grain = Noise(u, v, 0.03f, seed + 8) * 0.6f + Noise(u, v, 0.1f, seed + 9) * 0.4f;
                        float blotch = Noise(u, v, 5f, seed + 10) * 0.6f + Noise(u, v, 1.8f, seed + 11) * 0.4f;
                        float wu = u + (Noise(u, v, 1.2f, seed + 12) - 0.5f) * 1.1f / g, wv = v + (Noise(u, v, 1.2f, seed + 13) - 0.5f) * 1.1f / g;
                        TileWorley(wu, wv, g, seed + 14, out float f1, out float f2, out int id);
                        float joint = Mathf.Clamp01(1f - (f2 - f1) * (tile / g) / (0.04f + CellHash(id, seed + 23) * 0.04f)) * Mathf.Clamp01((Noise(u, v, 1.5f, seed + 15) - 0.42f) * 5f);
                        TileWorley(u + (Noise(u, v, 0.4f, seed + 16) - 0.5f) * 0.8f / g2, v, g2, seed + 17, out float c1, out float c2, out _);
                        float fine = Mathf.Clamp01(1f - (c2 - c1) * (tile / g2) / 0.028f) * Mathf.Clamp01((Noise(u, v, 0.9f, seed + 18) - 0.66f) * 5f) * 0.45f;   // 0.028 m: about a pixel wide, so cracks stay solid lines, not dotted chains
                        float crack = Mathf.Max(joint, fine);
                        float val = (0.78f + blotch * 0.4f) * (0.92f + band * 0.16f) * (0.95f + CellHash(id, seed + 19) * 0.1f) * (0.86f + grain * 0.28f);
                        Color col = Color.Lerp(px[i], warm, band2 * 0.35f) * val;
                        col *= 1f - crack * 0.5f;
                        float h = 0.4f + band * 0.18f + band2 * 0.1f + ridged * 0.22f + grain * 0.1f;
                        float li = Mathf.Clamp01((Noise(u, v, 0.6f, seed + 20) - 0.68f) * 5f) * Mathf.Clamp01((Noise(u, v, 0.07f, seed + 21) - 0.45f) * 4f) * Mathf.Clamp01(h * 1.6f - 0.6f);
                        col = Color.Lerp(col, CellHash(id, seed + 22) > 0.5f ? lichenA : lichenB, li * 0.5f);
                        col.a = 1f;
                        px[i] = col;
                        ht[i] = Mathf.Clamp01(h * (1f - crack * 0.75f));
                    }
            }

            // Albedo + height (sRGB), and the relief map (linear): normal from height, AO from the hollows.
            string texPath = $"{GroundDir}/{name}.png", relPath = $"{GroundDir}/{name}_Relief.png";
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true);
            for (int i = 0; i < px.Length; i++) px[i].a = Mathf.Clamp01(ht[i]);
            tex.SetPixels(px);
            tex.Apply(true);
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            var blur = BoxBlurWrap(BoxBlurWrap(ht, N, Mathf.Max(1, Mathf.RoundToInt(0.05f / mpp))), N, Mathf.Max(1, Mathf.RoundToInt(0.05f / mpp)));
            var rel = new Color[N * N];
            float kRel = relief / (2f * mpp);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float sx = (ht[y * N + (x + 1) % N] - ht[y * N + (x + N - 1) % N]) * kRel;
                    float sy = (ht[((y + 1) % N) * N + x] - ht[((y + N - 1) % N) * N + x]) * kRel;
                    var nrm = new Vector3(-sx, -sy, 1f).normalized;
                    float ao = Mathf.Clamp(1f + (ht[y * N + x] - blur[y * N + x]) * 3.2f, 0.4f, 1f);
                    rel[y * N + x] = new Color(nrm.x * 0.5f + 0.5f, nrm.y * 0.5f + 0.5f, ao, 1f);
                }
            var rtex = new Texture2D(N, N, TextureFormat.RGBA32, true, true);
            rtex.SetPixels(rel);
            rtex.Apply(true);
            File.WriteAllBytes(relPath, rtex.EncodeToPNG());
            Object.DestroyImmediate(rtex);

            AssetDatabase.ImportAsset(texPath);
            var imp = (TextureImporter)AssetImporter.GetAtPath(texPath);
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.filterMode = FilterMode.Trilinear;
            imp.anisoLevel = 4;
            imp.alphaSource = TextureImporterAlphaSource.FromInput;
            imp.alphaIsTransparency = false;
            imp.SaveAndReimport();
            AssetDatabase.ImportAsset(relPath);
            var rimp = (TextureImporter)AssetImporter.GetAtPath(relPath);
            rimp.sRGBTexture = false;
            rimp.wrapMode = TextureWrapMode.Repeat;
            rimp.filterMode = FilterMode.Trilinear;
            rimp.anisoLevel = 4;
            rimp.alphaSource = TextureImporterAlphaSource.None;
            rimp.SaveAndReimport();

            var layer = Asset($"{Dir}/{name}.terrainlayer", () => new TerrainLayer());
            layer.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            layer.tileSize = new Vector2(tile, tile);
            layer.smoothness = 0f;
            layer.metallic = 0f;
            EditorUtility.SetDirty(layer);
            groundAvg[name] = c;
            groundRelief[name] = AssetDatabase.LoadAssetAtPath<Texture2D>(relPath);
            return layer;
        }

        static readonly Dictionary<string, Texture2D> groundRelief = new Dictionary<string, Texture2D>();
        static float Sq(float v) => v * v;

        static uint Hash3(int a, int b, int s)
        {
            uint h = (uint)(a * 374761393 + b * 668265263 + s * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            return h ^ (h >> 16);
        }

        static float CellHash(int id, int s) => (Hash3(id, id * 7 + 3, s) & 0xFFFF) / 65535f;

        /// <summary>Tileable Worley noise: one jittered point per cell on a g x g grid that wraps. Returns the
        /// nearest and second-nearest distances (in cells) and the nearest cell's id.</summary>
        static void TileWorley(float u, float v, int g, int seed, out float f1, out float f2, out int id)
        {
            float x = u * g, y = v * g;
            int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
            f1 = f2 = 9f; id = 0;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int ix = cx + dx, iy = cy + dy;
                    int wx = ((ix % g) + g) % g, wy = ((iy % g) + g) % g;
                    uint h = Hash3(wx, wy, seed);
                    float jx = (h & 0xFFFF) / 65535f, jy = (h >> 16) / 65535f;
                    float ddx = ix + jx - x, ddy = iy + jy - y;
                    float d = Mathf.Sqrt(ddx * ddx + ddy * ddy);
                    if (d < f1) { f2 = f1; f1 = d; id = wx + wy * g; }
                    else if (d < f2) f2 = d;
                }
        }

        /// <summary>A separable box blur that wraps, for the relief map's AO.</summary>
        static float[] BoxBlurWrap(float[] src, int n, int r)
        {
            var tmp = new float[src.Length];
            var dst = new float[src.Length];
            float inv = 1f / (2 * r + 1);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float s = 0;
                    for (int k = -r; k <= r; k++) s += src[y * n + ((x + k) % n + n) % n];
                    tmp[y * n + x] = s * inv;
                }
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float s = 0;
                    for (int k = -r; k <= r; k++) s += tmp[(((y + k) % n + n) % n) * n + x];
                    dst[y * n + x] = s * inv;
                }
            return dst;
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
                m.SetTexture("_N" + i, groundRelief.TryGetValue(l.name, out Texture2D rel) && rel != null
                    ? rel : AssetDatabase.LoadAssetAtPath<Texture2D>($"{GroundDir}/{l.name}_Relief.png"));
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
            m.SetVector("_TerrainSize", new Vector4(WorldLayout.SizeX, WorldLayout.SizeZ, 0f, 0f));
            ValleyProfile().Apply(m);
            // Badlands rock bands on the Plains (12-17, WorldBuilder.Depth.cs).
            m.SetVector("_Strata", new Vector4(WorldLayout.ForestEnd - 40f, WorldLayout.ForestEnd + 80f, 5.5f, 0.85f));
            m.SetColor("_StrataA", Hex(0xA8603A)); m.SetColor("_StrataB", Hex(0xB97A4C)); m.SetColor("_StrataC", Hex(0xCBA676));
            m.SetColor("_StrataD", Hex(0x8F543A)); m.SetColor("_StrataE", Hex(0xBE8E66));
            EditorUtility.SetDirty(m);
            terrain.materialTemplate = m;
            terrain.drawInstanced = false;
            terrain.basemapDistance = 20000f;   // the shader fades to flat colour itself
            return m;
        }

        /// <summary>The valley's ground profile (edge fray, blend, relief, rim, sheen): an asset, so it can be
        /// tuned in the inspector, and the pattern a later biome (ice) copies with its own values.</summary>
        static GroundProfile ValleyProfile()
        {
            string path = $"{GroundDir}/Profile_Valley.asset";
            var p = AssetDatabase.LoadAssetAtPath<GroundProfile>(path);
            if (p == null)
            {
                p = ScriptableObject.CreateInstance<GroundProfile>();
                AssetDatabase.CreateAsset(p, path);
            }
            // Written every build, like the rest of the world (tweak here; the inspector is for trying values).
            p.fray = 0.65f; p.heightBlend = 1.4f; p.heightDepth = 0.07f;
            p.rimDark = 0.3f; p.rimWidth = 1.6f;
            p.textureStrength = 0.95f; p.normalStrength = 1.4f;
            p.cavityTint = Color.white;
            p.sheenA = Vector4.zero;
            p.sheenB = new Vector4(0.04f, 0f, 0f, 0f);   // slate: a faint wet glint, nothing else shines
            p.sheenPower = 40f; p.sparkle = 0f;
            p.farStart = 45f; p.farEnd = 140f;
            EditorUtility.SetDirty(p);
            return p;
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

        enum Cover { Short, Lush, Tall, FlowerYellow, FlowerWhite, FlowerPurple, Reeds, Moss, Pebbles, Stone, Twigs, Turf }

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
                // Small things that sit on the ground at edges: pebble scatters, single stones, twigs.
                Proto("Pebbles", PebbleMesh(7, 0.28f, 0.022f, 0.05f, 61), PropMat("Pebbles"), 0.7f, 1.4f),
                Proto("Stone", PebbleMesh(1, 0f, 0.1f, 0.16f, 67), PropMat("Stone"), 0.7f, 1.8f),
                Proto("Twigs", TwigMesh(71), PropMat("Twigs"), 0.8f, 1.3f),
                // Short green turf for the Plains openings: ankle-high, keeps its own green (little gold drift).
                Proto("Turf", ClumpMesh(12, 0.26f, 0.05f, 0.22f, 73, Color.white), TurfMat(), 0.8f, 1.3f),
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
                    float shore = WorldLayout.ShoreDistance(x, z) + ShoreWobble(x, z);   // reeds follow the wandering bank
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
                    if (h < WorldLayout.WaterLevel + 0.5f) continue;   // the muddy strip at the water stays bare (12-20)
                    float slope = td.GetSteepness(nx, nz);
                    float meadow = Wilds.Meadow(x, z), steepOk = 10f * meadow;   // the meadow's knolls are grass to the top
                    if (slope > 34f + steepOk) continue;
                    if (GroundExcluded(x, z)) continue;

                    // Small props where things collect: pebbles along earth edges and down paths, stones at the
                    // foot of rock, twigs on the needle floor under the canopy. Sparse, so it never gets busy.
                    float canopyHere = Wilds.Canopy(x, z);
                    float earthEdge = 4f * wEarth * (1f - wEarth), rockEdge = 4f * wRock * (1f - wRock);
                    float pebbles = (wEarth * 0.015f + earthEdge * 0.2f + rockEdge * 0.18f) * (slope < 26f ? 1f : 0.3f);
                    float stones = rockEdge * 0.06f + wEarth * 0.006f;
                    float twigs = (wLitter * 0.07f + wMoss * canopyHere * 0.03f) * (1f - wEarth);
                    int pa = Round(pebbles * cellArea), sa = Round(stones * cellArea), ta = Round(twigs * cellArea);
                    maps[(int)Cover.Pebbles][zi, xi] = pa;
                    maps[(int)Cover.Stone][zi, xi] = sa;
                    maps[(int)Cover.Twigs][zi, xi] = ta;
                    planted += pa + sa + ta;

                    // Bare ground (earth, paths, trails, mud) and rock keep grass off, with a frayed edge.
                    float bareRaw = wEarth + wRock * 1.5f;
                    float bare = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.22f, 0.55f, bareRaw));
                    // The grass line: right where grass gives way to bare ground it grows a little denser and
                    // taller (nothing grazes or treads it), so edges read as an edge, not a colour change.
                    float fringe = Mathf.Clamp01(1f - Mathf.Abs(bareRaw - 0.3f) / 0.17f);
                    float allow = (1f - bare) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(24f + steepOk, 34f + steepOk, slope)));
                    if (allow <= 0.01f) continue;
                    float canopy = canopyHere;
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
                    // Out on the Plains the tall gold grass is the rule, broken by openings of short green turf
                    // (where flowers gather), so the Plains read open and varied instead of one even sheet.
                    float plains = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.85f, 1f, Wilds.Openness(x, z)));
                    float driftPlains = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.36f, 0.56f, Mathf.PerlinNoise(x * 0.02f + 50f, z * 0.02f + 20f)));
                    float opening = PlainsOpening(x, z);
                    float margin = PlainsOpening(x + 6f, z) + PlainsOpening(x - 6f, z) + PlainsOpening(x, z + 6f) + PlainsOpening(x, z - 6f);
                    drift = Mathf.Lerp(drift, driftPlains, plains) * (1f - opening) * (1f - Mathf.Clamp01(margin * 0.25f) * 0.6f);
                    float tall = hillView ? 0f : drift * grassy * allow * sun * 2.2f;
                    shortG *= (1f - drift * 0.6f) * (1f - opening);
                    float turf = opening * allow * sun * 7.5f;
                    // The grass line: lush on the forest floor, tall gold where the ground is grassy.
                    shortG *= 1f + fringe * 0.7f;
                    lush *= 1f + fringe * 0.7f;
                    tall += hillView ? 0f : fringe * grassy * allow * sun * 1.2f * (1f - opening);
                    // Flowers in drifts, one colour per drift, mostly in glades and on the Plains.
                    float fl = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.68f, 0.82f, Mathf.PerlinNoise(x * 0.022f + 9f, z * 0.022f + 31f)));
                    float flowers = fl * allow * sun * (glade * 0.9f + grassy * 0.35f) * (1f + opening * 2f);
                    float pick = Mathf.PerlinNoise(x * 0.006f + 70f, z * 0.006f + 5f);
                    Cover flower = pick < 0.42f ? Cover.FlowerYellow : pick < 0.62f ? Cover.FlowerWhite : Cover.FlowerPurple;
                    // Moss tufts on the shaded forest floor, in cushions.
                    float cushion = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.7f, Mathf.PerlinNoise(x * 0.09f + 13f, z * 0.09f + 3f)));
                    float moss = (wMoss + wLitter * 0.3f) * (1f - sun * 0.7f) * (1f - glade) * cushion * allow * 2.2f;

                    // The Waking Meadow (12-22): thick green grass with short turf between, seeding heads in drifts on
                    // the knolls, and more flowers than anywhere else in the valley.
                    if (meadow > 0f)
                    {
                        float seed = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.52f, 0.7f, Mathf.PerlinNoise(x * 0.03f + 17f, z * 0.03f + 83f)));
                        float k = meadow * allow;
                        lush += k * 1.4f * (1f - seed * 0.5f);   // on top of the moss's own 1.7: more than this was 18% off the frame rate from above
                        turf += k * 1.1f * (1f - seed);
                        tall += k * seed * 1.3f;
                        shortG *= 1f - meadow * 0.6f;
                        flowers += k * (fl * 0.9f + 0.05f);
                    }

                    // The Reborn's lawns: cut short, and nothing at all under glass.
                    float wild = EstateLayout.WildGrass(x, z);
                    if (wild < 1f)
                    {
                        if (wild > 0f) turf += (wMoss + grassy) * allow * 1.6f;
                        shortG *= wild; lush *= wild; tall *= wild; flowers *= wild; moss *= wild;
                    }

                    int a = Round(shortG * cellArea), b = Round(lush * cellArea), c = Round(tall * cellArea);
                    int d = Round(flowers * 0.9f * cellArea), e = Round(moss * cellArea);
                    maps[(int)Cover.Short][zi, xi] = a;
                    maps[(int)Cover.Lush][zi, xi] = b;
                    maps[(int)Cover.Tall][zi, xi] = c;
                    maps[(int)flower][zi, xi] = d;
                    maps[(int)Cover.Moss][zi, xi] = e;
                    int tf = Round(turf * cellArea);
                    maps[(int)Cover.Turf][zi, xi] = tf;
                    planted += tf;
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

        /// <summary>Openings of short green turf out on the Plains (0..1), 40 to 90 m across, about 40% of the Plains: the grass
        /// there is short and lush, the ground under it greener (sage), and flowers gather.</summary>
        static float PlainsOpening(float x, float z)
        {
            float plains = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.85f, 1f, Wilds.Openness(x, z)));
            if (plains <= 0f) return 0f;
            float n = Mathf.PerlinNoise(x * 0.015f + 140f, z * 0.015f + 60f) * 0.82f + Mathf.PerlinNoise(x * 0.07f + 7f, z * 0.07f + 3f) * 0.18f;
            return plains * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.43f, 0.51f, n));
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

        /// <summary>Low-poly pebbles (or one stone when count is 1): squashed domes of 7 sides, a jittered
        /// rim and a flattish top, half sunk, in grey-browns. Vertex alpha shades the base darker (the Grass
        /// shader's root AO); props use a material with no wind, so nothing sways.</summary>
        static Mesh PebbleMesh(int count, float spread, float rMin, float rMax, int seed)
        {
            var rnd = new System.Random(seed);
            float R() => (float)rnd.NextDouble();
            var b = new MeshB();
            const int sides = 7;
            for (int p = 0; p < count; p++)
            {
                float ang0 = R() * Mathf.PI * 2f, rr = spread * Mathf.Sqrt(R());
                var c = new Vector3(Mathf.Cos(ang0) * rr, 0f, Mathf.Sin(ang0) * rr);
                float rad = Mathf.Lerp(rMin, rMax, R()), squash = 0.45f + R() * 0.25f, stretch = 1f + R() * 0.5f;
                float rot = R() * Mathf.PI;
                float shade = 0.72f + R() * 0.4f;
                // Mesh colours skip the sRGB->linear conversion materials get, so convert here (else cream).
                Color col = (Color.Lerp(StoneGrey, Hex(0x6A5E50), 0.3f + R() * 0.5f) * shade * 0.75f).linear;
                Vector3 Ring(float a, float scale, float y)
                {
                    float lx = Mathf.Cos(a) * scale * stretch, lz = Mathf.Sin(a) * scale;
                    return c + new Vector3(lx * Mathf.Cos(rot) - lz * Mathf.Sin(rot), y, lx * Mathf.Sin(rot) + lz * Mathf.Cos(rot));
                }
                var baseRing = new int[sides];
                var midRing = new int[sides];
                var jit = new float[sides];
                for (int k = 0; k < sides; k++) jit[k] = 0.85f + R() * 0.3f;
                for (int k = 0; k < sides; k++)
                {
                    float a = k * Mathf.PI * 2f / sides;
                    Vector3 bp = Ring(a, rad * jit[k], -rad * 0.15f);
                    Vector3 mp = Ring(a + 0.2f, rad * jit[k] * 0.78f, rad * squash * 0.6f);
                    Vector3 outN = (bp - c); outN.y = 0f;
                    baseRing[k] = b.Add(bp, (outN.normalized + Vector3.up * 0.3f).normalized, new Color(col.r * 0.8f, col.g * 0.8f, col.b * 0.8f, 0.35f));
                    midRing[k] = b.Add(mp, (outN.normalized + Vector3.up).normalized, new Color(col.r, col.g, col.b, 0.85f));
                }
                int top = b.Add(c + Vector3.up * rad * squash, Vector3.up, new Color(col.r * 1.05f, col.g * 1.05f, col.b * 1.05f, 1f));
                for (int k = 0; k < sides; k++)
                {
                    int k2 = (k + 1) % sides;
                    b.Tri(baseRing[k], midRing[k], midRing[k2]);
                    b.Tri(baseRing[k], midRing[k2], baseRing[k2]);
                    b.Tri(midRing[k], top, midRing[k2]);
                }
            }
            return b.Build(count == 1 ? "Stone" : "Pebbles");
        }

        /// <summary>Three or four fallen twigs lying flat: thin strips with a top and a lit side, one with a fork.</summary>
        static Mesh TwigMesh(int seed)
        {
            var rnd = new System.Random(seed);
            float R() => (float)rnd.NextDouble();
            var b = new MeshB();
            void Stick(Vector3 a, Vector3 d, float len, float w, Color col)
            {
                Vector3 e = a + d * len;
                Vector3 side = Vector3.Cross(Vector3.up, d).normalized * w * 0.5f;
                float hgt = w * 0.8f;
                var cTop = new Color(col.r, col.g, col.b, 1f);
                var cLow = new Color(col.r * 0.7f, col.g * 0.7f, col.b * 0.7f, 0.5f);
                int t0 = b.Add(a - side + Vector3.up * hgt, Vector3.up, cTop), t1 = b.Add(a + side + Vector3.up * hgt, Vector3.up, cTop);
                int t2 = b.Add(e + side + Vector3.up * hgt, Vector3.up, cTop), t3 = b.Add(e - side + Vector3.up * hgt, Vector3.up, cTop);
                b.Tri(t0, t3, t2); b.Tri(t0, t2, t1);
                foreach (float sgn in new[] { -1f, 1f })
                {
                    Vector3 n = (side * sgn).normalized;
                    int s0 = b.Add(a + side * sgn, n, cLow), s1 = b.Add(e + side * sgn, n, cLow);
                    int s2 = b.Add(e + side * sgn + Vector3.up * hgt, n, cTop), s3 = b.Add(a + side * sgn + Vector3.up * hgt, n, cTop);
                    b.Tri(s0, s1, s2); b.Tri(s0, s2, s3);
                }
            }
            Color bark = Color.Lerp(Bark, Color.black, 0.25f).linear;   // linear: mesh colours are not converted
            int sticks = 3 + (R() < 0.5f ? 1 : 0);
            for (int i = 0; i < sticks; i++)
            {
                float ang = R() * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                var a = new Vector3(R() - 0.5f, 0f, R() - 0.5f) * 0.4f;
                float len = 0.25f + R() * 0.35f, w = 0.014f + R() * 0.012f;
                Color col = bark * (0.8f + R() * 0.4f);
                Stick(a, d, len, w, col);
                if (i == 0)
                {
                    var fork = Quaternion.Euler(0f, 35f, 0f) * d;
                    Stick(a + d * len * 0.55f, fork, len * 0.4f, w * 0.7f, col);
                }
            }
            return b.Build("Twigs");
        }

        /// <summary>The Plains openings' turf: green root to fresh tip, only a touch of the gold drift.</summary>
        static Material TurfMat()
        {
            Material m = GrassMat("Turf", 0x435A2A, 0x8FA458, 0xA9A55A, 0.15f, 0.2f);
            m.SetFloat("_UseMacro", 0.25f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Props use the Grass shader with white colours (the mesh carries them), no wind, no glow.</summary>
        static Material PropMat(string name)
        {
            Material m = GroundMat(name);
            m.SetColor("_BaseColor", Color.white);
            m.SetColor("_TipColor", Color.white);
            m.SetFloat("_DryAmount", 0f);
            m.SetFloat("_UseMacro", 0.1f);
            m.SetFloat("_WindStrength", 0f);
            m.SetFloat("_Translucency", 0f);
            m.SetFloat("_GustBright", 0f);
            m.SetFloat("_FadeDistance", 40f);
            EditorUtility.SetDirty(m);
            return m;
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
