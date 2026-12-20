using System.Collections.Generic;
using UnityEngine;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// Low-poly meshes built from code: flat-shaded cylinders, cones, blobs and boxes with a
    /// little jitter, so everything natural is slightly irregular (art direction). Each part
    /// goes into a submesh, one per material.
    /// </summary>
    public sealed class ProcMesh
    {
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<List<int>> subs = new List<List<int>>();
        readonly System.Random rng;

        public ProcMesh(int seed, int submeshes)
        {
            rng = new System.Random(seed);
            for (int i = 0; i < submeshes; i++) subs.Add(new List<int>());
        }

        float J(float amount) => ((float)rng.NextDouble() * 2f - 1f) * amount;

        public void Tri(int sub, Vector3 a, Vector3 b, Vector3 c)
        {
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            subs[sub].Add(i); subs[sub].Add(i + 1); subs[sub].Add(i + 2);
        }

        public void Quad(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d) { Tri(sub, a, b, c); Tri(sub, a, c, d); }

        /// <summary>A frustum (rTop 0 makes a cone) standing on 'bottom'. Jitter moves the rings a little.</summary>
        public void Frustum(int sub, Vector3 bottom, float rBottom, float rTop, float height, int sides, float jitter = 0f, bool caps = true)
        {
            var lo = new Vector3[sides];
            var hi = new Vector3[sides];
            float phase = J(Mathf.PI);
            Vector3 lean = new Vector3(J(jitter), 0, J(jitter));
            for (int i = 0; i < sides; i++)
            {
                float a = phase + i * Mathf.PI * 2f / sides;
                float rb = rBottom * (1f + J(jitter * 0.6f));
                float rt = rTop * (1f + J(jitter * 0.6f));
                lo[i] = bottom + new Vector3(Mathf.Cos(a) * rb, J(jitter * 0.3f), Mathf.Sin(a) * rb);
                hi[i] = bottom + lean + new Vector3(Mathf.Cos(a) * rt, height + J(jitter * 0.3f), Mathf.Sin(a) * rt);
            }
            Vector3 top = bottom + lean + Vector3.up * height;
            for (int i = 0; i < sides; i++)
            {
                int n = (i + 1) % sides;
                if (rTop <= 0.001f) Tri(sub, lo[i], top, lo[n]);
                else Quad(sub, lo[i], hi[i], hi[n], lo[n]);
            }
            if (!caps) return;
            for (int i = 0; i < sides; i++)
            {
                int n = (i + 1) % sides;
                Tri(sub, bottom, lo[i], lo[n]);
                if (rTop > 0.001f) Tri(sub, top, hi[n], hi[i]);
            }
        }

        /// <summary>A capped cylinder from a to b at any angle (fallen logs, branch stubs).</summary>
        public void Limb(int sub, Vector3 a, Vector3 b, float ra, float rb, int sides, float jitter = 0f)
        {
            Vector3 axis = (b - a).normalized;
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 v = Vector3.Cross(u, axis);   // same turn as Frustum, so the faces point out
            var lo = new Vector3[sides];
            var hi = new Vector3[sides];
            float phase = J(Mathf.PI);
            for (int i = 0; i < sides; i++)
            {
                float ang = phase + i * Mathf.PI * 2f / sides;
                Vector3 dir = u * Mathf.Cos(ang) + v * Mathf.Sin(ang);
                lo[i] = a + dir * ra * (1f + J(jitter));
                hi[i] = b + dir * rb * (1f + J(jitter));
            }
            for (int i = 0; i < sides; i++)
            {
                int n = (i + 1) % sides;
                Quad(sub, lo[i], hi[i], hi[n], lo[n]);
                Tri(sub, a, lo[i], lo[n]);
                Tri(sub, b, hi[n], hi[i]);
            }
        }

        /// <summary>A lumpy icosahedron: bushes, canopies, rocks.</summary>
        public void Blob(int sub, Vector3 center, Vector3 size, float jitter)
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            Vector3[] v =
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 n = v[i].normalized * (1f + J(jitter));
                v[i] = center + Vector3.Scale(n, size * 0.5f);
            }
            int[] f =
            {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1,
            };
            for (int i = 0; i < f.Length; i += 3) Tri(sub, v[f[i]], v[f[i + 1]], v[f[i + 2]]);
        }

        /// <summary>An axis-aligned box (min corner + size), optionally rotated about Y around its base centre.</summary>
        public void Box(int sub, Vector3 center, Vector3 size, float yaw = 0f)
        {
            Quaternion r = Quaternion.Euler(0, yaw, 0);
            Vector3 h = size * 0.5f;
            Vector3 P(float x, float y, float z) => center + r * new Vector3(x * h.x, y * h.y, z * h.z);
            Vector3 a = P(-1, -1, -1), b = P(1, -1, -1), c = P(1, -1, 1), d = P(-1, -1, 1);
            Vector3 e = P(-1, 1, -1), f = P(1, 1, -1), g = P(1, 1, 1), k = P(-1, 1, 1);
            Quad(sub, a, e, f, b); Quad(sub, b, f, g, c); Quad(sub, c, g, k, d);
            Quad(sub, d, k, e, a); Quad(sub, e, k, g, f); Quad(sub, a, b, c, d);
        }

        /// <summary>A four-sided roof: a pyramid over a rectangle.</summary>
        public void Pyramid(int sub, Vector3 baseCenter, float w, float d, float h, float yaw = 0f)
        {
            Quaternion r = Quaternion.Euler(0, yaw, 0);
            Vector3 a = baseCenter + r * new Vector3(-w / 2, 0, -d / 2), b = baseCenter + r * new Vector3(w / 2, 0, -d / 2);
            Vector3 c = baseCenter + r * new Vector3(w / 2, 0, d / 2), e = baseCenter + r * new Vector3(-w / 2, 0, d / 2);
            Vector3 top = baseCenter + Vector3.up * h;
            Tri(sub, a, top, b); Tri(sub, b, top, c); Tri(sub, c, top, e); Tri(sub, e, top, a);
            Tri(sub, a, b, c); Tri(sub, a, c, e);
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            if (verts.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(verts);
            m.subMeshCount = subs.Count;
            for (int i = 0; i < subs.Count; i++) m.SetTriangles(subs[i], i);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
