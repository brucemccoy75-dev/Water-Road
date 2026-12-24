using System.Collections.Generic;
using System.Linq;
using FishNet.Object;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UIElements;
using WaterRoad.Combat;
using WaterRoad.Data;
using WaterRoad.Net;
using WaterRoad.World;

namespace WaterRoad
{
    /// <summary>
    /// The game HUD in UI Toolkit (style: Resources/UI/Hud.uss): unit and party frames, target
    /// frame with its readying bar, nameplates, minimap with zone name, the Discovery Log tracker,
    /// hotbar with cooldown sweeps, tabbed chat, the interact prompt, toasts, zone titles and
    /// floating damage numbers. Two voices: warm glass for people, cyan Chakra Petch for anything
    /// the architect touches, and as Suspicion rises the cyan creeps into the frames.
    /// The windows (bag, character, expertise, log, talk), the intro and the death fade stay IMGUI,
    /// restyled by <see cref="Skin"/>.
    /// </summary>
    public sealed partial class Hud
    {
        /// <summary>True once the UI Toolkit HUD is up; the IMGUI versions of its parts stop drawing.</summary>
        public static bool Modern { get; private set; }
        static bool PointerOverHud;

        UIDocument doc;
        VisualElement root;

        // Unit frame
        Label portrait, unitName, unitSub, unitState;
        HBar hpBar, enBar, xpBar;
        VisualElement effectsRow, unitFrame;
        // Party
        VisualElement partyBox;
        readonly List<(VisualElement box, Label name, HBar hp)> partyRows = new List<(VisualElement, Label, HBar)>();
        // Target
        VisualElement targetFrame;

        /// <summary>Where the chat box is on the screen, in pixels from the top left.</summary>
        public static Rect ChatRect
        {
            get
            {
                Rect panel = instance != null && instance.root != null ? instance.root.worldBound : Rect.zero;
                if (!Modern || instance.chatBox == null || !(panel.height > 0f)) return new Rect(16f, Screen.height * 0.72f, 440f, Screen.height * 0.24f);
                Rect c = instance.chatBox.worldBound;
                float k = Screen.height / panel.height;
                return new Rect((c.x - panel.x) * k, (c.y - panel.y) * k, c.width * k, c.height * k);
            }
        }
        Label targetName, targetSub;
        HBar targetHp, targetCast;
        float targetCastMax; NetworkObject targetCastOf;
        // Minimap
        VisualElement mapCircle, mapImage, meArrow;
        Label zoneLabel, coordLabel;
        readonly List<VisualElement> pips = new List<VisualElement>();
        // Compass strip (top centre), on with the minimap once the welcome kit's compass is yours
        VisualElement compassStrip, compassTarget;
        Label compassTargetText;
        readonly List<(Label label, float deg)> compassMarks = new List<(Label, float)>();
        const float CompassWidth = 440f;
        // Tracker
        VisualElement tracker, trackerList;
        HBar suspicionBar;
        // Hotbar
        readonly List<(VisualElement slot, Label face, Label name, VisualElement cd, Label cdText)> slots = new List<(VisualElement, Label, Label, VisualElement, Label)>();
        readonly List<VisualElement> slotIcons = new List<VisualElement>();
        VisualElement readyBox; HBar readyBar;
        // Chat
        ScrollView chatScroll;
        TextField chatInput;
        readonly List<Button> tabs = new List<Button>();
        int chatTab, chatShown = -1, chatVersion, chatShownVersion = -1;
        // Centre
        VisualElement promptBox; Label promptKey, promptText;
        Label toastLabel, zoneTitle, zoneSub, helpLabel;
        float zoneTitleUntil; string lastZone;
        // Nameplates and floating numbers
        readonly Dictionary<TextMesh, Plate> plates = new Dictionary<TextMesh, Plate>();
        float nextPlateScan;
        // The architect's creep
        float creep, nextGlitch; VisualElement glitched; float glitchUntil;

        static readonly Color Sand = new Color32(0xF4, 0xEA, 0xD8, 255);
        static readonly Color KitGold = new Color32(0xFF, 0xD2, 0x7A, 255);
        static readonly Color KitCyan = new Color32(0x5F, 0xF2, 0xFF, 255);
        static readonly Color KitHealth = new Color32(0xE0, 0x47, 0x3C, 255);
        static readonly Color KitParty = new Color32(0xA9, 0xE0, 0x7A, 255);

        sealed class Plate
        {
            public VisualElement box; public Label name, sub; public HBar bar;
            public Vitals vitals; public NetworkObject net; public int lastHealth = -1;
            // Line of sight from the camera: walls and terrain hide the plate.
            public bool seen = true; public float nextSight, fade = 1f;
        }

        static readonly RaycastHit[] sightHits = new RaycastHit[24];

        /// <summary>Bot: log every nameplate near the camera, whether it is shown and why.</summary>
        partial void BotPlates()
        {
            Camera cam = Camera.main;
            foreach (var kv in plates)
            {
                if (kv.Key == null || cam == null) continue;
                Plate pl = kv.Value;
                float d = Vector3.Distance(cam.transform.position, kv.Key.transform.position);
                if (d > 45f) continue;
                bool tgt = pl.net != null && Hud.TargetObject == pl.net;
                Debug.Log($"[WaterRoad] bot: plate '{kv.Key.text}' {d:F1} m seen {pl.seen} fade {pl.fade:F2} shown {pl.box.style.display.value == DisplayStyle.Flex} target {tgt}");
            }
            Debug.Log($"[WaterRoad] bot: ring {(ring != null && ring.enabled ? "on " + (ringFor != null ? ringFor.name : "?") + $" r {ringRadius:F2}" : "off")} shader {(ring != null && ring.sharedMaterial != null ? ring.sharedMaterial.shader.name : "none")}");
        }

        /// <summary>True when nothing solid but people and creatures lies between the camera and the point.</summary>
        static bool ClearSight(Vector3 eye, Vector3 to, Transform owner)
        {
            Vector3 d = to - eye;
            float len = d.magnitude;
            if (len < 0.05f) return true;
            int n = Physics.RaycastNonAlloc(eye, d / len, sightHits, len, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = sightHits[i].collider;
                if (c == null) continue;
                if (owner != null && c.transform.IsChildOf(owner)) continue;
                if (c.GetComponentInParent<Combatant>() != null) continue; // people and creatures never hide a plate
                if (c.GetComponent<SightThrough>() != null) continue;     // a movement-only blocker box
                return false;
            }
            return true;
        }

        /// <summary>A bar: track, fill and centred text.</summary>
        sealed class HBar
        {
            public VisualElement el, fill; public Label text;
            public HBar(VisualElement parent, string fillClass, bool thin = false, bool withText = true)
            {
                el = new VisualElement(); el.AddToClassList("bar"); if (thin) el.AddToClassList("thin");
                fill = new VisualElement(); fill.AddToClassList("bar-fill"); fill.AddToClassList(fillClass);
                el.Add(fill);
                if (withText) { text = new Label(); text.AddToClassList("bar-text"); el.Add(text); }
                parent.Add(el);
            }
            public void Set(float frac, string label = null)
            {
                fill.style.width = Length.Percent(Mathf.Clamp01(frac) * 100f);
                if (text != null && label != null) text.text = label;
            }
            public void Color(Color c) => fill.style.backgroundColor = c;
        }

        static Label L(VisualElement parent, string cls, string text = "")
        {
            var l = new Label(text);
            foreach (string c in cls.Split(' ')) if (c.Length > 0) l.AddToClassList(c);
            l.pickingMode = PickingMode.Ignore;
            parent?.Add(l);
            return l;
        }

        static VisualElement E(VisualElement parent, string cls, PickingMode pick = PickingMode.Ignore)
        {
            var v = new VisualElement();
            foreach (string c in cls.Split(' ')) if (c.Length > 0) v.AddToClassList(c);
            v.pickingMode = pick;
            parent?.Add(v);
            return v;
        }

        // ---- Build ----

        void BuildModern()
        {
            if (NetworkBootstrap.IsHeadless) return;
            var panel = Resources.Load<PanelSettings>("UI/HudPanel");
            var sheet = Resources.Load<StyleSheet>("UI/Hud");
            if (panel == null || sheet == null) { Debug.LogWarning("[WaterRoad] HUD panel or style missing; keeping the old HUD"); return; }

            // UI Toolkit reads the Input System through an EventSystem with its UI module.
            if (EventSystem.current == null && FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                DontDestroyOnLoad(es);
            }

            var go = new GameObject("Game HUD");
            go.transform.SetParent(transform, false);
            doc = go.AddComponent<UIDocument>();
            doc.panelSettings = panel;
            root = doc.rootVisualElement;
            root.styleSheets.Add(sheet);
            root.AddToClassList("root");
            if (BodyFont() != null) root.style.unityFontDefinition = FontDefinition.FromFont(BodyFont());
            root.pickingMode = PickingMode.Ignore;
            HookFloats();

            // Unit frame
            unitFrame = E(root, "unit glass", PickingMode.Position);
            portrait = L(unitFrame, "portrait");
            var body = E(unitFrame, "unit-body");
            unitName = L(body, "name");
            unitSub = L(body, "sub");
            hpBar = new HBar(body, "fill-health");
            enBar = new HBar(body, "fill-grit");
            xpBar = new HBar(body, "fill-xp", true, false);
            unitState = L(body, "state");
            effectsRow = E(root, "effects");
            partyBox = E(root, "party");

            // Target
            targetFrame = E(root, "target glass", PickingMode.Position);
            targetName = L(targetFrame, "target-name");
            targetHp = new HBar(targetFrame, "fill-health");
            targetSub = L(targetFrame, "target-sub");
            targetCast = new HBar(targetFrame, "fill-cast");
            targetCast.el.AddToClassList("cast");

            // Minimap
            var mapBox = E(root, "mapbox");
            zoneLabel = L(mapBox, "zone");
            mapCircle = E(mapBox, "map", PickingMode.Position);
            mapImage = E(mapCircle, "map-image");
            Texture2D map = Resources.Load<Texture2D>("UI/Map") ?? MapTexture;
            if (map != null) mapImage.style.backgroundImage = new StyleBackground(map);
            foreach (var (t, x, y) in new[] { ("N", 89f, 2f), ("S", 90f, 170f), ("E", 176f, 86f), ("W", 4f, 86f) })
            {
                var c = L(mapCircle, "compass", t);
                c.style.left = x; c.style.top = y;
            }
            meArrow = new VisualElement { pickingMode = PickingMode.Ignore };
            meArrow.style.position = Position.Absolute;
            meArrow.style.left = 95; meArrow.style.top = 95;
            meArrow.generateVisualContent += DrawArrow;
            mapCircle.Add(meArrow);
            coordLabel = L(mapBox, "clock");
            // The world map (Bruce 12-16): click the minimap, or the line under it, or press M.
            mapCircle.RegisterCallback<ClickEvent>(_ => Toggle(Window.Map));
            var mapButton = L(mapBox, "clock", "World map  (M)");
            mapButton.pickingMode = PickingMode.Position;
            mapButton.style.color = KitGold;
            mapButton.RegisterCallback<ClickEvent>(_ => Toggle(Window.Map));

            // Compass strip: headings slide past as you turn; a gold diamond marks where the needle points.
            BuildCrawl(root);
            compassStrip = E(root, "compass-strip glass");
            string[] heads = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
            for (int i = 0; i < 24; i++)
            {
                float deg = i * 15f;
                bool major = i % 3 == 0;
                var l = L(compassStrip, major ? "compass-head" + (i % 6 == 0 ? " cardinal" : "") : "compass-tick", major ? heads[i / 3] : "|");
                compassMarks.Add((l, deg));
            }
            compassTarget = E(compassStrip, "compass-target");
            compassTargetText = L(root, "compass-target-text");

            // Tracker
            tracker = E(root, "tracker glass");
            // Under whatever the map box holds, so its last line never runs into the log's title (Bruce 12-23).
            mapBox.RegisterCallback<GeometryChangedEvent>(_ => { if (mapBox.layout.height > 100f) tracker.style.top = mapBox.layout.yMax + 8f; });
            L(tracker, "tracker-head", "DISCOVERY LOG");
            trackerList = E(tracker, "");
            suspicionBar = new HBar(tracker, "fill-xp", true, false);
            suspicionBar.el.AddToClassList("suspicion");

            // Hotbar
            var bar = E(root, "hotbar glass", PickingMode.Position);
            for (int i = 0; i < 6; i++)
            {
                int k = i;
                var s = E(bar, "slot", PickingMode.Position);
                slotIcons.Add(E(s, "slot-icon"));
                var face = L(s, "slot-face");
                var nm = L(s, "slot-name");
                var cd = E(s, "slot-cd");
                var cdt = L(s, "slot-cdtext");
                L(s, "slot-key", (i + 1).ToString());
                s.RegisterCallback<ClickEvent>(_ => { if (ConsumeDragClick()) return; if (pickingSlot >= 0) pickingSlot = k; else PlayerActions.Local?.CmdUseSlot(k); });
                WireModernSlot(root, bar, s, k);   // tooltip and drag to rearrange (Hud.Hotbar.cs)
                slots.Add((s, face, nm, cd, cdt));
            }
            BuildRecall(root, bar);   // the recall stone after slot 6 (Hud.Recall.cs)
            readyBox = E(root, "readying glass");
            readyBar = new HBar(readyBox, "fill-cast");
            BuildStamina();   // Hud.Stamina.cs: shows only while running or swimming

            // Chat
            chatBox = E(root, "chat glass", PickingMode.Position);
            var tabRow = E(chatBox, "tabs", PickingMode.Position);
            string[] names = { "All", "Talk", "Combat", "Story" };
            for (int i = 0; i < names.Length; i++)
            {
                int k = i;
                var b = new Button(() => { chatTab = k; chatShownVersion = -1; }) { text = names[i] };
                b.AddToClassList("tab");
                tabRow.Add(b);
                tabs.Add(b);
            }
            chatScroll = new ScrollView(ScrollViewMode.Vertical);
            chatScroll.AddToClassList("chat-scroll");
            chatScroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            chatBox.Add(chatScroll);
            chatInput = new TextField { maxLength = 240 };
            chatInput.AddToClassList("chat-input");
            chatInput.style.display = DisplayStyle.None;
            chatInput.RegisterCallback<KeyDownEvent>(OnChatKey, TrickleDown.TrickleDown);
            chatBox.Add(chatInput);

            // Centre
            promptBox = E(root, "prompt glass");
            promptKey = L(promptBox, "key", "E");
            promptText = L(promptBox, "prompt-text label");
            toastLabel = L(root, "toast");
            zoneTitle = L(root, "zone-title");
            zoneSub = L(root, "zone-sub");
            helpLabel = L(root, "help", HelpLine);

            Feel.Ensure(transform);
            SpellFx.Ensure(transform);
            Modern = true;
            Debug.Log("[WaterRoad] HUD: UI Toolkit");
        }

        /// <summary>A top-down picture of the valley for the minimap, set by the world builder.</summary>
        public static Texture2D MapTexture;

        void DrawArrow(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            p.fillColor = KitGold;
            p.strokeColor = new Color(0.08f, 0.06f, 0.05f, 0.9f);
            p.lineWidth = 1.5f;
            p.BeginPath();
            p.MoveTo(new Vector2(0, -9));
            p.LineTo(new Vector2(6, 7));
            p.LineTo(new Vector2(0, 3));
            p.LineTo(new Vector2(-6, 7));
            p.ClosePath();
            p.Fill();
            p.Stroke();
        }

        void OnChatKey(KeyDownEvent e)
        {
            if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
            {
                string line = chatInput.value;
                if (line.Trim().Length > 0 && !DevCommands.TryRun(line)) PlayerActions.Local?.CmdChat(line);
                CloseChatInput();
                e.StopImmediatePropagation();
            }
            else if (e.keyCode == KeyCode.Escape)
            {
                CloseChatInput();
                e.StopImmediatePropagation();
            }
        }

        void OpenChatInput()
        {
            chatInput.value = "";
            chatInput.style.display = DisplayStyle.Flex;
            chatInput.schedule.Execute(() => chatInput.Focus());
            Typing = true;
        }

        void CloseChatInput()
        {
            chatInput.value = "";
            chatInput.Blur();
            chatInput.style.display = DisplayStyle.None;
            ignoreEnterUntil = Time.unscaledTime + 0.15f;
            Typing = false;
        }
        float ignoreEnterUntil;

        // ---- Update ----

        void UpdateModern()
        {
            if (!Modern || root == null) return;
            PlayerCharacter me = PlayerCharacter.Local;
            bool show = me != null && !IntroPlaying && !Hidden;
            root.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) { PointerOverHud = false; if (ring != null) ShowRing(false); return; }

            Typing = chatInput.style.display == DisplayStyle.Flex;
            Keyboard kb = Keyboard.current;
            if (!Typing && kb != null && kb.enterKey.wasPressedThisFrame && !flashShowing && Time.unscaledTime > ignoreEnterUntil) OpenChatInput();

            // Is the mouse over a frame (so a drag there does not turn the camera)?
            Mouse mouse = Mouse.current;
            if (mouse != null && root.panel != null)
            {
                Vector2 sp = mouse.position.ReadValue();
                Vector2 pp = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(sp.x, Screen.height - sp.y));
                VisualElement hit = root.panel.Pick(pp);
                PointerOverHud = hit != null && hit != root;
            }

            ApplyLayout();
            TalkUpdate();
            CheckBuild();
            creep = Mathf.Clamp01(PlayerView.Current.suspicion / 12f);
            UpdateUnit(me);
            UpdateParty(me);
            UpdateTarget(me);
            UpdateMap(me);
            UpdateTracker();
            UpdateCrawl(me);
            UpdateHotbar(me);
            UpdateChat();
            UpdateCentre(me);
            UpdatePlates(me);
            UpdateTargetRing();
            UpdateFloats();
            UpdateStamina();
            UpdateCreep();
        }

        void UpdateUnit(PlayerCharacter me)
        {
            Vitals v = me.Vitals;
            ExpertiseDef ex = data != null ? data.Expertise(me.Expertise.Value) : null;
            string nm = me.CharacterName.Value ?? "";
            portrait.text = nm.Length > 0 ? nm.Substring(0, 1).ToUpperInvariant() : "?";
            unitName.text = nm;
            unitSub.text = $"LEVEL {me.Level.Value}  ·  {EraName(me.Era.Value)}{(ex != null ? "  ·  " + ex.displayName : "")}";
            hpBar.Set(v.ShownFraction, $"{v.ShownHealth} / {v.MaxHealth.Value}");
            float ef = v.MaxEnergy.Value > 0 ? (float)v.Energy.Value / v.MaxEnergy.Value : 0;
            enBar.Set(ef, $"{(ex != null ? ex.energyName : "Energy")}  {v.Energy.Value} / {v.MaxEnergy.Value}");
            // Charge is architect tech, so it glows cyan; Grit keeps the kit's amber.
            enBar.Color(ex != null && ex.id == "electronics" ? KitCyan : (Color)new Color32(0xF0, 0xA8, 0x3A, 255));
            int need = Rules.XpToNext(me.Level.Value);
            xpBar.Set(me.Level.Value >= Rules.MaxLevel ? 1f : (float)me.Xp.Value / need);
            string state = v.Dead.Value ? "dead" : v.Sitting.Value ? "sitting" : v.InCombat.Value ? "in combat" : "";
            if (Monolith.InSafeZone(me.transform.position)) state = (state.Length > 0 ? state + "  ·  " : "") + "safe zone";
            unitState.text = state;
            unitState.style.display = state.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;

            // Buffs and debuffs: tiles above the hotbar (Hud.Buffs.cs).
            UpdateBuffs(me);
        }

        float nextPartyScan;
        readonly Dictionary<string, PlayerCharacter> partyChars = new Dictionary<string, PlayerCharacter>();
        readonly Dictionary<string, Npc> partyNpcs = new Dictionary<string, Npc>();
        static float Near(Npc n, PlayerCharacter me) => Vector3.Distance(n.transform.position, me.transform.position);

        void UpdateParty(PlayerCharacter me)
        {
            List<string> party = PlayerView.Current.party ?? new List<string>();
            if (Time.unscaledTime > nextPartyScan)
            {
                nextPartyScan = Time.unscaledTime + 1f;
                partyChars.Clear();
                foreach (PlayerCharacter pc in FindObjectsByType<PlayerCharacter>())
                    if (pc != me && pc.CharacterName.Value != null) partyChars[pc.CharacterName.Value] = pc;
                partyNpcs.Clear();
                foreach (Npc n in FindObjectsByType<Npc>())
                    if (n.IsCompanion && !string.IsNullOrEmpty(n.NameOverride.Value) && (!partyNpcs.TryGetValue(n.NameOverride.Value, out Npc old) || Near(n, me) < Near(old, me)))
                        partyNpcs[n.NameOverride.Value] = n;
            }
            while (partyRows.Count < party.Count)
            {
                var box = E(partyBox, "member glass");
                var name = L(box, "member-name");
                partyRows.Add((box, name, new HBar(box, "fill-party", false, true)));
            }
            for (int i = 0; i < partyRows.Count; i++)
            {
                var row = partyRows[i];
                if (i >= party.Count) { row.box.style.display = DisplayStyle.None; continue; }
                row.box.style.display = DisplayStyle.Flex;
                partyChars.TryGetValue(party[i], out PlayerCharacter pc);
                if (pc != null && pc.Vitals != null)
                {
                    row.name.text = $"{party[i]}  <size=14>L{pc.Level.Value}</size>";
                    row.hp.Set(pc.Vitals.ShownFraction, pc.Vitals.ShownDead ? "dead" : $"{pc.Vitals.ShownHealth} / {pc.Vitals.MaxHealth.Value}");
                    row.box.EnableInClassList("far", (pc.transform.position - me.transform.position).sqrMagnitude > 80f * 80f);
                }
                else if (partyNpcs.TryGetValue(party[i], out Npc cn) && cn != null && cn.Vitals != null)
                {
                    // A companion (Juno, Bram): an NPC walking with you.
                    row.name.text = $"{party[i]}  <size=14>L{cn.Level.Value}</size>";
                    row.hp.Set(cn.Vitals.ShownFraction, cn.Vitals.ShownDead ? "down" : $"{cn.Vitals.ShownHealth} / {cn.Vitals.MaxHealth.Value}");
                    row.box.EnableInClassList("far", Near(cn, me) > 80f);
                }
                else
                {
                    row.name.text = party[i];
                    row.hp.Set(0f, "far away");
                    row.box.EnableInClassList("far", true);
                }
            }
        }

        Combatant lastTarget;

        void UpdateTarget(PlayerCharacter me)
        {
            NetworkObject t = TargetObject;
            Combatant c = t != null ? t.GetComponent<Combatant>() : null;
            // The server drops a dying target as the last swing starts: its frame stays until that swing lands.
            if (c == null && lastTarget != null && lastTarget.isActiveAndEnabled && lastTarget.Vitals.Dead.Value && !lastTarget.Vitals.ShownDead) { c = lastTarget; t = c.NetworkObject; }
            lastTarget = c;
            if (c == null || c.Vitals == null) { targetFrame.style.display = DisplayStyle.None; return; }
            targetFrame.style.display = DisplayStyle.Flex;
            int lvl = c.Npc != null ? c.Npc.Level.Value : c.Pc != null ? c.Pc.Level.Value : 1;
            Con con = CombatRules.Consider(me.Level.Value, lvl);
            string name = c.Npc != null ? c.Npc.DisplayName : c.Pc != null ? c.Pc.CharacterName.Value : t.name;
            targetName.text = $"{name}  <size=14>LEVEL {lvl}</size>";
            targetName.style.color = c.Npc != null ? CombatRules.ConColor(con) : Sand;
            targetHp.Set(c.Vitals.ShownFraction, c.Vitals.ShownDead ? "dead" : $"{Mathf.CeilToInt(c.Vitals.ShownFraction * 100)}%");
            string fx = c.Fx != null ? string.Join(", ", c.Fx.All().Where(e => e.Id != EffectIds.Readying).Select(e => EffectIds.Name(e.Id))) : "";
            string sub = c.Npc != null ? CombatRules.ConText(con) : "";
            Combatant mine = LocalCombatant;
            if (mine != null && mine.Attacking.Value) sub = "attacking  ·  " + sub;
            if (fx.Length > 0) sub += "   [" + fx + "]";
            targetSub.text = sub;

            // The target's own readying, as a cast bar.
            float left = -1f;
            if (c.Fx != null) foreach (EffectState e in c.Fx.All()) if (e.Id == EffectIds.Readying) left = c.Fx.Remaining(e);
            if (left > 0f)
            {
                if (targetCastOf != t || left > targetCastMax) { targetCastMax = left; targetCastOf = t; }
                targetCast.el.style.display = DisplayStyle.Flex;
                targetCast.Set(1f - left / Mathf.Max(0.1f, targetCastMax), "Readying");
            }
            else { targetCast.el.style.display = DisplayStyle.None; targetCastMax = 0f; }
        }

        float nextPipScan;
        readonly List<(Vector3 pos, string cls)> pipData = new List<(Vector3, string)>();
        const float MapMetresAcross = 240f;   // what the 190 px circle shows

        /// <summary>The compass strip: on with the kit's compass; headings by camera yaw (0 = north = +Z).</summary>
        void UpdateCompass(PlayerCharacter me, float yaw)
        {
            PlayerView v = PlayerView.Current;
            bool on = v.compass;
            // A waypoint picked on the world map wins over the story's needle until you get there.
            if (MapWaypoint != null && (new Vector2(MapWaypoint.Value.x - me.transform.position.x, MapWaypoint.Value.z - me.transform.position.z)).sqrMagnitude < 8f * 8f)
            { MapWaypoint = null; ShowToast($"You've reached {MapWaypointLabel}."); }
            bool hasTarget = MapWaypoint != null || v.hasCompassTarget;
            Vector3 target = MapWaypoint ?? v.compassTarget;
            string targetLabel = MapWaypoint != null ? MapWaypointLabel : v.compassLabel;
            compassStrip.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            compassTargetText.style.display = on && hasTarget ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on) return;
            float ppd = CompassWidth / 180f;   // the strip shows 90 degrees either side
            foreach (var (label, deg) in compassMarks)
            {
                float d = Mathf.DeltaAngle(yaw, deg);
                bool show = Mathf.Abs(d) < 86f;
                label.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                if (show) label.style.left = CompassWidth * 0.5f + d * ppd;
            }
            compassTarget.style.display = hasTarget ? DisplayStyle.Flex : DisplayStyle.None;
            if (!hasTarget) return;
            Vector3 to = target - me.transform.position;
            float bearing = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float off = Mathf.Clamp(Mathf.DeltaAngle(yaw, bearing), -86f, 86f);
            compassTarget.style.left = CompassWidth * 0.5f + off * ppd;
            float metres = new Vector2(to.x, to.z).magnitude;
            string side = off <= -86f ? "< " : "";
            string side2 = off >= 86f ? " >" : "";
            compassTargetText.text = $"{side}{targetLabel}  {metres:0} m{side2}";
        }

        void UpdateMap(PlayerCharacter me)
        {
            Vector3 p = me.transform.position;
            {
                Camera c0 = Camera.main;
                UpdateCompass(me, c0 != null ? c0.transform.eulerAngles.y : me.transform.eulerAngles.y);
            }
            // The minimap needs the welcome kit's compass; without it you only know the zone and the dawn.
            bool mapOn = PlayerView.Current.compass;
            mapCircle.style.display = mapOn ? DisplayStyle.Flex : DisplayStyle.None;
            float px = 190f / MapMetresAcross;
            Texture2D map = Resources.Load<Texture2D>("UI/Map") ?? MapTexture;
            if (map != null)
            {
                if (mapImage.style.backgroundImage.value.texture == null) mapImage.style.backgroundImage = new StyleBackground(map);
                float w = WorldLayout.SizeX * px, h = WorldLayout.SizeZ * px;
                mapImage.style.width = w; mapImage.style.height = h;
                mapImage.style.left = 95f - p.x * px;
                mapImage.style.top = 95f - (WorldLayout.SizeZ - p.z) * px;
            }
            Camera cam = Camera.main;
            float yaw = cam != null ? cam.transform.eulerAngles.y : me.transform.eulerAngles.y;
            meArrow.style.rotate = new Rotate(yaw);

            if (Time.unscaledTime > nextPipScan)
            {
                nextPipScan = Time.unscaledTime + 0.3f;
                pipData.Clear();
                foreach (Monolith m in Monolith.All) pipData.Add((m.transform.position, "mono"));
                foreach (Npc n in FindObjectsByType<Npc>())
                {
                    if (n.Vitals == null || n.Vitals.Dead.Value || n.Def == null || !n.isActiveAndEnabled) continue;
                    if (n.Def.disposition != Disposition.Hostile && n.Def.disposition != Disposition.Wary) continue;
                    // Only what is really there with you: not a floor above or below (the dungeon), not far off.
                    Vector3 np = n.transform.position;
                    if (Mathf.Abs(np.y - p.y) > 15f || new Vector2(np.x - p.x, np.z - p.z).sqrMagnitude > 130f * 130f) continue;
                    pipData.Add((n.transform.position, Hud.TargetObject == n.NetworkObject ? "tgt" : "foe"));
                }
                foreach (string name in PlayerView.Current.party ?? new List<string>())
                    if (partyChars.TryGetValue(name, out PlayerCharacter pc) && pc != null) pipData.Add((pc.transform.position, "ally"));
            }
            int used = 0;
            foreach (var (pos, cls) in pipData)
            {
                Vector2 d = new Vector2(pos.x - p.x, -(pos.z - p.z)) * px;
                if (d.magnitude > 88f) continue;
                if (used >= pips.Count) { var v = E(mapCircle, "pip"); pips.Add(v); meArrow.BringToFront(); }
                VisualElement pip = pips[used++];
                pip.ClearClassList(); pip.AddToClassList("pip"); pip.AddToClassList(cls);
                pip.style.left = 95f + d.x; pip.style.top = 95f + d.y;
                pip.style.display = DisplayStyle.Flex;
            }
            for (int i = used; i < pips.Count; i++) pips[i].style.display = DisplayStyle.None;

            DungeonLayout.Floor floor = DungeonLayout.FloorAt(p);
            string zone = floor != null ? DungeonLayout.RoomAt(p)?.name ?? lastZone ?? floor.name : EstateLayout.InMaze(p) ? "the Hedge Maze" : EstateLayout.Inside(p) ? "the Reborn Estate" : WorldLayout.InVillage(p, lastZone == "the Landing" ? 40f : 32f) ? "the Landing" : WorldLayout.BiomeName(WorldLayout.BiomeAt(p));
            Monolith near = floor != null ? null : Monolith.Nearest(p, Monolith.SafeRadius);
            zoneLabel.text = near != null ? Cap(near.displayName) : floor != null ? Cap(zone) : zone;
            coordLabel.text = floor != null ? $"the Reborn house, {(floor.index == DungeonLayout.Under ? "under it" : "floor " + (floor.index + 1))}" : PlayerView.Current.nextDawn > 0 ? $"{WaterRoad.World.DayNight.HourText}  ·  dawn in {Mathf.CeilToInt(Mathf.Max(0, PlayerView.Current.nextDawn - (Time.time - PlayerView.Current.receivedAt)) / 60f)} min" : "";
            if (zone != lastZone)
            {
                if (lastZone != null || true) { zoneTitle.text = zone.ToUpperInvariant(); zoneSub.text = floor != null ? (floor.index == DungeonLayout.Ground ? "Nobody has worn the carpet" : floor.index == DungeonLayout.Upper ? "Faces you know" : floor.index == DungeonLayout.Top ? "Under the clock" : "Nothing down here sleeps") : zone == "the Plains" ? "Wide grass, raiders, and the last stones" : zone == "the Hedge Maze" ? "Every hedge the same height" : zone == "the Reborn Estate" ? "Nobody saw it built" : zone == "the Landing" ? "Everyone built the house they remember" : "Where everyone wakes"; zoneTitleUntil = Time.unscaledTime + 4.5f; }
                lastZone = zone;
            }
            float za = Mathf.Clamp01(zoneTitleUntil - Time.unscaledTime) * Mathf.Clamp01((4.5f - (zoneTitleUntil - Time.unscaledTime)) * 2f);
            zoneTitle.style.opacity = za; zoneSub.style.opacity = za;
        }

        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        int trackerVersion = -1;
        float trackerAt = -1f;

        /// <summary>The Discovery Log tracker on the HUD is a toggle (J; Bruce 12-14: "always open, should be a
        /// toggle"). Remembered between runs; hidden while the full log (L) is open.</summary>
        public static bool TrackerShown
        {
            get => (trackerPref ??= PlayerPrefs.GetInt("wr.tracker", 1) != 0);
            set { trackerPref = value; PlayerPrefs.SetInt("wr.tracker", value ? 1 : 0); PlayerPrefs.Save(); }
        }
        static bool? trackerPref;

        void UpdateTracker()
        {
            PlayerView v = PlayerView.Current;
            tracker.style.display = TrackerShown && !IsOpen(Window.Log) ? DisplayStyle.Flex : DisplayStyle.None;
            if (v.receivedAt == trackerAt) return;
            trackerAt = v.receivedAt;
            trackerList.Clear();
            var quests = v.log.Where(e => e.kind == "quest" && !e.done).Take(4).ToList();
            foreach (var q in quests)
            {
                L(trackerList, "quest-title", q.title);
                if (!string.IsNullOrEmpty(q.step)) L(trackerList, "quest-step", q.step);
                if (!string.IsNullOrEmpty(q.hint)) L(trackerList, "quest-hint", q.hint);
            }
            if (quests.Count == 0) L(trackerList, "quest-step dim", "Nothing to chase. Explore, or press L.");
            suspicionBar.Set(Mathf.Clamp01(v.suspicion / 12f));
            suspicionBar.el.style.display = v.suspicion > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        void UpdateHotbar(PlayerCharacter me)
        {
            PlayerView v = PlayerView.Current;
            int energy = me.Vitals != null ? me.Vitals.Energy.Value : 0, maxE = me.Vitals != null ? me.Vitals.MaxEnergy.Value : 1;
            for (int i = 0; i < 6; i++)
            {
                var s = slots[i];
                string id = v.hotbar != null && i < v.hotbar.Length ? v.hotbar[i] : "";
                AbilityDef d = string.IsNullOrEmpty(id) ? null : GameData.Get().Ability(id);
                string name = d != null ? d.displayName : null, f = null;
                if (d != null) f = string.IsNullOrEmpty(d.iconText) ? Short(d.displayName) : d.iconText;
                else if (!string.IsNullOrEmpty(id) && HotbarItemFace != null) (name, f) = HotbarItemFace(id);
                bool affordable = d == null || energy >= Mathf.CeilToInt(maxE * d.cost);
                Texture2D pic = Icons.Hotbar(id);
                var iconEl = slotIcons[i];
                if (iconEl.userData as Texture2D != pic)
                {
                    iconEl.userData = pic;
                    iconEl.style.backgroundImage = pic != null ? new StyleBackground(pic) : new StyleBackground(StyleKeyword.None);
                    iconEl.style.display = pic != null ? DisplayStyle.Flex : DisplayStyle.None;
                }
                iconEl.EnableInClassList("poor", !affordable);
                s.face.text = pic != null ? "" : f ?? "";
                s.name.text = pic != null ? "" : name ?? "";
                Color c = d == null ? KitGold : d.expertise == "electronics" || d.expertise == "echo" ? KitCyan : (Color)new Color32(0xF0, 0xA8, 0x3A, 255);
                s.face.style.color = c;
                s.face.EnableInClassList("sys", d != null && d.expertise == "echo");
                s.slot.EnableInClassList("poor", !affordable);
                s.slot.style.borderTopColor = s.slot.style.borderBottomColor = s.slot.style.borderLeftColor = s.slot.style.borderRightColor =
                    (pickingSlot >= 0 || i == sheetDropSlot ? KitGold : new Color(0.96f, 0.92f, 0.85f, 0.18f));
                float left = d != null ? CooldownLeft(d.id) : 0f;
                if (left > 0.05f)
                {
                    float len = cooldownLengths.TryGetValue(d.id, out float l) && cooldownEnds[d.id] - Time.time >= left - 0.01f ? l : 1.2f;
                    s.cd.style.height = Length.Percent(Mathf.Clamp01(left / Mathf.Max(0.1f, len)) * 100f);
                    s.cd.style.display = DisplayStyle.Flex;
                    // Counts down to the moment it is ready (it vanished at 1.2 s, a second early: Bruce 12-14); the global
                    // cooldown alone shows only the sweep.
                    float own = OwnCooldownLeft(d.id);
                    s.cdText.text = own > 0.05f ? Mathf.CeilToInt(own).ToString() : "";
                }
                else { s.cd.style.display = DisplayStyle.None; s.cdText.text = ""; }
            }

            UpdateModernTip();
            UpdateRecall(me);
            if (readyName != null)
            {
                float frac = Mathf.Clamp01((Time.time - readyStart) / Mathf.Max(0.01f, readyEnd - readyStart));
                if (frac >= 1f && Time.time > readyEnd + 0.6f) readyName = null;
                readyBox.style.display = DisplayStyle.Flex;
                readyBar.Set(frac, readyName);
            }
            else readyBox.style.display = DisplayStyle.None;
        }

        static bool InTab(int tab, ChatKind k) => tab switch
        {
            1 => k == ChatKind.Say,
            2 => k == ChatKind.Combat || k == ChatKind.Xp || k == ChatKind.Loot,
            3 => k == ChatKind.Story || k == ChatKind.Slip || k == ChatKind.System,
            _ => true,
        };

        void UpdateChat()
        {
            for (int i = 0; i < tabs.Count; i++) tabs[i].EnableInClassList("on", i == chatTab);
            int version = chat.Count == 0 ? 0 : chat.Count * 7919 + chat[chat.Count - 1].text.GetHashCode();
            if (version == chatShownVersion && chatShown == chatTab) return;
            chatShownVersion = version; chatShown = chatTab;
            chatScroll.Clear();
            foreach (var (kind, text) in chat)
            {
                if (!InTab(chatTab, kind)) continue;
                var l = L(null, "msg", text);
                l.enableRichText = false;
                l.style.color = ChatColor(kind);
                if (kind == ChatKind.Slip) l.AddToClassList("sys");   // the architect speaks in its own voice
                chatScroll.Add(l);
            }
            chatScroll.schedule.Execute(() => chatScroll.scrollOffset = new Vector2(0, float.MaxValue)).ExecuteLater(10);
        }

        void UpdateCentre(PlayerCharacter me)
        {
            IInteractable i = me.Vitals.Dead.Value || IsOpen(Window.Dialog) ? null : Interactables.Nearest(me.transform.position);
            string prompt = i?.Prompt;
            if (string.IsNullOrEmpty(prompt)) promptBox.style.display = DisplayStyle.None;
            else
            {
                promptBox.style.display = DisplayStyle.Flex;
                bool key = prompt.StartsWith("E:") || prompt.StartsWith("E ");
                promptKey.style.display = key ? DisplayStyle.Flex : DisplayStyle.None;
                promptText.text = key ? prompt.Substring(2).Trim() : prompt;
                bool sys = i is Monolith;   // the stones speak in the architect's voice
                promptBox.EnableInClassList("sys", sys);
                promptText.EnableInClassList("sys", sys);
            }

            if (toast != null && Time.unscaledTime < toastUntil)
            {
                toastLabel.text = toast;
                toastLabel.style.opacity = Mathf.Clamp01(toastUntil - Time.unscaledTime);
                toastLabel.style.display = DisplayStyle.Flex;
            }
            else toastLabel.style.display = DisplayStyle.None;
            helpLabel.style.display = Typing ? DisplayStyle.None : DisplayStyle.Flex;
        }

        // ---- Nameplates ----

        void UpdatePlates(PlayerCharacter me)
        {
            Camera cam = Camera.main;
            if (cam == null || root.panel == null) return;
            if (Time.unscaledTime > nextPlateScan)
            {
                nextPlateScan = Time.unscaledTime + 0.5f;
                foreach (TextMesh tm in FindObjectsByType<TextMesh>())
                {
                    if (tm.gameObject.name != "Nameplate" || plates.ContainsKey(tm)) continue;
                    var r = tm.GetComponent<MeshRenderer>();
                    if (r != null) r.enabled = false;
                    var pl = new Plate { box = E(root, "plate") };
                    pl.name = L(pl.box, "plate-name");
                    pl.sub = L(pl.box, "plate-sub");
                    pl.vitals = tm.GetComponentInParent<Vitals>();
                    pl.net = tm.GetComponentInParent<NetworkObject>();
                    pl.bar = new HBar(pl.box, "fill-health", true, false);
                    pl.bar.el.AddToClassList("plate-bar");
                    pl.box.SendToBack();
                    plates[tm] = pl;
                }
                foreach (var dead in plates.Where(kv => kv.Key == null).Select(kv => kv.Key).ToList())
                {
                    plates[dead].box.RemoveFromHierarchy();
                    plates.Remove(dead);
                }
            }
            Vector3 eye = cam.transform.position;
            foreach (var kv in plates)
            {
                TextMesh tm = kv.Key; Plate pl = kv.Value;
                if (tm == null) continue;
                var r = tm.GetComponent<MeshRenderer>();
                if (r != null && r.enabled) r.enabled = false;
                Vector3 w = tm.transform.position;
                float dist = Vector3.Distance(eye, w);
                Vector3 vp = cam.WorldToViewportPoint(w);
                bool alive = tm.gameObject.activeInHierarchy;
                // Walls and terrain hide plates, bars and numbers. Two rays (plate and chest), a few times a second,
                // so a low wall or a thin post doesn't hide someone you can plainly see.
                if (alive && vp.z > 0 && dist <= 45f && Time.unscaledTime >= pl.nextSight)
                {
                    pl.nextSight = Time.unscaledTime + 0.1f + Random.value * 0.05f;
                    Transform owner = pl.vitals != null ? pl.vitals.transform : tm.transform.root;
                    Vector3 chest = (pl.vitals != null ? pl.vitals.transform.position : w + Vector3.down * 1.4f) + Vector3.up * 1.0f;
                    pl.seen = ClearSight(eye, w, owner) || ClearSight(eye, chest, owner);
                }
                // Your own target always keeps its plate and bar, walls or not.
                if (pl.net != null && Hud.TargetObject == pl.net) { pl.seen = true; pl.fade = 1f; }
                pl.fade = Mathf.MoveTowards(pl.fade, pl.seen ? 1f : 0f, Time.unscaledDeltaTime * 8f);
                if (!alive || pl.fade <= 0.001f || vp.z <= 0 || dist > 42f || vp.x < -0.1f || vp.x > 1.1f || vp.y < -0.1f || vp.y > 1.1f)
                {
                    pl.box.style.display = DisplayStyle.None;
                }
                else
                {
                    pl.box.style.display = DisplayStyle.Flex;
                    Vector2 pp = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, w, cam);
                    pl.box.style.left = pp.x; pl.box.style.top = pp.y;
                    string[] lines = tm.text.Replace("> ", "").Replace(" <", "").Split('\n');
                    pl.name.text = lines[0];
                    pl.sub.text = lines.Length > 1 ? System.Text.RegularExpressions.Regex.Replace(lines[1], "<.*?>", "") : "";
                    Color c = tm.color; c.a = 1f;
                    bool tgt = pl.net != null && Hud.TargetObject == pl.net;
                    pl.name.style.color = tgt ? KitGold : c;
                    pl.box.style.opacity = Mathf.Clamp01((42f - dist) / 12f) * pl.fade;
                    bool hurt = pl.vitals != null && pl.vitals.ShownFraction < 0.999f;
                    pl.bar.el.style.display = pl.vitals != null && !pl.vitals.ShownDead && (hurt || tgt) ? DisplayStyle.Flex : DisplayStyle.None;
                    if (pl.vitals != null) pl.bar.Set(pl.vitals.ShownFraction);
                }
                // Hit feel from health changes (the numbers come from the server's hit messages: Hud.Floats).
                if (pl.vitals != null)
                {
                    int hp = pl.vitals.ShownHealth;
                    if (pl.lastHealth >= 0 && hp < pl.lastHealth && dist < 45f && alive && pl.seen)
                        Feel.Hit(pl.vitals.gameObject, (pl.lastHealth - hp) / (float)Mathf.Max(1, pl.vitals.MaxHealth.Value), false);
                    pl.lastHealth = hp;
                }
            }
            // The local player's own hits taken.
            if (me.Vitals != null)
            {
                int hp = me.Vitals.ShownHealth;
                if (myLastHealth >= 0 && hp < myLastHealth)
                    Feel.Hit(me.gameObject, (myLastHealth - hp) / (float)Mathf.Max(1, me.Vitals.MaxHealth.Value), true);
                myLastHealth = hp;
            }
        }
        int myLastHealth = -1;

        // ---- The architect's creep ----

        void UpdateCreep()
        {
            // Frames pick up a cyan edge as Suspicion rises.
            bool edge = creep > 0.25f;
            unitFrame.EnableInClassList("creep", edge);
            targetFrame.EnableInClassList("creep", edge);
            tracker.EnableInClassList("creep", creep > 0.1f);

            // Now and then a label slips into the system voice for a moment.
            if (glitched != null && Time.unscaledTime > glitchUntil)
            {
                glitched.RemoveFromClassList("sys"); glitched.RemoveFromClassList("glitch");
                glitched = null;
            }
            if (creep > 0f && Time.unscaledTime > nextGlitch)
            {
                nextGlitch = Time.unscaledTime + Mathf.Lerp(40f, 9f, creep) * Random.Range(0.6f, 1.4f);
                if (Random.value < 0.35f + creep * 0.6f)
                {
                    var candidates = new VisualElement[] { unitName, zoneLabel, targetName, helpLabel, unitSub };
                    glitched = candidates[Random.Range(0, candidates.Length)];
                    glitched.AddToClassList("sys"); glitched.AddToClassList("glitch");
                    glitchUntil = Time.unscaledTime + Random.Range(0.08f, 0.22f);
                }
            }
        }

        // ---- IMGUI skin for the windows that stay IMGUI ----

        static GUISkin skin;

        /// <summary>The kit's warm glass for the IMGUI windows: dark panels, sand text, gold buttons, Nunito.</summary>
        static Font bodyFont;
        /// <summary>The body face: Unity's built-in regular-weight sans, which reads far better
        /// at small sizes than the variable Nunito file, which Unity draws at its thinnest weight.</summary>
        static Font BodyFont()
        {
            if (bodyFont != null) return bodyFont;
            // Unity's built-in face (a regular-weight sans). An OS font made at runtime drew no text at all in the player.
            // Nunito Sans at weight 500, cut from the variable file as a static font (Unity draws a
            // variable font at its default weight, which for Nunito Sans is 200, far too thin).
            bodyFont = Resources.Load<Font>("Fonts/NunitoSans-Medium");
            if (bodyFont == null) bodyFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return bodyFont;
        }

        static GUISkin Skin()
        {
            if (skin != null) return skin;
            skin = Object.Instantiate(GUI.skin);
            Font body = BodyFont();
            if (body != null) skin.font = body;
            Texture2D Tex(Color c, Color border)
            {
                var t = new Texture2D(12, 12) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 12; y++)
                    for (int x = 0; x < 12; x++)
                    {
                        bool edge = x == 0 || y == 0 || x == 11 || y == 11;
                        bool corner = (x < 2 || x > 9) && (y < 2 || y > 9) && !((x == 1 || x == 10) && (y == 1 || y == 10));
                        t.SetPixel(x, y, corner ? Color.clear : edge ? border : c);
                    }
                t.Apply();
                return t;
            }
            Color sand = Sand, dim = new Color32(0xB9, 0xAB, 0x90, 255);
            skin.box.normal.background = Tex(new Color(0f, 0f, 0f, 0f), new Color(0.96f, 0.92f, 0.85f, 0.22f));   // Win() paints the panel
            skin.box.border = new RectOffset(4, 4, 4, 4);
            skin.box.normal.textColor = sand;
            skin.box.padding = new RectOffset(12, 12, 10, 10);
            skin.label.normal.textColor = sand;
            skin.label.fontSize = 15;
            skin.button.normal.background = Tex(new Color(0.22f, 0.18f, 0.13f, 0.95f), new Color(1f, 0.82f, 0.48f, 0.45f));
            skin.button.hover.background = Tex(new Color(0.32f, 0.25f, 0.16f, 0.95f), new Color(1f, 0.82f, 0.48f, 0.9f));
            skin.button.active.background = Tex(new Color(0.42f, 0.32f, 0.18f, 1f), new Color(1f, 0.82f, 0.48f, 1f));
            skin.button.border = new RectOffset(4, 4, 4, 4);
            foreach (GUIStyleState st in new[] { skin.button.normal, skin.button.hover, skin.button.active }) st.textColor = sand;
            skin.button.hover.textColor = KitGold;
            skin.button.fontSize = 15;
            skin.textField.normal.background = Tex(new Color(0.04f, 0.03f, 0.03f, 0.9f), new Color(1f, 0.82f, 0.48f, 0.5f));
            skin.textField.normal.textColor = sand;
            skin.textField.focused.background = skin.textField.normal.background;
            skin.textField.focused.textColor = sand;
            skin.verticalScrollbar.normal.background = Tex(new Color(0f, 0f, 0f, 0.3f), new Color(0, 0, 0, 0));
            skin.verticalScrollbarThumb.normal.background = Tex(new Color(1f, 0.82f, 0.48f, 0.5f), new Color(1f, 0.82f, 0.48f, 0.6f));
            _ = dim;
            return skin;
        }
    }
}
