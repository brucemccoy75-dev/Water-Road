using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using WaterRoad.World;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// The woods and the hill (see World/Wilds.cs for the shapes): trails carved and painted, tree
    /// density by distance from the trails and the river instead of an even scatter, six clearings with
    /// something in each, landmarks above the canopy, cairns, the ford and the log bridge, Watch Hill
    /// with its switchback trail, rock tors on the Plains, and the canopy and clearing volumes.
    /// </summary>
    public static partial class WorldBuilder
    {
        // ---- Height: the hill, the pool, the hollow's pond, the ford, the trails ----

        static bool benchReady, computingBench;
        static float benchStart, benchH0, benchH1, wayH;

        // ---- Greg's rock and the way onto his bridge (Bruce 12-14) ----

        /// <summary>The ground at the bridge's hill end, just east of the summit stones.</summary>
        static float BridgeHillY => RawGround(Wilds.BridgeHill.x, Wilds.BridgeHill.y) + Wilds.HillLift(Wilds.BridgeHill.x, Wilds.BridgeHill.y);
        static Vector2 SummitEdge => Wilds.HillTop + new Vector2(7f, 1.5f);

        /// <summary>The deck's height along the bridge, t from 0 (hill) to 1 (rock): a straight, gentle fall.</summary>
        static float BridgeY(float t) => Mathf.Lerp(BridgeHillY, Wilds.RockTop, t);

        static float SegT(Vector2 a, Vector2 b, Vector2 q, out float dist)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude);
            dist = Vector2.Distance(q, a + ab * t);
            return t;
        }

        /// <summary>The rock rises sheer out of the plain to a flat top; a ramp of hill runs from the summit to
        /// the bridge head, and nothing of the hill pokes up through the deck.</summary>
        static float GregsRockHeight(float h, float x, float z)
        {
            var q = new Vector2(x, z);
            // The lagoon round the rock's west foot: water a metre deep with flat shelves of rock just
            // breaking the surface (never raises the ground).
            float lag = Wilds.LagoonWeight(x, z);
            if (lag > 0f)
            {
                float n = Mathf.PerlinNoise(x * 0.11f + 3f, z * 0.11f + 8f) * 0.7f + Mathf.PerlinNoise(x * 0.29f + 1f, z * 0.29f + 5f) * 0.3f;
                float shelf = n > 0.5f ? WorldLayout.WaterLevel + 0.1f + Mathf.Min(0.45f, (n - 0.5f) * 2f) : WorldLayout.WaterLevel - 1.1f;
                h = Mathf.Lerp(h, Mathf.Min(h, shelf), lag);
            }
            float rw = Wilds.RockWeight(x, z);
            if (rw > 0f)
            {
                float top = Wilds.RockTop + (Mathf.PerlinNoise(x * 0.06f + 7f, z * 0.06f + 2f) - 0.5f) * 0.5f;
                h = Mathf.Lerp(h, Mathf.Max(h, top), rw);
            }
            // The walk from the summit stones to the bridge head: an even ramp, two people wide.
            float rt = SegT(SummitEdge, Wilds.BridgeHill, q, out float rd);
            if (rd < 6f)
            {
                float summitY = RawGround(SummitEdge.x, SummitEdge.y) + Wilds.HillLift(SummitEdge.x, SummitEdge.y);
                float target = Mathf.Lerp(summitY, BridgeHillY, rt);
                h = Mathf.Lerp(h, target, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.5f, 6f, rd)));
            }
            // Under the deck the ground stays below it.
            float bt = SegT(Wilds.BridgeHill, Wilds.BridgeRock, q, out float bd);
            if (bd < Wilds.BridgeHalf + 2f && bt > 0.01f && !Wilds.OnRock(x, z, 2f)) h = Mathf.Min(h, BridgeY(bt) - 0.4f - bt * 6f);
            return h;
        }

        static float WildsHeight(float h, float x, float z)
        {
            if (x > 1300f && x < 1680f)
            {
                h += Wilds.HillLift(x, z);
                float pool = Wilds.PoolDepth(x, z);
                if (pool > 0f) h = Mathf.Lerp(h, WorldLayout.WaterLevel - 1.7f, pool);
                h = GregsRockHeight(h, x, z);
            }
            float pd = Vector2.Distance(new Vector2(x, z), Wilds.HollowPond);
            if (pd < Wilds.HollowPondRadius + 8f)
                h = Mathf.Lerp(h, WorldLayout.WaterLevel - 1.4f, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Wilds.HollowPondRadius - 5f, Wilds.HollowPondRadius + 8f, pd)));
            // (The ford's gravel bar is gone since 12-14: the river is deep and the Ford has a bridge.)
            if (computingBench) return h;
            EnsureBench();
            // A level shoulder for the waystation.
            float wd = Vector2.Distance(new Vector2(x, z), Wilds.Waystation);
            if (wd < 12f) h = Mathf.Lerp(h, wayH, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6f, 12f, wd)));

            float d = Wilds.TrailDistance(x, z, out int t, out float along);
            if (t < 0 || d > 8f) return h;
            Wilds.Trail tr = Wilds.Trails[t];
            if (tr.bench && along > benchStart)
            {
                // A bench cut into the slope at a steady grade: cut on the uphill side, built up below.
                float target = Mathf.Lerp(benchH0, benchH1, Mathf.InverseLerp(benchStart, tr.Length, along)) - 0.1f;
                float w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Wilds.TrailWidth * 0.5f + 0.6f, 7.5f, d));
                return Mathf.Lerp(h, target, w);
            }
            // Elsewhere a worn tread, a hand's depth below the forest floor (not in the water).
            if (WorldLayout.ShoreDistance(x, z) > 28f) h -= 0.28f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.4f, 4.2f, d)));
            return h;
        }

        static void EnsureBench()
        {
            if (benchReady) return;
            computingBench = true;
            Wilds.Trail hill = null;
            foreach (var t in Wilds.Trails) if (t.bench) hill = t;
            benchStart = 0f;
            for (int i = 0; i < hill.pts.Length; i++)
                if (Wilds.HillLift(hill.pts[i].x, hill.pts[i].y) > 3f) { benchStart = hill.along[i]; benchH0 = Height(hill.pts[i].x, hill.pts[i].y); break; }
            Vector2 end = hill.pts[hill.pts.Length - 1];
            benchH1 = Height(end.x, end.y);
            wayH = Height(Wilds.Waystation.x, Wilds.Waystation.y);
            computingBench = false;
            benchReady = true;
            Debug.Log($"[WaterRoad] Watch Hill trail: {hill.Length:0} m, climbing {benchH0:0.0} -> {benchH1:0.0} m from {benchStart:0} m along");
        }

        /// <summary>Paint weight of the woodland trails (and the cut bank on the hill).</summary>
        static float WildsPath(float x, float z)
        {
            float d = Wilds.TrailDistance(x, z, out int t, out _);
            if (t < 0) return 0f;
            float tread = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.4f, 2.7f, d));
            tread *= 0.7f + 0.3f * Mathf.PerlinNoise(x * 0.3f, z * 0.3f);
            if (Wilds.Trails[t].bench) tread = Mathf.Max(tread, 0.6f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, 7.5f, d))));
            return tread;
        }

        // ---- Prototypes ----

        struct WoodKit
        {
            public List<GameObject> conifer, deep, broad, canopy, fern;
            // From the nature pack only (null with the procedural kit).
            public List<GameObject> old, dead, floor, grass, rocks, bush;
            public GameObject cairn, glowMoss;
            // The forest edge: stumps, fallen logs and snags (procedural, always there), and the pack's
            // dry kinds (null with the procedural kit): dead trees, scrub pines and twisted scrub, a
            // drier broadleaf, dry bushes and dry grass.
            public List<GameObject> stumps, logs, snags;
            public List<GameObject> dryDead, scrubPine, scrub, dryBroad, dryBush, dryGrass;
        }

        static GameObject SaveMeshObject(string name, ProcMesh pm, Material[] mats, Transform parent, out Mesh mesh)
        {
            string meshPath = $"{Dir}/Meshes/{name}.asset";
            mesh = pm.ToMesh(name);
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing != null) { EditorUtility.CopySerialized(mesh, existing); mesh = existing; }
            else AssetDatabase.CreateAsset(mesh, meshPath);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            return go;
        }

        /// <summary>A tree prefab with a near and a far mesh (LODGroup, culled in the fog), a trunk collider only.</summary>
        static GameObject LodPrefab(string name, ProcMesh hi, ProcMesh lo, Material[] mats, float trunk, float height, float cull = 0.03f)
        {
            var root = new GameObject(name);
            var near = SaveMeshObject(name + "_LOD0", hi, mats, root.transform, out _);
            var far = SaveMeshObject(name + "_LOD1", lo, mats, root.transform, out _);
            far.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var lg = root.AddComponent<LODGroup>();
            lg.SetLODs(new[] { new LOD(0.14f, new Renderer[] { near.GetComponent<Renderer>() }), new LOD(cull, new Renderer[] { far.GetComponent<Renderer>() }) });
            lg.fadeMode = LODFadeMode.None;
            lg.RecalculateBounds();
            if (trunk > 0f)
            {
                var cap = root.AddComponent<CapsuleCollider>();
                cap.radius = trunk; cap.height = height; cap.center = new Vector3(0, height / 2f, 0);
            }
            foreach (var g in new[] { root, near, far })
            {
                g.isStatic = true;
                GameObjectUtility.SetStaticEditorFlags(g, GameObjectUtility.GetStaticEditorFlags(g) & ~StaticEditorFlags.BatchingStatic);
            }
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{Dir}/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        static WoodKit MakeWoodKit()
        {
            Material bark = Mat("TreeBark", Bark, 0.1f), leaves = Mat("TreeLeaves", Moss, 0.1f), needles = Mat("TreeNeedles", DeepPine, 0.08f);
            Material deepNeedles = Mat("TreeNeedlesDeep", Color.Lerp(DeepPine, Basalt, 0.35f), 0.06f);
            Material canopyLeaves = Mat("TreeLeavesHigh", Color.Lerp(Moss, DeepPine, 0.3f), 0.1f);
            Material fern = Mat("Fern", Color.Lerp(Moss, Sage, 0.25f), 0.08f);
            Material stone = Mat("Stone", StoneGrey, 0.15f);
            var kit = new WoodKit { conifer = new List<GameObject>(), deep = new List<GameObject>(), broad = new List<GameObject>(), canopy = new List<GameObject>(), fern = new List<GameObject>() };
            for (int v = 0; v < 3; v++)
            {
                float h = 9f + v * 2.5f;
                var hi = new ProcMesh(Seed + 1100 + v, 2);
                var lo = new ProcMesh(Seed + 1100 + v, 2);
                hi.Frustum(0, Vector3.zero, 0.32f, 0.2f, h * 0.35f, 6, 0.1f);
                lo.Frustum(0, Vector3.zero, 0.32f, 0.2f, h * 0.35f, 4, 0f, false);
                for (int k = 0; k < 4; k++) hi.Frustum(1, new Vector3(0, h * 0.22f + k * h * 0.19f, 0), 2.6f - k * 0.55f, 0f, h * 0.32f, 7, 0.12f);
                lo.Frustum(1, new Vector3(0, h * 0.22f, 0), 2.6f, 0f, h * 0.78f, 5, 0f, false);
                kit.conifer.Add(LodPrefab($"WoodConifer{v}", hi, lo, new[] { bark, needles }, 0.35f, h));
            }
            for (int v = 0; v < 2; v++)
            {
                float h = 14f + v * 2.5f;
                var hi = new ProcMesh(Seed + 1150 + v, 2);
                var lo = new ProcMesh(Seed + 1150 + v, 2);
                hi.Frustum(0, Vector3.zero, 0.42f, 0.24f, h * 0.45f, 6, 0.1f);
                lo.Frustum(0, Vector3.zero, 0.42f, 0.24f, h * 0.45f, 4, 0f, false);
                for (int k = 0; k < 5; k++) hi.Frustum(1, new Vector3(0, h * 0.25f + k * h * 0.15f, 0), 2.9f - k * 0.5f, 0f, h * 0.3f, 7, 0.12f);
                lo.Frustum(1, new Vector3(0, h * 0.25f, 0), 2.9f, 0f, h * 0.75f, 5, 0f, false);
                kit.deep.Add(LodPrefab($"DeepConifer{v}", hi, lo, new[] { bark, deepNeedles }, 0.42f, h));
            }
            for (int v = 0; v < 3; v++)
            {
                float hb = 7f + v * 1.6f;
                var hi = new ProcMesh(Seed + 1200 + v, 2);
                var lo = new ProcMesh(Seed + 1200 + v, 2);
                hi.Frustum(0, Vector3.zero, 0.38f, 0.26f, hb * 0.55f, 6, 0.12f);
                lo.Frustum(0, Vector3.zero, 0.38f, 0.26f, hb * 0.55f, 4, 0f, false);
                hi.Blob(1, new Vector3(0, hb * 0.68f, 0), new Vector3(5f + v, 4.2f + v * 0.5f, 5f + v), 0.22f);
                hi.Blob(1, new Vector3(1.2f, hb * 0.6f, 0.6f), new Vector3(3.2f, 2.8f, 3.2f), 0.25f);
                lo.Blob(1, new Vector3(0.3f, hb * 0.66f, 0.2f), new Vector3(5.6f + v, 4.6f + v * 0.5f, 5.4f + v), 0.15f);
                kit.broad.Add(LodPrefab($"WoodBroadleaf{v}", hi, lo, new[] { bark, leaves }, 0.4f, hb));
            }
            // High-crowned trees for the trail sides: a long bare trunk and a wide crown that meets its
            // neighbour's over the path, so walking a trail is walking under a roof.
            for (int v = 0; v < 3; v++)
            {
                float trunkH = 9f + v * 1.2f;
                var hi = new ProcMesh(Seed + 1250 + v, 2);
                var lo = new ProcMesh(Seed + 1250 + v, 2);
                hi.Frustum(0, Vector3.zero, 0.42f, 0.26f, trunkH + 1.5f, 6, 0.12f);
                lo.Frustum(0, Vector3.zero, 0.42f, 0.26f, trunkH + 1.5f, 4, 0f, false);
                hi.Blob(1, new Vector3(0, trunkH + 2.2f, 0), new Vector3(8f, 3.8f, 8f), 0.2f);
                hi.Blob(1, new Vector3(2.2f, trunkH + 1.4f, 1f), new Vector3(5f, 2.8f, 5f), 0.25f);
                hi.Blob(1, new Vector3(-1.8f, trunkH + 1.6f, -1.6f), new Vector3(5f, 2.6f, 5f), 0.25f);
                lo.Blob(1, new Vector3(0, trunkH + 2f, 0), new Vector3(9.5f, 4.2f, 9.5f), 0.15f);
                kit.canopy.Add(LodPrefab($"CanopyTree{v}", hi, lo, new[] { bark, canopyLeaves }, 0.42f, trunkH));
            }
            for (int v = 0; v < 2; v++)
            {
                var pf = new ProcMesh(Seed + 1300 + v, 1);
                int fronds = 6 + v;
                for (int k = 0; k < fronds; k++)
                {
                    float a = k * Mathf.PI * 2f / fronds;
                    Vector3 dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    bool alongX = Mathf.Abs(dir.x) > Mathf.Abs(dir.z);
                    pf.Blob(0, dir * 0.45f + Vector3.up * (0.28f + (k % 2) * 0.08f), alongX ? new Vector3(0.95f, 0.1f, 0.3f) : new Vector3(0.3f, 0.1f, 0.95f), 0.25f);
                }
                kit.fern.Add(Prefab($"Fern{v}", pf, new[] { fern }, 0f, 0f));
            }
            var pc = new ProcMesh(Seed + 1350, 1);
            pc.Blob(0, new Vector3(0, 0.22f, 0), new Vector3(1.1f, 0.45f, 0.9f), 0.2f);
            pc.Blob(0, new Vector3(0.05f, 0.58f, 0), new Vector3(0.8f, 0.36f, 0.7f), 0.2f);
            pc.Blob(0, new Vector3(-0.03f, 0.86f, 0.02f), new Vector3(0.55f, 0.3f, 0.5f), 0.2f);
            pc.Blob(0, new Vector3(0, 1.08f, 0), new Vector3(0.32f, 0.24f, 0.3f), 0.2f);
            kit.cairn = Prefab("Cairn", pc, new[] { stone }, 0f, 0f);
            var pm = new ProcMesh(Seed + 1360, 1);
            for (int k = 0; k < 5; k++)
            {
                float a = k * 1.3f;
                pm.Blob(0, new Vector3(Mathf.Cos(a) * 0.7f, 0.05f, Mathf.Sin(a) * 0.7f), new Vector3(1.1f, 0.16f, 0.9f), 0.3f);
            }
            kit.glowMoss = Prefab("GlowMoss", pm, new[] { Emissive("Glow Moss", Color.Lerp(SignalCyan, Moss, 0.6f), 0.5f) }, 0f, 0f);
            MakeDeadwood(ref kit);
            DressWithNature(ref kit);
            return kit;
        }

        /// <summary>Weathered wood for the forest edge: grey bark gone a little ochre in the sun.</summary>
        static void MakeDeadwood(ref WoodKit kit)
        {
            Material wood = Mat("Deadwood", Color.Lerp(Color.Lerp(Bark, StoneGrey, 0.45f), Ochre, 0.15f), 0.08f);
            Material heart = Mat("Deadwood Heart", Color.Lerp(Ochre, Bark, 0.35f), 0.05f);
            kit.stumps = new List<GameObject>(); kit.logs = new List<GameObject>(); kit.snags = new List<GameObject>();
            for (int v = 0; v < 3; v++)
            {
                // A stump: a short broken trunk, a flare of roots, the pale cut on top.
                var ps = new ProcMesh(Seed + 1400 + v, 2);
                float r = 0.42f + v * 0.1f, h = 0.45f + v * 0.22f;
                ps.Frustum(0, Vector3.zero, r * 1.15f, r * 0.9f, h, 7, 0.14f, false);
                ps.Frustum(1, new Vector3(0, h - 0.02f, 0), r * 0.9f, r * 0.5f, 0.12f + v * 0.05f, 7, 0.3f);
                for (int k = 0; k < 4; k++)
                {
                    float a = k * 1.57f + v * 0.7f;
                    var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    ps.Limb(0, dir * r * 0.55f + Vector3.up * 0.25f, dir * (r + 0.38f) + Vector3.down * 0.1f, 0.2f, 0.07f, 5, 0.15f);
                }
                kit.stumps.Add(Prefab($"Stump{v}", ps, new[] { wood, heart }, r * 0.9f, 1f));

                // A fallen log: a long trunk on its side with a few snapped branches and the root plate up.
                var pl = new ProcMesh(Seed + 1420 + v, 2);
                float len = 4.5f + v * 1.6f, lr = 0.3f + v * 0.07f;
                var a0 = new Vector3(-len / 2f, lr * 0.85f, 0);
                var a1 = new Vector3(len / 2f, lr * 0.7f, 0);
                pl.Limb(0, a0, a1, lr, lr * 0.7f, 7, 0.08f);
                pl.Blob(0, a0 + new Vector3(-0.15f, 0.25f, 0), new Vector3(0.45f, lr * 4.2f, lr * 4f), 0.3f);   // the torn-up root plate
                pl.Limb(1, a1 - new Vector3(0.01f, 0, 0), a1 + new Vector3(0.05f, 0, 0), lr * 0.66f, lr * 0.5f, 7, 0.15f);   // the pale snapped end
                for (int k = 0; k < 2 + v; k++)
                {
                    float t = 0.25f + 0.22f * k;
                    var at = Vector3.Lerp(a0, a1, t);
                    float side = (k % 2 == 0) ? 1f : -1f;
                    pl.Limb(0, at, at + new Vector3(0.5f, 0.45f + 0.2f * k, side * 0.6f), 0.09f, 0.03f, 5, 0.1f);
                }
                kit.logs.Add(Prefab($"Log{v}", pl, new[] { wood, heart }, -1f, 0f));

                // A snag: a dead trunk standing, the top snapped off, a couple of bare stubs.
                var pn = new ProcMesh(Seed + 1440 + v, 1);
                float sh = 5f + v * 1.6f;
                pn.Frustum(0, Vector3.zero, 0.42f, 0.2f, sh, 7, 0.12f);
                pn.Frustum(0, new Vector3(0.05f, sh - 0.05f, 0), 0.2f, 0f, 0.8f + v * 0.3f, 5, 0.35f, false);
                for (int k = 0; k < 2 + (v % 2); k++)
                {
                    float y = sh * (0.45f + 0.17f * k), a = k * 2.3f + v;
                    var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    pn.Limb(0, new Vector3(0, y, 0) + dir * 0.15f, new Vector3(0, y + 0.6f + 0.3f * k, 0) + dir * (1.1f - 0.2f * k), 0.1f, 0.03f, 5, 0.1f);
                }
                kit.snags.Add(Prefab($"Snag{v}", pn, new[] { wood }, 0.34f, sh));
            }
        }

        static GameObject Pick(List<GameObject> l, System.Random rng) => l[rng.Next(l.Count)];
        static GameObject Pick(List<GameObject> l, float u) => l[Mathf.Min(l.Count - 1, (int)(u * l.Count))];
        static List<GameObject> Or(List<GameObject> a, List<GameObject> b) => a != null && a.Count > 0 ? a : b;

        /// <summary>A repeatable random number for a spot (new edge decisions do not disturb the woods' own stream).</summary>
        static float Hash(float x, float z, int k)
        {
            uint h = (uint)(Mathf.FloorToInt(x * 37f) * 374761393 + Mathf.FloorToInt(z * 37f) * 668265263 + k * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777216f;
        }

        /// <summary>A primitive part you cannot walk through (Part leaves colliders off).</summary>
        static GameObject Solid(GameObject g)
        {
            var mf = g.GetComponent<MeshFilter>();
            string m = mf != null && mf.sharedMesh != null ? mf.sharedMesh.name : "";
            if (m.StartsWith("Cylinder") || m.StartsWith("Capsule")) g.AddComponent<CapsuleCollider>();
            else if (m.StartsWith("Sphere")) g.AddComponent<SphereCollider>();
            else g.AddComponent<BoxCollider>();
            g.isStatic = true;
            return g;
        }

        static GameObject Place(GameObject proto, Transform root, Vector3 p, float yaw, float scale)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(proto, root);
            go.transform.SetPositionAndRotation(p, Quaternion.Euler(0, yaw, 0));
            go.transform.localScale = Vector3.one * scale;
            return go;
        }

        // ---- The woods: tree density instead of an even scatter ----

        const float TreeSpacing = 3.0f;      // no two trunks closer than this
        const float TreeAccept = 0.42f;      // overall density knob (the target is 10 to 15 thousand trees)

        static void ScatterWoods(Terrain terrain, WoodKit kit)
        {
            var root = new GameObject("Woods").transform;
            var rng = new System.Random(Seed + 1977);
            float R() => (float)rng.NextDouble();
            var grid = new Dictionary<long, List<Vector2>>();
            long Key(int a, int b) => ((long)a << 32) ^ (uint)b;
            bool Crowded(Vector2 p)
            {
                int cx = Mathf.FloorToInt(p.x / TreeSpacing), cz = Mathf.FloorToInt(p.y / TreeSpacing);
                for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                        if (grid.TryGetValue(Key(cx + dx, cz + dz), out var l))
                            foreach (var q in l) if ((q - p).sqrMagnitude < TreeSpacing * TreeSpacing) return true;
                return false;
            }
            void Add(Vector2 p)
            {
                long k = Key(Mathf.FloorToInt(p.x / TreeSpacing), Mathf.FloorToInt(p.y / TreeSpacing));
                if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<Vector2>();
                l.Add(p);
            }
            Wilds.Glade perfect = Wilds.FindGlade("glade_perfect");
            int trees = 0, ferns = 0, gridTrees = 0, plants = 0, rocks = 0;

            // The Too-Perfect Glade: a ring of one tree, repeated on an exact grid.
            for (float gx = perfect.c.x - 78f; gx <= perfect.c.x + 78f; gx += 6f)
                for (float gz = perfect.c.y - 78f; gz <= perfect.c.y + 78f; gz += 6f)
                {
                    float m = Vector2.Distance(new Vector2(gx, gz), perfect.c);
                    if (m < perfect.r + 2f || m > perfect.r + 30f) continue;
                    if (Wilds.TrailDistance(gx, gz) < 3.2f || Excluded(gx, gz)) continue;
                    var p = new Vector3(gx, 0, gz); p.y = terrain.SampleHeight(p);
                    Place(kit.broad[1], root, p - Vector3.up * 0.15f, 0f, 1f);
                    Add(new Vector2(gx, gz));
                    gridTrees++;
                }

            // The meadow's cells still run through all the dice below, and only the planting is skipped, so the woods
            // east of it come out exactly as they were before the meadow (12-22).
            void Plant(GameObject proto, Transform at, Vector3 p, float yaw, float scale)
            {
                if (!MeadowCuts(p.x, p.z)) Place(proto, at, p, yaw, scale);
            }

            const float step = 2.6f;
            int edgeTrees = 0, deadwood = 0, scrubs = 0, tufts = 0;
            Vector3 camp = CampSpot(0), grassStone = MonolithSpot(3);
            for (float x = WorldLayout.WallInset - 10f; x < WorldLayout.ForestEnd + Wilds.BandHalf + 220f; x += step)
                for (float z = WorldLayout.WallInset - 10f; z < WorldLayout.SizeZ - WorldLayout.WallInset + 10f; z += step)
                {
                    float px = x + R() * step, pz = z + R() * step;
                    float roll = R(), pick = R(), sc = R(), yaw = R() * 360f;
                    float open = Wilds.Openness(px, pz), foot = Wilds.MountainFoot(px, pz);
                    bool grove = open > 0.5f && Grove(px, pz);
                    if ((open > 0.985f && !grove) || Excluded(px, pz)) continue;
                    if (Vector2.Distance(new Vector2(px, pz), perfect.c) < perfect.r + 32f) continue;
                    if (PathWeight(px, pz) > 0.05f) continue;
                    float dens = Wilds.ZoneDensity(px, pz);
                    if (dens <= 0f) continue;
                    float dt = Wilds.TrailDistance(px, pz);
                    if (dt < 2.5f) continue;
                    bool openSide = open > 0.3f;
                    if (dt < 4.6f && !openSide) dens = Mathf.Max(dens, 0.95f);   // the walls either side of a trail (not once the trees thin)
                    float glade = Wilds.GladeAmount(px, pz, out _);
                    if (glade > 0.5f) { if (roll > 0.008f) continue; dens = 1f; }   // the odd lone tree in a clearing
                    else if (glade > 0.02f) dens = Mathf.Max(dens, 0.9f);   // a thick rim round it
                    if (Wilds.InSightline(px, pz)) dens *= 0.12f;
                    if (Wilds.HillLift(px, pz) > 2f) dens *= 0.05f;
                    dens *= 0.6f + Mathf.PerlinNoise(px * 0.02f + 70f, pz * 0.02f + 30f) * 0.7f;
                    // The edge of the woods: clumps and tongues of trees reaching into the grass, thinning to
                    // nothing, with the odd grove standing out on its own.
                    if (open > 0.001f) dens *= EdgeKeep(px, pz, open);
                    if (grove) dens = Mathf.Max(dens, 0.7f);
                    if (foot > 0.02f) dens *= FootKeep(px, pz, foot);
                    // Kept clear once the trees thin: the views of Watch Hill, the bank path's verge, the trail
                    // sides, Raider Camp 1 and the Grass Stone.
                    if (open > 0.12f)
                    {
                        if (Wilds.InHillView(px, pz)) dens = 0f;
                        if (Mathf.Abs(pz - (WorldLayout.RiverZ(px) + 24f)) < 8f) dens = 0f;
                        if (openSide && dt < 5f) dens = 0f;
                        if (Vector2.Distance(new Vector2(px, pz), new Vector2(camp.x, camp.z)) < 38f) dens = 0f;
                        if (Vector2.Distance(new Vector2(px, pz), new Vector2(grassStone.x, grassStone.z)) < 28f) dens = 0f;
                    }
                    var p = new Vector3(px, 0, pz);
                    bool tree = roll < dens * TreeAccept && !Crowded(new Vector2(px, pz));
                    if (!tree)
                    {
                        float under = R();
                        p.y = terrain.SampleHeight(p);
                        if (p.y < WorldLayout.WaterLevel + 0.4f) continue;
                        float dry = Mathf.Max(open, foot * 0.6f);
                        if (dry > 0.06f && glade < 0.3f && dt > 3.2f && WorldLayout.ShoreDistance(px, pz) > 19f)
                        {
                            // Where the woods give out: deadwood, dry bushes and scrub, straw grass, stones.
                            float band = 4f * open * (1f - open);
                            float pDead = 0.014f * Mathf.Max(band, foot * 0.8f);
                            float pBush = 0.045f * dry * (1f - 0.5f * open);
                            float pGrass = 0.09f * open;
                            float pRock = 0.0035f * dry;
                            float u = Hash(px, pz, 1), v = Hash(px, pz, 2);
                            bool nearCamp = Vector2.Distance(new Vector2(px, pz), new Vector2(camp.x, camp.z)) < 20f;
                            if (u < pDead && !nearCamp && dt > 4.5f)
                            {
                                if (v < 0.42f) Plant(Pick(kit.logs, Hash(px, pz, 3)), root, p - Vector3.up * 0.12f, yaw, 0.85f + sc * 0.35f);
                                else if (v < 0.78f || dt < 6f) Plant(Pick(kit.stumps, Hash(px, pz, 3)), root, p - Vector3.up * 0.08f, yaw, 0.8f + sc * 0.5f);
                                else Plant(Pick(kit.snags, Hash(px, pz, 3)), root, p - Vector3.up * 0.15f, yaw, 0.8f + sc * 0.35f);
                                deadwood++;
                                continue;
                            }
                            u -= pDead;
                            var bushes = Or(kit.dryBush, kit.bush);
                            if (u < pBush && bushes != null)
                            { Plant(Pick(bushes, v), root, p - Vector3.up * 0.1f, yaw, 0.55f + sc * 0.55f); scrubs++; continue; }
                            u -= pBush;
                            var grasses = Or(kit.dryGrass, kit.grass);
                            if (u < pGrass && grasses != null)
                            { Plant(Pick(grasses, v), root, p - Vector3.up * 0.04f, yaw, 0.8f + sc * 0.6f); tufts++; continue; }
                            u -= pGrass;
                            if (u < pRock && kit.rocks != null)
                            { Plant(Pick(kit.rocks, v), root, p - Vector3.up * (0.3f + sc * 0.3f), yaw, 0.5f + sc * 0.8f); rocks++; continue; }
                            if (open > 0.45f) continue;   // no ferns and mushrooms out in the dry
                        }
                        // The forest floor: a fern now and then, more the deeper you go.
                        if (roll > 0.985f - 0.02f * Wilds.Canopy(px, pz) && dt > 5f && glade < 0.3f)
                        { Plant(Pick(kit.fern, rng), root, p - Vector3.up * 0.05f, yaw, 0.8f + sc * 0.7f); ferns++; }
                        else if (kit.grass != null && glade > 0.45f && under < 0.16f)
                        { Plant(Pick(kit.grass, rng), root, p - Vector3.up * 0.04f, yaw, 0.8f + sc * 0.6f); plants++; }
                        else if (kit.floor != null && glade < 0.3f && dt > 3.5f && under < 0.012f + 0.012f * Wilds.Canopy(px, pz))
                        { Plant(Pick(kit.floor, rng), root, p - Vector3.up * 0.03f, yaw, 0.8f + sc * 0.6f); plants++; }
                        else if (kit.rocks != null && glade < 0.3f && dt > 4f && under > 0.996f)
                        { Plant(Pick(kit.rocks, rng), root, p - Vector3.up * (0.3f + sc * 0.3f), yaw, 0.6f + sc * 0.9f); rocks++; }
                        continue;
                    }
                    p.y = terrain.SampleHeight(p);
                    if (p.y < WorldLayout.WaterLevel + 0.4f) continue;
                    if (terrain.terrainData.GetSteepness(px / WorldLayout.SizeX, pz / WorldLayout.SizeZ) > 34f) continue;
                    GameObject proto;
                    float scale = 0.85f + sc * 0.4f;
                    float edgeness = Mathf.Max(open * 1.4f, foot * 0.7f);
                    if (Hash(px, pz, 4) < edgeness)
                    {
                        proto = EdgeTree(kit, px, pz, Mathf.Max(open, foot * 0.7f), foot > open, sc, out scale);
                        edgeTrees++;
                    }
                    else
                    {
                        Wilds.Zone zone = Wilds.ZoneAt(px, pz);
                        if (dt < 7.5f && pick < 0.75f) proto = Pick(kit.canopy, rng);
                        else if (zone == Wilds.Zone.Deep)
                        {
                            scale = 0.95f + sc * 0.4f;
                            if (kit.old != null && pick > 0.95f && dt > 9f) { proto = Pick(kit.old, rng); scale = 0.9f + sc * 0.3f; }
                            else if (kit.dead != null && pick > 0.91f) proto = Pick(kit.dead, rng);
                            else proto = pick < 0.7f ? Pick(kit.deep, rng) : Pick(kit.canopy, rng);
                        }
                        else if (zone == Wilds.Zone.Wood)
                        {
                            if (kit.dead != null && pick > 0.97f) proto = Pick(kit.dead, rng);
                            else proto = pick < 0.45f ? Pick(kit.conifer, rng) : Pick(kit.broad, rng);
                        }
                        else proto = pick < 0.25f ? Pick(kit.conifer, rng) : Pick(kit.broad, rng);
                    }
                    Plant(proto, root, p - Vector3.up * 0.15f, yaw, scale);
                    Add(new Vector2(px, pz));
                    trees++;
                }

            // Understory along the trails: ferns and the odd shrub at the edges, never on the tread.
            foreach (var t in Wilds.Trails)
            {
                if (t.bench) continue;
                for (int i = 1; i < t.pts.Length - 1; i++)
                {
                    if (R() > 0.42f) continue;
                    Vector2 dir = (t.pts[i + 1] - t.pts[i - 1]).normalized;
                    Vector2 side = new Vector2(-dir.y, dir.x) * (R() < 0.5f ? -1f : 1f);
                    Vector2 q = t.pts[i] + side * (2.5f + R() * 1.6f) + dir * (R() - 0.5f);
                    if (Wilds.TrailDistance(q.x, q.y) < 2.4f || Wilds.GladeAmount(q.x, q.y, out _) > 0.6f || Excluded(q.x, q.y)) continue;
                    if (WorldLayout.ShoreDistance(q.x, q.y) < 20f) continue;
                    var p = new Vector3(q.x, 0, q.y); p.y = terrain.SampleHeight(p);
                    if (p.y < WorldLayout.WaterLevel + 0.4f) continue;
                    if (kit.bush != null && R() < 0.3f) Plant(Pick(kit.bush, rng), root, p - Vector3.up * 0.1f, R() * 360f, 0.8f + R() * 0.5f);
                    else Plant(Pick(kit.fern, rng), root, p - Vector3.up * 0.05f, R() * 360f, 0.9f + R() * 0.7f);
                    ferns++;
                }
            }
            Debug.Log($"[WaterRoad] woods: {trees} trees by density, {gridTrees} in the too-perfect grid, {ferns} ferns, {plants} floor plants and grasses, {rocks} rocks");
            Debug.Log($"[WaterRoad] forest edge: {edgeTrees} edge trees, {deadwood} stumps/logs/snags, {scrubs} dry bushes, {tufts} dry grass tufts");
        }

        /// <summary>How much of the woods' density survives at this openness: clumps and long tongues
        /// (stretched east-west, so they reach out into the grass) hold on while the rest thins away.</summary>
        static float EdgeKeep(float x, float z, float open)
        {
            float clump = Mathf.PerlinNoise(x * 0.035f + 311f, z * 0.035f + 97f);
            float tongue = Mathf.PerlinNoise(x * 0.010f + 5.3f, z * 0.045f + 41.7f) * 1.05f;
            float keep = Mathf.Max(clump, tongue);
            return Mathf.SmoothStep(0f, 1f, (keep - open * 1.05f + 0.3f) / 0.25f) * (1f - 0.3f * open);
        }

        /// <summary>A lone grove out past the tree line.</summary>
        static bool Grove(float x, float z)
        {
            if (x > WorldLayout.ForestEnd + Wilds.BandHalf + 210f) return false;
            if (WorldLayout.ShoreDistance(x, z) < 30f || Wilds.MountainFoot(x, z) > 0.5f) return false;
            return Mathf.PerlinNoise(x * 0.05f + 77f, z * 0.05f + 19f) > 0.78f;
        }

        /// <summary>The lighter version at the mountain foot: the woods break up into stands among the scree.</summary>
        static float FootKeep(float x, float z, float foot)
        {
            float clump = Mathf.PerlinNoise(x * 0.04f + 5f, z * 0.04f + 123f);
            return Mathf.SmoothStep(0f, 1f, (clump - foot * 0.8f + 0.35f) / 0.3f) * (1f - 0.25f * foot);
        }

        /// <summary>A tree for the thinning edge: dead and scrubby, a few lone pines, fewer broadleaves.</summary>
        static GameObject EdgeTree(WoodKit kit, float x, float z, float dry, bool mountain, float sc, out float scale)
        {
            float q = Hash(x, z, 5), u = Hash(x, z, 6);
            float pDead = 0.1f + 0.22f * dry;
            float pPine = mountain ? 0.45f : 0.28f;
            float pScrub = 0.3f;
            if (q < pDead)
            {
                if (u < 0.3f) { scale = 0.85f + sc * 0.35f; return Pick(kit.snags, u / 0.3f); }
                scale = 0.65f + sc * 0.35f;
                return Pick(Or(kit.dryDead, Or(kit.dead, kit.snags)), u);
            }
            q -= pDead;
            if (q < pPine)
            {
                // Lone pines: a scrubby one, now and then a proper tall one standing alone.
                if (u < 0.2f || mountain) { scale = 0.75f + sc * 0.35f; return Pick(kit.conifer, u); }
                scale = 0.6f + sc * 0.4f;
                return Pick(Or(kit.scrubPine, kit.conifer), u);
            }
            q -= pPine;
            if (q < pScrub && kit.scrub != null) { scale = 0.75f + sc * 0.4f; return Pick(kit.scrub, u); }
            scale = 0.6f + sc * 0.3f;
            return Pick(Or(kit.dryBroad, kit.broad), u);
        }

        // ---- Set pieces in the woods and on the hill ----

        static void WildsExclusions()
        {
            exclusions.Add((Wilds.BoneTree, 9f));
            exclusions.Add((Wilds.Mast, 6f));
            exclusions.Add((Wilds.HillTop, 16f));
            exclusions.Add((Wilds.Waystation, 9f));
            foreach (var o in Outcrops) exclusions.Add((o, 14f));
            // Keep the bridge ends clear of trees and rocks.
            foreach (float bx in Wilds.PlankBridgeX)
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 e = WorldLayout.OnBank(bx, side * 24f);
                    exclusions.Add((new Vector2(e.x, e.z), 8f));
                }
        }

        static readonly Vector2[] Outcrops =
        {
            new Vector2(1180f, 560f), new Vector2(1300f, 200f), new Vector2(1540f, 650f), new Vector2(1566f, 418f),
            new Vector2(1720f, 230f), new Vector2(1830f, 565f), new Vector2(1650f, 140f),
        };

        static Vector3 Ground(Terrain terrain, Vector2 p) => new Vector3(p.x, terrain.SampleHeight(new Vector3(p.x, 0, p.y)), p.y);

        static void BuildWilds(Terrain terrain, WoodKit kit)
        {
            var root = new GameObject("Wilds").transform;
            var spawners = GameObject.Find("Spawners")?.transform ?? root;
            var rng = new System.Random(Seed + 1500);
            float R() => (float)rng.NextDouble();
            Material stone = Mat("Stone", StoneGrey, 0.15f), rock = Mat("Rock", StoneGrey, 0.2f), wood = Mat("Bark", Bark, 0.1f);
            Material basalt = Mat("Basalt", Basalt, 0.55f), charcoal = Mat("Charcoal", Hex(0x1E1C1A), 0.05f);
            Material bone = Mat("Bone Wood", Color.Lerp(FogWhite, StoneGrey, 0.18f), 0.12f);
            Material cyan = Emissive("Beacon Glow", SignalCyan, 3f);

            // ---- Cairns: every 40 to 60 m along a trail, and at each end and turn ----
            int cairns = 0;
            foreach (var t in Wilds.Trails)
            {
                float next = 8f;
                for (int i = 1; i < t.pts.Length - 1; i++)
                {
                    bool turn = false;
                    if (t.bench && i > 6 && i < t.pts.Length - 7)
                    {
                        Vector2 a = t.pts[i] - t.pts[i - 6], b = t.pts[i + 6] - t.pts[i];
                        turn = Vector2.Angle(a, b) > 70f && t.along[i] > next - 30f;
                    }
                    if (t.along[i] < next && !turn) continue;
                    next = t.along[i] + 40f + R() * 20f;
                    Vector2 dir = (t.pts[i + 1] - t.pts[i - 1]).normalized;
                    Vector2 q = t.pts[i] + new Vector2(-dir.y, dir.x) * (Wilds.TrailWidth * 0.5f + 0.9f);
                    if (WorldLayout.ShoreDistance(q.x, q.y) < 16f) continue;
                    var p = Ground(terrain, q);
                    if (p.y < WorldLayout.WaterLevel + 0.2f) continue;
                    var c = Place(kit.cairn, root, p - Vector3.up * 0.05f, R() * 360f, 0.8f + R() * 0.35f);
                    c.name = "Cairn";
                    cairns++;
                    if (turn) next = t.along[i] + 25f;
                }
            }

            // ---- The Ford's bridge and the other plank bridges (WorldBuilder.Bridges.cs) ----
            BuildPlankBridges(terrain, root);
            AddWorldMarker(new GameObject("Marker ford"), "ford", "the ford", 10f).transform.position = WorldLayout.OnBank(Wilds.FordX, 0f);

            // ---- The log bridge back over the river from the south woods ----
            BuildBridge(terrain, root, wood);

            // ---- Clearings ----
            foreach (var g in Wilds.Glades) BuildGlade(terrain, root, spawners, g, kit, rng);

            // ---- The Bone Tree: a pale dead giant over the canopy, north of the den ----
            {
                Vector3 p = Ground(terrain, Wilds.BoneTree);
                var bt = new GameObject("The Bone Tree").transform;
                bt.SetParent(root);
                bt.position = p;
                var pm = new ProcMesh(Seed + 1600, 1);
                pm.Frustum(0, Vector3.down, 2.6f, 1.5f, 6f, 9, 0.15f);
                pm.Frustum(0, new Vector3(0, 5f, 0), 1.5f, 0.55f, 33f, 8, 0.1f);
                pm.Frustum(0, new Vector3(0.1f, 37.5f, 0), 0.55f, 0.08f, 8f, 6, 0.1f);
                var trunk = MeshObject("Bone Tree Trunk", pm, "BoneTree", new[] { bone }, bt);
                trunk.transform.localPosition = Vector3.zero;
                for (int k = 0; k < 9; k++)
                {
                    float a = k * 2.4f, y = 16f + k * 3f, len = 9f - k * 0.6f;
                    var br = Part(bt, PrimitiveType.Cylinder, new Vector3(Mathf.Cos(a) * len * 0.4f, y + len * 0.3f, Mathf.Sin(a) * len * 0.4f),
                        new Vector3(0.45f - k * 0.03f, len * 0.5f, 0.45f - k * 0.03f), bone);
                    br.transform.localRotation = Quaternion.LookRotation(new Vector3(Mathf.Cos(a), 0.7f, Mathf.Sin(a))) * Quaternion.Euler(90, 0, 0);
                }
                var col = bt.gameObject.AddComponent<CapsuleCollider>();
                col.radius = 2f; col.height = 20f; col.center = new Vector3(0, 10f, 0);
                bt.gameObject.isStatic = true;
                AddWorldMarker(bt.gameObject, "curio_bone_tree", "the Bone Tree", 16f);
            }

            // ---- The architect mast in the south woods ----
            Mast(terrain, root, "Architect Mast", Wilds.Mast, 34f, basalt, cyan, "curio_mast", "the mast");

            // ---- Watch Hill ----
            BuildHill(terrain, root, spawners, kit, stone, rock, wood, basalt, cyan, rng);

            // ---- Tors on the Plains: grey rock to break the long views ----
            for (int i = 0; i < Outcrops.Length; i++)
            {
                Vector3 c = Ground(terrain, Outcrops[i]);
                var pm = new ProcMesh(Seed + 1700 + i, 1);
                int n = 5 + i % 3;
                for (int k = 0; k < n; k++)
                {
                    float a = k * 2.2f + i, r = k == 0 ? 0f : 2.5f + (k % 3) * 2f;
                    float s = k == 0 ? 6.5f : 3.5f + (k % 2) * 1.5f;
                    pm.Blob(0, new Vector3(Mathf.Cos(a) * r, s * 0.35f + (k == 0 ? 1.5f : 0f), Mathf.Sin(a) * r), new Vector3(s, s * (k == 0 ? 1.4f : 0.9f), s * 0.85f), 0.3f);
                }
                if (i % 2 == 0) pm.Blob(0, new Vector3(0.6f, 9.2f, 0.3f), new Vector3(3f, 2.2f, 2.6f), 0.25f);   // a capstone
                var tor = MeshObject($"Tor {i + 1}", pm, $"Tor{i}", new[] { rock }, root);
                tor.transform.SetPositionAndRotation(c - Vector3.up * 0.6f, Quaternion.Euler(0, i * 47f, 0));
                tor.AddComponent<MeshCollider>().sharedMesh = tor.GetComponent<MeshFilter>().sharedMesh;
            }

            BuildMoodVolumes(root);
            Debug.Log($"[WaterRoad] wilds: {Wilds.Trails.Count} trails, {cairns} cairns, {Wilds.Glades.Length} clearings, Watch Hill, {Outcrops.Length} tors");
        }

        static void Mast(Terrain terrain, Transform root, string name, Vector2 at, float height, Material basalt, Material cyan, string marker, string markerName)
        {
            Vector3 p = Ground(terrain, at);
            var m = new GameObject(name).transform;
            m.SetParent(root);
            m.position = p;
            Solid(Part(m, PrimitiveType.Cube, new Vector3(0, height / 2f, 0), new Vector3(0.7f, height, 0.7f), basalt));
            Solid(Part(m, PrimitiveType.Cube, new Vector3(0, 0.6f, 0), new Vector3(2.2f, 1.2f, 2.2f), basalt));
            for (int k = 1; k < 4; k++)
            {
                var band = Part(m, PrimitiveType.Cube, new Vector3(0, height * k / 4f, 0), new Vector3(0.78f, 0.12f, 0.78f), cyan);
            }
            var top = Part(m, PrimitiveType.Sphere, new Vector3(0, height + 0.6f, 0), Vector3.one * 1.3f, cyan);
            var lightGo = new GameObject("Beacon Light");
            lightGo.transform.SetParent(m, false);
            lightGo.transform.localPosition = new Vector3(0, height + 1.5f, 0);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point; l.color = SignalCyan; l.range = 30f; l.intensity = 6f; l.shadows = LightShadows.None;
            var b = m.gameObject.AddComponent<Beacon>();
            b.lamp = l; b.glow = top.GetComponent<Renderer>(); b.color = SignalCyan;
            AddWorldMarker(m.gameObject, marker, markerName, 14f);
        }

        static void RestFireAt(Terrain terrain, Transform parent, Vector2 at)
        {
            Vector3 p = Ground(terrain, at);
            var f = new GameObject("Rest Fire");
            f.transform.SetParent(parent);
            f.transform.position = p;
            var pm = new ProcMesh(Seed + (int)at.x, 2);
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI * 2f / 8f;
                pm.Blob(0, new Vector3(Mathf.Cos(a) * 0.9f, 0.15f, Mathf.Sin(a) * 0.9f), new Vector3(0.45f, 0.32f, 0.45f), 0.25f);
            }
            pm.Frustum(1, Vector3.zero, 0.45f, 0f, 0.9f, 5, 0.15f);
            MeshObject("Rest Fire Mesh", pm, "RestFire", new[] { Mat("Stone", StoneGrey, 0.15f), Emissive("Fire", SunlitGold, 2.5f) }, f.transform);
            for (int k = 0; k < 2; k++)
            {
                var log = Part(f.transform, PrimitiveType.Cylinder, new Vector3(k == 0 ? 2.1f : -1.8f, 0.25f, k == 0 ? 0.4f : -1.2f), new Vector3(0.45f, 1.1f, 0.45f), Mat("Bark", Bark, 0.1f));
                log.transform.localRotation = Quaternion.Euler(90, k * 70f + 20f, 0);
            }
            var light = new GameObject("Firelight").AddComponent<Light>();
            light.transform.SetParent(f.transform, false);
            light.transform.localPosition = new Vector3(0, 1.2f, 0);
            light.type = LightType.Point; light.color = SunlitGold; light.range = 11f; light.intensity = 2f;
            f.AddComponent<RestFire>();
            f.AddComponent<CapsuleCollider>().radius = 1.1f;
            exclusions.Add((at, 3.5f));
        }

        static void BuildBridge(Terrain terrain, Transform root, Material wood)
        {
            var br = new GameObject("Log Bridge").transform;
            br.SetParent(root);
            float x = Wilds.BridgeX;
            // Find solid ground a little above the water on each side.
            float south = -14f, north = 14f;
            for (float off = -12f; off > -40f; off -= 0.5f) { south = off; if (terrain.SampleHeight(WorldLayout.OnBank(x, off)) > WorldLayout.WaterLevel + 1.1f) break; }
            for (float off = 12f; off < 40f; off += 0.5f) { north = off; if (terrain.SampleHeight(WorldLayout.OnBank(x, off)) > WorldLayout.WaterLevel + 1.1f) break; }
            Vector3 a = WorldLayout.OnBank(x, south), b = WorldLayout.OnBank(x, north);
            a.y = terrain.SampleHeight(a); b.y = terrain.SampleHeight(b);
            float deck = Mathf.Max(a.y, b.y, WorldLayout.WaterLevel + 1.5f);
            Vector3 a2 = Vector3.Lerp(a, b, 0.12f), b2 = Vector3.Lerp(a, b, 0.88f);
            a2.y = b2.y = deck;
            Vector3[] pts = { a, a2, b2, b };
            for (int s = 0; s < 3; s++)
            {
                Vector3 p0 = pts[s], p1 = pts[s + 1], d = p1 - p0;
                Quaternion rot = Quaternion.LookRotation(d.normalized);
                Vector3 side = rot * Vector3.right;
                for (int k = -1; k <= 1; k += 2)
                {
                    var log = Part(br, PrimitiveType.Cylinder, (p0 + p1) / 2f + side * k * 0.55f - Vector3.up * 0.2f, new Vector3(0.7f, d.magnitude / 2f + 0.3f, 0.7f), wood);
                    log.transform.rotation = rot * Quaternion.Euler(90, 0, 0);
                }
                var walk = new GameObject("Deck");
                walk.transform.SetParent(br);
                walk.transform.SetPositionAndRotation((p0 + p1) / 2f, rot);
                var bc = walk.AddComponent<BoxCollider>();
                bc.size = new Vector3(2.2f, 0.3f, d.magnitude + 0.4f);
                bc.center = new Vector3(0, -0.05f, 0);
            }
            // Posts where the logs meet, standing in the river.
            foreach (Vector3 p in new[] { a2, b2, Vector3.Lerp(a2, b2, 0.5f) })
                for (int k = -1; k <= 1; k += 2)
                {
                    Vector3 q = p + Vector3.right * k * 1.1f;
                    float g = terrain.SampleHeight(q);
                    Solid(Part(br, PrimitiveType.Cylinder, new Vector3(q.x, (deck + g) / 2f, q.z), new Vector3(0.35f, (deck - g) / 2f + 0.3f, 0.35f), wood));
                }
            AddWorldMarker(new GameObject("Marker log_bridge"), "log_bridge", "the log bridge", 10f).transform.position = WorldLayout.OnBank(x, 0f);
        }

        static void BuildGlade(Terrain terrain, Transform root, Transform spawners, Wilds.Glade g, WoodKit kit, System.Random rng)
        {
            float R() => (float)rng.NextDouble();
            var go = new GameObject(g.name.Substring(4, 1).ToUpper() + g.name.Substring(5)).transform;   // drop "the "
            go.SetParent(root);
            go.position = Ground(terrain, g.c);
            Material stone = Mat("Stone", StoneGrey, 0.15f);
            Vector2 Edge(float ang, float frac) => g.c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * g.r * frac;
            // Light shafts slanting in from the sun's side.
            Shafts(terrain, go, g, rng);

            switch (g.id)
            {
                case "glade_stones":
                {
                    Material standing = Mat("Standing Stone", Color.Lerp(StoneGrey, Slate, 0.35f), 0.1f);
                    for (int k = 0; k < 9; k++)
                    {
                        float a = k * Mathf.PI * 2f / 9f;
                        float h = 3f + (k % 3) * 0.7f;
                        var s = Solid(Part(go, PrimitiveType.Cube, new Vector3(Mathf.Cos(a) * 11f, h / 2f - 0.3f, Mathf.Sin(a) * 11f), new Vector3(1.3f, h, 0.8f), standing));
                        s.transform.localRotation = Quaternion.Euler((k % 2) * 4f, -a * Mathf.Rad2Deg + 90f, (k % 3 - 1) * 3f);
                    }
                    Solid(Part(go, PrimitiveType.Cube, new Vector3(0, 0.45f, 0), new Vector3(2.4f, 0.9f, 1.4f), standing));
                    Glyphs(go, new Vector3(0, 1.2f, 0.75f), 0.4f, "a spiral on the altar stone, and five notches round its rim");
                    AddWorldMarker(go.gameObject, "curio_stone_ring", "the Stone Ring", 14f);
                    RestFireAt(terrain, root, Edge(2.4f, 0.7f));
                    WildSpawner(spawners, terrain, "Ring Boars", "feral_boar", g.c.x + 18f, g.c.y - 20f, 2, 3, 3, 14f);
                    WildSpawner(spawners, terrain, "Ring Deer", "deer", g.c.x + 26f, g.c.y - 12f, 2, 3, 2, 12f);
                    break;
                }
                case "glade_halo":
                    WildSpawner(spawners, terrain, "Halo Boars", "feral_boar", g.c.x + 20f, g.c.y + 14f, 3, 3, 2, 10f);
                    WildSpawner(spawners, terrain, "Halo Rabbits", "rabbit", g.c.x + 12f, g.c.y + 20f, 3, 3, 3, 10f);
                    break;
                case "glade_perfect":
                {
                    // Three clue stones in a triangle, each cut with a different hand's marks.
                    Material clue = Mat("Clue Stone", Color.Lerp(StoneGrey, Ochre, 0.2f), 0.1f);
                    string[] lines =
                    {
                        "scratched pictures: a river, a hand, five dots, and a sixth dot crossed out",
                        "tally marks in a modern hand: 5, then 6, then 5 again, and the word RESET",
                        "the spiral, and under it a line in neither tongue, that both Eras can almost read",
                    };
                    for (int k = 0; k < 3; k++)
                    {
                        float a = k * Mathf.PI * 2f / 3f + 0.5f;
                        var s = Solid(Part(go, PrimitiveType.Cube, new Vector3(Mathf.Cos(a) * 9f, 0.7f, Mathf.Sin(a) * 9f), new Vector3(1.2f, 1.4f, 0.5f), clue));
                        s.transform.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg - 90f, 0);
                        Glyphs(s.transform, new Vector3(0, 0.2f, -0.52f), 0.3f, lines[k]);
                    }
                    AddWorldMarker(go.gameObject, "curio_perfect", "the Too-Perfect Glade", 18f);
                    RestFireAt(terrain, root, Edge(-2.3f, 0.65f));
                    WildSpawner(spawners, terrain, "Perfect Wolves", "grey_wolf", g.c.x - 10f, g.c.y + 16f, 3, 4, 3, 14f, true, "perfect_wolves");
                    // Deer graze the glade's far side, too calm about the wolves for their own good.
                    WildSpawner(spawners, terrain, "Perfect Deer", "deer", g.c.x + 14f, g.c.y - 12f, 3, 4, 3, 12f);
                    break;
                }
                case "glade_charcoal":
                {
                    Material coal = Mat("Charcoal", Hex(0x1E1C1A), 0.05f);
                    // An old camp: a burnt-out fire, charred logs, the frame of a lean-to.
                    Part(go, PrimitiveType.Cylinder, new Vector3(0, 0.05f, 0), new Vector3(4.5f, 0.05f, 4.5f), Mat("Ash", Hex(0x55524C), 0.05f));
                    for (int k = 0; k < 6; k++)
                    {
                        var log = Part(go, PrimitiveType.Cylinder, new Vector3(Mathf.Cos(k) * 1.2f, 0.25f, Mathf.Sin(k) * 1.2f), new Vector3(0.35f, 1.2f, 0.35f), coal);
                        log.transform.localRotation = Quaternion.Euler(90, k * 60f, 0);
                    }
                    for (int k = 0; k < 3; k++)
                        Part(go, PrimitiveType.Cylinder, new Vector3(7f + k * 1.4f, 1.3f, 5f), new Vector3(0.18f, 1.6f, 0.18f), coal).transform.localRotation = Quaternion.Euler(-30, 0, 0);
                    Part(go, PrimitiveType.Cylinder, new Vector3(8.4f, 2.2f, 4.2f), new Vector3(0.16f, 1.8f, 0.16f), coal).transform.localRotation = Quaternion.Euler(0, 0, 90);
                    for (int k = 0; k < 4; k++)
                        Solid(Part(go, PrimitiveType.Cylinder, new Vector3(-9f + k * 3f, 2.5f, -10f + (k % 2) * 4f), new Vector3(0.7f, 2.5f, 0.7f), coal));
                    AddWorldMarker(go.gameObject, "curio_charcoal", "the Charcoal Clearing", 16f);
                    RestFireAt(terrain, root, Edge(3.6f, 0.75f));
                    WildSpawner(spawners, terrain, "Charcoal Pack", "grey_wolf", g.c.x + 8f, g.c.y + 10f, 5, 5, 4, 12f, true, "charcoal_pack", null, 180f);
                    // Rich gathering: flint and charcoal round the old camp.
                    var nodes = GameObject.Find("Gather Nodes")?.transform ?? root;
                    for (int k = 0; k < 3; k++)
                    {
                        Vector2 q = Edge(k * 2.1f + 0.4f, 0.45f);
                        Node(terrain, nodes, "stone", "stone", "Knap", q.x, q.y - WorldLayout.RiverZ(q.x), rng);
                        Vector2 q2 = Edge(k * 2.1f + 1.4f, 0.3f);
                        WildNode(terrain, nodes, "charcoal", "charcoal", "Gather", q2, 2, 4, coal);
                    }
                    break;
                }
                case "glade_hollow":
                {
                    // Drowned trees standing in the pond, reeds round it, and something big under it.
                    Material dead = Mat("Charcoal", Hex(0x1E1C1A), 0.05f);
                    for (int k = 0; k < 5; k++)
                    {
                        Vector2 q = Wilds.HollowPond + new Vector2(Mathf.Cos(k * 1.7f), Mathf.Sin(k * 1.7f)) * (4f + k * 2.2f);
                        Vector3 p = Ground(terrain, q);
                        var t = Solid(Part(root, PrimitiveType.Cylinder, p + Vector3.up * 3f, new Vector3(0.6f, 4f, 0.6f), dead));
                        t.transform.rotation = Quaternion.Euler(R() * 14f - 7f, 0, R() * 14f - 7f);
                    }
                    var nodes = GameObject.Find("Gather Nodes")?.transform ?? root;
                    for (int k = 0; k < 4; k++)
                    {
                        Vector2 q = Wilds.HollowPond + new Vector2(Mathf.Cos(k * 1.6f + 0.3f), Mathf.Sin(k * 1.6f + 0.3f)) * (Wilds.HollowPondRadius - 1.5f);
                        Node(terrain, nodes, "reeds", "reeds", "Cut", q.x, q.y - WorldLayout.RiverZ(q.x), rng);
                    }
                    AddWorldMarker(go.gameObject, "curio_hollow", "the Drowned Hollow", 22f);
                    RestFireAt(terrain, root, Edge(1.9f, 0.8f));
                    WildSpawner(spawners, terrain, "The Hollow Mother", "hollow_mother", Wilds.HollowPond.x, Wilds.HollowPond.y, 7, 7, 1, 2f, true, "hollow", null, 900f);
                    WildSpawner(spawners, terrain, "Hollow Eels", "river_eel", Wilds.HollowPond.x - 5f, Wilds.HollowPond.y + 3f, 4, 5, 2, 6f, true, "hollow");
                    break;
                }
                case "glade_moss":
                {
                    for (int k = 0; k < 16; k++)
                    {
                        Vector2 q = Edge(R() * Mathf.PI * 2f, 0.2f + R() * 0.75f);
                        Place(kit.glowMoss, go, Ground(terrain, q) - Vector3.up * 0.02f, R() * 360f, 0.8f + R() * 1.1f);
                    }
                    for (int k = 0; k < 3; k++)
                    {
                        var l = new GameObject("Moss Light").AddComponent<Light>();
                        l.transform.SetParent(go, false);
                        Vector2 q = Edge(k * 2.1f, 0.4f);
                        l.transform.position = Ground(terrain, q) + Vector3.up * 1.2f;
                        l.type = LightType.Point; l.color = Color.Lerp(SignalCyan, Moss, 0.3f); l.range = 9f; l.intensity = 1.2f;
                    }
                    var nodes = GameObject.Find("Gather Nodes")?.transform ?? root;
                    for (int k = 0; k < 3; k++)
                        WildNode(terrain, nodes, "lantern_moss", "lantern_moss", "Pick", Edge(k * 2.1f + 1f, 0.55f), 1, 1, Emissive("Glow Moss", Color.Lerp(SignalCyan, Moss, 0.6f), 0.5f));
                    AddWorldMarker(go.gameObject, "curio_moss", "the Moss Lantern Glade", 16f);
                    RestFireAt(terrain, root, Edge(-1.2f, 0.7f));
                    WildSpawner(spawners, terrain, "Moss Wolves", "grey_wolf", g.c.x - 14f, g.c.y - 12f, 4, 5, 3, 12f, true, "moss_wolves");
                    break;
                }
            }
        }

        /// <summary>Spawner at world x, z (the other helper takes a bank offset).</summary>
        static void WildSpawner(Transform root, Terrain terrain, string name, string enemy, float x, float z, int minL, int maxL, int count, float radius,
            bool camp = false, string campId = null, string nameOverride = null, float respawn = 90f)
            => Spawner(root, terrain, name, enemy, x, z - WorldLayout.RiverZ(x), minL, maxL, count, radius, camp, campId, nameOverride, respawn);

        static void WildNode(Terrain terrain, Transform root, string kind, string item, string verb, Vector2 at, int min, int max, Material look)
        {
            Vector3 p = Ground(terrain, at);
            var go = new GameObject($"{kind} {++nodeCount}");
            go.transform.SetParent(root);
            go.transform.position = p;
            var node = go.AddComponent<GatherNode>();
            node.id = $"{kind}_{nodeCount}"; node.item = item; node.verb = verb; node.min = min; node.max = max;
            for (int k = 0; k < 3; k++)
            {
                var part = Part(go.transform, PrimitiveType.Cube, new Vector3(Mathf.Cos(k * 2f) * 0.3f, 0.12f, Mathf.Sin(k * 2f) * 0.3f), new Vector3(0.4f, 0.22f, 0.3f), look);
                part.transform.localRotation = Quaternion.Euler(k * 9f, k * 40f, 0);
            }
            exclusions.Add((at, 2.5f));
        }

        static Material shaftMat;

        static void Shafts(Terrain terrain, Transform parent, Wilds.Glade g, System.Random rng)
        {
            if (shaftMat == null)
            {
                string path = $"{Dir}/LightShaft.mat";   // not under Materials: the palette pass would make it opaque
                shaftMat = AssetDatabase.LoadAssetAtPath<Material>(path);
                Shader s = Shader.Find("WaterRoad/LightShaft");
                if (shaftMat == null && s != null) { shaftMat = new Material(s); AssetDatabase.CreateAsset(shaftMat, path); }
                if (shaftMat == null) return;
                shaftMat.SetColor("_Color", new Color(1f, 0.88f, 0.62f, 0.10f));
                EditorUtility.SetDirty(shaftMat);
            }
            // The sun stands at pitch 34, yaw -35 (Build World's Lighting); shafts run back toward it.
            Vector3 toSun = -(Quaternion.Euler(34f, -35f, 0f) * Vector3.forward);
            Mesh mesh = ShaftMesh();
            int n = 4 + (int)(g.r / 15f);
            for (int k = 0; k < n; k++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = (float)rng.NextDouble() * g.r * 0.75f;
                Vector3 foot = Ground(terrain, g.c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
                var s = new GameObject("Light Shaft");
                s.transform.SetParent(parent);
                s.transform.SetPositionAndRotation(foot, Quaternion.LookRotation(toSun) * Quaternion.Euler(90, 0, 0));
                float w = 2.5f + (float)rng.NextDouble() * 3f;
                s.transform.localScale = new Vector3(w, 34f, w);
                s.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = s.AddComponent<MeshRenderer>();
                mr.sharedMaterial = shaftMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        /// <summary>Two crossed ribbons, 1 wide and 1 tall along +Y, alpha 0 at the foot, full low down, gone at the top.</summary>
        static Mesh ShaftMesh()
        {
            string path = $"{Dir}/Meshes/LightShaft.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            var v = new List<Vector3>(); var c = new List<Color>(); var uv = new List<Vector2>(); var tri = new List<int>();
            float[] ys = { 0f, 0.12f, 0.5f, 1f };
            float[] al = { 0f, 1f, 0.6f, 0f };
            for (int q = 0; q < 2; q++)
            {
                Vector3 across = q == 0 ? Vector3.right : Vector3.forward;
                int b = v.Count;
                for (int i = 0; i < ys.Length; i++)
                {
                    v.Add(-across * 0.5f + Vector3.up * ys[i]); v.Add(across * 0.5f + Vector3.up * ys[i]);
                    c.Add(new Color(1, 1, 1, al[i])); c.Add(new Color(1, 1, 1, al[i]));
                    uv.Add(new Vector2(0, ys[i])); uv.Add(new Vector2(1, ys[i]));
                }
                for (int i = 0; i < ys.Length - 1; i++)
                {
                    int r0 = b + i * 2, r1 = r0 + 2;
                    tri.AddRange(new[] { r0, r1, r0 + 1, r0 + 1, r1, r1 + 1 });
                }
            }
            mesh = new Mesh { name = "LightShaft" };
            mesh.SetVertices(v); mesh.SetColors(c); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static void BuildHill(Terrain terrain, Transform root, Transform spawners, WoodKit kit, Material stone, Material rock, Material wood, Material basalt, Material cyan, System.Random rng)
        {
            float R() => (float)rng.NextDouble();
            var hill = new GameObject("Watch Hill").transform;
            hill.SetParent(root);

            // Two leaning posts at the trailhead, an old sign that something is up there.
            Vector3 th = Ground(terrain, Wilds.HillTrailhead);
            for (int k = -1; k <= 1; k += 2)
            {
                var post = Part(hill, PrimitiveType.Cylinder, th + new Vector3(k * 3.1f, 1.3f, 0), new Vector3(0.32f, 1.5f, 0.32f), wood);
                post.transform.rotation = Quaternion.Euler(k * 7f, 0, k * -9f);
            }
            Part(hill, PrimitiveType.Cube, th + new Vector3(-3.1f, 2.4f, 0.2f), new Vector3(0.9f, 0.5f, 0.08f), wood).transform.rotation = Quaternion.Euler(0, 0, -14f);
            AddWorldMarker(new GameObject("Marker hill_trailhead"), "hill_trailhead", "the foot of Watch Hill", 8f).transform.position = th;

            // Summit: a ring of standing stones round the beacon.
            Vector3 top = Ground(terrain, Wilds.HillTop);
            Material standing = Mat("Standing Stone", Color.Lerp(StoneGrey, Slate, 0.35f), 0.1f);
            for (int k = 0; k < 7; k++)
            {
                float a = k * Mathf.PI * 2f / 7f + 0.3f;
                Vector3 p = Ground(terrain, Wilds.HillTop + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 9f);
                float h = 2.6f + (k % 3) * 0.6f;
                var s = Solid(Part(hill, PrimitiveType.Cube, p + Vector3.up * (h / 2f - 0.3f), new Vector3(1.1f, h, 0.7f), standing));
                s.transform.rotation = Quaternion.Euler((k % 2) * 5f, -a * Mathf.Rad2Deg + 90f, (k % 3 - 1) * 4f);
            }
            Mast(terrain, hill, "Watch Hill Beacon", Wilds.HillTop + new Vector2(1.5f, 1.5f), 13f, basalt, cyan, "curio_summit", "the top of Watch Hill");

            // The ruined waystation on a shoulder halfway up, with a fire to rest at.
            Vector3 w = Ground(terrain, Wilds.Waystation);
            var ws = new GameObject("Waystation").transform;
            ws.SetParent(hill);
            ws.position = w;
            Vector2 d2 = Wilds.HillTop - Wilds.Waystation;
            Vector3 toTop = new Vector3(d2.x, 0, d2.y).normalized;
            ws.rotation = Quaternion.LookRotation(toTop);
            Solid(Part(ws, PrimitiveType.Cube, new Vector3(0, 0.9f, 3f), new Vector3(6f, 1.8f, 0.6f), stone));
            Solid(Part(ws, PrimitiveType.Cube, new Vector3(-3f, 0.7f, 0.5f), new Vector3(0.6f, 1.4f, 5f), stone));
            Solid(Part(ws, PrimitiveType.Cube, new Vector3(3f, 0.45f, 1.2f), new Vector3(0.6f, 0.9f, 3.6f), stone));
            var beam = Part(ws, PrimitiveType.Cylinder, new Vector3(0.5f, 1.4f, 1.4f), new Vector3(0.25f, 3.2f, 0.25f), wood);
            beam.transform.localRotation = Quaternion.Euler(0, 0, 72f);
            RestFireAt(terrain, ws, Wilds.Waystation + new Vector2(toTop.x, toTop.z) * -2.5f);
            AddWorldMarker(ws.gameObject, "curio_waystation", "the waystation", 8f);

            // The jump rock over the cliff, and the plunge pool below.
            Vector2 lip = Wilds.HillTop + new Vector2(23f, 0f);
            Vector3 lp = Ground(terrain, lip);
            var jr = Solid(Part(hill, PrimitiveType.Cube, lp + new Vector3(2.5f, -0.3f, 0), new Vector3(6f, 1.2f, 3.4f), rock));
            jr.transform.rotation = Quaternion.Euler(0, 0, 4f);
            AddWorldMarker(new GameObject("Marker curio_pool"), "curio_pool", "the plunge pool", 12f).transform.position = Ground(terrain, Wilds.Pool);

            // Tors near the top, and a few windblown pines.
            for (int k = 0; k < 9; k++)
            {
                Vector2 q = Wilds.HillTop + new Vector2(Mathf.Cos(k * 2.3f), Mathf.Sin(k * 2.3f)) * (14f + R() * 26f);
                if (Wilds.TrailDistance(q.x, q.y) < 6f) continue;
                var pm = new ProcMesh(Seed + 1800 + k, 1);
                pm.Blob(0, new Vector3(0, 1.4f, 0), new Vector3(3.5f + R() * 2f, 3f + R() * 2f, 3f), 0.3f);
                pm.Blob(0, new Vector3(1.4f, 0.8f, 0.8f), new Vector3(2.2f, 1.8f, 2f), 0.3f);
                var t = MeshObject($"Hill Tor {k + 1}", pm, $"HillTor{k}", new[] { rock }, hill);
                t.transform.SetPositionAndRotation(Ground(terrain, q) - Vector3.up * 0.4f, Quaternion.Euler(0, R() * 360f, 0));
                t.AddComponent<MeshCollider>().sharedMesh = t.GetComponent<MeshFilter>().sharedMesh;
            }
            int pines = 0;
            for (int k = 0; k < 60 && pines < 14; k++)
            {
                Vector2 q = Wilds.HillTop + new Vector2(R() * 200f - 100f, R() * 200f - 100f);
                if (Wilds.HillLift(q.x, q.y) < 12f || Wilds.TrailDistance(q.x, q.y) < 6f || Excluded(q.x, q.y)) continue;
                if (terrain.terrainData.GetSteepness(q.x / WorldLayout.SizeX, q.y / WorldLayout.SizeZ) > 36f) continue;
                var pine = Place(kit.conifer[pines % kit.conifer.Count], hill, Ground(terrain, q) - Vector3.up * 0.2f, R() * 360f, 0.7f + R() * 0.3f);
                pine.transform.rotation = Quaternion.Euler(7f + R() * 5f, 250f + R() * 30f, 0);   // leaning away from the west wind
                pines++;
            }
            WildSpawner(spawners, terrain, "Hill Stalkers", "plains_stalker", Wilds.HillTop.x - 30f, Wilds.HillTop.y - 46f, 7, 8, 2, 10f, true, "hill_stalkers");
        }

        // ---- Darkness under the trees, light in the clearings ----

        static VolumeProfile MoodProfile(string name, float exposure, Color filter, float vignette, float saturation)
        {
            string path = $"Assets/WaterRoad/Settings/{name}.asset";
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (p == null) { p = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(p, path); }
            T Get<T>() where T : VolumeComponent
            {
                if (!p.TryGet(out T c)) { c = p.Add<T>(true); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c, p); }
                c.active = true;
                return c;
            }
            var col = Get<ColorAdjustments>();
            col.postExposure.Override(exposure);
            col.colorFilter.Override(filter);
            col.saturation.Override(saturation);
            var vig = Get<Vignette>();
            vig.intensity.Override(vignette);
            vig.smoothness.Override(0.5f);
            vig.color.Override(new Color(0.04f, 0.06f, 0.04f));
            EditorUtility.SetDirty(p);
            return p;
        }

        static void BuildMoodVolumes(Transform root)
        {
            var go = new GameObject("Forest Mood");
            go.transform.SetParent(root);
            Volume V(string name, int priority, VolumeProfile profile)
            {
                var child = new GameObject(name);
                child.transform.SetParent(go.transform);
                var v = child.AddComponent<Volume>();
                v.isGlobal = true; v.priority = priority; v.weight = 0f; v.sharedProfile = profile;
                return v;
            }
            var canopy = V("Canopy Volume", 11, MoodProfile("Canopy", -0.35f, new Color(0.84f, 0.95f, 0.85f), 0.42f, -8f));
            var clearing = V("Clearing Volume", 12, MoodProfile("Clearing", 0.55f, new Color(1.05f, 1f, 0.9f), 0.16f, 12f));
            var mood = go.AddComponent<ForestMood>();
            var so = new SerializedObject(mood);
            so.FindProperty("canopyVolume").objectReferenceValue = canopy;
            so.FindProperty("clearingVolume").objectReferenceValue = clearing;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Shadows only near the camera: under thousands of trees, far shadows are the cost.
            if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.shadowDistance = 60f;
                EditorUtility.SetDirty(urp);
            }
            for (int i = 0; i < QualitySettings.count; i++)
                if (QualitySettings.GetRenderPipelineAssetAt(i) is UniversalRenderPipelineAsset q) { q.shadowDistance = 60f; EditorUtility.SetDirty(q); }
        }
    }
}
