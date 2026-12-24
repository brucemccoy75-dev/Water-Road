using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WaterRoad.Data;
using WaterRoad.Net;
using WaterRoad.World;

namespace WaterRoad.Server
{
    /// <summary>
    /// The recall stone (Bruce 12-23), part of the welcome kit: not a bag item but a button after hotbar slot 6. A
    /// click takes you to the stone you are bound to. Never in a fight, not for a minute after one, and not for a
    /// minute after it was last used; the button shows the wait like any cooldown (UI/Hud.Recall.cs).
    /// </summary>
    public sealed partial class GameServer
    {
        public const float RecallWait = 60f;

        readonly Dictionary<Session, float> recallAt = new Dictionary<Session, float>();
        readonly HashSet<Session> recallFighting = new HashSet<Session>();
        float nextRecallTick;

        static bool HasRecallStone(Session s) => Flag(s, "kit") != null;

        float RecallLeft(Session s) => recallAt.TryGetValue(s, out float at) ? Mathf.Max(0f, at - Time.time) : 0f;

        void FillViewRecall(Session s, PlayerView v)
        {
            v.recallStone = HasRecallStone(s);
            v.recallIn = RecallLeft(s);
            v.recallTo = Monolith.Find(s.Character.BoundMonolith) is Monolith m ? m.displayName : "";
        }

        /// <summary>A fight that ends starts the minute.</summary>
        void RecallTick()
        {
            if (Time.time < nextRecallTick) return;
            nextRecallTick = Time.time + 0.5f;
            foreach (Session s in Playing.ToList())
            {
                if (s.Character == null || s.Vitals == null) continue;
                if (s.Vitals.InCombat.Value) { recallFighting.Add(s); continue; }
                if (!recallFighting.Remove(s)) continue;
                recallAt[s] = Time.time + RecallWait;
                if (HasRecallStone(s)) SendState(s);
            }
            recallFighting.RemoveWhere(x => !Playing.Contains(x));
            foreach (Session gone in recallAt.Keys.Where(k => !Playing.Contains(k)).ToList()) recallAt.Remove(gone);
        }

        void UseRecallStone(Session s)
        {
            if (!HasRecallStone(s) || s.Player == null || s.Vitals.Dead.Value) return;
            if (s.Vitals.InCombat.Value) { Tell(s, "The small stone stays cold. Not in the middle of a fight.", ChatKind.Combat); return; }
            float left = RecallLeft(s);
            if (left > 0f) { Tell(s, $"The small stone is still warm. ({Mathf.CeilToInt(left)} s)", ChatKind.Combat); return; }
            Monolith m = Monolith.Find(s.Character.BoundMonolith);
            if (m == null) { Tell(s, "You aren't bound to any stone. Touch one first."); return; }
            CancelReadying(s);
            if (s.Vitals.Sitting.Value) s.Vitals.SetSitting(false);
            recallAt[s] = Time.time + RecallWait;
            Vector3 to = m.RespawnPoint();
            Teleport(s, to, Quaternion.LookRotation(Flat3(m.transform.position - to)).eulerAngles.y);
            Tell(s, $"The small stone hums, and the big one answers. You are at {m.displayName}.", ChatKind.Story);
            Log($"{s.Name} recalls to {m.id}");
            SendState(s);
        }
    }
}
