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

        /// <summary>Clothes, weapon and shield on a body that isn't a player's (a cutscene's stand-in).</summary>
        public static void Dress(PersonBody body, ItemDef[] worn)
        {
            if (body == null || body.Human == null || worn == null) return;
            var gv = body.gameObject.AddComponent<GearVisual>();
            gv.root = body.transform;
            body.Dress(body.Look, worn);
            gv.OnBody(body, worn.Length > 0 ? worn[0] : null, worn.Length > 1 ? worn[1] : null, null, null);
        }

        /// <summary>Only the weapon and shield, on a body that dresses itself (the Reborn, RebornWear).</summary>
        public static void Arm(PersonBody body, ItemDef main, ItemDef off)
        {
            if (body == null || body.Human == null || main == null && off == null) return;
            var gv = body.gameObject.AddComponent<GearVisual>();
            gv.root = body.transform;
            gv.OnBody(body, main, off, null, null);
        }

        static Material Mat(Color c)
        {
            if (mats.TryGetValue(c, out Material m) && m != null) return m;
            m = WaterRoad.World.Look.Make(c, 0.15f, WaterRoad.World.Look.Kind.Person);
            return mats[c] = m;
        }

        Transform Part(PrimitiveType t, Vector3 pos, Vector3 scale, Color c, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(t);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localEulerAngles = euler;
            go.GetComponent<Renderer>().sharedMaterial = Mat(c);
            return go.transform;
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
            int lightAt = System.Array.IndexOf(HumanBodies.AppearanceSlots, EquipSlot.Light);
            ItemDef light = lightAt >= 0 && ids.Length > lightAt ? gd.Item(ids[lightAt]) : null;
            CarryLight(light);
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

        /// <summary>
        /// The Light slot (12-14): what you carry lights the dark round you. No model is shown (Bruce 12-15:
        /// no floating candle/torch/orb). Since 12-17 it is a pool of light on the ground round you, like a
        /// torch held up (World.CarriedLight), not a point light over your shoulder, which only lit the top
        /// of your head. Reach and brightness grow with its strength; candles and torches flicker, an orb
        /// does not. Everyone sees everyone's.
        /// </summary>
        void CarryLight(ItemDef light)
        {
            if (light == null || light.light <= 0) return;
            var lg = new GameObject("Carried Light");
            lg.transform.SetParent(root, false);
            lg.transform.localPosition = new Vector3(-0.2f, 1.7f, 0.3f);   // held about shoulder high
            lg.AddComponent<WaterRoad.World.CarriedLight>().Set(light.light);
        }

        /// <summary>A long knife: a wrapped grip, a guard, and a thin blade that narrows to its point.</summary>
        void Knife(Color steel)
        {
            Part(PrimitiveType.Cube, Vector3.zero, new Vector3(0.026f, 0.12f, 0.022f), new Color32(0x3E, 0x34, 0x2A, 255));
            Part(PrimitiveType.Cube, new Vector3(0, 0.068f, 0), new Vector3(0.075f, 0.014f, 0.024f), new Color32(0x4A, 0x4A, 0x50, 255));
            Color c = Color.Lerp(steel, new Color32(0xB4, 0xB8, 0xBC, 255), 0.5f);
            Part(PrimitiveType.Cube, new Vector3(0, 0.19f, 0), new Vector3(0.034f, 0.24f, 0.008f), c);
            Part(PrimitiveType.Cube, new Vector3(0, 0.34f, 0), new Vector3(0.024f, 0.08f, 0.007f), c);
            Part(PrimitiveType.Cube, new Vector3(0, 0.385f, 0), new Vector3(0.017f, 0.017f, 0.007f), c, new Vector3(0, 0, 45));
        }

        /// <summary>A bow in the fist, its limbs along the holder's Y and bending back toward the string. away: the way the arrow goes.</summary>
        void Bow(PersonBody body, Vector3 away, Color c)
        {
            Vector3 last = Vector3.zero;
            for (int side = -1; side <= 1; side += 2)
            {
                last = Vector3.zero;
                for (int i = 1; i <= 4; i++)
                {
                    float t = i / 4f;
                    Vector3 p = Vector3.up * (side * 0.58f * t) - away * (0.17f * t * t);
                    Limb(last, p, Mathf.Lerp(0.036f, 0.018f, t), c);
                    last = p;
                }
            }
            var line = new Color32(0xC9, 0xB4, 0x6A, 255);
            var s = root.gameObject.AddComponent<BowString>();
            s.body = body; s.away = away; s.tip = 0.58f; s.back = 0.17f;
            s.upper = Part(PrimitiveType.Cube, Vector3.zero, Vector3.one * 0.006f, line);
            s.lower = Part(PrimitiveType.Cube, Vector3.zero, Vector3.one * 0.006f, line);
            s.arrow = Part(PrimitiveType.Cube, Vector3.zero, Vector3.one * 0.012f, new Color32(0x8A, 0x6A, 0x48, 255));
        }

        void Limb(Vector3 a, Vector3 b, float thick, Color c) =>
            Part(PrimitiveType.Cube, (a + b) * 0.5f, new Vector3(thick, (b - a).magnitude + thick * 0.5f, thick), c, Quaternion.FromToRotation(Vector3.up, b - a).eulerAngles);

        /// <summary>A spear or a pole blade: a shaft held at its middle, as the polearm clips hold it, and a head in the
        /// item's colour. Named like the modelled weapons, so PersonBody puts it away across the back.</summary>
        void Pole(Transform hand, ItemDef item)
        {
            root = new GameObject("Model Long").transform;
            root.SetParent(hand, false);
            bool gregs = item.id == "g_spear";
            Color shaft = gregs ? new Color32(0x5B, 0x5A, 0x60, 255) : new Color32(0x6B, 0x4A, 0x32, 255), wound = gregs ? new Color32(0xB8, 0x6E, 0x3C, 255) : new Color32(0x3E, 0x34, 0x2A, 255);
            float w = item.id.Contains("glaive") || item.id.Contains("hook") ? 0.1f : 0.055f;
            Part(PrimitiveType.Cylinder, new Vector3(0, 0.3f, 0), new Vector3(0.036f, 0.95f, 0.036f), shaft);
            Part(PrimitiveType.Cylinder, new Vector3(0, 1.2f, 0), new Vector3(0.05f, 0.05f, 0.05f), wound);
            if (gregs) for (int i = 0; i < 4; i++) Part(PrimitiveType.Cylinder, new Vector3(0, 0.55f + i * 0.15f, 0), new Vector3(0.044f, 0.022f, 0.044f), wound);
            // The head: a socket, a leaf blade widest near its foot, and the point (a turned cube).
            Part(PrimitiveType.Cube, new Vector3(0, 1.34f, 0), new Vector3(w, 0.2f, 0.014f), item.color);
            Part(PrimitiveType.Cube, new Vector3(0, 1.44f, 0), new Vector3(w * 0.707f, w * 0.707f, 0.014f), item.color, new Vector3(0, 0, 45));
            Part(PrimitiveType.Cube, new Vector3(0, 1.36f, 0), new Vector3(0.012f, 0.26f, 0.026f), item.color);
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
            ItemDef other = off;
            if (off != null && off.IsWeapon)
            {
                // Dual Wield: a second blade in the left fist, built like the main one.
                Transform hand = Holder(body.OffWeaponHand, "Gear Off Weapon");
                gearParts.Add(hand.gameObject);
                Transform keep = root;
                root = hand;
                if (off.id.Contains("knife")) { if (WeaponModels.Attach(off, hand) == null) Knife(off.color); }
                else if (WeaponModels.Attach(off, hand) == null)
                    Part(PrimitiveType.Cube, new Vector3(0, 0.75f * 0.38f, 0), new Vector3(0.055f, 0.75f, 0.055f), off.color);
                root = keep;
                off = null;
            }
            if (main != null)
            {
                bool bow = main.ranged && body.Human != null;   // drawn with the right hand, so held in the left
                Transform hand = Holder(bow ? body.OffWeaponHand : body.Hand(true), "Gear Main");
                gearParts.Add(hand.gameObject);
                Transform keep = root;
                root = hand;
                if (bow) Bow(body, body.BowAway(), main.color);
                else if (main.ranged)
                {
                    // A bow: a stave across the grip, with a string.
                    Part(PrimitiveType.Cube, Vector3.zero, new Vector3(1.15f, 0.045f, 0.06f), main.color, new Vector3(0, 0, 0));
                    Part(PrimitiveType.Cube, new Vector3(0, -0.12f, 0), new Vector3(1.05f, 0.008f, 0.008f), new Color32(0xC9, 0xB4, 0x6A, 255));
                }
                else if (WeaponModels.Attach(main, hand) == null)
                {
                    if (main.range > 3f) Pole(hand, main);
                    else if (main.id.Contains("knife")) Knife(main.color);
                    else Part(PrimitiveType.Cube, new Vector3(0, 0.75f * 0.38f, 0), new Vector3(0.055f, 0.75f, 0.055f), main.color);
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
            body.Armed(main, other);
            if (body.Human == null) body.ChestColour(chest != null ? chest.color : (Color?)null);
        }
    }
}
