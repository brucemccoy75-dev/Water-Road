using System.Collections.Generic;
using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>Anything the player can press E on: monoliths, people, gather nodes, curious objects.</summary>
    public interface IInteractable
    {
        /// <summary>Sent to the server; the prefix says what kind of thing it is ("monolith:", "talk:", "node:", "object:").</summary>
        string InteractId { get; }
        string Prompt { get; }
        Vector3 Position { get; }
        float Range { get; }
        /// <summary>Client side: can the local player use it right now (a gathered node is hidden for 5 minutes)?</summary>
        bool Available { get; }
    }

    /// <summary>A registry of every interactable in the scene (static scenery, the same on server and client).</summary>
    public static class Interactables
    {
        static readonly List<IInteractable> all = new List<IInteractable>();
        public static IReadOnlyList<IInteractable> All => all;

        public static void Add(IInteractable i) { if (!all.Contains(i)) all.Add(i); }
        public static void Remove(IInteractable i) => all.Remove(i);

        public static IInteractable Find(string id)
        {
            foreach (var i in all) if (i.InteractId == id) return i;
            return null;
        }

        /// <summary>The closest available interactable whose range covers the position.</summary>
        public static IInteractable Nearest(Vector3 pos)
        {
            IInteractable best = null;
            float bestD = float.MaxValue;
            foreach (var i in all)
            {
                if (!i.Available) continue;
                Vector3 d = i.Position - pos; d.y = 0;
                float dist = d.magnitude;
                if (dist <= i.Range && dist < bestD) { bestD = dist; best = i; }
            }
            return best;
        }
    }
}
