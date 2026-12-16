using UnityEngine;
using UnityEngine.UIElements;
using WaterRoad.Data;

namespace WaterRoad
{
    /// <summary>
    /// Hotbar extras (12-13): a tooltip on mouseover (what it does, what it costs, how long it takes,
    /// its cooldown), and rearranging by drag and drop, like the bag: press on a slot, drag it onto another
    /// slot and the two swap. A click without a drag still uses the slot. Both HUDs: the classic one
    /// (IMGUI, DrawHotbar) and the modern one (UI Toolkit, BuildModern).
    /// </summary>
    public sealed partial class Hud
    {
        /// <summary>Everything about a hotbar entry, for its tooltip.</summary>
        static string HotbarTip(string id, PlayerCharacter me)
        {
            if (string.IsNullOrEmpty(id)) return null;
            GameData gd = GameData.Get();
            if (id.StartsWith("act:")) return ActionTip(id);
            AbilityDef d = gd.Ability(id);
            if (d == null)
            {
                string itemId = id.StartsWith("item:") ? id.Substring(5) : id;
                ItemDef it = gd.Item(itemId);
                if (it == null) return null;
                return $"<b>{it.displayName}</b>\n{it.description}\n<size=13><color=#a8987f>Uses one from your bag.</color></size>";
            }
            ExpertiseDef cls = gd.Expertise(d.expertise);
            string kind = d.expertise == "echo" ? "<color=#5ff2ff>Echo</color>" : cls != null ? $"{cls.displayName}, level {Classes.SkillLevel(d)}" : "";
            string mine = me != null ? me.Expertise.Value : null;
            if (d.passive)
                return $"<b>{d.displayName}</b>   <size=13><color=#a8987f>{(cls != null ? $"{cls.displayName}, level {Classes.SkillLevel(d)}" : "")}</color></size>\n" +
                       "<size=14><color=#ffd27a>Passive</color>: always on</size>\n" + d.description;
            if (d.expertise != "echo" && d.expertise != mine && Classes.ForClass(d, mine))   // a shared skill: say when your class gets it
            {
                ExpertiseDef own = gd.Expertise(mine);
                kind = $"{own?.displayName ?? cls?.displayName}, level {Classes.SkillLevel(d, mine)}";
            }
            ExpertiseDef payer = d.expertise != "echo" && d.expertise != mine && Classes.ForClass(d, mine) ? gd.Expertise(mine) ?? cls : cls;
            string energy = d.expertise == "echo" ? "energy" : payer != null ? payer.energyName : "energy";
            int maxE = me != null && me.Vitals != null ? me.Vitals.MaxEnergy.Value : 0;
            string cost = maxE > 0 ? $"{Mathf.CeilToInt(maxE * d.cost)} {energy} ({Mathf.RoundToInt(d.cost * 100)}%)" : $"{Mathf.RoundToInt(d.cost * 100)}% {energy}";
            string ready = d.readying > 0 ? $"{d.readying:0.#} s to ready" : "Instant";
            string range = d.target == AbilityTarget.Enemy ? $"   Range {d.range:0} m" : "";
            return $"<b>{d.displayName}</b>   <size=13><color=#a8987f>{kind}</color></size>\n" +
                   $"<size=14><color=#ffd27a>Cost</color> {cost}   <color=#ffd27a>{ready}</color>   <color=#ffd27a>Cooldown</color> {d.cooldown:0.#} s{range}</size>\n" +
                   d.description;
        }

        // ---- Classic HUD (IMGUI) ----

        readonly Rect[] hotbarRects = new Rect[6];
        int hotPress = -1;
        bool hotDragging;
        Vector2 hotPressAt;

        /// <summary>Called from DrawHotbar after the slots are drawn (Z is 1 there): click, drag, drop, tooltip.</summary>
        void HotbarMouse(PlayerCharacter me)
        {
            PlayerView v = PlayerView.Current;
            Event e = Event.current;
            Vector2 m = MouseP;
            int over = -1;
            for (int i = 0; i < 6; i++) if (hotbarRects[i].Contains(m)) over = i;
            string Entry(int i) => v.hotbar != null && i >= 0 && i < v.hotbar.Length ? v.hotbar[i] : "";

            if (e.type == EventType.MouseDown && e.button == 0 && over >= 0)
            {
                hotPress = over; hotPressAt = m; hotDragging = false; e.Use();
            }
            else if (e.type == EventType.MouseDrag && hotPress >= 0)
            {
                if ((m - hotPressAt).sqrMagnitude > 36f && !string.IsNullOrEmpty(Entry(hotPress))) hotDragging = true;
                e.Use();
            }
            else if (e.rawType == EventType.MouseUp && hotPress >= 0)
            {
                if (hotDragging) { if (over >= 0 && over != hotPress) PlayerActions.Local?.CmdSetHotbar(over, Entry(hotPress)); }
                else if (over == hotPress)
                {
                    if (pickingSlot >= 0) pickingSlot = over;
                    else PlayerActions.Local?.CmdUseSlot(over);
                }
                hotPress = -1; hotDragging = false;
                if (e.type != EventType.Used) e.Use();
            }

            if (e.type != EventType.Repaint) return;
            if (over < 0 && BotHotbar(out int bot)) over = bot;   // test scripts: "hover hot2"
            if (hotDragging && hotPress >= 0)
            {
                string id = Entry(hotPress);
                Texture2D pic = Icons.Hotbar(id);
                Rect g = new Rect(m.x - 26, m.y - 26, 52, 52);
                Fill(g, new Color(0.08f, 0.09f, 0.1f, 0.85f));
                if (pic != null) Pic(new Rect(g.x + 1, g.y + 1, g.width - 2, g.height - 2), pic, 0.9f);
                else
                {
                    AbilityDef d = GameData.Get().Ability(id);
                    var st = new GUIStyle(UI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 18, fontStyle = FontStyle.Bold };
                    st.normal.textColor = Gold;
                    UI.Label(g, d != null ? (string.IsNullOrEmpty(d.iconText) ? Short(d.displayName) : d.iconText) : "?", st);
                }
                if (over >= 0) { Fill(new Rect(hotbarRects[over].x, hotbarRects[over].y, hotbarRects[over].width, 2), Gold); }
            }
            else if (over >= 0 && hotPress < 0)
            {
                string tip = HotbarTip(Entry(over), me);
                if (tip != null) HotbarTooltipBox(tip, hotbarRects[over]);
            }
        }

        void HotbarTooltipBox(string text, Rect slot)
        {
            var st = new GUIStyle(UI.skin.label) { richText = true, wordWrap = true, fontSize = 15 };
            st.normal.textColor = new Color(0.96f, 0.92f, 0.85f);
            const float w = 340f;
            float h = UI.CalcHeight(st, text, w - 24f) + 20f;
            float x = Mathf.Clamp(slot.center.x - w / 2f, 6f, SW - w - 6f), y = slot.y - h - 8f;
            Rect box = new Rect(x, y, w, h);
            Fill(box, new Color(1f, 0.82f, 0.48f, 0.55f));
            Fill(new Rect(box.x + 1, box.y + 1, box.width - 2, box.height - 2), new Color(0.07f, 0.055f, 0.05f, 1f));
            UI.Label(new Rect(box.x + 12, box.y + 10, w - 24f, h - 20f), text, st);
        }

        // ---- Modern HUD (UI Toolkit) ----

        VisualElement hotTip, hotGhost, hotGhostIcon, hotBar;
        Label hotTipText, hotGhostFace;
        int mPress = -1, mOver = -1;
        bool mDragging, mJustDragged, botTip;
        Vector2 mPressAt;

        /// <summary>Wire one modern hotbar slot: hover tooltip, press, drag onto another slot to swap.</summary>
        void WireModernSlot(VisualElement root, VisualElement bar, VisualElement slot, int k)
        {
            hotBar = bar;
            if (hotTip == null)
            {
                hotTip = E(root, "glass hotbar-tip");
                hotTip.style.position = Position.Absolute;
                hotTip.style.width = 340;
                hotTip.style.display = DisplayStyle.None;
                hotTipText = L(hotTip, "label");
                hotTipText.enableRichText = true;
                hotTipText.style.whiteSpace = WhiteSpace.Normal;
                hotTipText.style.fontSize = 15;

                hotGhost = E(root, "slot");
                hotGhost.style.position = Position.Absolute;
                hotGhost.style.display = DisplayStyle.None;
                hotGhost.style.opacity = 0.85f;
                hotGhostIcon = E(hotGhost, "slot-icon");
                hotGhostFace = L(hotGhost, "slot-face");
            }

            slot.RegisterCallback<PointerEnterEvent>(_ => { mOver = k; ShowModernTip(k); });
            slot.RegisterCallback<PointerLeaveEvent>(_ => { if (mOver == k) mOver = -1; if (!mDragging) hotTip.style.display = DisplayStyle.None; });
            slot.RegisterCallback<PointerDownEvent>(ev =>
            {
                if (ev.button != 0) return;
                mJustDragged = false;
                mPress = k; mPressAt = ev.position; mDragging = false;
                slot.CapturePointer(ev.pointerId);
            });
            slot.RegisterCallback<PointerMoveEvent>(ev =>
            {
                if (mPress != k) return;
                Vector2 p = ev.position;
                string id = SlotEntry(k);
                if (!mDragging && (p - mPressAt).sqrMagnitude > 36f && !string.IsNullOrEmpty(id))
                {
                    mDragging = true;
                    hotTip.style.display = DisplayStyle.None;
                    Texture2D pic = Icons.Hotbar(id);
                    hotGhostIcon.style.backgroundImage = pic != null ? new StyleBackground(pic) : new StyleBackground(StyleKeyword.None);
                    hotGhostIcon.style.display = pic != null ? DisplayStyle.Flex : DisplayStyle.None;
                    AbilityDef d = GameData.Get().Ability(id);
                    hotGhostFace.text = pic != null ? "" : d != null ? (string.IsNullOrEmpty(d.iconText) ? Short(d.displayName) : d.iconText) : "?";
                    hotGhost.style.display = DisplayStyle.Flex;
                    hotGhost.BringToFront();
                }
                if (mDragging)
                {
                    hotGhost.style.left = p.x - 30;
                    hotGhost.style.top = p.y - 30;
                }
            });
            slot.RegisterCallback<PointerUpEvent>(ev =>
            {
                if (mPress != k) return;
                slot.ReleasePointer(ev.pointerId);
                if (mDragging)
                {
                    int target = ModernSlotAt(ev.position);
                    if (target >= 0 && target != k) PlayerActions.Local?.CmdSetHotbar(target, SlotEntry(k));
                    hotGhost.style.display = DisplayStyle.None;
                    mJustDragged = true;   // the click that follows this release is not a use
                }
                mPress = -1; mDragging = false;
            });
        }

        /// <summary>The slot's click handler asks this first: true = it was the end of a drag, so don't use the slot.</summary>
        bool ConsumeDragClick()
        {
            if (!mJustDragged) return false;
            mJustDragged = false;
            return true;
        }

        string SlotEntry(int i)
        {
            PlayerView v = PlayerView.Current;
            return v.hotbar != null && i >= 0 && i < v.hotbar.Length ? v.hotbar[i] : "";
        }

        int ModernSlotAt(Vector2 panelPos)
        {
            for (int i = 0; i < slots.Count; i++) if (slots[i].slot.worldBound.Contains(panelPos)) return i;
            return -1;
        }

        void ShowModernTip(int k)
        {
            if (mDragging || hotTip == null) return;
            string tip = HotbarTip(SlotEntry(k), PlayerCharacter.Local);
            if (tip == null) { hotTip.style.display = DisplayStyle.None; return; }
            hotTipText.text = tip;
            Rect sb = slots[k].slot.worldBound, bb = hotBar != null ? hotBar.worldBound : sb;
            float panelW = hotTip.parent != null ? hotTip.parent.worldBound.width : 1920f;
            float panelH = hotTip.parent != null ? hotTip.parent.worldBound.height : 1080f;
            hotTip.style.left = Mathf.Clamp(sb.center.x - 170f, 6f, panelW - 346f);
            hotTip.style.top = StyleKeyword.Auto;
            hotTip.style.bottom = panelH - bb.y + 8f;
            hotTip.style.display = DisplayStyle.Flex;
            hotTip.BringToFront();
        }

        /// <summary>Test scripts: "hover hot1".."hover hot6" shows that slot's tooltip without a mouse.</summary>
        static bool BotHotbar(out int slot)
        {
            slot = -1;
            if (BotHover == null || !BotHover.StartsWith("hot") || !int.TryParse(BotHover.Substring(3), out int n) || n < 1 || n > 6) return false;
            slot = n - 1;
            return true;
        }

        /// <summary>Each frame (modern HUD): keep the tooltip's numbers fresh while hovering.</summary>
        void UpdateModernTip()
        {
            if (hotTip == null || mDragging) return;
            if (BotHotbar(out int bot)) { if (mOver != bot || hotTip.style.display != DisplayStyle.Flex) { mOver = bot; ShowModernTip(bot); botTip = true; } }
            else if (botTip) { botTip = false; mOver = -1; hotTip.style.display = DisplayStyle.None; }
            if (mOver >= 0 && hotTip.style.display == DisplayStyle.Flex)
            {
                string tip = HotbarTip(SlotEntry(mOver), PlayerCharacter.Local);
                if (tip == null) hotTip.style.display = DisplayStyle.None;
                else if (hotTipText.text != tip) hotTipText.text = tip;
            }
        }
    }
}
