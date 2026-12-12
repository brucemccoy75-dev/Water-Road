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
            "/tp x z;  /tpto name;  /tpm n;  /heal;  /hurt n;  /die;  /dawn",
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
    }
}
