using System.Collections.Generic;
using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// Small feel touches, client only: a warm flash on anything that takes a hit, a camera shake
    /// when the local player takes a big one, dust kicked up when running, and fireflies drifting
    /// through the Starting Forest. The HUD calls <see cref="Hit"/> from the health changes it sees.
    /// </summary>
    public sealed class Feel : MonoBehaviour
    {
        static Feel instance;
        readonly List<(Renderer r, float until)> flashing = new List<(Renderer, float)>();
        MaterialPropertyBlock block;
        ParticleSystem dust, flies;

        public static void Ensure(Transform parent)
        {
            if (instance != null || NetworkBootstrap.IsHeadless) return;
            var go = new GameObject("Feel");
            go.transform.SetParent(parent, false);
            instance = go.AddComponent<Feel>();
        }

        /// <summary>Something with these renderers was hit for this share of its health.</summary>
        public static void Hit(GameObject who, float share, bool isMe)
        {
            if (instance == null || who == null) return;
            foreach (Renderer r in who.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || r is LineRenderer || r.GetComponent<TextMesh>() != null) continue;
                Material m = r.sharedMaterial;   // leave glowing parts (eyes, glyphs) alone
                if (m == null || (m.HasProperty("_EmissionColor") && m.GetColor("_EmissionColor").maxColorComponent > 0.01f)) continue;
                instance.flashing.Add((r, Time.time + 0.09f));
            }
            if (isMe && share > 0.08f) PlayerMotor.Shake(Mathf.Clamp(share * 2.2f, 0.15f, 0.7f));
        }

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            dust = Particles("Dust", new Color(0.79f, 0.71f, 0.5f, 0.45f), 0.25f, 0.6f, 0.6f, 1.1f, false);
            var dm = dust.main; dm.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.1f); dm.gravityModifier = -0.02f;
            var ds = dust.shape; ds.shapeType = ParticleSystemShapeType.Hemisphere; ds.radius = 0.25f;
            flies = Particles("Fireflies", new Color(0.86f, 0.95f, 0.45f, 1f), 0.06f, 0.11f, 4f, 7f, true);
            var fm = flies.main; fm.startSpeed = 0.15f; fm.maxParticles = 80;
            var fs = flies.shape; fs.shapeType = ParticleSystemShapeType.Box; fs.scale = new Vector3(50f, 4f, 50f);
            var fn = flies.noise; fn.enabled = true; fn.strength = 0.4f; fn.frequency = 0.3f;
            var fc = flies.colorOverLifetime; fc.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.1f, 0.35f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0.2f, 0.75f), new GradientAlphaKey(0f, 1f) });
            fc.color = g;
        }

        ParticleSystem Particles(string name, Color c, float sizeMin, float sizeMax, float lifeMin, float lifeMax, bool glow)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startColor = c;
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 200;
            var em = ps.emission; em.rateOverTime = 0f;
            if (!glow)
            {
                var col = ps.colorOverLifetime; col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                          new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
                var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 1.8f));
            }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = SoftDot.Material();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        private void Update()
        {
            // Hit flashes: warm emission for a moment, then back to none.
            for (int i = flashing.Count - 1; i >= 0; i--)
            {
                var (r, until) = flashing[i];
                if (r == null) { flashing.RemoveAt(i); continue; }
                r.GetPropertyBlock(block);
                bool on = Time.time < until;
                block.SetColor("_EmissionColor", on ? new Color(0.6f, 0.45f, 0.32f) : Color.black);
                r.SetPropertyBlock(block);
                if (!on) flashing.RemoveAt(i);
            }

            PlayerCharacter me = PlayerCharacter.Local;
            if (me == null) return;
            Vector3 p = me.transform.position;
            dust.transform.position = p + Vector3.up * 0.05f;
            var de = dust.emission;
            de.rateOverTime = PlayerMotor.LocalGrounded && PlayerMotor.LocalSpeed > 5f ? 18f : 0f;
            flies.transform.position = p + Vector3.up * 1.6f;
            var fe = flies.emission;
            bool forest = !DungeonLayout.Inside(p) && p.x < WorldLayout.ForestEnd - 60f && Mathf.Abs(p.z - WorldLayout.RiverZ(p.x)) > 15f;
            fe.rateOverTime = forest ? 10f : 0f;
        }
    }
}
