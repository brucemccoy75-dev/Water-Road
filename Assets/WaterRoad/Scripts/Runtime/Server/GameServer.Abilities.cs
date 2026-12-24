using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using FishNet.Object;
using UnityEngine;
using WaterRoad.Combat;
using WaterRoad.Data;
using WaterRoad.Net;
using WaterRoad.World;

namespace WaterRoad.Server
{
    /// <summary>
    /// Milestone 5 (reworked 12-13): class skills learned by level (no trainers, no points), the hotbar, and every ability
    /// (cost, readying with interrupts, cooldowns, the 1.2 s global cooldown, what it does).
    /// </summary>
    public sealed partial class GameServer
    {
        public const float GlobalCooldown = 1.2f;
        public const int MaxRank = 3;

        public sealed partial class Session
        {
            public readonly Dictionary<string, float> Cooldowns = new Dictionary<string, float>();
            public float GcdUntil;
            public Coroutine ReadyRoutine;
            public Coroutine GatherRoutine;
            public bool Interrupted;
            public string ReadyingId;
        }

        // ---- Class and skills by level ----

        /// <summary>Old rank view for code that still asks: the class you have counts as rank 1-3 by level, any other -1.</summary>
        public int RankOf(Session s, string expertise)
        {
            if (string.IsNullOrEmpty(expertise) || expertise != s.Character.Expertise) return -1;
            int lv = s.Character.Level;
            return lv >= 6 ? 3 : lv >= 3 ? 2 : 1;
        }

        bool HasClass(Session s) => Classes.IsClass(s.Character.Expertise);

        void AbilitiesOnSpawned(Session s)
        {
            EnsureHotbar(s);
            SendState(s);
        }

        /// <summary>After a level-up: tell the player about the skills this level brought (they go on the hotbar).</summary>
        void LearnSkillsAtLevel(Session s, int fromLevel, int toLevel)
        {
            if (!HasClass(s)) return;
            string cls = s.Character.Expertise;
            var learned = data.abilities.Where(d => Classes.ForClass(d, cls))
                .Where(d => Classes.SkillLevel(d, cls) > fromLevel && Classes.SkillLevel(d, cls) <= toLevel)
                .OrderBy(d => Classes.SkillLevel(d, cls)).ToList();
            if (learned.Count == 0) return;
            EnsureHotbar(s);
            foreach (AbilityDef d in learned)
            {
                Toast(s, $"You learned {d.displayName}.");
                Tell(s, $"You learned {d.displayName}: {d.description}", ChatKind.Xp);
                Log($"{s.Name} learned {d.id} at level {toLevel}");
            }
        }

        string[] Hotbar(Session s)
        {
            string[] bar = (s.Character.Hotbar ?? "").Split('|');
            if (bar.Length != 6) System.Array.Resize(ref bar, 6);
            for (int i = 0; i < 6; i++) bar[i] ??= "";
            return bar;
        }

        void SetHotbarRaw(Session s, string[] bar) => s.Character.Hotbar = string.Join("|", bar);

        /// <summary>New abilities go in the first empty slots; ones the character no longer knows come off.</summary>
        void EnsureHotbar(Session s)
        {
            string[] bar = Hotbar(s);
            for (int i = 0; i < 6; i++)
            {
                AbilityDef d = data.Ability(bar[i]);
                if (d != null && !Knows(s, d)) bar[i] = "";
            }
            foreach (AbilityDef d in KnownAbilities(s))
            {
                if (d.passive || bar.Contains(d.id)) continue;
                if (s.Character.Flags.ContainsKey("hotbar_removed:" + d.id)) continue;
                int free = System.Array.IndexOf(bar, "");
                if (free < 0) break;
                bar[free] = d.id;
            }
            SetHotbarRaw(s, bar);
        }

        public IEnumerable<AbilityDef> KnownAbilities(Session s) => data.abilities.Where(d => Knows(s, d)).OrderBy(d => d.expertise == "echo" ? 1 : 0).ThenBy(d => d.rank);

        bool Knows(Session s, AbilityDef d)
        {
            if (d.expertise == "echo") return EchoKnown(s, d.id);
            // Ruth's tutorial: an Inventor has no power to use until she hands over the battery.
            if (Flag(s, BatteryWait) != null && d.expertise == Classes.Inventor) return false;
            return Classes.KnowsSkill(s.Character.Expertise, s.Character.Level, d);
        }

        public void SetHotbar(PlayerActions a, int slot, string entry)
        {
            Session s = SessionOf(a);
            if (s == null || slot < 0 || slot > 5) return;
            string[] bar = Hotbar(s);
            entry ??= "";
            if (entry.Length > 0 && data.Ability(entry) == null && !IsHotbarItem(s, entry) && !IsHotbarAction(entry)) return;
            if (entry.Length > 0 && data.Ability(entry) is AbilityDef pd && pd.passive) { Tell(s, $"{pd.displayName} is always on: it has no place on the hotbar."); return; }
            if (bar[slot].Length > 0 && entry.Length == 0) s.Character.Flags["hotbar_removed:" + bar[slot]] = "1";
            if (entry.Length > 0)
            {
                s.Character.Flags.Remove("hotbar_removed:" + entry);
                int old = System.Array.IndexOf(bar, entry);
                if (old >= 0) bar[old] = bar[slot];
            }
            bar[slot] = entry;
            SetHotbarRaw(s, bar);
            SendState(s);
        }

        public void UseSlot(PlayerActions a, int slot)
        {
            Session s = SessionOf(a);
            if (s == null || slot < 0 || slot > 5) return;
            string entry = Hotbar(s)[slot];
            if (string.IsNullOrEmpty(entry)) return;
            if (data.Ability(entry) != null) UseAbility(a, entry);
            else if (IsHotbarAction(entry)) UseHotbarAction(a, s, entry);
            else UseHotbarItem(s, entry);
        }

        /// <summary>Actions anyone can put on the hotbar ("act:&lt;id&gt;"); only Sit for now.</summary>
        public static readonly string[] HotbarActions = { "act:sit" };
        static bool IsHotbarAction(string entry) => System.Array.IndexOf(HotbarActions, entry) >= 0;

        void UseHotbarAction(PlayerActions a, Session s, string entry)
        {
            if (entry == "act:sit" && !s.Vitals.Dead.Value) Sit(a, !s.Vitals.Sitting.Value);
        }

        /// <summary>Old client call (trainers are gone): a polite answer.</summary>
        public void Train(PlayerActions a, string expertise)
        {
            Session s = SessionOf(a);
            if (s != null) Tell(s, "Nobody trains anybody here. Your skills come to you as you grow.");
        }

        bool NearTalker(Session s, Talker t) => t != null && s.Player != null &&
            Vector3.Distance(s.Player.transform.position, t.transform.position) <= Talker.TalkRange + 2.5f;

        // ---- Abilities ----

        public void UseAbility(PlayerActions a, string abilityId)
        {
            Session s = SessionOf(a);
            AbilityDef d = data.Ability(abilityId);
            if (s == null || d == null || s.Vitals.Dead.Value) return;
            if (!Knows(s, d)) { Tell(s, $"You don't know {d.displayName}."); return; }
            if (d.passive) { Tell(s, $"{d.displayName} is always with you: there is nothing to use."); return; }
            if (s.Effects.Stunned) { Tell(s, "You can't act while stunned.", ChatKind.Combat); return; }
            if (s.ReadyRoutine != null) { Tell(s, $"You are already readying {data.Ability(s.ReadyingId)?.displayName}.", ChatKind.Combat); return; }
            if (Time.time < s.GcdUntil) return;
            if (s.Cooldowns.TryGetValue(d.id, out float until) && Time.time < until)
            { Tell(s, $"{d.displayName} is ready again in {Mathf.CeilToInt(until - Time.time)} s.", ChatKind.Combat); return; }
            int cost = EnergyCost(s, d);
            if (s.Vitals.Energy.Value < cost) { Tell(s, $"Not enough {EnergyName(s)} for {d.displayName}.", ChatKind.Combat); return; }
            if (d.id == "recharge" && !CanRecharge(s)) return;
            if (d.id == "med_kit" && !CanMedKit(s, d)) return;
            Combatant me = CombatantOf(s);
            Combatant target = null;
            if (d.target == AbilityTarget.Enemy && !ValidEnemy(s, me, d, out target)) return;
            if (s.Vitals.Sitting.Value) s.Vitals.SetSitting(false);

            s.GcdUntil = Time.time + GlobalCooldown;
            s.Actions.TargetCooldown(s.Conn, "", GlobalCooldown);
            if (d.readying > 0f) s.ReadyRoutine = StartCoroutine(Readying(s, me, d, target));
            else Fire(s, me, d, target);
        }

        int EnergyCost(Session s, AbilityDef d) => Mathf.CeilToInt(s.Vitals.MaxEnergy.Value * d.cost);
        string EnergyName(Session s) => data.Expertise(s.Character.Expertise)?.energyName ?? "energy";

        bool ValidEnemy(Session s, Combatant me, AbilityDef d, out Combatant target)
        {
            target = me.TargetCombatant;
            if (target == null || !target.Alive || target.Npc == null) { Tell(s, $"{d.displayName} needs an enemy target.", ChatKind.Combat); return false; }
            if (target.Npc.Def != null && target.Npc.Def.disposition == Disposition.Friendly) { Tell(s, "They mean you no harm.", ChatKind.Combat); return false; }
            if (!me.InReach(target, d.range)) { Tell(s, $"Your target is too far away for {d.displayName}.", ChatKind.Combat); return false; }
            if (Combatant.SafeBetween(me, target)) { Tell(s, "The monolith's calm holds: no fighting across its safe zone.", ChatKind.Combat); return false; }
            if (!LineOfSight(me, target)) { Tell(s, "You can't see your target.", ChatKind.Combat); return false; }
            return true;
        }

        static bool LineOfSight(Combatant a, Combatant b) => Combatant.Sees(a, b);

        IEnumerator Readying(Session s, Combatant me, AbilityDef d, Combatant target)
        {
            s.ReadyingId = d.id;
            s.Interrupted = false;
            s.Actions.TargetReadying(s.Conn, d.displayName, d.readying);
            s.Effects.Add(EffectIds.Readying, 0f, d.readying);
            CastFx(s, d.id, FxPhase.Begin, target, d.readying);
            Vector3 start = s.Player.transform.position;
            float end = Time.time + d.readying;
            string fail = null;
            while (Time.time < end)
            {
                yield return null;
                if (s.Player == null || s.Vitals.Dead.Value) { fail = ""; break; }
                if (s.Effects.Stunned) { fail = "You are stunned and lose your focus."; break; }
                if (s.Interrupted) { fail = $"You are hit and lose your focus on {d.displayName}."; break; }
                if ((s.Player.transform.position - start).sqrMagnitude > 1f) { fail = $"You move and lose your focus on {d.displayName}."; break; }
            }
            if (fail == null && target != null && (!target.Alive || !me.InReach(target, d.range + 3f))) fail = $"Your target slipped away before {d.displayName} was ready.";
            if (fail == null && target != null && !LineOfSight(me, target)) fail = $"You lost sight of your target before {d.displayName} was ready.";
            if (fail == null && s.Vitals.Energy.Value < EnergyCost(s, d)) fail = $"Not enough {EnergyName(s)}.";
            s.ReadyRoutine = null;
            s.ReadyingId = null;
            if (s.Player == null) yield break;
            s.Effects.Remove(EffectIds.Readying);
            s.Actions.TargetReadying(s.Conn, "", 0f);
            if (fail != null)
            {
                CastFx(s, d.id, FxPhase.Cancel, null);
                if (fail.Length > 0) Tell(s, fail, ChatKind.Combat);
                // No cooldown for a cast that never went off (Bruce 12-23); the global cooldown still spaces out tries.
                yield break;
            }
            Fire(s, me, d, target);
        }

        /// <summary>Spell effects (12-19): tell everyone who sees the caster about a phase of the cast, for
        /// abilities that have an effect (SpellFx.WithEffects). Clients play it; the server only sends.</summary>
        void CastFx(Session s, string abilityId, FxPhase phase, Combatant target, float seconds = 0f)
        {
            if (!SpellFx.Has(abilityId) || s == null || s.Actions == null || s.Player == null) return;
            s.Actions.RpcFx(abilityId, (byte)phase, target != null ? target.NetworkObject : null, seconds);
        }

        void CancelReadying(Session s)
        {
            if (s.ReadyRoutine == null) return;
            CastFx(s, s.ReadyingId, FxPhase.Cancel, null);
            StopCoroutine(s.ReadyRoutine);
            s.ReadyRoutine = null;
            s.ReadyingId = null;
            if (s.Effects != null) s.Effects.Remove(EffectIds.Readying);
            if (s.Actions != null && s.Conn != null) s.Actions.TargetReadying(s.Conn, "", 0f);
        }

        /// <summary>Taking damage while readying rolls an interrupt check against CON.</summary>
        void OnHitSystems(Combatant defender, Combatant attacker, int damage)
        {
            ChargeSkinReflect(defender, attacker, damage);
            if (defender.IsPlayer)
            {
                Session s = SessionOf(defender);
                if (s != null && s.GatherRoutine != null) s.Interrupted = true;   // any hit stops gathering
                else if (s != null && s.ReadyRoutine != null)
                {
                    int con = defender.Stats.CON;
                    float failChance = Mathf.Clamp(0.45f - 0.02f * (con - 10), 0.1f, 0.8f);
                    if (Random.value < failChance) s.Interrupted = true;
                }
            }
            // Galvanic Snare: damage breaks the root once it has held 2 s.
            if (defender.Fx != null && defender.Fx.Has(EffectIds.Root) && attacker != null)
            {
                float total = defender.Fx.Magnitude(EffectIds.Root);
                if (total > 0 && defender.Fx.Remaining(EffectIds.Root) <= total - 2f)
                {
                    defender.Fx.Remove(EffectIds.Root);
                    if (attacker.IsPlayer) Tell(SessionOf(attacker), $"The snare on {Det(defender)} breaks.", ChatKind.Combat);
                }
            }
        }

        /// <summary>What the body shows for an ability: a cast for anything not physical, a strike or a
        /// shot for a physical one at an enemy, nothing for a physical one on yourself (brace, warcry).</summary>
        static string BodyAction(Combatant me, AbilityDef d)
        {
            bool enemy = d.target == AbilityTarget.Enemy;
            if (d.id == "bait") return null;   // a flick of the wrist, not a blow (and it must not draw the weapon)
            if (d.id == "kick") return null;             // it is a blow of its own (Fire)
            if (d.id == "recharge") return "castall";   // arms up under the scale (Bruce 12-20 Recharge effect)
            if (d.damageType != DamageType.Physical || d.expertise == "echo") return enemy ? "cast" : "castall";
            if (!enemy) return null;
            return me.Gear.Ranged ? "shoot" : me.Gear.Parry ? "swing" : "punch";
        }

        void Fire(Session s, Combatant me, AbilityDef d, Combatant target)
        {
            if (!s.Vitals.SpendEnergy(EnergyCost(s, d))) { Tell(s, $"Not enough {EnergyName(s)}.", ChatKind.Combat); return; }
            s.Cooldowns[d.id] = Time.time + d.cooldown;
            s.Actions.TargetCooldown(s.Conn, d.id, d.cooldown);
            s.Vitals.MarkCombat();
            Log($"{s.Name} uses {d.id}" + (target != null ? $" on {target.DisplayName}" : ""));
            string body = BodyAction(me, d);
            if (body != null) s.Actions.RpcAct(body);
            CastFx(s, d.id, FxPhase.Release, target);
            int level = s.Pc.Level.Value;
            Vector3 pos = s.Player.transform.position;
            Vector3 fwd = s.Player.transform.forward; fwd.y = 0; fwd.Normalize();

            switch (d.id)
            {
                case "taunt":
                    target.Npc.Taunt(me);
                    Tell(s, $"You taunt {Det(target)}. It has eyes only for you.", ChatKind.Combat);
                    if (!me.Attacking.Value) me.Engage(target);
                    break;
                case "bait":
                    Bait(s, me, target);
                    break;
                case "brace":
                    s.Effects.Add(EffectIds.Brace, d.magnitude, d.duration);
                    Tell(s, "You set your feet and brace.", ChatKind.Combat);
                    break;
                case "warcry":
                {
                    s.Effects.Add(EffectIds.Warcry, d.magnitude, d.duration);
                    int n = 0;
                    foreach (Npc npc in Npc.All)
                        if (npc.Mind == Npc.State.Engaged && (npc.transform.position - pos).sqrMagnitude < d.radius * d.radius)
                        { npc.AddHate(me, d.hate * level, false); n++; }
                    Tell(s, n > 0 ? $"You roar. {n} enem{(n == 1 ? "y turns" : "ies turn")} toward you." : "You roar at the trees.", ChatKind.Combat);
                    TellNear(pos, 25f, $"{s.Name} lets out a warcry!", s);
                    break;
                }
                case "quick_wall":
                {
                    Vector3 at = pos + fwd * 3f;
                    at.y = Ground(at).y;
                    NetworkObject wall = SpawnExtra("Barricade", at, Quaternion.LookRotation(fwd));
                    if (wall != null) wall.GetComponent<Placed>().lifetime = d.duration;
                    Tell(s, "You throw up a barricade.", ChatKind.Combat);
                    break;
                }
                case "fortify":
                {
                    int n = 0;
                    foreach (Session o in Playing)
                        if (!o.Vitals.Dead.Value && (o.Player.transform.position - pos).sqrMagnitude < d.radius * d.radius)
                        {
                            o.Effects.Add(EffectIds.Fortify, d.magnitude, d.duration);
                            if (o != s) Tell(o, $"{s.Name} fortifies you.", ChatKind.Combat);
                            n++;
                        }
                    Tell(s, $"You fortify {(n > 1 ? $"yourself and {n - 1} other{(n > 2 ? "s" : "")}" : "yourself")}.", ChatKind.Combat);
                    break;
                }
                case "kick":
                    me.Strike(target, BlowKind.Kick, BlowHand.Main, () => SpellDamage(s, me, target, d, "Your kick") > 0 ? "hit" : "miss");
                    if (target.Alive) target.Npc?.AddHate(me, d.hate * level, false);
                    if (!me.Attacking.Value && target.Alive) me.Engage(target);
                    break;
                case "spark":
                    SpellDamage(s, me, target, d, "Spark");
                    CastFx(s, d.id, FxPhase.Impact, target);
                    if (!me.Attacking.Value && target.Alive) me.Engage(target);
                    break;
                case "galvanic_snare":
                    if (Control(s, me, target, d, EffectIds.Root, d.duration, "snared")) target.Npc?.AddHate(me, d.hate * level, false);
                    if (!me.Attacking.Value && target.Alive) me.Engage(target);
                    break;
                case "lamp_of_clarity":
                {
                    Vector3 at = Ground(pos + fwd * 1.2f);
                    NetworkObject lamp = SpawnExtra("Lamp", at, Quaternion.identity);
                    if (lamp != null) { var pl = lamp.GetComponent<Placed>(); pl.lifetime = d.duration; pl.auraRadius = d.radius; pl.auraMagnitude = d.magnitude; }
                    Tell(s, "You set down the lamp. Its light hums.", ChatKind.Combat);
                    OnLampPlaced(s, at);
                    break;
                }
                case "arc_chain":
                {
                    var hit = new List<Combatant> { target };
                    Vector3 from = target.transform.position;
                    Combatant prev = target;
                    foreach (Npc npc in Npc.All.OrderBy(n => (n.transform.position - from).sqrMagnitude))
                    {
                        if (hit.Count >= 3) break;
                        if (npc.Combatant == target || !npc.Combatant.Alive || npc.Def.disposition == Disposition.Friendly) continue;
                        if ((npc.transform.position - from).sqrMagnitude > d.radius * d.radius) break;
                        if (!Combatant.Sees(prev, npc.Combatant)) continue;   // the arc doesn't jump through walls
                        hit.Add(npc.Combatant);
                        from = npc.transform.position;
                        prev = npc.Combatant;
                    }
                    for (int i = 0; i < hit.Count; i++)
                    {
                        SpellDamage(s, me, hit[i], d, i == 0 ? "Arc Chain" : "The arc");
                        if (i == 0 && hit[i].Alive) Control(s, me, hit[i], d, EffectIds.Stun, d.duration, "stunned");
                    }
                    if (!me.Attacking.Value && target.Alive) me.Engage(target);
                    break;
                }
                case "field_mend":
                    FieldMend(s, me);
                    break;
                case "charge_skin":
                    ChargeSkin(s, me, d);
                    break;
                case "recharge":
                    Recharge(s, d);
                    break;
                case "med_kit":
                    MedKit(s, me, d);
                    break;
                case "electrify":
                    Electrify(s, me, target, d);
                    if (!me.Attacking.Value && target.Alive) me.Engage(target);
                    break;
                default:
                    UseEcho(s, me, d, target);
                    break;
            }
            AutoAttackAfterSkill(s, me, d, target);   // Options > Combat (GameServer.Money.cs)
        }

        /// <summary>Electrify (Bruce 12-15): a small shock, then current that builds for 20 s. Ticks every 2 s, each one
        /// bigger than the last (tick k of 10 deals k/55 of the total), so most of it lands late. The total is
        /// magnitude at level 1, scaled like any Inventor shock (level, INT); resists cut it by the share the first
        /// hit lost. Casting it again on the same target starts the build over.</summary>
        readonly Dictionary<(int, int), Coroutine> electrified = new Dictionary<(int, int), Coroutine>();

        void Electrify(Session s, Combatant me, Combatant target, AbilityDef d)
        {
            float scale = CombatRules.PlayerDamageScale(me.Level, me.Stats.INT);
            if (me.Fx.Has(EffectIds.Warcry)) scale *= 1.3f;
            scale *= 1f + me.Fx.Magnitude(EffectIds.FoodAttack);
            float resist = Mathf.Clamp01(CombatRules.ResistedDamage(me, target, 100f, DamageType.Shock, false) / 100f);
            SpellDamage(s, me, target, d, "Electrify");
            if (!target.Alive || resist <= 0f) return;
            var key = (me.NetworkObject.ObjectId, target.NetworkObject.ObjectId);
            if (electrified.TryGetValue(key, out Coroutine old) && old != null) StopCoroutine(old);
            target.Fx.Add(EffectIds.Electrified, 1f, d.duration, me.NetworkObject.ObjectId, true);
            electrified[key] = StartCoroutine(ElectrifyTicks(key, me, target, d.magnitude * scale * resist, d.duration));
            Tell(s, $"Current crawls over {Det(target)}, building.", ChatKind.Combat);
        }

        IEnumerator ElectrifyTicks((int, int) key, Combatant me, Combatant target, float total, float seconds)
        {
            const int ticks = 10;
            float step = seconds / ticks, owed = 0f;
            for (int k = 1; k <= ticks; k++)
            {
                yield return new WaitForSeconds(step);
                if (me == null || target == null || !me.Alive || !target.Alive) break;
                owed += total * k / 55f;
                int dmg = Mathf.FloorToInt(owed);
                if (dmg <= 0) continue;
                owed -= dmg;
                int got = target.ReceiveDamage(me, dmg, DamageType.Shock);
                Debug.Log($"[WaterRoad] electrify tick {k}/{ticks} on {target.DisplayName}: {got}");
            }
            electrified.Remove(key);
        }

        /// <summary>Recharge (Bruce 12-15): 10% of full health becomes 5% (magnitude) of full Charge.</summary>
        public static int RechargeHealthCost(int maxHealth) => Mathf.Max(1, Mathf.RoundToInt(maxHealth * 0.1f));

        bool CanRecharge(Session s)
        {
            var v = s.Vitals;
            if (v.Energy.Value >= v.MaxEnergy.Value) { Tell(s, $"Your {EnergyName(s)} is already full.", ChatKind.Combat); return false; }
            if (v.Health.Value <= RechargeHealthCost(v.MaxHealth.Value)) { Tell(s, "You are too hurt to give any more of yourself.", ChatKind.Combat); return false; }
            return true;
        }

        void Recharge(Session s, AbilityDef d)
        {
            var v = s.Vitals;
            int hurt = RechargeHealthCost(v.MaxHealth.Value);
            int gain = Mathf.Max(1, Mathf.RoundToInt(v.MaxEnergy.Value * d.magnitude));
            int taken = v.TakeDamage(hurt, s.Player.gameObject);
            v.RestoreEnergy(gain);
            Tell(s, $"You push {taken} health into the cells and gain {gain} {EnergyName(s)}.", ChatKind.Combat);
        }

        /// <summary>Charge Skin (Bruce 12-15): the Inventor's damage shield, INT/5 rounded up. It goes on the friend you
        /// target (another player or your companion, in reach and in sight), else on yourself. Recast refreshes it.</summary>
        public static int ChargeSkinDamage(int intel) => Mathf.Max(1, Mathf.CeilToInt(intel / 5f));

        void ChargeSkin(Session s, Combatant me, AbilityDef d)
        {
            Combatant t = me.TargetCombatant;
            bool friend = t != null && t != me && t.Alive && t.Fx != null &&
                          (t.IsPlayer || (t.Npc != null && CompanionOf(t.Npc) != null)) &&
                          me.InReach(t, d.range) && LineOfSight(me, t);
            Combatant who = friend ? t : me;
            int dmg = ChargeSkinDamage(me.Stats.INT);
            who.Fx.Add(EffectIds.ChargeSkin, dmg, d.duration, me.NetworkObject.ObjectId);
            if (!friend) { Tell(s, $"Your skin prickles with charge. Anything that hits you takes {dmg} back.", ChatKind.Combat); return; }
            Tell(s, $"You wrap {who.DisplayName} in crackling charge ({dmg} back per hit).", ChatKind.Combat);
            if (who.IsPlayer) Tell(SessionOf(who), $"{s.Name} wraps you in crackling charge. Anything that hits you takes {dmg} back.", ChatKind.Combat);
        }

        /// <summary>Who a friendly skill lands on: the friend you target (another player or your companion, alive,
        /// in reach and in sight), else yourself. Charge Skin and the Med Kit.</summary>
        Combatant FriendOrSelf(Combatant me, AbilityDef d)
        {
            Combatant t = me.TargetCombatant;
            bool friend = t != null && t != me && t.Alive && t.Vitals != null &&
                          (t.IsPlayer || (t.Npc != null && CompanionOf(t.Npc) != null)) &&
                          me.InReach(t, d.range) && LineOfSight(me, t);
            return friend ? t : me;
        }

        /// <summary>Mechanical Med Kit (Bruce 12-15): don't spend half your Charge on someone who is already whole.</summary>
        bool CanMedKit(Session s, AbilityDef d)
        {
            Combatant who = FriendOrSelf(CombatantOf(s), d);
            if (who.Vitals.Health.Value < who.Vitals.MaxHealth.Value) return true;
            Tell(s, who.IsPlayer && who.Pc == s.Pc ? "You are not hurt." : $"{who.DisplayName} is not hurt.", ChatKind.Combat);
            return false;
        }

        /// <summary>Mechanical Med Kit: heal the friend you target (or yourself) for magnitude (50%) of their full health.</summary>
        void MedKit(Session s, Combatant me, AbilityDef d)
        {
            Combatant who = FriendOrSelf(me, d);
            int amount = Mathf.Max(1, Mathf.RoundToInt(who.Vitals.MaxHealth.Value * (d.magnitude > 0f ? d.magnitude : 0.5f)));
            int healed = who.Vitals.Heal(amount);
            Log($"{s.Name} med kit on {who.DisplayName}: +{healed}");
            if (who == me) { Tell(s, $"Clamps bite, wire stitches pull tight, and a jolt kicks your heart. You heal {healed}.", ChatKind.Combat); return; }
            Tell(s, $"You work the med kit on {who.DisplayName}: clamps, stitches, a jolt. They heal {healed}.", ChatKind.Combat);
            if (who.IsPlayer) Tell(SessionOf(who), $"{s.Name} works a clicking med kit over you. You heal {healed}.", ChatKind.Combat);
        }

        bool reflecting;

        /// <summary>Charge Skin bites back: a melee hit on someone wearing it costs the attacker the shield's damage.</summary>
        void ChargeSkinReflect(Combatant defender, Combatant attacker, int damage)
        {
            if (reflecting || damage <= 0 || attacker == null || attacker == defender || !attacker.Alive || defender.Fx == null) return;
            if (attacker.IsPlayer || attacker.Gear.Ranged || !defender.Fx.Has(EffectIds.ChargeSkin)) return;
            if (attacker.DistanceTo(defender) > 6f) return;   // shocks from touch only: not spells or arrows from afar
            int back = Mathf.RoundToInt(defender.Fx.Magnitude(EffectIds.ChargeSkin));
            if (back <= 0) return;
            reflecting = true;
            try
            {
                int taken = attacker.ReceiveDamage(defender, back, DamageType.Shock);
                Debug.Log($"[WaterRoad] charged skin shocks {attacker.DisplayName} for {taken} (hit {defender.DisplayName} for {damage})");
                if (taken > 0 && defender.IsPlayer) Tell(SessionOf(defender), $"Your charged skin shocks {Det(attacker)} for {taken}.", ChatKind.Combat);
            }
            finally { reflecting = false; }
        }

        /// <summary>The Warrior's Mend (Bruce 12-14): heal 20-50% of the missing health. Out of combat it always works.
        /// In combat it works on CON and INT, mostly CON (about 75% at 10/10, 95% at most, 35% at least), and a small
        /// LUCK roll (6% at 10, less with luck, never under 1%) makes it go wrong: 20% of your health, gone.</summary>
        public static (float success, float fumble) MendChances(Stats eff, int level, bool inCombat)
        {
            if (!inCombat) return (1f, 0f);
            float con = Balance.EffectiveStat(eff.CON, level), intel = Balance.EffectiveStat(eff.INT, level), luck = Balance.EffectiveStat(eff.LUCK, level);
            float success = Mathf.Clamp(0.75f + 0.03f * con + 0.01f * intel, 0.35f, 0.95f);
            float fumble = Mathf.Clamp(0.06f - 0.004f * luck, 0.01f, 0.1f);
            return (success, fumble);
        }

        void FieldMend(Session s, Combatant me)
        {
            Vitals v = s.Vitals;
            int missing = v.MaxHealth.Value - v.Health.Value;
            bool fighting = v.InCombat.Value;
            var (success, fumble) = MendChances(s.Pc.Effective(), s.Pc.Level.Value, fighting);
            if (fighting && Random.value < fumble)
            {
                int hurt = Mathf.Max(1, Mathf.RoundToInt(v.MaxHealth.Value * 0.2f));
                v.TakeDamage(hurt, s.Player.gameObject);
                Tell(s, $"Your hands slip and you tear the wound open. You lose {hurt} health.", ChatKind.Combat);
                Log($"{s.Name} mend fumbles for {hurt}");
                return;
            }
            if (fighting && Random.value >= success) { Tell(s, "You try to bind your wounds, but there's no time: the fight won't let you.", ChatKind.Combat); return; }
            if (missing <= 0) { Tell(s, "You check yourself over. Nothing needs mending.", ChatKind.Combat); return; }
            int heal = Mathf.Max(1, Mathf.RoundToInt(missing * Random.Range(0.2f, 0.5f)));
            v.Heal(heal);
            Tell(s, $"You bind your wounds and mend {heal} health.", ChatKind.Combat);
        }

        /// <summary>The chance an enemy spots the Warrior throwing Bait: LUCK carries most of it, DEX some
        /// (Bruce 12-14). About 1 in 3 at 10 and 10, down to 5% with good luck; a stronger enemy is sharper.</summary>
        public static float BaitSpotChance(Combatant me, Combatant target)
        {
            Stats st = me.Stats;
            float skill = 0.75f * (st.LUCK - 10) + 0.25f * (st.DEX - 10);
            float above = Mathf.Max(0, target.Level - me.Level);
            return Mathf.Clamp(0.33f - 0.025f * skill + 0.04f * above, 0.05f, 0.75f);
        }

        void Bait(Session s, Combatant me, Combatant target)
        {
            Npc npc = target.Npc;
            if (npc == null || !npc.CanBeLured)
            {
                Tell(s, npc != null && npc.Mind != Npc.State.Idle ? $"{Cap(Det(target))} is past being curious about coins." : $"{Cap(Det(target))} pays the coin no mind.", ChatKind.Combat);
                return;
            }
            // The coin lands between you, well clear of where it stood (and of any friends beside it).
            Vector3 from = target.transform.position, to = me.transform.position;
            Vector3 dir = to - from; dir.y = 0;
            float d = dir.magnitude;
            Vector3 spot = d > 0.1f ? from + dir / d * Mathf.Min(d * 0.6f, 14f) : from;
            if (Random.value < BaitSpotChance(me, target))
            {
                Tell(s, $"The coin clinks on the ground, and {Det(target)} looks straight past it at you. It is not alone.", ChatKind.Combat);
                npc.AddHate(me, 1f);   // seen: the camp comes too
                Log($"{s.Name} bait spotted by {target.DisplayName}");
                return;
            }
            if (!npc.Lure(spot)) { Tell(s, $"The coin rolls somewhere {Det(target)} cannot follow.", ChatKind.Combat); return; }
            Tell(s, $"A coin clinks on the ground. {Cap(Det(target))} turns its head, and comes alone to look.", ChatKind.Combat);
            Log($"{s.Name} baits {target.DisplayName}");
        }

        /// <summary>Damage from an ability: base roll scaled by level and INT (STR for a physical skill like Kick, WIS for Echoes), through armour or resists, can crit.</summary>
        int SpellDamage(Session s, Combatant me, Combatant target, AbilityDef d, string what, bool echo = false)
        {
            int stat = echo ? me.Stats.WIS : d.damageType == DamageType.Physical ? me.Stats.STR : me.Stats.INT;
            float dmg = Random.Range(d.damageMin, d.damageMax + 1) * CombatRules.PlayerDamageScale(me.Level, stat);
            if (me.Fx.Has(EffectIds.Warcry)) dmg *= 1.3f;
            dmg *= 1f + me.Fx.Magnitude(EffectIds.FoodAttack);
            bool crit = Random.value < CombatRules.CritChance(me);
            if (crit) dmg *= 2f;
            float before = dmg;
            dmg = d.damageType == DamageType.Physical ? dmg * (1f - CombatRules.Mitigation(CombatRules.EffectiveArmour(target), me.Level)) : CombatRules.ResistedDamage(me, target, dmg, d.damageType, echo);
            if (dmg <= 0f) { Tell(s, $"{Cap(Det(target))} resists your {d.displayName}.", ChatKind.Combat); target.Npc?.AddHate(me, 2f); return 0; }
            int taken = target.ReceiveDamage(me, Mathf.Max(1, Mathf.RoundToInt(dmg)), d.damageType);
            string partial = d.damageType != DamageType.Physical && dmg < before * 0.6f ? " (partly resisted)" : "";
            Tell(s, $"{what} {(crit ? "crits" : "hits")} {Det(target)} for {taken}{partial}.", ChatKind.Combat);
            return taken;
        }

        /// <summary>A control effect lands, lands at half duration, or is resisted; immunities first.</summary>
        bool Control(Session s, Combatant me, Combatant target, AbilityDef d, string effect, float seconds, string verb)
        {
            if (GregInterrupt(s, target, d)) return true;
            if (DungeonInterrupt(s, target, d)) return true;
            EnemyDef def = target.Npc != null ? target.Npc.Def : null;
            bool immune = def != null && (effect == EffectIds.Stun && def.immuneStun || effect == EffectIds.Root && def.immuneRoot || effect == EffectIds.Slow && def.immuneSlow);
            if (immune) { Tell(s, $"{Cap(Det(target))} is immune to being {verb}.", ChatKind.Combat); return false; }
            ResistResult r = CombatRules.CheckResist(me, target, d.damageType == DamageType.Physical ? DamageType.Shock : d.damageType, false);
            if (r == ResistResult.Resisted) { Tell(s, $"{Cap(Det(target))} shrugs it off.", ChatKind.Combat); target.Npc?.AddHate(me, 2f); return false; }
            if (r == ResistResult.Partial) seconds *= 0.5f;
            target.Fx.Add(effect, effect == EffectIds.Root ? seconds : 1f, seconds, me.NetworkObject.ObjectId);
            Tell(s, $"{Cap(Det(target))} is {verb} for {seconds:0.#} s{(r == ResistResult.Partial ? " (partly resisted)" : "")}.", ChatKind.Combat);
            return true;
        }

        void TellNear(Vector3 p, float radius, string text, Session except = null)
        {
            foreach (Session o in Playing)
                if (o != except && (o.Player.transform.position - p).sqrMagnitude < radius * radius) Tell(o, text, ChatKind.Combat);
        }

        // ---- Dialog ----

        /// <summary>Send a dialog: the talker's id and name, the text, and options as id/label pairs.</summary>
        public void Dialog(Session s, Talker t, string text, params (string id, string label)[] options)
        {
            var sb = new StringBuilder(text);
            AppendOptions(s, t.id, sb, options);
            s.Actions.TargetDialog(s.Conn, $"{t.id}|{t.displayName}", sb.ToString());
        }

        void Say(Session s, Talker t, string text) => Dialog(s, t, text, ("back", "Back"), ("bye", "Goodbye."));

        public void TalkTo(Session s, Talker t)
        {
            if (DungeonTalk(s, t) || EstateTalk(s, t)) return;
            if (t.id == RuthId && RuthWelcomeTalk(s, t)) return;
            var text = new StringBuilder(Greeting(s, t));
            var options = new List<(string, string)>();
            WorkOpen(s, t, options);
            TalkOpenMore(s, t, text, options);
            // The replies anyone can always give.
            PeopleOpen(s, t, text, options);
            if (t.role == "Waking") options.Add(("ask:calm", "Easy. You're all right. Breathe."));
            else if (t.id == RuthId) RuthOptions(s, options);
            else
            {
                options.Add(("ask:who", "Who are you?"));
                options.Add(("ask:place", "What is this place?"));
                options.Add(("ask:advice", "What should I be doing?"));
            }
            if (Flag(s, "note:read") != null && Answers.ContainsKey(t.id + ":captain")) options.Add(("ask:captain", "Do you know of a captain?"));
            options.Add(("bye", "Goodbye."));
            Dialog(s, t, text.ToString(), options.ToArray());
        }

        string Greeting(Session s, Talker t)
        {
            string g = TalkGreeting(s, t);
            if (!string.IsNullOrEmpty(g)) return g;
            return t.id switch
            {
                "builder" => $"{t.displayName} doesn't stop working while she talks. \"Another one up from the shore? Sit by the fire later. First: can you lift? Can you dig? Then you can build. Walls keep things out, and out there there's a lot of out.\"",
                "tinkerer" => $"{t.displayName} has a coil of something copper half wound around one hand. \"You're new. You've got that look, like the sky owes you an explanation. It doesn't. But the eels have current in them, and current is a start.\"",
                _ => $"{t.displayName} looks at you.",
            };
        }

        public void DialogChoice(PlayerActions a, string talker, string option)
        {
            Session s = SessionOf(a);
            if (s == null || option == null) return;
            if (option.StartsWith("~")) option = option.Substring(1);   // an older client sends the asked mark back
            NoteAsked(s, talker, option);
            if (StoneChoice(s, talker ?? "", option)) return;
            if (NoteChoice(s, talker ?? "", option)) return;
            if (CrawlChoice(s, talker ?? "", option)) return;
            if (CompanionChoice(s, talker ?? "", option)) return;
            if (NpcChoice(s, talker, option)) return;
            Talker t = Talker.Find(talker);
            if (t == null || !NearTalker(s, t)) return;
            if (option == "bye") return;
            if (DungeonChoice(s, t, option) || EstateChoice(s, t, option)) return;
            if (option.StartsWith("ask:"))
            {
                if (option == "ask:captain") AskedAboutCaptain(s);
                Say(s, t, Answer(t, option.Substring(4)));
                return;
            }
            if (WorkChoice(s, t, option)) return;
            if (TalkChoiceMore(s, t, option)) return;
            if (PeopleChoice(s, t, option)) return;
            if (RuthChoice(s, t, option)) return;
            TalkTo(s, t);
        }

        /// <summary>What each person says to the standing questions (who, place, advice; calm for the newly woken).</summary>
        static string Answer(Talker t, string about)
        {
            if (about == "calm")
                return $"{t.displayName} looks at you properly for the first time. \"Am I? Are you?\" A long breath. \"The woman by the stone says there's a village, up the river. I'll go when my legs remember how.\"";
            if (about == "long" && IsGreeter(t)) return "\"Since the stone.\"";
            if (Answers.TryGetValue(t.id + ":" + about, out string said)) return said;
            return about switch
            {
                "who" => $"\"{t.displayName}. I woke on the bank like everyone else.\"",
                "place" => "\"The river. That's all anyone calls it.\"",
                _ => "\"Stay near the stone until you've got something to hit things with.\"",
            };
        }

        void InteractTalk(Session s, Talker t)
        {
            if (s.Vitals.Dead.Value) return;
            TalkTo(s, t);
        }

        // ---- State ----

        public void SendState(PlayerActions a) => SendState(SessionOf(a));

        public void SendState(Session s)
        {
            if (s == null || s.Actions == null || s.Character == null) return;
            var v = new PlayerView();
            if (HasClass(s)) v.ranks.Add(new PlayerView.Rank { expertise = s.Character.Expertise, rank = RankOf(s, s.Character.Expertise) });
            v.expertisePoints = 0;
            v.hotbar = Hotbar(s);
            v.abilities = KnownAbilities(s).Select(d => d.id).ToList();
            v.build = PlayerView.Build;
            v.party = GroupOf(s).Where(m => m != s).Select(m => m.Name).ToList();
            FillViewCompanions(s, v);
            FillViewMap(s, v);
            FillViewRecall(s, v);
            v.magic = Flag(s, "magic") ?? "";
            FillViewMore(s, v);
            s.Actions.TargetState(s.Conn, v.ToBytes());
        }
    }
}
