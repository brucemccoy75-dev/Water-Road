using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using WaterRoad.Net;

namespace WaterRoad.Server
{
    /// <summary>
    /// Testing tools on the server. /p (group chat) works everywhere; the rest need a -dev server
    /// (or the editor). Add a command: a case here plus a line in DevHelp. The client-side tools
    /// (fly, speed, bots, the F10 panel) are in Runtime/Dev.
    /// </summary>
    public sealed partial class GameServer
    {
        static readonly string[] DevHelp =
        {
            "/god - no damage taken (toggle)",
            "/kill - kill your target;  /killall [m] - kill every enemy within m (20)",
            "/despawn [m|all] - clear enemies within m (60) and stop their spawners",
            "/respawn [m|all] - clear and refill every spawner (all)",
            "/summon - pull your group to you;  /healgroup - heal your group",
            "/spawn enemy [level];  /npcs;  /level n;  /xp n;  /give item [n]",
            "/tp x z;  /tpto name;  /tpm n;  /heal;  /hurt n;  /die;  /dawn;  /time hh[:mm]",
            "/spawnhidden enemy [level] - spawn one out of your sight behind a wall, rooted 40 s;  /sees - line of sight to your target",
        };

        bool DevCommand(Session s, string cmd, string[] p)
        {
            Vector3 me = s.Player.transform.position;
            switch (cmd)
            {
                case "p":
                case "party":
                {
                    // Group chat. The companion bots take their orders this way.
                    string text = string.Join(" ", p.Skip(1));
                    if (text.Length == 0) { Tell(s, "Say what to your group? /p text"); return true; }
                    Log($"group {s.Name}: {text}");
                    foreach (Session m in GroupOf(s))
                        if (m.Conn != null) networkManager.ServerManager.Broadcast(m.Conn, new ChatMessage { Kind = ChatKind.Say, From = s.Name, Text = "(group) " + text });
                    return true;
                }
            }
            if (!devMode) return false;
            switch (cmd)
            {
                case "devhelp":
                    foreach (string line in DevHelp) Tell(s, line);
                    return true;
                case "spawnhidden":
                {
                    Data.EnemyDef def = p.Length > 1 ? data.Enemy(p[1]) : null;
                    if (def == null) { Tell(s, "Spawn what?"); return true; }
                    int lv = p.Length > 2 && int.TryParse(p[2], out int l) ? l : 1;
                    if (!HiddenSpot(s, out Vector3 at)) { Tell(s, "No hidden spot near you."); Log($"spawnhidden: no spot near {s.Name}"); return true; }
                    Npc n = SpawnNpc(def, lv, at, null, null);
                    if (n != null && n.Fx != null) n.Fx.Add(Combat.EffectIds.Root, 1f, 40f);
                    Log($"spawnhidden {def.id} L{lv} {Vector3.Distance(at, me):F1} m from {s.Name}, out of sight");
                    return true;
                }
                case "sees":
                {
                    Combat.Combatant mine = CombatantOf(s), t = mine != null ? mine.TargetCombatant : null;
                    string line = t == null ? "sees: no target" : $"sees {t.DisplayName} at {Vector3.Distance(t.transform.position, me):F1} m: {Combat.Combatant.Sees(mine, t)} (they see you: {Combat.Combatant.Sees(t, mine)})";
                    if (t != null) line += "; blocked by " + DevBlocker(mine.transform.position + Vector3.up * 1.5f, t.transform.position + Vector3.up * 0.8f)
                        + " / " + DevBlocker(mine.transform.position + Vector3.up * 1.5f, t.transform.position + Vector3.up * 1.6f);
                    Log(line); Tell(s, line);
                    return true;
                }
                case "god":
                    s.Vitals.God = !s.Vitals.God;
                    Tell(s, s.Vitals.God ? "God mode on: nothing hurts you." : "God mode off.");
                    Log($"{s.Name} god {s.Vitals.God}");
                    return true;
                case "killall":
                {
                    float r = Radius(p, 20f);
                    var list = Npc.All.Where(n => !n.Vitals.Dead.Value && Flat(n.transform.position, me) <= r).ToList();
                    foreach (Npc n in list) { n.AddHate(CombatantOf(s), 1f); n.Vitals.Die(s.Player.gameObject); }
                    Tell(s, $"Killed {list.Count}.");
                    Log($"{s.Name} killall {r:F0} m: {list.Count}");
                    return true;
                }
                case "despawn":
                {
                    float r = Radius(p, 60f);
                    int gone = ClearNpcs(me, r);
                    int stopped = 0;
                    foreach (NpcSpawner sp in NpcSpawner.All)
                        if (Flat(sp.transform.position, me) <= r) { sp.Paused = true; stopped++; }
                    Tell(s, $"Cleared {gone} enemies; {stopped} spawners stopped. /respawn starts them again.");
                    Log($"{s.Name} despawn {(r > 1e6f ? "all" : r.ToString("F0") + " m")}: {gone} npcs, {stopped} spawners");
                    return true;
                }
                case "respawn":
                {
                    float r = Radius(p, float.MaxValue);
                    int gone = ClearNpcs(me, r);
                    int filled = 0;
                    foreach (NpcSpawner sp in NpcSpawner.All)
                        if (Flat(sp.transform.position, me) <= r) { sp.Refill(); filled++; }
                    Tell(s, $"Cleared {gone} enemies and refilled {filled} spawners.");
                    Log($"{s.Name} respawn {(r > 1e6f ? "all" : r.ToString("F0") + " m")}: {gone} npcs, {filled} spawners");
                    return true;
                }
                case "summon":
                {
                    int k = 0;
                    foreach (Session m in GroupOf(s))
                    {
                        if (m == s || m.Player == null) continue;
                        float a = (k++ * 72f + 180f) * Mathf.Deg2Rad;
                        Vector3 at = me + s.Player.transform.rotation * new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 2.5f;
                        Teleport(m, Ground(at), s.Player.transform.eulerAngles.y);
                    }
                    Tell(s, k > 0 ? $"Summoned {k}." : "Nobody in your group to summon.");
                    return true;
                }
                case "healgroup":
                    foreach (Session m in GroupOf(s))
                        if (m.Vitals != null && !m.Vitals.Dead.Value) { m.Vitals.Heal(99999); m.Vitals.RestoreEnergy(99999); }
                    return true;
            }
            return false;
        }

        static float Radius(string[] p, float fallback)
        {
            if (p.Length < 2) return fallback;
            if (p[1] == "all") return float.MaxValue;
            return float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float r) ? r : fallback;
        }

        static float Flat(Vector3 a, Vector3 b) { a.y = 0; b.y = 0; return Vector3.Distance(a, b); }

        /// <summary>Removes enemies without a death: no XP, no loot, no respawn timer.</summary>
        int ClearNpcs(Vector3 at, float r)
        {
            var list = Npc.All.Where(n => Flat(n.transform.position, at) <= r).ToList();
            foreach (Npc n in list)
            {
                n.CancelInvoke();
                if (n.Spawner != null && !n.Vitals.Dead.Value) n.Spawner.Removed();
                networkManager.ServerManager.Despawn(n.gameObject);
            }
            return list.Count;
        }

        /// <summary>Dev: a NavMesh point 6-22 m away, on your floor, that neither your eyes nor a third-person camera behind you can see.</summary>
        bool HiddenSpot(Session s, out Vector3 at)
        {
            Transform t = s.Player.transform;
            Vector3 me = t.position;
            Vector3[] eyes = { me + Vector3.up * 1.5f, me + Vector3.up * 3.5f, me - t.forward * 4f + Vector3.up * 2.5f };
            for (int tries = 0; tries < 2000; tries++)
            {
                float a = Random.value * Mathf.PI * 2f, d = Random.Range(6f, 22f);
                Vector3 c = me + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                if (!UnityEngine.AI.NavMesh.SamplePosition(c, out var hit, 1.5f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                if (Mathf.Abs(hit.position.y - me.y) > 1.2f) continue;
                bool seen = false;
                foreach (Vector3 e in eyes)
                    foreach (float up in new[] { 0.8f, 1.6f, 2.4f })
                        if (DevClear(e, hit.position + Vector3.up * up)) { seen = true; break; }
                if (seen) continue;
                var path = new UnityEngine.AI.NavMeshPath();
                if (!UnityEngine.AI.NavMesh.CalculatePath(me, hit.position, UnityEngine.AI.NavMesh.AllAreas, path) || path.status != UnityEngine.AI.NavMeshPathStatus.PathComplete) continue;
                at = hit.position;
                return true;
            }
            at = me;
            return false;
        }

        static string DevBlocker(Vector3 from, Vector3 to)
        {
            RaycastHit best = default; bool any = false;
            foreach (RaycastHit h in Physics.RaycastAll(from, to - from, Vector3.Distance(from, to), ~0, QueryTriggerInteraction.Ignore))
                if (h.collider.GetComponentInParent<Combat.Combatant>() == null && h.collider.GetComponent<Combat.SightThrough>() == null && (!any || h.distance < best.distance)) { best = h; any = true; }
            if (!any) return "nothing";
            Collider c = best.collider; Transform tr = c.transform;
            string path = tr.name; for (Transform u = tr.parent; u != null && path.Length < 90; u = u.parent) path = u.name + "/" + path;
            var r = c.GetComponent<Renderer>();
            return $"{path} [{c.GetType().Name} {c.bounds.size.x:F1}x{c.bounds.size.y:F1}x{c.bounds.size.z:F1}{(r == null ? ", no renderer" : r.enabled ? "" : ", hidden")}] at {best.distance:F1} m";
        }

        static bool DevClear(Vector3 from, Vector3 to)
        {
            foreach (RaycastHit h in Physics.RaycastAll(from, to - from, Vector3.Distance(from, to), ~0, QueryTriggerInteraction.Ignore))
                if (h.collider.GetComponentInParent<Combat.Combatant>() == null && h.collider.GetComponent<Combat.SightThrough>() == null) return false;
            return true;
        }
    }
}
