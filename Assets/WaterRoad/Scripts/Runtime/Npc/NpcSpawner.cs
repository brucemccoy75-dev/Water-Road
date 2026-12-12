using UnityEngine;
using UnityEngine.AI;
using WaterRoad.Data;
using WaterRoad.Server;

namespace WaterRoad
{
    /// <summary>
    /// A spawn point: enemy type, level band and count. Levels are set here, never scaled to the
    /// player, so walking too far is how a player learns the world is dangerous. A camp id links
    /// everything it spawns (shared hate, reset together). Server only.
    /// </summary>
    public sealed class NpcSpawner : MonoBehaviour
    {
        public string enemyId;
        public int minLevel = 1, maxLevel = 1;
        public int count = 1;
        public float radius = 6f;
        public float respawnSeconds = 90f;
        public bool linkedCamp;
        public string campId;            // spawners with the same camp id share hate (defaults to this spawner's name)
        public string nameOverride;      // a named one (the Den Mother)

        public static readonly System.Collections.Generic.List<NpcSpawner> All = new System.Collections.Generic.List<NpcSpawner>();
        /// <summary>Testing (/despawn): spawns nothing until /respawn.</summary>
        public bool Paused;

        int alive;
        float nextCheck;
        int pending;

        private void Start()
        {
            pending = count;
        }

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        /// <summary>Testing (/respawn): forget the dead and the timers, spawn the full count again.</summary>
        public void Refill()
        {
            CancelInvoke(nameof(Queue));
            alive = 0;
            pending = count;
            Paused = false;
            nextCheck = 0;
        }

        /// <summary>One of ours was cleared without dying (/despawn): no respawn timer.</summary>
        public void Removed() => alive--;

        private void Update()
        {
            GameServer gs = GameServer.Instance;
            if (gs == null || !gs.Running || Paused || pending <= 0 || Time.time < nextCheck) return;
            nextCheck = Time.time + 0.5f;
            EnemyDef def = GameData.Get().Enemy(enemyId);
            if (def == null) { Debug.LogWarning($"[WaterRoad] spawner {name}: no enemy '{enemyId}'"); pending = 0; return; }
            while (pending > 0)
            {
                Vector2 r = Random.insideUnitCircle * radius;
                Vector3 p = transform.position + new Vector3(r.x, 0, r.y);
                if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 6f, NavMesh.AllAreas)) { nextCheck = Time.time + 5f; return; }
                int level = Random.Range(minLevel, maxLevel + 1);
                gs.SpawnNpc(def, level, hit.position, this, linkedCamp ? (string.IsNullOrEmpty(campId) ? name : campId) : null, nameOverride);
                alive++;
                pending--;
            }
        }

        public void OnDied(Npc npc)
        {
            alive--;
            Invoke(nameof(Queue), respawnSeconds);
        }

        void Queue() => pending++;

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.7f, 0.26f, 0.18f);
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
