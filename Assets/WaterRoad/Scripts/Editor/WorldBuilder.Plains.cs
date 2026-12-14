using UnityEngine;
using UnityEngine.AI;
using WaterRoad.World;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// Milestone 8: the Plains filled in. Three camps of Greg's Chosen, stalker packs in the tall grass,
    /// Husks drifting out of the east, eels in the wide river, and the broken site at the foot of the
    /// northern mountains, which the Chosen have walled in round the broken sixth stone.
    /// </summary>
    public static partial class WorldBuilder
    {
        // Raider camps (x, bank offset), harder going east.
        static readonly Vector2[] Camps = { new Vector2(1200f, -110f), new Vector2(1380f, 125f), new Vector2(1565f, -175f) };
        public static Vector3 BrokenSite => WorldLayout.OnBank(1790f, 248f);

        static Vector3 CampSpot(int i) => WorldLayout.OnBank(Camps[i].x, Camps[i].y);

        static partial void MoreExclusions()
        {
            for (int i = 0; i < Camps.Length; i++) exclusions.Add((new Vector2(CampSpot(i).x, CampSpot(i).z), 15f));
            exclusions.Add((new Vector2(BrokenSite.x, BrokenSite.z), 34f));
            SettlementExclusions();
            ArtExclusions();
            RebornExclusions();
            BanditExclusions();
        }

        static partial void MoreFlatten(ref float h, float x, float z)
        {
            for (int i = 0; i < Camps.Length; i++) h = Flatten(h, x, z, CampSpot(i), 10f, 20f, -1f);
            h = Flatten(h, x, z, BrokenSite, 36f, 54f, -1f);
            SettlementFlatten(ref h, x, z);
            RebornFlatten(ref h, x, z);
        }

        static partial void SetPiecesPlains(Terrain terrain)
        {
            var root = new GameObject("Plains").transform;
            var spawners = GameObject.Find("Spawners")?.transform ?? root;
            var rng = new System.Random(Seed + 800);

            // ---- Bandit camps (Greg's people; ids "raider" for the saves) ----
            Material hide = Mat("Tent Hide", Color.Lerp(Ochre, Bark, 0.4f), 0.05f), pole = Mat("Bark", Bark, 0.1f);
            for (int i = 0; i < Camps.Length; i++)
            {
                Vector3 c = CampSpot(i); c.y = terrain.SampleHeight(c);
                var camp = new GameObject($"Bandit Camp {i + 1}").transform;
                camp.SetParent(root);
                camp.position = c;
                for (int k = 0; k < 3; k++)
                {
                    float a = k * 2.1f + i;
                    var tent = new GameObject("Tent").transform;
                    tent.SetParent(camp, false);
                    tent.localPosition = new Vector3(Mathf.Cos(a) * 7f, 0, Mathf.Sin(a) * 7f);
                    tent.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0);
                    Part(tent, PrimitiveType.Cube, new Vector3(0, 1.1f, 0.7f), new Vector3(3f, 0.08f, 2.1f), hide).transform.localRotation = Quaternion.Euler(-48, 0, 0);
                    Part(tent, PrimitiveType.Cube, new Vector3(0, 1.1f, -0.7f), new Vector3(3f, 0.08f, 2.1f), hide).transform.localRotation = Quaternion.Euler(48, 0, 0);
                    Part(tent, PrimitiveType.Cylinder, new Vector3(0, 1.9f, 0), new Vector3(0.08f, 1.6f, 0.08f), pole).transform.localRotation = Quaternion.Euler(90, 0, 0);
                }
                // A fire pit and a crude palisade arc.
                Part(camp, PrimitiveType.Cylinder, new Vector3(0, 0.1f, 0), new Vector3(1.6f, 0.1f, 1.6f), Mat("Stone", StoneGrey, 0.15f));
                Part(camp, PrimitiveType.Cube, new Vector3(0, 0.35f, 0), new Vector3(0.5f, 0.5f, 0.5f), Emissive("Fire", SunlitGold, 2.5f)).transform.localRotation = Quaternion.Euler(30, 45, 0);
                for (int k = 0; k < 14; k++)
                {
                    float a = 3.6f + k * 0.2f + i;
                    Part(camp, PrimitiveType.Cylinder, new Vector3(Mathf.Cos(a) * 12f, 1.2f, Mathf.Sin(a) * 12f), new Vector3(0.25f, 1.2f, 0.25f), pole)
                        .transform.localRotation = Quaternion.Euler((k % 3) * 4f, 0, (k % 2) * 5f);
                }
                // No hordes (Bruce 12-14): two at the fire, and one more on watch at each end of the camp, 16 m
                // out, standing their ground. Pull them one spot at a time.
                int lv = 6 + i;
                Spawner(spawners, terrain, $"Bandits {i + 1}", "raider", Camps[i].x, Camps[i].y, lv, lv + 1, 2, 2f, true, $"raiders{i + 1}").wander = 0f;
                Vector3 w1 = camp.position + camp.right * 16f, w2 = camp.position - camp.right * 16f;
                Spawner(spawners, terrain, $"Bandit Watch {i + 1}", "raider_archer", w1.x, w1.z - WorldLayout.RiverZ(w1.x), lv, lv + 1, 1, 0.8f).wander = 0f;
                if (i > 0) Spawner(spawners, terrain, $"Bandit Lookout {i + 1}", "raider", w2.x, w2.z - WorldLayout.RiverZ(w2.x), lv, lv + 1, 1, 0.8f).wander = 0f;
            }

            // ---- Stalkers in tall grass ----
            (float x, float off, int lv)[] packs = { (1150f, 85f, 6), (1300f, -60f, 7), (1480f, 70f, 8), (1700f, -95f, 9), (1620f, 130f, 9) };
            Material grass = Mat("Tall Grass", Color.Lerp(DryGrass, Ochre, 0.2f), 0.05f);
            foreach (var p in packs)
            {
                var patch = new GameObject("Tall Grass").transform;
                patch.SetParent(root);
                Vector3 c = WorldLayout.OnBank(p.x, p.off);
                for (int k = 0; k < 70; k++)
                {
                    Vector3 q = c + new Vector3((float)rng.NextDouble() * 28f - 14f, 0, (float)rng.NextDouble() * 28f - 14f);
                    q.y = terrain.SampleHeight(q);
                    var blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.DestroyImmediate(blade.GetComponent<Collider>());
                    blade.transform.SetParent(patch);
                    float hgt = 1.1f + (float)rng.NextDouble() * 0.7f;
                    blade.transform.SetPositionAndRotation(q + Vector3.up * hgt * 0.45f, Quaternion.Euler((float)rng.NextDouble() * 14f - 7f, (float)rng.NextDouble() * 180f, 0));
                    blade.transform.localScale = new Vector3(0.9f, hgt, 0.06f);
                    blade.GetComponent<Renderer>().sharedMaterial = grass;
                }
                Spawner(spawners, terrain, $"Stalkers {p.x}", "plains_stalker", p.x, p.off, p.lv, p.lv, p.lv >= 9 ? 3 : 2, 10, true);
            }

            // ---- Husks drifting out of the east, and eels in the wide river ----
            Spawner(spawners, terrain, "Husks A", "husk", 1680f, 170f, 8, 9, 2, 14);   // moved off Greg's rock (12-14)
            Spawner(spawners, terrain, "Husks B", "husk", 1720f, 140f, 9, 10, 3, 16);
            Spawner(spawners, terrain, "Husks C", "husk", 1745f, 205f, 10, 10, 2, 10);
            Spawner(spawners, terrain, "Eels Plains A", "river_eel", 1300f, 0f, 6, 7, 3, 10);
            Spawner(spawners, terrain, "Eels Plains B", "river_eel", 1580f, 0f, 7, 8, 3, 10);

            // ---- The broken site ----
            Vector3 s = BrokenSite; s.y = terrain.SampleHeight(s);
            var site = new GameObject("Broken Site").transform;
            site.SetParent(root);
            site.position = s;
            Material basalt = Mat("Architect", Basalt, 0.85f), glow = Emissive("Signal", SignalCyan, 1.6f);
            // A ring of pylons, some snapped.
            for (int k = 0; k < 10; k++)
            {
                float a = k * Mathf.PI * 2f / 10f;
                bool broken = k % 3 == 1;
                float h = broken ? 2.5f : 7f;
                var py = Part(site, PrimitiveType.Cube, new Vector3(Mathf.Cos(a) * 24f, h / 2f, Mathf.Sin(a) * 24f), new Vector3(1.2f, h, 1.2f), basalt);
                py.transform.localRotation = Quaternion.Euler(broken ? 8f : 0f, -a * Mathf.Rad2Deg, broken ? 11f : 0f);
                if (!broken) Part(py.transform, PrimitiveType.Cube, new Vector3(0, 0.3f, 0.51f), new Vector3(0.15f, 0.5f, 0.02f), glow);
                var col = py.AddComponent<BoxCollider>();
                var ob = py.AddComponent<NavMeshObstacle>(); ob.carving = true; ob.shape = NavMeshObstacleShape.Box; ob.size = Vector3.one * 1.1f;
            }
            // The collapsed dome at the back, and a floor of plates.
            var dome = Part(site, PrimitiveType.Sphere, new Vector3(0, -2f, 30f), new Vector3(22f, 14f, 14f), basalt);
            dome.AddComponent<MeshCollider>();
            for (int k = 0; k < 12; k++)
            {
                float a = k * 0.52f, r = 6f + (k % 4) * 4f;
                Part(site, PrimitiveType.Cube, new Vector3(Mathf.Cos(a) * r, 0.04f, Mathf.Sin(a) * r), new Vector3(3.6f, 0.08f, 3.6f), Mat("Hull Plate", Slate, 0.7f))
                    .transform.localRotation = Quaternion.Euler(0, k * 17f, 0);
            }
            // Four pods the Husks come out of.
            for (int k = 0; k < 4; k++)
            {
                float a = Mathf.PI * 0.25f + k * Mathf.PI * 0.5f;
                Vector3 pp = new Vector3(Mathf.Cos(a) * 15f, 0, Mathf.Sin(a) * 15f);
                var pod = new GameObject($"Dead Pod {k + 1}");
                pod.transform.SetParent(site, false);
                pod.transform.localPosition = pp;
                Part(pod.transform, PrimitiveType.Capsule, new Vector3(0, 1.3f, 0), new Vector3(1.4f, 1.3f, 1.4f), Mat("Pod", Color.Lerp(Basalt, SignalCyan, 0.12f), 0.9f));
                Part(pod.transform, PrimitiveType.Cube, new Vector3(0, 1.3f, 0.66f), new Vector3(0.1f, 1.8f, 0.05f), glow);
            }
            Glyphs(site, new Vector3(0, 4f, 22f), 1.6f, "the spiral again, huge, over the broken dome, and inside it a single word you can almost read");
            AddWorldMarker(site.gameObject, "broken_site", "the broken site", 30f).discoverable = true;
            // Greg's stone and its wall are built with the settlements (WorldBuilder.Settlements.cs); Greg himself
            // waits in his tent in the town on the rock east of Watch Hill (WorldBuilder.Bandits.cs).
            BuildGregsTown(terrain, root);

            // ---- Across the river: the Reborn town (WorldBuilder.Reborn.cs) ----
            BuildRebornTown(terrain);
        }
    }
}
