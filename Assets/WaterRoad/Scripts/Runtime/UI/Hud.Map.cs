using System.Linq;
using UnityEngine;
using WaterRoad.Data;
using WaterRoad.World;

namespace WaterRoad
{
    /// <summary>
    /// The world map (Bruce 12-16): M, or click the minimap. The valley picture (with the trails you've found)
    /// and on it: you, where your threads lead next (gold), places you've found (blue), and the stones you've
    /// unlocked (cyan; your bound stone ringed). Hover a pin for what it is. Click a thread or a place to point
    /// your compass at it (click again to clear). Click a stone to be carried to it, once a game day; the list
    /// on the right does the same, and holds the stones under the hill. The server sends the pins
    /// (GameServer.Map.cs).
    /// </summary>
    public sealed partial class Hud
    {
        /// <summary>A waypoint picked on the map: the compass needle points here until you reach it.</summary>
        public static Vector3? MapWaypoint;
        public static string MapWaypointLabel = "";

        string mapConfirm;           // the stone the player clicked, waiting for Yes
        Vector2 mapListScroll;

        static readonly Color PinQuest = new Color(1f, 0.8f, 0.35f), PinClue = new Color(0.45f, 0.75f, 1f),
                              PinStone = new Color(0.4f, 0.95f, 1f), PinMe = new Color(0.97f, 0.97f, 0.95f);

        void DrawMap(PlayerCharacter me)
        {
            PlayerView v = PlayerView.Current;
            Rect r = Win(Window.Map, new Rect(SW / 2f - 520, 60, 1040, Mathf.Min(SH - 120, 640)));
            var title = new GUIStyle(UI.skin.label) { fontSize = 18, richText = true };
            UI.Label(new Rect(r.x + 12, r.y + 4, r.width - 120, 26), "<b><color=#FFD27A>The valley</color></b>   <size=13><color=#a8987f>" +
                $"{DayNight.HourText}  ·  hover a mark for what it is; click a thread or place to set your compass, a stone to go there</color></size>", title);
            if (UI.Button(new Rect(r.xMax - 92, r.y + 4, 84, 24), "Close  M")) { Close(Window.Map); mapConfirm = null; return; }

            // The map keeps the valley's shape (2000 by 800 m); the stones list takes the right.
            const float listW = 250f;
            Rect area = new Rect(r.x + 10, r.y + 36, r.width - listW - 30, r.height - 46);
            float aspect = WorldLayout.SizeX / WorldLayout.SizeZ;
            float mw = Mathf.Min(area.width, area.height * aspect), mh = mw / aspect;
            Rect map = new Rect(area.x, area.y + (area.height - mh) * 0.5f, mw, mh);
            Texture2D tex = TrailMap.Current != null ? TrailMap.Current : Resources.Load<Texture2D>("UI/Map") ?? MapTexture;
            Fill(new Rect(map.x - 2, map.y - 2, map.width + 4, map.height + 4), new Color(0.05f, 0.04f, 0.03f, 1f));
            if (tex != null) GUI.DrawTexture(S(map), tex, ScaleMode.StretchToFill);
            else UI.Label(map, "No picture of the valley yet.");

            Vector2 ToMap(Vector3 p) => new Vector2(map.x + p.x / WorldLayout.SizeX * map.width, map.y + (1f - p.z / WorldLayout.SizeZ) * map.height);
            // Things under the hill are drawn at the hill door.
            Vector3? hill = Interactables.Find("stairs:hill")?.Position;

            PlayerView.MapPin? hover = null;
            float hoverD = 12f;
            var pinStyle = new GUIStyle(UI.skin.label) { fontSize = 13, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            pinStyle.normal.textColor = new Color(0.08f, 0.06f, 0.05f);
            // Stones first, then clues, then threads on top.
            foreach (var pin in v.pins.OrderBy(x => x.kind == "quest" ? 2 : x.kind == "clue" ? 1 : 0))
            {
                Vector3 wp = pin.below && hill != null ? hill.Value : pin.pos;
                if (pin.below && hill == null) continue;
                Vector2 c = ToMap(wp);
                if (!map.Contains(c)) continue;
                bool stone = pin.kind == "stone" || pin.kind == "bound";
                Color col = pin.kind == "quest" ? PinQuest : pin.kind == "clue" ? PinClue : PinStone;
                float s = stone ? 14f : 16f;
                Rect pr = new Rect(c.x - s / 2, c.y - s / 2, s, s);
                if (pin.kind == "bound") Fill(new Rect(pr.x - 3, pr.y - 3, pr.width + 6, pr.height + 6), new Color(1f, 0.82f, 0.48f, 0.95f));
                Fill(new Rect(pr.x - 1, pr.y - 1, pr.width + 2, pr.height + 2), new Color(0.05f, 0.04f, 0.03f, 0.95f));
                Fill(pr, col);
                UI.Label(pr, pin.kind == "quest" ? "!" : pin.kind == "clue" ? "?" : "", pinStyle);
                bool waypoint = MapWaypoint != null && (MapWaypoint.Value - pin.pos).sqrMagnitude < 1f;
                if (waypoint) Fill(new Rect(pr.x, pr.yMax + 2, pr.width, 3), PinMe);
                float d = Vector2.Distance(MouseP, c);
                if (d < hoverD) { hoverD = d; hover = pin; }
            }
            // You.
            if (me != null)
            {
                Vector3 mp = DungeonLayout.FloorAt(me.transform.position) != null && hill != null ? hill.Value : me.transform.position;
                Vector2 c = ToMap(mp);
                Fill(new Rect(c.x - 6, c.y - 6, 12, 12), new Color(0.05f, 0.04f, 0.03f, 0.95f));
                Fill(new Rect(c.x - 4, c.y - 4, 8, 8), PinMe);
                var you = new GUIStyle(UI.skin.label) { fontSize = 12 };
                you.normal.textColor = PinMe;
                UI.Label(new Rect(c.x + 7, c.y - 9, 60, 18), "you", you);
            }

            // Click a pin.
            Event e = Event.current;
            if (hover != null && e.type == EventType.MouseDown && e.button == 0 && map.Contains(MouseP))
            {
                var pin = hover.Value;
                if (pin.kind == "stone" || pin.kind == "bound") mapConfirm = pin.id;
                else if (MapWaypoint != null && (MapWaypoint.Value - pin.pos).sqrMagnitude < 1f) { MapWaypoint = null; ShowToast("Compass cleared."); }
                else
                {
                    MapWaypoint = pin.below && hill != null ? hill.Value : pin.pos;
                    MapWaypointLabel = pin.title;
                    ShowToast(v.compass ? $"Your compass points to {pin.title}." : $"Marked {pin.title}. (You'd need a compass to follow it.)");
                }
                e.Use();
            }

            // The stones, as a list (the ones under the hill too), with the daily trip.
            Rect list = new Rect(r.xMax - listW - 10, r.y + 36, listW, r.height - 46);
            Fill(list, new Color(0.05f, 0.04f, 0.04f, 0.55f));
            var head = new GUIStyle(UI.skin.label) { fontSize = 15, richText = true, wordWrap = true };
            UI.Label(new Rect(list.x + 8, list.y + 6, list.width - 16, 22), "<b>Stones you know</b>", head);
            var note = new GUIStyle(UI.skin.label) { fontSize = 12, richText = true, wordWrap = true };
            note.normal.textColor = Muted;
            UI.Label(new Rect(list.x + 8, list.y + 28, list.width - 16, 34), v.recallReady
                ? "<color=#7fe0c0>A stone will carry you once today.</color>"
                : $"Used today. The stones carry you again at dawn ({Mathf.CeilToInt(Mathf.Max(0, v.nextDawn - (Time.time - v.receivedAt)) / 60f)} min).", note);
            var stones = v.pins.Where(p => p.kind == "stone" || p.kind == "bound").ToList();
            float y = list.y + 66;
            var row = new GUIStyle(UI.skin.label) { fontSize = 14, richText = true };
            foreach (var st in stones)
            {
                if (y > list.yMax - 34) break;
                string label = (st.kind == "bound" ? "<color=#FFD27A>" + st.title + "</color>  <size=11>(bound)</size>" : st.title) + (st.below ? "  <size=11>(in the Reborn house)</size>" : "");
                UI.Label(new Rect(list.x + 8, y, list.width - 86, 24), label, row);
                bool was = UI.enabled;
                UI.enabled = was && v.recallReady;
                if (UI.Button(new Rect(list.xMax - 74, y, 66, 22), "Go")) mapConfirm = st.id;
                UI.enabled = was;
                y += 28;
            }
            if (stones.Count == 0) UI.Label(new Rect(list.x + 8, y, list.width - 16, 40), "None yet. Walk up to a stone and it goes on your map.", note);

            // Legend.
            float ly = list.yMax - 28;
            UI.Label(new Rect(list.x + 8, ly, list.width - 16, 22), "<color=#FFCC59>!</color> thread   <color=#73BFFF>?</color> place   <color=#66F2FF>■</color> stone", note);

            // Confirm a trip.
            if (mapConfirm != null)
            {
                var st = v.pins.FirstOrDefault(p => p.id == mapConfirm && (p.kind == "stone" || p.kind == "bound"));
                Rect box = new Rect(map.center.x - 220, map.yMax - 86, 440, 76);
                Fill(box, new Color(0.08f, 0.06f, 0.05f, 0.97f));
                Fill(new Rect(box.x, box.y, box.width, 2), HudGold);
                var q = new GUIStyle(UI.skin.label) { fontSize = 15, alignment = TextAnchor.UpperCenter, richText = true, wordWrap = true };
                if (v.recallReady)
                {
                    UI.Label(new Rect(box.x + 10, box.y + 8, box.width - 20, 26), $"Go to <b>{st.title}</b>? You can do this once a day.", q);
                    if (UI.Button(new Rect(box.center.x - 110, box.y + 40, 100, 26), "Go")) { PlayerActions.Local?.CmdChat("/maprecall " + mapConfirm); mapConfirm = null; Close(Window.Map); }
                    if (UI.Button(new Rect(box.center.x + 10, box.y + 40, 100, 26), "Not now")) mapConfirm = null;
                }
                else
                {
                    UI.Label(new Rect(box.x + 10, box.y + 8, box.width - 20, 26), $"The stones won't carry you again until dawn.", q);
                    if (UI.Button(new Rect(box.center.x - 50, box.y + 40, 100, 26), "All right")) mapConfirm = null;
                }
            }

            // What the hovered pin is.
            if (hover != null && mapConfirm == null)
            {
                var pin = hover.Value;
                string kind = pin.kind == "quest" ? "Thread: where it leads next" : pin.kind == "clue" ? "A place you found" : pin.kind == "bound" ? "Your stone" : "A stone you know";
                string body = $"<b><color=#FFD27A>{pin.title}</color></b>\n<size=12><color=#a8987f>{kind}{(pin.below ? ", in the Reborn house" : "")}</color></size>" +
                              (string.IsNullOrEmpty(pin.text) ? "" : "\n" + pin.text) +
                              $"\n<size=12><color=#a8987f>{(pin.kind == "stone" || pin.kind == "bound" ? "Click to go there (once a day)." : "Click to point your compass here.")}</color></size>";
                var tip = new GUIStyle(UI.skin.label) { fontSize = 14, richText = true, wordWrap = true };
                float tw = 300f, th = UI.CalcHeight(tip, body, tw - 16) + 14;
                Vector2 m = MouseP;
                Rect tr = new Rect(Mathf.Min(m.x + 16, r.xMax - tw - 4), Mathf.Min(m.y + 12, r.yMax - th - 4), tw, th);
                Fill(tr, new Color(0.07f, 0.055f, 0.045f, 0.97f));
                Fill(new Rect(tr.x, tr.y, 2, tr.height), pin.kind == "quest" ? PinQuest : pin.kind == "clue" ? PinClue : PinStone);
                UI.Label(new Rect(tr.x + 8, tr.y + 6, tw - 16, th - 8), body, tip);
            }
        }
    }
}
