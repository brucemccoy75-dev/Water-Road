using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>Foam and spray riding the river, as particles (RapidsSpray), lit like the water: white by day, moonlit
    /// grey-blue at night (RiverLook.FoamTint).</summary>
    public static class MouthFoam
    {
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

        /// <summary>A loop of soft dots (foam, bubbles, spray) moving downstream (-x).</summary>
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
            vel.x = new ParticleSystem.MinMaxCurve(-speed.Item2, -speed.Item1);       // downstream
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
