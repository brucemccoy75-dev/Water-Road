using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using WaterRoad.Combat;
using WaterRoad.Data;
using WaterRoad.Net;
using WaterRoad.World;

namespace WaterRoad.Server
{
    /// <summary>
    /// Gold and silver (Bruce 12-14): a purse on every character (the "coin" flag, in silver, 100 to the gold),
    /// coin from people and skeletons when they die, and traders who buy what you carry: Nkem at the Edge,
    /// Sela at the Ford. Also the basic gear roll, so a level 4 isn't still in the dawn pile's cloth.
    /// </summary>
    public sealed partial class GameServer
    {
        /// <summary>Who buys. Nkem trades for a living; Sela, at the Ford, is the first trader a new arrival meets.</summary>
        static readonly string[] Traders = { "trader", "fisher" };
        static bool IsTrader(Talker t) => t != null && System.Array.IndexOf(Traders, t.id) >= 0;

        /// <summary>What Nkem sells, for silver: lights, and a ration for the road.</summary>
        static readonly (string talker, string item, int price)[] ForSale =
        {
            ("trader", "dim_candle", 20), ("trader", "torch", 90), ("trader", "ration_recovery", 35),
            ("fisher", "dim_candle", 25),
        };

        public long Coin(Session s) => long.TryParse(Flag(s, "coin"), out long c) ? c : 0;

        public void AddCoin(Session s, long silver)
        {
            if (silver == 0) return;
            SetFlag(s, "coin", System.Math.Max(0, Coin(s) + silver).ToString());
        }

        readonly Dictionary<Session, string> sellingTo = new Dictionary<Session, string>();

        void FillViewMoney(Session s, PlayerView v)
        {
            v.coin = Coin(s);
            v.autoAttackHit = Flag(s, "opt:auto_hit") == "1";
            v.autoAttackSkill = Flag(s, "opt:auto_skill") == "1";
            v.trader = sellingTo.TryGetValue(s, out string t) && NearTalker(s, Talker.Find(t)) ? t : "";
        }

        // ---- Coin drops ----

        /// <summary>People and skeletons carry coin; beasts don't. About L to 3L silver, most of the time.</summary>
        void RollCoin(Session owner, List<Session> members, Npc npc)
        {
            EnemyDef d = npc.Def;
            if (d == null || d.animal || !npc.NeedsWeapon && d.shape != EnemyShape.Robed) return;
            int L = Mathf.Max(1, npc.Level.Value);
            float chance = 0.65f * (1f + 0.01f * Mathf.Max(0, members.Max(m => m.Pc.Effective().LUCK) - 10));
            if (Random.value >= chance) return;
            long total = Mathf.RoundToInt(Random.Range(1f, 3f) * L * Mathf.Max(1f, d.xpScale));
            if (total <= 0) return;
            var near = members.Count > 0 ? members : new List<Session> { owner };
            long each = System.Math.Max(1, total / near.Count);
            foreach (Session m in near)
            {
                AddCoin(m, each);
                Tell(m, near.Count > 1 ? $"Your share of the coin: {Money.Words(each)}." : $"You find {Money.Words(each)}.", ChatKind.Loot);
                LootPop(m, Money.Words(each));
                SendState(m);
            }
            Log($"coin {total} from {d.id} L{L} -> {string.Join(",", near.Select(m => m.Name))}");
        }

        // ---- Basic gear ----

        /// <summary>
        /// Any common piece of gear near the enemy's level (item level L-3 to L), on top of its own table:
        /// 15% from people and skeletons, 8% from beasts of level 2 and up. Lights, rares, boss gear and
        /// anything special stay with their own drops.
        /// </summary>
        void RollBasicGear(List<Session> members, Npc npc, List<(string item, int n)> drops)
        {
            EnemyDef d = npc.Def;
            if (d == null) return;
            int L = Mathf.Max(1, npc.Level.Value);
            float chance = d.animal || !npc.NeedsWeapon && d.shape != EnemyShape.Robed ? (L >= 2 ? 0.08f : 0f) : 0.15f;
            if (chance <= 0f) return;
            chance *= 1f + 0.01f * Mathf.Max(0, members.Max(m => m.Pc.Effective().LUCK) - 10);
            if (Random.value >= chance) return;
            var pool = BasicPool(L);
            if (pool.Count == 0) return;
            drops.Add((pool[Random.Range(0, pool.Count)].id, 1));
        }

        readonly Dictionary<int, List<ItemDef>> basicPools = new Dictionary<int, List<ItemDef>>();

        List<ItemDef> BasicPool(int level)
        {
            if (basicPools.TryGetValue(level, out var pool)) return pool;
            pool = data.items.Where(i => i != null && i.Equippable && !i.rare && !i.ultra && !i.boss && i.light == 0
                && string.IsNullOrEmpty(i.special) && string.IsNullOrEmpty(i.startsQuest) && i.slot != EquipSlot.Implant
                && i.itemLevel >= Mathf.Max(1, level - 3) && i.itemLevel <= level).ToList();
            basicPools[level] = pool;
            return pool;
        }

        // ---- Traders ----

        void MoneyOpen(Session s, Talker t, List<(string, string)> options)
        {
            if (!IsTrader(t)) return;
            options.Add(("sell", "I've got things to sell."));
            if (ForSale.Any(f => f.talker == t.id)) options.Add(("shop:buy", "What have you got for sale?"));
        }

        /// <summary>The counters behind "for sale" and "swap": one short list each, not one long one (Bruce 12-23).</summary>
        void ShopCounter(Session s, Talker t, string counter, string says = null)
        {
            var options = new List<(string, string)>();
            if (counter == "swap")
            {
                foreach (var tr in Trades)
                    if (tr.talker == t.id) options.Add(("trade:" + tr.id, tr.label));
                says ??= "\"A thing for a thing. What have you got?\"";
            }
            else
            {
                foreach (var f in ForSale)
                    if (f.talker == t.id && data.Item(f.item) is ItemDef d)
                        options.Add(("buy:" + f.item, $"Buy {AOrAn(d.displayName).ToLower()} ({Money.Format(f.price)})."));
                says ??= $"\"Coin, then. Let's see it.\"\n\n<size=13>(You have {Money.Words(Coin(s))}.)</size>";
            }
            options.Add(("back", "Something else."));
            options.Add(("bye", "Goodbye."));
            Dialog(s, t, says, options.ToArray());
        }

        bool MoneyChoice(Session s, Talker t, string option)
        {
            if (!IsTrader(t)) return false;
            if (option == "sell")
            {
                sellingTo[s] = t.id;
                Say(s, t, t.id == "trader"
                    ? "\"Show me. Gear, pelts, food, I'll take most of it. Not quest papers and not curios: those are yours to puzzle over.\"\n\n<size=13>(Your bag is open. Select an item and press Sell, or right-click it with Shift held.)</size>"
                    : "\"I'll buy, if it's not fish. Let's see.\"\n\n<size=13>(Your bag is open. Select an item and press Sell, or right-click it with Shift held.)</size>");
                SendState(s);
                return true;
            }
            if (option == "shop:buy" || option == "shop:swap") { ShopCounter(s, t, option.Substring(5)); return true; }
            if (!option.StartsWith("buy:")) return false;
            string item = option.Substring(4);
            foreach (var f in ForSale)
            {
                if (f.talker != t.id || f.item != item) continue;
                ItemDef d = data.Item(item);
                if (d == null) return false;
                if (Coin(s) < f.price) { ShopCounter(s, t, "buy", $"\"That's {Money.Words(f.price)}. You've got {Money.Words(Coin(s))}.\""); return true; }
                if (AddItem(s, item, 1, false) > 0) { Say(s, t, "\"Your bag's full. Sell me something first.\""); return true; }
                AddCoin(s, -f.price);
                Tell(s, $"You buy {AOrAn(d.displayName).ToLower()} for {Money.Words(f.price)}.", ChatKind.Loot);
                Log($"{s.Name} buys {item} for {f.price}s from {t.id}");
                ShopCounter(s, t, "buy", $"\"There. Look after it. Anything else?\"\n\n<size=13>(You have {Money.Words(Coin(s))}.)</size>");
                SendState(s);
                return true;
            }
            return false;
        }

        /// <summary>Sell the whole stack in a bag slot to the trader you asked, if you are still beside them.</summary>
        void SellItem(Session s, string slot)
        {
            ItemDef d = ItemAt(s, slot);
            if (d == null || !slot.StartsWith("bag")) return;
            Talker t = sellingTo.TryGetValue(s, out string id) ? Talker.Find(id) : null;
            if (t == null || !NearTalker(s, t)) { Tell(s, "There's nobody here to sell to. Nkem at the Edge buys, and Sela at the Ford."); sellingTo.Remove(s); SendState(s); return; }
            int each = d.SellValue;
            if (each <= 0) { Tell(s, $"{t.displayName} won't take the {d.displayName.ToLower()}."); return; }
            int n = ItemsOf(s)[slot].count;
            long total = (long)each * n;
            ItemsOf(s).Remove(slot);
            AddCoin(s, total);
            Tell(s, $"You sell {Count(d, n)} to {t.displayName} for {Money.Words(total)}.", ChatKind.Loot);
            Log($"{s.Name} sells {n} {d.id} to {t.id} for {total}s");
            SendState(s);
        }

        void MoneyGone(Session s) => sellingTo.Remove(s);

        /// <summary>Options > Combat: /opt auto_hit 1, /opt auto_skill 0.</summary>
        bool OptionCommand(Session s, string cmd, string[] p)
        {
            if (cmd != "opt" || p.Length < 3 || (p[1] != "auto_hit" && p[1] != "auto_skill")) return false;
            SetFlag(s, "opt:" + p[1], p[2] == "1" ? "1" : "0");
            SendState(s);
            return true;
        }

        /// <summary>Combatant.AttackedBy asks this: does the player want to swing back at once?</summary>
        bool WantsAutoAttackWhenHit(Combatant c) => SessionOf(c) is Session s && s.Character != null && Flag(s, "opt:auto_hit") == "1";

        /// <summary>After an offensive skill on an enemy: start swinging, if the player asked for it (not for Bait,
        /// whose whole point is to pull one away without a fight).</summary>
        void AutoAttackAfterSkill(Session s, Combatant me, AbilityDef d, Combatant target)
        {
            if (d.target != AbilityTarget.Enemy || d.id == "bait" || target == null || !target.Alive || target.Npc == null) return;
            if (Flag(s, "opt:auto_skill") != "1" || me.Attacking.Value || !me.Alive) return;
            me.Engage(target);
        }

        /// <summary>/coin shows the purse; on a dev server /coin n adds (or takes) n silver.</summary>
        bool MoneyCommand(Session s, string cmd, string[] p)
        {
            if (OptionCommand(s, cmd, p)) return true;
            if (cmd != "coin") return false;
            if (devMode && p.Length > 1 && p[1] == "sell")   // dev: /coin sell [slot] sells a bag slot (the first) as the Sell button would
            {
                string slot = p.Length > 2 ? p[2] : ItemsOf(s).Keys.Where(k => k.StartsWith("bag")).OrderBy(k => k).FirstOrDefault();
                if (slot != null) SellItem(s, slot);
                return true;
            }
            if (devMode && p.Length > 1 && long.TryParse(p[1], out long n)) AddCoin(s, n);
            Tell(s, $"Purse: {Money.Words(Coin(s))}.");
            SendState(s);
            return true;
        }
    }
}
