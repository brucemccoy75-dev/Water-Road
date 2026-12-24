using System;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using WaterRoad.Data;
using WaterRoad.World;

namespace WaterRoad.Combat
{
    /// <summary>What a character fights with: the weapon in hand (or bare hands) and its defences.</summary>
    [Serializable]
    public struct CombatGear
    {
        public string WeaponName;
        public int Min, Max;
        public float Delay;
        public float Range;            // melee about 2.8 m; bows 25 m
        public bool Ranged;
        public DamageType Type;
        public int Armour;
        public float Block;            // shield block chance
        public bool Parry;             // holding a melee weapon
        public int ResistShock, ResistFire, ResistPoison, ResistNanite;
        // Dual Wield (Bruce 12-15): a weapon in the off hand, on its own timer. OffMax 0 = none.
        public string OffName;
        public int OffMin, OffMax;
        public float OffDelay;          // already 20% slower than the weapon's own
        public DamageType OffType;
        public float OffScale;          // its share of a normal hit: 0.5, plus DEX (CombatRules.OffhandScale)

        public bool DualWielding => OffMax > 0 && !Ranged;

        public static CombatGear BareHands => new CombatGear { WeaponName = "bare hands", Min = 3, Max = 7, Delay = 2.4f, Range = 2.8f };

        public int Resist(DamageType t) => t switch
        {
            DamageType.Shock => ResistShock,
            DamageType.Fire => ResistFire,
            DamageType.Poison => ResistPoison,
            DamageType.Nanite => ResistNanite,
            _ => 0,
        };
    }

    /// <summary>
    /// Anything that fights, player or NPC, under the same rules: a target, auto-attack at the
    /// weapon's speed, and damage taken through armour, resists and buffs. Server-side numbers;
    /// the target and the attack toggle are synced so every client can draw them.
    /// </summary>
    public sealed class Combatant : NetworkBehaviour
    {
        public readonly SyncVar<NetworkObject> Target = new SyncVar<NetworkObject>();
        public readonly SyncVar<bool> Attacking = new SyncVar<bool>();

        public PlayerCharacter Pc { get; private set; }
        public Npc Npc { get; private set; }
        public Vitals Vitals { get; private set; }
        public StatusEffects Fx { get; private set; }

        /// <summary>Server: set by the item system (players) or the enemy def (NPCs).</summary>
        public CombatGear Gear = CombatGear.BareHands;

        /// <summary>Server: fired after every hit this combatant lands (amount, defender).</summary>
        public event Action<int, Combatant> DealtDamage;

        float nextSwing, nextOffSwing;
        float lastOutOfRangeWarn;

        public bool IsPlayer => Pc != null;
        public int Level => Pc != null ? Pc.Level.Value : Npc != null ? Npc.Level.Value : 1;
        public Stats Stats => Pc != null ? Pc.Effective() : Npc != null ? Npc.Stats : Stats.All(10);
        public string DisplayName => Pc != null ? Pc.CharacterName.Value : Npc != null ? Npc.DisplayName : name;
        public bool Alive => Vitals != null && !Vitals.Dead.Value;
        public float Radius => Npc != null ? Npc.Radius : 0.35f;

        private void Awake()
        {
            Pc = GetComponent<PlayerCharacter>();
            Npc = GetComponent<Npc>();
            Vitals = GetComponent<Vitals>();
            Fx = GetComponent<StatusEffects>();
        }

        public Combatant TargetCombatant => Target.Value != null ? Target.Value.GetComponent<Combatant>() : null;

        public float DistanceTo(Combatant other)
        {
            Vector3 d = other.transform.position - transform.position;
            d.y *= 0.5f;    // height counts half: a boar below a player on a bank is still in reach
            return Mathf.Max(0f, d.magnitude - other.Radius - Radius + 0.7f);
        }

        public bool InReach(Combatant other, float range) => DistanceTo(other) <= range;

        static readonly RaycastHit[] sightHits = new RaycastHit[24];

        /// <summary>
        /// Line of sight for spells and ranged attacks: walls, buildings, rocks, trees and terrain block it;
        /// people and creatures don't. Eye to the target's chest or head, so a low wall doesn't block a plain view.
        /// </summary>
        public static bool Sees(Combatant a, Combatant b)
        {
            if (a == null || b == null) return false;
            Vector3 eye = a.transform.position + Vector3.up * 1.5f;
            Vector3 bp = b.transform.position;
            return Clear(eye, bp + Vector3.up * 0.8f) || Clear(eye, bp + Vector3.up * 1.6f);
        }

        /// <summary>Server: is there a wall between two who are close enough to touch? Asked only inside the Reborn house and its
        /// maze, where the next room or path is an arm's length away: a blade or a claw must not go through.</summary>
        public static bool WallBetween(Combatant a, Combatant b) =>
            a != null && b != null && (Walled(a.transform.position) || Walled(b.transform.position)) && !Sees(a, b);

        static bool Walled(Vector3 p) => World.DungeonLayout.Inside(p) || World.EstateLayout.InMaze(p);

        static bool Clear(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 0.05f) return true;
            int n = Physics.RaycastNonAlloc(from, d / len, sightHits, len, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = sightHits[i].collider;
                if (c == null || c.GetComponentInParent<Combatant>() != null || c.GetComponent<SightThrough>() != null) continue;
                return false;
            }
            return true;
        }

        /// <summary>Is either side inside a monolith safe zone (no attacks into or out of it)?</summary>
        public static bool SafeBetween(Combatant a, Combatant b) =>
            (a.IsPlayer && Monolith.InSafeZone(a.transform.position)) || (b.IsPlayer && Monolith.InSafeZone(b.transform.position));

        [Server]
        public void SetTarget(Combatant c)
        {
            Target.Value = c != null ? c.NetworkObject : null;
            if (c == null) Attacking.Value = false;
        }

        /// <summary>Server: weapon delay with haste/slow effects (Warden's phase 3 is 25% faster).</summary>
        public float SwingDelay()
        {
            float d = Gear.Delay;
            float haste = Fx != null ? Fx.Magnitude("haste") : 0f;
            return Mathf.Max(0.6f, d / (1f + haste));
        }

        private void Update()
        {
            if (!IsServerInitialized || !Attacking.Value || !Alive) return;
            if (Fx != null && (Fx.Stunned || Fx.Has(EffectIds.Returning))) return;
            Combatant t = TargetCombatant;
            if (t == null || !t.Alive) { Attacking.Value = false; return; }
            bool mainDue = Time.time >= nextSwing;
            bool offDue = Gear.DualWielding && Time.time >= nextOffSwing;
            if (!mainDue && !offDue) return;
            float range = Gear.Ranged ? Gear.Range : Gear.Range;
            if (!InReach(t, range))
            {
                if (IsPlayer && Time.time - lastOutOfRangeWarn > 3f)
                {
                    lastOutOfRangeWarn = Time.time;
                    CombatEvents.Tell?.Invoke(this, "Your target is out of reach.");
                }
                return;
            }
            if (Gear.Ranged ? !Sees(this, t) : WallBetween(this, t))
            {
                if (IsPlayer && Time.time - lastOutOfRangeWarn > 3f)
                {
                    lastOutOfRangeWarn = Time.time;
                    CombatEvents.Tell?.Invoke(this, "You can't see your target.");
                }
                return;
            }
            if (SafeBetween(this, t))
            {
                if (IsPlayer && Time.time - lastOutOfRangeWarn > 3f)
                {
                    lastOutOfRangeWarn = Time.time;
                    CombatEvents.Tell?.Invoke(this, "The monolith's calm holds: no fighting across its safe zone.");
                }
                return;
            }
            if (mainDue)
            {
                nextSwing = Time.time + SwingDelay();
                Strike(t, Gear.Ranged ? BlowKind.Shot : Gear.Parry ? BlowKind.Weapon : BlowKind.Bare, offDue ? BlowHand.Both : BlowHand.Main, () => CombatRules.Swing(this, t));
            }
            if (offDue && t.Alive)
            {
                nextOffSwing = Time.time + OffSwingDelay();
                Strike(t, BlowKind.Weapon, mainDue ? BlowHand.Second : BlowHand.Off, () => CombatRules.Swing(this, t, true));
            }
        }

        /// <summary>Server: settle one blow at a target now, and tell every client what it was, so that they can play the
        /// swing and show the damage when the weapon arrives (Combat/Blows.cs). settle deals it and returns the outcome.</summary>
        [Server]
        public void Strike(Combatant t, BlowKind kind, BlowHand hand, Func<string> settle)
        {
            Vitals v = t.Vitals;
            NetworkObject who = t.NetworkObject;
            v.BlowFrom = gameObject;
            v.BlowTaken = 0;
            string outcome;
            int taken;
            try { outcome = settle(); }
            finally { taken = v.BlowTaken; v.BlowFrom = null; }
            RpcBlow(who, (byte)kind, (byte)hand, (byte)Blows.Outcome(outcome), taken);
        }

        /// <summary>Server: the off-hand weapon's delay with haste/slow effects.</summary>
        public float OffSwingDelay()
        {
            float haste = Fx != null ? Fx.Magnitude("haste") : 0f;
            return Mathf.Max(0.6f, Gear.OffDelay / (1f + haste));
        }

        /// <summary>Every client: a blow and how it came out. The body shows the swing now and its end when it lands.</summary>
        [ObserversRpc]
        void RpcBlow(NetworkObject target, byte kind, byte hand, byte outcome, int taken)
        {
            if (NetworkBootstrap.IsHeadless) return;
            Blows.Show(this, target != null ? target.GetComponent<Combatant>() : null, (BlowKind)kind, (BlowHand)hand, (BlowOutcome)outcome, taken);
        }

        /// <summary>Server: start the swing clock fresh (so the first swing after engaging is not instant spam).</summary>
        [Server]
        public void Engage(Combatant t)
        {
            SetTarget(t);
            Attacking.Value = true;
            nextSwing = Mathf.Max(nextSwing, Time.time + 0.4f);
            // The off hand comes in half a beat after the main hand, so the two don't land together.
            if (Gear.DualWielding) nextOffSwing = Mathf.Max(nextOffSwing, nextSwing + 0.5f * Gear.OffDelay);
            if (Npc != null && t != null && t.IsPlayer) t.AttackedBy(this);
        }

        /// <summary>Server, on a player: an enemy just came at them. It becomes their target at once (Bruce 12-14),
        /// unless they are already in a fight with something else (auto-attacking a living target, or targeting
        /// one that is fighting).</summary>
        [Server]
        public void AttackedBy(Combatant enemy)
        {
            if (!Alive || enemy == null || !enemy.Alive) return;
            Combatant cur = TargetCombatant;
            if (cur != enemy)
            {
                bool busy = cur != null && cur.Alive && (Attacking.Value || (cur.Npc != null && cur.Npc.Mind == WaterRoad.Npc.State.Engaged));
                if (!busy) SetTarget(enemy);
            }
            // Options > Combat, "start attacking when something attacks me" (Bruce 12-14).
            if (TargetCombatant == enemy && !Attacking.Value && WantsAutoAttackWhenHit != null && WantsAutoAttackWhenHit(this))
            {
                Attacking.Value = true;
                nextSwing = Mathf.Max(nextSwing, Time.time + 0.4f);
                if (Gear.DualWielding) nextOffSwing = Mathf.Max(nextOffSwing, nextSwing + 0.5f * Gear.OffDelay);
            }
        }

        /// <summary>Set by the server: does this player want to swing back at once when attacked?</summary>
        public static System.Func<Combatant, bool> WantsAutoAttackWhenHit;

        /// <summary>Set by the server: the last word on a hit (target, attacker, damage, type), 0 to block it (Ruth's tutorial boar).</summary>
        public static System.Func<Combatant, Combatant, int, DamageType, int> Adjust;

        /// <summary>
        /// Server: take damage of a type from an attacker. Applies the Era trait, buffs, armour has
        /// already been applied by the caller for weapon hits. Returns the damage taken.
        /// </summary>
        [Server]
        public int ReceiveDamage(Combatant attacker, int amount, DamageType type, bool hateMultiplier = true)
        {
            if (!Alive || amount <= 0) return 0;
            if (Fx != null && Fx.Has(EffectIds.Returning)) return 0;   // leashing NPCs are immune
            float f = 1f;
            if (Pc != null && type == DamageType.Physical && Pc.Era.Value == "stone_age") f *= 0.9f;   // Thick Hide
            if (Fx != null)
            {
                if (Fx.Has(EffectIds.Brace)) f *= 0.7f;
                f *= 1f + Fx.Magnitude("vulnerable");
            }
            int dmg = Mathf.Max(1, Mathf.RoundToInt(amount * f));
            if (Adjust != null) { dmg = Adjust(this, attacker, dmg, type); if (dmg <= 0) return 0; }
            int taken = Vitals.TakeDamage(dmg, attacker != null ? attacker.gameObject : null);
            if (attacker != null)
            {
                attacker.DealtDamage?.Invoke(taken, this);
                if (attacker.Vitals != null) attacker.Vitals.MarkCombat();
                if (Npc != null) Npc.AddHate(attacker, taken * (hateMultiplier ? 1f : 0f));
                // Readying is interrupted by a failed CON check when hit.
                CombatEvents.Hit?.Invoke(this, attacker, taken);
            }
            return taken;
        }
    }

    /// <summary>Server-side hooks the GameServer fills in (messages to players, interrupts).</summary>
    public static class CombatEvents
    {
        public static Action<Combatant, string> Tell;                  // to a player combatant
        public static Action<Combatant, Combatant, int> Hit;            // defender, attacker, damage
        public static Action<Combatant, Combatant, string, int> Swung;  // attacker, defender, outcome, damage
    }
}
