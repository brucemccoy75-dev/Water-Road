using System.Linq;
using UnityEngine;
using WaterRoad.Data;
using WaterRoad.Net;
using WaterRoad.World;

namespace WaterRoad.Server
{
    /// <summary>
    /// The woods' one event so far: linger inside the Stone Ring and the stones wake. Everyone near is
    /// told, and wolves come out of the trees, more of them the more people are there, so it is a fight
    /// for whoever is around. Then the stones sleep for a while. (Written for dusk; the valley has no
    /// day and night yet, so it waits only for someone to stand in the ring.)
    /// </summary>
    public sealed partial class GameServer
    {
        const float RingRadius = 12f, RingLinger = 6f, RingCooldown = 360f;
        float nextWildsTick, ringNext, ringInside;

        void WildsTick()
        {
            if (Time.time < nextWildsTick) return;
            nextWildsTick = Time.time + 1f;
            Wilds.Glade ring = Wilds.FindGlade("glade_stones");
            if (ring == null) return;
            var near = Playing.Where(s => s.Character != null && !s.Vitals.Dead.Value).ToList();
            bool anyoneInside = near.Any(s => RingDistance(s.Player.transform.position, ring.c) < RingRadius);
            ringInside = anyoneInside ? ringInside + 1f : 0f;
            if (ringInside < RingLinger || Time.time < ringNext) return;
            ringNext = Time.time + RingCooldown;
            ringInside = 0f;

            var around = near.Where(s => RingDistance(s.Player.transform.position, ring.c) < 60f).ToList();
            foreach (Session s in around)
                Tell(s, "The standing stones begin to hum, all on one note. Out in the trees, something answers.", ChatKind.Story);
            EnemyDef wolf = GameData.Get().Enemy("grey_wolf");
            if (wolf == null) return;
            int count = 2 + around.Count;
            Terrain land = Terrain.activeTerrain;
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2f / count + Random.value;
                var p = new Vector3(ring.c.x + Mathf.Cos(a) * (ring.r + 6f), 0f, ring.c.y + Mathf.Sin(a) * (ring.r + 6f));
                if (land != null) p.y = land.SampleHeight(p);
                if (!UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 8f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                SpawnNpc(wolf, Random.Range(3, 5), hit.position, null, "stone_ring");
            }
            Log($"the Stone Ring wakes: {around.Count} near, {count} wolves");
        }

        static float RingDistance(Vector3 p, Vector2 c) => Vector2.Distance(new Vector2(p.x, p.z), c);
    }
}
