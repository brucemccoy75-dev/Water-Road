using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// The burned tree (Bruce 12-23: it needs a real model): an old pine split by lightning and burned to charcoal.
    /// Grown in code: a flared, ridged trunk that forks where the bolt went in, two broken spires, bare crooked
    /// limbs, roots gripping the ground, and a line of embers still alive down the split. The clue sits on the flat scar in front.
    /// </summary>
    public static partial class WorldBuilder
    {
        const float ScarZ = 0.62f;

        sealed class CharMesh
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> t = new List<int>();

            /// <summary>A crooked tube along pts with radii r. scar: flattened at z = ScarZ (the trunk's front).</summary>
            public void Tube(List<Vector3> pts, List<float> r, int sides, float ridge, int seed, bool scar = false)
            {
                int start = v.Count;
                Vector3 side = Vector3.right;
                for (int i = 0; i < pts.Count; i++)
                {
                    Vector3 dir = (pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized;
                    side = Vector3.ProjectOnPlane(side, dir).normalized;
                    Vector3 fwd = Vector3.Cross(side, dir);
                    for (int k = 0; k <= sides; k++)
                    {
                        float a = k % sides * Mathf.PI * 2f / sides;
                        // Charred bark: deep furrows running up the tree, broken across into plates.
                        float n = Mathf.PerlinNoise(Mathf.Cos(a) * 2.3f + seed * 1.7f + 20f, Mathf.Sin(a) * 2.3f + i * 0.35f + seed) - 0.5f;
                        float rr = r[i] * (1f + ridge * (Mathf.Abs(Mathf.Sin(a * sides * 0.25f + seed)) - 0.5f) * 0.6f + ridge * n * 1.6f);
                        Vector3 p = pts[i] + (side * Mathf.Cos(a) + fwd * Mathf.Sin(a)) * rr;
                        if (scar && p.y > 1f && p.y < 4.4f && Mathf.Abs(p.x) < 0.62f) p.z = p.z > 0.2f ? ScarZ : p.z;
                        v.Add(p);
                        uv.Add(new Vector2(k / (float)sides * 3f, pts[i].y * 0.5f));
                    }
                }
                int ring = sides + 1;
                for (int i = 0; i < pts.Count - 1; i++)
                    for (int k = 0; k < sides; k++)
                    {
                        int a = start + i * ring + k, b = a + 1, c = a + ring, d = c + 1;
                        t.Add(a); t.Add(c); t.Add(b); t.Add(b); t.Add(c); t.Add(d);
                    }
                // The end: a splintered point.
                int last = start + (pts.Count - 1) * ring, tip = v.Count;
                Vector3 up = (pts[pts.Count - 1] - pts[pts.Count - 2]).normalized;
                v.Add(pts[pts.Count - 1] + up * r[pts.Count - 1] * 2.5f); uv.Add(Vector2.zero);
                for (int k = 0; k < sides; k++) { t.Add(last + k); t.Add(tip); t.Add(last + k + 1); }
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
                m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
                return m;
            }
        }

        static void BuildBurnedTree(Transform root, Material charcoal)
        {
            var rng = new System.Random(585);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var c = new CharMesh();

            // The trunk, flared at the foot, up to where it forks.
            var pts = new List<Vector3>(); var rad = new List<float>();
            for (float y = -0.6f; y <= 4.81f; y += 0.3f)
            {
                pts.Add(new Vector3(Mathf.Sin(y * 0.7f) * 0.05f, y, Mathf.Cos(y * 0.9f) * 0.05f - 0.05f));
                rad.Add(0.66f + 0.75f * Mathf.Exp(-Mathf.Max(0f, y) * 1.5f) + (y > 4f ? (y - 4f) * 0.08f : 0f));
            }
            c.Tube(pts, rad, 22, 0.22f, 1, true);

            // Roots, out and down into the ground.
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 2f / 8f + R(-0.25f, 0.25f), len = R(1.6f, 2.8f), bend = R(-0.5f, 0.5f);
                var rp = new List<Vector3>(); var rr = new List<float>();
                for (int k = 0; k <= 6; k++)
                {
                    float u = k / 6f, ang = a + bend * u;
                    rp.Add(new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * (0.45f + len * u) + Vector3.up * (0.42f * (1f - u) * (1f - u) - 0.35f * u));
                    rr.Add(Mathf.Lerp(0.3f, 0.07f, u));
                }
                c.Tube(rp, rr, 8, 0.2f, 40 + i);
            }

            void Limb(Vector3 from, Vector3 dir, float len, float r0, int depth, int seed)
            {
                int n = Mathf.Max(4, Mathf.RoundToInt(len / 0.35f));
                var lp = new List<Vector3> { from }; var lr = new List<float> { r0 };
                Vector3 at = from, d = dir.normalized;
                for (int k = 1; k <= n; k++)
                {
                    // Dead pine: each limb goes out, sags, and kinks where a side branch burned off.
                    d = (d + new Vector3(R(-0.28f, 0.28f), R(-0.2f, 0.16f), R(-0.28f, 0.28f))).normalized;
                    at += d * (len / n);
                    lp.Add(at); lr.Add(Mathf.Lerp(r0, r0 * 0.22f, k / (float)n));
                    if (depth > 0 && k > 1 && k < n && R(0f, 1f) < 0.5f)
                        Limb(at, d + new Vector3(R(-1f, 1f), R(-0.2f, 0.7f), R(-1f, 1f)), len * R(0.25f, 0.5f), lr[k] * 0.6f, depth - 1, seed * 7 + k);
                }
                c.Tube(lp, lr, r0 > 0.2f ? 12 : 6, 0.18f, seed);
            }

            // The two halves of the split top: one tall and leaning, one snapped short.
            void Spire(Vector3 lean, float height, float r0, int limbs, int seed)
            {
                var sp = new List<Vector3>(); var sr = new List<float>();
                Vector3 at = new Vector3(lean.x * 0.9f, 4.2f, lean.z * 0.5f);
                Vector3 d = (Vector3.up + lean * 0.55f).normalized;
                int n = Mathf.RoundToInt(height / 0.35f);
                for (int k = 0; k <= n; k++)
                {
                    float u = k / (float)n;
                    sp.Add(at); sr.Add(Mathf.Lerp(r0, r0 * 0.3f, u));
                    if (k > 1 && k * limbs / n != (k - 1) * limbs / n)
                    {
                        float a = k * 2.4f + seed;
                        Limb(at, new Vector3(Mathf.Cos(a), R(-0.05f, 0.4f), Mathf.Sin(a)), Mathf.Lerp(2.6f, 0.9f, u) * R(0.8f, 1.2f), Mathf.Lerp(0.15f, 0.06f, u), 1, seed * 31 + k);
                    }
                    d = (d + new Vector3(R(-0.06f, 0.06f), 0.05f, R(-0.06f, 0.06f))).normalized;
                    at += d * (height / n);
                }
                c.Tube(sp, sr, 14, 0.24f, seed);
            }
            Spire(new Vector3(0.38f, 0f, -0.1f), 6.4f, 0.44f, 9, 3);
            Spire(new Vector3(-0.42f, 0f, 0.05f), 2.6f, 0.4f, 3, 5);
            // Two limbs left on the trunk itself.
            Limb(new Vector3(-0.5f, 3.6f, -0.2f), new Vector3(-1f, 0.3f, -0.3f), 2.4f, 0.17f, 1, 71);
            Limb(new Vector3(0.45f, 3.1f, -0.35f), new Vector3(0.9f, 0.15f, -0.7f), 1.7f, 0.14f, 1, 73);

            Mesh mesh = c.ToMesh("BurnedTree");
            string path = $"{Dir}/Meshes/BurnedTree.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) { EditorUtility.CopySerialized(mesh, existing); mesh = existing; }
            else AssetDatabase.CreateAsset(mesh, path);
            var body = new GameObject("Charred Pine");
            body.transform.SetParent(root, false);
            body.AddComponent<MeshFilter>().sharedMesh = mesh;
            body.AddComponent<MeshRenderer>().sharedMaterial = charcoal;
            var trunk = root.gameObject.AddComponent<CapsuleCollider>();
            trunk.radius = 0.8f; trunk.height = 7f; trunk.center = new Vector3(0f, 3f, 0f);
            body.isStatic = true;

            // Embers in the split: it never quite went out.
            Material ember = Emissive("Tree Ember", Hex(0xD0602A), 1.6f);
            for (int i = 0; i < 9; i++)
            {
                float y = 3.95f + i * 0.13f;
                Part(root, PrimitiveType.Cube, new Vector3(Mathf.Sin(i * 1.9f) * 0.05f, y, ScarZ - 0.02f - i * 0.035f), new Vector3(0.03f + 0.02f * (i % 3), 0.15f, 0.05f), ember)
                    .transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(i * 2.7f) * 24f);
            }
        }
    }
}
