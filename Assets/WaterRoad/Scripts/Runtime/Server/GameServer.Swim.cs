using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WaterRoad.Net;
using WaterRoad.World;

namespace WaterRoad.Server
{
    /// <summary>
    /// Drowning (Bruce 12-14): a swimmer with no stamina left loses about a tenth of their health a
    /// second, so the water kills in about 10 s. The client says when it starts and stops (it owns
    /// movement and stamina, PlayerMotor.Swim.cs); the server only believes it while the player
    /// really is in deep water, and stops on death, respawn and logout.
    /// </summary>
    public sealed partial class GameServer
    {
        public const float DrownShare = 0.1f;   // of max health, a second
        readonly HashSet<Session> drowning = new HashSet<Session>();
        float nextDrownTick;

        public void SetDrowning(PlayerActions a, bool on)
        {
            Session s = SessionOf(a);
            if (s == null) return;
            if (on && !drowning.Contains(s) && !s.Vitals.Dead.Value)
            {
                drowning.Add(s);
                Tell(s, "Your arms are lead. The water closes over your head.", ChatKind.Combat);
            }
            else if (!on) drowning.Remove(s);
        }

        void DrownTick()
        {
            if (drowning.Count == 0 || Time.time < nextDrownTick) return;
            nextDrownTick = Time.time + 1f;
            foreach (Session s in drowning.ToList())
            {
                if (s.Player == null || s.Vitals == null || s.Vitals.Dead.Value) { drowning.Remove(s); continue; }
                Vector3 p = s.Player.transform.position;
                // Believe it only in deep water (the flag stays until the client clears it, so a moment in the
                // shallows just skips a tick).
                if (Water.Depth(p) < 0.7f || p.y > WorldLayout.WaterLevel - 0.5f) continue;
                int dmg = Mathf.Max(1, Mathf.CeilToInt(s.Vitals.MaxHealth.Value * DrownShare));
                lastDeathCause[s] = "the river";
                s.Vitals.TakeDamage(dmg, null);
                if (s.Vitals.Dead.Value) drowning.Remove(s);
            }
        }
    }
}
