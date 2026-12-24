using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using WaterRoad.Data;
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
            "/comeback [m|all] - the dead within m (all) come back now instead of after their timers (a faction's people at their stone)",
            "/summon - pull your group to you;  /healgroup - heal your group",
            "/spawn enemy [level];  /npcs;  /level n;  /xp n;  /give item [n]",
            "/arm item - your target carries this weapon or shield",
            "/sweeps x - share of dead enemies taken by the cyan corpse sweeps (0.1; 1 = all)",
            "/tp x z;  /tpto name;  /tpm n;  /heal;  /hurt n;  /die;  /dawn;  /time hh[:mm]",
            "/spawnhidden enemy [level] - spawn one out of your sight behind a wall, rooted 40 s;  /sees - line of sight to your target",
            "/near [n] [enemy] - your exact position and the n (4) nearest enemies (of that kind): centre distance, reach distance, state, speed",
            "/tpnpc enemy [m] - go to a spot m (12) in front of the nearest one of that kind",
            "/near watch [s] - for s (5) seconds, every frame: how far you were moved and the closest any engaged enemy came",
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
                case "tpnpc":
                {
                    Npc to = p.Length < 2 ? null : Npc.All.Where(x => x != null && !x.Vitals.Dead.Value && x.DefId.Value == p[1]).OrderBy(x => Flat(x.transform.position, me)).FirstOrDefault();
                    if (to == null) { Tell(s, "None of those."); Log($"tpnpc: none"); return true; }
                    float ahead = p.Length > 2 && float.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float am) ? am : 12f;
                    Teleport(s, Ground(to.transform.position + to.transform.forward * ahead), to.transform.eulerAngles.y + 180f);
                    Log($"tpnpc: {s.Name} {ahead:F0} m in front of {to.DisplayName} ({(to.Spawner != null ? to.Spawner.name : "loose")}) at {to.transform.position:F0}, {to.Mind}");
                    return true;
                }
                case "near":
                {
                    // Melee spacing checks (test-play meleestop): exact position, then how far each enemy stands.
                    if (p.Length > 1 && p[1] == "watch")
                    {
                        float secs = p.Length > 2 && float.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float w) ? w : 5f;
                        StartCoroutine(NearWatch(s, secs));
                        return true;
                    }
                    int n = p.Length > 1 && int.TryParse(p[1], out int k) ? k : 4;
                    Combat.Combatant mine = CombatantOf(s);
                    var near = Npc.All.Where(x => x != null && !x.Vitals.Dead.Value && (p.Length < 3 || x.DefId.Value == p[2])).OrderBy(x => Flat(x.transform.position, me)).Take(n)
                        .Select(x => $"{x.DefId.Value} {x.Mind}{(x.Mind == Npc.State.Engaged && x.Combatant.TargetCombatant != null ? " with " + x.Combatant.TargetCombatant.DisplayName : "")} centre {Flat(x.transform.position, me):F2} reach {(mine != null ? mine.DistanceTo(x.Combatant) : -1f):F2} speed {(x.GetComponent<UnityEngine.AI.NavMeshAgent>() is UnityEngine.AI.NavMeshAgent ag && ag.enabled ? ag.velocity.magnitude : 0f):F2}");
                    string line = $"near {s.Name} at ({me.x:F2}, {me.y:F2}, {me.z:F2}): " + string.Join("; ", near);
                    Log(line); Tell(s, line);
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
                case "sweeps":
                {
                    float c = p.Length > 1 && float.TryParse(p[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? Mathf.Clamp01(v) : 0.1f;
                    Npc.CorpseSweepChance = c;
                    Tell(s, $"Corpse sweeps on {c:P0} of dead enemies.");
                    Log($"{s.Name} sweeps {c:P0}");
                    return true;
                }
                case "arm":
                {
                    // "/arm iron_cleaver": your target carries it from now on (its look, and whether it shoots; its damage stays as it was rolled)
                    Combat.Combatant t = CombatantOf(s) != null ? CombatantOf(s).TargetCombatant : null;
                    ItemDef it = p.Length > 1 ? data.Item(p[1]) : null;
                    if (t == null || t.Npc == null || it == null) { Tell(s, "Target an enemy, then /arm item."); return true; }
                    string had = t.Npc.Carried.Value;
                    t.Npc.Carried.Value = string.IsNullOrEmpty(had) ? it.id : had + "|" + it.id;
                    if (t.Npc.Shoots) { t.Gear.Ranged = true; t.Gear.Range = t.Npc.Def.rangedRange + 5f; }   // a skirmisher with something to throw keeps its distance
                    Log($"{s.Name} armed {t.DisplayName} with {it.id}");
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
                case "comeback":
                {
                    float r = Radius(p, float.MaxValue);
                    int back = 0, spawners = 0;
                    foreach (NpcSpawner sp in NpcSpawner.All)
                        if (Flat(sp.transform.position, me) <= r) { int n = sp.ComeBackNow(); back += n; if (n > 0) spawners++; }
                    Tell(s, $"{back} coming back now, from {spawners} spawners.");
                    Log($"{s.Name} comeback {(r > 1e6f ? "all" : r.ToString("F0") + " m")}: {back} from {spawners} spawners");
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

        /// <summary>/near watch: sampled every frame, so a fast runner that slides in and back out is still caught.</summary>
        System.Collections.IEnumerator NearWatch(Session s, float seconds)
        {
            if (s?.Player == null) yield break;
            Vector3 start = s.Player.transform.position;
            float moved = 0f, closest = float.MaxValue, end = Time.time + seconds;
            string who = "-";
            var engaged = new HashSet<string>(); var onYou = new HashSet<int>(); int atOnce = 0;
            while (Time.time < end && s.Player != null)
            {
                Vector3 me = s.Player.transform.position;
                moved = Mathf.Max(moved, Flat(me, start));
                int now = 0;
                foreach (Npc x in Npc.All)
                {
                    if (x == null || x.Vitals.Dead.Value || x.Mind != Npc.State.Engaged) continue;
                    if (x.HateOf(CombatantOf(s)) > 0f) { onYou.Add(x.GetInstanceID()); now++; }
                    float d = Flat(x.transform.position, me);
                    if (d > 12f) continue;
                    engaged.Add(x.DefId.Value + "#" + x.GetInstanceID());
                    if (d < closest) { closest = d; who = x.DefId.Value; }
                }
                atOnce = Mathf.Max(atOnce, now);
                yield return null;
            }
            string line = $"nearwatch {s.Name} {seconds:F1} s: moved {moved:F2} m; {engaged.Count} engaged; fighting {s.Name}: {onYou.Count}, at once {atOnce}; closest {(closest < 1e6f ? closest.ToString("F2") : "-")} m centre ({who})";
            Log(line); Tell(s, line);
        }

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
