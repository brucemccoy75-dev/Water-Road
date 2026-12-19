using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// One jagged electric bolt, pooled by <see cref="SpellFx"/>: a wide soft glow line and a thin white-hot
    /// core line along the same midpoint-displaced path, plus up to <see cref="MaxForks"/> forks that split off
    /// it and die in the air. <see cref="Shape"/> re-jags it (call it often: a bolt that holds still reads as a
    /// drawn line). Everything is preallocated; nothing here allocates once it is built.
    /// </summary>
    public sealed class FxBolt
    {
        public const int Points = 17;          // 16 segments: a power of two for the midpoint split
        public const int ForkPoints = 7;
        public const int MaxForks = 3;

        readonly LineRenderer core, glow;
        readonly LineRenderer[] forkCore = new LineRenderer[MaxForks], forkGlow = new LineRenderer[MaxForks];
        readonly Vector3[] path = new Vector3[Points];
        readonly Vector3[] shown = new Vector3[Points];
        readonly Vector3[] fork = new Vector3[ForkPoints];
        public bool Busy;
        public float CoreWidth = 0.05f, GlowWidth = 0.4f;

        public Vector3 PathPoint(int i) => path[Mathf.Clamp(i, 0, Points - 1)];

        public FxBolt(Transform parent, Material coreMat, Material glowMat, AnimationCurve taper)
        {
            core = Line(parent, "BoltCore", coreMat, Points, taper);
            glow = Line(parent, "BoltGlow", glowMat, Points, taper);
            for (int i = 0; i < MaxForks; i++)
            {
                forkCore[i] = Line(parent, "ForkCore", coreMat, ForkPoints, taper);
                forkGlow[i] = Line(parent, "ForkGlow", glowMat, ForkPoints, taper);
            }
        }

        static LineRenderer Line(Transform parent, string name, Material m, int n, AnimationCurve taper)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = m;
            lr.useWorldSpace = true;
            lr.positionCount = n;
            lr.numCapVertices = 0;
            lr.numCornerVertices = 0;
            lr.textureMode = LineTextureMode.Stretch;
            lr.alignment = LineAlignment.View;
            lr.widthCurve = taper;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            lr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            lr.allowOcclusionWhenDynamic = false;
            lr.enabled = false;
            return lr;
        }

        /// <summary>A new jagged path from a to b. jag: sideways wander as a share of the length.
        /// forks: how many branches (0..MaxForks). reach: 0..1, how far along the path is drawn (the head
        /// racing out); alpha 0..1 fades it; width scales both lines.</summary>
        public void Shape(Vector3 a, Vector3 b, float jag, int forks, float reach, float alpha, float width)
        {
            Vector3 dir = b - a;
            float len = dir.magnitude;
            if (len < 1e-3f) { Hide(); return; }
            Vector3 n = dir / len;
            Vector3 side = Vector3.Cross(n, Mathf.Abs(n.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 up = Vector3.Cross(side, n);

            path[0] = a;
            path[Points - 1] = b;
            float amp = len * jag;
            for (int step = Points - 1; step > 1; step /= 2)
            {
                int half = step / 2;
                for (int i = half; i < Points - 1; i += step)
                {
                    Vector3 mid = (path[i - half] + path[i + half]) * 0.5f;
                    float ang = Random.value * Mathf.PI * 2f;
                    mid += (side * Mathf.Cos(ang) + up * Mathf.Sin(ang)) * (Random.Range(0.35f, 1f) * amp);
                    path[i] = mid;
                }
                amp *= 0.7f;   // keep the fine kinks: lightning zigzags at every scale
            }

            // The head: show the path up to reach, the last shown point slid along its segment.
            float f = Mathf.Clamp01(reach) * (Points - 1);
            int last = Mathf.Min(Points - 1, Mathf.CeilToInt(f));
            for (int i = 0; i < Points; i++)
            {
                if (i < last) shown[i] = path[i];
                else if (i == last) shown[i] = last == 0 ? path[0] : Vector3.Lerp(path[last - 1], path[last], 1f - (last - f));
                else shown[i] = shown[last];
            }
            Set(core, shown, Points, alpha, CoreWidth * width);
            Set(glow, shown, Points, alpha * 0.85f, GlowWidth * width);

            for (int k = 0; k < MaxForks; k++)
            {
                if (k >= forks) { forkCore[k].enabled = false; forkGlow[k].enabled = false; continue; }
                int from = Random.Range(3, Points - 4);
                if (from >= last) { forkCore[k].enabled = false; forkGlow[k].enabled = false; continue; }
                float ang = Random.value * Mathf.PI * 2f;
                Vector3 fd = (n * Random.Range(0.8f, 1.2f) + (side * Mathf.Cos(ang) + up * Mathf.Sin(ang)) * Random.Range(0.4f, 0.8f)).normalized;
                fd.y = Mathf.Min(fd.y, Mathf.Max(n.y, 0f) + 0.12f);   // forks run on or droop, never up into the sky
                fd.Normalize();
                float fl = Mathf.Min(len * Random.Range(0.1f, 0.22f), 1.8f);
                Vector3 p = path[from];
                float famp = fl * 0.3f;
                fork[0] = p;
                for (int i = 1; i < ForkPoints; i++)
                {
                    float a2 = Random.value * Mathf.PI * 2f;
                    p += fd * (fl / (ForkPoints - 1)) + (side * Mathf.Cos(a2) + up * Mathf.Sin(a2)) * (famp * Random.Range(0.2f, 1f)) + Vector3.down * (famp * 0.25f);
                    fork[i] = p;
                    famp *= 0.8f;
                }
                Set(forkCore[k], fork, ForkPoints, alpha * 0.8f, CoreWidth * width * 0.6f);
                Set(forkGlow[k], fork, ForkPoints, alpha * 0.6f, GlowWidth * width * 0.55f);
            }
        }

        static void Set(LineRenderer lr, Vector3[] pts, int n, float alpha, float width)
        {
            lr.SetPositions(pts);
            lr.widthMultiplier = width;
            Color c = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            lr.startColor = c;
            lr.endColor = c;
            lr.enabled = alpha > 0.002f;
        }

        public void Hide()
        {
            core.enabled = glow.enabled = false;
            for (int k = 0; k < MaxForks; k++) forkCore[k].enabled = forkGlow[k].enabled = false;
        }

        public void Release() { Hide(); Busy = false; }
    }
}
