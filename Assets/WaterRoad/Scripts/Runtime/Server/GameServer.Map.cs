using System.Linq;
using UnityEngine;
using WaterRoad.Data;
using WaterRoad.Net;
using WaterRoad.World;

namespace WaterRoad.Server
{
    /// <summary>
    /// The world map (Bruce 12-16): M, or a click on the minimap. It shows where your threads lead next (a pin
    /// for each quest step that has a place), the places you've found (clues from the Discovery Log), and every
    /// stone you've unlocked (come within 12 m of, or bound to). Click a stone to be carried to it: once a game
    /// day (the ration day, DayNight), not mid-fight. The pins are worked out here and sent with the player
    /// state; Hud.Map.cs draws them.
    /// </summary>
    public sealed partial class GameServer
    {
        const float StoneUnlockRange = 12f;
        float nextMapTick;

        bool StoneUnlocked(Session s, Monolith m) => m != null && (Flag(s, "stone:" + m.id) != null || s.Character.BoundMonolith == m.id);

        /// <summary>Once a second: a stone you come near goes on your map.</summary>
        void MapTick()
        {
            if (Time.time < nextMapTick) return;
            nextMapTick = Time.time + 1f;
            foreach (Session s in Playing.ToList())
            {
                if (s.Character == null || s.Player == null || s.Vitals.Dead.Value) continue;
                Vector3 p = s.Player.transform.position;
                foreach (Monolith m in Monolith.All)
                {
                    if (StoneUnlocked(s, m)) continue;
                    Vector3 d = m.transform.position - p;
                    if (Mathf.Abs(d.y) > 6f || new Vector2(d.x, d.z).sqrMagnitude > StoneUnlockRange * StoneUnlockRange) continue;
                    SetFlag(s, "stone:" + m.id, "1");
                    Tell(s, $"You'll know {m.displayName} again: it's on your map now (M).", ChatKind.Story);
                    Log($"{s.Name} unlocks stone {m.id}");
                    SendState(s);
                }
            }
        }

        /// <summary>Where a quest step points, if it has a place: a marker, a stone, a person, or the nearest of what you must kill.</summary>
        Vector3? StepPlace(Session s, QuestStep step)
        {
            if (step == null) return null;
            switch (step.kind)
            {
                case StepKind.Go:
                case StepKind.Bring:
                case StepKind.Sight:
                case StepKind.Bind:
                case StepKind.Event:
                {
                    if (string.IsNullOrEmpty(step.target)) return null;
                    WorldMarker wm = WorldMarker.Find(step.target);
                    if (wm != null) return wm.transform.position;
                    Monolith mono = Monolith.Find(step.target);
                    return mono != null ? mono.transform.position : (Vector3?)null;
                }
                case StepKind.Talk:
                {
                    Talker t = Talker.Find(step.target);
                    return t != null ? t.transform.position : (Vector3?)null;
                }
                case StepKind.Kill:
                {
                    Vector3 p = s.Player != null ? s.Player.transform.position : Vector3.zero;
                    Npc best = Npc.All.Where(n => n != null && n.DefId.Value == step.target && n.Vitals != null && !n.Vitals.Dead.Value)
                        .OrderBy(n => (n.transform.position - p).sqrMagnitude).FirstOrDefault();
                    return best != null ? best.transform.position : (Vector3?)null;
                }
            }
            return null;
        }

        void FillViewMap(Session s, PlayerView v)
        {
            // Threads: where the next step of each open quest leads.
            foreach (QuestDef q in StoryTables.Quests)
            {
                if (!QuestKnown(s, q.id) || QuestDone(s, q.id)) continue;
                int i = StepOf(s, q.id);
                QuestStep step = i >= 0 && i < q.steps.Length ? q.steps[i] : null;
                Vector3? at = StepPlace(s, step);
                if (at == null) continue;
                v.pins.Add(new PlayerView.MapPin
                {
                    id = "q:" + q.id, kind = "quest", title = q.title, pos = at.Value, below = DungeonLayout.FloorAt(at.Value) != null,
                    text = step.text + (string.IsNullOrEmpty(step.hint) ? "" : "\n<i>" + step.hint + "</i>"),
                });
            }
            // Clues: places you've found (the Discovery Log's Places).
            foreach (var c in AllCurios)
            {
                if (Flag(s, "seen:" + c.id) == null) continue;
                WorldMarker wm = WorldMarker.Find(c.id);
                if (wm == null) continue;
                v.pins.Add(new PlayerView.MapPin { id = "c:" + c.id, kind = "clue", title = c.title, text = c.log, pos = wm.transform.position, below = DungeonLayout.FloorAt(wm.transform.position) != null });
            }
            // Stones you've unlocked.
            foreach (Monolith m in Monolith.All)
            {
                if (!StoneUnlocked(s, m)) continue;
                bool bound = s.Character.BoundMonolith == m.id;
                string text = (bound ? "You are bound here: you wake here." : "") + (m.held ? $"{(bound ? " " : "")}{m.heldBy} hold this stone." : "");
                v.pins.Add(new PlayerView.MapPin { id = m.id, kind = bound ? "bound" : "stone", title = Cap(m.displayName), text = text, pos = m.transform.position, below = m.underground });
            }
            long used = long.TryParse(Flag(s, "maprecall"), out long d) ? d : -1;
            v.recallReady = used < DawnIndex;
        }

        /// <summary>"/maprecall &lt;stone id&gt;": the map's once-a-day trip to a stone you know.</summary>
        bool MapCommand(Session s, string cmd, string[] p)
        {
            if (cmd != "maprecall") return false;
            Monolith m = p.Length > 1 ? Monolith.Find(p[1]) : null;
            if (m == null || !StoneUnlocked(s, m)) { Tell(s, "You don't know that stone."); return true; }
            if (s.Player == null || s.Vitals.Dead.Value) return true;
            long used = long.TryParse(Flag(s, "maprecall"), out long d) ? d : -1;
            if (used >= DawnIndex) { Tell(s, $"The stones won't carry you again until dawn, in {Mathf.CeilToInt(SecondsToDawn / 60f)} min."); return true; }
            if (s.Vitals.InCombat.Value) { Tell(s, "Not in the middle of a fight."); return true; }
            if ((m.transform.position - s.Player.transform.position).sqrMagnitude < 25f * 25f) { Tell(s, $"You are already at {m.displayName}."); return true; }
            CancelReadying(s);
            if (s.Vitals.Sitting.Value) s.Vitals.SetSitting(false);
            SetFlag(s, "maprecall", DawnIndex.ToString());
            Vector3 to = m.RespawnPoint();
            Teleport(s, to, Quaternion.LookRotation(Flat3(m.transform.position - to)).eulerAngles.y);
            Tell(s, $"You think of {m.displayName}, and the world folds. You step out beside it. (The stones will carry you again after dawn.)", ChatKind.Story);
            Log($"{s.Name} map-recalls to {m.id}");
            SendState(s);
            return true;
        }

        static Vector3 Flat3(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 0.001f ? v : Vector3.forward; }
    }
}
