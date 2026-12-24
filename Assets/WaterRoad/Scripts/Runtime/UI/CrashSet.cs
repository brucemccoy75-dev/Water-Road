using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace WaterRoad
{
    /// <summary>
    /// The place the car crash happens (CrashIntro): the mountain road, the car and the invention, read from
    /// Resources/Intro/CrashSet.bytes. The file is written by Tools/crash-intro/export.mjs from the approved mock-up's
    /// scene, already turned to Unity's axes (the car drives toward +Z here, -Z there). Every moving part is a named
    /// node (car, wheel, dev, needle, piece0...), and every material that changes is found by its name.
    /// </summary>
    internal sealed class CrashSet
    {
        public readonly Dictionary<string, Transform> Nodes = new Dictionary<string, Transform>();
        public readonly Transform Root;
        readonly Dictionary<string, List<Material>> named = new Dictionary<string, List<Material>>();
        readonly List<Object> owned = new List<Object>();
        readonly Shader shader;
        readonly int layer;

        /// <summary>The arms the driver sees, for each sex: the full-detail body's hands and a plain sleeve, in a T-pose
        /// facing +Z, with the joints they were made on.</summary>
        public sealed class ArmsData
        {
            public readonly List<string> joints = new List<string>();
            public readonly List<Vector3> at = new List<Vector3>();
            public Mesh skin, sleeve;
        }
        public readonly Dictionary<string, ArmsData> Arms = new Dictionary<string, ArmsData>();

        public Transform this[string node] => Nodes[node];

        public static CrashSet Load(Transform parent, int layer)
        {
            var file = Resources.Load<TextAsset>("Intro/CrashSet");
            var shader = Resources.Load<Shader>("Intro/CrashSet");
            if (file == null || shader == null) return null;
            var plain = new MemoryStream();
            using (var gz = new GZipStream(new MemoryStream(file.bytes), CompressionMode.Decompress)) gz.CopyTo(plain);
            Resources.UnloadAsset(file);
            plain.Position = 0;
            using (var r = new BinaryReader(plain)) return new CrashSet(r, parent, layer, shader);
        }

        CrashSet(BinaryReader r, Transform parent, int layer, Shader shader)
        {
            this.layer = layer;
            this.shader = shader;
            if (r.ReadInt32() != 0x31435257) throw new InvalidDataException("not a crash set");

            var textures = new Texture2D[r.ReadInt32()];
            for (int i = 0; i < textures.Length; i++)
            {
                bool repeat = r.ReadInt32() != 0;
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "Crash " + i, anisoLevel = 8 };
                t.LoadImage(r.ReadBytes(r.ReadInt32()), true);
                t.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                textures[i] = Own(t);
            }

            var mats = new Material[r.ReadInt32()];
            for (int i = 0; i < mats.Length; i++)
            {
                string name = Str(r);
                Vector4 tint = new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                float rough = r.ReadSingle(), metal = r.ReadSingle();
                Vector4 glow = new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), 0f);
                float cut = r.ReadSingle();
                bool unlit = r.ReadInt32() != 0;
                int tex = r.ReadInt32(), blend = r.ReadInt32();
                bool twoSided = r.ReadInt32() != 0, fog = r.ReadInt32() != 0, vertexColours = r.ReadInt32() != 0;
                Material m = Make(name, tint, rough, metal, name == "river" ? 3 : name == "cone" ? 4 : name == "mirror" ? 5 : unlit ? 1 : 0, fog, twoSided, blend);
                m.SetVector("_Emit", glow);
                m.SetFloat("_Cut", cut);
                m.SetFloat("_VC", vertexColours ? 1f : 0f);
                if (tex >= 0) m.SetTexture("_BaseMap", textures[tex]);
                mats[i] = m;
            }

            var byIndex = new List<Transform>();
            var pines = new Dictionary<string, (Mesh mesh, Material[] mats)>();
            int count = r.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                string name = Str(r);
                int par = r.ReadInt32();
                var pos = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                var rot = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                Mesh mesh = ReadMesh(r, name, mats, out Material[] used);
                if (par == -2) { pines[name] = (mesh, used); byIndex.Add(null); continue; }
                Transform t = Part(name, par < 0 ? parent : byIndex[par], mesh, used);
                t.localPosition = pos;
                t.localRotation = rot;
                Nodes[name] = t;
                byIndex.Add(t);
            }
            Root = byIndex[0];

            var trees = new GameObject("Trees").transform;
            trees.SetParent(Root, false);
            count = r.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                var pine = pines[Str(r)];
                Transform t = Part("Pine", trees, pine.mesh, pine.mats);
                t.localPosition = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                t.localScale = Vector3.one * r.ReadSingle();
                t.localRotation = Quaternion.AngleAxis(r.ReadSingle() * Mathf.Rad2Deg, Vector3.up);
            }

            count = r.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                var a = new ArmsData();
                string sex = Str(r);
                int joints = r.ReadInt32();
                for (int k = 0; k < joints; k++) { a.joints.Add(Str(r)); a.at.Add(new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle())); }
                a.skin = ReadSkinned(r, "Hands " + sex);
                a.sleeve = ReadSkinned(r, "Sleeves " + sex);
                Arms[sex] = a;
            }
        }

        Mesh ReadSkinned(BinaryReader r, string name)
        {
            int nv = r.ReadInt32();
            float[] p = Floats(r.ReadBytes(r.ReadInt32()));
            byte[] n = r.ReadBytes(r.ReadInt32());
            float[] uv = Floats(r.ReadBytes(r.ReadInt32()));
            byte[] b = r.ReadBytes(r.ReadInt32());
            float[] w = Floats(r.ReadBytes(r.ReadInt32()));
            byte[] tri = r.ReadBytes(r.ReadInt32());
            var vp = new Vector3[nv]; var vn = new Vector3[nv]; var vu = new Vector2[nv]; var vw = new BoneWeight[nv];
            for (int i = 0; i < nv; i++)
            {
                vp[i] = new Vector3(p[i * 3], p[i * 3 + 1], p[i * 3 + 2]);
                vn[i] = new Vector3((sbyte)n[i * 3], (sbyte)n[i * 3 + 1], (sbyte)n[i * 3 + 2]).normalized;
                vu[i] = new Vector2(uv[i * 2], uv[i * 2 + 1]);
                vw[i] = new BoneWeight
                {
                    boneIndex0 = b[i * 4], boneIndex1 = b[i * 4 + 1], boneIndex2 = b[i * 4 + 2], boneIndex3 = b[i * 4 + 3],
                    weight0 = w[i * 4], weight1 = w[i * 4 + 1], weight2 = w[i * 4 + 2], weight3 = w[i * 4 + 3],
                };
            }
            var t = new int[tri.Length / 4];
            System.Buffer.BlockCopy(tri, 0, t, 0, tri.Length);
            var m = Own(new Mesh { name = "Crash " + name });
            m.vertices = vp; m.normals = vn; m.uv = vu; m.boneWeights = vw; m.triangles = t;
            m.RecalculateBounds();
            return m;
        }

        static string Str(BinaryReader r) => Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));

        T Own<T>(T o) where T : Object { owned.Add(o); return o; }

        static float[] Floats(byte[] b)
        {
            var f = new float[b.Length / 4];
            System.Buffer.BlockCopy(b, 0, f, 0, b.Length);
            return f;
        }

        Mesh ReadMesh(BinaryReader r, string name, Material[] mats, out Material[] used)
        {
            int parts = r.ReadInt32();
            used = new Material[parts];
            if (parts == 0) return null;
            var p = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color>();
            var tris = new int[parts][];
            bool coloured = false;
            for (int k = 0; k < parts; k++)
            {
                used[k] = mats[r.ReadInt32()];
                int nv = r.ReadInt32(), at = p.Count;
                float[] fp = Floats(r.ReadBytes(r.ReadInt32()));
                byte[] bn = r.ReadBytes(r.ReadInt32());
                float[] fu = Floats(r.ReadBytes(r.ReadInt32()));
                float[] fc = Floats(r.ReadBytes(r.ReadInt32()));
                byte[] bi = r.ReadBytes(r.ReadInt32());
                for (int i = 0; i < nv; i++)
                {
                    p.Add(new Vector3(fp[i * 3], fp[i * 3 + 1], fp[i * 3 + 2]));
                    n.Add(new Vector3((sbyte)bn[i * 3], (sbyte)bn[i * 3 + 1], (sbyte)bn[i * 3 + 2]).normalized);
                    uv.Add(new Vector2(fu[i * 2], fu[i * 2 + 1]));
                    c.Add(fc.Length > 0 ? new Color(fc[i * 3], fc[i * 3 + 1], fc[i * 3 + 2]) : Color.white);
                }
                coloured |= fc.Length > 0;
                tris[k] = new int[bi.Length / 4];
                System.Buffer.BlockCopy(bi, 0, tris[k], 0, bi.Length);
                for (int i = 0; i < tris[k].Length; i++) tris[k][i] += at;
            }
            var m = Own(new Mesh { name = "Crash " + name, indexFormat = p.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 });
            m.SetVertices(p);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            if (coloured) m.SetColors(c);
            m.subMeshCount = parts;
            for (int k = 0; k < parts; k++) m.SetTriangles(tris[k], k, false);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>A material of this scene's own shader; `tint` is linear light and can go past 1 for things that glow.</summary>
        public Material Make(string name, Vector4 tint, float rough = 1f, float metal = 0f, int kind = 0, bool fog = true, bool twoSided = false, int blend = 0)
        {
            var m = Own(new Material(shader) { name = "Crash " + name });
            m.SetVector("_Tint", tint);
            m.SetFloat("_Rough", rough);
            m.SetFloat("_Metal", metal);
            m.SetFloat("_Kind", kind);
            m.SetFloat("_Fog", fog ? 1f : 0f);
            m.SetFloat("_Cull", twoSided ? (float)CullMode.Off : (float)CullMode.Back);
            if (blend != 0)
            {
                m.SetFloat("_Src", blend == 1 ? (float)BlendMode.SrcAlpha : (float)BlendMode.One);
                m.SetFloat("_Dst", blend == 1 ? (float)BlendMode.OneMinusSrcAlpha : (float)BlendMode.One);
                m.SetFloat("_ZW", 0f);
                m.renderQueue = (int)RenderQueue.Transparent;
            }
            if (name.Length > 0)
            {
                if (!named.TryGetValue(name, out List<Material> l)) named[name] = l = new List<Material>();
                l.Add(m);
            }
            return m;
        }

        public Transform Part(string name, Transform parent, Mesh mesh, params Material[] mats)
        {
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(parent, false);
            if (mesh != null)
            {
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = mats;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            return go.transform;
        }

        public Mesh OwnMesh(Mesh m) => Own(m);

        /// <summary>The light a named material gives off (or its tint).</summary>
        public void Glow(string name, float r, float g, float b)
        {
            if (named.TryGetValue(name, out List<Material> l)) foreach (Material m in l) m.SetVector("_Tint", new Vector4(r, g, b, 1f));
        }

        public void Picture(string name, Texture t)
        {
            if (named.TryGetValue(name, out List<Material> l)) foreach (Material m in l) m.SetTexture("_BaseMap", t);
        }

        public void Release()
        {
            foreach (Object o in owned) if (o != null) Object.Destroy(o);
            owned.Clear();
        }
    }
}
