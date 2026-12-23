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
        public bool calm;                // newcomers' ground: what spawns here fights alone and never flees
        [Tooltip("How far they wander from where they stand, in metres: -1 the default (9, 3 underground), 0 stands its ground.")]
        public float wander = -1f;
        public Vector3[] patrol;         // a beat it walks, point to point and round again (Bruce 12-14: the dungeon's hall guards)
        [Tooltip("A pack: the first of them walks the beat and the rest keep close to it.")]
        public bool pack;
        [Tooltip("The meadow's wolves (Bruce 12-22): they take newcomers' (calm) animals too, and leave people be unless hit.")]
        public bool wildHunters;
        [Tooltip("The meadow's herds: they warn people who come close but never start the fight.")]
        public bool peaceful;
        [Header("Summon Corpse (the Reborn)")]
        public string petEnemyId;        // a bound skeleton that follows each one of ours ...
        [Range(0, 1)] public float petChance;
        public int petMinLevel = 4;      // ... from the level the Reborn learn Summon Corpse

        [Header("Now and then somebody else")]
        public string rareEnemyId;       // stands here instead (the Reborn penitent, Bruce 12-23) ...
        [Range(0, 1)] public float rareChance;

        public static readonly System.Collections.Generic.List<NpcSpawner> All = new System.Collections.Generic.List<NpcSpawner>();
        /// <summary>Testing (/despawn): spawns nothing until /respawn.</summary>
        public bool Paused;
        /// <summary>A dungeon crawl: what dies here stays dead until the crawl ends (ResumeRespawns).</summary>
        public bool NoRespawn;
        public int Alive => alive;

        int alive;
        bool filled;   // the first fill is done: from now on the dead are coming back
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
            filled = false;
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
                // People come back at the stone their faction holds and walk home: Greg's Chosen wake at
                // the broken stone, so a cleared camp fills again from the north, on foot; the Reborn at
                // the Quiet Stone in their town.
                World.Monolith stone = filled && def.id != GameServer.GregId ? GameServer.HeldStoneOf(def.group) : null;
                Vector3 at = hit.position;
                // Only if there is a way home on foot (Greg's town is a long walk: down off the hill and over his bridge).
                if (stone != null && (stone.transform.position - at).sqrMagnitude > 40f * 40f
                    && NavMesh.SamplePosition(stone.RespawnPoint(), out NavMeshHit sh, 6f, NavMesh.AllAreas) && WalkableBetween(sh.position, at)) at = sh.position;
                else stone = null;
                EnemyDef rare = !string.IsNullOrEmpty(rareEnemyId) && Random.value < rareChance ? GameData.Get().Enemy(rareEnemyId) : null;
                Npc npc = gs.SpawnNpc(rare != null ? rare : def, level, at, this, linkedCamp ? (string.IsNullOrEmpty(campId) ? name : campId) : null, nameOverride);
                if (stone != null)
                {
                    npc.WalkHome(hit.position);
                    npc.GetComponent<WaterRoad.Combat.Vitals>().RpcStoneWake();   // seen downloading at the stone, like a player
                }
                if (!string.IsNullOrEmpty(petEnemyId) && level >= petMinLevel && Random.value < petChance) Summon(npc);
                alive++;
                pending--;
            }
            filled = true;
        }

        static NavMeshPath walkPath;
        static bool WalkableBetween(Vector3 from, Vector3 to)
        {
            walkPath ??= new NavMeshPath();
            return NavMesh.CalculatePath(from, to, World.Water.LandMask, walkPath) && walkPath.status == NavMeshPathStatus.PathComplete;
        }

        /// <summary>Summon Corpse: a bound skeleton climbs out of the ground beside its master.</summary>
        public Npc Summon(Npc master)
        {
            GameServer gs = GameServer.Instance;
            EnemyDef pd = GameData.Get().Enemy(petEnemyId);
            if (gs == null || pd == null || master == null) return null;
            Vector3 p = master.transform.position - master.transform.forward * 1.5f + master.transform.right * 1.2f;
            if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 3f, NavMesh.AllAreas)) return null;
            Npc pet = gs.SpawnNpc(pd, Mathf.Max(1, master.Level.Value - 1), hit.position, null, null);   // not ours to count: it lives and dies with its master
            master.Bind(pet);
            return pet;
        }

        /// <summary>A master whose bound skeleton was put down may raise another while it is at peace.</summary>
        public bool CanResummon(Npc master) => !string.IsNullOrEmpty(petEnemyId) && petChance > 0f && master.Level.Value >= petMinLevel
            && master.Master == null && master.HadPet;

        public void OnDied(Npc npc)
        {
            alive--;
            if (!NoRespawn) Invoke(nameof(Queue), respawnSeconds);
            GameServer.Instance?.CrawlSpawnedDied(this);
        }

        /// <summary>The crawl is over: the ones that stayed dead start their usual respawn timers.</summary>
        public void ResumeRespawns()
        {
            NoRespawn = false;
            for (int i = alive + pending; i < count; i++) Invoke(nameof(Queue), respawnSeconds);
        }

        void Queue() => pending++;

        /// <summary>Testing (/comeback): the dead waiting on their respawn timers come back now, the way they
        /// would have (a faction's people through their held stone). Returns how many.</summary>
        public int ComeBackNow()
        {
            if (Paused || NoRespawn) return 0;
            CancelInvoke(nameof(Queue));
            int n = Mathf.Max(0, count - alive - pending);
            pending += n;
            nextCheck = 0;
            return n;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.7f, 0.26f, 0.18f);
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
