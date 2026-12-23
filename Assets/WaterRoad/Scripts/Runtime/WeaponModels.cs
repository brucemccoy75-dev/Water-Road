using System.Collections.Generic;
using UnityEngine;
using WaterRoad.Data;

namespace WaterRoad
{
    /// <summary>
    /// The modelled held weapons (Art/Blender/weapons.py, built by Water Road > Build Weapon Models into
    /// Resources/Weapons): a slim sword, a flanged mace and a gnarled staff with a river stone (12-16).
    /// Each stands along +Y with the middle of its grip at the origin. Weapons with no model of their own
    /// keep GearVisual's blocked-out stick.
    /// </summary>
    public static class WeaponModels
    {
        public static readonly string[] Kinds = { "Sword", "Mace", "Staff" };

        static readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();

        /// <summary>Which model an item shows as, or null for none (by its id: swords, maces and the spiked
        /// club, staffs).</summary>
        public static string KindOf(ItemDef item)
        {
            if (item == null || item.ranged || string.IsNullOrEmpty(item.id)) return null;
            string id = item.id;
            if (id.Contains("staff")) return "Staff";
            if (id.Contains("mace") || id == "spiked_club") return "Mace";
            if (id.Contains("sword")) return "Sword";
            return null;
        }

        /// <summary>True for a weapon held long (over a metre): it goes across the back when put away.</summary>
        public static bool IsLong(string kind) => kind == "Staff";

        public static GameObject Prefab(string kind)
        {
            if (kind == null) return null;
            if (!prefabs.TryGetValue(kind, out GameObject p))
                prefabs[kind] = p = Resources.Load<GameObject>("Weapons/" + kind);
            return p;
        }

        /// <summary>The item's model under the holder (grip at the holder), or null when it has none.
        /// The instance is named "Model Long" or "Model Short" so PersonBody can tell where to put it away.</summary>
        public static GameObject Attach(ItemDef item, Transform holder)
        {
            string kind = KindOf(item);
            GameObject p = Prefab(kind);
            if (p == null) return RebornWear.Hand(item, holder);   // the Reborn's cleaver and knife, or null
            GameObject go = Object.Instantiate(p, holder, false);
            go.name = IsLong(kind) ? "Model Long" : "Model Short";
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            return go;
        }
    }
}
