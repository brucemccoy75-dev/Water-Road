using System;
using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace WaterRoad.Combat
{
    /// <summary>One running effect, as synced to every client (icons and timers).</summary>
    public struct EffectState
    {
        public string Id;
        public float Magnitude;
        public uint EndTick;      // server tick it runs out on; 0 = until removed
        public int CasterId;      // NetworkObject id of whoever applied it (-1 = the world)
    }

    /// <summary>
    /// Buffs, debuffs and control effects on a player or NPC. The server adds and expires them;
    /// clients read the list for the effect bar. Rules from the design doc: the same effect from
    /// the same caster refreshes; the same effect from two casters does not stack (strongest
    /// wins), except damage over time; no cleansing.
    /// </summary>
    public sealed class StatusEffects : NetworkBehaviour
    {
        public readonly SyncList<EffectState> Effects = new SyncList<EffectState>();

        /// <summary>Server: fired when an effect is added, refreshed or removed.</summary>
        public event Action Changed;

        public bool Has(string id)
        {
            for (int i = 0; i < Effects.Count; i++) if (Effects[i].Id == id) return true;
            return false;
        }

        public float Magnitude(string id)
        {
            float best = 0f;
            for (int i = 0; i < Effects.Count; i++)
                if (Effects[i].Id == id && Mathf.Abs(Effects[i].Magnitude) > Mathf.Abs(best)) best = Effects[i].Magnitude;
            return best;
        }

        /// <summary>Seconds left on an effect as seen locally (server or client); -1 if it does not expire.</summary>
        public float Remaining(EffectState e)
        {
            if (e.EndTick == 0) return -1f;
            uint now = TimeManager != null ? TimeManager.Tick : 0;
            return e.EndTick > now ? (float)TimeManager.TicksToTime(e.EndTick - now) : 0f;
        }

        public float Remaining(string id)
        {
            for (int i = 0; i < Effects.Count; i++) if (Effects[i].Id == id) return Remaining(Effects[i]);
            return 0f;
        }

        public bool Stunned => Has(EffectIds.Stun);
        public bool Rooted => Has(EffectIds.Root) || Stunned;

        /// <summary>
        /// Server: apply an effect. stacking: an existing one from the same caster is refreshed;
        /// one from another caster is replaced if the new magnitude is at least as strong.
        /// Returns the state stored.
        /// </summary>
        [Server]
        public void Add(string id, float magnitude, float seconds, int casterId = -1, bool stacksAcrossCasters = false)
        {
            uint end = seconds > 0 ? TimeManager.Tick + TimeManager.TimeToTicks(seconds) : 0;
            var e = new EffectState { Id = id, Magnitude = magnitude, EndTick = end, CasterId = casterId };
            for (int i = 0; i < Effects.Count; i++)
            {
                EffectState cur = Effects[i];
                if (cur.Id != id) continue;
                if (cur.CasterId == casterId || !stacksAcrossCasters)
                {
                    if (cur.CasterId != casterId && Mathf.Abs(cur.Magnitude) > Mathf.Abs(magnitude)) return; // strongest wins
                    Effects[i] = e;
                    Changed?.Invoke();
                    return;
                }
            }
            Effects.Add(e);
            Changed?.Invoke();
        }

        [Server]
        public void Remove(string id)
        {
            bool any = false;
            for (int i = Effects.Count - 1; i >= 0; i--)
                if (Effects[i].Id == id) { Effects.RemoveAt(i); any = true; }
            if (any) Changed?.Invoke();
        }

        [Server]
        public void RemoveFrom(int casterId)
        {
            bool any = false;
            for (int i = Effects.Count - 1; i >= 0; i--)
                if (Effects[i].CasterId == casterId) { Effects.RemoveAt(i); any = true; }
            if (any) Changed?.Invoke();
        }

        [Server]
        public void ClearAll(Predicate<EffectState> keep = null)
        {
            bool any = false;
            for (int i = Effects.Count - 1; i >= 0; i--)
                if (keep == null || !keep(Effects[i])) { Effects.RemoveAt(i); any = true; }
            if (any) Changed?.Invoke();
        }

        private void Update()
        {
            if (!IsServerInitialized) return;
            uint now = TimeManager.Tick;
            bool any = false;
            for (int i = Effects.Count - 1; i >= 0; i--)
            {
                if (Effects[i].EndTick != 0 && Effects[i].EndTick <= now) { Effects.RemoveAt(i); any = true; }
            }
            if (any) Changed?.Invoke();
        }

        public IEnumerable<EffectState> All()
        {
            for (int i = 0; i < Effects.Count; i++) yield return Effects[i];
        }
    }

    /// <summary>Effect ids, display names and whether they are good for the one carrying them.</summary>
    public static class EffectIds
    {
        public const string Rebirth = "rebirth";
        public const string RationXp = "ration_xp";
        public const string RationSpeed = "ration_speed";
        public const string RationRecovery = "ration_recovery";
        public const string Stun = "stun";
        public const string Root = "root";
        public const string Slow = "slow";
        public const string Brace = "brace";
        public const string Warcry = "warcry";
        public const string Howl = "howl";
        public const string Fortify = "fortify";
        public const string Lamp = "lamp";
        public const string ChargeSkin = "charge_skin";
        public const string Electrified = "electrified";   // Electrify's building current (the ticks run on the server)   // magnitude = shock damage back per melee hit taken
        public const string Mend = "mend";
        public const string Taunted = "taunted";
        public const string Returning = "returning";
        public const string Sight = "sight";
        public const string NightSight = "night_sight";
        public const string Readying = "readying";
        public const string WindupBeam = "windup_beam";
        public const string WindupRecall = "windup_recall";
        // Greg's stores (bandit loot, 12-14): small buffs for ten minutes, one of each kind at a time.
        public const string FoodAttack = "food_attack";
        public const string FoodDefence = "food_defence";
        public const string FoodSpeed = "food_speed";
        public const string FoodRecovery = "food_recovery";

        public static string Name(string id) => id switch
        {
            Rebirth => "Rebirth Sickness",
            RationXp => "XP ration",
            RationSpeed => "Speed ration",
            RationRecovery => "Recovery ration",
            Stun => "Stunned",
            Root => "Rooted",
            Slow => "Slowed",
            Brace => "Brace",
            Warcry => "Warcry",
            Howl => "Pack Howl",
            Fortify => "Fortify",
            Lamp => "Lamp of Clarity",
            ChargeSkin => "Charge Skin",
            Electrified => "Electrified",
            Mend => "Mend",
            Taunted => "Taunted",
            Returning => "Returning home",
            Sight => "Sight of the Makers",
            NightSight => "Night sight",
            WindupBeam => "READYING THE CREED",
            WindupRecall => "DOWN: STRIKE HIS STONE",
            FoodAttack => "Well fed",
            FoodDefence => "Hard biscuit",
            FoodSpeed => "Coffee",
            FoodRecovery => "Small beer",
            _ => id,
        };

        public static bool IsHarmful(string id) => id is Rebirth or Stun or Root or Slow or Taunted or Electrified;
    }
}
