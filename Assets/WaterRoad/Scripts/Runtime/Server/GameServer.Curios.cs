using System.Linq;
using UnityEngine;
using WaterRoad.Data;
using WaterRoad.Net;
using WaterRoad.World;

namespace WaterRoad.Server
{
    /// <summary>
    /// Curios: odd places with no quest attached. Walking up to one for the first time writes a line in
    /// the Discovery Log under Places and gives a little XP. Each is a WorldMarker whose id starts "curio_".
    /// </summary>
    public sealed partial class GameServer
    {
        static readonly (string id, string title, string first, string log)[] Curios =
        {
            ("curio_cairn", "The phone cairn",
             "A cairn of river stones, and around it, propped up like offerings, a ring of dead phones. A white plastic lawn chair faces the water. Nobody admits to bringing the chair.",
             "Moderns stacked these stones the first week and left their phones on them. No signal, no charge, no reason to keep them. Some still check. The lawn chair is the strange part: nothing else here is plastic."),
            ("curio_halo", "The fallen halo",
             "A curve of dark, seamless material rises out of the forest floor and goes back into it, taller than you. Its inner edge still glows the colour of the stones.",
             "It is the same work as the rings over the monoliths, but this one would have circled something a dozen times their size. It is cold to the touch on the warmest day. The moss will not grow on it."),
        };

        float nextCurioTick;

        void CurioTick()
        {
            if (Time.time < nextCurioTick) return;
            nextCurioTick = Time.time + 1f;
            foreach (Session s in Playing.ToList())
            {
                if (s.Character == null || s.Vitals.Dead.Value) continue;
                Vector3 p = s.Player.transform.position;
                foreach (var c in Curios)
                {
                    if (Flag(s, "seen:" + c.id) != null) continue;
                    WorldMarker m = WorldMarker.Find(c.id);
                    if (m == null || !m.Contains(p)) continue;
                    SetFlag(s, "seen:" + c.id, "1");
                    Tell(s, c.first, ChatKind.Story);
                    Tell(s, $"New in your Discovery Log: {c.title}.", ChatKind.Story);
                    AddXp(s, Mathf.RoundToInt(40 * SkillXpBonus(s)), "discovery");
                    Log($"{s.Name} finds {c.id}");
                    SendState(s);
                }
            }
        }

        void FillViewCurios(Session s, PlayerView v)
        {
            foreach (var c in Curios)
                if (Flag(s, "seen:" + c.id) != null)
                    v.log.Add(new PlayerView.LogEntry { id = c.id, kind = "place", title = c.title, source = "Place", text = c.log, done = true });
        }
    }
}
