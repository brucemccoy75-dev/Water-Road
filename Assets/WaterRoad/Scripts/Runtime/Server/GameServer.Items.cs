using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FishNet.Object;
using UnityEngine;
using WaterRoad.Combat;
using WaterRoad.Data;
using WaterRoad.Net;
using WaterRoad.World;

namespace WaterRoad.Server
{
    /// <summary>
    /// Milestone 6: the bag and the equipment slots (sixteen with the Light slot, 12-14), gear into combat, loot by round robin,
    /// dawn rations, gather nodes, crafting, and handing items over.
    /// </summary>
    public sealed partial class GameServer
    {
        public const double DawnSeconds = 7200;   // a dawn every 2 real hours

        public static readonly string[] EquipSlots =
        {
            "Head", "Chest", "Arms", "Hands", "Legs", "Feet", "Back", "MainHand", "OffHand",
            "Neck", "Ring1", "Ring2", "Waist", "Charm", "Implant", "Light",
        };

        static string Eq(string slot) => "eq:" + slot;

        Dictionary<string, ItemCount> ItemsOf(Session s) => s.Character.Items;

        ItemDef ItemAt(Session s, string slot) =>
            ItemsOf(s).TryGetValue(slot, out ItemCount c) && c.count > 0 ? data.Item(c.item) : null;

        /// <summary>The filled bag slots, gear side first, in slot order (spill-over last on each side).</summary>
        static List<string> BagKeys(Dictionary<string, ItemCount> items) => items
            .Where(kv => kv.Value.count > 0 && Bags.TryParse(kv.Key, out _, out _))
            .Select(kv => { Bags.TryParse(kv.Key, out bool m, out int i); return (kv.Key, m, i); })
            .OrderBy(x => x.m).ThenBy(x => x.i).Select(x => x.Key).ToList();

        static bool SlotFree(Dictionary<string, ItemCount> items, string slot) => !items.TryGetValue(slot, out ItemCount c) || c.count <= 0;

        public int CountItem(Session s, string item)
        {
            int n = 0;
            foreach (var kv in ItemsOf(s))
                if (kv.Value.item == item && kv.Value.count > 0 && Bags.TryParse(kv.Key, out _, out _)) n += kv.Value.count;
            return n;
        }

        /// <summary>Free slots on the side of the bag this item goes in.</summary>
        int FreeBagSlots(Session s, ItemDef d)
        {
            bool m = Bags.IsMaterial(d);
            int n = 0;
            for (int i = 0; i < Bags.Size(m); i++) if (SlotFree(ItemsOf(s), Bags.Slot(m, i))) n++;
            return n;
        }

        /// <summary>
        /// Put items in their side of the bag: onto stacks first, then empty slots. Returns how many did not fit.
        /// Quest things, curious objects and rares always fit (they spill over the side's size), and so does
        /// anything with keep: what you were promised or already owned.
        /// </summary>
        public int AddItem(Session s, string item, int count, bool tell = true, string how = "receive", bool keep = false)
        {
            ItemDef def = data.Item(item);
            if (def == null || count <= 0) return count;
            int left = StoreItem(ItemsOf(s), def, count, keep || Bags.Kept(def));
            int got = count - left;
            if (tell && got > 0) { Tell(s, $"You {how} {Count(def, got)}.", ChatKind.Loot); LootPop(s, PopWords(def, got)); }
            if (left > 0 && tell)
            {
                Tell(s, $"Your {Bags.Name(Bags.IsMaterial(def))} is full. {Cap(Count(def, left))} {(left == 1 && !def.Stackable ? "is" : "are")} left behind.", ChatKind.Loot);
                Log($"bag full: {s.Name} leaves {left} {def.id}");
                if (Time.time >= s.NextFullToast)   // on screen too, but not for every kill
                {
                    s.NextFullToast = Time.time + 20f;
                    Toast(s, $"Your {Bags.Name(Bags.IsMaterial(def))} is full: loot is being left behind");
                }
            }
            if (got > 0) { OnGotItem(s, item, got); SendState(s); }
            return left;
        }

        static int StoreItem(Dictionary<string, ItemCount> bag, ItemDef def, int left, bool spill)
        {
            bool m = Bags.IsMaterial(def);
            if (def.Stackable)
                foreach (string slot in BagKeys(bag))
                {
                    if (left <= 0) break;
                    ItemCount c = bag[slot];
                    Bags.TryParse(slot, out bool side, out _);
                    if (side != m || c.item != def.id || c.count >= def.stack) continue;
                    int put = Mathf.Min(left, def.stack - c.count);
                    bag[slot] = new ItemCount(def.id, c.count + put);
                    left -= put;
                }
            for (int i = 0; left > 0 && (spill || i < Bags.Size(m)); i++)
            {
                string slot = Bags.Slot(m, i);
                if (!SlotFree(bag, slot)) continue;
                int put = Mathf.Min(left, Mathf.Max(1, def.stack));
                bag[slot] = new ItemCount(def.id, put);
                left -= put;
            }
            return left;
        }

        /// <summary>Things that spilled over a full side move into its slots as they free up.</summary>
        static void PullIn(Dictionary<string, ItemCount> bag)
        {
            foreach (string slot in BagKeys(bag))
            {
                Bags.TryParse(slot, out bool m, out int at);
                if (at < Bags.Size(m)) continue;
                for (int i = 0; i < Bags.Size(m); i++)
                    if (SlotFree(bag, Bags.Slot(m, i))) { bag[Bags.Slot(m, i)] = bag[slot]; bag.Remove(slot); break; }
            }
        }

        /// <summary>Saves (and bug reports) from before the bag had two sides: move everything to its own side. Nothing is lost.</summary>
        void SortBags(CharacterRecord c)
        {
            foreach (string slot in BagKeys(c.Items))
            {
                ItemCount it = c.Items[slot];
                ItemDef d = data.Item(it.item);
                if (d == null || !Bags.TryParse(slot, out bool m, out _) || m == Bags.IsMaterial(d)) continue;
                c.Items.Remove(slot);
                StoreItem(c.Items, d, it.count, true);
            }
        }

        public sealed partial class Session
        {
            /// <summary>When "your bag is full" may show on screen again.</summary>
            public float NextFullToast;
        }

        /// <summary>The floating words for an item: "Rabbit pelt", or "Rabbit pelt x3" for a stack.</summary>
        static string PopWords(ItemDef d, int n) => n == 1 ? d.displayName : $"{d.displayName} x{n}";

        static string Count(ItemDef d, int n) => n == 1 ? (d.Stackable ? "1 " + d.displayName.ToLower() : AOrAn(d.displayName)) : $"{n} {d.displayName.ToLower()}";
        static string AOrAn(string name)
        {
            // Named things keep their name: "The Splinter", "Greg's Tally", not "a the splinter".
            if (name.StartsWith("The ") || name.Contains("'s ")) return name;
            return ("aeiouAEIOU".IndexOf(name[0]) >= 0 ? "an " : "a ") + name.ToLower();
        }

        /// <summary>Take items out of the bag (smallest stacks first). False, and nothing taken, if there are not enough.</summary>
        public bool RemoveItem(Session s, string item, int count)
        {
            if (CountItem(s, item) < count) return false;
            var bag = ItemsOf(s);
            foreach (string slot in BagKeys(bag).Where(k => bag[k].item == item).OrderBy(k => bag[k].count).ToList())
            {
                if (count <= 0) break;
                ItemCount c = bag[slot];
                int take = Mathf.Min(count, c.count);
                count -= take;
                if (c.count - take <= 0) bag.Remove(slot); else bag[slot] = new ItemCount(item, c.count - take);
            }
            return true;
        }

        // ---- Equipment ----

        string EquipTarget(Session s, ItemDef d)
        {
            if (d.slot == EquipSlot.Ring)
                return ItemAt(s, Eq("Ring1")) == null ? Eq("Ring1") : ItemAt(s, Eq("Ring2")) == null ? Eq("Ring2") : Eq("Ring1");
            return Eq(d.slot.ToString());
        }

        /// <summary>Whether this item may go in that socket ("eq:Ring2"...). With Dual Wield a one-handed weapon
        /// also goes in the off hand.</summary>
        bool Fits(Session s, ItemDef d, string eqSlot) =>
            d.slot == EquipSlot.Ring ? eqSlot == Eq("Ring1") || eqSlot == Eq("Ring2")
            : eqSlot == Eq(d.slot.ToString()) || (eqSlot == Eq("OffHand") && CanOffhand(s, d));

        /// <summary>Dual Wield (Warrior, level 6): may this weapon go in the off hand now? Not beside a two-handed one.</summary>
        bool CanOffhand(Session s, ItemDef d)
        {
            if (d == null || !d.OneHanded || !KnowsDualWield(s)) return false;
            ItemDef main = ItemAt(s, Eq("MainHand"));
            return main == null || !main.TwoHanded;
        }

        bool KnowsDualWield(Session s) => data.Ability("dual_wield") is AbilityDef dw && Knows(s, dw);

        void Equip(Session s, string bagSlot, string want = null)
        {
            ItemDef d = ItemAt(s, bagSlot);
            if (d == null || !d.Equippable || bagSlot == null || !bagSlot.StartsWith("bag")) return;
            if (!string.IsNullOrEmpty(want) && !Fits(s, d, want)) { Tell(s, $"The {d.displayName.ToLower()} does not go there."); return; }
            if (d.slot == EquipSlot.Implant && !s.Character.Flags.ContainsKey("implant_unlocked"))
            { Tell(s, "There is nowhere on you that this could go. Not yet."); return; }
            string target = string.IsNullOrEmpty(want) ? EquipTarget(s, d) : want;
            // Dual Wield: a second one-handed weapon goes to the empty off hand by itself.
            if (string.IsNullOrEmpty(want) && target == Eq("MainHand") && ItemAt(s, Eq("MainHand")) is ItemDef inMain && inMain.OneHanded
                && ItemAt(s, Eq("OffHand")) == null && CanOffhand(s, d))
                target = Eq("OffHand");
            var items = ItemsOf(s);
            ItemCount worn = items.TryGetValue(target, out ItemCount w) ? w : default;
            items[target] = new ItemCount(d.id, 1);
            if (worn.count > 0) items[bagSlot] = worn; else items.Remove(bagSlot);
            // A two-handed weapon in the main hand leaves no hand for an off-hand weapon: it goes back in the bag.
            if (target == Eq("MainHand") && d.TwoHanded && ItemAt(s, Eq("OffHand")) is ItemDef offW && offW.IsWeapon)
            {
                if (FreeBagSlots(s, offW) > 0) { items.Remove(Eq("OffHand")); AddItem(s, offW.id, 1, false); Tell(s, $"You need both hands for the {d.displayName.ToLower()}: the {offW.displayName.ToLower()} goes in your bag.", ChatKind.Loot); }
            }
            ApplyGear(s);
            Tell(s, $"You equip {AOrAn(d.displayName)}{(target == Eq("OffHand") && d.IsWeapon ? " in your off hand" : "")}.", ChatKind.Loot);
            Log($"{s.Name} equips {d.id} in {target}");
            SendState(s);
        }

        void Unequip(Session s, string eqSlot, string toBag = null)
        {
            ItemDef d = ItemAt(s, eqSlot);
            if (d == null || eqSlot == null || !eqSlot.StartsWith("eq:")) return;
            var items = ItemsOf(s);
            // Dragged onto a bag slot: empty takes it; one holding gear for the same socket swaps.
            if (!string.IsNullOrEmpty(toBag) && Bags.TryParse(toBag, out bool toMaterials, out int bi) && !toMaterials && bi < Bags.GearSlots)
            {
                ItemDef there = ItemAt(s, toBag);
                if (there != null && there.Equippable && Fits(s, there, eqSlot)) { Equip(s, toBag, eqSlot); return; }
                if (there == null)
                {
                    items.Remove(eqSlot);
                    items[toBag] = new ItemCount(d.id, 1);
                    ApplyGear(s);
                    Tell(s, $"You take off the {d.displayName.ToLower()}.", ChatKind.Loot);
                    SendState(s);
                    return;
                }
            }
            if (FreeBagSlots(s, d) == 0) { Tell(s, "Your gear bag is full."); return; }
            items.Remove(eqSlot);
            AddItem(s, d.id, 1, false);
            ApplyGear(s);
            Tell(s, $"You take off the {d.displayName.ToLower()}.", ChatKind.Loot);
            SendState(s);
        }

        /// <summary>Worn gear sets the combat numbers (weapon, armour, block, resists) and the gear stats.</summary>
        partial void ApplyGearItems(Session s, Combatant c)
        {
            CombatGear g = CombatGear.BareHands;
            Stats st = default;
            var look = new string[HumanBodies.AppearanceSlots.Length];
            ItemDef offWeapon = null;
            foreach (string slot in EquipSlots)
            {
                ItemDef d = ItemAt(s, Eq(slot));
                if (d == null) continue;
                if (slot == "MainHand" && d.damageMax > 0)
                {
                    g.WeaponName = d.displayName; g.Min = d.damageMin; g.Max = d.damageMax; g.Delay = d.delay;
                    g.Range = d.range; g.Ranged = d.ranged; g.Type = d.damageType; g.Parry = !d.ranged;
                }
                if (slot == "OffHand" && d.IsWeapon)
                {
                    // Dual Wield: its stats count at half; it swings on its own (below). Without the skill it is just carried.
                    offWeapon = d;
                    st = st + HalfStats(d.stats);
                    int oli = System.Array.IndexOf(HumanBodies.AppearanceSlots, EquipSlot.OffHand);
                    if (oli >= 0 && look[oli] == null) look[oli] = d.id;
                    continue;
                }
                g.Armour += d.armour;
                g.Block += d.block;
                g.ResistShock += d.resistShock; g.ResistFire += d.resistFire; g.ResistPoison += d.resistPoison; g.ResistNanite += d.resistNanite;
                st = st + d.stats;
                // What shows on the body (HumanBodies.AppearanceSlots order; rings, neck and charm don't).
                int li = System.Enum.TryParse(slot, out EquipSlot es) ? System.Array.IndexOf(HumanBodies.AppearanceSlots, es) : -1;
                if (li >= 0 && look[li] == null) look[li] = d.id;
            }
            // Era traits: Stone Age Thick Hide is in Combatant; Modern gets nothing physical here.
            s.Pc.GearStats.Value = st;
            if (offWeapon != null && KnowsDualWield(s) && !g.Ranged && (ItemAt(s, Eq("MainHand")) is not ItemDef mh || !mh.TwoHanded))
            {
                g.OffName = offWeapon.displayName; g.OffMin = offWeapon.damageMin; g.OffMax = offWeapon.damageMax;
                g.OffDelay = offWeapon.delay * CombatRules.OffhandDelayFactor; g.OffType = offWeapon.damageType;
                g.OffScale = CombatRules.OffhandScale(s.Pc.Effective().DEX);   // re-read after Recompute below
                g.Parry = true;
            }
            c.Gear = g;
            s.Pc.Appearance.Value = string.Join("|", look.Select(x => x ?? ""));
            s.Pc.Recompute(false);
            if (c.Gear.DualWielding) c.Gear.OffScale = CombatRules.OffhandScale(s.Pc.Effective().DEX);
        }

        static Stats HalfStats(Stats x) => new Stats
        {
            STR = Mathf.FloorToInt(x.STR * CombatRules.OffhandStatShare), CON = Mathf.FloorToInt(x.CON * CombatRules.OffhandStatShare),
            DEX = Mathf.FloorToInt(x.DEX * CombatRules.OffhandStatShare), INT = Mathf.FloorToInt(x.INT * CombatRules.OffhandStatShare),
            WIS = Mathf.FloorToInt(x.WIS * CombatRules.OffhandStatShare), LUCK = Mathf.FloorToInt(x.LUCK * CombatRules.OffhandStatShare),
        };

        // ---- Item actions ----

        public void ItemAction(PlayerActions a, string verb, string slot, string arg)
        {
            Session s = SessionOf(a);
            if (s == null || s.Character == null) return;
            if (s.Vitals.Dead.Value) return;
            switch (verb)
            {
                case "use": UseItem(s, slot); break;
                case "equip": Equip(s, slot, arg); break;
                case "unequip": Unequip(s, slot, arg); break;
                case "destroy":
                {
                    ItemDef d = ItemAt(s, slot);
                    if (d == null || !slot.StartsWith("bag")) return;
                    int n = ItemsOf(s)[slot].count;
                    ItemsOf(s).Remove(slot);
                    Tell(s, $"You throw away {Count(d, n)}.", ChatKind.Loot);
                    SendState(s);
                    break;
                }
                case "move":   // bag slot to bag slot (swap)
                {
                    // Within one side only, and not into spill-over slots.
                    if (!Bags.TryParse(slot, out bool fromM, out _) || !Bags.TryParse(arg, out bool toM, out int to) || fromM != toM || slot == arg) return;
                    var items = ItemsOf(s);
                    if (to >= Bags.Size(toM) && SlotFree(items, arg)) return;
                    items.TryGetValue(slot, out ItemCount x);
                    items.TryGetValue(arg, out ItemCount y);
                    if (y.count > 0) items[slot] = y; else items.Remove(slot);
                    if (x.count > 0) items[arg] = x; else items.Remove(arg);
                    SendState(s);
                    break;
                }
                case "give": GiveItem(s, slot); break;
                case "sell": SellItem(s, slot); break;   // to the trader you asked (GameServer.Money.cs)
                case "ruth": RuthCaughtUp(s); break;   // Ruth ran after you (GameServer.Tutorial.cs)
                case "recall": UseRecallStone(s); break;   // the button after hotbar slot 6 (GameServer.Recall.cs)
                case "note": NoteAction(s, slot); break;   // the welcome note, from the Discovery Log
            }
        }

        /// <summary>Trade by hand: the whole stack goes to your target, if it is a player within 6 m.</summary>
        void GiveItem(Session s, string slot)
        {
            ItemDef d = ItemAt(s, slot);
            if (d == null || !slot.StartsWith("bag")) return;
            Combatant t = CombatantOf(s).TargetCombatant;
            Session other = t != null && t.IsPlayer ? SessionOf(t) : null;
            if (other == null) { Tell(s, "Target the player you want to hand it to."); return; }
            if (Vector3.Distance(other.Player.transform.position, s.Player.transform.position) > 6f) { Tell(s, $"{other.Name} is too far away to hand it to."); return; }
            int n = ItemsOf(s)[slot].count;
            ItemsOf(s).Remove(slot);
            int left = AddItem(other, d.id, n, false);
            if (left > 0) AddItem(s, d.id, left, false, keep: true);
            int given = n - left;
            if (given == 0) { Tell(s, $"{other.Name}'s {Bags.Name(Bags.IsMaterial(d))} is full."); return; }
            Tell(s, $"You hand {Count(d, given)} to {other.Name}.", ChatKind.Loot);
            Tell(other, $"{s.Name} hands you {Count(d, given)}.", ChatKind.Loot);
            Log($"{s.Name} gives {given} {d.id} to {other.Name}");
            SendState(s);
        }

        void UseItem(Session s, string slot)
        {
            ItemDef d = ItemAt(s, slot);
            if (d == null) return;
            if (d.Equippable && slot.StartsWith("bag")) { Equip(s, slot); return; }
            if (EatSnack(s, d, slot)) return;
            if (s.Effects.Stunned) { Tell(s, "You can't while stunned.", ChatKind.Combat); return; }
            bool used = false;
            switch (d.kind)
            {
                case ItemKind.Ration:
                    s.Effects.Add(d.useEffect, d.useMagnitude, d.useSeconds);
                    if (d.useEffect == EffectIds.NightSight) Tell(s, $"You drink the {d.displayName.ToLower()}. It is very bitter. Behind your eyes something warms, and the dark thins out at the edges.", ChatKind.Loot);
                    else if (FoodLine(d.useEffect) is string line) Tell(s, line, ChatKind.Loot);
                    else Tell(s, $"You eat the {d.displayName.ToLower()}. It tastes of nothing at all, and you feel {(d.useEffect == EffectIds.RationXp ? "sharper" : d.useEffect == EffectIds.RationSpeed ? "lighter on your feet" : "warm right through")}.", ChatKind.Loot);
                    used = true;
                    break;
                case ItemKind.Battery:
                    if (s.Vitals.Energy.Value >= s.Vitals.MaxEnergy.Value) { Tell(s, $"Your {EnergyName(s)} is already full."); return; }
                    s.Vitals.RestoreEnergy(Mathf.CeilToInt(s.Vitals.MaxEnergy.Value * d.useMagnitude));
                    Tell(s, $"You drain the {d.displayName.ToLower()}.", ChatKind.Loot);
                    used = true;
                    break;
                case ItemKind.Placeable:
                {
                    Vector3 fwd = s.Player.transform.forward; fwd.y = 0; fwd.Normalize();
                    Vector3 at = Ground(s.Player.transform.position + fwd * 2.5f);
                    if (Monolith.InSafeZone(at) && d.useEffect == "lean_to") { Tell(s, "The monolith already shelters this place."); return; }
                    NetworkObject nob = SpawnExtra(d.useEffect == "lean_to" ? "LeanTo" : "BracedWall", at, Quaternion.LookRotation(fwd));
                    if (nob == null) return;
                    nob.GetComponent<Placed>().lifetime = d.useSeconds;
                    Log($"{s.Name} places {d.id} at ({at.x:F0},{at.z:F0})");
                    Tell(s, d.useEffect == "lean_to" ? "You put up the lean-to. Sit under it to rest." : "You raise the braced wall.", ChatKind.Loot);
                    used = true;
                    break;
                }
                case ItemKind.Curious:
                case ItemKind.Quest:
                    ExamineItem(s, d);
                    return;
                default:
                    Tell(s, $"You turn the {d.displayName.ToLower()} over in your hands. {d.description}");
                    return;
            }
            if (!used) return;
            ItemCount c = ItemsOf(s)[slot];
            if (c.count <= 1) ItemsOf(s).Remove(slot); else ItemsOf(s)[slot] = new ItemCount(c.item, c.count - 1);
            SendState(s);
        }

        /// <summary>Greg's stores: what eating or drinking them feels like. Null for anything else.</summary>
        static string FoodLine(string effect) => effect switch
        {
            EffectIds.FoodAttack => "You eat the tinned meat cold, out of the tin. Salt and fat. Your arms feel like they want something to do.",
            EffectIds.FoodDefence => "You work through a hard biscuit. It takes a while. You feel solid, like a wall someone took care over.",
            EffectIds.FoodSpeed => "You drink the coffee. Real coffee, black and strong. Nobody on the river has seen a coffee bean. Your feet are ahead of you.",
            EffectIds.FoodRecovery => "You drink the small beer. Thin, sour and very welcome. Your aches let go a little.",
            _ => null,
        };

        bool IsHotbarItem(Session s, string id) => id.StartsWith("item:") && data.Item(id.Substring(5)) is ItemDef d &&
            (d.kind == ItemKind.Ration || d.kind == ItemKind.Battery || d.kind == ItemKind.Placeable);

        void UseHotbarItem(Session s, string id)
        {
            if (!id.StartsWith("item:")) return;
            string item = id.Substring(5);
            foreach (string slot in BagKeys(ItemsOf(s)))
                if (ItemsOf(s)[slot].item == item) { UseItem(s, slot); return; }
            Tell(s, $"You have no {data.Item(item)?.displayName.ToLower()} left.");
        }

        // ---- Loot ----

        readonly Dictionary<List<Session>, int> roundRobin = new Dictionary<List<Session>, int>();

        void RollLoot(Session owner, List<Session> members, Npc npc)
        {
            EnemyDef def = npc.Def;
            var drops = new List<(string item, int n)>();
            foreach (LootEntry e in def.loot ?? Array.Empty<LootEntry>())
            {
                if (npc.Level.Value < e.minLevel) continue;
                if (npc.DecidedAtSpawn(e)) continue;   // its weapon and shield were rolled at spawn (Npc.RollCarried)
                float chance = e.chance * (1f + 0.01f * Mathf.Max(0, members.Max(m => m.Pc.Effective().LUCK) - 10));
                if (UnityEngine.Random.value < chance) drops.Add((e.itemId, UnityEngine.Random.Range(e.min, e.max + 1)));
            }
            foreach (string it in npc.CarriedIds) drops.Add((it, 1));   // what you saw it fight with, it drops
            RollBasicGear(members, npc, drops);                          // and a piece of plain gear near its level (GameServer.Money.cs)
            ExtraLoot(npc, drops);
            if (drops.Count == 0) return;
            // Round robin: each drop goes to the next member of the group in turn.
            List<Session> group = GroupOf(owner);
            if (!roundRobin.TryGetValue(group, out int next)) next = group.IndexOf(owner);
            foreach (var (item, n) in drops)
            {
                Session who = null;
                for (int k = 0; k < members.Count + 1 && who == null; k++)
                {
                    Session cand = group[(next + k) % group.Count];
                    if (members.Contains(cand)) { who = cand; next = (next + k + 1) % group.Count; }
                }
                who ??= owner;
                ItemDef d = data.Item(item);
                if (d == null) continue;
                AddItem(who, item, n, true, "loot");
                foreach (Session m in members) if (m != who) Tell(m, $"{who.Name} loots {Count(d, n)}.", ChatKind.Loot);
                if (d.ultra) TellAll($"{who.Name} has found {AOrAn(d.displayName)}, an ultra rare!", ChatKind.Loot);
                else if (d.rare) TellAll($"{who.Name} has found {AOrAn(d.displayName)}!", ChatKind.Loot);
                Log($"loot {d.id} x{n} -> {who.Name}");
            }
            if (group.Count > 1) roundRobin[group] = next;
        }

        void ExtraLoot(Npc npc, List<(string, int)> drops)
        {
            if (npc.NameOverride.Value == "the Den Mother")
            {
                drops.Add(("wolf_pelt", 2));
                if (UnityEngine.Random.value < 0.4f) drops.Add(("wolf_tooth_club", 1));
                else drops.Add(("bone_talisman", 1));
            }
            ExtraLootMore(npc, drops);
        }

        partial void ExtraLootMore(Npc npc, List<(string, int)> drops);

        // ---- Dawn rations ----

        // The dawn is the day/night clock's (DayNight): real time, plus a shift only dev /time sets.
        public long DawnIndex => (long)Math.Floor(WorldClock() / DawnSeconds) + DawnOffset;
        long DawnOffset => long.TryParse(db.WorldValue("dawn_offset"), out long o) ? o : 0;
        float SecondsToDawn => (float)(DawnSeconds - ((WorldClock() % DawnSeconds) + DawnSeconds) % DawnSeconds);

        bool clockLoaded;
        bool wasNight;

        /// <summary>The world's day/night clock in seconds (real time plus the saved dev shift).</summary>
        double WorldClock()
        {
            if (!clockLoaded)
            {
                clockLoaded = true;
                DayNight.SetShift(double.TryParse(db.WorldValue("clock_shift"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double sh) ? sh : 0);
                wasNight = DayNight.IsNight;
            }
            return DayNight.Clock;
        }
        /// <summary>
        /// Coming into the world is waking to a new day (Bruce 12-20): set the sky to 7:00 and have the client play
        /// a fast sunrise up to it (DayNight.BeginSunrise). Only when nobody else is in the world, so another
        /// player's sky never jumps. The ration dawn count is kept where it was (dawn_offset makes up the
        /// difference), so logging in never hands out an extra ration or map recall, nor takes one away.
        /// </summary>
        void MorningOnSpawn(Session s)
        {
            if (Playing.Any(o => o != s)) return;
            const float wakeHour = 7f;
            long dawnBefore = DawnIndex;
            WorldClock();
            float want = (wakeHour - 6f) / 24f;
            double shift = DayNight.Shift + (want - DayNight.Phase) * DayNight.DaySeconds;
            DayNight.SetShift(shift);
            db.SetWorldValue("clock_shift", shift.ToString(System.Globalization.CultureInfo.InvariantCulture));
            long raw = (long)Math.Floor(WorldClock() / DawnSeconds);
            db.SetWorldValue("dawn_offset", (dawnBefore - raw).ToString());
            lastDawnSeen = DawnIndex;   // a jump is not a dawn
            wasNight = DayNight.IsNight;
            SendState(s);   // the client's sky clock (PlayerView.worldClock) must carry the new 7:00
            s.Actions.TargetSunrise(s.Conn);
            Log($"{s.Name} wakes to a new morning: the clock is set to {DayNight.HourText}");
        }

        static readonly string[] RationKinds = { "ration_xp", "ration_speed", "ration_recovery" };
        long lastDawnSeen = -1;
        float nextDawnCheck;

        void DawnTick()
        {
            if (Time.time < nextDawnCheck) return;
            nextDawnCheck = Time.time + 5f;
            long dawn = DawnIndex;
            bool newDawn = lastDawnSeen >= 0 && dawn != lastDawnSeen;
            lastDawnSeen = dawn;
            // Sunset (DayNight): say so, once, to everyone above ground.
            bool night = DayNight.IsNight;
            if (night && !wasNight)
                foreach (Session s in Playing)
                    if (s.Player != null && DungeonLayout.FloorAt(s.Player.transform.position) == null)
                        Tell(s, "The sun goes down behind the valley wall. The river turns to pewter, then to ink.", ChatKind.Story);
            wasNight = night;
            foreach (Session s in Playing)
            {
                bool ready = !string.IsNullOrEmpty(s.Character.BoundMonolith) && s.Character.LastDawn < dawn;
                if (ready && !s.Pc.RationReady.Value && newDawn)
                    Tell(s, $"Dawn. Far off, {Monolith.Find(s.Character.BoundMonolith)?.displayName ?? "your monolith"} hums: a ration is waiting in its cylinder.", ChatKind.Story);
                s.Pc.RationReady.Value = ready;
                if (newDawn) SendState(s);   // the map's daily stone trip comes back at dawn
            }
        }

        void ItemsOnBound(Session s, Monolith m, bool first)
        {
            // The first bind finds a ration already waiting: a welcome, and a lesson in what monoliths do.
            if (first) s.Character.LastDawn = DawnIndex - 1;
            s.Pc.RationReady.Value = s.Character.LastDawn < DawnIndex;
            if (s.Pc.RationReady.Value) Tell(s, $"Something glows in the cylinder at the foot of {m.displayName}. Press E again to take it.", ChatKind.Story);
        }

        bool TryCollectRation(Session s, Monolith m)
        {
            if (s.Character.BoundMonolith != m.id) return false;
            long dawn = DawnIndex;
            if (s.Character.LastDawn >= dawn) return false;
            string kind = RationKinds[(int)(((dawn % 3) + 3) % 3)];
            if (AddItem(s, kind, 1, false) > 0) { Tell(s, "Your materials bag is full. The ration waits."); return true; }
            s.Character.LastDawn = dawn;
            s.Pc.RationReady.Value = false;
            Toast(s, $"You take {AOrAn(data.Item(kind).displayName)} from {m.displayName}.");
            LootPop(s, data.Item(kind).displayName);
            Tell(s, $"You take {AOrAn(data.Item(kind).displayName)} from the cylinder. Next dawn in {Mathf.CeilToInt(SecondsToDawn / 60f)} minutes.", ChatKind.Loot);
            Save(s, "ration");
            SendState(s);
            return true;
        }

        // ---- Gathering ----

        readonly Dictionary<(long, string), float> depleted = new Dictionary<(long, string), float>();

        /// <summary>Seconds of gathering before the item is taken (the body plays the gather loop meanwhile).</summary>
        public const float GatherSeconds = 2.5f;

        void Gather(Session s, GatherNode node)
        {
            if (StoryGatherBlocked(s, node)) return;
            var key = (s.Character.Id, node.id);
            if (depleted.TryGetValue(key, out float until) && Time.time < until)
            { Tell(s, $"You've already taken what's here. It will be back in {Mathf.CeilToInt((until - Time.time) / 60f)} min."); return; }
            if (s.GatherRoutine != null || s.ReadyRoutine != null) return;
            s.GatherRoutine = StartCoroutine(Gathering(s, node));
        }

        /// <summary>Gather for GatherSeconds standing still, then take the item: moving, being hit or
        /// dying stops it and nothing is taken.</summary>
        IEnumerator Gathering(Session s, GatherNode node)
        {
            ItemDef def = data.Item(node.item);
            s.Interrupted = false;
            s.Actions.TargetReadying(s.Conn, "Gathering " + (def != null ? def.displayName.ToLowerInvariant() : node.item), GatherSeconds);
            s.Actions.RpcAct("gather");
            Vector3 start = s.Player.transform.position;
            float end = Time.time + GatherSeconds;
            string fail = null;
            while (Time.time < end)
            {
                yield return null;
                if (s.Player == null || s.Vitals.Dead.Value) { fail = ""; break; }
                if (s.Interrupted) { fail = "You are hit and drop what you were gathering."; break; }
                if ((s.Player.transform.position - start).sqrMagnitude > 1f) { fail = "You move and stop gathering."; break; }
            }
            s.GatherRoutine = null;
            if (s.Player == null) yield break;
            s.Actions.TargetReadying(s.Conn, "", 0f);
            s.Actions.RpcAct("gatherstop");
            if (fail != null) { if (fail.Length > 0) Tell(s, fail); yield break; }
            var key = (s.Character.Id, node.id);
            if (depleted.TryGetValue(key, out float until) && Time.time < until) yield break;
            int n = UnityEngine.Random.Range(node.min, node.max + 1);
            if (AddItem(s, node.item, n, true, "gather") == n) yield break;
            depleted[key] = Time.time + GatherNode.RespawnSeconds;
            Log($"{s.Name} gathers {n} {node.item} at {node.id}");
            bool firstKind = !s.Character.Flags.ContainsKey("gathered:" + node.item);
            s.Character.Flags["gathered:" + node.item] = "1";
            AddXp(s, Rules.GatherXp(s.Character.Level, firstKind), firstKind ? "first gather" : "gather");
            SendState(s);
        }

        // ---- Crafting ----

        /// <summary>Recipes are open to both classes and unlock by level (old rank 1, 2, 3 = level 1, 3, 6).</summary>
        IEnumerable<RecipeDef> KnownRecipes(Session s) => data.recipes.Where(r => r != null && s.Character.Level >= Classes.RankLevel(r.rank));

        public void Craft(PlayerActions a, string recipeId)
        {
            Session s = SessionOf(a);
            RecipeDef r = data.Recipe(recipeId);
            if (s == null || r == null || s.Vitals.Dead.Value) return;
            ItemDef output = data.Item(r.output);
            if (s.Character.Level < Classes.RankLevel(r.rank)) { Tell(s, $"You need to be level {Classes.RankLevel(r.rank)} to make that."); return; }
            foreach (ItemCount input in r.inputs)
                if (CountItem(s, input.item) < input.count)
                { Tell(s, $"You need {input.count} {data.Item(input.item).displayName.ToLower()} (you have {CountItem(s, input.item)})."); return; }
            if (FreeBagSlots(s, output) == 0 && (!output.Stackable || CountItem(s, r.output) == 0)) { Tell(s, $"Your {Bags.Name(Bags.IsMaterial(output))} is full."); return; }
            foreach (ItemCount input in r.inputs) RemoveItem(s, input.item, input.count);
            AddItem(s, r.output, r.count, true, "make", keep: true);
            bool first = !s.Character.Flags.ContainsKey("crafted:" + r.id);
            s.Character.Flags["crafted:" + r.id] = "1";
            int xp = Mathf.RoundToInt(4 * r.rank * s.Character.Level * (first ? 3f : 1f) * SkillXpBonus(s));
            AddXp(s, xp, first ? "first craft" : "craft");
            Log($"{s.Name} crafts {r.id}");
            OnCrafted(s, r);
        }

        partial void OnCrafted(Session s, RecipeDef r);

        // ---- View ----

        void FillViewItems(Session s, PlayerView v)
        {
            PullIn(ItemsOf(s));
            foreach (var kv in ItemsOf(s))
            {
                if (kv.Value.count <= 0) continue;
                var slot = new PlayerView.Slot { slot = kv.Key, item = kv.Value.item, count = kv.Value.count };
                if (kv.Key.StartsWith("bag")) v.bag.Add(slot); else v.equipped.Add(slot);
            }
            v.recipes = KnownRecipes(s).Select(r => r.id).ToList();
            v.nextDawn = SecondsToDawn;
            v.worldClock = WorldClock();
            v.rations = s.Pc.RationReady.Value ? 1 : 0;
            foreach (var kv in depleted)
                if (kv.Key.Item1 == s.Character.Id && kv.Value > Time.time) { v.depleted.Add(kv.Key.Item2); v.depletedLeft.Add(kv.Value - Time.time); }
        }

        bool ItemCommand(Session s, string cmd, string[] p)
        {
            switch (cmd)
            {
                case "bag":
                    Log($"bag {s.Name}: " + string.Join(", ", ItemsOf(s).OrderBy(k => k.Key).Select(kv => $"{kv.Key}={kv.Value.item}x{kv.Value.count}")));
                    Tell(s, string.Join(", ", ItemsOf(s).OrderBy(k => k.Key).Select(kv => $"{kv.Value.item} x{kv.Value.count}")));
                    return true;
            }
            if (!devMode) return false;
            switch (cmd)
            {
                case "give":
                {
                    ItemDef d = p.Length > 1 ? data.Item(p[1]) : null;
                    if (d == null) { Tell(s, "Give what? " + string.Join(", ", data.items.Select(i => i.id))); return true; }
                    AddItem(s, d.id, p.Length > 2 && int.TryParse(p[2], out int n) ? n : 1);
                    return true;
                }
                case "time":
                {
                    // /time hh[:mm] on the 24-hour face (dawn is 6:00): moves the day/night clock for everyone.
                    if (p.Length < 2) { WorldClock(); Tell(s, $"It is {DayNight.HourText} ({(DayNight.IsNight ? "night" : "day")}). /time hh[:mm] to set it."); return true; }
                    string[] hm = p[1].Split(':');
                    if (!float.TryParse(hm[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float hh)) { Tell(s, "/time hh[:mm]"); return true; }
                    if (hm.Length > 1 && int.TryParse(hm[1], out int mm)) hh += mm / 60f;
                    WorldClock();
                    float want = (((hh - 6f) / 24f) % 1f + 1f) % 1f;
                    double shift = DayNight.Shift + (want - DayNight.Phase) * DayNight.DaySeconds;
                    DayNight.SetShift(shift);
                    db.SetWorldValue("clock_shift", shift.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    lastDawnSeen = DawnIndex;   // a jump is not a dawn
                    wasNight = DayNight.IsNight;
                    foreach (Session o in Playing) SendState(o);
                    // "quiet": the F10 time slider sends many of these while it is dragged.
                    bool quiet = p.Length > 2 && p[2] == "quiet";
                    if (!quiet) { Tell(s, $"The sky lurches: it is {DayNight.HourText}."); Log($"time set to {DayNight.HourText} by command"); }
                    return true;
                }
                case "dawn":
                    db.SetWorldValue("dawn_offset", (DawnOffset + 1).ToString());
                    nextDawnCheck = 0;
                    Tell(s, "The sky brightens: a new dawn.");
                    Log("dawn advanced by command");
                    return true;
                case "gear":
                    Combatant c = CombatantOf(s);
                    Log($"gear {s.Name}: {c.Gear.WeaponName} {c.Gear.Min}-{c.Gear.Max}/{c.Gear.Delay}{(c.Gear.DualWielding ? $" + off {c.Gear.OffName} {c.Gear.OffMin}-{c.Gear.OffMax}/{c.Gear.OffDelay:0.00} x{CombatRules.OffhandScale(s.Pc.Effective().DEX):0.00}" : "")} armour {c.Gear.Armour} block {c.Gear.Block:0.00} shock {c.Gear.ResistShock} stats {s.Pc.GearStats.Value.STR}/{s.Pc.GearStats.Value.CON}/{s.Pc.GearStats.Value.DEX}/{s.Pc.GearStats.Value.INT}/{s.Pc.GearStats.Value.WIS}/{s.Pc.GearStats.Value.LUCK}");
                    return true;
            }
            return false;
        }
    }
}
