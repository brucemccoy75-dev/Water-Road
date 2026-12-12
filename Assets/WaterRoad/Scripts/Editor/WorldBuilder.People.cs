using FishNet.Object;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using WaterRoad.World;

namespace WaterRoad.EditorTools
{
    /// <summary>Milestone 5: the trainers in the village, and the things abilities place.</summary>
    public static partial class WorldBuilder
    {
        static partial void BuildExtraPrefabs()
        {
            // Quick Wall: a 4 m lashed barricade that carves the navmesh while it stands.
            var wall = new GameObject("Barricade");
            wall.AddComponent<NetworkObject>();
            var pw = wall.AddComponent<Placed>();
            pw.kind = Placed.Kind.Barricade;
            Material wood = Mat("Bark", Bark, 0.1f);
            for (int i = 0; i < 9; i++)
            {
                var stake = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.DestroyImmediate(stake.GetComponent<Collider>());
                stake.transform.SetParent(wall.transform, false);
                stake.transform.localPosition = new Vector3(-2f + i * 0.5f, 1.1f + (i % 2) * 0.15f, 0);
                stake.transform.localScale = new Vector3(0.28f, 1.1f + (i % 3) * 0.12f, 0.28f);
                stake.transform.localRotation = Quaternion.Euler(0, 0, (i % 2 == 0 ? 4f : -4f));
                stake.GetComponent<Renderer>().sharedMaterial = wood;
            }
            foreach (float y in new[] { 0.7f, 1.6f })
            {
                var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(bar.GetComponent<Collider>());
                bar.transform.SetParent(wall.transform, false);
                bar.transform.localPosition = new Vector3(0, y, 0.16f);
                bar.transform.localScale = new Vector3(4.3f, 0.14f, 0.1f);
                bar.GetComponent<Renderer>().sharedMaterial = Mat("Rope", Ochre, 0.05f);
            }
            var col = wall.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 1.2f, 0); col.size = new Vector3(4.2f, 2.4f, 0.4f);
            var obs = wall.AddComponent<NavMeshObstacle>();
            obs.carving = true; obs.carveOnlyStationary = false;
            obs.shape = NavMeshObstacleShape.Box; obs.center = col.center; obs.size = new Vector3(4.4f, 2.4f, 0.6f);
            AddExtraPrefab(wall);

            // Lamp of Clarity: a battery and a glass bulb on a stake, humming.
            var lamp = new GameObject("Lamp");
            lamp.AddComponent<NetworkObject>();
            var pl = lamp.AddComponent<Placed>();
            pl.kind = Placed.Kind.Lamp;
            var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(post.GetComponent<Collider>());
            post.transform.SetParent(lamp.transform, false);
            post.transform.localPosition = new Vector3(0, 0.6f, 0); post.transform.localScale = new Vector3(0.08f, 0.6f, 0.08f);
            post.GetComponent<Renderer>().sharedMaterial = Mat("Metal", StoneGrey, 0.5f);
            var cell = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(cell.GetComponent<Collider>());
            cell.transform.SetParent(lamp.transform, false);
            cell.transform.localPosition = new Vector3(0, 0.15f, 0); cell.transform.localScale = new Vector3(0.35f, 0.3f, 0.25f);
            cell.GetComponent<Renderer>().sharedMaterial = Mat("Battery", Hex(0x3A3F46), 0.4f);
            var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(bulb.GetComponent<Collider>());
            bulb.transform.SetParent(lamp.transform, false);
            bulb.transform.localPosition = new Vector3(0, 1.3f, 0); bulb.transform.localScale = Vector3.one * 0.3f;
            bulb.GetComponent<Renderer>().sharedMaterial = Emissive("Lamp Glow", Hex(0x5FE3E0), 3f);
            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(lamp.transform, false);
            light.transform.localPosition = new Vector3(0, 1.4f, 0);
            light.type = LightType.Point; light.color = Hex(0x9FF0EE); light.range = 9f; light.intensity = 2.2f;
            AddExtraPrefab(lamp);

            ExtraPrefabsMore();
        }

        static partial void ExtraPrefabsMore();

        static void AddExtraPrefab(GameObject go)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, Root + "/Prefabs/" + go.name + ".prefab");
            Object.DestroyImmediate(go);
            var nob = prefab.GetComponent<NetworkObject>();
            TestPlaneBuilder.RegisterPrefab(nob);
            extraPrefabs.Add(nob);
        }

        static partial void MoreSetPieces(Terrain terrain)
        {
            var people = new GameObject("People").transform;
            Vector3 c = VillageCenter;
            // The Builder by a half-raised wall on the west side, the Tinkerer at a bench on the east.
            Person(terrain, people, "builder", "Maud Ashby", "Builder", "building", c + new Vector3(-9f, 0, 5f), 120f, Hex(0x8A5A3A), Hex(0x4A3A2A));
            Person(terrain, people, "tinkerer", "Tomas Reyes", "Tinkerer", "electronics", c + new Vector3(9f, 0, 5f), 240f, Hex(0x3A5A7A), Hex(0x2B2D33));
            Props(terrain, people, c);
            SetPiecesItems(terrain);
            SetPiecesStory(terrain);
            SetPiecesPlains(terrain);
        }

        static partial void SetPiecesItems(Terrain terrain);
        static partial void SetPiecesStory(Terrain terrain);
        static partial void SetPiecesPlains(Terrain terrain);

        /// <summary>A person blocked out from primitives (until the art pass) with a Talker on them.</summary>
        public static Talker Person(Terrain terrain, Transform parent, string id, string name, string role, string trains,
            Vector3 pos, float yaw, Color shirt, Color trousers)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            pos.y = terrain.SampleHeight(pos);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            Material skin = Mat("Skin " + id, Color.Lerp(Hex(0xC08A64), Hex(0x6B4A32), Mathf.Abs(id.GetHashCode() % 100) / 100f), 0.2f);
            Part(go.transform, PrimitiveType.Capsule, new Vector3(0, 1.1f, 0), new Vector3(0.55f, 0.5f, 0.38f), Mat("Shirt " + id, shirt, 0.1f));
            Part(go.transform, PrimitiveType.Sphere, new Vector3(0, 1.7f, 0), new Vector3(0.3f, 0.33f, 0.3f), skin);
            Part(go.transform, PrimitiveType.Cube, new Vector3(0.13f, 0.4f, 0), new Vector3(0.17f, 0.8f, 0.2f), Mat("Trousers " + id, trousers, 0.1f));
            Part(go.transform, PrimitiveType.Cube, new Vector3(-0.13f, 0.4f, 0), new Vector3(0.17f, 0.8f, 0.2f), Mat("Trousers " + id, trousers, 0.1f));
            Part(go.transform, PrimitiveType.Cube, new Vector3(0.36f, 1.1f, 0.05f), new Vector3(0.13f, 0.6f, 0.13f), Mat("Shirt " + id, shirt, 0.1f));
            Part(go.transform, PrimitiveType.Cube, new Vector3(-0.36f, 1.1f, 0.05f), new Vector3(0.13f, 0.6f, 0.13f), Mat("Shirt " + id, shirt, 0.1f));
            var cap = go.AddComponent<CapsuleCollider>();
            cap.height = 1.9f; cap.radius = 0.4f; cap.center = new Vector3(0, 0.95f, 0);
            var t = go.AddComponent<Talker>();
            t.id = id; t.displayName = name; t.role = role; t.trainsExpertise = trains;
            exclusions.Add((new Vector2(pos.x, pos.z), 3f));
            return t;
        }

        static GameObject Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Material m)
        {
            var p = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(p.GetComponent<Collider>());
            p.transform.SetParent(parent, false);
            p.transform.localPosition = pos;
            p.transform.localScale = scale;
            p.GetComponent<Renderer>().sharedMaterial = m;
            return p;
        }

        /// <summary>The trainers' work: a half-built stone and timber wall, a bench of salvaged copper.</summary>
        static void Props(Terrain terrain, Transform parent, Vector3 c)
        {
            var wall = new GameObject("Builder's Wall").transform;
            wall.SetParent(parent);
            Vector3 wp = c + new Vector3(-12.5f, 0, 6.5f); wp.y = terrain.SampleHeight(wp);
            wall.SetPositionAndRotation(wp, Quaternion.Euler(0, 120f, 0));
            for (int i = 0; i < 5; i++)
                Part(wall, PrimitiveType.Cube, new Vector3(-2f + i, 0.3f + (i < 3 ? 0.3f : 0f), 0), new Vector3(0.95f, i < 3 ? 1.2f : 0.6f, 0.6f), Mat("Stone", StoneGrey, 0.15f));
            Part(wall, PrimitiveType.Cube, new Vector3(-0.5f, 1.25f, 0), new Vector3(3.2f, 0.18f, 0.2f), Mat("Bark", Bark, 0.1f));
            wall.gameObject.AddComponent<BoxCollider>().size = new Vector3(5f, 1.4f, 0.7f);

            var bench = new GameObject("Tinkerer's Bench").transform;
            bench.SetParent(parent);
            Vector3 bp = c + new Vector3(11.5f, 0, 7f); bp.y = terrain.SampleHeight(bp);
            bench.SetPositionAndRotation(bp, Quaternion.Euler(0, 240f, 0));
            Part(bench, PrimitiveType.Cube, new Vector3(0, 0.8f, 0), new Vector3(2f, 0.1f, 0.8f), Mat("Bark", Bark, 0.1f));
            foreach (float x in new[] { -0.9f, 0.9f })
                Part(bench, PrimitiveType.Cube, new Vector3(x, 0.4f, 0), new Vector3(0.1f, 0.8f, 0.7f), Mat("Bark", Bark, 0.1f));
            Part(bench, PrimitiveType.Cylinder, new Vector3(-0.4f, 0.95f, 0), new Vector3(0.25f, 0.1f, 0.25f), Mat("Copper", Hex(0xB87333), 0.6f));
            Part(bench, PrimitiveType.Cube, new Vector3(0.4f, 0.95f, 0.1f), new Vector3(0.35f, 0.2f, 0.25f), Mat("Battery", Hex(0x3A3F46), 0.4f));
            Part(bench, PrimitiveType.Sphere, new Vector3(0.4f, 1.15f, 0.1f), Vector3.one * 0.12f, Emissive("Lamp Glow", Hex(0x5FE3E0), 3f));
            bench.gameObject.AddComponent<BoxCollider>().size = new Vector3(2f, 1f, 0.8f);
        }
    }
}
