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

        private void OnDestroy() { Canopy = 0f; Clearing = 0f; if (baseLodBias > 0f) QualitySettings.lodBias = baseLodBias; }

        // In the woods the far trees are hidden behind the near trunks, yet every tree out to a
        // kilometre was drawn (forest-swells-east: 19M triangles, 90 fps). In the wood, away from the
        // river, the LOD bias drops so far trees cull sooner; in the open (Watch Hill, the plains, the
        // riverbanks) it stays as set, and the far forest seen from there is untouched.
        const float DeepwoodLodScale = 0.4f;
        float baseLodBias = -1f;

        private void Update()
        {
            Vector3 p = PlayerCharacter.Local != null ? PlayerCharacter.Local.transform.position
                      : Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            float canopy = Wilds.Canopy(p.x, p.z);
            float glade = Wilds.GladeAmount(p.x, p.z, out _);
            float k = 1f - Mathf.Exp(-Time.deltaTime * 1.2f);
            Canopy = Mathf.Lerp(Canopy, canopy, k);
            if (baseLodBias < 0f) baseLodBias = QualitySettings.lodBias;
            // In the opening wood (clearings too, which are walled by trees), not out on the river.
            float wood = (1f - Relief.Plains(p.x)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(15f, 45f, WorldLayout.ShoreDistance(p.x, p.z)))
                       * (1f - 0.35f * Wilds.Meadow(p.x, p.z));   // from the meadow you see the tree line: more detail than in the wood, not all of it (full cost 10%)
            float bias = baseLodBias * Mathf.Lerp(1f, DeepwoodLodScale, wood * (1f - DungeonMood.Below));
            if (Mathf.Abs(bias - QualitySettings.lodBias) > 0.02f) QualitySettings.lodBias = bias;
            Clearing = Mathf.Lerp(Clearing, glade, k);
            // In the Reborn house there is no canopy and no glade (off the map, Wilds still reads a canopy there).
            float open = 1f - DungeonMood.Below;
            if (canopyVolume != null) canopyVolume.weight = Canopy * open;
            if (clearingVolume != null) clearingVolume.weight = Clearing * open;

            if (mist != null)
            {
                mist.transform.position = p + Vector3.up * 0.4f;
                var em = mist.emission;
                em.rateOverTime = Mathf.Max(Mathf.Clamp01((Canopy - 0.6f) / 0.3f), EstateLayout.Mist(p.x, p.z) * open) * 6f;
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
            // Soft where it meets the ground: a plain sprite is cut off there in a hard straight line.
            var m = SpellFx.Mat("Mist", SoftDot.Texture(), Color.white, 0f);
            m.SetFloat("_SoftFade", 2.5f);
            m.SetFloat("_NearFade", 3f);
            r.sharedMaterial = m;
            r.SetActiveVertexStreams(SpellFx.streams);
            r.maxParticleSize = 2f;
            r.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }
    }
}
