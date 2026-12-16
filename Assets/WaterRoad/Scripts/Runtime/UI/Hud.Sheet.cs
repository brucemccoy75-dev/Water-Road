using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WaterRoad.Combat;
using WaterRoad.Data;

namespace WaterRoad
{
    /// <summary>The character sheet's tabs.</summary>
    public enum SheetTab { Gear, Stats, Skills, Followers, Options }

    /// <summary>The Skills tab's own tabs.</summary>
    public enum SkillTab { Skills, Abilities, Special, Actions }

    /// <summary>
    /// The character sheet (12-14): one window with four tabs; Options (O) is the old Interface window (Hud.Layout.cs). Gear (I) is the paper doll and bag
    /// (Hud.Bag.cs), Stats (C) the old character window, Skills (K) everything the character can do,
    /// in four tabs:
    ///   Skills    what you know how to do outside a fight: gathering, making things.
    ///   Abilities your class's fighting moves (Warrior or Inventor), learned by level.
    ///   Special   things the world gave you: Echoes, and the magic Ezra teaches.
    ///   Actions   things anybody can do (Sit, for now).
    /// Only what the character has shows: nothing hints at what is coming. Every entry has its icon and
    /// a tooltip; abilities, Echoes and actions drag onto the hotbar (or right-click: first free slot).
    /// </summary>
    public sealed partial class Hud
    {
        static SheetTab sheetTab = SheetTab.Gear;
        static SkillTab skillTab = SkillTab.Abilities;

        struct SkillTile
        {
            public string entry;        // hotbar entry (ability id, "act:sit"), null = cannot go on the hotbar
            public string key;          // stable id for tests ("hover sk:kick")
            public string name;
            public Texture2D icon;
            public string face;         // two letters when there is no painting yet
            public Color tint;
            public string tip;
            public System.Action use;   // right-click / double-click
            public Rect rect;
        }

        readonly List<SkillTile> skillTiles = new List<SkillTile>();
        int skPress = -1;
        bool skDragging;
        Vector2 skPressAt;
        string skLastClick;
        float skLastClickTime;
        /// <summary>The modern hotbar slot a dragged skill would land on (-1 none), so it can light up.</summary>
        int sheetDropSlot = -1;

        static readonly Color WarriorTint = new Color32(0xF0, 0xA8, 0x3A, 255);
        static readonly Color SpecialTint = new Color32(0x5F, 0xF2, 0xFF, 255);

        // ---- Header: name, tabs, close ----

        void SheetHeader(PlayerCharacter me, Rect r, GUIStyle title)
        {
            PlayerView v = PlayerView.Current;
            string[] names = { "Gear", "Stats", "Skills", "Followers", "Options" };
            string[] keys = { "I", "C", "K", "", "O" };
            const float tw = 88f, gap = 4f;
            float tabsX = r.xMax - 92f - names.Length * (tw + gap);
            string extra = sheetTab == SheetTab.Gear ? $"   bag {v.bag.Count}/24" : "";
            UI.Label(new Rect(r.x + 12, r.y + 3, Mathf.Max(60f, tabsX - r.x - 16), 28),
                $"<b><color=#FFD27A>{me.CharacterName.Value}</color></b>   <size=13>level {me.Level.Value}{extra}</size>", title);
            for (int i = 0; i < names.Length; i++)
            {
                Rect b = new Rect(tabsX + i * (tw + gap), r.y + 4, tw, 24);
                if (TabButton(b, $"{names[i]} <size=11><color=#a8987f>{keys[i]}</color></size>", (int)sheetTab == i))
                {
                    sheetTab = (SheetTab)i;
                    selectedSlot = null;
                }
            }
            if (UI.Button(new Rect(r.xMax - 86, r.y + 4, 78, 24), "Close")) Close(Window.Bag);
        }

        /// <summary>A tab: a button, lit gold underneath when it is the open one.</summary>
        static bool TabButton(Rect b, string text, bool on)
        {
            var st = new GUIStyle(UI.skin.button) { richText = true };
            if (on) st.normal.textColor = st.hover.textColor = new Color(1f, 0.85f, 0.55f);
            bool hit = UI.Button(b, text, st);
            if (on) Fill(new Rect(b.x + 2, b.yMax - 3, b.width - 4, 3), HudGold);
            return hit;
        }

        void DrawSheetTab(PlayerCharacter me, Rect r)
        {
            Rect body = new Rect(r.x + 12, r.y + 36, r.width - 24, r.height - 46);
            if (sheetTab == SheetTab.Stats) DrawStatsTab(me, body);
            else if (sheetTab == SheetTab.Options) DrawOptionsTab(body);
            else if (sheetTab == SheetTab.Followers) DrawFollowersTab(body);
            else DrawSkillsTab(me, body);
        }

        // ---- Followers (Bruce 12-16) ----

        /// <summary>Everyone you've met who would walk with you: in your group or not, Add / Remove, and when one
        /// can't join right now, why (the button stays off).</summary>
        void DrawFollowersTab(Rect body)
        {
            PlayerView v = PlayerView.Current;
            var name = new GUIStyle(UI.skin.label) { fontSize = 18, richText = true };
            var small = new GUIStyle(UI.skin.label) { fontSize = 13, richText = true, wordWrap = true };
            small.normal.textColor = Muted;
            if (v.followers == null || v.followers.Count == 0)
            {
                UI.Label(new Rect(body.x, body.y + 6, body.width, 60), "Nobody walks with you yet. People you meet on the river who would come along will show here.", small);
                return;
            }
            UI.Label(new Rect(body.x, body.y, body.width, 22), "They follow you and fight beside you, and keep what they find. Sent away, they wait at your stone.", small);
            float y = body.y + 30f;
            const float rowH = 64f;
            foreach (PlayerView.Follower f in v.followers)
            {
                Rect row = new Rect(body.x, y, body.width, rowH - 6f);
                Fill(row, new Color(0.05f, 0.04f, 0.04f, 0.55f));
                if (f.with) Fill(new Rect(row.x, row.y, 3f, row.height), HudGold);
                // A letter for a face until there are plates.
                Rect face = new Rect(row.x + 10, row.y + 8, row.height - 16, row.height - 16);
                Fill(face, new Color(0.18f, 0.15f, 0.12f, 0.9f));
                var letter = new GUIStyle(UI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
                letter.normal.textColor = HudGold;
                UI.Label(face, f.name.Substring(0, 1), letter);
                float tx = face.xMax + 12, bw = 110f;
                UI.Label(new Rect(tx, row.y + 6, row.width - (tx - row.x) - bw - 20, 26), $"<b><color=#FFD27A>{f.name}</color></b>", name);
                string line = f.status + (!f.with && !f.canAdd && !string.IsNullOrEmpty(f.reason) ? $"  <color=#d9826b>Can't join now: {f.reason}</color>" : "");
                UI.Label(new Rect(tx, row.y + 32, row.width - (tx - row.x) - bw - 20, 24), line, small);
                Rect b = new Rect(row.xMax - bw - 10, row.y + (row.height - 30) / 2f, bw, 30);
                bool was = UI.enabled;
                if (f.with)
                {
                    if (UI.Button(b, "Remove")) PlayerActions.Local?.CmdChat($"/follower remove {f.key}");
                }
                else
                {
                    UI.enabled = was && f.canAdd;
                    if (UI.Button(b, "Add to group")) PlayerActions.Local?.CmdChat($"/follower add {f.key}");
                    UI.enabled = was;
                }
                y += rowH;
            }
        }

        // ---- Stats ----

        void DrawStatsTab(PlayerCharacter me, Rect body)
        {
            GameData gd = GameData.Get();
            PlayerView v = PlayerView.Current;
            ExpertiseDef cls = gd.Expertise(me.Expertise.Value);
            Stats baseStats = me.Stats.Value, gear = me.GearStats.Value, eff = me.Effective();
            int unspent = me.UnspentStats.Value;

            float leftW = Mathf.Floor(body.width * 0.6f);
            Rect left = new Rect(body.x, body.y, leftW, body.height);
            Rect right = new Rect(body.x + leftW + 14, body.y, body.width - leftW - 14, body.height);

            // Who, and how far along
            string clsName = cls != null ? $"<color=#{ColorUtility.ToHtmlStringRGB(me.Expertise.Value == Classes.Inventor ? Classes.InventorColour : Classes.WarriorColour)}>{cls.displayName}</color>" : "<color=#a8987f>no class yet</color>";
            UI.Label(new Rect(left.x, left.y, left.width, 24), $"{EraName(me.Era.Value)}  ·  {clsName}  ·  level {me.Level.Value}");
            int need = Rules.XpToNext(me.Level.Value);
            bool max = me.Level.Value >= Rules.MaxLevel;
            Bar(new Rect(left.x, left.y + 28, left.width, 16), max ? 1f : (float)me.Xp.Value / need, new Color32(0x8F, 0xA0, 0x7A, 255),
                max ? "max level" : $"XP {me.Xp.Value} / {need}");

            // The six stats, each with what it feeds
            var name = new GUIStyle(UI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold, richText = true };
            var feed = new GUIStyle(UI.skin.label) { fontSize = 13, richText = true, wordWrap = false, clipping = TextClipping.Clip };
            feed.normal.textColor = Muted;
            float y = left.y + 56, row = Mathf.Clamp((left.height - 56 - 54) / 6f, 34f, 52f);
            for (int i = 0; i < 6; i++)
            {
                Rect rr = new Rect(left.x, y + i * row, left.width, row - 4);
                Fill(rr, new Color(0.96f, 0.92f, 0.85f, i % 2 == 0 ? 0.05f : 0.025f));
                UI.Label(new Rect(rr.x + 8, rr.y + 2, 70, 24), $"<color={Classes.StatColours[i]}>{Stats.Names[i]}</color>", name);
                string g = gear[i] != 0 ? $"  <size=13><color=#A9E07A>{(gear[i] > 0 ? "+" : "")}{gear[i]} gear</color></size>" : "";
                string now = eff[i] != baseStats[i] + gear[i] ? $"  <size=13><color=#FF8370>now {eff[i]}</color></size>" : "";
                UI.Label(new Rect(rr.x + 70, rr.y + 2, 170, 24), $"<b>{baseStats[i]}</b>{g}{now}", new GUIStyle(name) { fontStyle = FontStyle.Normal });
                UI.Label(new Rect(rr.x + 8, rr.y + 23, rr.width - 50, 21), Classes.StatFeeds[i], feed);
                if (unspent > 0 && UI.Button(new Rect(rr.xMax - 38, rr.y + (rr.height - 28) / 2f, 30, 28), "+")) PlayerActions.Local?.CmdSpendStat(i);
            }
            float fy = y + 6 * row + 4;
            UI.Label(new Rect(left.x, fy, left.width, 24), unspent > 0
                ? $"<b><color=#FFD27A>{unspent} stat point{(unspent > 1 ? "s" : "")} to spend</color></b>  <size=13>(press +)</size>"
                : "<size=13><color=#a8987f>No stat points to spend. You get more as you level.</color></size>");

            // What it all adds up to
            Fill(new Rect(right.x - 8, right.y, 1, right.height), new Color(0.96f, 0.92f, 0.85f, 0.12f));
            var head = new GUIStyle(UI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold };
            head.normal.textColor = HudGold;
            UI.Label(new Rect(right.x, right.y, right.width, 24), "All told", head);
            var lines = new List<(string k, string val)>();
            Vitals vit = me.Vitals;
            if (vit != null)
            {
                lines.Add(("Health", $"{vit.Health.Value} / {vit.MaxHealth.Value}"));
                lines.Add((cls != null ? cls.energyName : "Energy", $"{vit.Energy.Value} / {vit.MaxEnergy.Value}"));
            }
            ItemDef wpn = gd.Item(v.equipped.FirstOrDefault(x => x.slot == "eq:MainHand").item);
            int armour = v.equipped.Sum(x => gd.Item(x.item) != null ? gd.Item(x.item).armour : 0);
            lines.Add(("Armour", armour.ToString()));
            lines.Add(("Weapon", wpn != null ? $"{wpn.Dps:0.0} dps" : "bare hands"));
            int Res(System.Func<ItemDef, int> f) => v.equipped.Sum(x => gd.Item(x.item) is ItemDef d ? f(d) : 0);
            int shock = Res(d => d.resistShock), fire = Res(d => d.resistFire), poison = Res(d => d.resistPoison), nanite = Res(d => d.resistNanite);
            if (shock > 0) lines.Add(("Shock resist", "+" + shock));
            if (fire > 0) lines.Add(("Fire resist", "+" + fire));
            if (poison > 0) lines.Add(("Poison resist", "+" + poison));
            if (nanite > 0) lines.Add(("Nanite resist", "+" + nanite));
            var k = new GUIStyle(UI.skin.label) { fontSize = 15 };
            k.normal.textColor = Muted;
            var val = new GUIStyle(UI.skin.label) { fontSize = 15, alignment = TextAnchor.UpperRight, fontStyle = FontStyle.Bold };
            val.normal.textColor = BagSand;
            for (int i = 0; i < lines.Count; i++)
            {
                UI.Label(new Rect(right.x, right.y + 30 + i * 24, right.width, 22), lines[i].k, k);
                UI.Label(new Rect(right.x, right.y + 30 + i * 24, right.width - 4, 22), lines[i].val, val);
            }
        }

        // ---- Skills ----

        List<SkillTile> BuildTiles(PlayerCharacter me, SkillTab tab)
        {
            GameData gd = GameData.Get();
            PlayerView v = PlayerView.Current;
            var list = new List<SkillTile>();
            switch (tab)
            {
                case SkillTab.Skills:
                    list.Add(new SkillTile
                    {
                        key = "gathering", name = "Gathering", icon = Icons.Skill("gathering") ?? Icons.Item("reeds"), face = "Ga", tint = HudGold,
                        tip = "<b>Gathering</b>\nTake wood, reeds, stone and whatever else the land gives: walk up to it and press E. What you empty grows back in time.",
                    });
                    if (v.recipes.Count > 0)
                    {
                        var known = v.recipes.Select(id => gd.Recipe(id)).Where(rc => rc != null).Select(rc => gd.Item(rc.output)?.displayName).Where(n => n != null).ToList();
                        string some = string.Join(", ", known.Take(8)) + (known.Count > 8 ? $" and {known.Count - 8} more" : "");
                        list.Add(new SkillTile
                        {
                            key = "making", name = "Making", icon = Icons.Skill("making") ?? Icons.Item("flint_hatchet"), face = "Ma", tint = HudGold,
                            tip = $"<b>Making</b>\nYou know how to make {known.Count} thing{(known.Count == 1 ? "" : "s")}: {some}.\n<size=13><color=#a8987f>Right-click to open Make (B).</color></size>",
                            use = () => Show(Window.Craft),
                        });
                    }
                    break;
                case SkillTab.Abilities:
                case SkillTab.Special:
                    foreach (string id in v.abilities)
                    {
                        AbilityDef d = gd.Ability(id);
                        if (d == null || (d.expertise == "echo") != (tab == SkillTab.Special)) continue;
                        list.Add(new SkillTile
                        {
                            entry = d.passive ? null : d.id, key = d.id, name = d.displayName, icon = Icons.Skill(d.id),
                            face = string.IsNullOrEmpty(d.iconText) ? Short(d.displayName) : d.iconText,
                            tint = d.expertise == "echo" || d.expertise == Classes.Inventor ? SpecialTint : WarriorTint,
                            tip = HotbarTip(d.id, me),
                        });
                    }
                    if (tab == SkillTab.Abilities) list = list.OrderBy(t => Classes.SkillLevel(gd.Ability(t.key), me != null ? me.Expertise.Value : null)).ToList();
                    if (tab == SkillTab.Special && !string.IsNullOrEmpty(v.magic))
                    {
                        string school = Cap(v.magic);
                        list.Add(new SkillTile
                        {
                            key = "magic", name = school, icon = Icons.Skill("magic_" + v.magic), face = school.Substring(0, Mathf.Min(2, school.Length)),
                            tint = v.magic == "life" ? new Color(0.6f, 0.95f, 0.55f) : v.magic == "death" ? new Color(0.75f, 0.7f, 1f) : new Color(1f, 0.45f, 0.4f),
                            tip = $"<b>{school}</b>   <size=13><color=#a8987f>taught by Ezra</color></size>\n" + MagicTip(v.magic) +
                                  "\n<size=13><color=#a8987f>You don't feel it yet.</color></size>",
                        });
                    }
                    break;
                case SkillTab.Actions:
                    foreach (string a in WaterRoad.Server.GameServer.HotbarActions)
                        list.Add(new SkillTile { entry = a, key = a.Substring(4), name = ActionName(a), icon = Icons.Hotbar(a), face = ActionFace(a), tint = HudGold, tip = ActionTip(a) });
                    break;
            }
            return list;
        }

        static string MagicTip(string school) => school switch
        {
            "life" => "Keeping something going after it ought to stop.",
            "death" => "Down here death isn't an ending. It's a door that swings both ways.",
            _ => "Pain is just a message. Ezra would teach you to send it.",
        };

        // Actions: things anyone can put on the hotbar ("act:<id>").
        static string ActionName(string id) => id == "act:sit" ? "Sit" : id.Substring(4);
        static string ActionFace(string id) => id == "act:sit" ? "Si" : Short(ActionName(id));
        static string ActionTip(string id) => id == "act:sit"
            ? "<b>Sit</b>   <size=13><color=#a8987f>Action</color></size>\nSit down, or stand up again. Sitting out of a fight brings health and energy back faster. Moving stands you up.\n<size=13><color=#a8987f>Key: X</color></size>"
            : $"<b>{ActionName(id)}</b>";

        void DrawSkillsTab(PlayerCharacter me, Rect body)
        {
            Event e = Event.current;
            PlayerView v = PlayerView.Current;

            // The four tabs, each with how many it holds
            var counts = new int[4];
            for (int i = 0; i < 4; i++) counts[i] = BuildTiles(me, (SkillTab)i).Count;
            string[] names = { "Skills", "Abilities", "Special", "Actions" };
            float tw = Mathf.Min(130f, (body.width - 12f) / 4f);
            for (int i = 0; i < 4; i++)
                if (TabButton(new Rect(body.x + i * (tw + 4), body.y, tw, 26), counts[i] > 0 ? $"{names[i]} <size=12><color=#a8987f>{counts[i]}</color></size>" : names[i], (int)skillTab == i))
                    skillTab = (SkillTab)i;

            skillTiles.Clear();
            skillTiles.AddRange(BuildTiles(me, skillTab));
            Rect grid = new Rect(body.x, body.y + 38, body.width, body.height - 38 - 40);
            const float icon = 64f, cellW = 104f, cellH = 104f;
            int cols = Mathf.Max(1, Mathf.FloorToInt((grid.width + 8) / cellW));
            var nm = new GUIStyle(UI.skin.label) { fontSize = 14, alignment = TextAnchor.UpperCenter, wordWrap = true, clipping = TextClipping.Clip };
            nm.normal.textColor = BagSand;
            var face = new GUIStyle(UI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            var keyNo = new GUIStyle(UI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperRight };
            keyNo.normal.textColor = HudGold;
            Vector2 m = MouseP;
            int over = -1;
            for (int i = 0; i < skillTiles.Count; i++)
            {
                SkillTile t = skillTiles[i];
                float cx = grid.x + (i % cols) * cellW, cy = grid.y + (i / cols) * cellH;
                Rect r = new Rect(cx + (cellW - icon) / 2f, cy, icon, icon);
                t.rect = r;
                skillTiles[i] = t;
                bool hover = r.Contains(m);
                if (hover) over = i;
                Fill(r, hover || skPress == i ? HudGold : new Color(t.tint.r, t.tint.g, t.tint.b, 0.45f));
                Fill(new Rect(r.x + 1, r.y + 1, r.width - 2, r.height - 2), new Color(0.05f, 0.04f, 0.04f, 0.92f));
                bool lifted = skDragging && skPress == i;
                if (t.icon != null) Pic(new Rect(r.x + 2, r.y + 2, r.width - 4, r.height - 4), t.icon, lifted ? 0.35f : 1f);
                else
                {
                    face.normal.textColor = new Color(t.tint.r, t.tint.g, t.tint.b, lifted ? 0.35f : 1f);
                    UI.Label(r, t.face, face);
                }
                int onBar = t.entry != null && v.hotbar != null ? System.Array.IndexOf(v.hotbar, t.entry) : -1;
                if (onBar >= 0) UI.Label(new Rect(r.x, r.y + 2, r.width - 4, 16), (onBar + 1).ToString(), keyNo);   // which hotbar key has it
                UI.Label(new Rect(cx + 2, r.yMax + 3, cellW - 4, cellH - icon - 6), t.name, nm);
            }
            if (skillTiles.Count == 0)
            {
                var none = new GUIStyle(UI.skin.label) { fontSize = 15, fontStyle = FontStyle.Italic, alignment = TextAnchor.MiddleCenter, wordWrap = true };
                none.normal.textColor = Muted;
                UI.Label(grid, skillTab == SkillTab.Abilities ? "Nothing yet. Put your hand on a stone." : "Nothing here yet.", none);
            }

            var hint = new GUIStyle(UI.skin.label) { fontSize = 13, wordWrap = true };
            hint.normal.textColor = Muted;
            UI.Label(new Rect(body.x, body.yMax - 36, body.width, 36), skillTab == SkillTab.Skills
                ? "What you know how to do. Skills come with living here; nobody trains them."
                : "Drag onto the hotbar, or right-click to put it in the first free slot. The number is its hotbar key.", hint);

            // ---- Mouse: press, drag onto the hotbar, right-click / double-click ----
            if (e.type == EventType.MouseDown && over >= 0)
            {
                SkillTile t = skillTiles[over];
                if (e.button == 1) { UseTile(t); e.Use(); }
                else if (e.button == 0) { skPress = over; skPressAt = m; skDragging = false; e.Use(); }
            }
            else if (e.type == EventType.MouseDrag && skPress >= 0)
            {
                if ((m - skPressAt).sqrMagnitude > 36f && skPress < skillTiles.Count && skillTiles[skPress].entry != null) skDragging = true;
                e.Use();
            }
            else if (e.rawType == EventType.MouseUp && skPress >= 0)
            {
                if (skPress < skillTiles.Count)
                {
                    SkillTile t = skillTiles[skPress];
                    if (skDragging)
                    {
                        int slot = HotbarSlotUnderMouse();
                        if (slot >= 0) PlayerActions.Local?.CmdSetHotbar(slot, t.entry);
                    }
                    else
                    {
                        bool twice = skLastClick == t.key && Time.unscaledTime - skLastClickTime < 0.35f;
                        skLastClick = t.key; skLastClickTime = Time.unscaledTime;
                        if (twice) UseTile(t);
                    }
                }
                skPress = -1; skDragging = false;
                if (e.type != EventType.Used) e.Use();
            }
            sheetDropSlot = skDragging ? HotbarSlotUnderMouse() : -1;

            // ---- On top: the dragged icon, or the tooltip ----
            if (e.type != EventType.Repaint) return;
            if (skDragging && skPress >= 0 && skPress < skillTiles.Count)
            {
                SkillTile t = skillTiles[skPress];
                if (!Modern && sheetDropSlot >= 0) { Rect h = hotbarRects[sheetDropSlot]; Fill(new Rect(h.x, h.y - 3, h.width, 3), HudGold); }
                Rect g = new Rect(m.x - 28, m.y - 28, 56, 56);
                Fill(g, new Color(0.08f, 0.09f, 0.1f, 0.85f));
                if (t.icon != null) Pic(new Rect(g.x + 1, g.y + 1, g.width - 2, g.height - 2), t.icon, 0.9f);
                else { face.normal.textColor = t.tint; UI.Label(g, t.face, face); }
                return;
            }
            int tipAt = over >= 0 && skPress < 0 ? over : -1;
            if (tipAt < 0 && BotHover != null && BotHover.StartsWith("sk:")) tipAt = skillTiles.FindIndex(x => x.key == BotHover.Substring(3));   // tests: "hover sk:kick"
            if (tipAt >= 0)
            {
                SkillTile t = skillTiles[tipAt];
                SkillTipBox(t.tip, t.icon, tipAt == over ? m : t.rect.center);
            }
        }

        void UseTile(SkillTile t)
        {
            if (t.use != null) { t.use(); return; }
            if (t.entry == null) return;
            PlayerView v = PlayerView.Current;
            int at = System.Array.IndexOf(v.hotbar, t.entry);
            if (at >= 0) { ShowToast($"{t.name} is already on your hotbar, key {at + 1}."); return; }
            int free = System.Array.IndexOf(v.hotbar, "");
            if (free < 0) { ShowToast("Your hotbar is full. Drag it onto the slot you want instead."); return; }
            PlayerActions.Local?.CmdSetHotbar(free, t.entry);
        }

        /// <summary>The hotbar slot under the mouse, in either HUD (-1 none). Called inside OnGUI.</summary>
        int HotbarSlotUnderMouse()
        {
            Vector2 px = Event.current.mousePosition;   // pixels, top-left origin
            if (!Modern)
            {
                Vector2 p = px / Z;
                for (int i = 0; i < 6; i++) if (hotbarRects[i].width > 0 && hotbarRects[i].Contains(p)) return i;
                return -1;
            }
            if (root == null || slots.Count == 0) return -1;
            Rect rb = root.worldBound;   // the panel fills the screen; scale pixels into panel points
            if (rb.width <= 0 || rb.height <= 0) return -1;
            return ModernSlotAt(new Vector2(rb.x + px.x * rb.width / Screen.width, rb.y + px.y * rb.height / Screen.height));
        }

        void SkillTipBox(string text, Texture2D icon, Vector2 mouse)
        {
            if (string.IsNullOrEmpty(text)) return;
            var st = new GUIStyle(UI.skin.label) { richText = true, wordWrap = true, fontSize = 15, padding = new RectOffset(0, 0, 0, 0) };
            st.normal.textColor = BagSand;
            const float w = 360f;
            float pad = icon != null ? 70f : 0f;
            float h = Mathf.Max(UI.CalcHeight(st, text, w - 24f - pad) + 20f, icon != null ? 84f : 0f);
            float x = mouse.x + 18f, y = mouse.y + 14f;
            if (x + w > SW - 6f) x = mouse.x - w - 12f;
            if (y + h > SH - 6f) y = Mathf.Max(6f, SH - 6f - h);
            Rect box = new Rect(x, y, w, h);
            Fill(box, new Color(1f, 0.82f, 0.48f, 0.55f));
            Fill(new Rect(box.x + 1, box.y + 1, box.width - 2, box.height - 2), new Color(0.07f, 0.055f, 0.05f, 1f));
            if (icon != null) Pic(new Rect(box.xMax - 74f, box.y + 10, 64f, 64f), icon, 1f);
            UI.Label(new Rect(box.x + 12, box.y + 10, w - 24f - pad, h - 20f), text, st);
        }
    }
}
