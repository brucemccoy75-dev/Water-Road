using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using WaterRoad.World;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// The maze's hedges (Bruce 12-24): overgrown, with real leaves, the Reborn's iron ribs grown through them, thorny
    /// canes and a few roses. Art/Blender/hedges.py makes the bodies in place and says where each set of leaves goes
    /// (HedgeLayout). The leaves are a few meshes used hundreds of times; far off they are gone and the dark body, which
    /// has a leaf pattern drawn on it, stands for them. The boxes you bump into are EstateLayout.Hedges, as before.
    /// </summary>
    public static partial class WorldBuilder
    {
        public const string HedgesFbx = "Assets/WaterRoad/Art/Hedges.fbx";

        static void HedgeMaterials()
        {
            var core = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Materials/Hedge Core.mat");
            if (core != null && core.HasProperty("_Pattern")) { core.SetFloat("_Pattern", 3f); core.SetFloat("_PatternSize", 0.8f); core.SetFloat("_Smoothness", 0f); EditorUtility.SetDirty(core); }
            var leaf = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Materials/Hedge Leaf.mat");
            var card = AssetDatabase.LoadAssetAtPath<Texture>($"{Root}/Art/Nature/Textures/Leaves_NormalTree.png");
            if (leaf == null) return;
            Look.Apply(leaf, Look.Kind.Foliage);
            leaf.SetFloat("_GradeHeight", 3.5f); leaf.SetFloat("_GradeDark", 0.4f);
            leaf.SetTexture("_BaseMap", card);
            leaf.SetFloat("_Cutoff", card != null ? 0.42f : 0f);
            leaf.SetFloat("_Cull", (float)CullMode.Off);
            if (leaf.HasProperty("_Pattern")) { leaf.SetFloat("_Pattern", 3f); leaf.SetFloat("_PatternSize", 1.6f); }   // sunlit and shaded patches across the cards
            EditorUtility.SetDirty(leaf);
            if (card == null) Debug.LogWarning("[WaterRoad] hedges: no leaf picture in the nature pack");
        }

        /// <summary>False if the art isn't there (the plain hedges are used instead).</summary>
        static bool BuildHedges(Transform maze, Vector3 origin, float turn)
        {
            if (ArtMesh(HedgesFbx, "Hedge_Maze_00") == null) { Debug.LogWarning("[WaterRoad] no " + HedgesFbx + ": run Art/Blender/hedges.py"); return false; }
            HedgeMaterials();
            void Still(GameObject go)
            {
                go.isStatic = true;
                // The stylized shader reads each object's own origin for its base shading; batching would bake it away.
                GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(go) & ~StaticEditorFlags.BatchingStatic);
            }
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 2; j++)
                {
                    var body = ArtPiece(HedgesFbx, $"Hedge_Maze_{i}{j}", maze);
                    if (body == null) continue;
                    body.transform.SetPositionAndRotation(origin, Quaternion.Euler(0, turn, 0));
                    Still(body);
                }
            float[] d = HedgeLayout.Leaves;
            for (int i = 0; i + 4 < d.Length; i += 5)
            {
                int kind = (int)d[i + 4];
                var go = ArtPiece(HedgesFbx, "Hedge_Leaf_" + (kind == 4 ? "End" : kind.ToString()), maze);
                if (go == null) continue;
                Vector2 w = EstateLayout.World(d[i], d[i + 1]);
                go.transform.SetPositionAndRotation(new Vector3(w.x, origin.y, w.y), Quaternion.Euler(0, d[i + 2] + turn, 0));
                go.transform.localScale = new Vector3(d[i + 3], 1f, 1f);
                var r = go.GetComponent<MeshRenderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;   // the body underneath casts the hedge's shadow
                var lod = go.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(0.04f, new Renderer[] { r }) });
                lod.RecalculateBounds();
                Still(go);
            }
            Debug.Log($"[WaterRoad] hedges: {d.Length / 5} sets of leaves");
            return true;
        }
    }
}
