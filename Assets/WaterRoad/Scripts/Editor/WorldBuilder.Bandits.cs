using UnityEngine;
using UnityEngine.AI;
using WaterRoad.World;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// Greg's town (Bruce 12-14): a sheer rock east of Watch Hill that only one bridge reaches, from the
    /// summit over the plunge pool. On top, his bandits keep an industrial yard: sheds, a forge with a tall
    /// chimney, stacked stores nobody on the river could have made, a water tower and a crane whose cable
    /// goes down over the edge to nowhere anyone has seen. At the back stands Greg's tent, where he waits
    /// with his two Commanders.
    ///
    /// No hordes (there is no crowd control yet): one or two bandits to a spot, at least 16 m apart, and
    /// they stand their ground (wander 0) instead of drifting into each other.
    /// </summary>
    public static partial class WorldBuilder
    {
        static Vector3 RockAt(Terrain terrain, float x, float z) => new Vector3(x, terrain.SampleHeight(new Vector3(x, 0, z)), z);

        static void BanditExclusions()
        {
            exclusions.Add((Wilds.Rock, 60f));
            for (float t = 0f; t <= 1f; t += 0.1f) exclusions.Add((Vector2.Lerp(Wilds.BridgeHill, Wilds.BridgeRock, t), 5f));
            exclusions.Add((Vector2.Lerp(Wilds.HillTop + new Vector2(7f, 1.5f), Wilds.BridgeHill, 0.5f), 4f));
        }

        static void BuildGregsTown(Terrain terrain, Transform plains)
        {
            var root = new GameObject("Greg's Town").transform;
            root.SetParent(plains);
            var spawners = GameObject.Find("Spawners")?.transform ?? root;

            Material wood = Mat("Bark", Bark, 0.1f), plank = Mat("Bridge Plank", Hex(0x5A4330), 0.08f), rope = Mat("Rope", Hex(0xB59E72), 0.05f);
            Material iron = Mat("Rusted Iron", Hex(0x6E4A36), 0.35f), sheet = Mat("Corrugated Sheet", Hex(0x7C7F82), 0.45f), steel = Mat("Steel", Hex(0x5D6673), 0.55f);
            Material hide = Mat("Tent Hide", Color.Lerp(Ochre, Bark, 0.4f), 0.05f), red = Mat("Bandit Red", Hex(0xA8322A), 0.05f);
            Material crate = Mat("Crate Wood", Hex(0x8A6A44), 0.08f), tin = Mat("Tin", Hex(0xA9ADB0), 0.7f), dark = Mat("Doorway", Hex(0x16130F), 0.02f);
            Material flame = Emissive("Fire", SunlitGold, 2.5f);

            // ================= The bridge =================
            var bridge = new GameObject("Greg's Bridge").transform; bridge.SetParent(root);
            Vector2 a2 = Wilds.BridgeHill, b2 = Wilds.BridgeRock;
            Vector3 a = new Vector3(a2.x, BridgeY(0f), a2.y), b = new Vector3(b2.x, BridgeY(1f), b2.y);
            Vector3 along = b - a;
            float len = along.magnitude;
            Quaternion rot = Quaternion.LookRotation(along.normalized);
            // The deck: one walkable slab (the collider the navmesh bakes) under cross planks.
            var deck = Part(bridge, PrimitiveType.Cube, Vector3.zero, new Vector3(Wilds.BridgeHalf * 2f, 0.18f, len + 0.6f), plank);
            deck.transform.SetPositionAndRotation((a + b) * 0.5f - rot * Vector3.up * 0.09f, rot);
            deck.AddComponent<BoxCollider>();
            deck.isStatic = true;
            Vector3 right = rot * Vector3.right;
            int planks = Mathf.CeilToInt(len / 0.9f);
            for (int k = 0; k <= planks; k++)
            {
                Vector3 p = Vector3.Lerp(a, b, k / (float)planks) + Vector3.up * 0.02f;
                var pl = Part(bridge, PrimitiveType.Cube, Vector3.zero, new Vector3(Wilds.BridgeHalf * 2f + 0.3f, 0.07f, 0.5f), k % 3 == 0 ? wood : plank);
                pl.transform.SetPositionAndRotation(p, rot * Quaternion.Euler(0, (k * 37 % 7 - 3) * 0.6f, 0));
            }
            // Posts and two ropes each side (a rail you can't fall through: a thin wall of collider).
            int posts = Mathf.CeilToInt(len / 3.2f);
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 off = right * side * (Wilds.BridgeHalf + 0.12f);
                for (int k = 0; k <= posts; k++)
                {
                    Vector3 p = Vector3.Lerp(a, b, k / (float)posts) + off;
                    var post = Part(bridge, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.16f, 0.65f, 0.16f), wood);
                    post.transform.position = p + Vector3.up * 0.55f;
                }
                foreach (float hgt in new[] { 0.55f, 1.05f })
                {
                    var r = Part(bridge, PrimitiveType.Cube, Vector3.zero, new Vector3(0.05f, 0.05f, len), rope);
                    r.transform.SetPositionAndRotation((a + b) * 0.5f + off + Vector3.up * hgt, rot);
                }
                var rail = new GameObject("Rail").transform; rail.SetParent(bridge);
                rail.SetPositionAndRotation((a + b) * 0.5f + off + Vector3.up * 0.7f, rot);
                rail.gameObject.AddComponent<BoxCollider>().size = new Vector3(0.2f, 1.4f, len);
            }
            // Two trestles down into the gorge, and stone piers at each end.
            foreach (float t in new[] { 0.36f, 0.66f })
            {
                Vector3 top = Vector3.Lerp(a, b, t);
                Vector3 foot = top; foot.y = terrain.SampleHeight(top);
                float h = top.y - foot.y;
                if (h < 3f) continue;
                foreach (int side in new[] { -1, 1 })
                {
                    var leg = Part(bridge, PrimitiveType.Cube, Vector3.zero, new Vector3(0.35f, h + 1f, 0.35f), wood);
                    leg.transform.position = (top + foot) * 0.5f + right * side * (Wilds.BridgeHalf + 0.5f) - Vector3.up * 0.5f;
                    leg.transform.rotation = rot * Quaternion.Euler(0, 0, side * 4f);
                }
                for (float y = foot.y + 4f; y < top.y - 1f; y += 7f)
                {
                    var brace = Part(bridge, PrimitiveType.Cube, Vector3.zero, new Vector3(Wilds.BridgeHalf * 2f + 1.6f, 0.22f, 0.22f), wood);
                    brace.transform.SetPositionAndRotation(new Vector3(top.x, y, top.z), rot * Quaternion.Euler(0, 0, (y % 2 < 1 ? 30f : -30f)));
                }
            }
            AddWorldMarker(new GameObject("Marker curio_gregs_bridge"), "curio_gregs_bridge", "Greg's bridge", 6f).transform.position = Vector3.Lerp(a, b, 0.45f);

            // ================= The rim fence (with a gap for the bridge) =================
            var fence = new GameObject("Rim Fence").transform; fence.SetParent(root);
            float gateAng = Mathf.Atan2(b2.y - Wilds.Rock.y, b2.x - Wilds.Rock.x);
            const int segs = 96;
            for (int k = 0; k < segs; k++)
            {
                float a0 = k * Mathf.PI * 2f / segs, a1 = (k + 1) * Mathf.PI * 2f / segs, am = (a0 + a1) * 0.5f;
                if (Mathf.Abs(Mathf.DeltaAngle(am * Mathf.Rad2Deg, gateAng * Mathf.Rad2Deg)) < 4.5f) continue;
                Vector2 p0 = Wilds.Rock + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * (Wilds.RockRadius(a0) * 0.975f - 2.6f);
                Vector2 p1 = Wilds.Rock + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * (Wilds.RockRadius(a1) * 0.975f - 2.6f);
                Vector3 q0 = RockAt(terrain, p0.x, p0.y), q1 = RockAt(terrain, p1.x, p1.y);
                Vector3 mid = (q0 + q1) * 0.5f;
                Vector3 d = q1 - q0; d.y = 0;
                var seg = new GameObject("Fence").transform; seg.SetParent(fence);
                seg.SetPositionAndRotation(mid, Quaternion.LookRotation(d.normalized));
                Part(seg, PrimitiveType.Cube, new Vector3(0, 0.6f, -d.magnitude * 0.5f), new Vector3(0.14f, 1.2f, 0.14f), steel);
                Part(seg, PrimitiveType.Cube, new Vector3(0, 1.05f, 0), new Vector3(0.06f, 0.08f, d.magnitude), iron);
                Part(seg, PrimitiveType.Cube, new Vector3(0, 0.55f, 0), new Vector3(0.06f, 0.08f, d.magnitude), iron);
                var col = seg.gameObject.AddComponent<BoxCollider>();
                col.center = new Vector3(0, 0.9f, 0); col.size = new Vector3(0.3f, 1.8f, d.magnitude + 0.2f);
            }
            // Rough rock buttresses down the cliffs, so the sides read as stone and not stretched grass.
            Material cliff = Mat("Cliff Rock", Hex(0x6A665E), 0.1f);
            var rng = new System.Random(Seed + 1214);
            for (int k = 0; k < 34; k++)
            {
                float ang = k * Mathf.PI * 2f / 34f + (float)rng.NextDouble() * 0.1f;
                if (Mathf.Abs(Mathf.DeltaAngle(ang * Mathf.Rad2Deg, gateAng * Mathf.Rad2Deg)) < 8f) continue;
                Vector2 e = Wilds.Rock + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * (Wilds.RockRadius(ang) + 1.5f);
                float foot = terrain.SampleHeight(new Vector3(e.x, 0, e.y));
                float h = Wilds.RockTop - foot;
                if (h < 4f) continue;
                var bt = Part(root, PrimitiveType.Cube, Vector3.zero, new Vector3(5f + (float)rng.NextDouble() * 5f, h, 4f + (float)rng.NextDouble() * 3f), cliff);
                bt.transform.SetPositionAndRotation(new Vector3(e.x, foot + h * 0.5f - 1.2f, e.y), Quaternion.Euler((float)rng.NextDouble() * 6f - 3f, -ang * Mathf.Rad2Deg + 90f, (float)rng.NextDouble() * 6f - 3f));
            }

            // ================= The gate =================
            Vector3 gate = RockAt(terrain, b2.x + 3f, b2.y);
            var gt = new GameObject("Town Gate").transform; gt.SetParent(root);
            gt.SetPositionAndRotation(gate, Quaternion.LookRotation(along.normalized * -1f));
            foreach (int side in new[] { -1, 1 })
            {
                Part(gt, PrimitiveType.Cube, new Vector3(side * 2.4f, 2.6f, 0), new Vector3(0.45f, 5.2f, 0.45f), iron);
                TorchPost(gt, new Vector3(side * 3.4f, 0, 0.6f), flame);
            }
            Part(gt, PrimitiveType.Cube, new Vector3(0, 5.1f, 0), new Vector3(5.6f, 0.4f, 0.5f), iron);
            Part(gt, PrimitiveType.Cube, new Vector3(0, 4.3f, -0.05f), new Vector3(2.6f, 1f, 0.06f), red);   // the red cloth

            // ================= The yard =================
            Shed(terrain, root, 1583f, 577f, 12f, 7f, 4.2f, 8f, sheet, iron, dark, "Forge");
            Chimney(terrain, root, 1588f, 580f, 13f, iron, flame);
            Shed(terrain, root, 1578f, 529f, 14f, 7f, 4f, -6f, sheet, iron, dark, "Stores");
            Shed(terrain, root, 1607f, 581f, 13f, 6.5f, 3.6f, -4f, sheet, iron, dark, "Bunkhouse");
            Shed(terrain, root, 1606f, 526f, 10f, 7f, 4.4f, 10f, sheet, iron, dark, "Workshop");
            WaterTower(terrain, root, 1593f, 546f, steel, iron);
            Crane(terrain, root, 1596f, 515f, wood, rope, iron);
            // The stores: crates, barrels and tins, more than the river has ever made.
            (float x, float z, int n)[] stacks = { (1570f, 538f, 4), (1587f, 536f, 3), (1600f, 571f, 3), (1615f, 536f, 4), (1572f, 566f, 2) };
            foreach (var st in stacks)
                for (int k = 0; k < st.n; k++)
                {
                    Vector3 p = RockAt(terrain, st.x + (k % 2) * 1.3f, st.z + (k / 2) * 1.2f) + Vector3.up * (0.5f + (k >= 2 && k % 3 == 2 ? 1f : 0f));
                    var c = Part(root, PrimitiveType.Cube, Vector3.zero, Vector3.one * 1.05f, crate);
                    c.transform.SetPositionAndRotation(p, Quaternion.Euler(0, k * 13f, 0));
                    c.AddComponent<BoxCollider>();
                }
            (float x, float z)[] barrels = { (1574f, 541f), (1575f, 543f), (1603f, 568f), (1618f, 540f), (1619f, 542f), (1590f, 583f) };
            foreach (var br in barrels)
            {
                var c = Part(root, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.8f, 0.55f, 0.8f), iron);
                c.transform.position = RockAt(terrain, br.x, br.z) + Vector3.up * 0.55f;
                c.AddComponent<CapsuleCollider>();
            }
            // A table of opened tins by the stores, and spear racks by the gate.
            Vector3 tbl = RockAt(terrain, 1583f, 545f);
            Part(root, PrimitiveType.Cube, tbl + Vector3.up * 0.8f, new Vector3(2.4f, 0.1f, 1.1f), wood).AddComponent<BoxCollider>();
            for (int k = 0; k < 7; k++)
                Part(root, PrimitiveType.Cylinder, tbl + new Vector3(-0.9f + k * 0.3f, 0.92f, (k % 2) * 0.3f - 0.15f), new Vector3(0.14f, 0.07f, 0.14f), tin);
            foreach (float z in new[] { 545f, 557f })
                for (int k = 0; k < 6; k++)
                {
                    var sp = Part(root, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.06f, 1.2f, 0.06f), wood);
                    sp.transform.SetPositionAndRotation(RockAt(terrain, 1563f + k * 0.4f, z) + Vector3.up * 1.15f, Quaternion.Euler(0, 0, 12f));
                }
            Vector3 fire = RockAt(terrain, 1597f, 560f);
            Fire(root, fire, true, "Yard Fire");
            AddWorldMarker(new GameObject("Marker curio_greg_stores"), "curio_greg_stores", "Greg's stores", 5f).transform.position = tbl;
            AddWorldMarker(new GameObject("Marker curio_greg_crane"), "curio_greg_crane", "the crane over the edge", 5f).transform.position = RockAt(terrain, 1596f, 517f);
            var town = new GameObject("Marker gregs_town");
            town.transform.SetParent(root);
            town.transform.position = RockAt(terrain, Wilds.Rock.x, Wilds.Rock.y);
            AddWorldMarker(town, "gregs_town", "Greg's town", 40f).discoverable = true;

            // ================= Greg's tent =================
            BuildGregTent(terrain, root, hide, wood, red, crate, tin, flame);

            // ================= Who stands where =================
            // Levels 9 and 10: the hardest of the Plains short of Greg. Spots 16 m and more apart.
            void S(string name, string enemy, float x, float z, int minL, int maxL, int count, string camp = null)
            {
                Spawner(spawners, terrain, name, enemy, x, z - WorldLayout.RiverZ(x), minL, maxL, count, count > 1 ? 2f : 0.8f, camp != null, camp, null, 300f).wander = 0f;
            }
            S("Bandits Gate", "raider", 1566f, 561f, 9, 9, 2, "town_gate");
            S("Bandit Forge", "raider", 1583f, 569f, 9, 10, 1);
            S("Bandit Stores", "raider_archer", 1585f, 538f, 9, 9, 1);
            S("Bandit Yard", "raider", 1599f, 557f, 10, 10, 1);
            S("Bandits Bunkhouse", "raider", 1613f, 575f, 10, 10, 2, "town_bunks");
            S("Bandit Workshop", "raider_archer", 1606f, 535f, 10, 10, 1);
        }

        static void TorchPost(Transform parent, Vector3 local, Material flame)
        {
            var t = new GameObject("Torch").transform; t.SetParent(parent, false); t.localPosition = local;
            Part(t, PrimitiveType.Cylinder, new Vector3(0, 1.3f, 0), new Vector3(0.12f, 1.3f, 0.12f), Mat("Bark", Bark, 0.1f));
            Part(t, PrimitiveType.Cube, new Vector3(0, 2.7f, 0), new Vector3(0.28f, 0.34f, 0.28f), flame).transform.localRotation = Quaternion.Euler(20, 45, 0);
            var l = new GameObject("Torchlight").AddComponent<Light>();
            l.transform.SetParent(t, false); l.transform.localPosition = new Vector3(0, 3f, 0);
            l.type = LightType.Point; l.color = SunlitGold; l.range = 9f; l.intensity = 1.4f; l.shadows = LightShadows.None;
        }

        /// <summary>A sheet-metal shed: walls, a door, a ridged roof. Solid (the navmesh goes round it).</summary>
        static void Shed(Terrain terrain, Transform parent, float x, float z, float w, float d, float h, float yaw, Material sheet, Material iron, Material dark, string name)
        {
            var s = new GameObject(name).transform; s.SetParent(parent);
            s.SetPositionAndRotation(RockAt(terrain, x, z) - Vector3.up * 0.2f, Quaternion.Euler(0, yaw, 0));
            var body = Part(s, PrimitiveType.Cube, new Vector3(0, h * 0.5f, 0), new Vector3(w, h, d), sheet);
            body.AddComponent<BoxCollider>();
            body.isStatic = true;
            foreach (int side in new[] { -1, 1 })
                Part(s, PrimitiveType.Cube, new Vector3(0, h + 0.65f, side * d * 0.26f), new Vector3(w + 0.5f, 0.12f, d * 0.6f), iron)
                    .transform.localRotation = Quaternion.Euler(side * -22f, 0, 0);
            Part(s, PrimitiveType.Cube, new Vector3(0, h * 0.38f, -d * 0.5f - 0.02f), new Vector3(1.8f, h * 0.76f, 0.05f), dark);
            for (int k = 0; k < Mathf.FloorToInt(w / 1.2f); k++)   // the ribs of the sheet
                Part(s, PrimitiveType.Cube, new Vector3(-w * 0.5f + 0.6f + k * 1.2f, h * 0.5f, -d * 0.5f - 0.03f), new Vector3(0.06f, h, 0.04f), iron);
        }

        static void Chimney(Terrain terrain, Transform parent, float x, float z, float h, Material iron, Material flame)
        {
            Vector3 p = RockAt(terrain, x, z);
            var c = Part(parent, PrimitiveType.Cylinder, p + Vector3.up * h * 0.5f, new Vector3(1.1f, h * 0.5f, 1.1f), iron);
            c.AddComponent<CapsuleCollider>();
            Part(parent, PrimitiveType.Cylinder, p + Vector3.up * (h + 0.1f), new Vector3(0.9f, 0.08f, 0.9f), flame);
            var l = new GameObject("Forge Light").AddComponent<Light>();
            l.transform.SetParent(parent); l.transform.position = p + new Vector3(-2f, 1.5f, -4f);
            l.type = LightType.Point; l.color = new Color(1f, 0.55f, 0.25f); l.range = 10f; l.intensity = 1.8f; l.shadows = LightShadows.None;
        }

        static void WaterTower(Terrain terrain, Transform parent, float x, float z, Material steel, Material iron)
        {
            Vector3 p = RockAt(terrain, x, z);
            var t = new GameObject("Water Tower").transform; t.SetParent(parent); t.position = p;
            foreach (var c in new[] { new Vector2(-1.6f, -1.6f), new Vector2(1.6f, -1.6f), new Vector2(-1.6f, 1.6f), new Vector2(1.6f, 1.6f) })
            {
                var leg = Part(t, PrimitiveType.Cube, new Vector3(c.x, 3.5f, c.y), new Vector3(0.25f, 7f, 0.25f), iron);
                leg.AddComponent<BoxCollider>();
            }
            Part(t, PrimitiveType.Cylinder, new Vector3(0, 8.6f, 0), new Vector3(4.2f, 1.6f, 4.2f), steel);
            Part(t, PrimitiveType.Cylinder, new Vector3(0, 10.3f, 0), new Vector3(4.4f, 0.1f, 4.4f), iron);
        }

        /// <summary>An A-frame crane at the south rim, its cable going down over the edge. Nobody says what comes up it.</summary>
        static void Crane(Terrain terrain, Transform parent, float x, float z, Material wood, Material rope, Material iron)
        {
            Vector3 p = RockAt(terrain, x, z);
            var c = new GameObject("Crane").transform; c.SetParent(parent); c.position = p;
            c.rotation = Quaternion.LookRotation(new Vector3(x - Wilds.Rock.x, 0, z - Wilds.Rock.y).normalized);
            foreach (int side in new[] { -1, 1 })
                Part(c, PrimitiveType.Cube, new Vector3(side * 1.4f, 3.6f, 1.2f), new Vector3(0.3f, 7.6f, 0.3f), wood).transform.localRotation = Quaternion.Euler(22f, 0, side * -10f);
            Part(c, PrimitiveType.Cube, new Vector3(0, 7.1f, 4f), new Vector3(0.3f, 0.3f, 6f), wood);
            Part(c, PrimitiveType.Cylinder, new Vector3(0, 0.8f, -1f), new Vector3(1.2f, 0.6f, 1.2f), iron).transform.localRotation = Quaternion.Euler(0, 0, 90);
            float drop = Wilds.RockTop - terrain.SampleHeight(c.TransformPoint(new Vector3(0, 0, 6.8f))) + 6f;
            Part(c, PrimitiveType.Cylinder, new Vector3(0, 7f - drop * 0.5f, 6.8f), new Vector3(0.05f, drop * 0.5f, 0.05f), rope);
            var col = c.gameObject.AddComponent<BoxCollider>(); col.center = new Vector3(0, 1f, 0); col.size = new Vector3(3.4f, 2f, 2.5f);
        }

        /// <summary>Greg's tent: a long hide tent open to the west, a rug, his table and chair, and stores.</summary>
        static void BuildGregTent(Terrain terrain, Transform parent, Material hide, Material wood, Material red, Material crate, Material tin, Material flame)
        {
            Vector3 c = RockAt(terrain, Wilds.GregTent.x, Wilds.GregTent.y);
            var t = new GameObject("Greg's Tent").transform; t.SetParent(parent);
            t.SetPositionAndRotation(c, Quaternion.Euler(0, 90f, 0));   // forward (+Z local) is east: the open end faces the yard
            const float L = 15f, W = 12f, H = 6.5f;
            // Two great slopes of hide meeting at the ridge, and a closed back.
            foreach (int side in new[] { -1, 1 })
            {
                float slope = Mathf.Sqrt((W * 0.5f) * (W * 0.5f) + H * H);
                float ang = Mathf.Atan2(H, W * 0.5f) * Mathf.Rad2Deg;
                var roof = Part(t, PrimitiveType.Cube, new Vector3(side * W * 0.25f, H * 0.5f, 0), new Vector3(slope, 0.12f, L), hide);
                roof.transform.localRotation = Quaternion.Euler(0, 0, side * -ang);
                roof.AddComponent<BoxCollider>();
                // Low walls under the eaves so nobody walks out through the side.
                var wall = Part(t, PrimitiveType.Cube, new Vector3(side * (W * 0.5f - 0.2f), 0.6f, 0), new Vector3(0.12f, 1.2f, L), hide);
                wall.AddComponent<BoxCollider>();
            }
            var back = Part(t, PrimitiveType.Cube, new Vector3(0, H * 0.35f, L * 0.5f), new Vector3(W, H * 0.7f, 0.12f), hide);
            back.AddComponent<BoxCollider>();
            Part(t, PrimitiveType.Cylinder, new Vector3(0, H, 0), new Vector3(0.22f, L * 0.5f, 0.22f), wood).transform.localRotation = Quaternion.Euler(90, 0, 0);
            foreach (float z in new[] { -L * 0.5f + 0.3f, 0f, L * 0.5f - 0.3f })
                Part(t, PrimitiveType.Cylinder, new Vector3(0, H * 0.5f, z), new Vector3(0.25f, H * 0.5f, 0.25f), wood).AddComponent<CapsuleCollider>();
            // A red rug, Greg's table and chair, crates of tins along the back.
            Part(t, PrimitiveType.Cube, new Vector3(0, 0.03f, 1f), new Vector3(6f, 0.04f, 9f), red);
            Part(t, PrimitiveType.Cube, new Vector3(-3.2f, 0.8f, 4.6f), new Vector3(2.6f, 0.1f, 1.2f), wood);
            Part(t, PrimitiveType.Cube, new Vector3(0, 0.7f, 6.2f), new Vector3(1.2f, 1.4f, 1f), wood);   // the chair
            Part(t, PrimitiveType.Cube, new Vector3(0, 1.8f, 6.6f), new Vector3(1.2f, 1.2f, 0.15f), wood);
            for (int k = 0; k < 5; k++)
            {
                var cr = Part(t, PrimitiveType.Cube, new Vector3(3.3f + (k % 2) * 1.1f, 0.5f + (k / 2) * 0.0f, 2.5f + k * 1.15f), Vector3.one * 1f, crate);
                cr.transform.localRotation = Quaternion.Euler(0, k * 11f, 0);
                cr.AddComponent<BoxCollider>();
            }
            for (int k = 0; k < 5; k++)
                Part(t, PrimitiveType.Cylinder, new Vector3(-3.9f + k * 0.28f, 0.92f, 4.6f), new Vector3(0.14f, 0.07f, 0.14f), tin);
            foreach (float x in new[] { -3.5f, 3.5f })
            {
                var l = new GameObject("Tent Lamp").AddComponent<Light>();
                l.transform.SetParent(t, false); l.transform.localPosition = new Vector3(x, 3.2f, 1f);
                l.type = LightType.Point; l.color = new Color(1f, 0.74f, 0.45f); l.range = 9f; l.intensity = 1.5f; l.shadows = LightShadows.None;
                Part(t, PrimitiveType.Cube, new Vector3(x, 3f, 1f), new Vector3(0.25f, 0.3f, 0.25f), flame);
            }
            foreach (int side in new[] { -1, 1 }) TorchPost(t, new Vector3(side * (W * 0.5f + 0.8f), 0, -L * 0.5f - 0.8f), flame);
            AddWorldMarker(t.gameObject, "gregs_tent", "Greg's tent", 9f).discoverable = true;

            // Greg and his two Commanders, one camp: touch one and all three come.
            var spawners = GameObject.Find("Spawners")?.transform ?? parent;
            Vector2 g = Wilds.GregTent;
            Spawner(spawners, terrain, "Greg", "greg", g.x + 3.5f, g.y - WorldLayout.RiverZ(g.x + 3.5f), 12, 12, 1, 0.5f, true, "greg", "Greg", 1800f).wander = 0f;
            Spawner(spawners, terrain, "Commander Hask", "bandit_commander", g.x - 1f, g.y - 3.2f - WorldLayout.RiverZ(g.x - 1f), 11, 11, 1, 0.5f, true, "greg", "Commander Hask", 1800f).wander = 0f;
            Spawner(spawners, terrain, "Commander Dell", "bandit_commander", g.x - 1f, g.y + 3.2f - WorldLayout.RiverZ(g.x - 1f), 11, 11, 1, 0.5f, true, "greg", "Commander Dell", 1800f).wander = 0f;
        }
    }
}
