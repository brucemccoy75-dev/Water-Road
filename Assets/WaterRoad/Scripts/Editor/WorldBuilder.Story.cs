using UnityEngine;
using WaterRoad.World;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// Milestone 7: the people of "Where Are We?" (Elder Oru, Dana Whitfield, the panicking strangers
    /// on the bank), the burned tree, and the architects' hidden markings (Glyphs).
    /// </summary>
    public static partial class WorldBuilder
    {
        static partial void SetPiecesStory(Terrain terrain)
        {
            var root = new GameObject("Story").transform;
            Vector3 c = VillageCenter;

            // The nudgers, at the Edge: a Stone Age elder at the hearth, a Modern engineer by the watch post.
            Person(terrain, root, "elder", "Oru", "Elder", null, c + new Vector3(-2.5f, 0, -3.2f), 30f, Hex(0x7A5A3A), Hex(0x5A4030));
            Person(terrain, root, "dana", "Dana Whitfield", "", null, c + new Vector3(30f, 0, 3f), 250f, Hex(0x5D6673), Hex(0x2B2D33));

            // Strangers from both Eras, waking on the bank around the start: on the water side of it,
            // clear of the Waking Stone (north-east) and Ruth's fire (north-west).
            string[] names = { "a man in a business suit", "a woman in furs", "a soaked boy", "a hunter with no spear", "a nurse in scrubs" };
            Color[] shirts = { Hex(0x2B2D33), Hex(0x8A6A4A), Hex(0x6E8FA0), Hex(0x6B4A32), Hex(0x6FA3A0) };
            for (int i = 0; i < names.Length; i++)
            {
                float a = 0.4f - i * 0.75f;
                Vector3 p = StartSpot + new Vector3(Mathf.Cos(a) * (7f + i), 0, Mathf.Sin(a) * (5f + i) + 3f);
                var t = Person(terrain, root, "waker" + (i + 1), names[i], "Waking", null, p, i * 70f, shirts[i], Hex(0x3A3A3A));
                t.displayName = char.ToUpper(names[i][0]) + names[i].Substring(1);
            }

            // Where the line begins: the shallows past the reeds.
            Marker(terrain, root, "waking_shallows", "the shallows", WorldLayout.OnBank(WorldLayout.WakeX - 6f, 11f), 6f);

            // The burned tree past the second stone, the spiral burned into its heartwood.
            Vector3 tree = WorldLayout.OnBank(585f, 92f);
            tree.y = terrain.SampleHeight(tree);
            var bt = new GameObject("Burned Tree");
            bt.transform.SetParent(root);
            bt.transform.position = tree;
            Material charcoal = Mat("Charcoal", Hex(0x1E1C1A), 0.05f);
            Part(bt.transform, PrimitiveType.Cylinder, new Vector3(0, 4f, 0), new Vector3(0.9f, 4f, 0.9f), charcoal);
            Part(bt.transform, PrimitiveType.Cylinder, new Vector3(0.5f, 7.5f, 0), new Vector3(0.35f, 2.4f, 0.35f), charcoal).transform.localRotation = Quaternion.Euler(0, 0, -28);
            Part(bt.transform, PrimitiveType.Cylinder, new Vector3(-0.4f, 7f, 0.2f), new Vector3(0.3f, 1.8f, 0.3f), charcoal).transform.localRotation = Quaternion.Euler(10, 0, 32);
            Spiral(bt.transform, new Vector3(0, 2.2f, 0.47f), 0.35f, Emissive("Ember Spiral", Hex(0xE2B65A), 1.2f), false);
            Glyphs(bt.transform, new Vector3(0, 3.6f, 0.46f), 0.5f, "a spiral in the burned tree's heartwood, still glowing");
            var m = AddWorldMarker(bt, "burned_tree", "the burned tree", 7f);
            m.discoverable = true;
            exclusions.Add((new Vector2(tree.x, tree.z), 6f));

            // The Ford Stone's crown carries the spiral.
            var ford = GameObject.Find("Monolith 2");
            if (ford != null) Glyphs(ford.transform, new Vector3(0, 7.2f, ford.transform.Find("Body") != null ? 0.44f : 0.58f), 0.45f, "the spiral on the Ford Stone's crown");

            // Wolf den: a glint in the ashes (the scorched shard, once) and markings under the rocks.
            Vector3 den = DenSpot + new Vector3(-3f, 0, -2f);
            den.y = terrain.SampleHeight(den);
            var glint = new GameObject("Glint in the Ashes");
            glint.transform.SetParent(root);
            glint.transform.position = den;
            Part(glint.transform, PrimitiveType.Cylinder, new Vector3(0, 0.03f, 0), new Vector3(1.6f, 0.03f, 1.6f), Mat("Ash", Hex(0x55524C), 0.05f));
            Part(glint.transform, PrimitiveType.Cube, new Vector3(0.2f, 0.08f, 0.1f), new Vector3(0.12f, 0.05f, 0.08f), Emissive("Shard Glint", Hex(0x5FE3E0), 0.8f));
            var node = glint.AddComponent<GatherNode>();
            node.id = "den_shard"; node.item = "scorched_shard"; node.verb = "Dig in the ashes"; node.min = node.max = 1;
            Glyphs(glint.transform, new Vector3(0, 0.6f, 1.2f), 0.4f, "spirals scratched into the den rocks by claws that were not claws");

            // Out on the Plains: the old carvings.
            Vector3 cv = WorldLayout.OnBank(1440f, -140f);
            cv.y = terrain.SampleHeight(cv);
            var carv = new GameObject("Plains Carvings");
            carv.transform.SetParent(root);
            carv.transform.position = cv;
            Material rock = Mat("Carving Rock", Color.Lerp(StoneGrey, Ochre, 0.25f), 0.1f);
            for (int i = 0; i < 5; i++)
            {
                float a = i * 1.256f;
                var r = Part(carv.transform, PrimitiveType.Cube, new Vector3(Mathf.Cos(a) * 4f, 1.1f, Mathf.Sin(a) * 4f), new Vector3(1.6f, 2.2f + (i % 2) * 0.8f, 0.6f), rock);
                r.transform.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg + 90f, (i - 2) * 3f);
                Spiral(r.transform, new Vector3(0, 0.15f, -0.52f), 0.25f, Mat("Cut Rock", Color.Lerp(StoneGrey, Basalt, 0.5f), 0.1f), true);
            }
            Glyphs(carv.transform, new Vector3(0, 1.6f, 0), 1.4f, "a map of light over the carvings: the river, five stones, and a broken sixth mark at the mountains' foot", true);
            AddWorldMarker(carv, "plains_carvings", "the old carvings", 12f).discoverable = true;
            exclusions.Add((new Vector2(cv.x, cv.z), 9f));
        }

        static void Marker(Terrain terrain, Transform parent, string id, string name, Vector3 p, float radius)
        {
            p.y = terrain.SampleHeight(p);
            var go = new GameObject("Marker " + id);
            go.transform.SetParent(parent);
            go.transform.position = p;
            AddWorldMarker(go, id, name, radius);
        }

        /// <summary>A spiral of small blocks on a face (z toward the viewer).</summary>
        static void Spiral(Transform parent, Vector3 centre, float size, Material m, bool scaleWithParent)
        {
            var go = new GameObject("Spiral");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = centre;
            if (scaleWithParent)
            {
                Vector3 ls = parent.lossyScale;
                go.transform.localScale = new Vector3(1f / ls.x, 1f / ls.y, 1f / ls.z);
            }
            for (int i = 0; i < 22; i++)
            {
                float a = i * 0.55f, r = size * i / 22f;
                Part(go.transform, PrimitiveType.Cube, new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0), new Vector3(0.05f, 0.05f, 0.03f) * (1f + size), m);
            }
        }

        /// <summary>Hidden architect markings: a glowing spiral and lines, seen only with Sight or a Lamp.</summary>
        static void Glyphs(Transform parent, Vector3 at, float size, string description, bool map = false)
        {
            var go = new GameObject("Glyph");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            Vector3 ls = parent.lossyScale;
            go.transform.localScale = new Vector3(1f / ls.x, 1f / ls.y, 1f / ls.z);
            Material light = Emissive("Glyph Light", SignalCyan, 0.9f);
            Spiral(go.transform, Vector3.zero, size, light, false);
            if (map)
            {
                // The valley in light, hovering over the stones: a river line and five dots, a broken sixth.
                for (int i = 0; i < 12; i++)
                    Part(go.transform, PrimitiveType.Cube, new Vector3(-3f + i * 0.5f, 1.2f + Mathf.Sin(i * 0.9f) * 0.25f, 0), new Vector3(0.5f, 0.04f, 0.04f), light);
                for (int i = 0; i < 5; i++)
                    Part(go.transform, PrimitiveType.Sphere, new Vector3(-2.6f + i * 1.2f, 1.6f, 0), Vector3.one * 0.14f, light);
                Part(go.transform, PrimitiveType.Cube, new Vector3(3.6f, 0.7f, 0), new Vector3(0.3f, 0.3f, 0.05f), light).transform.localRotation = Quaternion.Euler(0, 0, 45);
            }
            go.AddComponent<Glyph>().description = description;
        }
    }
}
