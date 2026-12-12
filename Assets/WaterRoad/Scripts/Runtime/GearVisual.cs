using System.Collections.Generic;
using UnityEngine;
using WaterRoad.Data;

namespace WaterRoad
{
    /// <summary>
    /// Shows worn gear on a player: something in the main hand, the off hand, on the head and a
    /// chest tint. Blocked out from primitives in the item's colour until the art pass (the design
    /// doc's MVP art scope: only these four slots get models).
    /// </summary>
    public sealed class GearVisual : MonoBehaviour
    {
        static readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();
        Transform root;
        string current;

        public static void Apply(PlayerCharacter pc, string appearance)
        {
            if (NetworkBootstrap.IsHeadless || pc == null) return;
            var gv = pc.GetComponent<GearVisual>() ?? pc.gameObject.AddComponent<GearVisual>();
            gv.Show(appearance ?? "");
        }

        static Material Mat(Color c)
        {
            if (mats.TryGetValue(c, out Material m) && m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", 0.15f);
            return mats[c] = m;
        }

        void Part(PrimitiveType t, Vector3 pos, Vector3 scale, Color c, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(t);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localEulerAngles = euler;
            go.GetComponent<Renderer>().sharedMaterial = Mat(c);
        }

        void Show(string appearance)
        {
            if (appearance == current) return;
            current = appearance;
            if (root != null) Destroy(root.gameObject);
            root = new GameObject("Gear").transform;
            root.SetParent(transform, false);
            string[] ids = appearance.Split('|');
            GameData gd = GameData.Get();
            ItemDef main = ids.Length > 0 ? gd.Item(ids[0]) : null, off = ids.Length > 1 ? gd.Item(ids[1]) : null;
            ItemDef head = ids.Length > 2 ? gd.Item(ids[2]) : null, chest = ids.Length > 3 ? gd.Item(ids[3]) : null;
            if (main != null)
            {
                if (main.ranged) Part(PrimitiveType.Cube, new Vector3(0.42f, 1.05f, 0.18f), new Vector3(0.04f, 1.1f, 0.06f), main.color, new Vector3(0, 0, 6));
                else
                {
                    float len = main.range > 3f ? 1.7f : 0.75f;
                    Part(PrimitiveType.Cube, new Vector3(0.42f, 0.95f, 0.28f + len * 0.35f), new Vector3(0.07f, 0.07f, len), main.color, new Vector3(-25, 0, 0));
                }
            }
            if (off != null) Part(PrimitiveType.Cylinder, new Vector3(-0.45f, 1.0f, 0.15f), new Vector3(0.55f, 0.04f, 0.55f), off.color, new Vector3(0, 0, 90));
            if (head != null) Part(PrimitiveType.Sphere, new Vector3(0, 1.72f, 0), new Vector3(0.48f, 0.26f, 0.48f), head.color);
            if (chest != null) Part(PrimitiveType.Cube, new Vector3(0, 1.22f, 0), new Vector3(0.66f, 0.5f, 0.5f), chest.color);
        }
    }
}
