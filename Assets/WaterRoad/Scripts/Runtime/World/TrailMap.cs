using UnityEngine;
using UnityEngine.UIElements;

namespace WaterRoad.World
{
    /// <summary>
    /// The minimap learns the trails as you walk them: the picture of the valley starts with only the
    /// bank path, and each stretch of woodland trail you come within sight of is drawn in. What a
    /// character has found is kept on this PC (PlayerPrefs, per character name). Client only; it
    /// paints onto a copy of the minimap picture, so the HUD needs to know nothing about it.
    /// </summary>
    public sealed class TrailMap : MonoBehaviour
    {
        const int SegmentPoints = 4;       // trail points (about a metre apart) per revealed piece
        const float RevealDistance = 18f;  // how far along a trail you can see in the woods

        Texture2D baseMap, painted;
        /// <summary>The valley picture with the trails found so far (the world map draws it too), or null.</summary>
        public static Texture2D Current { get; private set; }
        bool[][] seen;
        string character;
        float nextScan, nextSave;
        bool dirty, unsaved;
        VisualElement mapImage;

        static readonly Color32 Tread = new Color32(0xEC, 0xD9, 0x9A, 255), Edge = new Color32(0x3A, 0x2E, 0x1E, 255);

        private void Update()
        {
            if (NetworkBootstrap.IsHeadless) { enabled = false; return; }
            PlayerCharacter me = PlayerCharacter.Local;
            if (me == null || string.IsNullOrEmpty(me.CharacterName.Value)) return;
            if (character != me.CharacterName.Value) Load(me.CharacterName.Value);
            if (!Attach()) return;

            if (Time.unscaledTime > nextScan)
            {
                nextScan = Time.unscaledTime + 0.3f;
                Reveal(me.transform.position);
            }
            if (dirty) { Paint(); dirty = false; }
            if (unsaved && Time.unscaledTime > nextSave) Save();
        }

        private void OnDestroy() { if (unsaved) Save(); }

        bool Attach()
        {
            if (painted != null && mapImage != null && mapImage.panel != null) return true;
            var doc = FindAnyObjectByType<UIDocument>();
            mapImage = doc != null ? doc.rootVisualElement?.Q(className: "map-image") : null;
            if (mapImage == null) return false;
            if (painted == null)
            {
                baseMap = Resources.Load<Texture2D>("UI/Map") ?? Hud.MapTexture;
                if (baseMap == null || !baseMap.isReadable) { enabled = false; return false; }
                painted = new Texture2D(baseMap.width, baseMap.height, TextureFormat.RGBA32, true) { name = "Map with trails", wrapMode = TextureWrapMode.Clamp };
                dirty = true;
            }
            mapImage.style.backgroundImage = new StyleBackground(painted);
            Current = painted;
            return true;
        }

        void Load(string name)
        {
            character = name;
            var trails = Wilds.Trails;
            seen = new bool[trails.Count][];
            for (int t = 0; t < trails.Count; t++)
            {
                int segs = (trails[t].pts.Length + SegmentPoints - 1) / SegmentPoints;
                seen[t] = new bool[segs];
                string s = PlayerPrefs.GetString(Key(trails[t].id), "");
                for (int i = 0; i < segs && i < s.Length; i++) seen[t][i] = s[i] == '1';
            }
            dirty = true;
        }

        string Key(string trail) => $"wr.trails.{character}.{trail}";

        void Save()
        {
            unsaved = false;
            var trails = Wilds.Trails;
            for (int t = 0; t < trails.Count; t++)
            {
                var sb = new System.Text.StringBuilder(seen[t].Length);
                foreach (bool b in seen[t]) sb.Append(b ? '1' : '0');
                PlayerPrefs.SetString(Key(trails[t].id), sb.ToString());
            }
            PlayerPrefs.Save();
        }

        void Reveal(Vector3 p)
        {
            var q = new Vector2(p.x, p.z);
            var trails = Wilds.Trails;
            for (int t = 0; t < trails.Count; t++)
            {
                Vector2[] pts = trails[t].pts;
                for (int s = 0; s < seen[t].Length; s++)
                {
                    if (seen[t][s]) continue;
                    Vector2 mid = pts[Mathf.Min(pts.Length - 1, s * SegmentPoints + SegmentPoints / 2)];
                    if ((mid - q).sqrMagnitude > RevealDistance * RevealDistance) continue;
                    seen[t][s] = true;
                    dirty = unsaved = true;
                    nextSave = Time.unscaledTime + 5f;
                }
            }
        }

        void Paint()
        {
            Color32[] px = baseMap.GetPixels32();
            int w = baseMap.width, h = baseMap.height;
            float sx = w / WorldLayout.SizeX, sz = h / WorldLayout.SizeZ;
            var trails = Wilds.Trails;
            // Two passes: a dark edge, then the tread on top, so a trail reads over canopy and grass alike.
            for (int pass = 0; pass < 2; pass++)
                for (int t = 0; t < trails.Count; t++)
                {
                    Vector2[] pts = trails[t].pts;
                    for (int i = 0; i < pts.Length; i++)
                    {
                        if (!seen[t][i / SegmentPoints]) continue;
                        int cx = Mathf.RoundToInt(pts[i].x * sx), cy = Mathf.RoundToInt(pts[i].y * sz);
                        float r = pass == 0 ? 2.6f : 1.5f;
                        Color32 c = pass == 0 ? Edge : Tread;
                        for (int dy = -3; dy <= 3; dy++)
                            for (int dx = -3; dx <= 3; dx++)
                            {
                                if (dx * dx + dy * dy > r * r) continue;
                                int x = cx + dx, y = cy + dy;
                                if (x < 0 || y < 0 || x >= w || y >= h) continue;
                                px[y * w + x] = c;
                            }
                    }
                }
            painted.SetPixels32(px);
            painted.Apply(true);
        }
    }
}
