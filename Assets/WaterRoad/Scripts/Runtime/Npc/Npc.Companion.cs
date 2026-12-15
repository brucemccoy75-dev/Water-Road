using UnityEngine;
using UnityEngine.AI;
using WaterRoad.Combat;

namespace WaterRoad
{
    /// <summary>
    /// Companions (Bruce 12-14): people who walk with a player, fight beside them and pick up their own loot.
    /// They are NPCs with a friendly def whose id starts "companion" and a custom Brain (GameServer.Companions.cs
    /// decides what they do); this is the body work that brain needs: moving, facing, warping.
    /// Enemies may hate them like a player (AddHate), and they wear a person body (NpcVisual "companion" form).
    /// </summary>
    public sealed partial class Npc
    {
        public bool IsCompanion => DefId.Value != null && DefId.Value.StartsWith("companion");

        /// <summary>Server: walk or run toward a point (stops short if close enough).</summary>
        public void CompanionGo(Vector3 to, float speed, float stopAt)
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) return;
            agent.speed = speed;
            agent.stoppingDistance = stopAt;
            agent.isStopped = false;
            if (!agent.hasPath || (agent.destination - to).sqrMagnitude > 1f) agent.SetDestination(to);
        }

        public void CompanionStop()
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) return;
            if (agent.hasPath) agent.ResetPath();
        }

        public void CompanionFace(Vector3 at)
        {
            Vector3 to = at - transform.position; to.y = 0;
            if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(to);
        }

        /// <summary>Server: appear at a point on the NavMesh near p (catching up after stairs or a long run).</summary>
        public bool CompanionWarp(Vector3 p)
        {
            if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 6f, NavMesh.AllAreas)) return false;
            if (agent != null && agent.enabled) agent.Warp(hit.position); else transform.position = hit.position;
            Home = hit.position;
            return true;
        }

        public bool CompanionMoving => agent != null && agent.enabled && agent.isOnNavMesh && agent.hasPath && agent.remainingDistance > agent.stoppingDistance + 0.2f;
    }
}
