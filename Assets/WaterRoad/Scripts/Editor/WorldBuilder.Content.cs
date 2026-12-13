using System.Collections.Generic;
using FishNet.Component.Transforming;
using FishNet.Object;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using WaterRoad.Combat;
using WaterRoad.World;

namespace WaterRoad.EditorTools
{
    /// <summary>Set pieces, spawns and people the milestones add to the valley.</summary>
    public static partial class WorldBuilder
    {
        const string NpcPrefabPath = Root + "/Prefabs/Npc.prefab";
        static NetworkObject npcPrefab;
        static readonly List<NetworkObject> extraPrefabs = new List<NetworkObject>();

        public static Vector3 DenSpot => WorldLayout.OnBank(760f, 180f);

        static void BuildNetworkPrefabs()
        {
            var root = new GameObject("Npc");
            root.AddComponent<NetworkObject>();
            var nt = root.AddComponent<NetworkTransform>();
            var ntSo = new SerializedObject(nt);
            var ca = ntSo.FindProperty("_clientAuthoritative");
            if (ca != null) { ca.boolValue = false; ntSo.ApplyModifiedPropertiesWithoutUndo(); }
            var agent = root.AddComponent<NavMeshAgent>();
            agent.enabled = false;
            agent.height = 1.8f;
            agent.radius = 0.45f;
            var cap = root.AddComponent<CapsuleCollider>();
            cap.height = 1.4f; cap.radius = 0.45f; cap.center = new Vector3(0, 0.7f, 0);
            root.AddComponent<Vitals>();
            root.AddComponent<StatusEffects>();
            root.AddComponent<Combatant>();
            root.AddComponent<Npc>();
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, NpcPrefabPath);
            Object.DestroyImmediate(root);
            npcPrefab = prefab.GetComponent<NetworkObject>();
            TestPlaneBuilder.RegisterPrefab(npcPrefab);
            extraPrefabs.Clear();
            BuildExtraPrefabs();
            // FishNet keys spawnable prefabs by a hash of their asset path; set them for the new prefabs.
            AssetDatabase.SaveAssets();
            RefreshFishNetPrefabs();
        }

        static partial void BuildExtraPrefabs();

        /// <summary>FishNet's own "refresh default prefabs" (internal, so by reflection).</summary>
        public static void RefreshFishNetPrefabs()
        {
            foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = asm.GetType("FishNet.Editing.PrefabCollectionGenerator.Generator");
                if (t == null) continue;
                var m = t.GetMethod("GenerateFull", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                m?.Invoke(null, new object[] { null, true, true });
                Debug.Log("[WaterRoad] FishNet prefabs refreshed");
                return;
            }
            Debug.LogWarning("[WaterRoad] FishNet prefab generator not found");
        }

        static void AddSetPieceExclusions()
        {
            exclusions.Add((new Vector2(DenSpot.x, DenSpot.z), 18f));
            MoreExclusions();
        }

        static partial void MoreExclusions();

        static float FlattenSetPieces(float h, float x, float z)
        {
            h = Flatten(h, x, z, DenSpot, 10f, 20f, -1f);
            MoreFlatten(ref h, x, z);
            return h;
        }

        static partial void MoreFlatten(ref float h, float x, float z);

        static void BuildSetPieces(Terrain terrain)
        {
            var root = new GameObject("Spawners").transform;
            // Feral boars along both banks, harder the further from the village. The first three sit
            // just past the first monolith's safe zone, so there is something to fight from the start.
            // Between the Waking Stone and the Ford they are calm: each fights alone and none runs off,
            // a gentle first fight (Bruce 12-13).
            Spawner(root, terrain, "Boars Near A", "feral_boar", 192, 48, 1, 1, 3, 10).calm = true;
            Spawner(root, terrain, "Boars Near B", "feral_boar", 175, 110, 1, 1, 3, 10).calm = true;
            Spawner(root, terrain, "Boars Near C", "feral_boar", 282, 55, 1, 2, 3, 12).calm = true;
            Spawner(root, terrain, "Boars A", "feral_boar", 330, 45, 1, 2, 3, 12).calm = true;
            Spawner(root, terrain, "Boars B", "feral_boar", 345, 150, 1, 2, 3, 12).calm = true;
            Spawner(root, terrain, "Boars C", "feral_boar", 420, 95, 2, 2, 3, 14).calm = true;
            Spawner(root, terrain, "Boars D", "feral_boar", 600, -50, 2, 3, 3, 14);
            Spawner(root, terrain, "Boars E", "feral_boar", 660, 65, 3, 3, 3, 14);
            Spawner(root, terrain, "Boars F", "feral_boar", 700, -95, 3, 4, 3, 14);
            Spawner(root, terrain, "Boars G", "feral_boar", 1012, 95, 4, 5, 3, 14);   // clear of the Edge
            // Wolf packs deeper in, and the den under the mountains.
            Spawner(root, terrain, "Wolves A", "grey_wolf", 620, 125, 3, 3, 3, 8, true);
            Spawner(root, terrain, "Wolves B", "grey_wolf", 780, -60, 4, 4, 3, 8, true);
            Spawner(root, terrain, "Wolves C", "grey_wolf", 905, -120, 4, 5, 3, 8, true);
            Spawner(root, terrain, "Den Wolves", "grey_wolf", DenSpot.x, DenSpot.z - WorldLayout.RiverZ(DenSpot.x), 5, 5, 3, 7, true, "den");
            Spawner(root, terrain, "Den Mother", "grey_wolf", DenSpot.x + 3, DenSpot.z - WorldLayout.RiverZ(DenSpot.x) + 4, 6, 6, 1, 2, true, "den", "the Den Mother", 300);
            // Eels in the river.
            Spawner(root, terrain, "Eels A", "river_eel", 300, 0, 1, 2, 2, 6);
            Spawner(root, terrain, "Eels B", "river_eel", 560, 0, 2, 3, 2, 6);
            Spawner(root, terrain, "Eels C", "river_eel", 760, 0, 3, 4, 2, 6);
            Spawner(root, terrain, "Eels D", "river_eel", 1010, 0, 4, 5, 2, 6);

            // The den: a ring of rocks against the slope.
            var den = new GameObject("Wolf Den").transform;
            Material rock = Mat("Rock", StoneGrey, 0.2f);
            var pm = new ProcMesh(Seed + 900, 1);
            for (int k = 0; k < 11; k++)
            {
                float a = k * Mathf.PI * 2f / 14f + 0.4f;
                pm.Blob(0, new Vector3(Mathf.Cos(a) * 9f, 0.8f, Mathf.Sin(a) * 9f), new Vector3(3.2f, 2.4f + (k % 3), 2.8f), 0.3f);
            }
            var denMesh = MeshObject("Den Rocks", pm, "DenRocks", new[] { rock }, den);
            Vector3 dp = DenSpot; dp.y = terrain.SampleHeight(dp);
            den.position = dp;
            denMesh.AddComponent<MeshCollider>().sharedMesh = denMesh.GetComponent<MeshFilter>().sharedMesh;
            AddWorldMarker(den.gameObject, "wolf_den", "the wolf den", 12f).discoverable = true;

            MoreSetPieces(terrain);
        }

        static partial void MoreSetPieces(Terrain terrain);

        /// <summary>A spawner at x along the river, offset metres north (+) or south (-) of its centre line.</summary>
        static NpcSpawner Spawner(Transform root, Terrain terrain, string name, string enemy, float x, float bankOffset,
            int minL, int maxL, int count, float radius, bool camp = false, string campId = null, string nameOverride = null, float respawn = 90f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root);
            Vector3 p = WorldLayout.OnBank(x, bankOffset);
            p.y = terrain.SampleHeight(p);
            go.transform.position = p;
            var s = go.AddComponent<NpcSpawner>();
            s.enemyId = enemy; s.minLevel = minL; s.maxLevel = maxL; s.count = count; s.radius = radius;
            s.linkedCamp = camp; s.campId = campId; s.nameOverride = nameOverride; s.respawnSeconds = respawn;
            exclusions.Add((new Vector2(p.x, p.z), Mathf.Min(radius, 6f)));
            return s;
        }

        static void ConfigureServer(GameObject networkManager)
        {
            var server = networkManager.GetComponent<WaterRoad.Server.GameServer>();
            var so = new SerializedObject(server);
            so.FindProperty("npcPrefab").objectReferenceValue = npcPrefab;
            var extras = so.FindProperty("extraPrefabs");
            extras.arraySize = extraPrefabs.Count;
            for (int i = 0; i < extraPrefabs.Count; i++) extras.GetArrayElementAtIndex(i).objectReferenceValue = extraPrefabs[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
