using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Unity.AI.Navigation;
using WaterRoad.World;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// The Reborn estate on the south bank, a short walk along the river from the Ford (Bruce 12-23, in place of
    /// the iron town): a fence of seamless iron with one great gate toward the river, a hedge maze to solve, and
    /// behind it the yard: huts and the Quiet Stone, a black pond, a graveyard, a glasshouse, a dead orchard, and
    /// the house itself, old stone with the Reborn's iron growing through it. Its broken clock tower is tall
    /// enough to show from the Waking Stone across the river. The house's front door goes down to the dungeon.
    ///
    /// Measurements: World/EstateLayout.cs, written from Art/Blender/estate_data.py. Art: Art/Blender/estate.py ->
    /// Art/Estate.fbx, and Art/Blender/reborn.py -> Art/Reborn.fbx (gate, huts, cages, braziers).
    /// Server side: GameServer.Reborn.cs and GameServer.Estate.cs; enemies and loot: ContentTables.Reborn.cs.
    /// </summary>
    public static partial class WorldBuilder
    {
        public const string RebornFbx = "Assets/WaterRoad/Art/Reborn.fbx";
        public const string EstateFbx = "Assets/WaterRoad/Art/Estate.fbx";
        const float HedgeHeight = 3.7f, GateHalf = 6.4f;

        /// <summary>The level ground the estate stands on.</summary>
        static float RebornBase => WorldLayout.WaterLevel + 1.7f;   // low, so the pond is brim-full: all the valley's water is one flat surface

        static void RebornFlatten(ref float h, float x, float z)
        {
            float d = EstateLayout.Distance(x, z);
            // Tight on the west, where the Drowned Hollow lies close by; and never out into the river.
            float outer = x < 690f && z < 300f ? 9f : 24f;
            if (d < outer)
            {
                float w = 1f - SS(outer < 10f ? 1f : 4f, outer, d);
                w *= SS(15f, 26f, WorldLayout.ShoreDistance(x, z));
                h = Mathf.Lerp(h, RebornBase, w);
            }
            float pd = EstateLayout.PondDistance(x, z), r = EstateLayout.PondRadius;
            if (pd < r + 5f) h = Mathf.Lerp(h, WorldLayout.WaterLevel - 1.9f, 1f - SS(r - 6f, r + 5f, pd));
        }

        // The gravel walks (map metres), each a line of points and its half width.
        static readonly (float half, Vector2[] pts)[] EstateWalks =
        {
            (4f, new[] { new Vector2(170f, 204f), new Vector2(170f, 166f) }),
            (2.6f, new[] { new Vector2(170f, 181f), new Vector2(121f, 181f) }),
            (3f, new[] { new Vector2(132f, 164f), new Vector2(132f, 122f) }),
            (2.6f, new[] { new Vector2(170f, 176f), new Vector2(150f, 166f), new Vector2(132f, 164f) }),
            (2.4f, new[] { new Vector2(31f, 132f), new Vector2(33f, 118f), new Vector2(52f, 108f), new Vector2(88f, 106f), new Vector2(120f, 104f), new Vector2(132f, 92f), new Vector2(132f, 54f) }),
            (2f, new[] { new Vector2(132f, 122f), new Vector2(132f, 92f) }),
            (1.6f, new[] { new Vector2(33f, 118f), new Vector2(22f, 104f), new Vector2(22f, 46f), new Vector2(48f, 34f) }),
            (1.6f, new[] { new Vector2(22f, 52f), new Vector2(44f, 50f), new Vector2(65f, 57f) }),
            (1.6f, new[] { new Vector2(82f, 24f), new Vector2(96f, 14f), new Vector2(110f, 12f) }),
            (1.6f, new[] { new Vector2(134f, 12f), new Vector2(156f, 16f), new Vector2(172f, 30f), new Vector2(172f, 84f), new Vector2(170f, 112f), new Vector2(150f, 112f), new Vector2(132f, 104f) }),
            (1.6f, new[] { new Vector2(170f, 112f), new Vector2(166f, 126f), new Vector2(166f, 134f) }),
        };

        /// <summary>Bare ground on the estate: the maze's floor, the court and the gravel walks.</summary>
        static float RebornPath(float x, float z)
        {
            if (EstateLayout.Distance(x, z) > 8f) return 0f;
            Vector2 m = EstateLayout.Map(x, z);
            float patch = Mathf.PerlinNoise(x * 0.13f + 41f, z * 0.13f + 13f), best = 0f;
            if (EstateLayout.InMaze(x, z, 0.5f)) best = Mathf.Lerp(0.55f, 0.95f, patch);
            // The court between the wings, and round the Quiet Stone and the huts.
            best = Mathf.Max(best, 0.8f * (1f - SS(14f, 19f, Vector2.Distance(m, new Vector2(132f, 66f)))));
            best = Mathf.Max(best, 0.85f * (1f - SS(5f, 9f, Vector2.Distance(m, EstateLayout.QuietStone))));
            // Black mud round the pond and under it.
            best = Mathf.Max(best, 0.9f * (1f - SS(EstateLayout.PondRadius - 1f, EstateLayout.PondRadius + 5f, EstateLayout.PondDistance(x, z))));
            foreach (var (half, pts) in EstateWalks)
                for (int i = 0; i + 1 < pts.Length; i++)
                {
                    SegT(pts[i], pts[i + 1], m, out float d);
                    if (d < half + 1f) best = Mathf.Max(best, (0.75f + 0.25f * patch) * (1f - SS(half - 0.5f, half + 0.8f, d + (patch - 0.5f) * 0.8f)));
                }
            return best;
        }

        // ---------------------------------------------------------------- Build

        static void EstateMaterials()
        {
            // The FBX's own materials are made with the palette; these are the ones that are more than a colour.
            void Pattern(string name, int kind, float size, float smooth = -1f)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Materials/{name}.mat");
                if (m == null || !m.HasProperty("_Pattern")) return;
                m.SetFloat("_Pattern", kind); m.SetFloat("_PatternSize", size);
                if (smooth >= 0f) m.SetFloat("_Smoothness", smooth);
                EditorUtility.SetDirty(m);
            }
            Pattern("Estate Stone", 1, 0.62f); Pattern("Estate Trim", 1, 0.9f); Pattern("Estate Roof", 2, 0.42f);
            Pattern("Estate Hedge", 3, 1f, 0f); Pattern("Estate Yew", 3, 0.8f, 0f); Pattern("Estate Wood", 4, 0.22f);
            void Glow(string name, Color c)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Materials/{name}.mat");
                if (m == null) return;
                m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c); EditorUtility.SetDirty(m);
            }
            Glow("Estate Window", new Color(1f, 0.34f, 0.10f) * 1.5f);
            Glow("Estate Clock", new Color(1f, 0.42f, 0.14f) * 2.6f);
            Glow("Estate Flower", new Color(0.32f, 0.06f, 0.5f) * 0.6f);
        }

        /// <summary>Thin greenish glass you see the flowers through.</summary>
        static Material PaneGlass()
        {
            var m = Asset($"{Dir}/EstateGlass.mat", () => new Material(Shader.Find("Universal Render Pipeline/Lit")));   // not under Materials: the palette pass would make it opaque
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_ZWrite", 0f); m.SetFloat("_Cull", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000;
            m.SetColor("_BaseColor", new Color(0.55f, 0.72f, 0.66f, 0.22f)); m.SetFloat("_Smoothness", 0.85f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void BuildRebornTown(Terrain terrain)
        {
            EstateMaterials();
            var root = new GameObject("Reborn Estate").transform;
            var spawners = GameObject.Find("Spawners")?.transform ?? root;
            Material iron = Mat("Reborn Iron", Hex(0x3E3B40), 0.45f);
            // The palette's ember (EnsureArtPalette sets its deep red glow); Emissive() would reset it.
            Material ember = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Materials/Reborn Ember.mat") ?? Emissive("Reborn Ember", Hex(0xE0402A), 3f);
            float ground = RebornBase;
            Vector3 origin = new Vector3(EstateLayout.OriginX, ground, EstateLayout.OriginZ);
            // The estate's pieces are modelled in place. If the importer ever faces them the other way, turn them all.
            Mesh probe = ArtMesh(EstateFbx, "Estate_Maze_00");
            float turn = probe != null && probe.bounds.center.x > 0f ? 180f : 0f;
            if (probe == null) Debug.LogWarning("[WaterRoad] no " + EstateFbx + ": run Art/Blender/estate.py");
            else if (turn > 0f) Debug.LogWarning("[WaterRoad] the estate's art came in turned round: turning it back");

            Vector3 At(Vector2 map) { Vector2 w = EstateLayout.World(map); return new Vector3(w.x, terrain.SampleHeight(new Vector3(w.x, 0, w.y)), w.y); }
            Vector3 M(float mx, float my) => At(new Vector2(mx, my));
            Vector3 Flat(float mx, float my, float up = 0f) { Vector2 w = EstateLayout.World(mx, my); return new Vector3(w.x, ground + up, w.y); }
            Transform Group(string name) { var t = new GameObject(name).transform; t.SetParent(root); return t; }

            GameObject Art(string mesh, Transform parent, Vector3 pos, float yaw = 0f)
            {
                var go = ArtPiece(EstateFbx, "Estate_" + mesh, parent);
                if (go == null) { go = new GameObject("Estate_" + mesh + " (missing)"); go.transform.SetParent(parent); }
                go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw + turn, 0));
                go.isStatic = true;
                // The stylized shader reads each object's own origin for its base shading; batching would bake it away.
                GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(go) & ~StaticEditorFlags.BatchingStatic);
                return go;
            }
            GameObject InPlace(string mesh, Transform parent, bool solid)
            {
                var go = Art(mesh, parent, origin);
                if (solid && go.GetComponent<MeshFilter>() != null) go.AddComponent<MeshCollider>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
                return go;
            }
            GameObject Solid(GameObject go)
            {
                var mf = go.GetComponent<MeshFilter>();
                if (mf != null) go.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                return go;
            }
            // A box you cannot walk through along a line on the plan.
            void Run(Transform parent, Vector4 r, float thick, float high, string name)
            {
                Vector2 a = new Vector2(r.x, r.y), b = new Vector2(r.z, r.w), d = b - a, mid = (a + b) / 2f;
                var go = new GameObject(name);
                go.transform.SetParent(parent);
                go.transform.SetPositionAndRotation(Flat(mid.x, mid.y), Quaternion.LookRotation(new Vector3(-d.x, 0f, d.y)));
                var bc = go.AddComponent<BoxCollider>();
                bc.size = new Vector3(thick, high + 1f, d.magnitude + thick);
                bc.center = new Vector3(0f, (high - 1f) / 2f, 0f);
                go.isStatic = true;
            }
            GameObject Town(string mesh, Transform parent, Vector3 pos, float yaw, bool meshCollider)
            {
                var go = ArtPiece(RebornFbx, mesh, parent);
                if (go == null) { go = Part(parent, PrimitiveType.Cube, Vector3.zero, Vector3.one * 3f, iron); meshCollider = false; go.name = mesh + " (block)"; }
                go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
                var mf = go.GetComponent<MeshFilter>();
                if (meshCollider) go.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                else { var bc = go.AddComponent<BoxCollider>(); bc.center = mf.sharedMesh.bounds.center; bc.size = mf.sharedMesh.bounds.size; }
                go.isStatic = true;
                return go;
            }
            void Pillar(GameObject go, float radius, float height)
            {
                var c = go.AddComponent<CapsuleCollider>();
                c.radius = radius; c.height = height; c.center = new Vector3(0, height / 2f, 0);
            }
            // A marker on its own child: putting it on a group and moving it would carry every piece with it.
            void Marker(Transform parent, string id, string name, float radius, Vector3 at)
            {
                var m = new GameObject("Marker " + id);
                m.transform.SetParent(parent, false);
                m.transform.position = at;
                AddWorldMarker(m, id, name, radius);
            }
            void Lamp(Transform parent, Vector3 at, Color c, float range, float intensity)
            {
                var l = new GameObject("Light").AddComponent<Light>();
                l.transform.SetParent(parent, false);
                l.transform.position = at;
                l.type = LightType.Point; l.color = c; l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
            }

            // ---- The fence and the great gate ----
            var fence = Group("Estate Fence");
            for (int i = 0; ArtMesh(EstateFbx, "Estate_Fence_" + i) != null; i++) InPlace("Fence_" + i, fence, false);
            InPlace("Fence_Inner", fence, false);
            foreach (Vector4 f in EstateLayout.Fences) Run(fence, f, 0.5f, 3.6f, "Fence line");
            var gate = Group("Reborn Gate");
            Vector3 gp = At(EstateLayout.Gate);
            Town("Reborn_GateFrame", gate, gp, 0f, true);
            {
                // Each leaf hangs on the inside face of a pylon and swings inward; one stands wide, one a body's width.
                Mesh lm = ArtMesh(RebornFbx, "Reborn_GateLeaf");
                float sgn = lm != null && lm.bounds.center.x < 0f ? -1f : 1f;   // which way the leaf runs from its hinge after import
                for (int s = -1; s <= 1; s += 2)
                    Town("Reborn_GateLeaf", gate, gp + new Vector3(s * 4f, 0, 0), (s < 0 ? (sgn > 0 ? 0f : 180f) + 72f : (sgn > 0 ? 180f : 0f) - 14f), false).name = "Reborn_GateLeaf" + (s < 0 ? " L" : " R");
            }
            foreach (float s in new[] { -8.6f, 8.6f }) { Town("Reborn_Banner", gate, gp + new Vector3(s, 0, 1f), 0f, false); Brazier(gate, At(EstateLayout.Gate + new Vector2(s * 0.8f, 3f))); }
            Marker(gate, "curio_reborn_gate", "the Reborn gate", 9f, gp + Vector3.forward * 4f);
            Marker(gate, "curio_reborn_iron", "the Reborn fence", 5f, M(150f, 198f));

            // ---- The forecourt: a dry fountain ----
            var front = Group("Estate Forecourt");
            Solid(Art("Fountain", front, M(154f, 188f), 0f));

            // ---- The maze ----
            var maze = Group("Estate Maze");
            if (!BuildHedges(maze, origin, turn))
                for (int i = 0; i < 3; i++) for (int j = 0; j < 2; j++) InPlace($"Maze_{i}{j}", maze, false);
            foreach (Vector4 h in EstateLayout.Hedges) Run(maze, h, 1.2f, HedgeHeight + 0.5f, "Hedge");
            InPlace("Sundial", maze, true);
            Marker(maze, "curio_estate_maze", "the hedge maze", 7f, At(EstateLayout.Sundial));

            // ---- The yew walk: the short way, barred until you have been through the maze ----
            var walk = Group("Estate Yew Walk");
            int n = 0;
            foreach (Vector2 y in EstateLayout.Yews)
            {
                var yew = Art("Yew", walk, At(y) - Vector3.up * 0.1f, 47f * n++);
                yew.transform.localScale = new Vector3(1f, 0.92f + 0.05f * (n % 4), 1f);
                Pillar(yew, 1.0f, 6f);
            }
            foreach (var (id, at) in new[] { ("front", EstateLayout.WalkFront), ("yard", EstateLayout.WalkYard) })
            {
                var g = new GameObject("Yew Walk Gate " + id);
                g.transform.SetParent(walk);
                g.transform.position = Flat(at.x, at.y);
                foreach (float s in new[] { -4f, 4f }) Pillar(Art("Walk_Post", walk, g.transform.position + new Vector3(s, 0, 0)), 0.5f, 5f);
                var leaf = Art("Walk_Gate", g.transform, g.transform.position);
                leaf.isStatic = false;   // it sinks away (EstateGate)
                var bc = leaf.AddComponent<BoxCollider>();
                bc.size = new Vector3(8f, 4.4f, 0.5f); bc.center = new Vector3(0, 1.8f, 0);
                var eg = g.AddComponent<EstateGate>();
                eg.id = id; eg.leaf = leaf.transform;
            }

            // ---- The house ----
            var house = Group("Reborn House");
            foreach (string p in new[] { "House_West", "House_East", "House_Back", "House_Tower", "House_Iron" }) InPlace(p, house, true);
            foreach (string p in new[] { "House_Crown", "House_Roots" }) InPlace(p, house, false);
            InPlace("Court", house, false);
            Pillar(Holder(house, "Court tree trunk", At(EstateLayout.CourtTree)), 0.6f, 5f);
            Pillar(Holder(house, "Well rim", At(EstateLayout.Well)), 1.9f, 4f);
            var door = new GameObject("Reborn House Door");
            door.transform.SetParent(house, false);
            door.transform.position = Flat(EstateLayout.Door.x, EstateLayout.Door.y + 0.4f, 0.24f);
            Lamp(house, Flat(EstateLayout.Door.x, EstateLayout.Door.y + 3f, 4.6f), Hex(0xE8693A), 12f, 2.2f);
            Vector2 tw = EstateLayout.TowerAt;
            Lamp(house, new Vector3(tw.x, ground + 49f, tw.y), Hex(0xE0502A), 26f, 6f);
            Lamp(house, Flat(EstateLayout.Well.x, EstateLayout.Well.y + 5f, 3f), Hex(0xE0502A), 16f, 1.1f);
            Brazier(house, M(126f, 60f)); Brazier(house, M(138f, 60f));
            Marker(house, "curio_reborn_stair", "the Reborn house", 9f, M(132f, 61f));

            // ---- The yard: the huts and the Quiet Stone ----
            var yard = Group("Estate Yard");
            float Face(Vector2 from, Vector2 to) { Vector2 d = EstateLayout.World(to) - EstateLayout.World(from); return Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg; }
            foreach (var (at, mesh) in EstateLayout.Huts) Town(mesh, yard, At(at) - Vector3.up * 0.1f, Face(at, new Vector2(22f, at.y)), true);
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                    if (i != 0 || j != 0) Object.DestroyImmediate(Town("Reborn_Plate", yard, At(EstateLayout.QuietStone + new Vector2(i * 3.2f, j * 3.2f)) - Vector3.up * 0.04f, 0f, false).GetComponent<Collider>());
            BuildQuietStone(terrain, root, ember);
            Brazier(yard, M(24f, 106f)); Brazier(yard, M(38f, 121f)); Brazier(yard, M(20f, 60f));

            // ---- The black pond and its jetty ----
            var jetty = Art("Jetty", yard, new Vector3(EstateLayout.World(EstateLayout.Pond).x, ground - 0.1f, EstateLayout.OriginZ + 57.5f));
            {
                var bc = jetty.AddComponent<BoxCollider>();
                bc.size = new Vector3(2.4f, 0.3f, 12.4f); bc.center = new Vector3(0, -0.05f, (turn > 0f ? -1f : 1f) * 6.2f);
            }
            Marker(yard, "curio_estate_pond", "the black pond", EstateLayout.PondRadius + 3f, new Vector3(EstateLayout.World(EstateLayout.Pond).x, ground, EstateLayout.World(EstateLayout.Pond).y));

            // ---- The graveyard, the undertaker, the stone with the static on it, and a grave with your name ----
            BuildGraveyard();

            // ---- The glasshouse ----
            Vector4 gl = EstateLayout.Glass;
            Vector2 gc = new Vector2((gl.x + gl.z) / 2f, (gl.y + gl.w) / 2f);
            float gx = (gl.z - gl.x) / 2f, gy = (gl.w - gl.y) / 2f;
            Vector3 gpos = At(gc);
            var glass = Group("Estate Glasshouse");
            Art("Glasshouse", glass, gpos);
            var panes = Art("Glasshouse_Panes", glass, gpos).GetComponent<MeshRenderer>();
            if (panes != null) { panes.sharedMaterial = PaneGlass(); panes.shadowCastingMode = ShadowCastingMode.Off; }
            Art("Glasshouse_Beds", glass, gpos);
            foreach (int s in new[] { -1, 1 })
            {
                Run(glass, new Vector4(gc.x - gx, gc.y + s * gy, gc.x + gx, gc.y + s * gy), 0.5f, 3.4f, "Glass side");
                Run(glass, new Vector4(gc.x + s * gx, gc.y - gy, gc.x + s * gx, gc.y - 1.8f), 0.4f, 3.4f, "Glass end");
                Run(glass, new Vector4(gc.x + s * gx, gc.y + 1.8f, gc.x + s * gx, gc.y + gy), 0.4f, 3.4f, "Glass end");
                Run(glass, new Vector4(gc.x - gx + 2.4f, gc.y + s * 3.1f, gc.x + gx - 2.4f, gc.y + s * 3.1f), 2f, 0.6f, "Bed");
            }
            var flowers = new GameObject("Watchful Flowers").transform;
            flowers.SetParent(glass); flowers.position = gpos;
            flowers.gameObject.AddComponent<WatchfulFlowers>();
            for (int i = 0; i < 18; i++)
                foreach (int s in new[] { -1, 1 })
                {
                    float jx = Mathf.PerlinNoise(i * 1.7f, s * 3.1f) - 0.5f, jy = Mathf.PerlinNoise(i * 2.3f + 9f, s * 1.9f) - 0.5f;
                    var f = Art("Flower", flowers, gpos + new Vector3(-gx + 2.6f + i * (2f * gx - 5.2f) / 17f + jx, 0.6f, s * 3.1f + jy * 1.6f), 0f);
                    f.isStatic = false;
                    f.transform.localScale = Vector3.one * (0.9f + 0.5f * jx);
                }
            Lamp(glass, gpos + Vector3.up * 2.8f, Hex(0x9A4AD0), 13f, 1.3f);
            Marker(glass, "curio_estate_glass", "the glasshouse", 12f, gpos);

            // ---- The orchard: one tree, over and over, and one good apple ----
            var orchard = Group("Estate Orchard");
            Vector4 or = EstateLayout.Orchard;
            for (int i = 0; i < 6; i++)
                for (int j = 0; j < 4; j++)
                {
                    Vector3 p = M(or.x + 5.5f + i * 7.4f, or.y + 4.5f + j * 7f);
                    Pillar(Art("Orchard_Tree", orchard, p), 0.35f, 4f);
                    if (i == 3 && j == 2) { Art("Apple", orchard, p + new Vector3(0.5f, 2.15f, 0.7f)).transform.localScale = Vector3.one * 1.5f; Marker(orchard, "curio_estate_orchard", "the orchard", 9f, p); }
                }

            // ---- The carriage house and the cages ----
            Vector4 cr = EstateLayout.Carriage;
            Solid(Art("Carriage_House", yard, M((cr.x + cr.z) / 2f, (cr.y + cr.w) / 2f)));
            var cages = Group("Reborn Cages");
            Vector2[] cagesAt = EstateLayout.Cages;
            for (int i = 0; i < cagesAt.Length; i++) Town("Reborn_Cage", cages, At(cagesAt[i]), 30f + i * 65f, false);
            Material boneMat = Mat("Bone", Hex(0xDDD6C4), 0.1f);
            for (int k = 0; k < 7; k++)   // the sorted heap in the nearest cage
                Part(cages, PrimitiveType.Capsule, At(cagesAt[0]) + Quaternion.Euler(0, 30f, 0) * new Vector3(1.45f, 1.48f + k * 0.03f, 0) + new Vector3(Mathf.Sin(k) * 0.2f, 0, Mathf.Cos(k * 1.7f) * 0.2f),
                    new Vector3(0.06f, 0.18f - k * 0.015f, 0.06f), boneMat).transform.rotation = Quaternion.Euler(90f, k * 37f, 0);
            Marker(cages, "curio_reborn_cages", "the cages", 7f, At(cagesAt[1]));

            // ---- The mood: darker, colder, a little red, inside the fence and a margin round it ----
            {
                var vgo = new GameObject("Reborn Mood");
                vgo.transform.SetParent(root);
                vgo.transform.position = Flat(95f, 100f, 20f);
                var box = vgo.AddComponent<BoxCollider>();
                box.isTrigger = true; box.size = new Vector3(190f, 60f, 200f);
                vgo.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
                var vol = vgo.AddComponent<Volume>();
                vol.isGlobal = false; vol.blendDistance = 24f; vol.priority = 13; vol.weight = 1f;
                vol.sharedProfile = MoodProfile("Reborn", 0.05f, new Color(1f, 0.9f, 0.9f), 0.3f, -28f);
            }

            RebornSpawners(spawners, terrain);
            Debug.Log($"[WaterRoad] reborn estate: {EstateLayout.Hedges.Length} hedges, the house, the Quiet Stone (base {ground:0.0} m); tower at {tw.x:0}, {tw.y:0}, {Vector2.Distance(tw, new Vector2(150f, 484f)):0} m from the Waking Stone");

            void BuildGraveyard()
            {
                var graves = Group("Estate Graveyard");
                Vector4 g = EstateLayout.Graves;
                string[] kinds = { "Grave_A", "Grave_B", "Grave_C", "Grave_Cross" };
                var rng = new System.Random(Seed + 1223);
                float J(float k) => ((float)rng.NextDouble() - 0.5f) * 2f * k;
                Vector2 open = new Vector2(76f, 36f), big = new Vector2(79f, 21.5f), cyan = new Vector2(52f, 24f);
                for (int i = 0; i < 6; i++)
                    for (int j = 0; j < 4; j++)
                    {
                        Vector2 at = new Vector2(g.x + 4f + i * 5.8f + J(0.7f), g.y + 3f + j * 5.4f + J(0.6f));
                        if ((at - open).magnitude < 4.5f || (at - big).magnitude < 5f || (at - cyan).magnitude < 3f || rng.NextDouble() < 0.12) continue;
                        var st = Art(kinds[rng.Next(4)], graves, At(at) - Vector3.up * 0.06f, J(9f));
                        st.transform.rotation *= Quaternion.Euler(J(5f), 0f, J(6f));
                        Box(st);
                    }
                Box(Art("Grave_Big", graves, At(big), 0f));

                // The open grave, and the name on it.
                Art("Open_Grave", graves, At(open));
                var own = Box(Art("Grave_C", graves, At(open + new Vector2(0f, -1.9f))));
                var tgo = new GameObject("Name", typeof(TextMesh));
                tgo.transform.SetParent(own.transform.parent);
                tgo.transform.SetPositionAndRotation(own.transform.position + new Vector3(0f, 0.82f, 0.115f), Quaternion.Euler(0f, 180f, 0f));
                var tm = tgo.GetComponent<TextMesh>();
                tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.fontSize = 44; tm.characterSize = 0.05f;
                tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                tm.color = new Color32(0x2A, 0x27, 0x25, 255);
                tgo.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
                tgo.AddComponent<NamedStone>().text = tm;
                Marker(graves, "curio_estate_grave", "the open grave", 4.5f, At(open));

                // The stone with the cyan static.
                var sgo = new GameObject("Static Stone");
                sgo.transform.SetParent(graves);
                sgo.transform.position = At(cyan);
                var stone = Box(Art("Grave_Cross", sgo.transform, At(cyan), 0f));
                stone.isStatic = false;
                sgo.AddComponent<StaticStone>();

                // The undertaker, by the big stone he leaves behind.
                Vector2 stand = new Vector2(73.5f, 26f);
                var u = new GameObject("The Undertaker");
                u.transform.SetParent(graves);
                Vector3 up = At(stand);
                u.transform.SetPositionAndRotation(up, Quaternion.Euler(0f, 20f, 0f));
                var standIn = Part(u.transform, PrimitiveType.Capsule, new Vector3(0f, 0.95f, 0f), new Vector3(0.55f, 0.95f, 0.45f), Mat("Undertaker", Hex(0x0C0B0E), 0f));
                standIn.name = "Stand In";
                var cap = u.AddComponent<CapsuleCollider>();
                cap.radius = 0.35f; cap.height = 1.9f; cap.center = new Vector3(0f, 0.95f, 0f);
                u.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
                var talk = u.AddComponent<Talker>();
                talk.id = "undertaker"; talk.displayName = "The Undertaker"; talk.role = "";
                var sc = Art("Scythe", u.transform, up);
                sc.isStatic = false;
                sc.transform.localPosition = new Vector3(0.44f, 0f, 0.22f); sc.transform.localRotation = Quaternion.Euler(0f, 200f, 0f);
                var ut = u.AddComponent<Undertaker>();
                ut.scythe = sc; ut.leaveTo = At(big + new Vector2(0.2f, -1.3f));
                Marker(graves, "curio_estate_graves", "the graveyard", 14f, M((g.x + g.z) / 2f, (g.y + g.w) / 2f));
            }

            GameObject Box(GameObject go)
            {
                var mf = go.GetComponent<MeshFilter>();
                if (mf != null) { var bc = go.AddComponent<BoxCollider>(); bc.center = mf.sharedMesh.bounds.center; bc.size = mf.sharedMesh.bounds.size; }
                return go;
            }
            GameObject Holder(Transform parent, string name, Vector3 at)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent); go.transform.position = at; go.isStatic = true;
                return go;
            }
        }

        static void Brazier(Transform parent, Vector3 at)
        {
            var go = ArtPiece(RebornFbx, "Reborn_Brazier", parent);
            if (go == null) { go = Part(parent, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.9f, 0.7f, 0.9f), Emissive("Reborn Ember", Hex(0xE0402A), 3f)); }
            go.transform.position = at;
            go.AddComponent<CapsuleCollider>().radius = 0.6f;
            go.isStatic = true;
            var l = new GameObject("Ember Light").AddComponent<Light>();
            l.transform.SetParent(go.transform, false);
            l.transform.localPosition = new Vector3(0, 1.9f, 0);
            l.type = LightType.Point; l.color = Hex(0xE85A3A); l.range = 9f; l.intensity = 1.6f; l.shadows = LightShadows.None;
        }

        /// <summary>The Quiet Stone: a monolith like the others, held by the Reborn, its glyphs burning red.</summary>
        static void BuildQuietStone(Terrain terrain, Transform root, Material ember)
        {
            Vector3 p = Ground(terrain, EstateLayout.World(EstateLayout.QuietStone));
            var go = new GameObject("Monolith 7 (Quiet)");
            go.transform.SetParent(root);
            go.transform.SetPositionAndRotation(p, Quaternion.Euler(0, 180f, 0));
            var mono = go.AddComponent<Monolith>();
            mono.id = WaterRoad.Server.GameServer.RebornStoneId; mono.displayName = "the Quiet Stone"; mono.biome = "forest";
            mono.held = true; mono.heldBy = "the Reborn";
            Material basalt = Mat("Basalt", Basalt, 0.55f);
            var art = MonolithArt();
            if (art.body != null)
            {
                var body = MeshPart(go.transform, "Body", art.body, basalt, ember);
                body.AddComponent<MeshCollider>().sharedMesh = art.body;
                body.isStatic = true;
                var crown = MeshPart(go.transform, "Crown", art.crown, basalt, ember);
                crown.AddComponent<MonolithCrown>();
            }
            else BlockMonolith(go.transform, basalt, ember);
            var l = new GameObject("Glow").AddComponent<Light>();
            l.transform.SetParent(go.transform, false);
            l.transform.localPosition = new Vector3(0, 5f, 0);
            l.type = LightType.Point; l.color = Hex(0xE0402A); l.range = 11f; l.intensity = 1.6f;
            AddWorldMarker(go, "curio_quiet_stone", "the Quiet Stone", 10f);
        }

        // ---------------------------------------------------------------- Who walks the bank

        /// <summary>A Reborn penitent stands at this post instead, this often.</summary>
        static void Rare(Transform root, string post, float chance)
        {
            foreach (NpcSpawner s in root.GetComponentsInChildren<NpcSpawner>(true))
                if (s.name == post) { s.rareEnemyId = "reborn_penitent"; s.rareChance = chance; return; }
            Debug.LogWarning($"[WaterRoad] no Reborn post '{post}'");
        }

        static void RebornSpawners(Transform root, Terrain terrain)
        {
            NpcSpawner R(string name, string enemy, float x, float z, int minL, int maxL, int count, float radius,
                string camp = null, float pets = 0f, string nameOverride = null, float respawn = 120f)
            {
                var s = Spawner(root, terrain, name, enemy, x, z - WorldLayout.RiverZ(x), minL, maxL, count, radius, camp != null, camp, nameOverride, respawn);
                if (pets > 0f) { s.petEnemyId = "bound_skeleton"; s.petChance = pets; s.petMinLevel = 4; }
                return s;
            }
            // The same, at a spot on the estate's plan.
            NpcSpawner E(string name, string enemy, float mx, float my, int minL, int maxL, int count, float radius,
                string camp = null, float pets = 0f, string nameOverride = null, float respawn = 120f)
            {
                Vector2 w = EstateLayout.World(mx, my);
                return R(name, enemy, w.x, w.y, minL, maxL, count, radius, camp, pets, nameOverride, respawn);
            }

            // Spread out (Bruce 12-14, the dungeon rule): with no crowd control yet, never more than about two
            // on a player at once. So every spot holds one Reborn (or a linked pair), spots stand 16 m or more
            // apart, and they mostly stand their ground (small radius) instead of drifting into each other.
            // The Ford Bridge's south end (Bruce 12-20): two guards, levels 3 and 4, one each side of the road just
            // off the ramp, standing their post. Linked, so pulling one brings the other.
            float bz = WorldLayout.RiverZ(Wilds.FordX) - 28f;
            R("Reborn Bridge Guard", "reborn_acolyte", Wilds.FordX - 5f, bz, 3, 3, 1, 0.8f, "reborn_bridge").wander = 0f;
            R("Reborn Bridge Guard 2", "reborn_acolyte", Wilds.FordX + 5f, bz, 4, 4, 1, 0.8f, "reborn_bridge").wander = 0f;
            // Outside the fence (3 and 4): the river road, the woods round the estate.
            R("Reborn Ford Watch", "reborn_acolyte", 596f, 342f, 3, 3, 1, 2f);
            R("Reborn Ford Watch 2", "reborn_acolyte", 616f, 356f, 3, 3, 1, 2f);
            R("Reborn Road", "reborn_acolyte", 634f, 414f, 3, 4, 1, 2f, null, 0.35f);
            R("Reborn Road 2", "reborn_acolyte", 666f, 410f, 3, 4, 1, 2f);
            R("Reborn West Adepts", "reborn_adept", 662f, 346f, 4, 4, 1, 3f);
            R("Reborn East Woods", "reborn_acolyte", 888f, 336f, 4, 4, 1, 3f, null, 0.4f);
            R("Reborn East Woods 2", "reborn_acolyte", 890f, 302f, 4, 4, 1, 3f);
            R("Reborn Back Woods", "reborn_acolyte", 802f, 186f, 4, 5, 1, 2f, null, 0.5f);
            // The great gate: an acolyte and a warden, linked.
            E("Reborn Gate Guard", "reborn_acolyte", 177f, 205f, 4, 4, 1, 0.8f, "reborn_gate").wander = 0f;
            E("Reborn Gate Warden", "reborn_warden", 163f, 205f, 5, 5, 1, 0.8f, "reborn_gate").wander = 0f;
            E("Reborn Forecourt", "reborn_acolyte", 150f, 172f, 4, 4, 1, 1.5f, null, 0.4f);

            // The maze (4 and 5): one at a time, round a corner. Bones in some of the dead ends, one of them at the
            // sundial, and one Reborn who walks a stretch of the way through and back.
            var dead = EstateLayout.DeadEnds;
            int[] bones = { 0, 2, 3, 5, 7, 12 };
            for (int i = 0; i < bones.Length; i++)
                E("Maze Bones " + (i + 1), "skeleton", dead[bones[i]].x, dead[bones[i]].y, 4, 5, 1, 0.5f).wander = 0f;
            E("Maze Sundial", "reborn_adept", EstateLayout.Sundial.x + 4f, EstateLayout.Sundial.y, 5, 5, 1, 1f).wander = 0f;
            {
                var way = EstateLayout.Way;
                var walker = E("Maze Walker", "reborn_acolyte", way[4].x, way[4].y, 4, 5, 1, 0.5f);
                var beat = new System.Collections.Generic.List<Vector3>();
                for (int i = 4; i <= 16; i++) { Vector2 w = EstateLayout.World(way[i]); beat.Add(Ground(terrain, w)); }
                for (int i = 15; i >= 5; i--) { Vector2 w = EstateLayout.World(way[i]); beat.Add(Ground(terrain, w)); }
                walker.patrol = beat.ToArray();
            }

            // The yard (4 and 5): the huts, the Quiet Stone, the glasshouse, the orchard, the cages.
            E("Reborn Huts", "reborn_acolyte", 22f, 52f, 4, 5, 1, 1.5f, null, 0.4f);
            E("Reborn Huts 2", "reborn_acolyte", 23f, 74f, 4, 5, 1, 1.5f);
            E("Reborn Huts 3", "reborn_adept", 24f, 94f, 5, 5, 1, 1.5f);
            E("Reborn Quiet Stone", "reborn_warden", 41f, 109f, 5, 5, 1, 1.5f, null, 0.3f);
            E("Reborn Botanist", "reborn_botanist", 114.5f, 12f, 4, 5, 1, 0.8f).wander = 1.5f;
            E("Reborn Botanist 2", "reborn_botanist", 130.5f, 12f, 5, 5, 1, 0.8f).wander = 1.5f;
            E("Reborn Botanist 3", "reborn_botanist", 100f, 25f, 4, 5, 1, 1.5f);
            E("Reborn Orchard", "reborn_acolyte", 156f, 145f, 4, 5, 1, 2f);
            E("Reborn Cages", "reborn_warden", 174f, 118f, 5, 5, 1, 1.5f);
            E("Reborn Carriage House", "reborn_acolyte", 164f, 97f, 4, 5, 1, 1.5f, null, 0.5f);
            E("Reborn East Lawn", "reborn_adept", 176f, 54f, 5, 5, 1, 2f);

            // The door of the house (5): the Keeper never leaves the porch; one warden with him.
            E("Stair Keeper", "reborn_keeper", 132f, 58.5f, 5, 5, 1, 0.8f, "reborn_stair", 0f, WaterRoad.Server.GameServer.StairKeeper, 600f).wander = 0f;
            E("Stair Wardens", "reborn_warden", 135f, 63f, 5, 5, 1, 1f, "reborn_stair");

            // Now and then one of them is bound in rope (Bruce 12-23): about one on the estate at a time.
            foreach (string post in new[] { "Reborn Back Woods", "Reborn Huts 2", "Reborn Orchard", "Reborn Carriage House", "Reborn East Lawn" })
                Rare(root, post, 0.2f);

            // The black pond's Screaming Eels (Bruce 12-23): two packs that die in a hit or two and bite fast.
            E("Screaming Eels", "screaming_eel", 58f, 73f, 4, 4, 3, 3f, "eels_west", 0f, null, 60f);
            E("Screaming Eels 2", "screaming_eel", 72f, 82f, 4, 5, 5, 3f, "eels_east", 0f, null, 60f);

            // Skeletons wandering the bank on their own (levels 3 to 5), thicker toward the estate.
            R("Skeletons Ford", "skeleton", 622f, 384f, 3, 3, 2, 12f);
            R("Skeletons Hollow", "skeleton", 660f, 312f, 3, 4, 2, 9f);
            R("Skeletons Bank", "skeleton", 760f, 421f, 3, 4, 2, 9f);
            R("Skeletons East", "skeleton", 892f, 368f, 4, 5, 2, 10f);
            R("Skeletons Mountain West", "skeleton", 690f, 155f, 4, 5, 2, 12f);
            R("Skeletons Mountain East", "skeleton", 862f, 158f, 5, 5, 2, 10f);
            // And on the lawns and among the graves.
            E("Skeletons Graves", "skeleton", 58f, 33f, 4, 5, 2, 6f);
            E("Skeletons Lawn", "skeleton", 78f, 114f, 4, 5, 1, 5f);
            E("Skeletons Yew Walk", "skeleton", 132f, 143f, 4, 5, 1, 2f);
            E("Skeletons Back Lawn", "skeleton", 166f, 28f, 4, 5, 1, 5f);
            E("Skeletons Orchard", "skeleton", 180f, 147f, 4, 5, 1, 3f);
            E("Skeletons Court", "skeleton", 118f, 76f, 5, 5, 1, 1.5f);

            // Say so if two Reborn spots ended up close enough to pull together.
            var spots = root.GetComponentsInChildren<NpcSpawner>().Where(sp => sp.enemyId.StartsWith("reborn_")).ToList();
            for (int i = 0; i < spots.Count; i++)
                for (int j = i + 1; j < spots.Count; j++)
                {
                    Vector3 a = spots[i].transform.position, b = spots[j].transform.position; a.y = b.y = 0;
                    if (Vector3.Distance(a, b) < 15.5f && (string.IsNullOrEmpty(spots[i].campId) || spots[i].campId != spots[j].campId))
                        Debug.LogWarning($"[WaterRoad] reborn spots too close: {spots[i].name} / {spots[j].name} ({Vector3.Distance(a, b):F0} m)");
                }
        }
    }
}
