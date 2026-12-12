using System.Collections.Generic;
using FishNet.Object;
using UnityEngine;
using WaterRoad.Combat;

namespace WaterRoad.World
{
    /// <summary>
    /// Something an ability puts in the world for a while: Quick Wall's barricade, the Lamp of
    /// Clarity. The server despawns it when its time is up; a lamp also keeps its aura on allies.
    /// </summary>
    public sealed class Placed : NetworkBehaviour
    {
        public enum Kind { Barricade, Lamp, Shelter }
        public Kind kind;
        public float lifetime = 10f;
        public float auraRadius = 8f;
        public float auraMagnitude = 1f;

        float dieAt, nextPulse;
        public static readonly List<Placed> All = new List<Placed>();

        public override void OnStartServer()
        {
            base.OnStartServer();
            dieAt = Time.time + lifetime;
            All.Add(this);
        }

        public override void OnStopServer()
        {
            base.OnStopServer();
            All.Remove(this);
        }

        private void Update()
        {
            if (kind == Kind.Lamp && !NetworkBootstrap.IsHeadless)
            {
                var l = GetComponentInChildren<Light>();
                if (l != null) l.intensity = 2.2f + Mathf.Sin(Time.time * 7f) * 0.25f + (Random.value < 0.03f ? -1f : 0f);
            }
            if (!IsServerInitialized) return;
            if (Time.time >= dieAt) { Despawn(); return; }
            if (kind == Kind.Lamp && Time.time >= nextPulse)
            {
                nextPulse = Time.time + 1f;
                foreach (PlayerCharacter pc in FindObjectsByType<PlayerCharacter>())
                {
                    if ((pc.transform.position - transform.position).sqrMagnitude > auraRadius * auraRadius) continue;
                    var fx = pc.GetComponent<StatusEffects>();
                    if (fx != null && pc.Vitals != null && !pc.Vitals.Dead.Value) fx.Add(EffectIds.Lamp, auraMagnitude, 1.6f);
                }
            }
        }

        /// <summary>Under a lean-to (sitting there rests like a monolith)?</summary>
        public static bool InShelter(Vector3 p)
        {
            foreach (Placed pl in All)
                if (pl != null && pl.kind == Kind.Shelter && (pl.transform.position - p).sqrMagnitude < 3.2f * 3.2f) return true;
            return false;
        }

        /// <summary>Is a point inside a lamp's light (reveals hidden things)?</summary>
        public static bool InLampLight(Vector3 p)
        {
            foreach (Placed pl in All)
                if (pl != null && pl.kind == Kind.Lamp && (pl.transform.position - p).sqrMagnitude < pl.auraRadius * pl.auraRadius) return true;
            return false;
        }
    }
}
