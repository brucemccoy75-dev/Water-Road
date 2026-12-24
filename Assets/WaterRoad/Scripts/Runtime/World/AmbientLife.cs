using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// Small life around the local player, client only, and only a little of it: pollen motes in the
    /// sun, butterflies over grass and flowers, fireflies in the shaded woods, and leaves drifting down
    /// under the canopy. Four particle systems that follow the camera; their rates follow where you
    /// stand (open sky, glade, canopy), so the woods and the Plains each feel alive in their own way.
    /// Never more than a handful of anything on screen.
    /// </summary>
    public sealed class AmbientLife : MonoBehaviour
    {
        [SerializeField] private Material spriteMaterial;   // cut-out sprites: butterfly frames and a leaf (made by Build World)

        ParticleSystem pollen, butterflies, fireflies, leaves;
        float canopy, glade, open;

        private void Start()
        {
            if (NetworkBootstrap.IsHeadless) { enabled = false; return; }
            if (GetComponent<Critters>() == null) gameObject.AddComponent<Critters>();   // fish, crabs, butterflies, scorpions, snails
            Material dot = SoftDot.Material();
            Material sprite = spriteMaterial != null ? spriteMaterial : dot;
            pollen = Make("Pollen", dot, 40, 9f, new Vector3(34, 6, 34), 0.03f, 0.07f, 0.05f);
            SetColour(pollen, new Color(1f, 0.95f, 0.8f, 0.55f), new Color(1f, 0.9f, 0.65f, 0.4f));
            Noise(pollen, 0.35f, 0.2f);

            fireflies = Make("Fireflies", dot, 30, 7f, new Vector3(30, 3, 30), 0.06f, 0.09f, 0f);
            SetColour(fireflies, new Color(0.85f, 1f, 0.45f, 1f), new Color(1f, 0.95f, 0.5f, 1f));
            Noise(fireflies, 0.6f, 0.3f);
            var flc = fireflies.colorOverLifetime;
            flc.enabled = true;
            var blink = new Gradient();
            blink.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.1f, 0.3f), new GradientAlphaKey(0.9f, 0.5f),
                        new GradientAlphaKey(0.05f, 0.7f), new GradientAlphaKey(1f, 0.85f), new GradientAlphaKey(0f, 1f) });
            flc.color = blink;

            butterflies = Make("Butterflies", sprite, 6, 14f, new Vector3(26, 2, 26), 0.16f, 0.22f, 0f);
            SetColour(butterflies, new Color(1f, 0.97f, 0.9f), new Color(0.98f, 0.72f, 0.3f));
            Noise(butterflies, 1.4f, 0.8f);
            Sheet(butterflies, true);
            var bv = butterflies.velocityOverLifetime;
            bv.enabled = true;
            bv.space = ParticleSystemSimulationSpace.World;
            // All three as ranges: Unity logs an error every frame when their modes differ.
            bv.x = bv.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            bv.y = new ParticleSystem.MinMaxCurve(-0.05f, 0.1f);

            leaves = Make("Leaves", sprite, 14, 9f, new Vector3(30, 1, 30), 0.1f, 0.15f, 0.04f);
            leaves.transform.localPosition = Vector3.up * 9f;
            SetColour(leaves, new Color(0.72f, 0.5f, 0.22f), new Color(0.55f, 0.58f, 0.25f));
            Noise(leaves, 0.5f, 0.4f);
            Sheet(leaves, false);
            var rot = leaves.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-2f, 2f);
        }

        ParticleSystem Make(string name, Material mat, int max, float life, Vector3 box, float minSize, float maxSize, float gravity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.maxParticles = max;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        static void SetColour(ParticleSystem ps, Color a, Color b)
        {
            var main = ps.main;
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
        }

        static void Noise(ParticleSystem ps, float strength, float frequency)
        {
            var n = ps.noise;
            n.enabled = true;
            n.strength = strength;
            n.frequency = frequency;
            n.scrollSpeed = 0.2f;
            n.quality = ParticleSystemNoiseQuality.Low;
        }

        /// <summary>The sprite sheet is 4 frames across: wings open, wings closed, a leaf, a spare.</summary>
        static void Sheet(ParticleSystem ps, bool flap)
        {
            var ts = ps.textureSheetAnimation;
            ts.enabled = true;
            ts.mode = ParticleSystemAnimationMode.Grid;
            ts.numTilesX = 4;
            ts.numTilesY = 1;
            ts.animation = ParticleSystemAnimationType.WholeSheet;
            if (flap)
            {
                // Flap between the first two frames, about 8 times a second.
                ts.frameOverTime = new ParticleSystem.MinMaxCurve(0f, 0.49f);
                ts.timeMode = ParticleSystemAnimationTimeMode.FPS;
                ts.fps = 16f;
                ts.startFrame = 0f;
            }
            else
            {
                ts.frameOverTime = new ParticleSystem.MinMaxCurve(0.5f);
                ts.startFrame = 0f;
            }
        }

        private void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam == null || pollen == null) return;
            Vector3 p = PlayerCharacter.Local != null ? PlayerCharacter.Local.transform.position : cam.transform.position;
            transform.position = p;
            float k = 1f - Mathf.Exp(-Time.deltaTime * 0.7f);
            canopy = Mathf.Lerp(canopy, Wilds.Canopy(p.x, p.z), k);
            glade = Mathf.Lerp(glade, Mathf.Max(Wilds.GladeAmount(p.x, p.z, out _), Wilds.Meadow(p.x, p.z) * 0.8f), k);
            open = Mathf.Lerp(open, Wilds.Openness(p.x, p.z), k);
            float sun = 1f - S(0.25f, 0.75f, canopy);
            float shade = S(0.4f, 0.85f, canopy);

            Rate(pollen, 2.5f * sun * (0.4f + glade * 1.2f));
            Rate(butterflies, 0.35f * sun * Mathf.Max(glade, open * 0.7f));
            Rate(fireflies, 3.5f * shade);
            Rate(leaves, 1.2f * S(0.2f, 0.6f, canopy) * (1f - open));
        }

        static float S(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        static void Rate(ParticleSystem ps, float r)
        {
            var e = ps.emission;
            e.rateOverTime = r;
        }
    }
}
