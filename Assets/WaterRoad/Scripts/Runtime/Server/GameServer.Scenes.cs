using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WaterRoad.Combat;

namespace WaterRoad.Server
{
    /// <summary>
    /// Cutscenes, the server's half (Cutscene/Cutscene.cs plays them on the client). The server has already moved
    /// and done everything the scene leads to before it starts, so nothing depends on the picture: while it plays
    /// the player is Protected (nothing hurts them, notices them or can target them), and when the client says it is
    /// over, skipped or not, or that it couldn't play it, `after` runs. A client that never answers is let go after
    /// a while; a logout or a death drops the scene.
    /// </summary>
    public sealed partial class GameServer
    {
        sealed class SceneRun { public string id; public float until; public Action<bool> after; }
        readonly Dictionary<Session, SceneRun> scenes = new Dictionary<Session, SceneRun>();
        const float SceneGrace = 5f;

        /// <summary>Is a cutscene playing for them?</summary>
        bool InScene(Session s) => scenes.ContainsKey(s);

        /// <summary>Play a cutscene for this player. after(played) runs when they have control again; played is false
        /// if their client couldn't show it, so the moment can be told in words instead.</summary>
        void PlayScene(Session s, string id, float seconds, Action<bool> after)
        {
            Combatant me = CombatantOf(s);
            s.Vitals.Protected = true;
            foreach (Npc n in Npc.All.ToList()) n.RemoveHate(me);
            me.SetTarget(null);
            CancelReadying(s);
            scenes[s] = new SceneRun { id = id, until = Time.time + seconds + 25f, after = after };
            s.Actions.TargetCutscene(s.Conn, id);
            Log($"{s.Name}: cutscene {id} starts");
        }

        /// <summary>From the client: the scene is over (or couldn't be played).</summary>
        public void CutsceneDone(PlayerActions a, string id, bool played, bool skipped)
        {
            Session s = SessionOf(a);
            if (s == null || !scenes.TryGetValue(s, out SceneRun r) || r.id != id) return;
            EndScene(s, r, played, played ? skipped ? "skipped" : "watched" : "could not be played");
        }

        void EndScene(Session s, SceneRun r, bool played, string how)
        {
            scenes.Remove(s);
            s.Vitals.Protected = false;
            Npc.GiveArrivalGrace(CombatantOf(s), SceneGrace);
            Log($"{s.Name}: cutscene {r.id} {how}, health {s.Vitals.Health.Value}/{s.Vitals.MaxHealth.Value} at ({s.Player.transform.position.x:F1},{s.Player.transform.position.z:F1}){(s.Vitals.Sitting.Value ? ", crouched" : "")}");
            r.after?.Invoke(played);
        }

        void ScenesTick()
        {
            if (scenes.Count == 0) return;
            foreach (var kv in scenes.ToList())
            {
                if (kv.Key.Vitals.Dead.Value) SceneGone(kv.Key);
                else if (Time.time >= kv.Value.until) EndScene(kv.Key, kv.Value, true, "got no answer from the client");
            }
        }

        void SceneGone(Session s)
        {
            if (!scenes.Remove(s)) return;
            if (s.Vitals != null) s.Vitals.Protected = false;
            Log($"{s.Name}: cutscene broken off");
        }
    }
}
