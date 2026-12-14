using System.Collections.Generic;
using UnityEngine;

namespace WaterRoad
{
    /// <summary>
    /// Painted icons by id: Resources/Icons/Items/&lt;item id&gt;, Icons/Skills/&lt;ability id&gt; and
    /// Icons/Faces/&lt;talker id&gt; (made by Tools/icons/gen_icons.py). Missing ones return null and the HUD
    /// falls back to its two-letter faces, so new content works before it has art.
    /// </summary>
    public static class Icons
    {
        static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

        static Texture2D Load(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (!cache.TryGetValue(path, out Texture2D t)) cache[path] = t = Resources.Load<Texture2D>(path);
            return t;
        }

        public static Texture2D Item(string id) => string.IsNullOrEmpty(id) ? null : Load("Icons/Items/" + (id.StartsWith("item:") ? id.Substring(5) : id));
        public static Texture2D Skill(string id) => string.IsNullOrEmpty(id) ? null : Load("Icons/Skills/" + id);
        public static Texture2D Face(string id) => string.IsNullOrEmpty(id) ? null : Load("Icons/Faces/" + id);

        /// <summary>A hotbar entry: an ability id, "item:&lt;id&gt;", or an action "act:&lt;id&gt;" (icon Skills/&lt;id&gt;).</summary>
        public static Texture2D Hotbar(string id) =>
            string.IsNullOrEmpty(id) ? null : id.StartsWith("item:") ? Item(id) : id.StartsWith("act:") ? Skill(id.Substring(4)) : Skill(id) ?? Item(id);
    }
}
