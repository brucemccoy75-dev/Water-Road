using System;
using UnityEditor;
using UnityEngine;
using WaterRoad.World;
using Object = UnityEngine.Object;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// The Landing (Bruce 12-24): the one town on the river, a short walk east of Ruth, where the meadow meets the
    /// woods. It replaced the Ford's hamlet and the Edge. Every era builds its own: a timbered house, a Roman villa,
    /// a brick house, a lean-to of doors, tin and tarpaulin, hide tents and a thatched roundhouse stand round one
    /// hearth, with a gate toward Ruth, a watch tower toward the woods and a dock at the end of the lane.
    /// The models are Art/Blender/town.py; their fronts are local +Z.
    /// </summary>
    public static partial class WorldBuilder
    {
        public const string TownFbx = "Assets/WaterRoad/Art/Town.fbx";
        /// <summary>The town's ground: level this far out, gone again by TownEdge.</summary>
        const float TownFlat = 35f, TownEdge = 50f;

        /// <summary>The colours in Art/Blender/town.py and hedges.py.</summary>
        static void TownPalette(Action<string, Color, float, float> need)
        {
            foreach (var (name, hex) in new[]
            {
                ("Wood", 0x6E5238), ("Wood B", 0x5D4530), ("Beam", 0x3F3026), ("Pale", 0x927657), ("Plaster", 0xC4B392),
                ("Stone", 0x8A8478), ("Brick", 0x8E4B3B), ("Shingle", 0x6B5545), ("Shingle B", 0x5A483B),
                ("Thatch", 0xB09556), ("Thatch B", 0x9C8248), ("Tile", 0xA9573A), ("Tile B", 0x934A32), ("Slate", 0x565E68),
                ("Slate B", 0x4A515A), ("Hide", 0xA98A69), ("Hide B", 0x957657), ("Tarp", 0x3A6A96), ("Rust", 0x83553F),
                ("Bone", 0xCDC4AB), ("Dark", 0x17130F), ("Red", 0xA2413A), ("Gold", 0xC09A4A), ("Teal", 0x4A7D7D), ("Cream", 0xCFC6AE),
            }) need("Town " + name, Hex(hex), 0.06f, 0f);
            need("Town Tin", Hex(0x8D8A85), 0.4f, 0f);
            need("Town Window", Hex(0xFFB45E), 0.3f, 1.3f);
            need("Town Lamp", Hex(0xFFC070), 0.3f, 3f);
            need("Hedge Core", Hex(0x3A4A2C), 0f, 0f);
            need("Hedge Leaf", Hex(0x5E7742), 0.05f, 0f);
        }

        static void TownMaterials()
        {
            void Pattern(string name, int kind, float size)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Materials/{name}.mat");
                if (m == null || !m.HasProperty("_Pattern")) return;
                m.SetFloat("_Pattern", kind); m.SetFloat("_PatternSize", size);
                EditorUtility.SetDirty(m);
            }
            Pattern("Town Brick", 1, 0.16f);
        }

        /// <summary>Where the road through the town runs: off the bank path, in at the gate, past the hearth, out by the
        /// tower and back to the bank path. The lane down to the dock crosses it at the hearth.</summary>
        static Vector2[] TownRoad()
        {
            Vector3 c = VillageCenter;
            Vector2 Bank(float dx) => new Vector2(c.x + dx, WorldLayout.RiverZ(c.x + dx) + 24f);
            Vector2 At(float dx, float dz) => new Vector2(c.x + dx, c.z + dz);
            return new[] { Bank(-66f), At(-46f, -18f), At(-36f, -3f), At(-25f, 0f), At(0f, 0f), At(20f, -3.4f), At(33f, -4f), At(46f, -16f), Bank(66f) };
        }

        static float TownPath(float x, float z)
        {
            Vector3 c = VillageCenter;
            if (Mathf.Abs(x - c.x) > 75f || Mathf.Abs(z - c.z) > 60f) return 0f;
            var q = new Vector2(x, z);
            float square = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(9.5f, 14f, Vector2.Distance(q, new Vector2(c.x, c.z)) + (Mathf.PerlinNoise(x * 0.21f, z * 0.21f) - 0.5f) * 4f));
            float lane = z > WorldLayout.RiverZ(x) + 15f && z < c.z ? 1f - Mathf.InverseLerp(1.5f, 3.4f, Mathf.Abs(x - c.x)) : 0f;
            float road = float.MaxValue;
            Vector2[] r = TownRoad();
            for (int i = 1; i < r.Length; i++)
            {
                Vector2 ab = r[i] - r[i - 1];
                float t = Mathf.Clamp01(Vector2.Dot(q - r[i - 1], ab) / ab.sqrMagnitude);
                road = Mathf.Min(road, Vector2.Distance(q, r[i - 1] + ab * t));
            }
            return Mathf.Max(Mathf.Max(square, lane), 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.6f, 3.4f, road)));
        }

        static void TownExclusions()
        {
            exclusions.Add((new Vector2(VillageCenter.x, VillageCenter.z), 42f));
            foreach (Vector2 p in TownRoad()) exclusions.Add((p, 5f));
        }

        static void BuildVillage(Terrain terrain)
        {
            TownMaterials();
            var root = new GameObject("The Landing").transform;
            Vector3 c = VillageCenter;
            c.y = terrain.SampleHeight(c);
            root.position = c;
            Material wood = Mat("Bark", Bark, 0.1f);

            Vector3 On(Vector3 p) { p.y = terrain.SampleHeight(p); return p; }
            Vector3 At(float dx, float dz) => On(c + new Vector3(dx, 0, dz));
            float Toward(Vector3 from, Vector3 to) => Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg;
            GameObject Piece(string mesh, Vector3 at, float yaw)
            {
                var go = ArtPiece(TownFbx, "Town_" + mesh, root, mesh);
                if (go == null) return null;
                go.transform.SetPositionAndRotation(at - Vector3.up * 0.03f, Quaternion.Euler(0, yaw, 0));
                Mesh solid = ArtMesh(TownFbx, "Town_" + mesh + "_Col");
                if (solid != null) go.AddComponent<MeshCollider>().sharedMesh = solid;
                go.isStatic = true;
                // The stylized shader reads each object's own origin for its base shading; batching would bake it away.
                GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(go) & ~StaticEditorFlags.BatchingStatic);
                return go;
            }
            GameObject Round(string mesh, float deg, float r) { Vector3 p = On(Polar(c, deg, r)); return Piece(mesh, p, Toward(p, c)); }
            void Lamp(Vector3 at, float range = 10f, float intensity = 6f)
            {
                var l = new GameObject("Lamplight").AddComponent<Light>();
                l.transform.SetParent(root);
                l.transform.position = at;
                l.type = LightType.Point; l.color = Hex(0xFFB868); l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
            }

            // ---- The houses round the square, everyone's own idea of one ----
            Round("House", 140f, 18.5f);
            Round("Villa", 98f, 19f);
            Round("Brick", 55f, 18.5f);
            Round("Modern", 18f, 18.5f);
            Round("Round", 322f, 17f);
            Round("Tent", 212f, 17f);
            Round("Tent_Small", 227f, 21f);
            Round("Tent_Small", 199f, 21.5f);
            Round("Cottage", 79f, 32f);
            Piece("Gate", At(-25.5f, 0f), 270f);   // its board toward whoever comes from Ruth
            Piece("Tower", At(27f, -9.5f), 90f);
            Piece("Half_Wall", At(-26f, 11f), 150f);

            // ---- The hearth ----
            var hearth = new GameObject("Hearth");
            hearth.transform.SetParent(root, false);
            hearth.transform.position = c;
            if (Piece("Hearth", c, 0f) == null) Object.DestroyImmediate(Fire(hearth.transform, c, false, "Hearth Ring").GetComponent<Collider>());
            var flames = new ProcMesh(Seed + 50, 2);   // low orange tongues round a yellower heart
            for (int k = 0; k < 7; k++)
            {
                float a = k * Mathf.PI * 2f / 7f + 0.3f, r = 0.5f + 0.12f * (k % 2);
                flames.Frustum(0, new Vector3(Mathf.Cos(a) * r, 0.05f, Mathf.Sin(a) * r), 0.4f, 0f, 0.75f + 0.18f * (k * 3 % 4), 6, 0.16f);
            }
            for (int k = 0; k < 3; k++)
            {
                float a = k * Mathf.PI * 2f / 3f;
                flames.Frustum(1, new Vector3(Mathf.Cos(a) * 0.16f, 0.05f, Mathf.Sin(a) * 0.16f), 0.36f, 0f, 1.35f + 0.2f * k, 6, 0.14f);
            }
            MeshObject("Flames", flames, "TownFlames", new[] { Emissive("Town Flame", Hex(0xFF5410), 1.3f), Emissive("Town Flame Heart", Hex(0xFF8A1C), 1.4f) }, hearth.transform).transform.localPosition = Vector3.zero;
            var fire = new GameObject("Firelight").AddComponent<Light>();
            fire.transform.SetParent(hearth.transform, false);
            fire.transform.localPosition = new Vector3(0, 2.7f, 0);
            fire.type = LightType.Point; fire.color = SunlitGold; fire.range = 30f; fire.intensity = 26f;
            AddWorldMarker(hearth, "village_hearth", "the Landing", 24f);

            // ---- The market, and what lies about ----
            Vector3 nkems = On(Polar(c, 68f, 11.5f));
            Round("Stall_1", 68f, 11.5f);
            Round("Stall_0", 230f, 11.7f);
            Round("Stall_2", 296f, 12.4f);   // clear of the roundhouse door
            Piece("Crates_0", At(-11f, -5.5f), 20f);
            Piece("Crates_1", At(16.5f, 14.5f), 80f);
            Piece("Crates_2", At(4.2f, -22f), 140f);

            // ---- Lamps strung across the square, and down the lane ----
            var strung = new[] { At(-11f, 9f), At(-4.5f, 12.2f), At(8.5f, 12.4f), At(12.8f, 1.2f) };
            var cord = new ProcMesh(Seed + 51, 2);
            for (int i = 0; i < strung.Length; i++) Piece("Pole", strung[i], 40f * i);
            for (int i = 1; i < strung.Length; i++)
            {
                Vector3 a = strung[i - 1] - c + Vector3.up * 5.1f, b = strung[i] - c + Vector3.up * 5.1f;
                int n = Mathf.Max(6, Mathf.RoundToInt((b - a).magnitude / 0.8f));
                Vector3 Hang(int k) => Vector3.Lerp(a, b, k / (float)n) + Vector3.down * 1.2f * Mathf.Sin(Mathf.PI * k / n);
                float yaw = Mathf.Atan2(b.x - a.x, b.z - a.z) * Mathf.Rad2Deg;
                for (int k = 0; k < n; k++)
                {
                    Vector3 p = Hang(k), q = Hang(k + 1);
                    cord.Limb(0, p, q, 0.02f, 0.02f, 4);
                    if (k > 0) cord.Box(1, p + Vector3.down * 0.13f, new Vector3(0.13f, 0.18f, 0.13f), yaw);
                }
            }
            MeshObject("Strung Lamps", cord, "TownLamps", new[] { Mat("Rope", DryGrass, 0.05f), Emissive("Town Lamp", Hex(0xFFC070), 3f) }, root).transform.localPosition = Vector3.zero;
            foreach (var (dx, dz, yaw) in new[] { (-2.6f, -15f, 90f), (2.6f, -25f, 270f), (-2.6f, -34f, 90f), (30.5f, -1.2f, 180f) })
            {
                Vector3 p = At(dx, dz);
                Piece("Lamp_Post", p, yaw);
                Lamp(p + Vector3.up * 2f, 8f);
            }
            Lamp(At(-24.5f, 0f) + Vector3.up * 3f);
            Lamp(On(Polar(c, 98f, 13.8f)) + Vector3.up * 2.2f);
            Lamp(On(Polar(c, 18f, 14.6f)) + Vector3.up * 1.9f, 8f);
            Lamp(On(Polar(c, 55f, 14.6f)) + Vector3.up * 2.2f, 8f);
            Lamp(On(Polar(c, 140f, 14.6f)) + Vector3.up * 2.2f, 8f);

            // ---- Who lives here ----
            Vector3 maud = At(-22.6f, 6.4f);
            Person(terrain, root, "builder", "Maud Ashby", "Builder", null, maud, Toward(maud, At(-20f, 0f)), Hex(0x8A5A3A), Hex(0x4A3A2A));
            Vector3 oru = On(Polar(c, 227f, 3.7f));
            Person(terrain, root, "elder", "Oru", "Elder", null, oru, 30f, Hex(0x7A5A3A), Hex(0x5A4030));
            Vector3 dana = At(23f, -6.6f);
            Person(terrain, root, "dana", "Dana Whitfield", "", null, dana, Toward(dana, c), Hex(0x5D6673), Hex(0x2B2D33));
            Person(terrain, root, "watch", "Ilse", "Watch", null, At(30.6f, -8.4f), 80f, Hex(0x4F6B3A), Hex(0x4A3A2A));
            Vector3 nkem = On(Polar(c, 68f, 12.2f));
            Person(terrain, root, "trader", "Nkem", "Trader", null, nkem, Toward(nkem, c), Hex(0xB8623A), Hex(0x3A3A3A));
            // Tomas behind his bench, under the tarpaulin.
            Vector3 tomas = On(Polar(c, 14f, 14.7f)), benchAt = On(Polar(c, 14f, 13.5f));
            Person(terrain, root, "tinkerer", "Tomas Reyes", "Tinkerer", null, tomas, Toward(tomas, c), Hex(0x3A5A7A), Hex(0x2B2D33));
            Bench(root, benchAt, Toward(benchAt, c));

            // Sela, where the lane comes down to the dock, and a rack of fish beside her.
            Person(terrain, root, "fisher", "Sela", "Fisher", null, WorldLayout.OnBank(c.x + 4.4f, 19.5f), 200f, Hex(0x6E8FA0), Hex(0x5A4030));
            Vector3 rack = On(WorldLayout.OnBank(c.x + 7.4f, 20.5f));
            var rk = new GameObject("Drying Rack").transform; rk.SetParent(root); rk.position = rack;
            foreach (float x in new[] { -1f, 1f }) Part(rk, PrimitiveType.Cylinder, new Vector3(x, 0.8f, 0), new Vector3(0.07f, 0.8f, 0.07f), wood);
            Part(rk, PrimitiveType.Cylinder, new Vector3(0, 1.55f, 0), new Vector3(0.05f, 1.05f, 0.05f), wood).transform.localRotation = Quaternion.Euler(0, 0, 90f);
            for (int k = 0; k < 5; k++) Part(rk, PrimitiveType.Cube, new Vector3(-0.8f + k * 0.4f, 1.3f, 0), new Vector3(0.08f, 0.4f, 0.16f), Mat("Fish", Hex(0x8FA3A8), 0.5f));
            Debug.Log($"[WaterRoad] the Landing: hearth at {c.x:0}, {c.z:0} ({c.y:0.0} m), {root.GetComponentsInChildren<Talker>().Length} people, {Vector2.Distance(new Vector2(c.x, c.z), new Vector2(CampFire.x, CampFire.z)):0} m from Ruth's fire");
        }

        /// <summary>Tomas's bench of salvaged copper.</summary>
        static void Bench(Transform parent, Vector3 at, float yaw)
        {
            var bench = new GameObject("Tinkerer's Bench").transform;
            bench.SetParent(parent);
            bench.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            Part(bench, PrimitiveType.Cube, new Vector3(0, 0.8f, 0), new Vector3(2f, 0.1f, 0.8f), Mat("Bark", Bark, 0.1f));
            foreach (float x in new[] { -0.9f, 0.9f })
                Part(bench, PrimitiveType.Cube, new Vector3(x, 0.4f, 0), new Vector3(0.1f, 0.8f, 0.7f), Mat("Bark", Bark, 0.1f));
            Part(bench, PrimitiveType.Cylinder, new Vector3(-0.4f, 0.95f, 0), new Vector3(0.25f, 0.1f, 0.25f), Mat("Copper", Hex(0xB87333), 0.6f));
            Part(bench, PrimitiveType.Cube, new Vector3(0.4f, 0.95f, 0.1f), new Vector3(0.35f, 0.2f, 0.25f), Mat("Battery", Hex(0x3A3F46), 0.4f));
            Part(bench, PrimitiveType.Sphere, new Vector3(0.4f, 1.15f, 0.1f), Vector3.one * 0.12f, Emissive("Lamp Glow", Hex(0x5FE3E0), 3f));
            var col = bench.gameObject.AddComponent<BoxCollider>(); col.center = new Vector3(0, 0.45f, 0); col.size = new Vector3(2f, 0.9f, 0.8f);
        }
    }
}
