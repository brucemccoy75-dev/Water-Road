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
            "MainHand", "OffHand", "Ring1", "Ring2", "Charm", "Implant",
        };
        string selectedSlot;
        Vector2 craftScroll;

        partial void AwakeItems()
        {
            HotbarItemFace = id =>
            {
                ItemDef d = GameData.Get().Item(id.StartsWith("item:") ? id.Substring(5) : id);
                if (d == null) return ("?", "?");
                return ($"{d.displayName} ({PlayerView.Current.Count(d.id)})", Short(d.displayName));
            };
        }

        partial void KeysItems(Keyboard kb)
        {
            if (kb.iKey.wasPressedThisFrame) { Toggle(Window.Bag); selectedSlot = null; }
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

        void DrawBag(PlayerCharacter me)
        {
            PlayerView v = PlayerView.Current;
            GameData gd = GameData.Get();
            Rect r = new Rect(Screen.width - 560, 80, 540, Mathf.Min(Screen.height - 180, 520));
            Covers(r);
            Fill(r, new Color(0.07f, 0.08f, 0.09f, 0.9f));
            GUILayout.BeginArea(r, GUI.skin.box);
            GUILayout.BeginHorizontal();

            // Equipment column
            GUILayout.BeginVertical(GUILayout.Width(190));
            GUILayout.Label("<b>Worn</b>");
            foreach (string slot in EquipOrder)
            {
                var worn = v.equipped.FirstOrDefault(x => x.slot == "eq:" + slot);
                ItemDef d = gd.Item(worn.item);
                string label = d != null ? d.displayName : "-";
                if (GUILayout.Button($"<size=10>{SlotName(slot)}</size>  {label}", Left(d)))
                    selectedSlot = d != null ? "eq:" + slot : null;
            }
            GUILayout.EndVertical();

            // Bag grid
            GUILayout.BeginVertical();
            GUILayout.Label($"<b>Bag</b>   ({v.bag.Count}/24)");
            for (int row = 0; row < 8; row++)
            {
                GUILayout.BeginHorizontal();
                for (int col = 0; col < 3; col++)
                {
                    string slot = "bag" + (row * 3 + col);
                    var it = v.bag.FirstOrDefault(x => x.slot == slot);
                    ItemDef d = gd.Item(it.item);
                    string label = d == null ? "" : (it.count > 1 ? $"{d.displayName} x{it.count}" : d.displayName);
                    var style = Left(d);
                    if (selectedSlot == slot) style.normal.textColor = Gold;
                    if (GUILayout.Button($"<size=11>{label}</size>", style, GUILayout.Width(106), GUILayout.Height(26)))
                    {
                        if (d == null) { if (selectedSlot != null && selectedSlot.StartsWith("bag")) { PlayerActions.Local?.CmdItem("move", selectedSlot, slot); selectedSlot = null; } }
                        else selectedSlot = selectedSlot == slot ? null : slot;
                    }
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();

            // Selected item
            ItemDef sel = null;
            int count = 0;
            if (selectedSlot != null)
            {
                var it = selectedSlot.StartsWith("bag") ? v.bag.FirstOrDefault(x => x.slot == selectedSlot) : v.equipped.FirstOrDefault(x => x.slot == selectedSlot);
                sel = gd.Item(it.item);
                count = it.count;
            }
            if (sel != null)
            {
                GUILayout.Label($"<b>{sel.displayName}</b>{(sel.rare ? "  <color=#5FE3E0>rare</color>" : "")}{(sel.Equippable ? $"  <size=11>({SlotName(sel.slot.ToString())})</size>" : "")}");
                string stats = sel.StatLine();
                if (stats.Length > 0) GUILayout.Label($"<size=11>{stats}</size>");
                GUILayout.Label($"<size=11><i>{sel.description}</i></size>");
                GUILayout.BeginHorizontal();
                if (selectedSlot.StartsWith("eq:"))
                {
                    if (GUILayout.Button("Take off")) { PlayerActions.Local?.CmdItem("unequip", selectedSlot, null); selectedSlot = null; }
                }
                else
                {
                    string use = sel.Equippable ? "Equip" : sel.kind == ItemKind.Material ? null : sel.kind == ItemKind.Curious ? "Examine" : "Use";
                    if (use != null && GUILayout.Button(use)) { PlayerActions.Local?.CmdItem("use", selectedSlot, null); if (sel.Equippable) selectedSlot = null; }
                    if (sel.kind == ItemKind.Ration || sel.kind == ItemKind.Battery || sel.kind == ItemKind.Placeable)
                        if (GUILayout.Button("To hotbar"))
                        {
                            int free = System.Array.IndexOf(v.hotbar, "");
                            PlayerActions.Local?.CmdSetHotbar(free >= 0 ? free : 5, "item:" + sel.id);
                        }
                    if (GUILayout.Button("Give to target")) PlayerActions.Local?.CmdItem("give", selectedSlot, null);
                    if (GUILayout.Button("Throw away")) { PlayerActions.Local?.CmdItem("destroy", selectedSlot, null); selectedSlot = null; }
                }
                GUILayout.EndHorizontal();
            }
            else GUILayout.Label("<size=11>Click an item. Click an empty slot to move the selected one there. Trade by targeting a player and giving.</size>");
            if (GUILayout.Button("Close (I)")) Close(Window.Bag);
            GUILayout.EndArea();
        }

        static GUIStyle Left(ItemDef d)
        {
            var st = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
            if (d != null && d.rare) st.normal.textColor = new Color(0.37f, 0.89f, 0.88f);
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
            Rect r = new Rect(20, 180, 420, Mathf.Min(Screen.height - 280, 480));
            Covers(r);
            Fill(r, new Color(0.07f, 0.08f, 0.09f, 0.9f));
            GUILayout.BeginArea(r, GUI.skin.box);
            GUILayout.Label("<b>Make</b>   <size=11>recipes from your expertise ranks</size>");
            craftScroll = GUILayout.BeginScrollView(craftScroll);
            foreach (string id in v.recipes)
            {
                RecipeDef rec = gd.Recipe(id);
                ItemDef outItem = rec != null ? gd.Item(rec.output) : null;
                if (outItem == null) continue;
                bool can = rec.inputs.All(i => v.Count(i.item) >= i.count);
                GUILayout.BeginHorizontal();
                GUI.enabled = can;
                if (GUILayout.Button(rec.count > 1 ? $"{outItem.displayName} x{rec.count}" : outItem.displayName, GUILayout.Width(150))) PlayerActions.Local?.CmdCraft(id);
                GUI.enabled = true;
                string inputs = string.Join(", ", rec.inputs.Select(i => $"{(v.Count(i.item) >= i.count ? "" : "<color=#B5432F>")}{i.count} {gd.Item(i.item)?.displayName.ToLower()}{(v.Count(i.item) >= i.count ? "" : "</color>")}"));
                GUILayout.Label($"<size=11>{inputs}\n{outItem.StatLine()}</size>");
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            if (GUILayout.Button("Close (B)")) Close(Window.Craft);
            GUILayout.EndArea();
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
