using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using WaterRoad.World;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// The woods dressed with Quaternius' Stylized Nature MegaKit (free Standard tier, CC0, in
    /// Art/Nature): pines, broadleaves, twisted old trees, dead trees, ferns, plants, mushrooms, grass,
    /// flowers and rocks. Every model is rebuilt as a prefab on the game's own stylized shader (tinted
    /// down to the valley's palette, leaf cards cut out and double-sided, wind sway), with one LOD that
    /// culls in the fog and a capsule round the trunk. If the pack is missing the procedural kit stays.
    /// </summary>
    public static partial class WorldBuilder
    {
        const string NatureModels = Root + "/Art/Nature/Models";
        const string NatureMats = Root + "/Art/Nature/Materials";

        static bool NatureReady => AssetDatabase.LoadAssetAtPath<GameObject>($"{NatureModels}/CommonTree_1.fbx") != null;

        // Tints that pull the pack's bright storybook colours toward the valley's muted palette.
        static readonly Color LeafTint = new Color(0.78f, 0.86f, 0.74f);
        static readonly Color BarkTint = new Color(0.66f, 0.64f, 0.62f);
        static readonly Color PlantTint = new Color(0.74f, 0.84f, 0.72f);
        static readonly Color RockTint = new Color(0.86f, 0.86f, 0.84f);
        static readonly Color DryBarkTint = new Color(0.8f, 0.72f, 0.6f);

        static readonly Dictionary<string, Material> natureMatCache = new Dictionary<string, Material>();

        static Material NatureMat(Material src, Look.Kind kind, Color leafTint, string suffix)
        {
            string n = src != null ? src.name.Replace(" (Instance)", "") : "Leaves";
            bool card = n.Contains("Lea") || n.Contains("Grass") || n.Contains("Flower") || n.Contains("Clover");
            bool bark = n.StartsWith("Bark");
            bool rock = n.Contains("Rock");
            string key = n + suffix;
            if (natureMatCache.TryGetValue(key, out var cached) && cached != null) return cached;
            if (!AssetDatabase.IsValidFolder(NatureMats)) AssetDatabase.CreateFolder(Root + "/Art/Nature", "Materials");
            string path = $"{NatureMats}/{key}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Look.Shader()); AssetDatabase.CreateAsset(m, path); }
            m.shader = Look.Shader();
            Texture tex = src != null ? src.mainTexture : null;
            Color baseC = src != null && src.HasProperty("_Color") ? src.GetColor("_Color") : src != null && src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : Color.white;
            if (tex != null) baseC = Color.white;
            bool dry = suffix.StartsWith("_Dry");   // the forest edge: sun-bleached bark, straw grass
            Color tint = bark ? (dry ? DryBarkTint : BarkTint) : rock ? RockTint : leafTint;
            if (n.Contains("Grass")) tint = dry ? Color.Lerp(DryGrass, Sage, 0.3f) * 1.05f : Color.Lerp(Sage, Moss, 0.45f) * 1.15f;
            // Leaf atlases come in a coloured cut (_C) and a white one: take the white one and colour it
            // from the palette, so the woods are the valley's greens and not the pack's autumn reds.
            if (tex != null && tex.name.EndsWith("_C"))
            {
                var mask = AssetDatabase.LoadAssetAtPath<Texture>($"{Root}/Art/Nature/Textures/{tex.name.Substring(0, tex.name.Length - 2)}.png");
                if (mask != null) { tex = mask; tint = leafTint; }
            }
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", new Color(baseC.r * tint.r, baseC.g * tint.g, baseC.b * tint.b, 1f));
            m.SetFloat("_Smoothness", rock ? 0.12f : 0.06f);
            m.SetColor("_EmissionColor", Color.black);
            Look.Apply(m, kind);
            m.SetFloat("_Cutoff", card && tex != null ? 0.42f : 0f);
            m.SetFloat("_Cull", card ? (float)CullMode.Off : (float)CullMode.Back);
            if (rock) m.SetFloat("_Sway", 0f);
            EditorUtility.SetDirty(m);
            natureMatCache[key] = m;
            return m;
        }

        /// <summary>A prefab from one of the pack's models: scaled, re-materialled, one LOD that culls.</summary>
        static GameObject NaturePrefab(string model, string name, float scale, float trunk, Look.Kind kind,
            Color leafTint, string suffix = "", float cull = 0.025f, bool shadows = true)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{NatureModels}/{model}.fbx");
            if (src == null) return null;
            var root = new GameObject(name);
            var renderers = new List<Renderer>();
            float top = 0f;
            Matrix4x4 toRoot = src.transform.worldToLocalMatrix;
            foreach (var mf in src.GetComponentsInChildren<MeshFilter>())
            {
                var sr = mf.GetComponent<MeshRenderer>();
                if (mf.sharedMesh == null || sr == null) continue;
                Matrix4x4 m = Matrix4x4.Scale(Vector3.one * scale) * toRoot * mf.transform.localToWorldMatrix;
                var g = new GameObject(mf.name);
                g.transform.SetParent(root.transform, false);
                g.transform.localPosition = m.GetColumn(3);
                g.transform.localRotation = m.rotation;
                g.transform.localScale = m.lossyScale;
                g.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var r = g.AddComponent<MeshRenderer>();
                var mats = new Material[sr.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = NatureMat(sr.sharedMaterials[i], kind, leafTint, suffix);
                r.sharedMaterials = mats;
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderers.Add(r);
                Bounds b = GeometryUtility.CalculateBounds(mf.sharedMesh.vertices, m);
                top = Mathf.Max(top, b.max.y);
            }
            var lg = root.AddComponent<LODGroup>();
            lg.SetLODs(new[] { new LOD(cull, renderers.ToArray()) });
            lg.fadeMode = LODFadeMode.None;
            lg.RecalculateBounds();
            if (trunk > 0f)
            {
                var cap = root.AddComponent<CapsuleCollider>();
                cap.radius = trunk; cap.height = Mathf.Max(2f, top * 0.6f); cap.center = new Vector3(0, cap.height / 2f, 0);
            }
            foreach (var t in root.GetComponentsInChildren<Transform>())
            {
                t.gameObject.isStatic = true;
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, GameObjectUtility.GetStaticEditorFlags(t.gameObject) & ~StaticEditorFlags.BatchingStatic);
            }
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{Dir}/Nature_{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>Turn on the importer's generated mesh LODs for the heavy models (trees).</summary>
        static void NatureImportSettings()
        {
            foreach (var g in AssetDatabase.FindAssets("t:Model", new[] { NatureModels }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                var imp = AssetImporter.GetAtPath(p) as ModelImporter;
                if (imp == null) continue;
                bool tree = p.Contains("Tree") || p.Contains("Pine");
                bool changed = false;
                if (imp.generateMeshLods != tree) { imp.generateMeshLods = tree; changed = true; }
                if (imp.importAnimation) { imp.importAnimation = false; changed = true; }
                if (imp.importCameras || imp.importLights) { imp.importCameras = false; imp.importLights = false; changed = true; }
                if (changed) imp.SaveAndReimport();
            }
        }

        static List<GameObject> NatureSet(string model, int from, int to, string name, float scale, float trunk, Look.Kind kind, Color tint, string suffix = "", float cull = 0.025f, bool shadows = true)
        {
            var l = new List<GameObject>();
            for (int i = from; i <= to; i++)
            {
                var p = NaturePrefab($"{model}{i}", $"{name}{i}", scale, trunk, kind, tint, suffix, cull, shadows);
                if (p != null) l.Add(p);
            }
            return l;
        }

        /// <summary>Swap the procedural trees and ferns for the pack's, and add the pack-only kinds.</summary>
        static void DressWithNature(ref WoodKit kit)
        {
            if (!NatureReady) { Debug.Log("[WaterRoad] nature pack not found: procedural trees"); return; }
            natureMatCache.Clear();
            NatureImportSettings();
            Color pine = Color.Lerp(DeepPine, Moss, 0.3f), pineDark = Color.Lerp(DeepPine, Basalt, 0.3f);
            Color leaf = Color.Lerp(Moss, Sage, 0.15f), leafWarm = Color.Lerp(Moss, Ochre, 0.18f), leafCool = Color.Lerp(Moss, DeepPine, 0.35f);
            var conifer = new List<GameObject>();
            conifer.AddRange(NatureSet("Pine_", 1, 3, "Pine", 1.45f, 0.35f, Look.Kind.Foliage, pine));
            conifer.AddRange(NatureSet("Pine_", 4, 5, "PineB", 1.45f, 0.35f, Look.Kind.Foliage, Color.Lerp(pine, Sage, 0.2f), "_B"));
            var deep = NatureSet("Pine_", 3, 5, "DeepPine", 1.75f, 0.42f, Look.Kind.Foliage, pineDark, "_Deep");
            var broad = new List<GameObject>();
            broad.AddRange(NatureSet("CommonTree_", 1, 3, "Broadleaf", 1.4f, 0.38f, Look.Kind.Foliage, leaf));
            broad.AddRange(NatureSet("CommonTree_", 4, 5, "BroadleafB", 1.4f, 0.38f, Look.Kind.Foliage, leafWarm, "_B"));
            var canopy = new List<GameObject>();
            canopy.AddRange(NatureSet("CommonTree_", 3, 4, "TallBroadleaf", 1.6f, 0.42f, Look.Kind.Foliage, leafCool, "_Cool"));
            canopy.AddRange(NatureSet("TwistedTree_", 1, 5, "Twisted", 0.8f, 0.55f, Look.Kind.Foliage, leafCool, "_Cool"));
            var old = NatureSet("TwistedTree_", 1, 5, "OldTwisted", 1.0f, 0.7f, Look.Kind.Foliage, Color.Lerp(DeepPine, Basalt, 0.2f), "_Deep");
            var dead = NatureSet("DeadTree_", 1, 5, "Dead", 0.85f, 0.4f, Look.Kind.Foliage, LeafTint);
            var fern = new List<GameObject>
            {
                NaturePrefab("Fern_1", "Fern", 0.24f, 0f, Look.Kind.Shrub, PlantTint, "", 0.04f, false),
                NaturePrefab("Plant_1_Big", "PlantBig", 0.45f, 0f, Look.Kind.Shrub, PlantTint, "", 0.04f, false),
                NaturePrefab("Plant_1", "Plant", 1f, 0f, Look.Kind.Shrub, PlantTint, "", 0.04f, false),
            };
            var floor = new List<GameObject>
            {
                NaturePrefab("Mushroom_Common", "Mushroom", 1f, 0f, Look.Kind.Prop, Color.white, "", 0.05f, false),
                NaturePrefab("Mushroom_Laetiporus", "Laetiporus", 0.8f, 0f, Look.Kind.Prop, Color.white, "", 0.05f, false),
                NaturePrefab("Plant_7_Big", "Leaflitter", 1.2f, 0f, Look.Kind.Shrub, PlantTint, "", 0.05f, false),
                NaturePrefab("Clover_2", "Clover", 0.9f, 0f, Look.Kind.Shrub, PlantTint, "", 0.05f, false),
            };
            var grass = new List<GameObject>
            {
                NaturePrefab("Grass_Wispy_Tall", "GrassWispy", 0.9f, 0f, Look.Kind.Shrub, PlantTint, "", 0.05f, false),
                NaturePrefab("Grass_Common_Tall", "GrassTall", 0.9f, 0f, Look.Kind.Shrub, PlantTint, "", 0.05f, false),
                NaturePrefab("Flower_3_Group", "Flowers3", 0.7f, 0f, Look.Kind.Shrub, Color.white, "", 0.05f, false),
                NaturePrefab("Flower_4_Group", "Flowers4", 0.7f, 0f, Look.Kind.Shrub, Color.white, "", 0.05f, false),
                NaturePrefab("Bush_Common_Flowers", "BushFlowers", 0.9f, 0f, Look.Kind.Shrub, Color.Lerp(Moss, Sage, 0.25f), "", 0.04f, true),
            };
            var rocks = NatureSet("Rock_Medium_", 1, 3, "Rock", 1f, 0f, Look.Kind.Prop, Color.white, "", 0.03f, true);
            var bush = new List<GameObject>
            {
                NaturePrefab("Bush_Common", "Bush", 1.1f, 0f, Look.Kind.Shrub, Color.Lerp(Moss, DeepPine, 0.2f), "", 0.04f, true),
            };
            // The forest edge: everything drier, smaller and more ochre toward the Plains.
            Color dryLeaf = Color.Lerp(Color.Lerp(Sage, Ochre, 0.35f), Moss, 0.2f);
            var dryDead = NatureSet("DeadTree_", 1, 5, "DryDead", 0.72f, 0.32f, Look.Kind.Foliage, LeafTint, "_Dry");
            var scrubPine = NatureSet("Pine_", 4, 5, "ScrubPine", 1.05f, 0.3f, Look.Kind.Foliage, Color.Lerp(pine, Ochre, 0.2f), "_DryPine");
            var scrub = NatureSet("TwistedTree_", 1, 5, "Scrub", 0.6f, 0.4f, Look.Kind.Foliage, dryLeaf, "_Dry");
            var dryBroad = NatureSet("CommonTree_", 4, 5, "DryBroadleaf", 1.1f, 0.34f, Look.Kind.Foliage, Color.Lerp(leafWarm, Ochre, 0.25f), "_DryBroad");
            var dryBush = new List<GameObject>
            {
                NaturePrefab("Bush_Common", "DryBush", 0.85f, 0f, Look.Kind.Shrub, Color.Lerp(dryLeaf, Ochre, 0.15f), "_Dry", 0.04f, true),
                NaturePrefab("Bush_Common", "SageBush", 0.7f, 0f, Look.Kind.Shrub, Color.Lerp(Sage, dryLeaf, 0.3f), "_DrySage", 0.04f, true),
            };
            var dryGrass = new List<GameObject>
            {
                NaturePrefab("Grass_Wispy_Tall", "DryGrassWispy", 0.95f, 0f, Look.Kind.Shrub, PlantTint, "_Dry", 0.05f, false),
                NaturePrefab("Grass_Wispy_Short", "DryGrassShort", 1f, 0f, Look.Kind.Shrub, PlantTint, "_Dry", 0.05f, false),
                NaturePrefab("Grass_Common_Tall", "DryGrassTall", 0.9f, 0f, Look.Kind.Shrub, PlantTint, "_Dry", 0.05f, false),
            };
            if (conifer.Count == 0 || broad.Count == 0) return;
            kit.dryDead = dryDead; kit.scrubPine = scrubPine; kit.scrub = scrub; kit.dryBroad = dryBroad;
            kit.dryBush = dryBush.FindAll(g => g != null); kit.dryGrass = dryGrass.FindAll(g => g != null);
            kit.conifer = conifer; kit.deep = deep; kit.broad = broad; kit.canopy = canopy;
            kit.old = old; kit.dead = dead; kit.fern = fern.FindAll(g => g != null);
            kit.floor = floor.FindAll(g => g != null); kit.grass = grass.FindAll(g => g != null);
            kit.rocks = rocks; kit.bush = bush.FindAll(g => g != null);
            for (int i = 0; i < rocks.Count; i++)
            {
                // Rocks block.
                var go = (GameObject)PrefabUtility.InstantiatePrefab(rocks[i]);
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>()) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                rocks[i] = PrefabUtility.SaveAsPrefabAsset(go, AssetDatabase.GetAssetPath(rocks[i]));
                Object.DestroyImmediate(go);
            }
            Debug.Log($"[WaterRoad] nature pack: {conifer.Count + deep.Count + broad.Count + canopy.Count + old.Count + dead.Count} tree prefabs, {kit.fern.Count + kit.floor.Count + kit.grass.Count + kit.bush.Count} plants, {rocks.Count} rocks");
        }
    }
}
