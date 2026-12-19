using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using WaterRoad.Data;

namespace WaterRoad
{
    /// <summary>
    /// The player's own interface layout, kept between sessions: every window (bag, character,
    /// expertise, log, crafting, talk, these options) can be dragged by its top edge and resized
    /// from its bottom-right corner, and the Interface window (O) has sliders for the size and
    /// opacity of the HUD and of the windows, the size of the chat box, and the floating combat text
    /// (size, speed, which kinds show: Hud.Floats).
    /// </summary>
    public sealed partial class Hud
    {
        const string Pref = "WaterRoad.UI.";
        static float hudScale = 1f, winScale = 1f, hudAlpha = 0.88f, winAlpha = 0.97f, chatW = 470f, chatH = 230f;
        static bool layoutLoaded;
        readonly Dictionary<Window, Rect> winRects = new Dictionary<Window, Rect>();
        Window? moving, sizing;
        float nextLayoutApply;

        /// <summary>IMGUI scale for the windows: follows the screen height (1080 = 1) times the player's setting.</summary>
        static float GuiScale => Mathf.Max(0.6f, Screen.height / 1080f * winScale);
        static float SW => Screen.width / Z;
        static float SH => Screen.height / Z;
        static Color PanelColor => new Color(0.086f, 0.07f, 0.063f, winAlpha);

        static void LoadLayout()
        {
            if (layoutLoaded) return;
            layoutLoaded = true;
            hudScale = PlayerPrefs.GetFloat(Pref + "HudScale", 1f);
            winScale = PlayerPrefs.GetFloat(Pref + "WinScale", 1f);
            hudAlpha = PlayerPrefs.GetFloat(Pref + "HudAlpha2", 0.88f);
            winAlpha = PlayerPrefs.GetFloat(Pref + "WinAlpha2", 0.97f);
            chatW = PlayerPrefs.GetFloat(Pref + "ChatW", 470f);
            chatH = PlayerPrefs.GetFloat(Pref + "ChatH", 230f);
            LoadFloatPrefs();
            WaterRoad.World.RiverLook.Reflections = PlayerPrefs.GetInt(Pref + "WaterReflect", 1) != 0;
        }

        static void SaveLayout()
        {
            PlayerPrefs.SetFloat(Pref + "HudScale", hudScale);
            PlayerPrefs.SetFloat(Pref + "WinScale", winScale);
            PlayerPrefs.SetFloat(Pref + "HudAlpha2", hudAlpha);
            PlayerPrefs.SetFloat(Pref + "WinAlpha2", winAlpha);
            PlayerPrefs.SetFloat(Pref + "ChatW", chatW);
            PlayerPrefs.SetFloat(Pref + "ChatH", chatH);
            SaveFloatPrefs();
            PlayerPrefs.Save();
        }

        /// <summary>
        /// A window's rectangle: the player's saved one, or the default. Handles dragging by the top
        /// edge and resizing from the bottom-right corner, then paints the panel and the corner grip.
        /// </summary>
        Rect Win(Window w, Rect def)
        {
            if (!winRects.TryGetValue(w, out Rect r))
            {
                r = def;
                string[] p = PlayerPrefs.GetString(Pref + "Win." + w, "").Split(',');
                if (p.Length == 4 && float.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x) && float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float y)
                    && float.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float ww) && float.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float hh))
                    r = new Rect(x, y, ww, hh);
            }
            Event e = Event.current;
            Rect grip = new Rect(r.xMax - 20, r.yMax - 20, 20, 20);
            Rect top = new Rect(r.x, r.y, r.width, 24);
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                if (grip.Contains(MouseP)) { sizing = w; e.Use(); }
                else if (top.Contains(MouseP)) moving = w;   // not used up: buttons on the top row still work
            }
            else if (e.type == EventType.MouseDrag && e.button == 0)
            {
                if (sizing == w) { r.width += e.delta.x / Z; r.height += e.delta.y / Z; e.Use(); }
                else if (moving == w) { r.x += e.delta.x / Z; r.y += e.delta.y / Z; e.Use(); }
            }
            else if (e.rawType == EventType.MouseUp && (sizing == w || moving == w))
            {
                sizing = moving = null;
                PlayerPrefs.SetString(Pref + "Win." + w, string.Format(CultureInfo.InvariantCulture, "{0:F0},{1:F0},{2:F0},{3:F0}", r.x, r.y, r.width, r.height));
                PlayerPrefs.Save();
            }
            r.width = Mathf.Clamp(r.width, 260f, Mathf.Max(260f, SW - 8f));
            r.height = Mathf.Clamp(r.height, 150f, Mathf.Max(150f, SH - 8f));
            r.x = Mathf.Clamp(r.x, 4f - r.width + 60f, SW - 60f);
            r.y = Mathf.Clamp(r.y, 0f, SH - 30f);
            winRects[w] = r;

            Covers(r);
            // The character sheet is always solid, so nothing in the world (prompts, nameplates) shows through it.
            Color pc = PanelColor;
            if (w == Window.Bag) pc.a = 1f;
            Fill(r, pc);
            if (e.type == EventType.Repaint)
            {
                Color g = new Color(1f, 0.82f, 0.48f, grip.Contains(MouseP) || sizing == w ? 0.95f : 0.45f);
                for (int i = 0; i < 3; i++) Fill(new Rect(r.xMax - 6 - i * 5, r.yMax - 6, 3, 3), g);
                for (int i = 0; i < 2; i++) Fill(new Rect(r.xMax - 6 - i * 5, r.yMax - 11, 3, 3), g);
                Fill(new Rect(r.xMax - 6, r.yMax - 16, 3, 3), g);
            }
            return r;
        }

        void ResetLayout()
        {
            foreach (Window w in System.Enum.GetValues(typeof(Window))) PlayerPrefs.DeleteKey(Pref + "Win." + w);
            winRects.Clear();
            hudScale = winScale = 1f; hudAlpha = 0.88f; winAlpha = 0.97f; chatW = 470f; chatH = 230f;
            ResetFloatPrefs();
            SaveLayout();
            nextLayoutApply = 0f;
        }

        static float Slider(string label, float v, float min, float max, string shown)
        {
            UL.BeginHorizontal();
            UL.Label(label, UL.Width(130));
            float n = UL.HorizontalSlider(v, min, max, UL.MinWidth(120));
            UL.Label(shown, UL.Width(52));
            UL.EndHorizontal();
            return n;
        }

        /// <summary>The character sheet's Options tab (O): sizes, opacity, chat box, floating text.</summary>
        void DrawOptionsTab(Rect r)
        {
            UL.BeginArea(r);
            UL.Label("<size=13>Drag a window by its top edge, resize it from its corner.</size>");
            UL.Space(4);
            optionsScroll = UL.BeginScrollView(optionsScroll);
            float a = hudScale, b = hudAlpha, c = winScale, d = winAlpha, f = chatW, g = chatH;
            hudScale = Slider("HUD size", hudScale, 0.7f, 1.6f, $"{hudScale * 100:F0}%");
            hudAlpha = Slider("HUD opacity", hudAlpha, 0.1f, 1f, $"{hudAlpha * 100:F0}%");
            winScale = Slider("Window size", winScale, 0.7f, 1.8f, $"{winScale * 100:F0}%");
            winAlpha = Slider("Window opacity", winAlpha, 0.2f, 1f, $"{winAlpha * 100:F0}%");
            chatW = Slider("Chat width", chatW, 320f, 900f, $"{chatW:F0}");
            chatH = Slider("Chat height", chatH, 140f, 600f, $"{chatH:F0}");
            if (a != hudScale || b != hudAlpha || c != winScale || d != winAlpha || f != chatW || g != chatH) { nextLayoutApply = 0f; layoutDirty = true; }
            DrawCombatOptions();
            DrawWaterOption();
            if (DrawFloatOptions()) layoutDirty = true;
            if (layoutDirty && Event.current.rawType == EventType.MouseUp) { layoutDirty = false; SaveLayout(); }
            UL.EndScrollView();
            UL.Space(4);
            UL.BeginHorizontal();
            if (UL.Button("Reset everything", UL.Width(180))) ResetLayout();
            UL.FlexibleSpace();
            UL.EndHorizontal();
            UL.EndArea();
        }
        bool layoutDirty;
        Vector2 optionsScroll;

        /// <summary>Graphics (12-17): screen reflections on the river. Off: it reflects only the sky, which is cheaper.</summary>
        static void DrawWaterOption()
        {
            UL.Space(8);
            UL.Label("<b><color=#FFD27A>Graphics</color></b>");
            bool b = UL.Toggle(WaterRoad.World.RiverLook.Reflections, " Water reflections (off is faster: sky only)");
            if (b != WaterRoad.World.RiverLook.Reflections) { WaterRoad.World.RiverLook.Reflections = b; PlayerPrefs.SetInt(Pref + "WaterReflect", b ? 1 : 0); }
            // Effects quality (12-19): spell particle counts, and the heat shimmer off at Low.
            UL.BeginHorizontal();
            UL.Label("Effects quality", UL.Width(150));
            for (int q = 0; q < 3; q++)
            {
                string name = WaterRoad.World.SpellFx.QualityNames[q];
                if (UL.Button(q == WaterRoad.World.SpellFx.Quality ? $"> {name} <" : name, UL.Width(90))) WaterRoad.World.SpellFx.Quality = q;
            }
            UL.FlexibleSpace();
            UL.EndHorizontal();
        }

        /// <summary>Combat (Bruce 12-14): start auto-attack by itself when something attacks you, or when you use an
        /// offensive skill on a target. Kept on the character, on the server (opt:auto_hit, opt:auto_skill).</summary>
        void DrawCombatOptions()
        {
            PlayerView v = PlayerView.Current;
            UL.Space(6);
            UL.Label("<b>Combat</b>");
            bool hit = UL.Toggle(v.autoAttackHit, " Start attacking when something attacks me");
            bool skill = UL.Toggle(v.autoAttackSkill, " Start attacking when I use an offensive skill");
            if (hit != v.autoAttackHit) { v.autoAttackHit = hit; PlayerActions.Local?.CmdChat("/opt auto_hit " + (hit ? 1 : 0)); }
            if (skill != v.autoAttackSkill) { v.autoAttackSkill = skill; PlayerActions.Local?.CmdChat("/opt auto_skill " + (skill ? 1 : 0)); }
            UL.Space(6);
        }

        /// <summary>Push the settings into the UI Toolkit HUD: panel scale, glass opacity, chat size.</summary>
        void ApplyLayout()
        {
            if (!Modern || doc == null || Time.unscaledTime < nextLayoutApply) return;
            nextLayoutApply = Time.unscaledTime + 1f;
            PanelSettings ps = doc.panelSettings;
            var want = new Vector2Int(Mathf.RoundToInt(1920f / hudScale), Mathf.RoundToInt(1080f / hudScale));
            if (ps.referenceResolution != want) ps.referenceResolution = want;
            var glass = new Color(0.086f, 0.07f, 0.063f, hudAlpha);
            root.Query(className: "glass").ForEach(v => v.style.backgroundColor = glass);
            if (chatBox != null) { chatBox.style.width = chatW; chatBox.style.height = chatH; }
        }

        // ---- Server and client from different builds ----

        void CheckBuild()
        {
            PlayerView v = PlayerView.Current;
            bool stale = v.receivedAt > 0f && v.build != PlayerView.Build;
            if (staleLabel == null)
            {
                staleLabel = new Label("The server is running an older build than this client, so things will not work properly.\nClose the game, run \"Water Road - Stop\", then \"Water Road - Start\".");
                staleLabel.AddToClassList("stale");
                staleLabel.pickingMode = PickingMode.Ignore;
                root.Add(staleLabel);
            }
            staleLabel.style.display = stale ? DisplayStyle.Flex : DisplayStyle.None;
        }
        Label staleLabel;
        VisualElement chatBox;
    }
}
