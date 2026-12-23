using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// Water Road > Build Animals: makes the game's wolf, boar, bear, deer (doe and stag) and rabbit
    /// bodies from Bruce's "Animal pack deluxe" (janpec). Each gets the Water Road shader with the
    /// pack's painted texture, a small animator (Idle, Walk, Run, Attack, Die, Howl, Eat; NpcVisual
    /// cross-fades between them by name) and is saved to Resources/Animals/&lt;Name&gt;.
    ///
    /// The pack is paid and the repo is public, so it reads and writes only under the gitignored
    /// Assets/ThirdParty. On a fresh clone: python Tools/import_store_assets.py animals, then this menu.
    /// Without the output, the animals keep their blocked-out bodies.
    /// </summary>
    public static class AnimalBuilder
    {
        const string Pack = "Assets/ThirdParty/Animals/Animal pack deluxe";
        const string Out = "Assets/ThirdParty/Animals/Built";
        const string Res = Out + "/Resources/Animals";

        /// <summary>One body: the pack prefab, the clip files, and how long the animal is nose to tail (m).</summary>
        sealed class Spec
        {
            public string name, prefab, idle, walk, run, attack, die, howl, eat;
            public float length;
            public string find;   // a critter: the first pack prefab whose name holds this, every clip file that starts with it
        }

        static readonly Spec[] Specs =
        {
            new Spec { name = "Wolf", prefab = "Wolf_prefab", idle = "Wolf_IdleA", walk = "Wolf_Walk", run = "Wolf_Run", attack = "Wolf_Attack", die = "Wolf_Die", howl = "Wolf_Howl", eat = "Wolf_Eat", length = 1.55f },
            new Spec { name = "Boar", prefab = "Wild_boar_prefab", idle = "WildBoar_Idle", walk = "WildBoar_Walk", run = "WildBoar_Run", attack = "WildBoar_Attack", die = "WildBoar_Die", eat = "WildBoar_Eat", length = 1.45f },
            new Spec { name = "Bear", prefab = "Brown_bear_prefab", idle = "Bear_Idle", walk = "Bear_Walk", run = "Bear_Run", attack = "Bear_Attack", die = "Bear_Die", eat = "Bear_Eat", length = 2.3f },
            new Spec { name = "Deer", prefab = "Deer_prefab", idle = "Deer_Idle", walk = "Deer_Walk", run = "Deer_Run", die = "Deer_Die", eat = "Deer_Eat", length = 1.75f },
            new Spec { name = "DeerStag", prefab = "Deer_male_prefab", idle = "Deer_Idle", walk = "Deer_Walk", run = "Deer_Run", die = "Deer_Die", eat = "Deer_Eat", length = 1.9f },
            new Spec { name = "Rabbit", prefab = "Wild_rabbit_prefab", idle = "WildRabbit_Idle", walk = "WildRabbit_Walk", run = "WildRabbit_Run", die = "WildRabbit_Die", eat = "WildRabbit_Eat", length = 0.45f },
            // Ambient critters (World/Critters.cs): never fought, only there to make the world feel alive.
            new Spec { name = "Pike", find = "pike", length = 0.85f },
            new Spec { name = "Perch", find = "perch", length = 0.32f },
            new Spec { name = "Salmon", find = "salmon", length = 0.7f },
            new Spec { name = "Crab", find = "crab", length = 0.28f },
            new Spec { name = "Butterfly", find = "butterfly", length = 0.14f },
            new Spec { name = "Scorpion", find = "scorpion", length = 0.3f },
            new Spec { name = "Snail", find = "snail", length = 0.16f },
        };

        /// <summary>A critter's pack prefab: the first in Prefabs whose name holds the word.</summary>
        static string FindPrefab(string word)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { Pack + "/Prefabs" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path).ToLowerInvariant().Contains(word)) return path;
            }
            return null;
        }

        /// <summary>A critter's clips by state name: "Pike_Swim.fbx" plays as "Swim".</summary>
        static IEnumerable<(string state, string clip)> FindClips(string word)
        {
            foreach (string f in Directory.GetFiles(Pack + "/Animations", "*.fbx"))
            {
                string n = Path.GetFileNameWithoutExtension(f);
                if (!n.ToLowerInvariant().StartsWith(word)) continue;
                string tail = n.Contains("_") ? n.Substring(n.LastIndexOf('_') + 1) : "Idle";
                tail = new string(tail.Where(char.IsLetter).ToArray());
                if (tail.Length == 0) continue;
                yield return (char.ToUpperInvariant(tail[0]) + tail.Substring(1).ToLowerInvariant(), n);
            }
        }

        [MenuItem("Water Road/Build Animals")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(Pack))
            {
                Debug.LogWarning($"[WaterRoad] animals: no pack at {Pack}. Run: python Tools/import_store_assets.py animals");
                return;
            }
            Directory.CreateDirectory(Res);
            Directory.CreateDirectory(Out + "/Materials");
            AssetDatabase.Refresh();
            var log = new List<string>();
            foreach (Spec s in Specs) log.Add(BuildOne(s));
            AssetDatabase.SaveAssets();
            Debug.Log("[WaterRoad] animals built\n" + string.Join("\n", log));
        }

        static string ClipPath(string clip) => $"{Pack}/Animations/{clip}.fbx";

        /// <summary>The clip in a pack animation file, with looping switched on for the loops.</summary>
        static AnimationClip Clip(string clip, bool loop)
        {
            if (string.IsNullOrEmpty(clip)) return null;
            string path = ClipPath(clip);
            if (AssetImporter.GetAtPath(path) is ModelImporter imp)
            {
                ModelImporterClipAnimation[] clips = imp.clipAnimations;
                if (clips == null || clips.Length == 0) clips = imp.defaultClipAnimations;
                bool dirty = false;
                foreach (var c in clips)
                    if (c.loopTime != loop) { c.loopTime = loop; dirty = true; }
                if (dirty) { imp.clipAnimations = clips; imp.SaveAndReimport(); }
            }
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        }

        static AnimatorController Controller(Spec s)
        {
            string path = $"{Res}/{s.name}.controller";
            AssetDatabase.DeleteAsset(path);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            (string state, string clip, bool loop)[] states =
            {
                ("Idle", s.idle, true), ("Walk", s.walk, true), ("Run", s.run, true), ("Eat", s.eat, true),
                ("Attack", s.attack, false), ("Die", s.die, false), ("Howl", s.howl, false),
            };
            if (s.find != null)
                states = FindClips(s.find).Select(sc => (sc.state, sc.clip, sc.state != "Die" && sc.state != "Attack")).ToArray();
            var seen = new HashSet<string>();
            int i = 0;
            foreach (var (state, clip, loop) in states)
            {
                if (!seen.Add(state)) continue;
                AnimationClip c = Clip(clip, loop);
                if (c == null) continue;
                AnimatorState st = sm.AddState(state, new Vector3(300, i++ * 70));
                st.motion = c;
                if (state == "Idle" || (s.find != null && sm.defaultState == null)) sm.defaultState = st;
            }
            return ctrl;
        }

        static Material Mat(Spec s, Material src, int index)
        {
            string path = $"{Out}/Materials/{s.name}_{index}.mat";
            Texture tex = src == null ? null : src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : null;
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(WaterRoad.World.Look.Shader());
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = WaterRoad.World.Look.Shader();
            m.SetColor("_BaseColor", Color.white);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            m.SetFloat("_Smoothness", 0.08f);
            WaterRoad.World.Look.Apply(m, WaterRoad.World.Look.Kind.Person);
            // Cut-out parts (the butterfly's wings are painted cards): without this they flew as solid squares.
            bool cut = src != null && src.IsKeywordEnabled("_ALPHATEST_ON");
            m.SetFloat("_Cutoff", cut ? 0.42f : 0f);
            m.SetFloat("_Cull", cut ? 0f : 2f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static string BuildOne(Spec s)
        {
            string src = s.find != null ? FindPrefab(s.find) : $"{Pack}/Prefabs/{s.prefab}.prefab";
            if (src == null) return $"{s.name}: no prefab with '{s.find}' in its name";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(src);
            if (prefab == null) return $"{s.name}: missing {src}";

            var root = new GameObject(s.name);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (Rigidbody r in model.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(r);
            foreach (MonoBehaviour mb in model.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(mb);

            // Our shader, their paint. Disabled parts (the doe's antlers) stay out.
            int tris = 0, mi = 0;
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.gameObject.activeInHierarchy) { Object.DestroyImmediate(r.gameObject); continue; }
                Material[] mats = r.sharedMaterials;
                for (int k = 0; k < mats.Length; k++) mats[k] = Mat(s, mats[k], mi++);
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                Mesh mesh = r is SkinnedMeshRenderer smr ? smr.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh != null) tris += mesh.triangles.Length / 3;
                if (r is SkinnedMeshRenderer sk) sk.updateWhenOffscreen = false;
            }

            // Scale to its length nose to tail, feet on the ground at the origin.
            Bounds b = Measure(model);
            float len = Mathf.Max(b.size.x, b.size.z);
            float k2 = len > 0.01f ? s.length / len : 1f;
            model.transform.localScale *= k2;
            b = Measure(model);
            model.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
            b = Measure(model);

            Animator anim = model.GetComponentInChildren<Animator>();
            if (anim == null) anim = model.AddComponent<Animator>();
            anim.runtimeAnimatorController = Controller(s);
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            if (s.find != null) foreach (Renderer r in root.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            string path = $"{Res}/{s.name}.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return $"{s.name}: {tris} tris, {b.size.x:F2} x {b.size.y:F2} x {b.size.z:F2} m (scale {k2:F3}), longest along {(b.size.z >= b.size.x ? "z" : "X: check facing")}";
        }

        static Bounds Measure(GameObject go)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            b.center -= go.transform.parent != null ? go.transform.parent.position : Vector3.zero;
            return b;
        }
    }
}
