using System.Collections.Generic;
using System.IO;
using FishNet.Object;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using WaterRoad.World;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// Builds the MVP valley from code, reproducibly from a seed: Unity Terrain (2000 x 800 m)
    /// with the river carved down the middle, the Starting Forest in the west, the Plains in the
    /// east, mountains on every side, palette-coloured ground painted by slope and height,
    /// scattered trees, shrubs and rocks, five monoliths on the north bank, the forest village,
    /// and a baked NavMesh. Set pieces carry an exclusion radius the scatter respects.
    /// Water Road > Build World.
    /// </summary>
    public static partial class WorldBuilder
    {
        public const string Root = "Assets/WaterRoad";
        public const string ScenePath = Root + "/Scenes/World.unity";
        const string Dir = Root + "/World";
        const int Seed = 1977;
        const int HeightRes = 1025;
        const int AlphaRes = GroundAlphaRes;   // 2048: about 1 m by 0.4 m per paint pixel

        // Palette (design doc)
        public static readonly Color Moss = Hex(0x4F6B3A), DeepPine = Hex(0x2E4630), Bark = Hex(0x6B4A32), RiverTeal = Hex(0x3E7C7A),
            SunlitGold = Hex(0xE2B65A), DryGrass = Hex(0xC9B46A), Sage = Hex(0x8FA07A), Ochre = Hex(0xA9773F), StoneGrey = Hex(0x8C8A82),
            Slate = Hex(0x5D6673), FogWhite = Hex(0xDDE3DC), SkyBlue = Hex(0x9CC3D9), Basalt = Hex(0x2B2D33), SignalCyan = Hex(0x5FE3E0),
            DangerRed = Hex(0xB5432F);

        static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        /// <summary>Places the scatter must keep clear of: (centre, radius).</summary>
        static readonly List<(Vector2 c, float r)> exclusions = new List<(Vector2, float)>();

        public static Vector3 VillageCenter => new Vector3(WorldLayout.VillageX, 0, WorldLayout.RiverZ(WorldLayout.VillageX) + 62f);
        public static Vector3 MonolithSpot(int i) => WorldLayout.OnBank(WorldLayout.MonolithX[i], 30f);
        public static Vector3 StartSpot => WorldLayout.OnBank(WorldLayout.WakeX, 19f);

        [MenuItem("Water Road/Build World")]
        public static void Build()
        {
            Directory.CreateDirectory(Dir);
            Directory.CreateDirectory(Dir + "/Textures");
            Directory.CreateDirectory(Dir + "/Meshes");
            Directory.CreateDirectory(Root + "/Scenes");
            exclusions.Clear();
            EnsureArtPalette();

            GameDataBuilder.Build();
            NetworkObject playerPrefab = TestPlaneBuilder.BuildPlayer(
                TestPlaneBuilder.Mat("Player", Color.white), TestPlaneBuilder.Mat("Nose", DeepPine));
            TestPlaneBuilder.RegisterPrefab(playerPrefab);
            BuildNetworkPrefabs();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Light sun = Lighting();

            // Set pieces first: they claim their ground before the scatter runs.
            exclusions.Add((new Vector2(VillageCenter.x, VillageCenter.z), 46f));
            exclusions.Add((new Vector2(StartSpot.x, StartSpot.z), 22f));
            for (int i = 0; i < WorldLayout.MonolithX.Length; i++)
                exclusions.Add((new Vector2(MonolithSpot(i).x, MonolithSpot(i).z), 14f));
            AddSetPieceExclusions();
            WildsExclusions();
            RuinsExclusions();
            PrepareRelief();   // after every exclusion that shapes the land (12-17)
            benchReady = false;

            Terrain terrain = BuildTerrain();
            BuildWater();
            BuildWalls();
            var monoliths = BuildMonoliths(terrain);
            BuildVillage(terrain);
            BuildArtPieces(terrain);
            BuildRapids(terrain);
            BuildSetPieces(terrain);
            WoodKit kit = MakeWoodKit();
            BuildRuins(terrain, kit);
            BuildWilds(terrain, kit);
            BuildGregsTemple(terrain, kit);   // after Greg's town (BuildSetPieces) and the woods' kit
            Scatter(terrain);
            ScatterWoods(terrain, kit);
            DressMeadow(terrain, kit);
            DressRiverBed(terrain, kit);
            OpenRaidView(terrain, kit);
            BuildGround(terrain, sun);
            Transform[] spawns = BuildSpawns(terrain);

            var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            cam.tag = "MainCamera";
            Camera c = cam.GetComponent<Camera>();
            c.farClipPlane = 1400f;   // BuildBackdrop opens it out to the far valley
            c.clearFlags = CameraClearFlags.Skybox;
            Vector3 sp = spawns[0].position;
            cam.transform.SetPositionAndRotation(sp + new Vector3(-12, 8, -10), Quaternion.LookRotation(new Vector3(12, -5, 10)));
            BuildLook(c);
            BuildBackdrop(c);

            GameObject nm = TestPlaneBuilder.CreateNetworkManager(playerPrefab, spawns);
            var atmo = nm.AddComponent<Atmosphere>();
            var atmoSo = new SerializedObject(atmo);
            atmoSo.FindProperty("sun").objectReferenceValue = sun;
            atmoSo.ApplyModifiedPropertiesWithoutUndo();
            ConfigureServer(nm);
            HudAssets.Panel();
            var hud = nm.GetComponent<Hud>();
            if (hud != null)
            {
                var so = new SerializedObject(hud);
                so.FindProperty("mapTexture").objectReferenceValue = HudAssets.RenderMap();
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // After the town (BuildSetPieces/Wilds) so the front door can find "Reborn House Door".
            BuildDungeon(terrain);

            BakeNavMesh();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log($"[WaterRoad] world built: {ScenePath}, {monoliths.Count} monoliths");
        }

        /// <summary>From the brush where Wendz hides you, the Waking Stone and the raid round it are in plain sight
        /// (Cutscene/RaidScene.cs): the trees and tall plants in between go. After the scatter, so nothing else moves.</summary>
        static void OpenRaidView(Terrain terrain, WoodKit kit)
        {
            Vector2 stone = new Vector2(MonolithSpot(0).x, MonolithSpot(0).z);
            int gone = 0;
            foreach (LODGroup g in UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None))
            {
                if (g == null || !g.name.StartsWith("Nature_")) continue;
                Vector2 p = new Vector2(g.transform.position.x, g.transform.position.z) - stone;
                if (p.magnitude < 9f || p.magnitude > 60f) continue;
                Bounds b = default; bool any = false;
                foreach (Renderer r in g.GetComponentsInChildren<Renderer>()) { if (any) b.Encapsulate(r.bounds); else { b = r.bounds; any = true; } }
                if (b.size.y < 1.2f || !Cutscenes.RaidScene.InTheWay(Cutscenes.RaidScene.FromTheBrush, p, b.extents.x)) continue;
                UnityEngine.Object.DestroyImmediate(g.gameObject);
                gone++;
            }
            // The brush itself, round the spot: open toward the stone and toward the trail.
            GameObject bush = kit.bush?.Find(b => b.name == "Nature_Bush");
            var brush = new GameObject("Raid Brush").transform;
            if (bush != null)
                foreach (var (dx, dy, k) in new[] { (-2.5f, 2.6f, .95f), (-1.9f, -1.9f, .8f), (.6f, 3.2f, 1.3f), (2.5f, 2.6f, 1.25f), (-.6f, -3.6f, .9f), (-1.2f, 3.9f, 1.2f),
                    // more of it since the wood round it became the meadow (12-22): a copse to be hidden in, not a lawn
                    (-4.4f, 3.9f, 1.05f), (-6.6f, 5f, 1.2f), (-9f, 6.2f, 1f), (-3.7f, -3.5f, .75f), (-6.2f, -4.4f, .7f), (1.9f, -3.4f, .95f), (4.4f, 3.6f, 1.3f), (6.4f, 1.9f, 1.1f), (3f, 5.6f, 1.2f), (-3.4f, 6.4f, 1.15f) })
                {
                    Vector2 q = stone + Cutscenes.RaidScene.Hide + new Vector2(dx, dy);
                    var at = new Vector3(q.x, 0f, q.y);
                    at.y = terrain.SampleHeight(at) - 0.08f;
                    Place(bush, brush, at, dx * 90f + dy * 50f, k);
                }
            // Its trees: north and east of the spot, so the wood stands behind and beside you and the view west stays open.
            int trees = 0;
            foreach (var (dx, dy, pine, k) in new[]
                { (-3.2f, 8.6f, false, 1f), (2.2f, 9.4f, true, .95f), (7.6f, 6.6f, false, 1.05f), (-8.8f, 11.4f, true, .9f), (-3.4f, 14f, false, 1.1f), (4.6f, 14.2f, true, 1.05f), (12.6f, 3.4f, true, .9f), (11.4f, 10.4f, false, 1f) })
            {
                List<GameObject> kind = pine ? kit.conifer : kit.broad;
                Vector2 p = Cutscenes.RaidScene.Hide + new Vector2(dx, dy), q = stone + p;
                if (Wilds.TrailDistance(q.x, q.y) < 3f) continue;
                var at = new Vector3(q.x, 0f, q.y);
                at.y = terrain.SampleHeight(at) - 0.15f;
                GameObject tree = Place(kind[(trees * 2 + 1) % kind.Count], brush, at, dx * 70f + dy * 30f, k);
                Leafy(tree);
                trees++;
            }
            Debug.Log($"[WaterRoad] raid view: {gone} trees and plants cleared between the brush and the Waking Stone, {trees} trees round the brush");
        }

        // ---- Lighting ----

        static Light Lighting()
        {
            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.35f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sun.color = new Color32(0xFF, 0xDC, 0xB0, 255);   // about 5200 K
            sunGo.transform.rotation = Quaternion.Euler(34, -35, 0);

            var skyShader = Shader.Find("WaterRoad/GradientSky");
            var sky = AssetDatabase.LoadAssetAtPath<Material>(Dir + "/Sky.mat");
            if (sky == null || sky.shader != skyShader)
            {
                if (sky != null) AssetDatabase.DeleteAsset(Dir + "/Sky.mat");
                sky = new Material(skyShader);
                AssetDatabase.CreateAsset(sky, Dir + "/Sky.mat");
            }
            sky.SetVector("_SunDir", -sunGo.transform.forward);
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
            RenderSettings.sun = sun;
            // Gradient ambient: warm from the sky, cool from the ground.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.66f, 0.6f, 0.5f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.47f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.25f, 0.31f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0105f;   // about 150 m of view: the Sea has no far shore
            RenderSettings.fogColor = new Color32(0xBF, 0xCD, 0xCE, 255);
            return sun;
        }

        // ---- Terrain ----

        /// <summary>Height in metres at a world point (before the terrain exists).</summary>
        public static float Height(float x, float z)
        {
            float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WorldLayout.ForestEnd - 100f, WorldLayout.ForestEnd + 100f, x));
            float n = Mathf.PerlinNoise(x * 0.004f + 11.3f, z * 0.004f + 7.1f) * 7f + Mathf.PerlinNoise(x * 0.017f + 3.7f, z * 0.017f + 1.9f) * 2.2f;
            n *= Mathf.Lerp(1f, 0.55f, t);
            float baseH = WorldLayout.GroundBase + n - 2.5f;

            float d = WorldLayout.ShoreDistance(x, z);
            // The bank wanders in and out (Bruce 12-20, "the edge looks weird"): little coves and points, so
            // the waterline is no longer a ruled curve parallel to the river's middle.
            float bank = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(11f, 34f, d + ShoreWobble(x, z)));
            // The Sea is deep: dark water you cannot wade.
            float sea = z < WorldLayout.RiverZ(x) ? WorldLayout.Sea(x) : 0f;
            float bed = WorldLayout.ShelfBed - 7f * sea * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(10f, 60f, WorldLayout.RiverZ(x) - z));
            float h = Mathf.Lerp(bed, Mathf.Max(baseH, WorldLayout.WaterLevel + 1.2f), bank);
            // The channel (12-14): over your head in the middle, so the river is swum, not waded.
            h -= WorldLayout.ChannelCut(x, z);
            h = ApplyRelief(h, x, z);   // swells in the woods, badlands on the Plains (12-17)
            h = WildsHeight(h, x, z);   // Watch Hill, the pools, the ford, the trails

            // Flat ground for the set pieces.
            h = Flatten(h, x, z, VillageCenter, 40f, 58f, 13.2f);
            h = Flatten(h, x, z, StartSpot, 10f, 22f, -1f);
            for (int i = 0; i < WorldLayout.MonolithX.Length; i++) h = Flatten(h, x, z, MonolithSpot(i), 7f, 16f, -1f);
            h = FlattenSetPieces(h, x, z);
            h = RuinsFlatten(h, x, z);

            // Mountains on every side but the west.
            float e = WorldLayout.MountainDistance(x, z);   // none in the west: that is open sea (Bruce 12-24)
            if (e < WorldLayout.MountainBand)
            {
                float m = 1f - e / WorldLayout.MountainBand;
                // No far shore: the mountains sink under the Sea, so it runs out into the haze.
                if (z < WorldLayout.RiverZ(x)) m *= 1f - WorldLayout.Sea(x);
                float ridge = Mathf.PerlinNoise(x * 0.012f + 40f, z * 0.012f + 40f);
                h += Mathf.Pow(m, 1.6f) * (95f + ridge * 45f) + m * Mathf.PerlinNoise(x * 0.05f, z * 0.05f) * 6f;
                // Spurs and gullies on the slopes beyond the walls (12-20, "the mountains look weird": a smooth grey
                // curtain). Nothing changes inside the walls (95 m in), so no path, spawn or set piece moves.
                h += EdgeGullies(x, z) * Mathf.Pow(m, 1.2f) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(100f, 55f, e));
            }
            // The river bed is not a gutter (Bruce 12-23): humps and holes in the channel, a little unevenness on the shelf.
            if (h < WorldLayout.WaterLevel - 0.6f)
            {
                float mid = Mathf.Abs(z - WorldLayout.RiverZ(x)), deep = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(9f, 15f, mid));
                float hump = (Mathf.PerlinNoise(x * 0.13f + 31f, z * 0.13f + 12f) - 0.5f) * 1.3f + (Mathf.PerlinNoise(x * 0.42f + 5f, z * 0.42f + 77f) - 0.5f) * 0.5f;
                h += hump * Mathf.Lerp(0.22f, 1f, deep);
                h = Mathf.Min(h, WorldLayout.WaterLevel - 0.6f);
            }
            // The west coast: beach, shallows, and the bed falling away.
            if (x < 125f) h = Mathf.Lerp(Mathf.Min(h, 2.5f), h, WorldLayout.WestLand(x, z));
            return Mathf.Clamp(h, 0f, WorldLayout.MaxHeight - 1f);
        }

        /// <summary>Ridged, warped noise for the edge mountains: buttresses and ravines, -18..+18 m.</summary>
        static float EdgeGullies(float x, float z)
        {
            float wx = x + (Mathf.PerlinNoise(x * 0.006f + 2.2f, z * 0.006f + 6.6f) - 0.5f) * 60f;
            float wz = z + (Mathf.PerlinNoise(x * 0.006f + 9.1f, z * 0.006f + 4.4f) - 0.5f) * 60f;
            float a = 1f - Mathf.Abs(Mathf.PerlinNoise(wx * 0.016f + 21.5f, wz * 0.016f + 3.7f) * 2f - 1f);
            float b = 1f - Mathf.Abs(Mathf.PerlinNoise(wx * 0.038f + 8.3f, wz * 0.038f + 17.9f) * 2f - 1f);
            return (a * a - 0.45f) * 28f + (b * b - 0.45f) * 10f * a;
        }

        /// <summary>Metres the bank is pushed out (+) or cut back (-) from its even line: a slow meander of
        /// coves and points with a finer ripple, quiet at the bridges, the ford and every set piece.</summary>
        public static float ShoreWobble(float x, float z)
        {
            if (!reliefReady) return 0f;
            float k = Keep(x, z);
            if (k <= 0f) return 0f;
            float w = (Mathf.PerlinNoise(x * 0.028f + 61.7f, z * 0.028f + 13.2f) - 0.5f) * 6.5f
                    + (Mathf.PerlinNoise(x * 0.11f + 5.3f, z * 0.11f + 88.1f) - 0.5f) * 2.2f;
            return w * k;
        }

        /// <summary>Pull the height towards a flat pad: target height, or the local height at the centre when target is negative.</summary>
        static float Flatten(float h, float x, float z, Vector3 c, float inner, float outer, float target)
        {
            float d = Vector2.Distance(new Vector2(x, z), new Vector2(c.x, c.z));
            if (d >= outer) return h;
            if (target < 0) target = Mathf.Max(WorldLayout.WaterLevel + 1.5f, RawGround(c.x, c.z));
            float w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(inner, outer, d));
            return Mathf.Lerp(h, target, w);
        }

        static float RawGround(float x, float z)
        {
            float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WorldLayout.ForestEnd - 100f, WorldLayout.ForestEnd + 100f, x));
            float n = Mathf.PerlinNoise(x * 0.004f + 11.3f, z * 0.004f + 7.1f) * 7f + Mathf.PerlinNoise(x * 0.017f + 3.7f, z * 0.017f + 1.9f) * 2.2f;
            return WorldLayout.GroundBase + n * Mathf.Lerp(1f, 0.55f, t) - 2.5f;
        }

        static Terrain BuildTerrain()
        {
            var td = Asset(Dir + "/Valley.asset", () => new TerrainData());
            td.heightmapResolution = HeightRes;
            td.size = new Vector3(WorldLayout.SizeX, WorldLayout.MaxHeight, WorldLayout.SizeZ);
            var heights = new float[HeightRes, HeightRes];
            for (int zi = 0; zi < HeightRes; zi++)
            {
                float z = zi / (float)(HeightRes - 1) * WorldLayout.SizeZ;
                for (int xi = 0; xi < HeightRes; xi++)
                {
                    float x = xi / (float)(HeightRes - 1) * WorldLayout.SizeX;
                    heights[zi, xi] = Height(x, z) / WorldLayout.MaxHeight;
                }
            }
            td.SetHeights(0, 0, heights);

            // Ground layers, all palette colours: moss, pine litter, dry grass, ochre earth, slate.
            var layers = new[]
            {
                GroundLayer("Moss", Moss, 0.10f), GroundLayer("PineLitter", Color.Lerp(DeepPine, Bark, 0.35f), 0.12f),
                GroundLayer("DryGrass", DryGrass, 0.09f), GroundLayer("Earth", Color.Lerp(Ochre, StoneGrey, 0.3f), 0.12f), GroundLayer("Slate", Slate, 0.10f),
                GroundLayer("Sage", Sage, 0.10f),
            };
            td.terrainLayers = layers;
            td.alphamapResolution = AlphaRes;
            var alpha = new float[AlphaRes, AlphaRes, layers.Length];
            var w = new float[layers.Length];
            for (int zi = 0; zi < AlphaRes; zi++)
            {
                float nz = zi / (float)(AlphaRes - 1);
                float z = nz * WorldLayout.SizeZ;
                for (int xi = 0; xi < AlphaRes; xi++)
                {
                    float nx = xi / (float)(AlphaRes - 1);
                    float x = nx * WorldLayout.SizeX;
                    float h = td.GetInterpolatedHeight(nx, nz);
                    float slope = td.GetSteepness(nx, nz);
                    // Forest floor to plains grass across the transition band, in patches rather than a soft
                    // gradient: the openness is pushed about by blotchy noise, hardest mid-band.
                    float open = Wilds.Openness(x, z), band = 4f * open * (1f - open);
                    float blot = Mathf.PerlinNoise(x * 0.045f + 21f, z * 0.045f + 4f) * 0.65f + Mathf.PerlinNoise(x * 0.11f + 3f, z * 0.11f + 61f) * 0.35f;
                    float t = Mathf.Clamp01(open + (blot - 0.5f) * 1.3f * band);
                    t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.8f, t));
                    float foot = Wilds.MountainFoot(x, z);
                    float d = WorldLayout.ShoreDistance(x, z);
                    float patch = Mathf.PerlinNoise(x * 0.03f + 5f, z * 0.03f + 9f);

                    for (int i = 0; i < w.Length; i++) w[i] = 0;
                    // The woods' floor dries out toward the edges: less moss, more needle litter.
                    float litter = Mathf.Clamp01(patch * 0.8f + band * 0.35f + foot * 0.3f);
                    w[0] = (1f - t) * (1f - litter);
                    w[1] = (1f - t) * litter;
                    // Dry grass and sage take over, sage in its own patches, with bare ochre earth showing mid-band.
                    float sagePatch = Mathf.PerlinNoise(x * 0.06f + 90f, z * 0.06f + 12f);
                    w[2] = t * (0.6f + patch * 0.4f);
                    w[5] = t * (1f - patch) * 0.55f + band * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.7f, sagePatch)) * 0.9f;
                    // The Waking Meadow: green grass over sage and a little dry, no needle litter.
                    float meadow = Wilds.Meadow(x, z);
                    if (meadow > 0f)
                    {
                        w[0] = Mathf.Lerp(w[0], 0.78f - 0.3f * patch, meadow);
                        w[1] *= 1f - meadow;
                        w[2] = Mathf.Lerp(w[2], 0.18f * patch, meadow);
                        w[5] = Mathf.Lerp(w[5], 0.15f + 0.45f * sagePatch, meadow);
                        // By the river and the stone the tall grass is thin, and there the height blend let single pale
                        // clumps through the moss: they read as big yellow leaves. Moss alone near the water.
                        float inland = Mathf.Lerp(1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(50f, 85f, d + (blot - 0.5f) * 20f)), meadow);
                        w[2] *= inland; w[5] *= inland;
                    }
                    float bare = band * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 0.78f, Mathf.PerlinNoise(x * 0.08f + 7f, z * 0.08f + 33f)));
                    bare = Mathf.Max(bare, foot * 0.35f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.7f, patch)));
                    float bankMud = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(12.5f, 16.5f, d))) * (h < WorldLayout.WaterLevel + 2.2f ? 1f : 0.3f);
                    float path = PathWeight(x, z);
                    w[3] = Mathf.Max(Mathf.Max(bankMud * 1.5f, path * 2.5f), bare * 0.8f);
                    // A worn path's middle is bare: the living layers fade out under it, so their clumps
                    // only interlock with the earth at the path's edges (the ground shader blends by height).
                    float worn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.8f, path));
                    w[0] *= 1f - worn * 0.92f; w[1] *= 1f - worn * 0.92f; w[2] *= 1f - worn * 0.92f; w[5] *= 1f - worn * 0.92f;
                    // Plains openings: greener ground (sage) under the short turf.
                    float opening = PlainsOpening(x, z);
                    w[5] += w[2] * opening * 1.3f; w[0] += w[2] * opening * 0.35f; w[2] *= 1f - opening * 0.85f;
                    float rock = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(26f + 10f * meadow, 38f + 10f * meadow, slope));   // the meadow's knolls stay grass
                    // Bare rock past the walls. Behind the open meadow you see where it starts, so there it comes in
                    // gradually and raggedly instead of along a ruled line.
                    float edgeM = WorldLayout.MountainDistance(x, z);
                    if (meadow > 0.01f) rock = Mathf.Max(rock, 0.85f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(45f, 92f, edgeM + (blot - 0.5f) * 40f))));
                    else if (edgeM < WorldLayout.MountainBand * 0.55f) rock = Mathf.Max(rock, 0.85f);
                    w[4] = rock * 6f * Mathf.Lerp(1f, rock, meadow);   // times 6, a trace of rock already wins; the meadow's comes in slower
                    // The west beach, and the river's bed: earth with patches of stone.
                    float sand = x < 130f && h < 40f ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.9f, 1f, WorldLayout.WestLand(x - 4f, z))) : 0f;
                    if (sand > 0f) w[3] = Mathf.Max(w[3], sand * 8f);
                    if (h < WorldLayout.WaterLevel - 0.5f) w[4] = Mathf.Max(w[4], 6f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.66f, Mathf.PerlinNoise(x * 0.17f + 44f, z * 0.17f + 9f))));
                    // Greg's lagoon: bare ochre ground under the water and on the shelves.
                    float lagoon = Wilds.LagoonWeight(x, z);
                    if (lagoon > 0f) w[3] = Mathf.Max(w[3], lagoon * 8f);
                    float sum = 0;
                    for (int i = 0; i < w.Length; i++) sum += w[i];
                    for (int i = 0; i < w.Length; i++) alpha[zi, xi, i] = w[i] / sum;
                }
            }
            RoughenAlpha(alpha);
            td.SetAlphamaps(0, 0, alpha);
            EditorUtility.SetDirty(td);

            GameObject go = Terrain.CreateTerrainGameObject(td);
            go.name = "Valley";
            var terrain = go.GetComponent<Terrain>();
            terrain.materialTemplate = Asset(Dir + "/TerrainLit.mat", () => new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit")));
            terrain.basemapDistance = 400f;
            terrain.heightmapPixelError = 4f;
            terrain.drawInstanced = true;
            GroundMaterial(terrain);   // WaterRoad/Ground: height blends, anti-tiling, colour drift (sets instancing off)
            go.isStatic = true;
            return terrain;
        }

        /// <summary>The worn path along the north bank, through the village and out to the Plains.</summary>
        static float PathWeight(float x, float z)
        {
            float pz = WorldLayout.RiverZ(x) + 24f + Mathf.Sin(x / 37f) * 3f;
            float d = Mathf.Abs(z - pz);
            float along = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.6f, 3.2f, d));
            if (x < 104f || x > WorldLayout.SizeX - 120f) along = 0f;
            // The village square
            float vd = Vector2.Distance(new Vector2(x, z), new Vector2(VillageCenter.x, VillageCenter.z));
            float sq = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(10f, 14f, vd));
            // The lane from the bank path up to the village
            float lane = 0f;
            if (Mathf.Abs(x - VillageCenter.x) < 3.5f && z > WorldLayout.RiverZ(x) + 22f && z < VillageCenter.z)
                lane = 1f - Mathf.InverseLerp(1.5f, 3.5f, Mathf.Abs(x - VillageCenter.x));
            return Mathf.Max(Mathf.Max(Mathf.Max(Mathf.Max(along * 0.8f, Mathf.Max(sq, lane)), WildsPath(x, z)), SettlementPath(x, z)), RebornPath(x, z));
        }

        /// <summary>Tileable value noise: the lattice wraps every <paramref name="period"/> cells.</summary>
        static float TileNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            float H(int a, int b)
            {
                a = ((a % period) + period) % period; b = ((b % period) + period) % period;
                uint hsh = (uint)(a * 374761393 + b * 668265263 + seed * 1442695041);
                hsh = (hsh ^ (hsh >> 13)) * 1274126177u;
                return ((hsh ^ (hsh >> 16)) & 0xFFFF) / 65535f;
            }
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            return Mathf.Lerp(Mathf.Lerp(H(x0, y0), H(x0 + 1, y0), fx), Mathf.Lerp(H(x0, y0 + 1), H(x0 + 1, y0 + 1), fx), fy);
        }

        /// <summary>
        /// A small tiling ground texture in the layer's palette colour: soft blotches at two scales,
        /// then a stylized detail by kind: blade strokes on grass, needles on the forest floor,
        /// pebbles on earth, strata on rock. 256 px over 4 m, so it reads up close and never stretches.
        /// </summary>
        static TerrainLayer Layer(string name, Color color, float variation)
        {
            string texPath = $"{Dir}/Textures/{name}.png";
            const int N = 256;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true);
            int seed = name.Length * 31 + name[0];
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N, v = y / (float)N;
                    float n = TileNoise(u * 4, v * 4, 4, seed) * 0.6f + TileNoise(u * 16, v * 16, 16, seed + 1) * 0.3f + TileNoise(u * 64, v * 64, 64, seed + 2) * 0.1f;
                    float k = 1f + (n - 0.5f) * variation * 3.2f;
                    px[y * N + x] = new Color(color.r * k, color.g * k, color.b * k, 1f);
                }
            var rnd = new System.Random(seed);
            float R() => (float)rnd.NextDouble();
            void Dot(int cx, int cy, float r, Color c, float a)
            {
                for (int dy = -(int)r - 1; dy <= r + 1; dy++)
                    for (int dx = -(int)r - 1; dx <= r + 1; dx++)
                    {
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float w = Mathf.Clamp01(r + 0.5f - d) * a;
                        if (w <= 0) continue;
                        int ix = ((cx + dx) % N + N) % N, iy = ((cy + dy) % N + N) % N;
                        px[iy * N + ix] = Color.Lerp(px[iy * N + ix], c, w);
                    }
            }
            bool grass = name == "Moss" || name == "DryGrass" || name == "Sage";
            if (grass || name == "PineLitter")
            {
                // Short strokes: blades (upright-ish) or needles (any angle).
                int count = grass ? 900 : 700;
                for (int i = 0; i < count; i++)
                {
                    float ang = grass ? Mathf.PI / 2 + (R() - 0.5f) * 0.9f : R() * Mathf.PI;
                    float len = grass ? 4 + R() * 6 : 3 + R() * 5;
                    float shade = R() < 0.5f ? 1.18f + R() * 0.12f : 0.78f - R() * 0.1f;
                    Color c = new Color(color.r * shade, color.g * shade, color.b * shade);
                    if (grass && R() < 0.06f) c = Color.Lerp(c, SunlitGold, 0.5f);
                    float x0 = R() * N, y0 = R() * N;
                    for (float t = 0; t < len; t += 0.5f)
                        Dot(Mathf.RoundToInt(x0 + Mathf.Cos(ang) * t), Mathf.RoundToInt(y0 + Mathf.Sin(ang) * t), 0.6f, c, 0.55f);
                }
            }
            else if (name == "Earth")
            {
                for (int i = 0; i < 260; i++)
                {
                    int cx = (int)(R() * N), cy = (int)(R() * N);
                    float r = 0.8f + R() * 2.2f;
                    Dot(cx + 1, cy - 1, r, color * 0.62f, 0.5f);   // a little shadow
                    Dot(cx, cy, r, Color.Lerp(color, StoneGrey, 0.6f) * (1.05f + R() * 0.2f), 0.85f);
                }
            }
            else if (name == "Slate")
            {
                for (int y = 0; y < N; y++)
                {
                    float band = TileNoise(y / 16f, 0, 16, seed + 5);
                    for (int x = 0; x < N; x++)
                        if (Mathf.Abs(TileNoise(x / 32f, y / 6f, 8, seed + 6) - 0.5f) < 0.03f) px[y * N + x] *= 0.72f;
                        else px[y * N + x] *= 0.94f + band * 0.12f;
                }
            }
            for (int i = 0; i < px.Length; i++) px[i].a = 1f;
            tex.SetPixels(px);
            tex.Apply(true);
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath);
            var imp = (TextureImporter)AssetImporter.GetAtPath(texPath);
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.filterMode = FilterMode.Bilinear;
            imp.SaveAndReimport();

            var layer = Asset($"{Dir}/{name}.terrainlayer", () => new TerrainLayer());
            layer.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            layer.tileSize = new Vector2(4f, 4f);
            layer.smoothness = 0.05f;
            layer.metallic = 0f;
            EditorUtility.SetDirty(layer);
            return layer;
        }

        // ---- Water and walls ----

        static void BuildWalls()
        {
            var root = new GameObject("Mountain Walls").transform;
            float i = WorldLayout.WallInset, sx = WorldLayout.SizeX, sz = WorldLayout.SizeZ;
            Wall(root, new Vector3(WorldLayout.WestWall, 100, sz / 2), new Vector3(2, 400, sz));   // off the west beach
            Wall(root, new Vector3(sx - i, 100, sz / 2), new Vector3(2, 400, sz));
            Wall(root, new Vector3(sx / 2, 100, i), new Vector3(sx, 400, 2));
            Wall(root, new Vector3(sx / 2, 100, sz - i), new Vector3(sx, 400, 2));

            // The Sea cannot be crossed: a fence in the water a little past wading depth along the
            // river side, and just off the shore on the far side, closed where the Sea ends.
            var sea = new GameObject("Sea Walls").transform;
            float end = WorldLayout.SeaEnd + WorldLayout.SeaFade - 20f;
            Vector3 Near(float x) => new Vector3(x, 100, WorldLayout.RiverZ(x) - 13f);
            Vector3 Far(float x) => new Vector3(x, 100, Mathf.Max(i, WorldLayout.RiverZ(x) - WorldLayout.Sea(x) * 420f - 4f));
            for (float x = WorldLayout.WestWall; x < end; x += 16f)
            {
                WallBetween(sea, Near(x), Near(Mathf.Min(end, x + 16f)));
                WallBetween(sea, Far(x), Far(Mathf.Min(end, x + 16f)));
            }
            WallBetween(sea, Near(end), Far(end));
        }

        static void WallBetween(Transform root, Vector3 a, Vector3 b)
        {
            Vector3 d = b - a; d.y = 0;
            if (d.sqrMagnitude < 0.01f) return;
            Wall(root, (a + b) / 2f, new Vector3(2, 400, d.magnitude + 1f), Quaternion.LookRotation(d));
        }

        static void Wall(Transform root, Vector3 pos, Vector3 size, Quaternion rot = default)
        {
            var go = new GameObject("Wall");
            go.transform.SetParent(root);
            go.transform.position = pos;
            if (rot != default) go.transform.rotation = rot;
            go.AddComponent<BoxCollider>().size = size;
            go.isStatic = true;
            // Walls stop players, not the NavMesh bake (they would make it build on their tops).
            go.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
        }

        // ---- Monoliths ----

        static List<Monolith> BuildMonoliths(Terrain terrain)
        {
            var list = new List<Monolith>();
            var root = new GameObject("Monoliths").transform;
            Material basalt = Mat("Basalt", Basalt, 0.55f);
            Material glyph = Emissive("SignalCyan", SignalCyan, 2.2f);
            var art = MonolithArt();
            for (int i = 0; i < WorldLayout.MonolithX.Length; i++)
            {
                Vector3 p = MonolithSpot(i);
                p.y = terrain.SampleHeight(p);
                var go = new GameObject($"Monolith {i + 1}");
                go.transform.SetParent(root);
                go.transform.position = p;
                go.transform.rotation = Quaternion.Euler(0, 90f + i * 7f, 0);
                var mono = go.AddComponent<Monolith>();
                mono.id = i < 3 ? $"forest_{i + 1}" : $"plains_{i - 2}";
                mono.displayName = WorldLayout.MonolithNames[i];
                mono.biome = i < 3 ? "forest" : "plains";

                // The stone itself, modelled in Blender (Art/Blender/monolith.py): a stepped plinth, a split
                // pillar with a glowing core, the spiral glyph, and a crown that hovers, bobs and turns.
                if (art.body != null)
                {
                    var body = MeshPart(go.transform, "Body", art.body, basalt, glyph);
                    body.AddComponent<MeshCollider>().sharedMesh = art.body;
                    body.isStatic = true;
                    var crown = MeshPart(go.transform, "Crown", art.crown, basalt, glyph);
                    crown.AddComponent<MonolithCrown>();
                }
                else BlockMonolith(go.transform, basalt, glyph);

                // The ration cylinder at its foot.
                var cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cyl.name = "Ration Cylinder";
                cyl.transform.SetParent(go.transform, false);
                cyl.transform.localPosition = new Vector3(0, 0.45f, art.body != null ? -2.25f : -1.1f);
                cyl.transform.localScale = new Vector3(0.45f, 0.45f, 0.45f);
                cyl.GetComponent<Renderer>().sharedMaterial = basalt;
                var band = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.DestroyImmediate(band.GetComponent<Collider>());
                band.transform.SetParent(cyl.transform, false);
                band.transform.localScale = new Vector3(1.04f, 0.08f, 1.04f);
                band.GetComponent<Renderer>().sharedMaterial = glyph;

                var lightGo = new GameObject("Glow");
                lightGo.transform.SetParent(go.transform, false);
                lightGo.transform.localPosition = new Vector3(0, 5f, 0);
                var l = lightGo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = SignalCyan;
                l.range = 9f;
                l.intensity = 1.4f;
                list.Add(mono);
            }
            return list;
        }

        public const string MonolithFbx = "Assets/WaterRoad/Art/Monolith.fbx";

        static (Mesh body, Mesh crown) MonolithArt()
        {
            Mesh body = null, crown = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(MonolithFbx))
                if (o is Mesh m) { if (m.name == "Monolith_Body") body = m; else if (m.name == "Monolith_Crown") crown = m; }
            if (body == null || crown == null) { Debug.LogWarning($"[WaterRoad] no monolith art at {MonolithFbx}, using blocks"); return (null, null); }
            return (body, crown);
        }

        static GameObject MeshPart(Transform parent, string name, Mesh mesh, params Material[] mats)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            g.AddComponent<MeshRenderer>().sharedMaterials = mats;
            return g;
        }

        /// <summary>The blocked-out stone from milestone 3, used if the Blender art is missing.</summary>
        static void BlockMonolith(Transform go, Material basalt, Material glyph)
        {
            // A perfectly geometric pillar: architect work is clean, nothing natural is.
            var pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pillar.name = "Pillar";
            pillar.transform.SetParent(go, false);
            pillar.transform.localPosition = new Vector3(0, 3.8f, 0);
            pillar.transform.localScale = new Vector3(1.5f, 8.6f, 1.1f);
            pillar.GetComponent<Renderer>().sharedMaterial = basalt;
            pillar.isStatic = true;

            // The glyph: a cyan spiral of bars on both faces.
            for (int side = -1; side <= 1; side += 2)
                for (int k = 0; k < 7; k++)
                {
                    var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.DestroyImmediate(bar.GetComponent<Collider>());
                    bar.name = "Glyph";
                    bar.transform.SetParent(go, false);
                    float a = k * 0.9f;
                    bar.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.12f * k * 0.5f, 4.6f + Mathf.Sin(a) * 0.12f * k * 0.5f + k * 0.18f, side * 0.56f);
                    bar.transform.localRotation = Quaternion.Euler(0, 0, k * 52f);
                    bar.transform.localScale = new Vector3(0.5f - k * 0.04f, 0.06f, 0.02f);
                    bar.GetComponent<Renderer>().sharedMaterial = glyph;
                }
        }

        // ---- The forest village ----

        static void BuildVillage(Terrain terrain)
        {
            var root = new GameObject("Village").transform;
            Vector3 c = VillageCenter;
            c.y = terrain.SampleHeight(c);
            root.position = c;
            Material wood = Mat("Bark", Bark, 0.1f);
            Material thatch = Mat("Thatch", Color.Lerp(DryGrass, Ochre, 0.35f), 0.05f);
            Material stone = Mat("Stone", StoneGrey, 0.15f);

            for (int i = 0; i < 7; i++)
            {
                float a = (i / 7f) * Mathf.PI * 2f + 0.35f;
                if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 270f)) < 25f) continue; // leave the lane to the river open
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 24f;
                p.y = terrain.SampleHeight(p);
                float yaw = -a * Mathf.Rad2Deg - 90f;
                // The Blender huts (Art/Blender/village.py): a roundhouse, a log longhouse, an open workshop,
                // each with its door on local +Z, which the yaw above turns toward the hearth.
                var art = ArtPiece(HutsFbx, HutArt[i % 3], root, $"Hut {i + 1}");
                if (art != null)
                {
                    art.transform.SetPositionAndRotation(p - Vector3.up * 0.05f, Quaternion.Euler(0, yaw, 0));
                    art.AddComponent<MeshCollider>().sharedMesh = art.GetComponent<MeshFilter>().sharedMesh;
                    art.isStatic = true;
                    continue;
                }
                var pm = new ProcMesh(Seed + i, 2);
                float w = 5.5f + (i % 3), d = 4.5f + (i % 2);
                pm.Box(0, new Vector3(0, 1.3f, 0), new Vector3(w, 2.8f, d));
                pm.Pyramid(1, new Vector3(0, 2.7f, 0), w + 1.2f, d + 1.2f, 2.4f);
                var hut = MeshObject($"Hut {i + 1}", pm, $"Hut{i}", new[] { wood, thatch }, root);
                hut.transform.SetPositionAndRotation(p, Quaternion.Euler(0, yaw, 0));
                var box = hut.AddComponent<BoxCollider>();
                box.center = new Vector3(0, 1.6f, 0);
                box.size = new Vector3(w, 3.2f, d);
            }

            // The hearth: a stone ring and a fire that never quite flickers right.
            var hearth = new GameObject("Hearth");
            hearth.transform.SetParent(root, false);
            hearth.transform.position = c;
            var hpm = new ProcMesh(Seed + 50, 2);
            for (int k = 0; k < 9; k++)
            {
                float a = k * Mathf.PI * 2f / 9f;
                hpm.Blob(0, new Vector3(Mathf.Cos(a) * 1.3f, 0.2f, Mathf.Sin(a) * 1.3f), new Vector3(0.6f, 0.45f, 0.6f), 0.25f);
            }
            hpm.Frustum(1, new Vector3(0, 0, 0), 0.6f, 0f, 1.3f, 5, 0.15f);
            var hm = MeshObject("Hearth Mesh", hpm, "Hearth", new[] { stone, Emissive("Fire", SunlitGold, 2.5f) }, hearth.transform);
            hm.transform.localPosition = Vector3.zero;
            hearth.AddComponent<CapsuleCollider>().radius = 1.6f;
            var fire = new GameObject("Firelight").AddComponent<Light>();
            fire.transform.SetParent(hearth.transform, false);
            fire.transform.localPosition = new Vector3(0, 1.5f, 0);
            fire.type = LightType.Point;
            fire.color = SunlitGold;
            fire.range = 14f;
            fire.intensity = 2.2f;
            AddWorldMarker(hearth, "village_hearth", "the village hearth", 6f);
        }

        // ---- Scatter: trees, shrubs, rocks ----

        static void Scatter(Terrain terrain)
        {
            // Trees get their own materials: they sway in the wind, the huts' bark and thatch do not.
            Material bark = Mat("TreeBark", Bark, 0.1f);
            Material leaves = Mat("TreeLeaves", Moss, 0.1f);
            Material needles = Mat("TreeNeedles", DeepPine, 0.08f);
            Material sage = Mat("SageShrub", Sage, 0.08f);
            Material dry = Mat("DryShrub", Color.Lerp(DryGrass, Sage, 0.4f), 0.06f);
            Material rockMat = Mat("Rock", StoneGrey, 0.2f);
            foreach (Material m in new[] { bark, leaves, needles, sage, dry, rockMat }) m.enableInstancing = true;

            var conifers = new List<GameObject>();
            var broadleaf = new List<GameObject>();
            var shrubs = new List<GameObject>();
            var rocks = new List<GameObject>();
            for (int v = 0; v < 3; v++)
            {
                var pm = new ProcMesh(Seed + 100 + v, 2);
                float h = 9f + v * 2.5f;
                pm.Frustum(0, Vector3.zero, 0.32f, 0.2f, h * 0.35f, 6, 0.1f);
                for (int k = 0; k < 4; k++)
                    pm.Frustum(1, new Vector3(0, h * 0.22f + k * h * 0.19f, 0), 2.6f - k * 0.55f, 0f, h * 0.32f, 7, 0.12f);
                conifers.Add(Prefab($"Conifer{v}", pm, new[] { bark, needles }, 0.35f, h));

                var pb = new ProcMesh(Seed + 200 + v, 2);
                float hb = 7f + v * 1.6f;
                pb.Frustum(0, Vector3.zero, 0.38f, 0.26f, hb * 0.55f, 6, 0.12f);
                pb.Blob(1, new Vector3(0, hb * 0.68f, 0), new Vector3(5f + v, 4.2f + v * 0.5f, 5f + v), 0.22f);
                pb.Blob(1, new Vector3(1.2f, hb * 0.6f, 0.6f), new Vector3(3.2f, 2.8f, 3.2f), 0.25f);
                broadleaf.Add(Prefab($"Broadleaf{v}", pb, new[] { bark, leaves }, 0.4f, hb));

                var ps = new ProcMesh(Seed + 300 + v, 1);
                ps.Blob(0, new Vector3(0, 0.45f, 0), new Vector3(1.6f + v * 0.3f, 1f, 1.5f), 0.3f);
                ps.Blob(0, new Vector3(0.6f, 0.35f, 0.3f), new Vector3(1f, 0.8f, 1f), 0.3f);
                shrubs.Add(Prefab($"Shrub{v}", ps, new[] { v == 2 ? dry : sage }, 0f, 0f));

                var pr = new ProcMesh(Seed + 400 + v, 1);
                pr.Blob(0, new Vector3(0, 0.3f, 0), new Vector3(1.6f + v, 1.1f + v * 0.5f, 1.3f + v * 0.6f), 0.35f);
                rocks.Add(ArtPrefab(RocksFbx, $"Rock_{v}", $"Rock{v}") ?? Prefab($"Rock{v}", pr, new[] { rockMat }, -1f, 0f));
            }

            // Small things for the ground between the trees: flower patches and pebbles.
            Material stem = Mat("FlowerStem", Color.Lerp(Moss, Sage, 0.4f), 0.05f);
            Color[] petals = { SunlitGold, Color.Lerp(FogWhite, SunlitGold, 0.15f), Color.Lerp(DangerRed, Ochre, 0.25f) };
            var flowers = new List<GameObject>();
            for (int v = 0; v < 3; v++)
            {
                Material petal = Mat($"Petal{v}", petals[v], 0.1f);
                var pf = new ProcMesh(Seed + 500 + v, 2);
                var fr = new System.Random(Seed + 510 + v);
                for (int k = 0; k < 7; k++)
                {
                    float a = (float)fr.NextDouble() * Mathf.PI * 2f, r = (float)fr.NextDouble() * 0.6f;
                    float hh = 0.22f + (float)fr.NextDouble() * 0.25f;
                    var at = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                    pf.Frustum(0, at, 0.015f, 0.01f, hh, 3, 0f);
                    pf.Blob(1, at + Vector3.up * hh, new Vector3(0.11f, 0.06f, 0.11f), 0.2f);
                }
                flowers.Add(Prefab($"Flowers{v}", pf, new[] { stem, petal }, 0f, 0f));
            }
            var pp = new ProcMesh(Seed + 600, 1);
            var prr = new System.Random(Seed + 601);
            for (int k = 0; k < 6; k++)
            {
                float a = (float)prr.NextDouble() * Mathf.PI * 2f, r = (float)prr.NextDouble() * 0.5f, sz = 0.08f + (float)prr.NextDouble() * 0.12f;
                pp.Blob(0, new Vector3(Mathf.Cos(a) * r, sz * 0.25f, Mathf.Sin(a) * r), new Vector3(sz, sz * 0.6f, sz * 0.8f), 0.3f);
            }
            GameObject pebbles = Prefab("Pebbles", pp, new[] { rockMat }, 0f, 0f);
            int details = 0;

            var root = new GameObject("Scatter").transform;
            var rng = new System.Random(Seed);
            float R() => (float)rng.NextDouble();
            int trees = 0, bushes = 0, stones = 0;
            const float cell = 8f;
            for (float x = WorldLayout.WallInset - 20f; x < WorldLayout.SizeX - WorldLayout.WallInset + 20f; x += cell)
                for (float z = WorldLayout.WallInset - 20f; z < WorldLayout.SizeZ - WorldLayout.WallInset + 20f; z += cell)
                {
                    float px = x + R() * cell, pz = z + R() * cell;
                    if (Excluded(px, pz)) continue;
                    float river = WorldLayout.ShoreDistance(px, pz);
                    if (river < 17f) continue;
                    if (PathWeight(px, pz) > 0.05f) continue;
                    var p = new Vector3(px, 0, pz);
                    p.y = terrain.SampleHeight(p);
                    if (p.y < WorldLayout.WaterLevel + 0.4f) continue;
                    float steep = terrain.terrainData.GetSteepness(px / WorldLayout.SizeX, pz / WorldLayout.SizeZ);
                    if (steep > 32f) continue;
                    float openness = Wilds.Openness(px, pz);
                    bool forest = openness < 0.5f;
                    float clump = Mathf.PerlinNoise(px * 0.012f + 70f, pz * 0.012f + 30f);
                    float roll = R();
                    GameObject proto = null;
                    float scale = 0.8f + R() * 0.45f;
                    if (forest)
                    {
                        // The trees themselves come from ScatterWoods (density by trail, clearing and zone).
                        if (roll < 0.025f) proto = shrubs[rng.Next(2)];
                        else if (roll < 0.04f) { proto = rocks[rng.Next(3)]; scale = 0.6f + R(); }
                    }
                    else
                    {
                        // Lone trees, in clumps (the transition band grows its own, and the views of Watch Hill stay open).
                        if (roll < (clump > 0.66f ? 0.05f : 0.005f)) proto = openness < 0.97f || Wilds.InHillView(px, pz) ? shrubs[rng.Next(3)] : broadleaf[rng.Next(3)];
                        else if (roll < 0.07f + clump * 0.05f) proto = shrubs[rng.Next(3)];
                        else if (roll < 0.1f) { proto = rocks[rng.Next(3)]; scale = 0.7f + R() * 1.6f; }
                    }
                    if (proto != null && !proto.name.StartsWith("Rock") && Wilds.HillLift(px, pz) > 2f) proto = null;   // the hill has its own pines
                    if (proto == null)
                    {
                        // Open ground: sometimes a patch of flowers (more in the Plains and clearings), sometimes pebbles.
                        float fl = river > 24f ? (forest ? 0.05f + (1f - clump) * 0.1f : 0.16f) : 0f;
                        if (Wilds.GladeAmount(px, pz, out _) > 0.4f) fl = 0.35f;   // sunlit clearings flower
                        float roll2 = R();
                        GameObject small = roll2 < fl ? flowers[rng.Next(3)] : roll2 < fl + 0.05f ? pebbles : null;
                        if (small == null) continue;
                        var sgo = (GameObject)PrefabUtility.InstantiatePrefab(small, root);
                        sgo.transform.SetPositionAndRotation(p - Vector3.up * 0.03f, Quaternion.Euler(0, R() * 360f, 0));
                        sgo.transform.localScale = Vector3.one * (0.8f + R() * 0.6f);
                        details++;
                        continue;
                    }
                    float yaw = R() * 360f;
                    if (Wilds.Meadow(px, pz) > 0.4f) continue;   // the meadow has its own few (DressMeadow); drawn first, so the woods stay as they were
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(proto, root);
                    go.transform.SetPositionAndRotation(p - Vector3.up * 0.15f, Quaternion.Euler(0, yaw, 0));
                    go.transform.localScale = Vector3.one * scale;
                    if (proto.name.StartsWith("Rock")) stones++; else if (proto.name.StartsWith("Shrub")) bushes++; else trees++;
                }
            Debug.Log($"[WaterRoad] scatter: {trees} trees, {bushes} shrubs, {stones} rocks, {details} flower patches and pebbles");
        }

        static bool Excluded(float x, float z)
        {
            foreach (var (c, r) in exclusions)
                if ((new Vector2(x, z) - c).sqrMagnitude < r * r) return true;
            if (x < 122f && WorldLayout.WestLand(x - 3f, z) < 0.97f) return true;   // the west beach
            return EstateLayout.InTowerView(x, z) || EstateLayout.Distance(x, z) < 4f;
        }

        /// <summary>Save a mesh and a prefab for scatter. trunk &gt; 0 adds a capsule collider of that radius; -1 a mesh collider.</summary>
        static GameObject Prefab(string name, ProcMesh pm, Material[] mats, float trunk, float height)
        {
            string meshPath = $"{Dir}/Meshes/{name}.asset";
            Mesh mesh = pm.ToMesh(name);
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing != null) { EditorUtility.CopySerialized(mesh, existing); mesh = existing; }
            else AssetDatabase.CreateAsset(mesh, meshPath);

            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            if (trunk > 0)
            {
                var cap = go.AddComponent<CapsuleCollider>();
                cap.radius = trunk;
                cap.height = height;
                cap.center = new Vector3(0, height / 2, 0);
            }
            else if (trunk < 0) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.isStatic = true;
            // Not static-batched: the stylized shader reads each object's origin (for the base
            // gradient and the wind), which batching would bake away. The SRP batcher draws them.
            GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(go) & ~StaticEditorFlags.BatchingStatic);
            string path = $"{Dir}/{name}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        static GameObject MeshObject(string name, ProcMesh pm, string meshName, Material[] mats, Transform parent)
        {
            string meshPath = $"{Dir}/Meshes/{meshName}.asset";
            Mesh mesh = pm.ToMesh(meshName);
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing != null) { EditorUtility.CopySerialized(mesh, existing); mesh = existing; }
            else AssetDatabase.CreateAsset(mesh, meshPath);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            go.isStatic = true;
            return go;
        }

        // ---- Spawns ----

        static Transform[] BuildSpawns(Terrain terrain)
        {
            var root = new GameObject("Spawns").transform;
            var spawns = new Transform[6];
            Vector3 c = StartSpot;
            for (int i = 0; i < spawns.Length; i++)
            {
                var t = new GameObject($"Spawn {i}").transform;
                t.SetParent(root);
                float a = i * Mathf.PI * 2f / spawns.Length;
                Vector3 p = c + new Vector3(Mathf.Cos(a) * 4.5f, 0, Mathf.Sin(a) * 4.5f);
                p.y = terrain.SampleHeight(p) + 1.1f;
                t.position = p;
                // Face the Waking Stone and Ruth's fire beside it: the first thing anyone sees is the camp.
                Vector3 camp = (MonolithSpot(0) + CampFire) * 0.5f;
                t.rotation = Quaternion.LookRotation(new Vector3(camp.x - p.x, 0, camp.z - p.z));
                spawns[i] = t;
            }
            return spawns;
        }

        // ---- NavMesh ----

        static void BakeNavMesh()
        {
            var go = new GameObject("NavMesh");
            var surface = go.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = ~0;
            AddWaterVolumes(go.transform);   // deep water is its own area (WorldBuilder.Bridges.cs)
            surface.BuildNavMesh();
            string path = Dir + "/NavMesh.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(surface.navMeshData, path);
            Debug.Log("[WaterRoad] navmesh baked");
        }

        // ---- Helpers ----

        static T Asset<T>(string path, System.Func<T> make) where T : Object
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null) return a;
            a = make();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        public static Material Mat(string name, Color color, float smooth)
        {
            var m = Asset($"{Root}/Materials/{name}.mat", () => new Material(Shader.Find("Universal Render Pipeline/Lit")));
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smooth);
            WaterRoad.World.Look.Apply(m, LookKind(name));
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static WaterRoad.World.Look.Kind LookKind(string name) => name switch
        {
            "Basalt" or "SignalCyan" or "Phone" => WaterRoad.World.Look.Kind.Architect,
            "TreeBark" or "TreeLeaves" or "TreeNeedles" or "TreeNeedlesDeep" or "TreeLeavesHigh" => WaterRoad.World.Look.Kind.Foliage,
            "Fern" => WaterRoad.World.Look.Kind.Shrub,
            "SageShrub" or "DryShrub" or "FlowerStem" or "Petal0" or "Petal1" or "Petal2" => WaterRoad.World.Look.Kind.Shrub,
            _ => WaterRoad.World.Look.Kind.Prop,
        };

        public static Material Emissive(string name, Color color, float intensity)
        {
            var m = Mat(name, color, 0.4f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * intensity);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>A named place quests can send players to ("go to", "use an item at").</summary>
        public static WorldMarker AddWorldMarker(GameObject go, string id, string displayName, float radius)
        {
            var m = go.AddComponent<WorldMarker>();
            m.id = id;
            m.displayName = displayName;
            m.radius = radius;
            return m;
        }
    }
}
