using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using WaterRoad.Combat;
using WaterRoad.Data;

namespace WaterRoad
{
    /// <summary>
    /// The character sheet's Gear tab (I): a paper doll with a socket for every equipment slot beside the bag,
    /// which has two sides, Gear and Materials (Bags).
    /// Drag an item onto a socket to wear it, onto a bag slot to move it or take it off; right-click
    /// or double-click to wear, use or take off. Every item shows a detailed tooltip under the mouse.
    /// </summary>
    public sealed partial class Hud
    {
        struct Cell { public Rect rect; public string slot; public ItemDef def; public int count; }
        readonly List<Cell> cells = new List<Cell>();
        string pressSlot, lastClickSlot;
        /// <summary>Test scripts ("hover bag1"): show this slot's tooltip without a mouse.</summary>
        public static string BotHover;
        Vector2 pressAt;
        bool dragging;
        float lastClickTime;
        /// <summary>The bag side showing: false Gear, true Materials.</summary>
        bool bagMaterials;

        static readonly Color BagSand = new Color(0.96f, 0.92f, 0.85f), Muted = new Color(0.87f, 0.83f, 0.74f, 1f), Cyan = new Color(0.37f, 0.95f, 1f);
        static readonly Color HudGold = new Color(1f, 0.82f, 0.48f);

        /// <summary>The trader you asked to buy, if you are still standing by them (GameServer.Money.cs).</summary>
        static WaterRoad.World.Talker TraderHere()
        {
            string id = PlayerView.Current.trader;
            if (string.IsNullOrEmpty(id) || PlayerCharacter.Local == null) return null;
            var t = WaterRoad.World.Talker.Find(id);
            return t != null && Vector3.Distance(t.transform.position, PlayerCharacter.Local.transform.position) <= WaterRoad.World.Talker.TalkRange + 2.5f ? t : null;
        }

        static bool FitsSocket(ItemDef d, string eqSlot) =>
            d != null && d.Equippable && (d.slot == EquipSlot.Ring ? eqSlot == "eq:Ring1" || eqSlot == "eq:Ring2" : eqSlot == "eq:" + d.slot || (eqSlot == "eq:OffHand" && OffhandOk(d)));

        /// <summary>Dual Wield (Warrior, level 6): a one-handed weapon may go in the off hand, unless the main hand holds a two-handed one.</summary>
        static bool OffhandOk(ItemDef d)
        {
            PlayerView v = PlayerView.Current;
            if (d == null || !d.OneHanded || v == null || v.abilities == null || !v.abilities.Contains("dual_wield")) return false;
            ItemDef main = GameData.Get().Item(v.equipped.FirstOrDefault(x => x.slot == "eq:MainHand").item);
            return main == null || !main.TwoHanded;
        }

        void DrawBag(PlayerCharacter me)
        {
            PlayerView v = PlayerView.Current;
            GameData gd = GameData.Get();
            Rect r = Win(Window.Bag, new Rect(SW - 760, 90, 740, 560));
            Event e = Event.current;
            cells.Clear();
            UI.Box(r, GUIContent.none);
            var title = new GUIStyle(UI.skin.label) { richText = true };
            SheetHeader(me, r, title);   // name, the Gear / Stats / Skills tabs, Close (Hud.Sheet.cs)
            if (sheetTab != SheetTab.Gear) { DrawSheetTab(me, r); return; }

            const float foot = 62f;
            Rect body = new Rect(r.x + 10, r.y + 32, r.width - 20, r.height - 32 - foot);
            float dollW = Mathf.Floor(body.width * 0.46f);
            Rect doll = new Rect(body.x, body.y, dollW, body.height);
            Rect grid = new Rect(body.x + dollW + 12, body.y, body.width - dollW - 12, body.height);
            ItemDef held = dragging && pressSlot != null ? Find(v, gd, pressSlot).def : null;

            // ---- The paper doll: two columns of sockets either side of a figure, a row beneath ----
            float s = Mathf.Clamp(Mathf.Min(doll.width / 6.4f, doll.height / 6.5f), 30f, 78f);   // six sockets fit across under the figure
            float gap = Mathf.Max(4f, (doll.height - s * 6f) / 6f);
            string[] left = { "Head", "Neck", "Back", "Chest", "Arms" }, right = { "Hands", "Waist", "Legs", "Feet", "Charm" };
            string[] under = { "MainHand", "OffHand", "Light", "Ring1", "Ring2", "Implant" };
            Rect fig = new Rect(doll.x + s + 10, doll.y, doll.width - 2 * s - 20, 5 * s + 4 * gap);
            Figure(fig);
            for (int i = 0; i < 5; i++)
            {
                Socket(v, gd, new Rect(doll.x, doll.y + i * (s + gap), s, s), left[i], held);
                Socket(v, gd, new Rect(doll.xMax - s, doll.y + i * (s + gap), s, s), right[i], held);
            }
            float ux = doll.x + (doll.width - (under.Length * s + (under.Length - 1) * 6f)) / 2f;
            for (int i = 0; i < under.Length; i++) Socket(v, gd, new Rect(ux + i * (s + 6f), doll.y + 5 * (s + gap), s, s), under[i], held);

            // Totals under the figure's feet
            Combatant mine = LocalCombatant;
            var small = new GUIStyle(UI.skin.label) { fontSize = 13, alignment = TextAnchor.LowerCenter, richText = true, wordWrap = true };
            small.normal.textColor = Muted;
            ItemDef wpn = gd.Item(v.equipped.FirstOrDefault(x => x.slot == "eq:MainHand").item);
            int armour = v.equipped.Sum(x => gd.Item(x.item) != null ? gd.Item(x.item).armour : 0);
            // Between the figure's feet and the row of sockets below, on a dark band so the legs don't cover it.
            Rect cap = new Rect(fig.x, fig.yMax - 46, fig.width, 44);
            Fill(new Rect(cap.x + cap.width * 0.15f, cap.y + 4, cap.width * 0.7f, cap.height - 4), new Color(0.05f, 0.04f, 0.04f, 0.85f));
            small.alignment = TextAnchor.MiddleCenter;
            small.normal.textColor = BagSand;
            UI.Label(new Rect(cap.x, cap.y + 4, cap.width, cap.height - 4), $"Armour {armour}\n{(wpn != null ? $"{wpn.Dps:0.0} dps" : "bare hands")}", small);

            // ---- The bag: two sides, 4 by 6 each (more rows only while something spills over) ----
            const float tabH = 32f;
            for (int side = 0; side < 2; side++)
            {
                bool mats = side == 1;
                int used = v.bag.Count(x => Bags.TryParse(x.slot, out bool m, out _) && m == mats), size = Bags.Size(mats);
                float tw = (grid.width - 6f) / 2f;
                // A gold mark while the note from your kit lies unread on this side: easy to miss behind the clothes.
                string mark = mats && v.noteHeld && !v.noteRead ? " <color=#FFCF5A>●</color>" : "";
                if (TabButton(new Rect(grid.x + side * (tw + 6f), grid.y, tw, 26f),
                    $"{(mats ? "Materials" : "Gear")} <size=12><color={(used >= size ? "#FF8A6A" : "#D8CCB4")}>{used}/{size}</color></size>{mark}", bagMaterials == mats) && bagMaterials != mats)
                { bagMaterials = mats; selectedSlot = null; }
            }
            grid.yMin += tabH;
            const int cols = 4;
            int cellCount = Bags.Size(bagMaterials);
            foreach (var x in v.bag)
                if (Bags.TryParse(x.slot, out bool m, out int n) && m == bagMaterials) cellCount = Mathf.Max(cellCount, n + 1);
            int rows = Mathf.CeilToInt(cellCount / (float)cols);
            float c = Mathf.Clamp(Mathf.Min((grid.width - (cols - 1) * 6f) / cols, (grid.height - (rows - 1) * 6f) / rows), 20f, 96f);
            float gx = grid.x + (grid.width - (cols * c + (cols - 1) * 6f)) / 2f;
            for (int i = 0; i < cellCount; i++)
            {
                string slot = Bags.Slot(bagMaterials, i);
                var it = v.bag.FirstOrDefault(x => x.slot == slot);
                ItemCell(new Rect(gx + (i % cols) * (c + 6f), grid.y + (i / cols) * (c + 6f), c, c), slot, gd.Item(it.item), it.count, null, false);
            }

            // ---- Mouse: press, drag, drop, click, right-click ----
            Cell over = cells.FirstOrDefault(x => x.rect.Contains(MouseP));
            if (e.type == EventType.MouseDown && over.slot != null)
            {
                if (e.button == 1 && over.def != null && e.shift && over.slot.StartsWith("bag") && TraderHere() != null) { PlayerActions.Local?.CmdItem("sell", over.slot, null); selectedSlot = null; e.Use(); }
                else if (e.button == 1 && over.def != null) { Quick(over); e.Use(); }
                else if (e.button == 0 && over.def != null) { pressSlot = over.slot; pressAt = MouseP; dragging = false; e.Use(); }
                else if (e.button == 0) selectedSlot = null;
            }
            else if (e.type == EventType.MouseDrag && pressSlot != null)
            {
                if ((MouseP - pressAt).sqrMagnitude > 36f) dragging = true;
                e.Use();
            }
            else if (e.rawType == EventType.MouseUp && pressSlot != null)
            {
                if (dragging) { if (over.slot != null && over.slot != pressSlot) Drop(Find(v, gd, pressSlot), over); }
                else
                {
                    bool twice = lastClickSlot == pressSlot && Time.unscaledTime - lastClickTime < 0.35f;
                    lastClickSlot = pressSlot; lastClickTime = Time.unscaledTime;
                    if (twice) Quick(Find(v, gd, pressSlot)); else selectedSlot = pressSlot;
                }
                pressSlot = null; dragging = false;
            }

            // ---- Foot: what is selected, and what you can do with it ----
            Cell sel = selectedSlot != null ? Find(v, gd, selectedSlot) : default;
            Rect footR = new Rect(r.x + 12, r.yMax - foot + 4, r.width - 40, foot - 10);
            UL.BeginArea(footR);
            if (sel.def != null)
            {
                UL.Label($"<b>{sel.def.displayName}</b>{(sel.count > 1 ? $" x{sel.count}" : "")}   <size=13>{KindLine(sel.def)}</size>");
                UL.BeginHorizontal();
                if (sel.slot.StartsWith("eq:"))
                {
                    if (UL.Button("Take off", UL.Width(90))) { PlayerActions.Local?.CmdItem("unequip", sel.slot, null); selectedSlot = null; }
                }
                else
                {
                    string use = sel.def.Equippable ? "Equip" : sel.def.Edible ? "Eat" : sel.def.kind == ItemKind.Material || sel.def.kind == ItemKind.Quest ? null : sel.def.kind == ItemKind.Curious ? "Examine" : "Use";
                    if (use != null && UL.Button(use, UL.Width(90))) { PlayerActions.Local?.CmdItem("use", sel.slot, null); if (sel.def.Equippable) selectedSlot = null; }
                    if (sel.def.kind == ItemKind.Ration || sel.def.kind == ItemKind.Battery || sel.def.kind == ItemKind.Placeable)
                        if (UL.Button("To hotbar", UL.Width(90)))
                        {
                            int free = System.Array.IndexOf(v.hotbar, "");
                            PlayerActions.Local?.CmdSetHotbar(free >= 0 ? free : 5, "item:" + sel.def.id);
                        }
                    if (TraderHere() is WaterRoad.World.Talker tr && sel.def.SellValue > 0
                        && UL.Button($"Sell for {Money.Format((long)sel.def.SellValue * sel.count)}", UL.Width(150)))
                    { PlayerActions.Local?.CmdItem("sell", sel.slot, null); selectedSlot = null; }
                    if (UL.Button("Give to target", UL.Width(120))) PlayerActions.Local?.CmdItem("give", sel.slot, null);
                    if (UL.Button("Throw away", UL.Width(100))) { PlayerActions.Local?.CmdItem("destroy", sel.slot, null); selectedSlot = null; }
                }
                UL.EndHorizontal();
            }
            else UL.Label("<size=14>Drag an item onto a socket to wear it, or onto a bag slot to move it or take it off.\nRight-click or double-click to wear, use or take off. Click to select.</size>");
            UL.EndArea();
            // The purse, bottom right (gold and silver, GameServer.Money.cs), and who is buying.
            var purse = new GUIStyle(UI.skin.label) { fontSize = 15, alignment = TextAnchor.UpperRight, richText = true };
            purse.normal.textColor = HudGold;
            var buyer = TraderHere();
            UI.Label(new Rect(r.xMax - 340, r.yMax - foot + 4, 326, 22),
                (buyer != null ? $"<color=#D8CCB4><size=13>{buyer.displayName} is buying.</size></color>   " : "") + $"<b>{Money.Format(v.coin)}</b>", purse);

            // ---- On top: the dragged item, or the tooltip ----
            if (dragging && held != null)
            {
                float d = Mathf.Min(s, 56f);
                Tile(new Rect(MouseP.x - d / 2, MouseP.y - d / 2, d, d), held, 0, 0.9f);
            }
            else if (over.def != null && pressSlot == null) Tooltip(v, gd, over, MouseP);
            else if (BotHover != null)
            {
                Cell h = cells.FirstOrDefault(x => x.slot == BotHover);   // test scripts: show a slot's tooltip
                if (h.def != null) Tooltip(v, gd, h, h.rect.center);
            }
        }

        Cell Find(PlayerView v, GameData gd, string slot)
        {
            var it = slot.StartsWith("bag") ? v.bag.FirstOrDefault(x => x.slot == slot) : v.equipped.FirstOrDefault(x => x.slot == slot);
            return new Cell { slot = slot, def = gd.Item(it.item), count = it.count };
        }

        /// <summary>Right-click or double-click: wear it, use it, or take it off.</summary>
        void Quick(Cell c)
        {
            if (c.def == null) return;
            if (c.slot.StartsWith("eq:")) PlayerActions.Local?.CmdItem("unequip", c.slot, null);
            else if (c.def.Edible || (c.def.kind != ItemKind.Material && c.def.kind != ItemKind.Quest)) PlayerActions.Local?.CmdItem("use", c.slot, null);
            selectedSlot = null;
        }

        void Drop(Cell from, Cell to)
        {
            if (from.def == null) return;
            bool fromBag = from.slot.StartsWith("bag"), toBag = to.slot.StartsWith("bag");
            if (fromBag && toBag) PlayerActions.Local?.CmdItem("move", from.slot, to.slot);
            else if (fromBag)
            {
                if (FitsSocket(from.def, to.slot)) PlayerActions.Local?.CmdItem("equip", from.slot, to.slot);
                else ShowToast(from.def.Equippable ? $"The {from.def.displayName.ToLower()} goes on your {SlotName(from.def.slot.ToString()).ToLower()}." : $"You cannot wear {from.def.displayName.ToLower()}.");
            }
            else if (toBag) PlayerActions.Local?.CmdItem("unequip", from.slot, to.slot);
            selectedSlot = null;
        }

        void Socket(PlayerView v, GameData gd, Rect at, string slot, ItemDef held)
        {
            var worn = v.equipped.FirstOrDefault(x => x.slot == "eq:" + slot);
            ItemCell(at, "eq:" + slot, gd.Item(worn.item), 1, SlotName(slot), held != null && FitsSocket(held, "eq:" + slot));
        }

        void ItemCell(Rect at, string slot, ItemDef d, int count, string emptyLabel, bool invite)
        {
            cells.Add(new Cell { rect = at, slot = slot, def = d, count = count });
            if (Event.current.type != EventType.Repaint) return;
            bool hover = at.Contains(MouseP);
            Color edge = invite ? HudGold : selectedSlot == slot ? HudGold : hover ? new Color(0.96f, 0.92f, 0.85f, 0.55f) : new Color(0.96f, 0.92f, 0.85f, 0.16f);
            Fill(at, edge);
            Fill(new Rect(at.x + 1, at.y + 1, at.width - 2, at.height - 2), new Color(0.05f, 0.04f, 0.04f, 0.92f));
            if (invite) Fill(new Rect(at.x + 1, at.y + 1, at.width - 2, at.height - 2), new Color(1f, 0.82f, 0.48f, 0.16f));
            if (d != null && !(dragging && pressSlot == slot)) Tile(at, d, count, 1f);
            else if (emptyLabel != null)
            {
                var st = new GUIStyle(UI.skin.label) { fontSize = at.width < 44 ? 11 : 12, alignment = TextAnchor.MiddleCenter, wordWrap = true };
                st.normal.textColor = Muted;
                UI.Label(at, emptyLabel, st);
            }
        }

        /// <summary>An item's face: its colour as a soft tile, two letters, its name beneath if there is room, a count.</summary>
        static void Tile(Rect at, ItemDef d, int count, float alpha)
        {
            Texture2D icon = Icons.Item(d.id);
            if (icon != null)
            {
                Rect inner = new Rect(at.x + 2, at.y + 2, at.width - 4, at.height - 4);
                Pic(inner, icon, alpha);
                if (d.ultra) UltraFrame(inner, alpha);
                else if (d.rare) Fill(new Rect(inner.x, inner.y, inner.width, 2), RareColour(d, alpha));
                if (count > 1)
                {
                    var n = new GUIStyle(UI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.LowerRight };
                    n.normal.textColor = new Color(0f, 0f, 0f, 0.8f * alpha);
                    UI.Label(new Rect(at.x + 1, at.y + 1, at.width - 5, at.height - 3), count.ToString(), n);
                    n.normal.textColor = HudGold;
                    UI.Label(new Rect(at.x, at.y, at.width - 5, at.height - 3), count.ToString(), n);
                }
                return;
            }
            Color col = d.color; col.a = 0.62f * alpha;
            Fill(new Rect(at.x + 3, at.y + 3, at.width - 6, at.height - 6), col);
            Fill(new Rect(at.x + 3, at.yMax - 3 - (at.height - 6) * 0.45f, at.width - 6, (at.height - 6) * 0.45f), new Color(0f, 0f, 0f, 0.28f * alpha));
            if (d.ultra) UltraFrame(new Rect(at.x + 3, at.y + 3, at.width - 6, at.height - 6), alpha);
            else if (d.rare) { Fill(new Rect(at.x + 3, at.y + 3, at.width - 6, 2), RareColour(d, alpha)); }
            bool roomy = at.width >= 58;
            var big = new GUIStyle(UI.skin.label) { fontSize = Mathf.RoundToInt(at.width * (roomy ? 0.3f : 0.36f)), fontStyle = FontStyle.Bold, alignment = roomy ? TextAnchor.UpperCenter : TextAnchor.MiddleCenter };
            big.normal.textColor = new Color(1f, 0.97f, 0.9f, alpha);
            UI.Label(new Rect(at.x, at.y + (roomy ? 4 : 0), at.width, at.height), Short(d.displayName), big);
            if (roomy)
            {
                var nm = new GUIStyle(UI.skin.label) { fontSize = 13, alignment = TextAnchor.LowerCenter, wordWrap = true, clipping = TextClipping.Clip };
                nm.normal.textColor = new Color(0.96f, 0.92f, 0.85f, 0.92f * alpha);
                UI.Label(new Rect(at.x + 3, at.y + at.height * 0.42f, at.width - 6, at.height * 0.58f - 4), d.displayName, nm);
            }
            if (count > 1)
            {
                var n = new GUIStyle(UI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperRight };
                n.normal.textColor = HudGold;
                UI.Label(new Rect(at.x, at.y + 3, at.width - 5, 16), count.ToString(), n);
            }
        }

        /// <summary>A faint figure between the sockets, so the slots read as places on a body.</summary>
        static void Figure(Rect f)
        {
            if (Event.current.type != EventType.Repaint) return;
            Color c = new Color(0.96f, 0.92f, 0.85f, 0.09f);
            float u = Mathf.Min(f.width / 5f, (f.height - 40f) / 9.2f), cx = f.center.x, y = f.y + 6f;
            Fill(new Rect(cx - u * 0.6f, y, u * 1.2f, u * 1.3f), c);                           // head
            Fill(new Rect(cx - u * 0.22f, y + u * 1.3f, u * 0.44f, u * 0.3f), c);            // neck
            Fill(new Rect(cx - u * 1.15f, y + u * 1.6f, u * 2.3f, u * 3.1f), c);             // chest
            Fill(new Rect(cx - u * 1.8f, y + u * 1.7f, u * 0.55f, u * 3.3f), c);             // arms
            Fill(new Rect(cx + u * 1.25f, y + u * 1.7f, u * 0.55f, u * 3.3f), c);
            Fill(new Rect(cx - u * 1.1f, y + u * 4.8f, u * 1f, u * 3.9f), c);                // legs
            Fill(new Rect(cx + u * 0.1f, y + u * 4.8f, u * 1f, u * 3.9f), c);
        }

        static string KindLine(ItemDef d)
        {
            string kind = d.kind switch
            {
                ItemKind.Weapon => d.ranged ? "Ranged weapon" : "Weapon",
                ItemKind.Armour => "Armour",
                ItemKind.Material => "Material",
                ItemKind.Ration => "Ration",
                ItemKind.Battery => "Battery",
                ItemKind.Placeable => "Placeable",
                ItemKind.Curious => "Curious object",
                _ => "Quest item",
            };
            if (d.Equippable) kind += "  ·  " + SlotName(d.slot.ToString());
            if (d.Stackable) kind += $"  ·  stacks to {d.stack}";
            return kind;
        }

        static string Signed(float n, string unit) => $"<color={(n > 0 ? "#A9E07A" : "#FF8370")}>{(n > 0 ? "+" : "")}{n:0.#} {unit}</color>";

        /// <summary>Everything about an item, for the tooltip: what it is, its numbers, how it compares with what is worn, how to use it.</summary>
        /// <summary>Rares glow cyan; ultra rares burn orange.</summary>
        const string UltraHex = "#FF9A3C";
        /// <summary>An ultra rare's tile: an orange frame all round, with a heavier bar along the top.</summary>
        static void UltraFrame(Rect r, float alpha)
        {
            Color c = new Color(1f, 0.6f, 0.24f, alpha);
            Fill(new Rect(r.x, r.y, r.width, 3), c);
            Fill(new Rect(r.x, r.yMax - 2, r.width, 2), c);
            Fill(new Rect(r.x, r.y, 2, r.height), c);
            Fill(new Rect(r.xMax - 2, r.y, 2, r.height), c);
        }
        static Color RareColour(ItemDef d, float alpha) => d.ultra ? new Color(1f, 0.6f, 0.24f, alpha) : new Color(0.37f, 0.95f, 1f, alpha);

        string TooltipText(PlayerView v, GameData gd, Cell c)
        {
            ItemDef d = c.def;
            var sb = new StringBuilder();
            sb.Append($"<size=18><b><color={(d.ultra ? UltraHex : d.rare ? "#5FF2FF" : "#FFD27A")}>{d.displayName}</color></b></size>{(c.count > 1 ? $"  x{c.count}" : "")}\n");
            sb.Append($"<size=13><color=#D8CCB4>{KindLine(d)}{(d.ultra ? $"  ·  <color={UltraHex}>ultra rare</color>" : d.rare ? "  ·  <color=#5FF2FF>rare</color>" : "")}</color></size>\n");
            if (d.damageMax > 0)
            {
                string type = d.damageType == DamageType.Physical ? "" : d.damageType.ToString().ToLower() + " ";
                sb.Append($"\n<b>{d.damageMin} to {d.damageMax}</b> {type}damage every {d.delay:0.0} s   <color=#FFD27A>{d.Dps:0.0} dps</color>");
                sb.Append($"\nReach {d.range:0.#} m{(d.ranged ? " (ranged)" : "")}");
            }
            if (d.armour > 0) sb.Append($"\n<b>{d.armour}</b> armour");
            if (d.block > 0) sb.Append($"\nBlocks {d.block:P0} of hits");
            if (d.resistShock > 0) sb.Append($"\n+{d.resistShock} shock resistance");
            if (d.resistFire > 0) sb.Append($"\n+{d.resistFire} fire resistance");
            if (d.resistPoison > 0) sb.Append($"\n+{d.resistPoison} poison resistance");
            if (d.resistNanite > 0) sb.Append($"\n+{d.resistNanite} nanite resistance");
            for (int i = 0; i < 6; i++) if (d.stats[i] != 0) sb.Append($"\n<color={(d.stats[i] > 0 ? "#A9E07A" : "#FF8370")}>{(d.stats[i] > 0 ? "+" : "")}{d.stats[i]} {Stats.Names[i]}</color>");
            if (!string.IsNullOrEmpty(d.useEffect) && d.kind != ItemKind.Placeable)
            {
                string name = EffectIds.Name(d.useEffect);
                if (!string.IsNullOrEmpty(name)) sb.Append($"\nWhen used: {name}{(d.useSeconds > 0 ? $" for {(d.useSeconds >= 120 ? $"{d.useSeconds / 60f:0} min" : $"{d.useSeconds:0} s")}" : "")}");
            }
            if (!string.IsNullOrEmpty(d.special)) sb.Append("\n<color=#5FF2FF>Has a special effect of its own.</color>");

            // Against what is worn in that socket.
            if (d.Equippable && c.slot.StartsWith("bag"))
            {
                string eq = d.slot == EquipSlot.Ring ? "eq:Ring1" : "eq:" + d.slot;
                ItemDef worn = gd.Item(v.equipped.FirstOrDefault(x => x.slot == eq).item);
                if (worn == null) sb.Append($"\n\n<size=13><color=#D8CCB4>Nothing worn on your {SlotName(d.slot.ToString()).ToLower()}.</color></size>");
                else if (worn != d)
                {
                    var diff = new List<string>();
                    if (d.Dps != worn.Dps) diff.Add(Signed(d.Dps - worn.Dps, "dps"));
                    if (d.armour != worn.armour) diff.Add(Signed(d.armour - worn.armour, "armour"));
                    if (d.block != worn.block) diff.Add(Signed((d.block - worn.block) * 100f, "% block"));
                    for (int i = 0; i < 6; i++) if (d.stats[i] != worn.stats[i]) diff.Add(Signed(d.stats[i] - worn.stats[i], Stats.Names[i]));
                    sb.Append($"\n\n<size=13><color=#D8CCB4>Instead of your {worn.displayName.ToLower()}:</color> {(diff.Count > 0 ? string.Join(", ", diff) : "no difference in numbers")}</size>");
                }
            }
            if (!string.IsNullOrEmpty(d.description)) sb.Append($"\n\n<i><color=#EADFC8>{d.description}</color></i>");
            if (d.SellValue > 0) sb.Append($"\n\n<size=13><color=#FFD27A>Sells for {Money.Format(d.SellValue)}{(c.count > 1 ? $" each ({Money.Format((long)d.SellValue * c.count)} the lot)" : "")}</color>{(TraderHere() != null && c.slot.StartsWith("bag") ? "   <color=#D8CCB4>Shift + right-click to sell.</color>" : "")}</size>");
            int total = v.Count(d.id);
            string how = c.slot.StartsWith("eq:") ? "Right-click or drag to the bag to take off."
                : d.Equippable ? "Right-click to wear, or drag onto its socket."
                : d.Edible ? "Right-click to eat."
                : d.kind == ItemKind.Material ? "A material for crafting (B)."
                : d.kind == ItemKind.Quest ? "Part of something in your Discovery Log."
                : d.kind == ItemKind.Curious ? "Right-click to examine." : "Right-click to use.";
            sb.Append($"\n\n<size=13><color=#D8CCB4>{how}{(total > c.count && d.Stackable ? $"  You carry {total}." : "")}</color></size>");
            return sb.ToString();
        }

        void Tooltip(PlayerView v, GameData gd, Cell c, Vector2 mouse)
        {
            if (Event.current.type != EventType.Repaint) return;
            var st = new GUIStyle(UI.skin.label) { richText = true, wordWrap = true, fontSize = 15, padding = new RectOffset(0, 0, 0, 0) };
            st.normal.textColor = BagSand;
            string text = TooltipText(v, gd, c);
            const float w = 360f;
            Texture2D icon = Icons.Item(c.def.id);
            float pad = icon != null ? 70f : 0f;
            float h = Mathf.Max(UI.CalcHeight(st, text, w - 24f - pad) + 20f, icon != null ? 84f : 0f);
            float x = mouse.x + 18f, y = mouse.y + 14f;
            if (x + w > SW - 6f) x = mouse.x - w - 12f;
            if (y + h > SH - 6f) y = Mathf.Max(6f, SH - 6f - h);
            Rect box = new Rect(x, y, w, h);
            Fill(box, c.def.rare ? RareColour(c.def, 0.7f) : new Color(1f, 0.82f, 0.48f, 0.55f));
            Fill(new Rect(box.x + 1, box.y + 1, box.width - 2, box.height - 2), new Color(0.07f, 0.055f, 0.05f, 1f));
            if (icon != null) Pic(new Rect(box.xMax - 74f, box.y + 10, 64f, 64f), icon, 1f);
            UI.Label(new Rect(box.x + 12, box.y + 10, w - 24f - pad, h - 20f), text, st);
        }
    }
}
