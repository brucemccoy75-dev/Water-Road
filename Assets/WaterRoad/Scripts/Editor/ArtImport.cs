using UnityEditor;
using UnityEngine;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// Import rules for the Blender art in Assets/WaterRoad/Art: meshes plus material slots, and every
    /// slot swapped for the game's own palette material of the same name (Assets/WaterRoad/Materials/Bark.mat
    /// for a Blender material "Bark"), so the art always matches the rest of the world.
    /// </summary>
    public sealed class ArtImport : AssetPostprocessor
    {
        public const string ArtDir = "Assets/WaterRoad/Art/";
        public const string MaterialDir = "Assets/WaterRoad/Materials/";
        // The third-party nature pack keeps its own materials (WorldBuilder.Nature rebuilds them).
        public const string NatureDir = "Assets/WaterRoad/Art/Nature/";
        // KayKit's CC0 dungeon kit and skeletons (Kay Lousberg): no materials of their own (WorldBuilder.Dungeon
        // gives them the dungeon's), readable meshes for colliders, and the skeletons' clips as legacy animation.
        public const string KayKitDir = "Assets/WaterRoad/Art/KayKit/";

        // Quaternius' CC0 Universal Base Characters + Modular Character Outfits (free tiers), on test only
        // (Water Road > Build Modular Humans): Humanoid rigs, no materials, readable so the builder can cut
        // the head out of the full body.
        public const string QuaterniusDir = "Assets/WaterRoad/Art/Quaternius/";

        bool Ours => assetPath.StartsWith(ArtDir) && !assetPath.StartsWith(NatureDir) && !assetPath.StartsWith(KayKitDir) && !assetPath.StartsWith(QuaterniusDir);

        // The CGTrader skeleton (free to use, not to redistribute: gitignored, Tools/import_store_assets.py
        // skeleton). One 1323-frame take at 30 fps, cut here into legacy clips; the frame ranges were read
        // off the take (pose jumps between moves) and checked on a contact sheet, in Blender's numbering
        // (the take's first frame is 1). Loops are in place, no root motion.
        public const string SkeletonDir = "Assets/ThirdParty/Skeleton/";
        public const string SkeletonFbx = SkeletonDir + "skeleton_animated.FBX";
        public static readonly (string name, int first, int last, bool loop)[] SkeletonClips =
        {
            ("death", 1, 49, false),
            ("attack_swipe", 50, 98, false),
            ("shuffle", 99, 190, true),
            ("idle", 191, 460, true),
            ("idle_hunched", 461, 568, true),
            ("jump", 628, 640, false),
            ("rise", 641, 831, false),
            ("getup_front", 832, 891, false),
            ("getup_back", 892, 952, false),
            ("getup_crouch", 953, 981, false),
            ("attack_overhead", 982, 1013, false),
            ("attack_lunge", 1014, 1103, false),
            ("attack_chop", 1104, 1143, false),
            ("run", 1144, 1175, true),
            ("walk", 1176, 1204, true),
            ("walk_b", 1205, 1239, true),
            ("hit", 1240, 1309, false),
        };

        void OnPreprocessAnimation()
        {
            if (assetPath != SkeletonFbx) return;
            var imp = (ModelImporter)assetImporter;
            var takes = imp.defaultClipAnimations;
            if (takes == null || takes.Length == 0) return;
            float offset = takes[0].firstFrame - 1f;
            var clips = new ModelImporterClipAnimation[SkeletonClips.Length];
            for (int i = 0; i < clips.Length; i++)
            {
                var (name, first, last, loop) = SkeletonClips[i];
                clips[i] = new ModelImporterClipAnimation
                {
                    name = name, takeName = takes[0].takeName,
                    firstFrame = first + offset, lastFrame = last + offset,
                    loopTime = loop, wrapMode = loop ? WrapMode.Loop : WrapMode.Once,
                };
            }
            imp.clipAnimations = clips;
        }

        void OnPreprocessModel()
        {
            if (assetPath == SkeletonFbx)
            {
                var sk = (ModelImporter)assetImporter;
                sk.materialImportMode = ModelImporterMaterialImportMode.None;
                sk.importCameras = false;
                sk.importLights = false;
                sk.animationType = ModelImporterAnimationType.Legacy;
                sk.importAnimation = true;
                sk.isReadable = false;
                return;
            }
            if (assetPath.StartsWith(KayKitDir))
            {
                var kk = (ModelImporter)assetImporter;
                kk.materialImportMode = ModelImporterMaterialImportMode.None;
                kk.importCameras = false;
                kk.importLights = false;
                kk.isReadable = true;
                bool rigged = assetPath.Contains("/Skeletons/Skeleton_") && System.Array.IndexOf(KayKitBodies, System.IO.Path.GetFileNameWithoutExtension(assetPath)) >= 0;
                kk.animationType = rigged ? ModelImporterAnimationType.Legacy : ModelImporterAnimationType.None;
                kk.importAnimation = rigged;
                return;
            }
            if (assetPath.StartsWith(QuaterniusDir))
            {
                var q = (ModelImporter)assetImporter;
                q.materialImportMode = ModelImporterMaterialImportMode.None;
                q.importCameras = false;
                q.importLights = false;
                q.importAnimation = false;
                q.isReadable = true;
                q.importBlendShapes = true;
                q.animationType = ModelImporterAnimationType.Human;
                q.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                return;
            }
            if (!Ours) return;
            var imp = (ModelImporter)assetImporter;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            imp.materialLocation = ModelImporterMaterialLocation.InPrefab;
            imp.importAnimation = false;
            imp.importCameras = false;
            imp.importLights = false;
            imp.isReadable = false;
        }

        public static readonly string[] KayKitBodies = { "Skeleton_Minion", "Skeleton_Warrior", "Skeleton_Rogue", "Skeleton_Mage" };

        void OnPostprocessModel(GameObject root)
        {
            if (!Ours) return;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string name = mats[i].name;
                    int dot = name.LastIndexOf('.');
                    if (dot > 0 && int.TryParse(name.Substring(dot + 1), out _)) name = name.Substring(0, dot);
                    var palette = AssetDatabase.LoadAssetAtPath<Material>(MaterialDir + name + ".mat");
                    if (palette != null) mats[i] = palette;
                    else Debug.LogWarning($"[WaterRoad] art {assetPath}: no palette material {name}");
                }
                r.sharedMaterials = mats;
            }
        }

        /// <summary>Re-import every model under Art (after the palette materials exist).</summary>
        public static void ReimportAll()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { ArtDir.TrimEnd('/') }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.StartsWith(NatureDir) && !path.StartsWith(KayKitDir) && !path.StartsWith(QuaterniusDir)) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
        }

        public static string Describe(string path)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
                if (o is Mesh m) sb.Append($"{m.name} sub={m.subMeshCount} c={m.bounds.center:F2} s={m.bounds.size:F2}; ");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model != null)
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                {
                    sb.Append(r.name + "[");
                    foreach (var m in r.sharedMaterials) sb.Append((m != null ? AssetDatabase.GetAssetPath(m).Replace(MaterialDir, "") : "null") + ",");
                    sb.Append("] ");
                }
            return sb.ToString();
        }
    }
}
