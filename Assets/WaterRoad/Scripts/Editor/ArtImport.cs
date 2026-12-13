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

        bool Ours => assetPath.StartsWith(ArtDir) && !assetPath.StartsWith(NatureDir) && !assetPath.StartsWith(KayKitDir);

        void OnPreprocessModel()
        {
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
                if (!path.StartsWith(NatureDir) && !path.StartsWith(KayKitDir)) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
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
