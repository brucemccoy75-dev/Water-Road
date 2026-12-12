using UnityEngine;
using UnityEngine.AI;
using WaterRoad.World;
using FishNet.Object;

namespace WaterRoad.EditorTools
{
    /// <summary>Milestone 6: gather nodes along the valley, and the lean-to and braced wall prefabs.</summary>
    public static partial class WorldBuilder
    {
        static partial void SetPiecesItems(Terrain terrain)
        {
            var root = new GameObject("Gather Nodes").transform;
            var rng = new System.Random(Seed + 600);
            int n = 0;
            // Reeds at the water's edge and driftwood a little higher up the bank, both banks.
            for (float x = 150f; x < 1880f; x += 42f)
            {
                float side = (n % 2 == 0) ? 1f : -1f;
                Node(terrain, root, "reeds", "reeds", "Cut", x + (float)rng.NextDouble() * 12f, side * 19.5f, rng);
                Node(terrain, root, "wood", "wood", "Gather", x + 20f + (float)rng.NextDouble() * 12f, -side * (23f + (float)rng.NextDouble() * 4f), rng);
                n++;
            }
            // Flint outcrops scattered through both biomes.
            for (int i = 0; i < 40; i++)
            {
                float x = 170f + (float)rng.NextDouble() * 1680f;
                float off = (rng.NextDouble() < 0.5 ? -1f : 1f) * (34f + (float)rng.NextDouble() * 150f);
                Vector3 p = WorldLayout.OnBank(x, off);
                if (WorldLayout.EdgeDistance(p.x, p.z) < WorldLayout.MountainBand + 6f) continue;
                Node(terrain, root, "stone", "stone", "Knap", x, off, rng);
            }
            // Copper at the foot of the mountains, both sides, from the middle of the Forest east.
            for (float x = 380f; x < 1840f; x += 85f)
            {
                bool north = ((int)(x / 85f)) % 2 == 0;
                float z = north ? WorldLayout.SizeZ - WorldLayout.MountainBand - 6f : WorldLayout.MountainBand + 6f;
                Node(terrain, root, "copper", "copper_ore", "Mine", x, z - WorldLayout.RiverZ(x), rng);
            }
            // Salvage: architect wreckage strewn at the far edge of the Plains.
            for (int i = 0; i < 14; i++)
            {
                float x = 1700f + (float)rng.NextDouble() * 150f;
                float off = (rng.NextDouble() < 0.5 ? -1f : 1f) * (30f + (float)rng.NextDouble() * 120f);
                Node(terrain, root, "salvage", "salvage", "Pry loose", x, off, rng);
            }
        }

        static int nodeCount;

        static void Node(Terrain terrain, Transform root, string kind, string item, string verb, float x, float bankOffset, System.Random rng)
        {
            Vector3 p = WorldLayout.OnBank(x, bankOffset);
            if (bankOffset < 0f && WorldLayout.Sea(x) > 0.05f) return;   // the Sea has no far bank
            foreach (var ex in exclusions) if (Vector2.Distance(ex.c, new Vector2(p.x, p.z)) < ex.r) return;
            p.y = terrain.SampleHeight(p);
            if (kind != "reeds" && p.y < WorldLayout.WaterLevel + 0.3f) return;
            var go = new GameObject($"{kind} {++nodeCount}");
            go.transform.SetParent(root);
            go.transform.SetPositionAndRotation(p, Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0));
            var node = go.AddComponent<GatherNode>();
            node.id = $"{kind}_{nodeCount}"; node.item = item; node.verb = verb;
            node.min = 1; node.max = kind == "salvage" || kind == "copper" ? 2 : 3;
            switch (kind)
            {
                case "reeds":
                    for (int i = 0; i < 9; i++)
                    {
                        float a = i * 0.7f, r = 0.2f + (i % 3) * 0.25f;
                        Part(go.transform, PrimitiveType.Cylinder, new Vector3(Mathf.Cos(a) * r, 0.9f, Mathf.Sin(a) * r), new Vector3(0.05f, 0.9f + (i % 4) * 0.15f, 0.05f), Mat("Reed", Sage, 0.1f));
                    }
                    Part(go.transform, PrimitiveType.Capsule, new Vector3(0.2f, 1.9f, 0.1f), new Vector3(0.09f, 0.18f, 0.09f), Mat("Bark", Bark, 0.1f));
                    break;
                case "wood":
                    Part(go.transform, PrimitiveType.Cylinder, new Vector3(0, 0.15f, 0), new Vector3(0.22f, 1.1f, 0.22f), Mat("Driftwood", Color.Lerp(Bark, FogWhite, 0.55f), 0.05f)).transform.localRotation = Quaternion.Euler(90, 0, 10);
                    Part(go.transform, PrimitiveType.Cylinder, new Vector3(0.3f, 0.32f, 0.2f), new Vector3(0.15f, 0.8f, 0.15f), Mat("Driftwood", Color.Lerp(Bark, FogWhite, 0.55f), 0.05f)).transform.localRotation = Quaternion.Euler(80, 40, 0);
                    break;
                case "stone":
                    Part(go.transform, PrimitiveType.Cube, new Vector3(0, 0.3f, 0), new Vector3(0.9f, 0.6f, 0.7f), Mat("Flint", Color.Lerp(StoneGrey, Slate, 0.4f), 0.35f)).transform.localRotation = Quaternion.Euler(8, 20, 12);
                    Part(go.transform, PrimitiveType.Cube, new Vector3(0.45f, 0.2f, 0.3f), new Vector3(0.45f, 0.4f, 0.4f), Mat("Flint", Color.Lerp(StoneGrey, Slate, 0.4f), 0.35f)).transform.localRotation = Quaternion.Euler(-10, 50, 4);
                    break;
                case "copper":
                    Part(go.transform, PrimitiveType.Cube, new Vector3(0, 0.5f, 0), new Vector3(1.4f, 1f, 1f), Mat("Stone", StoneGrey, 0.15f)).transform.localRotation = Quaternion.Euler(0, 15, 8);
                    for (int i = 0; i < 4; i++)
                        Part(go.transform, PrimitiveType.Cube, new Vector3(-0.4f + i * 0.28f, 0.6f + (i % 2) * 0.2f, 0.52f), new Vector3(0.16f, 0.12f, 0.06f), Mat("Copper Vein", Hex(0x4E8F6A), 0.5f));
                    break;
                case "salvage":
                    Part(go.transform, PrimitiveType.Cube, new Vector3(0, 0.35f, 0), new Vector3(1.6f, 0.12f, 1.1f), Mat("Architect", Basalt, 0.85f)).transform.localRotation = Quaternion.Euler(14, 0, 22);
                    Part(go.transform, PrimitiveType.Cube, new Vector3(0, 0.43f, 0), new Vector3(1.2f, 0.02f, 0.04f), Emissive("Signal", SignalCyan, 1.6f)).transform.localRotation = Quaternion.Euler(14, 0, 22);
                    Part(go.transform, PrimitiveType.Cube, new Vector3(0.7f, 0.2f, -0.5f), new Vector3(0.5f, 0.4f, 0.5f), Mat("Architect", Basalt, 0.85f)).transform.localRotation = Quaternion.Euler(0, 45, 0);
                    break;
            }
            exclusions.Add((new Vector2(p.x, p.z), 2.5f));
        }

        static partial void ExtraPrefabsMore()
        {
            // Lean-to: a slanted roof of poles and reeds; sitting under it rests like a monolith.
            var lean = new GameObject("LeanTo");
            lean.AddComponent<NetworkObject>();
            var pl = lean.AddComponent<Placed>();
            pl.kind = Placed.Kind.Shelter; pl.lifetime = 600f;
            Material wood = Mat("Bark", Bark, 0.1f), reed = Mat("Thatch", Color.Lerp(DryGrass, Ochre, 0.35f), 0.05f);
            foreach (float x in new[] { -1.3f, 1.3f })
            {
                Part(lean.transform, PrimitiveType.Cylinder, new Vector3(x, 1.1f, 1f), new Vector3(0.1f, 1.1f, 0.1f), wood);
                Part(lean.transform, PrimitiveType.Cylinder, new Vector3(x, 0.4f, -1f), new Vector3(0.1f, 0.4f, 0.1f), wood);
            }
            Part(lean.transform, PrimitiveType.Cube, new Vector3(0, 1.4f, 0), new Vector3(3f, 0.08f, 2.5f), reed).transform.localRotation = Quaternion.Euler(-28, 0, 0);
            AddExtraPrefab(lean);

            // Copper-braced wall: a heavier Quick Wall that stands for 45 s.
            var wall = new GameObject("BracedWall");
            wall.AddComponent<NetworkObject>();
            var pw = wall.AddComponent<Placed>();
            pw.kind = Placed.Kind.Barricade; pw.lifetime = 45f;
            Part(wall.transform, PrimitiveType.Cube, new Vector3(0, 1.2f, 0), new Vector3(4.2f, 2.4f, 0.35f), wood);
            foreach (float x in new[] { -1.4f, 0f, 1.4f })
                Part(wall.transform, PrimitiveType.Cube, new Vector3(x, 1.2f, 0.2f), new Vector3(0.12f, 2.4f, 0.06f), Mat("Copper", Hex(0xB87333), 0.6f));
            var col = wall.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 1.2f, 0); col.size = new Vector3(4.2f, 2.4f, 0.4f);
            var obs = wall.AddComponent<NavMeshObstacle>();
            obs.carving = true; obs.shape = NavMeshObstacleShape.Box; obs.center = col.center; obs.size = new Vector3(4.4f, 2.4f, 0.6f);
            AddExtraPrefab(wall);
            ExtraPrefabsStory();
        }

        static partial void ExtraPrefabsStory();
    }
}
