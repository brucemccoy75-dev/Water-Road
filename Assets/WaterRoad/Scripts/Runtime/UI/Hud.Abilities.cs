using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using WaterRoad.Combat;
using WaterRoad.Data;
using WaterRoad.Net;

namespace WaterRoad
{
    /// <summary>Hotbar (1-6), readying bar, the expertise window (K) and the talk window.</summary>
    public sealed partial class Hud
    {
        readonly Dictionary<string, float> cooldownEnds = new Dictionary<string, float>();
        readonly Dictionary<string, float> cooldownLengths = new Dictionary<string, float>();
        string readyName;
        float readyStart, readyEnd;

        // Talk window
        string dialogTalker, dialogSpeaker, dialogText;
        readonly List<(string id, string label)> dialogOptions = new List<(string, string)>();
        /// <summary>Replies already picked before (the server marks them "@~id"): shown grayed, still pickable.</summary>
        readonly HashSet<string> dialogAsked = new HashSet<string>();
        Vector2 dialogScroll;
        Vector3 dialogOpenedAt;

        int pickingSlot = -1;   // expertise window: assigning an ability to this slot

        partial void AwakeMore()
        {
            PlayerActions.Cooldown += OnCooldown;
            PlayerActions.Readying += OnReadying;
            PlayerActions.Dialog += OnDialog;
            AwakeItems();
        }

        partial void AwakeItems();

        void OnCooldown(string id, float seconds)
        {
            cooldownEnds[id] = Time.time + seconds;
            cooldownLengths[id] = seconds;
        }

        void OnReadying(string name, float seconds)
        {
            readyName = seconds > 0 ? name : null;
            readyStart = Time.time;
            readyEnd = Time.time + seconds;
        }

        void OnDialog(string speaker, string text)
        {
            string[] who = speaker.Split('|');
            dialogTalker = who[0];
            dialogSpeaker = who.Length > 1 ? who[1] : who[0];
            dialogOptions.Clear();
            dialogAsked.Clear();
            var body = new List<string>();
            foreach (string line in text.Split('\n'))
            {
                if (line.StartsWith("@"))
                {
                    int sp = line.IndexOf(' ');
                    if (sp < 2) continue;
                    string id = line.Substring(1, sp - 1);
                    if (id.StartsWith("~")) { id = id.Substring(1); dialogAsked.Add(id); }
                    dialogOptions.Add((id, line.Substring(sp + 1)));
                }
                else body.Add(line);
            }
            dialogText = string.Join("\n", body).TrimEnd();
            dialogScroll = Vector2.zero;
            dialogShownAt = Time.unscaledTime;
            dialogOpenedAt = PlayerCharacter.Local != null ? PlayerCharacter.Local.transform.position : Vector3.zero;
            Show(Window.Dialog);
            Debug.Log($"[WaterRoad] dialog {dialogSpeaker}: {dialogText.Replace('\n', ' ')} | options: {string.Join(", ", dialogOptions.Select(o => o.id))}");
        }

        public void ChooseDialog(string option)
        {
            if (dialogTalker == null) return;
            Close(Window.Dialog);
            PlayerActions.Local?.CmdDialog(dialogTalker, option);
        }

        public float CooldownLeft(string id)
        {
            float left = cooldownEnds.TryGetValue(id, out float e) ? e - Time.time : 0f;
            float gcd = cooldownEnds.TryGetValue("", out float g) ? g - Time.time : 0f;
            return Mathf.Max(left, gcd, 0f);
        }

        partial void KeysMore(Keyboard kb)
        {
            Key[] digits = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6 };
            bool talking = IsOpen(Window.Dialog) && dialogOptions.Count > 0;
            for (int i = 0; i < 6; i++)
                if (kb[digits[i]].wasPressedThisFrame)
                {
                    // While talking the number keys pick a reply; otherwise they fire the hotbar.
                    if (talking) { if (i < dialogOptions.Count) ChooseDialog(dialogOptions[i].id); break; }
                    PlayerActions.Local?.CmdUseSlot(i);
                }
            if (kb.kKey.wasPressedThisFrame) { Toggle(Window.Expertise); pickingSlot = -1; }
            if (IsOpen(Window.Dialog) && dialogOptions.Count > 0)
            {
                // Number keys pick options while talking (1-6 still fire the hotbar otherwise).
                Key[] pad = { Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5, Key.Numpad6 };
                for (int i = 0; i < Mathf.Min(6, dialogOptions.Count); i++)
                    if (kb[pad[i]].wasPressedThisFrame) ChooseDialog(dialogOptions[i].id);
            }
            KeysItems(kb);
        }

        partial void KeysItems(Keyboard kb);

        partial void DrawMore(PlayerCharacter me)
        {
            // Walking away ends a conversation.
            if (IsOpen(Window.Dialog) && (me.transform.position - dialogOpenedAt).sqrMagnitude > 49f) Close(Window.Dialog);
            if (!Modern) { DrawHotbar(me); DrawReadying(); }
            if (IsOpen(Window.Expertise)) DrawExpertise(me);
            DrawItems(me);
            if (IsOpen(Window.Dialog)) DrawDialog();
        }

        partial void DrawItemsHook(PlayerCharacter me);
        void DrawItems(PlayerCharacter me) => DrawItemsHook(me);

        static string Short(string name)
        {
            string[] w = name.Split(' ');
            return w.Length > 1 ? $"{w[0][0]}{w[1][0]}" : name.Substring(0, Mathf.Min(2, name.Length));
        }

        /// <summary>A hotbar entry's name and two-letter face; items register theirs in milestone 6.</summary>
        public static System.Func<string, (string name, string face)> HotbarItemFace;

        void DrawHotbar(PlayerCharacter me)
        {
            PlayerView v = PlayerView.Current;
            const float size = 54, gap = 6;
            float w = 6 * size + 5 * gap;
            float x0 = Screen.width / 2f - w / 2f, y = Screen.height - size - 34;
            Covers(new Rect(x0, y, w, size));
            var face = new GUIStyle(UI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 18, fontStyle = FontStyle.Bold };
            var small = new GUIStyle(UI.skin.label) { alignment = TextAnchor.LowerCenter, fontSize = 13, wordWrap = false, clipping = TextClipping.Clip };
            var key = new GUIStyle(UI.skin.label) { fontSize = 13 };
            int energy = me.Vitals != null ? me.Vitals.Energy.Value : 0, maxE = me.Vitals != null ? me.Vitals.MaxEnergy.Value : 1;
            for (int i = 0; i < 6; i++)
            {
                Rect r = new Rect(x0 + i * (size + gap), y, size, size);
                Fill(r, new Color(0.08f, 0.09f, 0.1f, 0.75f));
                string id = v.hotbar != null && i < v.hotbar.Length ? v.hotbar[i] : "";
                AbilityDef d = string.IsNullOrEmpty(id) ? null : GameData.Get().Ability(id);
                string name = d != null ? d.displayName : null, f = null;
                if (d != null) f = string.IsNullOrEmpty(d.iconText) ? Short(d.displayName) : d.iconText;
                else if (!string.IsNullOrEmpty(id) && HotbarItemFace != null) (name, f) = HotbarItemFace(id);
                bool affordable = d == null || energy >= Mathf.CeilToInt(maxE * d.cost);
                float cdLeft = d != null ? CooldownLeft(d.id) : 0f;
                Texture2D pic = Icons.Hotbar(id);
                if (pic != null) { Pic(new Rect(r.x + 1, r.y + 1, r.width - 2, r.height - 2), pic, affordable ? 1f : 0.35f); f = ""; }
                if (f != null)
                {
                    Color c = d == null ? Gold : d.expertise == "electronics" ? new Color(0.37f, 0.75f, 1f) : d.expertise == "echo" ? new Color(0.37f, 0.89f, 0.88f) : new Color(0.89f, 0.66f, 0.3f);
                    if (!affordable) c = Color.Lerp(c, Color.gray, 0.7f);
                    face.normal.textColor = c;
                    if (cdLeft <= 1.2f) UI.Label(r, f, face);
                    small.normal.textColor = new Color(0.85f, 0.87f, 0.82f);
                    if (pic == null) UI.Label(new Rect(r.x, r.y, r.width, r.height - 1), name, small);
                    float left = d != null ? CooldownLeft(d.id) : 0f;
                    if (left > 0.05f)
                    {
                        float len = cooldownLengths.TryGetValue(d.id, out float l) && cooldownEnds[d.id] - Time.time >= left - 0.01f ? l : 1.2f;
                        float frac = Mathf.Clamp01(left / Mathf.Max(0.1f, len));
                        Fill(new Rect(r.x, r.y + r.height * (1 - frac), r.width, r.height * frac), new Color(0, 0, 0, 0.55f));
                        if (left > 1.2f) { face.normal.textColor = FogWhite; UI.Label(r, Mathf.CeilToInt(left).ToString(), face); }
                    }
                }
                UI.Label(new Rect(r.x + 3, r.y + 1, 20, 14), (i + 1).ToString(), key);
                if (GUI.Button(S(r), GUIContent.none, GUIStyle.none))
                {
                    if (pickingSlot >= 0) pickingSlot = i;
                    else PlayerActions.Local?.CmdUseSlot(i);
                }
            }
        }

        void DrawReadying()
        {
            if (readyName == null) return;
            float frac = Mathf.Clamp01((Time.time - readyStart) / Mathf.Max(0.01f, readyEnd - readyStart));
            if (frac >= 1f && Time.time > readyEnd + 0.6f) { readyName = null; return; }
            Rect r = new Rect(Screen.width / 2f - 130, Screen.height - 128, 260, 16);
            Bar(r, frac, new Color(0.37f, 0.89f, 0.88f), "Readying " + readyName);
        }

        void DrawExpertise(PlayerCharacter me)
        {
            PlayerView v = PlayerView.Current;
            GameData gd = GameData.Get();
            Rect r = Win(Window.Expertise, new Rect(20, 180, 380, Mathf.Min(SH - 260, 470)));
            UL.BeginArea(r, UI.skin.box);
            ExpertiseDef cls = gd.Expertise(me.Expertise.Value);
            UL.Label(cls != null ? $"<b>Skills</b>   {cls.displayName}, level {me.Level.Value}" : "<b>Skills</b>   no class yet: put your hand on a stone");
            UL.Space(4);
            UL.Label(pickingSlot >= 0 ? $"Pick an ability for slot {pickingSlot + 1}:" : "Click an ability to put it on the hotbar.");
            foreach (string id in v.abilities)
            {
                AbilityDef d = gd.Ability(id);
                if (d == null) continue;
                UL.BeginHorizontal();
                if (UL.Button(d.displayName, UL.Width(130)))
                {
                    int slot = pickingSlot >= 0 ? pickingSlot : System.Array.IndexOf(v.hotbar, "");
                    if (slot < 0) slot = 5;
                    PlayerActions.Local?.CmdSetHotbar(slot, d.id);
                    pickingSlot = -1;
                }
                UL.Label($"<size=13>{Mathf.RoundToInt(d.cost * 100)}%, {(d.readying > 0 ? d.readying + " s" : "instant")}, {d.cooldown} s cd. {d.description}</size>");
                UL.EndHorizontal();
            }
            UL.BeginHorizontal();
            for (int i = 0; i < 6; i++)
                if (UL.Button(pickingSlot == i ? $"[{i + 1}]" : $"Slot {i + 1}")) pickingSlot = pickingSlot == i ? -1 : i;
            UL.EndHorizontal();
            if (pickingSlot >= 0 && UL.Button($"Clear slot {pickingSlot + 1}")) { PlayerActions.Local?.CmdSetHotbar(pickingSlot, ""); pickingSlot = -1; }
            if (cls != null)
            {
                var coming = System.Linq.Enumerable.Where(gd.abilities, d => d.expertise == cls.id && Classes.SkillLevel(d) > me.Level.Value);
                foreach (AbilityDef d in System.Linq.Enumerable.OrderBy(coming, d => Classes.SkillLevel(d)))
                    UL.Label($"<size=13><color=#a8987f>Level {Classes.SkillLevel(d)}</color>  <b>{d.displayName}</b>: {d.description}</size>");
            }
            UL.Label("<size=13>Skills come to you as you level. Nobody trains them.</size>");
            if (UL.Button("Close (K)")) Close(Window.Expertise);
            UL.EndArea();
        }

        // ---- Bot commands ----

        partial void BotMoreHook(string cmd, string[] p, ref IEnumerator e)
        {
            switch (cmd)
            {
                case "use":      // use <ability id>
                    if (p.Length > 1) PlayerActions.Local?.CmdUseAbility(p[1]);
                    e = Pause(0.4f);
                    return;
                case "slot":     // slot <n>
                    if (p.Length > 1 && int.TryParse(p[1], out int n)) PlayerActions.Local?.CmdUseSlot(n - 1);
                    e = Pause(0.4f);
                    return;
                case "talk":     // talk <talker id>: walk up and press E
                    e = BotTalk(p.Length > 1 ? p[1] : null);
                    return;
                case "choose":   // choose <option id>
                    if (p.Length > 1) ChooseDialog(p[1]);
                    e = Pause(0.8f);
                    return;
                case "view":
                    PlayerView v = PlayerView.Current;
                    Debug.Log($"[WaterRoad] bot: view points {v.expertisePoints} ranks {string.Join(",", v.ranks.Select(x => x.expertise + ":" + x.rank + (x.learning ? "(learning)" : "")))} hotbar [{string.Join(",", v.hotbar ?? new string[0])}] abilities {string.Join(",", v.abilities)} bag {v.bag.Count} log {v.log.Count}");
                    e = Pause(0.2f);
                    return;
                case "fightwith":   // fightwith <enemy id> <seconds> <ability,ability...>: auto-attack plus abilities off cooldown
                    botAbilities = p.Length > 3 ? p[3].Split(',') : new string[0];
                    e = BotFight(p.Length > 1 ? p[1] : null, p.Length > 2 && float.TryParse(p[2], out float s) ? s : 60f);
                    return;
                case "hover":
                    BotHover = p.Length > 1 ? p[1] : null;
                    e = Pause(0.3f);
                    return;
                case "hotbar":   // hotbar <slot 1-6> <ability id | item:id>
                    if (p.Length > 2 && int.TryParse(p[1], out int hs)) PlayerActions.Local?.CmdSetHotbar(hs - 1, p[2]);
                    e = Pause(0.3f);
                    return;
                case "window":
                    if (p.Length > 1 && System.Enum.TryParse(p[1], true, out Window w)) Show(w);
                    e = Pause(0.4f);
                    return;
            }
            BotItemsHook(cmd, p, ref e);
        }

        partial void BotItemsHook(string cmd, string[] p, ref IEnumerator e);

        string[] botAbilities = new string[0];
        float botNextAbility;

        partial void BotFightTick(Combatant target)
        {
            if (botAbilities.Length == 0 || readyName != null) return;
            bool windup = target.Fx != null && (target.Fx.Has(EffectIds.WindupBeam) || target.Fx.Has(EffectIds.WindupRecall));
            foreach (string raw in botAbilities)
            {
                // "!id": keep it for interrupting a wind-up.
                bool saved = raw.StartsWith("!");
                string id = saved ? raw.Substring(1) : raw;
                if (saved && !windup) continue;
                if (!saved && windup && botAbilities.Any(b => b.StartsWith("!") && CooldownLeft(b.Substring(1)) <= 0f)) continue;
                if (!(saved && windup) && Time.time < botNextAbility) return;
                if (CooldownLeft(id) > 0f) continue;
                AbilityDef d = GameData.Get().Ability(id);
                if (d == null) continue;
                if (d.target == AbilityTarget.Enemy && Vector3.Distance(target.transform.position, PlayerCharacter.Local.transform.position) > d.range) continue;
                PlayerActions.Local?.CmdUseAbility(id);
                botNextAbility = Time.time + 1.4f;
                if (d.readying > 0) PlayerCharacter.Local.GetComponent<PlayerMotor>().BotGoal = null;
                break;
            }
        }

        IEnumerator BotTalk(string id)
        {
            var t = WaterRoad.World.Talker.Find(id);
            if (t == null) { Debug.Log($"[WaterRoad] bot: talk - no {id}"); yield break; }
            var motor = PlayerCharacter.Local.GetComponent<PlayerMotor>();
            float until = Time.time + 30f;
            while (Time.time < until && Vector3.Distance(PlayerCharacter.Local.transform.position, t.transform.position) > 2.6f)
            {
                motor.BotGoal = t.transform.position;
                yield return null;
            }
            motor.BotGoal = null;
            PlayerActions.Local?.CmdInteract(t.InteractId);
            yield return new WaitForSeconds(1f);
        }
    }
}
