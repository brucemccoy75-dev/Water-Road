using System.Collections.Generic;
using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// The pale arc a blade leaves through a swing: a ribbon between two points on the weapon, for the stretch of the
    /// swing round its contact, gone a moment later. One per hand, made the first time it swings (PersonBody).
    /// </summary>
    public sealed class BladeTrail
    {
        const float Life = 0.13f;       // how long a stretch of it stays
        const int Cuts = 4;             // the blade crosses a metre in a frame: curves are drawn between the samples
        const float Strength = 0.4f;

        struct Edge { public Vector3 low, tip; public float at; }

        readonly List<Edge> edges = new List<Edge>(32);
        readonly List<Vector3> verts = new List<Vector3>(256);
        readonly List<Vector2> uvs = new List<Vector2>(256);
        readonly List<Color32> cols = new List<Color32>(256);
        readonly List<int> tris = new List<int>(512);
        readonly GameObject go;
        readonly Mesh mesh;
        float from = -1f, until = -1f;
        bool drawn;

        public BladeTrail()
        {
            go = new GameObject("Blade Trail", typeof(MeshFilter), typeof(MeshRenderer));
            mesh = new Mesh { name = "Blade Trail" };
            mesh.MarkDynamic();
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = SoftDot.Material();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.enabled = false;
        }

        public void Swing(float from, float until) { this.from = from; this.until = until; }

        /// <summary>After the body has been posed: the weapon's two points this frame.</summary>
        public void Tick(Vector3 low, Vector3 tip)
        {
            float now = Time.time;
            if (now >= from && now <= until) edges.Add(new Edge { low = low, tip = tip, at = now });
            while (edges.Count > 0 && now - edges[0].at > Life) edges.RemoveAt(0);
            bool draw = edges.Count > 1;
            if (draw) Build(now);
            if (draw != drawn) go.GetComponent<MeshRenderer>().enabled = drawn = draw;
        }

        void Build(float now)
        {
            verts.Clear(); uvs.Clear(); cols.Clear(); tris.Clear();
            for (int i = 0; i < edges.Count - 1; i++)
            {
                Edge a = edges[Mathf.Max(0, i - 1)], b = edges[i], c = edges[i + 1], d = edges[Mathf.Min(edges.Count - 1, i + 2)];
                int cuts = i == edges.Count - 2 ? Cuts + 1 : Cuts;
                for (int k = 0; k < cuts; k++)
                {
                    float t = k / (float)Cuts;
                    float age = (now - Mathf.Lerp(b.at, c.at, t)) / Life;
                    byte alpha = (byte)(255f * Strength * Mathf.Clamp01(1f - age) * Mathf.Clamp01((i + t) * 0.5f));
                    var col = new Color32(0xF2, 0xEE, 0xE2, alpha);
                    verts.Add(Curve(a.low, b.low, c.low, d.low, t)); verts.Add(Curve(a.tip, b.tip, c.tip, d.tip, t));
                    // Across the soft dot: clear at the low edge, full most of the way out, soft at the tip.
                    uvs.Add(new Vector2(0.5f, 0.02f)); uvs.Add(new Vector2(0.5f, 0.72f));
                    cols.Add(col); cols.Add(col);
                }
            }
            for (int i = 0; i + 3 < verts.Count; i += 2)
            {
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 3); tris.Add(i); tris.Add(i + 3); tris.Add(i + 2);
                tris.Add(i); tris.Add(i + 3); tris.Add(i + 1); tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);   // and its other side
            }
            mesh.Clear();
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetColors(cols); mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
        }

        static Vector3 Curve(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t) =>
            0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));

        public void Destroy()
        {
            Object.Destroy(go);
            Object.Destroy(mesh);
        }
    }
}
