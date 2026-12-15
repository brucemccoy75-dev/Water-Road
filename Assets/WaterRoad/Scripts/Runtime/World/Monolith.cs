using System.Collections.Generic;
using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// A monolith: bind point, respawn point, dawn ration source and a 30 m safe zone no
    /// enemy enters. Static scenery (not a network object); players refer to it by id.
    /// </summary>
    public sealed class Monolith : MonoBehaviour, IInteractable
    {
        public const float SafeRadius = 30f;
        public const float BindRange = 7f;

        public string id;
        public string displayName;
        public string biome;
        /// <summary>Held by a faction (Greg's Chosen at the broken stone): anyone may still bind here,
        /// but there is no safe ring, and you wake among the people who hold it.</summary>
        public bool held;
        public string heldBy;
        /// <summary>The safe ring's radius (30 m on the bank; the Cellar Stone keeps only its own room safe).</summary>
        public float safeRadius = SafeRadius;
        /// <summary>Under the hill (the Cellar Stone): a ceiling overhead, and no part of the surface's lists.</summary>
        public bool underground;

        static readonly List<Monolith> all = new List<Monolith>();
        public static IReadOnlyList<Monolith> All => all;

        private void OnEnable() { if (!all.Contains(this)) all.Add(this); Interactables.Add(this); }
        private void Start() => MonolithLightning.Attach(this);
        private void OnDisable() { all.Remove(this); Interactables.Remove(this); }

        public string InteractId => "monolith:" + id;
        public Vector3 Position => transform.position;
        public float Range => BindRange;
        public bool Available => true;
        public string Prompt
        {
            get
            {
                var me = PlayerCharacter.Local;
                if (me != null && me.BoundMonolith.Value == id)
                    return me.RationReady.Value ? $"E: collect your dawn ration from {displayName}" : $"{displayName} (you are bound here)";
                return held ? $"E: bind to {displayName} ({heldBy} hold it: you would wake among them)" : $"E: bind to {displayName}";
            }
        }

        public static Monolith Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var m in all) if (m.id == id) return m;
            return null;
        }

        public static Monolith Nearest(Vector3 pos, float maxDistance = float.MaxValue)
        {
            Monolith best = null;
            float bestSq = maxDistance * maxDistance;
            foreach (var m in all)
            {
                float d = Flat(m.transform.position - pos).sqrMagnitude;
                if (d < bestSq) { bestSq = d; best = m; }
            }
            return best;
        }

        public static bool InSafeZone(Vector3 pos)
        {
            foreach (var m in all)
                if (!m.held && Flat(m.transform.position - pos).sqrMagnitude < m.safeRadius * m.safeRadius
                    && (!m.underground || Mathf.Abs(m.transform.position.y - pos.y) < 6f)) return true;
            return false;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

        /// <summary>A free spot on the ground around the monolith, for respawns.</summary>
        public Vector3 RespawnPoint()
        {
            Vector2 r = Random.insideUnitCircle.normalized * Random.Range(3f, 5f);
            Vector3 p = transform.position + new Vector3(r.x, 0, r.y);
            // Underground the stone stands in a nook: take a spot on the floor's NavMesh, never in the rock.
            if (underground)
                for (int k = 0; k < 10; k++)
                {
                    Vector2 q = Random.insideUnitCircle.normalized * Random.Range(2.5f, 4.5f);
                    Vector3 c = transform.position + new Vector3(q.x, 0, q.y);
                    if (UnityEngine.AI.NavMesh.SamplePosition(c, out UnityEngine.AI.NavMeshHit nh, 0.8f, UnityEngine.AI.NavMesh.AllAreas)
                        && Mathf.Abs(nh.position.y - transform.position.y) < 1.5f)
                        return nh.position + Vector3.up * 0.1f;
                }
            // Underground, look down from just under the ceiling, not from the sky.
            float from = underground ? 2.5f : 50f;
            if (Physics.Raycast(p + Vector3.up * from, Vector3.down, out RaycastHit hit, from + 50f, ~0, QueryTriggerInteraction.Ignore))
                p = hit.point;
            return p + Vector3.up * 0.1f;
        }
    }
}
