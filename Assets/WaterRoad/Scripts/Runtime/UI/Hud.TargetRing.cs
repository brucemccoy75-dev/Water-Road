using FishNet.Object;
using UnityEngine;
using WaterRoad.Combat;

namespace WaterRoad
{
    /// <summary>A red circle on the ground at the feet of whatever the local player has targeted.</summary>
    public sealed partial class Hud
    {
        const int RingPoints = 48;
        static readonly Color RingRed = new Color(1f, 0.3f, 0.2f, 1f);   // a warm coral red: hostile, but not a stop sign
        LineRenderer ring, ringGlow;
        readonly LineRenderer[] ripples = new LineRenderer[2];
        NetworkObject ringFor;
        float ringRadius = 0.8f, ringNextShape;
        readonly float[] ringLift = new float[RingPoints];   // floor height under each point, from the feet
        readonly GradientAlphaKey[] ringAlpha = new GradientAlphaKey[8];
        readonly GradientColorKey[] ringColor = { new GradientColorKey(RingRed, 0f), new GradientColorKey(RingRed, 1f) };
        readonly Gradient ringGrad = new Gradient();

        void UpdateTargetRing()
        {
            NetworkObject t = TargetObject;
            Vitals v = t != null ? t.GetComponent<Vitals>() : null;
            bool show = t != null && t.gameObject.activeInHierarchy && (v == null || !v.Dead.Value) && PlayerCharacter.Local != null && !IntroPlaying;
            if (!show)
            {
                if (ring != null) ShowRing(false);
                ringFor = null;
                return;
            }
            if (ring == null) MakeRing();
            Vector3 c = t.transform.position;
            // Re-shape a few times a second: size from the body (bosses change form), points laid onto the floor.
            if (t != ringFor || Time.unscaledTime >= ringNextShape)
            {
                ringFor = t;
                ringNextShape = Time.unscaledTime + 0.15f;
                ringRadius = BodyRadius(t);
                for (int i = 0; i < RingPoints; i++)
                {
                    float a = i * Mathf.PI * 2f / RingPoints;
                    var off = new Vector3(Mathf.Cos(a) * ringRadius, 0f, Mathf.Sin(a) * ringRadius);
                    ringLift[i] = Floor(c + off, c.y) - c.y + 0.12f;
                }
            }
            float time = Time.unscaledTime;
            // The ring itself: see-through, its edge breathing gently, with brighter swells running round it.
            Lay(ring, c, ringRadius, time, 0.035f);
            Lay(ringGlow, c, ringRadius, time, 0.035f);
            for (int k = 0; k < 8; k++)
            {
                float u = k / 7f, a = u * Mathf.PI * 2f;
                float swell = 0.5f + 0.5f * Mathf.Sin(3f * a - time * 2.4f);
                ringAlpha[k] = new GradientAlphaKey(0.2f + 0.32f * swell, u);
            }
            ringGrad.SetKeys(ringColor, ringAlpha);
            ring.colorGradient = ringGrad;
            // Two soft waves rolling outward from the feet, one after the other, fading as they spread.
            for (int w = 0; w < ripples.Length; w++)
            {
                float phase = Mathf.Repeat(time / 2.2f + w * 0.5f, 1f);
                Lay(ripples[w], c, ringRadius * (1f + 0.6f * phase), time, 0.02f);
                Color rc = RingRed; rc.a = 0.24f * (1f - phase) * Mathf.Clamp01(phase * 5f);
                ripples[w].startColor = ripples[w].endColor = rc;
                ripples[w].widthMultiplier = 0.04f + 0.05f * phase;
            }
            ShowRing(true);
        }

        void Lay(LineRenderer lr, Vector3 c, float r, float time, float wobble)
        {
            for (int i = 0; i < RingPoints; i++)
            {
                float a = i * Mathf.PI * 2f / RingPoints;
                float rr = r * (1f + wobble * Mathf.Sin(4f * a + time * 1.6f));
                lr.SetPosition(i, c + new Vector3(Mathf.Cos(a) * rr, ringLift[i], Mathf.Sin(a) * rr));
            }
        }

        void ShowRing(bool on)
        {
            ring.enabled = on; ringGlow.enabled = on;
            foreach (LineRenderer r in ripples) r.enabled = on;
        }

        static float MeshRadius(NetworkObject t, bool skinnedOnly)
        {
            bool any = false; Bounds b = default;
            foreach (Renderer rr in t.GetComponentsInChildren<Renderer>())
            {
                if (!rr.enabled || rr is LineRenderer || rr is ParticleSystemRenderer || rr.GetComponent<TextMesh>() != null) continue;
                if (skinnedOnly && !(rr is SkinnedMeshRenderer)) continue;
                if (!any) { b = rr.bounds; any = true; } else b.Encapsulate(rr.bounds);
            }
            return any ? Mathf.Max(b.extents.x, b.extents.z) * 0.8f : 0f;
        }

        static float BodyRadius(NetworkObject t)
        {
            var cap = t.GetComponent<CapsuleCollider>();
            float body = cap != null ? cap.radius * Mathf.Max(t.transform.lossyScale.x, t.transform.lossyScale.z) : 0f;
            // The body's own mesh, not what it holds: a bow or staff on a separate renderer would make the ring too big.
            float r = MeshRadius(t, true);
            if (r <= 0f) r = MeshRadius(t, false);
            if (body > 0f) r = Mathf.Clamp(r, body, body * 2.5f);
            return Mathf.Clamp(r + 0.25f, 0.6f, 4f);
        }

        /// <summary>The floor height under a point near the target's feet, ignoring people and creatures.</summary>
        static float Floor(Vector3 p, float feetY)
        {
            int n = Physics.RaycastNonAlloc(new Vector3(p.x, feetY + 1.2f, p.z), Vector3.down, sightHits, 2.6f, ~0, QueryTriggerInteraction.Ignore);
            float best = feetY, bestD = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                Collider col = sightHits[i].collider;
                if (col == null || col.GetComponentInParent<Combatant>() != null) continue;
                float y = sightHits[i].point.y, d = Mathf.Abs(y - feetY);
                if (d < bestD) { bestD = d; best = y; }
            }
            return best;
        }

        void MakeRing()
        {
            var go = new GameObject("Target Ring");
            Shader sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            Material mat = sh != null ? new Material(sh) { color = Color.white } : null;
            ring = Line(go.transform, "Ring", mat, 0.09f);
            ringGlow = Line(go.transform, "Glow", mat, 0.26f);
            Color g = RingRed; g.a = 0.07f;
            ringGlow.startColor = ringGlow.endColor = g;
            for (int w = 0; w < ripples.Length; w++) ripples[w] = Line(go.transform, "Wave", mat, 0.08f);
        }

        static LineRenderer Line(Transform parent, string name, Material mat, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = true;
            lr.positionCount = RingPoints;
            lr.widthMultiplier = width;
            lr.numCornerVertices = 2;
            lr.alignment = LineAlignment.TransformZ;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // lie flat on the ground, not facing the camera
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            if (mat != null) lr.sharedMaterial = mat;
            lr.startColor = lr.endColor = RingRed;
            return lr;
        }
    }
}
