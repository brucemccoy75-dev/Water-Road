using UnityEngine;
using UnityEngine.Rendering;

namespace WaterRoad.World
{
    /// <summary>
    /// How the woods feel from where the local player stands, client only. Two post-processing
    /// volumes are weighted by place: "Canopy" (darker, greener, a heavier vignette) grows with how
    /// deep under the trees you are, "Clearing" (brighter and warm) takes over in the glades, so
    /// stepping out of the trail into a clearing is a release. In the deepwood low mist drifts round
    /// you. Atmosphere reads <see cref="Canopy"/> for greener, thicker fog.
    /// </summary>
    public sealed class ForestMood : MonoBehaviour
    {
        [SerializeField] private Volume canopyVolume;
        [SerializeField] private Volume clearingVolume;

        /// <summary>0 under open sky, 1 in the deepwood (smoothed).</summary>
        public static float Canopy { get; private set; }
        /// <summary>1 standing in a clearing (smoothed).</summary>
        public static float Clearing { get; private set; }

        ParticleSystem mist;

        private void Start()
        {
            if (NetworkBootstrap.IsHeadless) { enabled = false; return; }
            mist = MakeMist();
            gameObject.AddComponent<RiverSound>();
            gameObject.AddComponent<TrailMap>();
        }

        private void OnDestroy() { Canopy = 0f; Clearing = 0f; }

        private void Update()
        {
            Vector3 p = PlayerCharacter.Local != null ? PlayerCharacter.Local.transform.position
                      : Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            float canopy = Wilds.Canopy(p.x, p.z);
            float glade = Wilds.GladeAmount(p.x, p.z, out _);
            float k = 1f - Mathf.Exp(-Time.deltaTime * 1.2f);
            Canopy = Mathf.Lerp(Canopy, canopy, k);
            Clearing = Mathf.Lerp(Clearing, glade, k);
            // Under the hill there is no canopy and no glade (off the map, Wilds still reads a canopy there).
            float open = 1f - DungeonMood.Below;
            if (canopyVolume != null) canopyVolume.weight = Canopy * open;
            if (clearingVolume != null) clearingVolume.weight = Clearing * open;

            if (mist != null)
            {
                mist.transform.position = p + Vector3.up * 0.4f;
                var em = mist.emission;
                em.rateOverTime = Mathf.Clamp01((Canopy - 0.6f) / 0.3f) * 6f;
            }
        }

        ParticleSystem MakeMist()
        {
            var go = new GameObject("Deepwood Mist");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startColor = new Color(0.72f, 0.8f, 0.74f, 0.11f);
            main.startSize = new ParticleSystem.MinMaxCurve(6f, 11f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 14f);
            main.startSpeed = 0.15f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 60;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(44f, 1.2f, 44f);
            var em = ps.emission; em.rateOverTime = 0f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = SoftDot.Material();
            r.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }
    }
}
