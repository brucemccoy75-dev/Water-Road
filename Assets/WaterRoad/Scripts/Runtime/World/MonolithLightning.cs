using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// Purple lightning around a monolith (client only, nothing networked): jagged bolts that crawl
    /// over the stone or strike the ground near it, a flash of light with each, and slow purple motes
    /// rising round it. Purple is Bruce's call for the monoliths; the style guide keeps cyan for other
    /// architect things.
    /// </summary>
    public sealed class MonolithLightning : MonoBehaviour
    {
        public static readonly Color Purple = new Color32(0x9B, 0x5C, 0xFF, 255);
        const int Bolts = 4;
        const int Segments = 12;

        /// <summary>A cutscene has its own light at the stone: no stirring meanwhile.</summary>
        public static bool Still;

        static Material mat;
        Bounds stone;
        LineRenderer[] lines;
        float[] born, life;
        Vector3[][] paths;
        Light flash;
        float next;

        public static void Attach(Monolith m)
        {
            if (NetworkBootstrap.IsHeadless || m.GetComponent<MonolithLightning>() != null) return;
            m.gameObject.AddComponent<MonolithLightning>();
        }

        static Material Mat()
        {
            if (mat != null) return mat;
            mat = Resources.Load<Material>("Lightning");
            if (mat == null)
            {
                mat = new Material(Shader.Find("Sprites/Default"));
                mat.color = Purple;
            }
            return mat;
        }

        private void Start()
        {
            // The stone's extent, from whatever art the monolith carries.
            bool any = false;
            var glyphs = new System.Collections.Generic.List<(Renderer, int)>();
            foreach (Renderer r in GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || r is LineRenderer) continue;
                Material[] ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                    if (ms[i] != null && ms[i].name.StartsWith("SignalCyan")) glyphs.Add((r, i));
                if (!any) { stone = r.bounds; any = true; } else stone.Encapsulate(r.bounds);
            }
            if (!any || stone.size.y < 1f) stone = new Bounds(transform.position + Vector3.up * 3f, new Vector3(2f, 6f, 2f));
            cyanGlyphs = glyphs.ToArray();
            pulse = new MaterialPropertyBlock();
            phase = Random.Range(0f, 10f);
            nextStir = Time.time + Random.Range(2f, 12f);
            Transform glowT = transform.Find("Glow");
            restGlow = glowT != null ? glowT.GetComponent<Light>() : null;
            if (restGlow != null) { restGlowFull = restGlow.intensity; restGlow.intensity = 0f; }

            lines = new LineRenderer[Bolts];
            born = new float[Bolts];
            life = new float[Bolts];
            paths = new Vector3[Bolts][];
            for (int i = 0; i < Bolts; i++)
            {
                var go = new GameObject("Bolt");
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = Mat();
                lr.useWorldSpace = true;
                lr.positionCount = Segments + 1;
                lr.numCapVertices = 2;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.enabled = false;
                lines[i] = lr;
                paths[i] = new Vector3[Segments + 1];
            }

            var lg = new GameObject("Flash");
            lg.transform.SetParent(transform, false);
            lg.transform.position = stone.center + Vector3.up * stone.extents.y * 0.6f;
            flash = lg.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.color = Purple;
            flash.range = 14f;
            flash.intensity = 0f;
            flash.shadows = LightShadows.None;

            Motes();
            next = Time.time + Random.Range(0.2f, 0.8f);
        }

        /// <summary>Slow purple sparks drifting up round the stone.</summary>
        void Motes()
        {
            var go = new GameObject("Motes");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(stone.center.x, stone.min.y + 0.3f, stone.center.z);
            go.transform.rotation = Quaternion.Euler(-90, 0, 0);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.15f);
            main.startColor = new ParticleSystem.MinMaxGradient(Purple, Color.Lerp(Purple, Color.white, 0.45f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 300;
            var em = ps.emission;
            em.rateOverTime = 0f;
            moteEmission = em;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = Mathf.Max(stone.extents.x, stone.extents.z) + 1.2f;
            sh.radiusThickness = 0.6f;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            // All three orbital curves in the same mode, or the player logs "Particle Orbital Velocity
            // curves must all be in the same mode" every frame (tens of thousands of lines a test).
            vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);   // a slow swirl round the stone
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.z = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);            // local +Z is up here
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Purple, 0f), new GradientColorKey(Color.Lerp(Purple, Color.white, 0.3f), 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.2f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.4f;
            noise.frequency = 0.6f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = SoftDot.Material();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
        }

        /// <summary>A point on the stone's skin at a height share t (0 foot, 1 top).</summary>
        Vector3 OnStone(float t)
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            Vector3 c = stone.center;
            return new Vector3(c.x + Mathf.Cos(a) * stone.extents.x * 1.05f, stone.min.y + stone.size.y * t, c.z + Mathf.Sin(a) * stone.extents.z * 1.05f);
        }

        void Strike(int i)
        {
            Vector3 a = OnStone(Random.Range(0.55f, 1f));
            Vector3 b;
            if (Random.value < 0.55f)
            {
                // Down to the ground a few metres out.
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float dist = Mathf.Max(stone.extents.x, stone.extents.z) + Random.Range(1.5f, 4.5f);
                b = new Vector3(stone.center.x + Mathf.Cos(ang) * dist, stone.max.y + 5f, stone.center.z + Mathf.Sin(ang) * dist);
                b.y = Physics.Raycast(b, Vector3.down, out RaycastHit hit, 60f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : stone.min.y;
            }
            else b = OnStone(Random.Range(0.05f, 0.6f));   // crawling over the stone

            Vector3[] p = paths[i];
            Vector3 dir = b - a;
            Vector3 side = Vector3.Cross(dir.normalized, Vector3.up);
            if (side.sqrMagnitude < 0.01f) side = Vector3.right;
            side.Normalize();
            Vector3 side2 = Vector3.Cross(dir.normalized, side);
            float amp = Mathf.Clamp(dir.magnitude * 0.08f, 0.15f, 0.6f);
            for (int k = 0; k <= Segments; k++)
            {
                float t = k / (float)Segments;
                float env = Mathf.Sin(t * Mathf.PI);
                p[k] = a + dir * t + (side * Random.Range(-amp, amp) + side2 * Random.Range(-amp, amp)) * env;
            }
            LineRenderer lr = lines[i];
            lr.SetPositions(p);
            lr.widthMultiplier = Random.Range(0.09f, 0.18f);
            lr.enabled = true;
            born[i] = Time.time;
            life[i] = Random.Range(0.12f, 0.28f);
            flash.intensity = Random.Range(3f, 6f);
        }

        static readonly Color ArchitectCyan = new Color32(0x5F, 0xE3, 0xE0, 255);
        // The renderer and which of its materials: the stone and its glyphs are one mesh, and lighting all of it turned
        // the whole slab white, a third of the screen for anyone standing at it (Bruce's report of 12-23).
        (Renderer r, int material)[] cyanGlyphs;
        MaterialPropertyBlock pulse;
        float phase, surge, stirUntil, nextStir, restGlowFull;
        Light restGlow;                       // the builder's steady cyan light: off at rest now
        ParticleSystem.EmissionModule? moteEmission;

        private void Update()
        {
            if (lines == null) return;
            // The glyphs breathe: HDR cyan between 2.6 and 5, so bloom catches them.
            if (cyanGlyphs != null && cyanGlyphs.Length > 0)
            {
                // Mostly at rest, a low steady glow; during a stir they surge, then settle again.
                surge = Mathf.MoveTowards(surge, Time.time < stirUntil ? 1f : 0f, Time.deltaTime * (Time.time < stirUntil ? 4f : 0.9f));
                // At rest the stone is neutral: no glow at all. Only a stir lights the glyphs.
                float s = surge * 4.5f + (flash != null ? flash.intensity * 0.2f : 0f);
                if (restGlow != null) restGlow.intensity = restGlowFull * surge;
                if (moteEmission.HasValue) { var em = moteEmission.Value; em.rateOverTime = Time.time < stirUntil ? 40f : 0f; }
                pulse.SetColor("_EmissionColor", ArchitectCyan * s);
                foreach (var (r, material) in cyanGlyphs) if (r != null) r.SetPropertyBlock(pulse, material);
            }
            // The stone stirs now and then (every 6 to 16 s, each stone on its own clock): a second or
            // two of lightning and a surge in the glyphs, then quiet.
            if (Still) { stirUntil = 0f; nextStir = Mathf.Max(nextStir, Time.time + 8f); }
            if (Time.time >= nextStir)
            {
                stirUntil = Time.time + Random.Range(0.8f, 2.2f);
                nextStir = Time.time + Random.Range(8f, 22f);
                next = Time.time;
            }
            if (Time.time < stirUntil && Time.time >= next)
            {
                next = Time.time + Random.Range(0.12f, 0.5f);
                for (int i = 0; i < Bolts; i++)
                    if (!lines[i].enabled) { Strike(i); break; }
            }
            for (int i = 0; i < Bolts; i++)
            {
                LineRenderer lr = lines[i];
                if (!lr.enabled) continue;
                float age = (Time.time - born[i]) / life[i];
                if (age >= 1f) { lr.enabled = false; continue; }
                // Flicker: the bolt jitters and fades out.
                if (Random.value < 0.35f)
                {
                    Vector3[] p = paths[i];
                    for (int k = 1; k < Segments; k++) p[k] += Random.insideUnitSphere * 0.04f;
                    lr.SetPositions(p);
                }
                Color c = Color.Lerp(Color.white, Purple, Mathf.Clamp01(age * 2.5f));
                c.a = 1f - age * age;
                lr.startColor = c;
                lr.endColor = c;
            }
            flash.intensity = Mathf.MoveTowards(flash.intensity, 0f, Time.deltaTime * 25f);
        }
    }
}
