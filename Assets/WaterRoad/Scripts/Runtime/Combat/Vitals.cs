using System;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace WaterRoad.Combat
{
    /// <summary>
    /// Health and Energy for anything that can fight: players and NPCs alike (the design doc's
    /// "NPCs use exactly the same rules"). The server owns every number; clients only read.
    /// Regeneration: slow in combat, faster out of combat, faster again near a monolith;
    /// sitting triples it (and, for players in combat, triples the hate they draw).
    /// </summary>
    public sealed class Vitals : NetworkBehaviour
    {
        public readonly SyncVar<int> Health = new SyncVar<int>(100);
        public readonly SyncVar<int> MaxHealth = new SyncVar<int>(100);
        public readonly SyncVar<int> Energy = new SyncVar<int>(100);
        public readonly SyncVar<int> MaxEnergy = new SyncVar<int>(100);
        public readonly SyncVar<bool> Dead = new SyncVar<bool>();
        public readonly SyncVar<bool> Sitting = new SyncVar<bool>();
        public readonly SyncVar<bool> InCombat = new SyncVar<bool>();

        // Regeneration rates as a share of the max pool per second (design doc: a fair white
        // fight ends near half health, then about 20 s of sitting).
        public const float RegenOutOfCombat = 0.0085f;
        public const float RegenInCombat = 0.0015f;
        public const float RegenAtMonolith = 0.05f;
        public const float EnergyOutOfCombat = 0.02f;
        public const float EnergyInCombat = 0.006f;
        public const float SitMultiplier = 3f;
        public const float CombatTimeout = 6f;

        /// <summary>Server: raised once when health reaches 0. Arg: who dealt the blow (may be null).</summary>
        public event Action<Vitals, GameObject> OnDied;

        /// <summary>Server: forget every OnDied listener. Player bodies are pooled: a reused body must not keep
        /// telling the last session about its deaths.</summary>
        public void ClearDiedListeners() => OnDied = null;
        /// <summary>Server: raised on every hit taken. Args: amount, source.</summary>
        public event Action<int, GameObject> OnDamaged;

        /// <summary>Client: a hit or a heal on this body, for floating combat text. Args: who, change (negative = damage), source (may be null).</summary>
        public static event Action<Vitals, int, NetworkObject> ClientHealthPop;

        /// <summary>Server to clients: one hit or heal, with who did it, so each client can colour the number for itself.
        /// Regeneration ticks don't send one.</summary>
        [ObserversRpc]
        void RpcHealthPop(int change, NetworkObject source) => ClientHealthPop?.Invoke(this, change, source);

        /// <summary>Client: a blow's number, raised when the weapon arrives (Combat/Blows.cs).</summary>
        internal static void Pop(Vitals v, int change, NetworkObject source) => ClientHealthPop?.Invoke(v, change, source);

        // ---- Client: what has been seen to happen (12-24) ----
        // The server settles a blow as the swing starts; the weapon arrives a third of a second later. Until it does,
        // bars, flashes and bodies go by these: the damage of blows still in the air is held back.

        int holds, held, holdCap;
        public int ShownHealth => holds > 0 ? Mathf.Min(Health.Value + held, holdCap) : Health.Value;
        public float ShownFraction => MaxHealth.Value > 0 ? (float)ShownHealth / MaxHealth.Value : 0f;
        /// <summary>Dead, and the blow that did it has landed.</summary>
        public bool ShownDead => Dead.Value && holds == 0;

        internal void Hold(int damage)
        {
            if (holds++ == 0) { held = 0; holdCap = Health.Value; }
            held += damage;
        }

        internal void Release(int damage)
        {
            if (holds <= 0) return;
            holds--;
            held = holds == 0 ? 0 : Mathf.Max(0, held - damage);
        }

        public override void OnStopClient()
        {
            base.OnStopClient();
            holds = held = 0;   // bodies are pooled
        }

        /// <summary>Server, while a blow is being settled (Combatant.Strike): what this source does goes into BlowTaken
        /// and travels with the blow, instead of sending its own number.</summary>
        [System.NonSerialized] public GameObject BlowFrom;
        [System.NonSerialized] public int BlowTaken;

        /// <summary>Every client: this body just woke at a stone (a player's respawn, a faction's dead coming back):
        /// the arrival flight's download plays on it (World/Fx/StoneWakeFx).</summary>
        [ObserversRpc]
        public void RpcStoneWake()
        {
            if (NetworkBootstrap.IsHeadless) return;
            PlayerCharacter pc = GetComponent<PlayerCharacter>();
            WaterRoad.World.StoneWakeFx.Play(transform, pc != null && pc == PlayerCharacter.Local);
        }

        /// <summary>Every client: the rare cyan sweeps take this corpse away (World/Fx/CorpseSweepFx); seed keeps them alike.</summary>
        [ObserversRpc]
        public void RpcCorpseSweep(int seed)
        {
            if (NetworkBootstrap.IsHeadless) return;
            WaterRoad.World.CorpseSweepFx.Play(transform, seed);
        }

        float healthCarry, energyCarry;
        float lastCombatTime = -999f;

        public bool IsAlive => !Dead.Value;
        public float HealthFraction => MaxHealth.Value > 0 ? (float)Health.Value / MaxHealth.Value : 0f;

        [Server]
        public void SetPools(int maxHealth, int maxEnergy, bool fill)
        {
            MaxHealth.Value = Mathf.Max(1, maxHealth);
            MaxEnergy.Value = Mathf.Max(0, maxEnergy);
            if (fill)
            {
                Health.Value = MaxHealth.Value;
                Energy.Value = MaxEnergy.Value;
            }
            else
            {
                Health.Value = Mathf.Min(Health.Value, MaxHealth.Value);
                Energy.Value = Mathf.Min(Energy.Value, MaxEnergy.Value);
            }
        }

        [Server]
        public void MarkCombat()
        {
            lastCombatTime = Time.time;
            if (!InCombat.Value) InCombat.Value = true;
        }

        /// <summary>Server: deal damage. Returns the damage actually taken.</summary>
        /// <summary>Server, testing: /god. Nothing hurts.</summary>
        [System.NonSerialized] public bool God;
        /// <summary>Server: a cutscene is playing for them (GameServer.Scenes.cs): nothing hurts, notices or targets them.</summary>
        [System.NonSerialized] public bool Protected;
        /// <summary>Server: health never drops below this (0 = mortal). Greg, while his stone is his.</summary>
        [System.NonSerialized] public int Floor;

        [Server]
        public int TakeDamage(int amount, GameObject source)
        {
            if (Dead.Value || amount <= 0 || God || Protected) return 0;
            int taken = Mathf.Min(amount, Health.Value - Floor);
            if (taken <= 0) { MarkCombat(); return 0; }
            Health.Value -= taken;
            MarkCombat();
            if (Sitting.Value) Sitting.Value = false;
            OnDamaged?.Invoke(taken, source);
            if (BlowFrom != null && source == BlowFrom) BlowTaken += taken;
            else if (IsServerInitialized) RpcHealthPop(-taken, source != null ? source.GetComponentInParent<NetworkObject>() : null);
            if (Health.Value <= 0) Die(source);
            return taken;
        }

        [Server]
        public int Heal(int amount)
        {
            if (Dead.Value || amount <= 0) return 0;
            int healed = Mathf.Min(amount, MaxHealth.Value - Health.Value);
            Health.Value += healed;
            // Full refills (respawn, dev /heal, a leashing NPC resetting) are not healing anyone saw.
            if (healed > 0 && amount < 99999 && IsServerInitialized) RpcHealthPop(healed, null);
            return healed;
        }

        [Server]
        public bool SpendEnergy(int amount)
        {
            if (Energy.Value < amount) return false;
            Energy.Value -= amount;
            return true;
        }

        [Server]
        public void RestoreEnergy(int amount) => Energy.Value = Mathf.Min(MaxEnergy.Value, Energy.Value + Mathf.Max(0, amount));

        [Server]
        public void Die(GameObject killer)
        {
            if (Dead.Value) return;
            Health.Value = 0;
            Dead.Value = true;
            Sitting.Value = false;
            OnDied?.Invoke(this, killer);
        }

        [Server]
        public void Revive(float healthFraction = 1f)
        {
            Dead.Value = false;
            Health.Value = Mathf.Max(1, Mathf.RoundToInt(MaxHealth.Value * healthFraction));
            Energy.Value = MaxEnergy.Value;
            InCombat.Value = false;
            lastCombatTime = -999f;
        }

        [Server]
        public void SetSitting(bool sit)
        {
            if (Dead.Value) sit = false;
            Sitting.Value = sit;
        }

        StatusEffects fx;

        private void Update()
        {
            if (!IsServerInitialized || Dead.Value) return;

            if (InCombat.Value && Time.time - lastCombatTime > CombatTimeout) InCombat.Value = false;

            bool atMonolith = World.Monolith.InSafeZone(transform.position) || (Sitting.Value && (World.Placed.InShelter(transform.position) || World.RestFire.Near(transform.position)));
            float hRate = atMonolith ? RegenAtMonolith : InCombat.Value ? RegenInCombat : RegenOutOfCombat;
            float eRate = atMonolith ? RegenAtMonolith : InCombat.Value ? EnergyInCombat : EnergyOutOfCombat;
            if (Sitting.Value) { hRate *= SitMultiplier; eRate *= SitMultiplier; }
            if (fx == null) fx = GetComponent<StatusEffects>();
            if (fx != null)
            {
                float rec = fx.Magnitude(EffectIds.RationRecovery) + fx.Magnitude(EffectIds.FoodRecovery);   // Recovery ration: +50% health and energy regen; small beer +20%
                hRate *= 1f + rec; eRate *= 1f + rec;
                eRate *= 1f + fx.Magnitude(EffectIds.Lamp);           // Lamp of Clarity
            }

            if (Health.Value < MaxHealth.Value)
            {
                healthCarry += MaxHealth.Value * hRate * Time.deltaTime;
                int whole = (int)healthCarry;
                if (whole > 0) { healthCarry -= whole; Health.Value = Mathf.Min(MaxHealth.Value, Health.Value + whole); }
            }
            else healthCarry = 0;

            if (Energy.Value < MaxEnergy.Value)
            {
                energyCarry += MaxEnergy.Value * eRate * Time.deltaTime;
                int whole = (int)energyCarry;
                if (whole > 0) { energyCarry -= whole; Energy.Value = Mathf.Min(MaxEnergy.Value, Energy.Value + whole); }
            }
            else energyCarry = 0;
        }
    }
}
