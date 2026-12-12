using System.IO;
using FishNet.Component.Transforming;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Managing.Timing;
using FishNet.Managing.Transporting;
using FishNet.Object;
using FishNet.Transporting.Tugboat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// Milestone 1: builds the network test plane from code, so it can be rebuilt rather
    /// than hand-edited. Water Road > Build Test Plane.
    /// </summary>
    public static class TestPlaneBuilder
    {
        public const string Root = "Assets/WaterRoad";
        public const string ScenePath = Root + "/Scenes/TestPlane.unity";
        public const string PlayerPath = Root + "/Prefabs/Player.prefab";
        const string MatDir = Root + "/Materials";
        const ushort TickRate = 20;

        [MenuItem("Water Road/Build Test Plane")]
        public static void Build()
        {
            foreach (var d in new[] { "Scenes", "Prefabs", "Materials" })
                Directory.CreateDirectory(Path.Combine(Root, d));

            Material ground = Mat("Ground", new Color32(0x4F, 0x6B, 0x3A, 255));
            Material stone = Mat("Stone", new Color32(0x8A, 0x84, 0x78, 255));
            Material player = Mat("Player", Color.white);
            Material nose = Mat("Nose", new Color32(0x2E, 0x46, 0x30, 255));

            GameDataBuilder.Build();
            NetworkObject playerPrefab = BuildPlayer(player, nose);
            RegisterPrefab(playerPrefab);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50, -30, 0);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.62f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.45f, 0.45f, 0.4f);
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.22f, 0.2f);

            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            camGo.transform.SetPositionAndRotation(new Vector3(0, 12, -18), Quaternion.Euler(30, 0, 0));

            var plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            plane.name = "Ground";
            plane.transform.localScale = new Vector3(10, 1, 10); // 100 m square
            plane.GetComponent<Renderer>().sharedMaterial = ground;

            // Stones on a ring so movement reads against something.
            var markers = new GameObject("Markers").transform;
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI * 2f / 12f;
                var s = GameObject.CreatePrimitive(PrimitiveType.Cube);
                s.name = $"Stone {i}";
                s.transform.SetParent(markers);
                s.transform.position = new Vector3(Mathf.Cos(a) * 20f, 1f, Mathf.Sin(a) * 20f);
                s.transform.localScale = new Vector3(1.2f, 2f + (i % 3), 1.2f);
                s.GetComponent<Renderer>().sharedMaterial = stone;
            }

            var spawns = new Transform[4];
            var spawnRoot = new GameObject("Spawns").transform;
            for (int i = 0; i < spawns.Length; i++)
            {
                var t = new GameObject($"Spawn {i}").transform;
                t.SetParent(spawnRoot);
                float a = i * Mathf.PI * 0.5f;
                t.position = new Vector3(Mathf.Cos(a) * 4f, 1.1f, Mathf.Sin(a) * 4f);
                t.rotation = Quaternion.LookRotation(new Vector3(-t.position.x, 0, -t.position.z));
                spawns[i] = t;
            }

            CreateNetworkManager(playerPrefab, spawns);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[WaterRoad] Test plane built: " + ScenePath);
        }

        /// <summary>The NetworkManager object every scene uses: transport, tick rate, server, client flow and HUD.</summary>
        public static GameObject CreateNetworkManager(NetworkObject playerPrefab, Transform[] spawns)
        {
            var nmGo = new GameObject("NetworkManager");
            var nm = nmGo.AddComponent<NetworkManager>();
            var tm = nmGo.AddComponent<TransportManager>();
            var tug = nmGo.AddComponent<Tugboat>();
            tm.Transport = tug;
            var time = nmGo.AddComponent<TimeManager>();
            var so = new SerializedObject(time);
            so.FindProperty("_tickRate").intValue = TickRate;
            so.ApplyModifiedPropertiesWithoutUndo();
            var nmSo = new SerializedObject(nm);
            var sp = nmSo.FindProperty("_spawnablePrefabs");
            if (sp != null)
            {
                sp.objectReferenceValue = AssetDatabase.LoadAssetAtPath<DefaultPrefabObjects>("Assets/DefaultPrefabObjects.asset");
                nmSo.ApplyModifiedPropertiesWithoutUndo();
            }
            // Players are spawned by GameServer once they log in and pick a character.
            var server = nmGo.AddComponent<WaterRoad.Server.GameServer>();
            var serverSo = new SerializedObject(server);
            serverSo.FindProperty("networkManager").objectReferenceValue = nm;
            serverSo.FindProperty("playerPrefab").objectReferenceValue = playerPrefab;
            var spawnsProp = serverSo.FindProperty("spawns");
            spawnsProp.arraySize = spawns.Length;
            for (int i = 0; i < spawns.Length; i++) spawnsProp.GetArrayElementAtIndex(i).objectReferenceValue = spawns[i];
            serverSo.ApplyModifiedPropertiesWithoutUndo();
            var flow = nmGo.AddComponent<ClientFlow>();
            var flowSo = new SerializedObject(flow);
            flowSo.FindProperty("networkManager").objectReferenceValue = nm;
            flowSo.ApplyModifiedPropertiesWithoutUndo();
            var boot = nmGo.AddComponent<NetworkBootstrap>();
            var bootSo = new SerializedObject(boot);
            bootSo.FindProperty("networkManager").objectReferenceValue = nm;
            bootSo.ApplyModifiedPropertiesWithoutUndo();

            nmGo.AddComponent<Hud>();
            nmGo.AddComponent<BotScript>();
            return nmGo;
        }

        public static NetworkObject BuildPlayer(Material body, Material noseMat)
        {
            var root = new GameObject("Player");
            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0, 0.9f, 0);
            var nob = root.AddComponent<NetworkObject>();
            var nt = root.AddComponent<NetworkTransform>(); // client authoritative by default
            root.AddComponent<PlayerMotor>();
            root.AddComponent<WaterRoad.Combat.Vitals>();
            root.AddComponent<WaterRoad.Combat.StatusEffects>();
            root.AddComponent<PlayerActions>();
            root.AddComponent<WaterRoad.Combat.Combatant>();
            root.AddComponent<PlayerCharacter>();
            ExtendPlayer?.Invoke(root);

            var capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            capsule.name = "Body";
            Object.DestroyImmediate(capsule.GetComponent<Collider>());
            capsule.transform.SetParent(root.transform, false);
            capsule.transform.localPosition = new Vector3(0, 0.9f, 0);
            capsule.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);
            capsule.GetComponent<Renderer>().sharedMaterial = body;

            var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
            nose.name = "Facing";
            Object.DestroyImmediate(nose.GetComponent<Collider>());
            nose.transform.SetParent(root.transform, false);
            nose.transform.localPosition = new Vector3(0, 1.45f, 0.35f);
            nose.transform.localScale = new Vector3(0.25f, 0.15f, 0.25f);
            nose.GetComponent<Renderer>().sharedMaterial = noseMat;

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PlayerPath);
            Object.DestroyImmediate(root);
            return prefab.GetComponent<NetworkObject>();
        }

        /// <summary>Later milestones add their player components here.</summary>
        public static System.Action<GameObject> ExtendPlayer;

        public static void RegisterPrefab(NetworkObject prefab)
        {
            var dpo = AssetDatabase.LoadAssetAtPath<DefaultPrefabObjects>("Assets/DefaultPrefabObjects.asset");
            if (dpo == null) return;
            dpo.AddObject(prefab, checkForDuplicates: true);
            EditorUtility.SetDirty(dpo);
        }

        public static Material Mat(string name, Color color)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", 0.15f);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
