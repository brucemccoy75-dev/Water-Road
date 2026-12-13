using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace WaterRoad
{
    /// <summary>
    /// Sharp text at any screen size. The windows are laid out in points (1080 points high) and drawn
    /// through these two small wrappers round Unity's GUI and GUILayout, which turn points into
    /// pixels: rectangles, widths and spaces are multiplied by <see cref="Z"/>, and every font size
    /// (the style's and any size tags in the text) is multiplied too, so each letter is rasterised at
    /// its real size on screen. Scaling with GUI.matrix instead stretches 1x letters, which blurs them.
    /// </summary>
    public sealed partial class Hud
    {
        /// <summary>Pixels per point while the windows are drawn; 1 otherwise.</summary>
        static float Z = 1f;

        static Rect S(Rect r) => Z == 1f ? r : new Rect(Mathf.Round(r.x * Z), Mathf.Round(r.y * Z), Mathf.Round(r.width * Z), Mathf.Round(r.height * Z));
        static int S(int n) => Mathf.RoundToInt(n * Z);
        static RectOffset S(RectOffset o) => new RectOffset(S(o.left), S(o.right), S(o.top), S(o.bottom));

        /// <summary>The mouse in points.</summary>
        static Vector2 MouseP => Event.current.mousePosition / Z;

        static readonly Regex SizeTag = new Regex(@"<size=(\d+)>", RegexOptions.Compiled);
        static readonly Dictionary<string, string> textCache = new Dictionary<string, string>();
        static float textCacheZ;

        /// <summary>Rich text with its size tags in pixels.</summary>
        static string T(string s)
        {
            if (Z == 1f || string.IsNullOrEmpty(s) || s.IndexOf("<size=", System.StringComparison.Ordinal) < 0) return s;
            if (textCacheZ != Z || textCache.Count > 600) { textCache.Clear(); textCacheZ = Z; }
            if (!textCache.TryGetValue(s, out string r))
                textCache[s] = r = SizeTag.Replace(s, m => "<size=" + Mathf.RoundToInt(int.Parse(m.Groups[1].Value) * Z) + ">");
            return r;
        }

        /// <summary>A copy of a style with its sizes in pixels.</summary>
        static GUIStyle St(GUIStyle s)
        {
            if (Z == 1f) return s;
            var c = new GUIStyle(s);
            c.fontSize = Mathf.Max(1, Mathf.RoundToInt((s.fontSize > 0 ? s.fontSize : 15) * Z));
            c.padding = S(s.padding);
            c.margin = S(s.margin);
            c.fixedWidth = s.fixedWidth * Z;
            c.fixedHeight = s.fixedHeight * Z;
            c.contentOffset = s.contentOffset * Z;
            return c;
        }

        static GUILayoutOption[] Opts(GUILayoutOption[] o) => o ?? System.Array.Empty<GUILayoutOption>();

        /// <summary>UnityEngine.GUI, in points.</summary>
        static class UI
        {
            public static GUISkin skin => GUI.skin;
            public static bool enabled { get => GUI.enabled; set => GUI.enabled = value; }
            public static void Label(Rect r, string text) => GUI.Label(S(r), T(text), St(GUI.skin.label));
            public static void Label(Rect r, string text, GUIStyle style) => GUI.Label(S(r), T(text), St(style));
            public static bool Button(Rect r, string text) => GUI.Button(S(r), T(text), St(GUI.skin.button));
            public static bool Button(Rect r, string text, GUIStyle style) => GUI.Button(S(r), T(text), St(style));
            public static void Box(Rect r, GUIContent c) => GUI.Box(S(r), c, GUI.skin.box);
            public static void DrawTexture(Rect r, Texture t, ScaleMode mode, bool blend) => GUI.DrawTexture(S(r), t, mode, blend);
            public static Vector2 BeginScrollView(Rect r, Vector2 pos, Rect view) => GUI.BeginScrollView(S(r), pos * Z, S(view)) / Z;
            public static void EndScrollView() => GUI.EndScrollView();
            /// <summary>The height in points that this text needs at this width in points.</summary>
            public static float CalcHeight(GUIStyle style, string text, float width) => St(style).CalcHeight(new GUIContent(T(text)), width * Z) / Z;
        }

        /// <summary>UnityEngine.GUILayout, in points.</summary>
        static class UL
        {
            public static void Label(string text, params GUILayoutOption[] o) => GUILayout.Label(T(text), St(GUI.skin.label), Opts(o));
            public static void Label(string text, GUIStyle style, params GUILayoutOption[] o) => GUILayout.Label(T(text), St(style), Opts(o));
            public static bool Button(string text, params GUILayoutOption[] o) => GUILayout.Button(T(text), St(GUI.skin.button), Opts(o));
            public static bool Button(string text, GUIStyle style, params GUILayoutOption[] o) => GUILayout.Button(T(text), St(style), Opts(o));
            public static GUILayoutOption Width(float w) => GUILayout.Width(w * Z);
            public static GUILayoutOption MinWidth(float w) => GUILayout.MinWidth(w * Z);
            public static GUILayoutOption Height(float h) => GUILayout.Height(h * Z);
            /// <summary>A painted icon in the layout, size x size (unscaled px).</summary>
            public static void Pic(Texture tex, float size)
            {
                Rect r = GUILayoutUtility.GetRect(size * Z, size * Z, GUILayout.Width(size * Z), GUILayout.Height(size * Z));
                if (Event.current.type == EventType.Repaint && tex != null) GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit);
            }
            public static bool Toggle(bool v, string text, params GUILayoutOption[] o) => GUILayout.Toggle(v, T(text), St(GUI.skin.toggle), Opts(o));
            public static void Space(float px) => GUILayout.Space(px * Z);
            public static void FlexibleSpace() => GUILayout.FlexibleSpace();
            public static void BeginHorizontal(params GUILayoutOption[] o) => GUILayout.BeginHorizontal(Opts(o));
            public static void EndHorizontal() => GUILayout.EndHorizontal();
            public static void BeginVertical(params GUILayoutOption[] o) => GUILayout.BeginVertical(Opts(o));
            public static void EndVertical() => GUILayout.EndVertical();
            public static void BeginArea(Rect r) => GUILayout.BeginArea(S(r));
            public static void BeginArea(Rect r, GUIStyle style) => GUILayout.BeginArea(S(r), St(style));
            public static void EndArea() => GUILayout.EndArea();
            public static Vector2 BeginScrollView(Vector2 pos, params GUILayoutOption[] o) => GUILayout.BeginScrollView(pos, Opts(o));
            public static void EndScrollView() => GUILayout.EndScrollView();
            public static float HorizontalSlider(float v, float min, float max, params GUILayoutOption[] o)
            {
                var bar = new GUIStyle(GUI.skin.horizontalSlider) { fixedHeight = Mathf.Round(GUI.skin.horizontalSlider.fixedHeight * Z), margin = S(GUI.skin.horizontalSlider.margin) };
                var thumb = new GUIStyle(GUI.skin.horizontalSliderThumb) { fixedHeight = Mathf.Round(GUI.skin.horizontalSliderThumb.fixedHeight * Z), fixedWidth = Mathf.Round(Mathf.Max(10f, GUI.skin.horizontalSliderThumb.fixedWidth) * Z) };
                return GUILayout.HorizontalSlider(v, min, max, bar, thumb, Opts(o));
            }
        }
    }
}
