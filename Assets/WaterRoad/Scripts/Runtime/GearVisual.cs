using System.Collections.Generic;
using UnityEngine;
using WaterRoad.Data;

namespace WaterRoad
{
    /// <summary>
    /// Shows worn gear on a player. On the modular body (HumanBodies) every visible slot becomes a clothing
    /// piece and the weapon and shield go on the hands; on the old body only the main hand, off hand, head
    /// and a chest tint show, blocked out from primitives in the item's colour; with no body at all, the
    /// same primitives stand round the capsule.
    /// </summary>
    public sealed class GearVisual : MonoBehaviour
    {
        static readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();
        Transform root;
        string current;
        readonly List<GameObject> gearParts = new List<GameObject>();

        public static void Apply(PlayerCharacter pc, string appearance, bool force = false)
        {
            if (NetworkBootstrap.IsHeadless || pc == null) return;
            var gv = pc.GetComponent<GearVisual>() ?? pc.gameObject.AddComponent<GearVisual>();
            if (force) gv.current = null;
            gv.Show(appearance ?? "");
        }

        /// <summary>The items in an Appearance string, in HumanBodies.AppearanceSlots order.</summary>
        public static ItemDef[] Items(string appearance)
        {
            string[] ids = (appearance ?? "").Split('|');
            GameData gd = GameData.Get();
            var worn = new ItemDef[HumanBodies.AppearanceSlots.Length];
            for (int i = 0; i < worn.Length && i < ids.Length; i++) worn[i] = gd != null && ids[i].Length > 0 ? gd.Item(ids[i]) : null;
            return worn;
        }

        static Material Mat(Color c)
        {
            if (mats.TryGetValue(c, out Material m) && m != null) return m;
            m = WaterRoad.World.Look.Make(c, 0.15f, WaterRoad.World.Look.Kind.Person);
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
            foreach (GameObject g in gearParts) if (g != null) Destroy(g);
            gearParts.Clear();
            root = new GameObject("Gear").transform;
            root.SetParent(transform, false);
            string[] ids = appearance.Split('|');
            GameData gd = GameData.Get();
            ItemDef main = ids.Length > 0 ? gd.Item(ids[0]) : null, off = ids.Length > 1 ? gd.Item(ids[1]) : null;
            ItemDef head = ids.Length > 2 ? gd.Item(ids[2]) : null, chest = ids.Length > 3 ? gd.Item(ids[3]) : null;
            PersonBody body = GetComponent<PlayerCharacter>()?.Person;
            if (body != null && body.Human != null)
            {
                body.Dress(body.Look, Items(appearance));
                OnBody(body, main, off, null, null);
                return;
            }
            if (body != null) { OnBody(body, main, off, head, chest); return; }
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

        /// <summary>Gear on the animated body: weapons in the hands (the rig's hand-prop bones hold a
        /// weapon along their +Y, the way the pack's own props sit), the hat on the head bone, and worn
        /// chest gear as the colour of the wrap.</summary>
        void OnBody(PersonBody body, ItemDef main, ItemDef off, ItemDef head, ItemDef chest)
        {
            Transform Holder(Transform bone, string name)
            {
                var h = new GameObject(name).transform;
                h.SetParent(bone, false);
                return h;
            }
            if (main != null)
            {
                Transform hand = Holder(body.Hand(true), "Gear Main");
                gearParts.Add(hand.gameObject);
                Transform keep = root;
                root = hand;
                if (main.ranged)
                {
                    // A bow: a stave across the grip, with a string.
                    Part(PrimitiveType.Cube, Vector3.zero, new Vector3(1.15f, 0.045f, 0.06f), main.color, new Vector3(0, 0, 0));
                    Part(PrimitiveType.Cube, new Vector3(0, -0.12f, 0), new Vector3(1.05f, 0.008f, 0.008f), new Color32(0xC9, 0xB4, 0x6A, 255));
                }
                else
                {
                    float len = main.range > 3f ? 1.7f : 0.75f;
                    Part(PrimitiveType.Cube, new Vector3(0, len * 0.38f, 0), new Vector3(0.055f, len, 0.055f), main.color);
                    if (len > 1f) Part(PrimitiveType.Cube, new Vector3(0, len * 0.88f, 0), new Vector3(0.07f, 0.18f, 0.03f), new Color32(0x8C, 0x8A, 0x82, 255));
                }
                root = keep;
            }
            if (off != null)
            {
                Transform hand = Holder(body.Hand(false), "Gear Off");
                gearParts.Add(hand.gameObject);
                Transform keep = root;
                root = hand;
                Part(PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.55f, 0.03f, 0.55f), off.color, new Vector3(90, 0, 0));
                root = keep;
            }
            if (head != null)
            {
                Transform bone = body.Head;
                Transform h = Holder(bone, "Gear Head");
                gearParts.Add(h.gameObject);
                // Placed in the character's frame at attach time: the head bone's own axes are the rig's.
                h.position = bone.position + transform.up * 0.16f;
                h.rotation = transform.rotation;
                Transform keep = root;
                root = h;
                Part(PrimitiveType.Sphere, Vector3.zero, new Vector3(0.3f, 0.16f, 0.3f), head.color);
                root = keep;
            }
            if (body.Human == null) body.ChestColour(chest != null ? chest.color : (Color?)null);
        }
    }
}
