using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FishNet.Object;
using UnityEngine;
using UnityEngine.InputSystem;
using WaterRoad.Combat;
using WaterRoad.Data;
using WaterRoad.Net;

namespace WaterRoad
{
    /// <summary>
    /// The fighting half of the HUD: target frame, Tab and click targeting, Q auto-attack,
    /// and the windows (the character sheet: I gear, C stats, K skills; others add theirs to the same list).
    /// </summary>
    public sealed partial class Hud
    {
        const string HelpLine = "Tab target  Q attack  1-6 hotbar  E use  Shift run  Ctrl dive  X sit  I gear  C stats  K skills  O options  L log  J tracker  Enter chat  F11 full screen";

        public enum Window { Character, Bag, Expertise, Log, Craft, Dialog, Options, Map }
        static readonly List<Window> open = new List<Window>();
        static Hud instance;

        // The character sheet (12-14) is one window (Window.Bag) with tabs: Gear, Stats, Skills.
        // Character (C), Expertise (K) and Options (O) are its Stats, Skills and Options tabs; I opens it on Gear.
        static SheetTab? SheetTabOf(Window w) => w == Window.Character ? SheetTab.Stats : w == Window.Expertise ? SheetTab.Skills : w == Window.Options ? SheetTab.Options : (SheetTab?)null;

        public static bool IsOpen(Window w) => SheetTabOf(w) is SheetTab t ? open.Contains(Window.Bag) && sheetTab == t : open.Contains(w);
        public static void Toggle(Window w)
        {
            if (SheetTabOf(w) is SheetTab t)
            {
                if (open.Contains(Window.Bag) && sheetTab == t) open.Remove(Window.Bag);
                else { sheetTab = t; Show(Window.Bag); }
                return;
            }
            if (w == Window.Bag && !open.Contains(w)) sheetTab = SheetTab.Gear;
            if (!open.Remove(w)) open.Add(w);
        }
        public static void Show(Window w)
        {
            if (SheetTabOf(w) is SheetTab t) { sheetTab = t; w = Window.Bag; }
            open.Remove(w); open.Add(w);
        }
        public static void Close(Window w) => open.Remove(SheetTabOf(w) != null ? Window.Bag : w);

        /// <summary>A cutscene starts: nothing is open when it ends.</summary>
        public static void CloseWindows() => open.Clear();

        /// <summary>Esc closes the top window first, then drops the target; returns true if it did something.</summary>
        public static bool CloseTopWindow()
        {
            if (open.Count > 0) { open.RemoveAt(open.Count - 1); return true; }
            if (TargetObject != null && PlayerActions.Local != null) { PlayerActions.Local.CmdTarget(null); return true; }
            return false;
        }

        bool TypingInWindow => false;

        static Combatant LocalCombatant => PlayerCharacter.Local != null ? PlayerCharacter.Local.GetComponent<Combatant>() : null;
        public static NetworkObject TargetObject => LocalCombatant != null ? LocalCombatant.Target.Value : null;

        void AwakeWindows()
        {
            instance = this;
            BotScript.Extra = BotCommand;
            AwakeMore();
        }

        void DestroyWindows()
        {
            if (instance == this) instance = null;
        }

        partial void AwakeMore();
        partial void ChatHook(ChatMessage m);
        partial void KeysMore(Keyboard kb);
        partial void DrawMore(PlayerCharacter me);

        void OnChatLine(ChatMessage m) => ChatHook(m);

        // ---- Keys ----

        void UpdateKeys(Keyboard kb)
        {
            PlayerActions act = PlayerActions.Local;
            if (act == null) return;
            if (kb.tabKey.wasPressedThisFrame) CycleTarget();
            if (kb.qKey.wasPressedThisFrame)
            {
                Combatant me = LocalCombatant;
                if (me != null) act.CmdAutoAttack(!me.Attacking.Value);
            }
            if (kb.cKey.wasPressedThisFrame) Toggle(Window.Character);
            if (kb.oKey.wasPressedThisFrame) Toggle(Window.Options);
            KeysMore(kb);

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && !PointerOverWindow && Camera.main != null)
            {
                Ray ray = Camera.main.ScreenPointToRay(mouse.position.ReadValue());
                foreach (RaycastHit hit in Physics.RaycastAll(ray, 120f, ~0, QueryTriggerInteraction.Collide).OrderBy(h => h.distance))
                {
                    if (hit.transform == PlayerCharacter.Local.transform) continue;
                    var c = hit.collider.GetComponentInParent<Combatant>();
                    if (c != null) { act.CmdTarget(c.NetworkObject); break; }
                    if (!hit.collider.isTrigger) break;
                }
            }
        }

        void UpdateWindows()
        {
            PlayerCharacter me = PlayerCharacter.Local;
            if (me == null) return;
            var motor = me.GetComponent<PlayerMotor>();
            Combatant c = LocalCombatant;
            if (motor != null && c != null)
            {
                NetworkObject t = c.Target.Value;
                // Fighting it, or casting at it (Bruce 12-23).
                motor.FaceTarget = t != null && (c.Attacking.Value || castingAtTarget || Time.time < faceUntil) ? t.transform : null;
            }
        }

        /// <summary>Tab: the nearest living enemies in sight, in front of the camera first, cycling outward.</summary>
        public static Combatant CycleTarget(string onlyId = null, bool nearestOnly = false)
        {
            PlayerCharacter me = PlayerCharacter.Local;
            if (me == null || PlayerActions.Local == null) return null;
            Vector3 p = me.transform.position;
            Combatant mine = LocalCombatant;
            Vector3 fwd = Camera.main != null ? Camera.main.transform.forward : me.transform.forward;
            fwd.y = 0; fwd.Normalize();
            List<Combatant> list = Object.FindObjectsByType<Npc>()
                .Where(n => n.Vitals != null && !n.Vitals.Dead.Value && (onlyId == null || n.DefId.Value == onlyId || n.NameOverride.Value == onlyId.Replace('_', ' ')))
                .Select(n => n.Combatant)
                .Where(c => (c.transform.position - p).sqrMagnitude < 45f * 45f)
                // Tab only finds what you can see: nothing behind walls or hills (bot scripts still target by name).
                .Where(c => onlyId != null || mine == null || Combatant.Sees(mine, c))
                .OrderBy(c =>
                {
                    Vector3 to = c.transform.position - p; to.y = 0;
                    float d = to.magnitude;
                    bool front = nearestOnly || Vector3.Dot(to.normalized, fwd) > 0.2f;
                    return (front ? 0f : 1000f) + d;
                }).ToList();
            if (list.Count == 0) return null;
            NetworkObject cur = TargetObject;
            int i = nearestOnly ? 0 : (list.FindIndex(c => c.NetworkObject == cur) + 1) % list.Count;
            PlayerActions.Local.CmdTarget(list[i].NetworkObject);
            return list[i];
        }

        // ---- Drawing ----

        void DrawGame(PlayerCharacter me)
        {
            if (!Modern) DrawTarget(me);
            DrawMore(me);
        }

        void DrawTarget(PlayerCharacter me)
        {
            NetworkObject t = TargetObject;
            if (t == null) return;
            var c = t.GetComponent<Combatant>();
            if (c == null || c.Vitals == null) return;
            Rect box = new Rect(Screen.width / 2f - 170, 12, 340, 74);
            Covers(box);
            GUI.Box(box, GUIContent.none);
            int lvl = c.Npc != null ? c.Npc.Level.Value : c.Pc != null ? c.Pc.Level.Value : 1;
            Con con = CombatRules.Consider(me.Level.Value, lvl);
            var title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 14 };
            title.normal.textColor = c.Npc != null ? CombatRules.ConColor(con) : FogWhite;
            string name = c.Npc != null ? c.Npc.DisplayName : c.Pc != null ? c.Pc.CharacterName.Value : t.name;
            GUI.Label(new Rect(box.x, box.y + 4, box.width, 20), $"{name}  (level {lvl})", title);
            string state = c.Vitals.Dead.Value ? "dead" : $"{Mathf.CeilToInt(c.Vitals.HealthFraction * 100)}%";
            Bar(new Rect(box.x + 10, box.y + 28, box.width - 20, 16), c.Vitals.HealthFraction, DangerRed, state);
            var small = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 13 };
            small.normal.textColor = new Color(0.85f, 0.87f, 0.82f);
            Combatant mine = LocalCombatant;
            string fx = c.Fx != null ? string.Join(", ", c.Fx.All().Where(e => e.Id != EffectIds.Readying).Select(e => EffectIds.Name(e.Id))) : "";
            string sub = c.Npc != null ? CombatRules.ConText(con) : "";
            if (mine != null && mine.Attacking.Value) sub = "attacking  -  " + sub;
            if (fx.Length > 0) sub += "   [" + fx + "]";
            GUI.Label(new Rect(box.x, box.y + 48, box.width, 20), sub, small);
        }

        // ---- Bot commands (unattended tests) ----

        IEnumerator BotCommand(string cmd, string[] p)
        {
            switch (cmd)
            {
                case "target": return BotTarget(p.Length > 1 ? p[1] : null);
                case "attack": PlayerActions.Local?.CmdAutoAttack(true); return Pause(0.3f);
                case "untarget": PlayerActions.Local?.CmdTarget(null); return Pause(0.4f);
                case "tab":   // press Tab like a player and log what it picked
                {
                    Combatant c = CycleTarget();
                    Debug.Log($"[WaterRoad] bot: tab {(c == null ? "nothing" : c.Npc != null ? c.Npc.DefId.Value : c.name)}");
                    return Pause(0.4f);
                }
                case "chat":   // chat [n]: log the last n chat lines (5)
                {
                    int n = p.Length > 1 && int.TryParse(p[1], out int k) ? k : 5;
                    for (int i = Mathf.Max(0, chat.Count - n); i < chat.Count; i++) Debug.Log($"[WaterRoad] bot: chat {chat[i].kind} {chat[i].text}");
                    return Pause(0.2f);
                }
                case "sheet":   // sheet <Gear|Stats|Skills|Options> [Skills|Abilities|Special|Actions], or sheet Gear [gear|materials]: open the character sheet there
                    Show(Window.Bag);
                    if (p.Length > 1 && System.Enum.TryParse(p[1], true, out SheetTab st)) sheetTab = st;
                    if (p.Length > 2 && System.Enum.TryParse(p[2], true, out SkillTab kt)) skillTab = kt;
                    if (p.Length > 2 && sheetTab == SheetTab.Gear) bagMaterials = p[2].ToLowerInvariant() == "materials";
                    Debug.Log($"[WaterRoad] bot: sheet {sheetTab} {(sheetTab == SheetTab.Gear ? (bagMaterials ? "materials" : "gear") : skillTab.ToString())}");
                    return Pause(0.4f);
                case "plates": BotPlates(); return Pause(0.2f);
                case "floats": BotFloats(); return Pause(0.2f);       // log floating numbers by kind so far
                case "floatsample": BotFloatSample(); return Pause(0.1f);
                case "fight": return BotFight(p.Length > 1 ? p[1] : null, p.Length > 2 && float.TryParse(p[2], out float s) ? s : 60f);
                case "spend":
                    int stat = System.Array.IndexOf(Stats.Names, p.Length > 1 ? p[1].ToUpperInvariant() : "");
                    if (stat >= 0) PlayerActions.Local?.CmdSpendStat(stat);
                    return Pause(0.3f);
            }
            IEnumerator e = null;
            BotMoreHook(cmd, p, ref e);
            return e;
        }

        static IEnumerator Pause(float s) { yield return new WaitForSeconds(s); }

        partial void BotMoreHook(string cmd, string[] p, ref IEnumerator e);

        IEnumerator BotTarget(string id)
        {
            Combatant c = CycleTarget(id, true);
            Debug.Log("[WaterRoad] bot: target " + (c != null ? $"{c.DisplayName} at {Vector3.Distance(c.transform.position, PlayerCharacter.Local.transform.position):F1}m" : "none"));
            yield return new WaitForSeconds(0.4f);
        }

        /// <summary>fight [enemyId] [seconds]: target the nearest, close in, auto-attack until one of us dies.</summary>
        IEnumerator BotFight(string id, float seconds)
        {
            PlayerCharacter me = PlayerCharacter.Local;
            Combatant c = CycleTarget(id, true);
            if (c == null) { Debug.Log("[WaterRoad] bot: fight - nothing to fight"); yield break; }
            yield return new WaitForSeconds(0.3f);
            PlayerActions.Local.CmdAutoAttack(true);
            var motor = me.GetComponent<PlayerMotor>();
            float until = Time.time + seconds;
            float start = Time.time;
            while (Time.time < until && c != null && !c.Vitals.Dead.Value && !me.Vitals.Dead.Value)
            {
                float d = Vector3.Distance(c.transform.position, me.transform.position);
                motor.BotGoal = d > 2.2f && readyName == null ? BotStepToward(me.transform.position, c.transform.position) : (Vector3?)null;
                if (!LocalCombatant.Attacking.Value && Random.value < 0.05f) PlayerActions.Local.CmdAutoAttack(true);
                BotFightTick(c);
                yield return null;
            }
            motor.BotGoal = null;
            string result = me.Vitals.Dead.Value ? "died" : c == null || c.Vitals.Dead.Value ? "won" : "timed out";
            Debug.Log($"[WaterRoad] bot: fight {result} in {Time.time - start:F1}s, hp {me.Vitals.Health.Value}/{me.Vitals.MaxHealth.Value}");
            yield return new WaitForSeconds(1f);
        }

        // Made on first use: a NavMeshPath cannot be built in a MonoBehaviour field initializer (it threw in
        // Hud's constructor whenever the component was added or loaded).
        UnityEngine.AI.NavMeshPath botPath;
        float botPathAt = -1f;
        Vector3 botPathTo;

        /// <summary>Bots: the next corner on the NavMesh toward a goal, so a fight under the hill goes round
        /// the walls instead of walking into them (the scene's baked NavMesh ships in the client too).
        /// Falls back to the straight line when there is no path.</summary>
        Vector3 BotStepToward(Vector3 from, Vector3 to)
        {
            botPath ??= new UnityEngine.AI.NavMeshPath();
            if (Time.time - botPathAt > 0.4f || (to - botPathTo).sqrMagnitude > 4f)
            {
                botPathAt = Time.time; botPathTo = to;
                if (!UnityEngine.AI.NavMesh.SamplePosition(from, out var a, 3f, UnityEngine.AI.NavMesh.AllAreas)
                    || !UnityEngine.AI.NavMesh.SamplePosition(to, out var b, 3f, UnityEngine.AI.NavMesh.AllAreas)
                    || !UnityEngine.AI.NavMesh.CalculatePath(a.position, b.position, UnityEngine.AI.NavMesh.AllAreas, botPath))
                    botPath.ClearCorners();
            }
            Vector3[] corners = botPath.corners;
            for (int i = 1; i < corners.Length; i++)
            {
                Vector3 f = corners[i] - from; f.y = 0;
                if (f.magnitude > 1.6f) return i == corners.Length - 1 ? to : corners[i];
            }
            return to;
        }

        partial void BotFightTick(Combatant target);
        partial void BotPlates();
        partial void BotFloats();
        partial void BotFloatSample();
    }
}
