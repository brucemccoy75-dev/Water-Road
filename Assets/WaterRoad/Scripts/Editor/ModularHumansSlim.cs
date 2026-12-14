using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Slot = WaterRoad.ModularHuman.Slot;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// TEST ONLY (branch modular-humans): the triangle-reduction ("slim") pass for the Quaternius parts.
    /// ExportSources dumps every part mesh the variants use (in Unity mesh space, with bone names) to
    /// Slim/src/*.json beside the project; Tools/slim_parts.py decimates them in Blender to three levels and
    /// writes Slim/out/L{1,2,3}/*.json; ImportSlim turns those back into Mesh assets that keep the source's
    /// bone order and bind poses, so they skin to the shared skeleton exactly like the originals.
    /// </summary>
    public static partial class ModularHumansBuilder
    {
        public static string SlimWork => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Slim"));
        const string SlimDir = Dir + "Slim/";
        public const int SlimLevels = 3;
        /// <summary>LOD order in the LODGroup: mid (~8k a character), gameplay (~4.5k), far (~1.8k).</summary>
        public static readonly string[] SlimNames = { "mid", "game", "far" };

        [System.Serializable]
        public class MeshDump
        {
            public string name;
            public string[] bones;
            public float[] v, n, uv;
            public int[] bi;
            public float[] bw;
            public int[] tris, sub;
        }

        /// <summary>Every source mesh, keyed by a stable file name.</summary>
        public static List<(string key, Mesh mesh, string[] bones)> SlimSources()
        {
            var list = new List<(string, Mesh, string[])>();
            var seen = new HashSet<Mesh>();
            void Add(string key, Mesh m, string[] b) { if (m != null && seen.Add(m)) list.Add((key, m, b)); }
            foreach (bool female in new[] { false, true })
            {
                string s = female ? "F" : "M";
                SkinnedMeshRenderer body = FullBody(female);
                Add($"{s}_Head", HeadMesh(female), BoneNames(body));
                Add($"{s}_Hands", HandsMesh(female), BoneNames(body));
                var eyes = BodyPart(female, "Eyes"); if (eyes) Add($"{s}_Eyes", eyes.sharedMesh, BoneNames(eyes));
                var brows = BodyPart(female, "Eyebrows"); if (brows) Add($"{s}_Brows", brows.sharedMesh, BoneNames(brows));
                foreach (string outfit in new[] { "Ranger", "Peasant" })
                    foreach (Slot slot in System.Enum.GetValues(typeof(Slot)))
                    {
                        var p = Piece(female, outfit, slot);
                        if (p) Add($"{s}_{outfit}_{slot}", p.sharedMesh, BoneNames(p));
                    }
            }
            foreach (string h in new[] { "Hair_Beard", "Hair_Buns", "Hair_Buzzed", "Hair_BuzzedFemale", "Hair_Long", "Hair_SimpleParted" })
            {
                var r = HairPiece(h);
                if (r) Add(h, r.sharedMesh, BoneNames(r));
            }
            return list;
        }

        public static void ExportSources()
        {
            int code = 0;
            try
            {
                string dir = Path.Combine(SlimWork, "src");
                Directory.CreateDirectory(dir);
                var log = new StringBuilder("[Slim] export\n");
                foreach (var (key, m, bones) in SlimSources())
                {
                    var d = new MeshDump { name = key, bones = bones };
                    d.v = m.vertices.SelectMany(p => new[] { p.x, p.y, p.z }).ToArray();
                    d.n = m.normals.SelectMany(p => new[] { p.x, p.y, p.z }).ToArray();
                    d.uv = m.uv.SelectMany(p => new[] { p.x, p.y }).ToArray();
                    BoneWeight[] w = m.boneWeights;
                    d.bi = w.SelectMany(b => new[] { b.boneIndex0, b.boneIndex1, b.boneIndex2, b.boneIndex3 }).ToArray();
                    d.bw = w.SelectMany(b => new[] { b.weight0, b.weight1, b.weight2, b.weight3 }).ToArray();
                    var tris = new List<int>(); var sub = new List<int>();
                    for (int i = 0; i < m.subMeshCount; i++) { sub.Add(tris.Count / 3); tris.AddRange(m.GetTriangles(i)); }
                    d.tris = tris.ToArray(); d.sub = sub.ToArray();
                    File.WriteAllText(Path.Combine(dir, key + ".json"), JsonUtility.ToJson(d));
                    log.Append($"{key}: {m.vertexCount} verts, {tris.Count / 3} tris, {m.subMeshCount} sub, {m.blendShapeCount} shapes, {bones.Length} bones\n");
                }
                Debug.Log(log);
            }
            catch (System.Exception e) { Debug.LogException(e); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        // ------------------------------------------------------------------ import

        static readonly Dictionary<Mesh, Mesh[]> slimCache = new Dictionary<Mesh, Mesh[]>();

        /// <summary>Build (or refresh) Slim/L{n}/key.asset from Slim/out, keeping the source's bind poses.</summary>
        public static void ImportSlim()
        {
            slimCache.Clear();
            var log = new StringBuilder("[Slim] import\n");
            ModularHumanLods reg = LodRegistry();
            reg.entries.Clear();
            foreach (var (key, src, bones) in SlimSources())
            {
                var levels = new Mesh[SlimLevels];
                for (int l = 0; l < SlimLevels; l++)
                {
                    string file = Path.Combine(SlimWork, "out", "L" + (l + 1), key + ".json");
                    if (!File.Exists(file)) { log.Append($"{key} L{l + 1}: missing\n"); continue; }
                    var d = JsonUtility.FromJson<MeshDump>(File.ReadAllText(file));
                    int nv = d.v.Length / 3;
                    string dir = SlimDir + "L" + (l + 1) + "/";
                    string path = dir + key + ".asset";
                    // Refill an existing asset in place (CopySerialized over a live mesh left stale GPU buffers:
                    // whole pieces drew nothing in the shots).
                    var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    var m = existing != null ? existing : new Mesh();
                    m.Clear();
                    m.name = $"{src.name}_{SlimNames[l]}";
                    m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt16;
                    if (nv > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                    var verts = new Vector3[nv]; var norms = new Vector3[nv]; var uvs = new Vector2[nv]; var bw = new BoneWeight[nv];
                    for (int i = 0; i < nv; i++)
                    {
                        verts[i] = new Vector3(d.v[i * 3], d.v[i * 3 + 1], d.v[i * 3 + 2]);
                        norms[i] = new Vector3(d.n[i * 3], d.n[i * 3 + 1], d.n[i * 3 + 2]).normalized;
                        uvs[i] = new Vector2(d.uv[i * 2], d.uv[i * 2 + 1]);
                        bw[i] = new BoneWeight
                        {
                            boneIndex0 = d.bi[i * 4], boneIndex1 = d.bi[i * 4 + 1], boneIndex2 = d.bi[i * 4 + 2], boneIndex3 = d.bi[i * 4 + 3],
                            weight0 = d.bw[i * 4], weight1 = d.bw[i * 4 + 1], weight2 = d.bw[i * 4 + 2], weight3 = d.bw[i * 4 + 3],
                        };
                    }
                    m.vertices = verts; m.normals = norms; m.uv = uvs; m.boneWeights = bw;
                    m.bindposes = src.bindposes;
                    int subs = Mathf.Max(1, src.subMeshCount);
                    m.subMeshCount = subs;
                    for (int s = 0; s < subs; s++)
                    {
                        int a = d.sub[s], b = s + 1 < d.sub.Length ? d.sub[s + 1] : d.tris.Length / 3;
                        m.SetTriangles(d.tris.Skip(a * 3).Take((b - a) * 3).ToArray(), s);
                    }
                    m.RecalculateBounds();
                    m.RecalculateTangents();
                    Directory.CreateDirectory(dir);
                    if (existing != null) EditorUtility.SetDirty(m);
                    else AssetDatabase.CreateAsset(m, path);
                    levels[l] = m;
                    log.Append($"{key} L{l + 1} ({SlimNames[l]}): {src.triangles.Length / 3} -> {d.tris.Length / 3} tris\n");
                }
                slimCache[src] = levels;
                if (levels.All(x => x != null)) reg.Set(src, levels);
            }
            EditorUtility.SetDirty(reg);
            AssetDatabase.SaveAssets();
            Debug.Log(log);
        }

        public static ModularHumanLods LodRegistry()
        {
            string path = SlimDir + "Q_Lods.asset";
            var reg = AssetDatabase.LoadAssetAtPath<ModularHumanLods>(path);
            if (reg == null)
            {
                Directory.CreateDirectory(SlimDir);
                reg = ScriptableObject.CreateInstance<ModularHumanLods>();
                AssetDatabase.CreateAsset(reg, path);
            }
            return reg;
        }

        public static GameObject LoadLodVariant(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + name + "_LOD.prefab");

        /// <summary>Import the reduced meshes and build Q_*_LOD.prefab beside each original variant prefab.</summary>
        public static string BuildSlim()
        {
            AssetDatabase.Refresh();
            ImportSlim();
            ModularHumanLods reg = LodRegistry();
            var log = new StringBuilder("[Slim] variants (triangles: original | mid | game | far)\n");
            foreach (Variant v in Variants)
            {
                ModularHuman orig = Assemble(v);
                ModularHuman mh = Assemble(v, reg);
                mh.name = v.name + "_LOD";
                try
                {
                    PrefabUtility.SaveAsPrefabAsset(mh.gameObject, PrefabDir + v.name + "_LOD.prefab");
                    log.Append($"{v.name}: {orig.Triangles()} | {mh.Triangles(0)} | {mh.Triangles(1)} | {mh.Triangles(2)}\n");
                }
                finally { Object.DestroyImmediate(mh.gameObject); Object.DestroyImmediate(orig.gameObject); }
            }
            AssetDatabase.SaveAssets();
            Debug.Log(log.ToString());
            return log.ToString();
        }

        public static void BuildSlimBatch()
        {
            int code = 0;
            try { Build(); BuildSlim(); }
            catch (System.Exception e) { Debug.LogException(e); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        /// <summary>The reduced levels of a source mesh (mid, game, far), or null if there are none.</summary>
        public static Mesh[] SlimOf(Mesh src)
        {
            if (src == null) return null;
            if (slimCache.TryGetValue(src, out Mesh[] l)) return l;
            foreach (var (key, m, _) in SlimSources())
            {
                if (m != src) continue;
                var lv = new Mesh[SlimLevels];
                for (int i = 0; i < SlimLevels; i++) lv[i] = AssetDatabase.LoadAssetAtPath<Mesh>(SlimDir + "L" + (i + 1) + "/" + key + ".asset");
                slimCache[src] = lv.All(x => x != null) ? lv : null;
                return slimCache[src];
            }
            return slimCache[src] = null;
        }
    }
}
