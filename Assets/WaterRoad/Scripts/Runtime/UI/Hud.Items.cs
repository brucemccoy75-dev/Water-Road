using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using WaterRoad.Data;
using WaterRoad.World;

namespace WaterRoad
{
    /// <summary>The bag and equipment (I) and crafting (B).</summary>
    public sealed partial class Hud
    {
        static readonly string[] EquipOrder =
        {
            "Head", "Neck", "Chest", "Back", "Arms", "Hands", "Waist", "Legs", "Feet",
            "MainHand", "OffHand", "Ring1", "Ring2", "Charm", "Implant", "Light",
        };
        string selectedSlot;
        Vector2 craftScroll;

        partial void AwakeItems()
        {
            HotbarItemFace = id =>
            {
                if (id.StartsWith("act:")) return (ActionName(id), ActionFace(id));
                ItemDef d = GameData.Get().Item(id.StartsWith("item:") ? id.Substring(5) : id);
                if (d == null) return ("?", "?");
                return ($"{d.displayName} ({PlayerView.Current.Count(d.id)})", Short(d.displayName));
            };
        }

        static string lastTrader = "";

        partial void KeysItems(Keyboard kb)
        {
            // Asking a trader to buy opens the bag on its Gear tab (GameServer.Money.cs).
            string trader = PlayerView.Current.trader ?? "";
            if (trader != lastTrader) { if (trader.Length > 0) { Show(Window.Bag); sheetTab = SheetTab.Gear; } lastTrader = trader; }
            if (kb.iKey.wasPressedThisFrame) { Toggle(Window.Bag); selectedSlot = null; }   // C and K open its other tabs
            if (kb.bKey.wasPressedThisFrame) Toggle(Window.Craft);
            KeysStory(kb);
        }

        partial void KeysStory(Keyboard kb);

        partial void DrawItemsHook(PlayerCharacter me)
        {
            if (IsOpen(Window.Bag)) DrawBag(me);
            if (IsOpen(Window.Craft)) DrawCraft(me);
            DrawStory(me);
        }

        partial void DrawStoryHook(PlayerCharacter me);
        void DrawStory(PlayerCharacter me) => DrawStoryHook(me);

        static string Slot(PlayerView.Slot s) => s.slot;

        static GUIStyle Left(ItemDef d)
        {
            var st = new GUIStyle(UI.skin.button) { alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
            if (d != null && d.rare) st.normal.textColor = d.ultra ? new Color(1f, 0.6f, 0.24f) : new Color(0.37f, 0.89f, 0.88f);
            return st;
        }

        static string SlotName(string slot) => slot switch
        {
            "MainHand" => "Main hand", "OffHand" => "Off hand", "Ring1" => "Ring", "Ring2" => "Ring", _ => slot,
        };

        void DrawCraft(PlayerCharacter me)
        {
            PlayerView v = PlayerView.Current;
            GameData gd = GameData.Get();
            Rect r = Win(Window.Craft, new Rect(20, 180, 420, Mathf.Min(SH - 280, 480)));
            UL.BeginArea(r, UI.skin.box);
            UL.Label("<b>Make</b>   <size=13>what you know how to make (more at levels 3 and 6)</size>");
            craftScroll = UL.BeginScrollView(craftScroll);
            foreach (string id in v.recipes)
            {
                RecipeDef rec = gd.Recipe(id);
                ItemDef outItem = rec != null ? gd.Item(rec.output) : null;
                if (outItem == null) continue;
                bool can = rec.inputs.All(i => v.Count(i.item) >= i.count);
                UL.BeginHorizontal();
                Texture2D pic = Icons.Item(outItem.id);
                if (pic != null) UL.Pic(pic, 34);
                UI.enabled = can;
                if (UL.Button(rec.count > 1 ? $"{outItem.displayName} x{rec.count}" : outItem.displayName, UL.Width(150))) PlayerActions.Local?.CmdCraft(id);
                UI.enabled = true;
                string inputs = string.Join(", ", rec.inputs.Select(i => $"{(v.Count(i.item) >= i.count ? "" : "<color=#B5432F>")}{i.count} {gd.Item(i.item)?.displayName.ToLower()}{(v.Count(i.item) >= i.count ? "" : "</color>")}"));
                UL.Label($"<size=13>{inputs}\n{outItem.StatLine()}</size>");
                UL.EndHorizontal();
            }
            UL.EndScrollView();
            if (UL.Button("Close (B)")) Close(Window.Craft);
            UL.EndArea();
        }

        // ---- Bot commands ----

        partial void BotItemsHook(string cmd, string[] p, ref IEnumerator e)
        {
            PlayerView v = PlayerView.Current;
            switch (cmd)
            {
                case "equip":    // equip <item id>
                case "useitem":  // useitem <item id>
                case "give":     // give <item>: hand it to the current target
                    e = BotItem(cmd == "give" ? "give" : "use", p.Length > 1 ? p[1] : "?");
                    return;
                case "recall":   // click the recall stone's button (Hud.Recall.cs)
                    BotPressRecall();
                    e = Pause(0.6f);
                    return;
                case "craft":
                    if (p.Length > 1) PlayerActions.Local?.CmdCraft(p[1]);
                    e = Pause(0.6f);
                    return;
                case "gather":   // gather <item> [times]: walk to the nearest node of that item and take from it
                    e = BotGather(p.Length > 1 ? p[1] : null, p.Length > 2 && int.TryParse(p[2], out int n) ? n : 1, p.Length > 3 ? p[3] : null);
                    return;
                case "targetplayer":
                {
                    var other = Object.FindObjectsByType<PlayerCharacter>().FirstOrDefault(x => p.Length > 1 && x.CharacterName.Value == p[1]);
                    if (other != null) PlayerActions.Local?.CmdTarget(other.NetworkObject);
                    else Debug.Log($"[WaterRoad] bot: no player {(p.Length > 1 ? p[1] : "?")} in view");
                    e = Pause(0.5f);
                    return;
                }
            }
            BotStoryHook(cmd, p, ref e);
        }

        partial void BotStoryHook(string cmd, string[] p, ref IEnumerator e);

        IEnumerator BotItem(string verb, string item)
        {
            float until = Time.time + 3f;   // a /give just before may not have reached the view yet
            while (Time.time < until && !PlayerView.Current.bag.Any(x => x.item == item)) yield return null;
            var it = PlayerView.Current.bag.FirstOrDefault(x => x.item == item);
            if (it.item != null) PlayerActions.Local?.CmdItem(verb, it.slot, null);
            else Debug.Log($"[WaterRoad] bot: no {item} in the bag");
            yield return new WaitForSeconds(0.6f);
        }

        IEnumerator BotGather(string item, int times, string shot = null)
        {
            var motor = PlayerCharacter.Local.GetComponent<PlayerMotor>();
            for (int k = 0; k < times; k++)
            {
                Vector3 me = PlayerCharacter.Local.transform.position;
                GatherNode node = Interactables.All.OfType<GatherNode>().Where(n => n.item == item && n.Available)
                    .OrderBy(n => (n.transform.position - me).sqrMagnitude).FirstOrDefault();
                if (node == null) { Debug.Log($"[WaterRoad] bot: no {item} node"); yield break; }
                float until = Time.time + 40f;
                while (Time.time < until)
                {
                    Vector3 d = node.transform.position - PlayerCharacter.Local.transform.position; d.y = 0;
                    if (d.magnitude < 2.4f) break;
                    motor.BotGoal = node.transform.position;
                    yield return null;
                }
                motor.BotGoal = null;
                Debug.Log($"[WaterRoad] bot: gather {node.id} at {Vector3.Distance(node.transform.position, PlayerCharacter.Local.transform.position):F1}m");
                PlayerActions.Local?.CmdInteract(node.InteractId);
                if (shot != null)
                {
                    yield return new WaitForSeconds(WaterRoad.Server.GameServer.GatherSeconds * 0.6f);
                    ScreenCapture.CaptureScreenshot(shot);
                    yield return new WaitForSeconds(WaterRoad.Server.GameServer.GatherSeconds * 0.4f + 0.8f);
                }
                else yield return new WaitForSeconds(WaterRoad.Server.GameServer.GatherSeconds + 0.8f);
            }
        }
    }
}
