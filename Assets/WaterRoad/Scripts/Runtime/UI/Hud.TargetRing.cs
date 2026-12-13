using FishNet.Object;
using UnityEngine;
using WaterRoad.Combat;

namespace WaterRoad
{
    /// <summary>A red circle on the ground at the feet of whatever the local player has targeted.</summary>
    public sealed partial class Hud
    {
        const int RingPoints = 40;
        static readonly Color RingRed = new Color(0.9f, 0.12f, 0.08f, 0.9f);
        LineRenderer ring;
        NetworkObject ringFor;
        float ringRadius = 0.8f, ringNextShape;
        readonly Vector3[] ringPts = new Vector3[RingPoints];

        void UpdateTargetRing()
        {
            NetworkObject t = TargetObject;
            Vitals v = t != null ? t.GetComponent<Vitals>() : null;
            bool show = t != null && t.gameObject.activeInHierarchy && (v == null || !v.Dead.Value) && PlayerCharacter.Local != null && !IntroPlaying;
            if (!show)
            {
                if (ring != null) ring.enabled = false;
                ringFor = null;
                return;
            }
            if (ring == null) ring = MakeRing();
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
                    ringPts[i] = off + Vector3.up * (Floor(c + off, c.y) - c.y + 0.06f);
                }
            }
            for (int i = 0; i < RingPoints; i++) ring.SetPosition(i, c + ringPts[i]);
            ring.enabled = true;
        }

        static float BodyRadius(NetworkObject t)
        {
            var cap = t.GetComponent<CapsuleCollider>();
            float r = cap != null ? cap.radius * Mathf.Max(t.transform.lossyScale.x, t.transform.lossyScale.z) : 0f;
            bool any = false; Bounds b = default;
            foreach (Renderer rr in t.GetComponentsInChildren<Renderer>())
            {
                if (!rr.enabled || rr is LineRenderer || rr is ParticleSystemRenderer || rr.GetComponent<TextMesh>() != null) continue;
                if (!any) { b = rr.bounds; any = true; } else b.Encapsulate(rr.bounds);
            }
            if (any) r = Mathf.Max(r, Mathf.Max(b.extents.x, b.extents.z) * 0.8f);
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

        LineRenderer MakeRing()
        {
            var go = new GameObject("Target Ring");
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = true;
            lr.positionCount = RingPoints;
            lr.widthMultiplier = 0.09f;
            lr.numCornerVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            Shader s = Shader.Find("Sprites/Default");
            if (s == null) s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (s != null) lr.sharedMaterial = new Material(s) { color = Color.white };
            lr.startColor = lr.endColor = RingRed;
            return lr;
        }
    }
}
