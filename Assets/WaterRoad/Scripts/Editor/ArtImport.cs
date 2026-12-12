using UnityEditor;
using UnityEngine;

namespace WaterRoad.EditorTools
{
    /// <summary>Import rules for the Blender art in Assets/WaterRoad/Art: meshes only, our materials are assigned in code.</summary>
    public sealed class ArtImport : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith("Assets/WaterRoad/Art/")) return;
            var imp = (ModelImporter)assetImporter;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.importAnimation = false;
            imp.importCameras = false;
            imp.importLights = false;
            imp.isReadable = false;
        }

        public static string Describe(string path)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (o is Mesh m) sb.Append($"{m.name} sub={m.subMeshCount} tris={m.triangles.Length / 3} c={m.bounds.center:F2} s={m.bounds.size:F2}; ");
                if (o is GameObject g && g.transform.parent != null) sb.Append($"{g.name} scale={g.transform.localScale:F2} rot={g.transform.localEulerAngles:F0}; ");
            }
            return sb.ToString();
        }
    }
}
