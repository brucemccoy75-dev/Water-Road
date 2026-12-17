using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// Water boiling up against the great wall at the river's mouth, as if the river rushes in from
    /// under it: a churn of white foam on the surface along the wall's foot, bubbles welling up and
    /// drifting off downstream, and spray leaping at the sluice. Client only; the span is set by the
    /// world builder (where the wall stands in water).
    /// </summary>
    public sealed class MouthFoam : MonoBehaviour
    {
        public float zMin = 300f, zMax = 500f;
        public float waterY = 9f;

        static readonly Color Foam = new Color32(0xDD, 0xE3, 0xDC, 255);
        static readonly Color Teal = new Color32(0x9C, 0xC3, 0xD9, 255);

        private void Start()
        {
            if (NetworkBootstrap.IsHeadless) { enabled = false; return; }
            float len = Mathf.Max(4f, zMax - zMin);
            Vector3 centre = new Vector3(transform.position.x, waterY, (zMin + zMax) / 2f);
            // Churn: big, slow, flat blobs of foam lying on the water at the foot of the wall.
            Make("Churn", centre + Vector3.right * 2.5f, new Vector3(5f, 0.1f, len), rate: len * 3.2f,
                life: (2.5f, 4.5f), size: (1.6f, 3.4f), speed: (0.6f, 1.6f), up: 0f, colour: Foam, alpha: 0.75f, gravity: 0f);
            // Bubbles: small dots welling up and riding the current away from the wall.
            Make("Bubbles", centre + Vector3.right * 4f, new Vector3(8f, 0.1f, len), rate: len * 6f,
                life: (2f, 5f), size: (0.12f, 0.35f), speed: (0.8f, 2.4f), up: 0.15f, colour: Color.Lerp(Foam, Teal, 0.25f), alpha: 0.9f, gravity: 0f);
            // Spray: droplets thrown up where the water bursts out of the sluice.
            Make("Spray", centre + Vector3.right * 1.2f + Vector3.up * 0.2f, new Vector3(1.5f, 0.1f, len), rate: len * 2.2f,
                life: (0.6f, 1.3f), size: (0.15f, 0.5f), speed: (2.5f, 5f), up: 1f, colour: Foam, alpha: 0.85f, gravity: 1f);
        }

        readonly System.Collections.Generic.List<(ParticleSystem ps, Color c)> made = new System.Collections.Generic.List<(ParticleSystem, Color)>();
        float nextTint;

        // Lit like the water (12-17): white by day, moonlit grey-blue at night (RiverLook.FoamTint).
        private void Update()
        {
            if (Time.time < nextTint) return;
            nextTint = Time.time + 0.5f;
            Tint(made);
        }

        public static void Tint(System.Collections.Generic.List<(ParticleSystem ps, Color c)> list)
        {
            foreach (var (ps, c) in list)
            {
                if (ps == null) continue;
                var main = ps.main;
                Color t = c * RiverLook.FoamTint; t.a = c.a;
                main.startColor = t;
            }
        }

        void Make(string name, Vector3 pos, Vector3 box, float rate, (float, float) life, (float, float) size,
            (float, float) speed, float up, Color colour, float alpha, float gravity)
        {
            var ps = Make(transform, name, pos, box, rate, life, size, speed, up, colour, alpha, gravity);
            Color c = colour; c.a = alpha;
            made.Add((ps, c));
        }

        /// <summary>A loop of soft dots (foam, bubbles, spray) moving downstream (+x); also used by RapidsSpray.</summary>
        public static ParticleSystem Make(Transform parent, string name, Vector3 pos, Vector3 box, float rate, (float, float) life, (float, float) size,
            (float, float) speed, float up, Color colour, float alpha, float gravity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.Item1, life.Item2);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(size.Item1, size.Item2);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            Color c = colour; c.a = alpha;
            main.startColor = c;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.CeilToInt(rate * life.Item2 * 1.2f);
            var em = ps.emission;
            em.rateOverTime = rate;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = box;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(speed.Item1, speed.Item2);       // away from the wall, downstream
            vel.y = new ParticleSystem.MinMaxCurve(up * speed.Item1, up * speed.Item2);
            vel.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.6f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.5f;
            noise.frequency = 0.4f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = SoftDot.Material();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (gravity == 0f && up < 0.5f)
            {
                // Lie flat on the water rather than face the camera.
                r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            }
            ps.Play();
            return ps;
        }
    }
}
