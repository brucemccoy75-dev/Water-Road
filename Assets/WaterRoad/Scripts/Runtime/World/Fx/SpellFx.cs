using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>What part of a cast the server is telling observers about (PlayerActions.RpcFx).</summary>
    public enum FxPhase : byte { Begin = 0, Release = 1, Impact = 2, Cancel = 3 }

    /// <summary>One ability's look. Effects plug in by id (<see cref="SpellFx.Register"/>).</summary>
    public interface ISpellEffect
    {
        /// <summary>seconds: for Begin, how long the readying lasts.</summary>
        void Play(FxPhase phase, Transform caster, Transform target, float seconds);
        void Tick(float dt);
    }

    /// <summary>
    /// Spell effects, client only (12-19). The server sends begin / release / impact / cancel for an ability to
    /// everyone who can see the caster (PlayerActions.RpcFx); this plays the matching <see cref="ISpellEffect"/>.
    /// Holds what effects share, all built in code and pooled: one world-space particle system per kind of
    /// particle (sparks that bounce off the ground, glows and flash frames, rings, smoke, scorch, motes, heat
    /// shimmer) fed by Emit, so many casts cost no more objects than one; jagged bolts (<see cref="FxBolt"/>);
    /// short point-light pulses. Effects quality (Options > Graphics) scales the particle counts and turns the
    /// shimmer off at Low. <see cref="Speed"/> slows every effect (and only the effects) for close looks.
    /// </summary>
    public sealed class SpellFx : MonoBehaviour
    {
        public static SpellFx Instance { get; private set; }

        /// <summary>Abilities that have an effect: the server sends RpcFx only for these.</summary>
        public static readonly string[] WithEffects = { "spark", "recharge" };
        public static bool Has(string id) => id != null && Array.IndexOf(WithEffects, id) >= 0;

        /// <summary>Dev: effects run this many times as fast (0.1 = slow motion) - /fxspeed.</summary>
        public static float Speed = 1f;
        public static float Dt => Time.deltaTime * Speed;
        /// <summary>Phases the server has sent this client (dev: /fxstats shows it).</summary>
        public static int Received;

        // ---- Quality: 0 Low, 1 Medium, 2 High (PlayerPrefs wr.fxq) ----
        const string QualityPref = "wr.fxq";
        static int quality = -1;
        public static int Quality
        {
            get { if (quality < 0) quality = Mathf.Clamp(PlayerPrefs.GetInt(QualityPref, 2), 0, 2); return quality; }
            set { quality = Mathf.Clamp(value, 0, 2); PlayerPrefs.SetInt(QualityPref, quality); if (Instance != null) Instance.ApplyQuality(); }
        }
        public static readonly string[] QualityNames = { "Low", "Medium", "High" };
        /// <summary>Particle counts are multiplied by this.</summary>
        public static float CountScale => Quality == 0 ? 0.4f : Quality == 1 ? 0.7f : 1f;
        public static bool Distortion => Quality > 0;
        public static int Count(int high) => Mathf.Max(1, Mathf.RoundToInt(high * CountScale));

        // ---- Colours: the Architect's cyan (#5FF2FF) at the edges, blue-white at the core, copper sparks ----
        public static readonly Color Cyan = new Color32(0x5F, 0xF2, 0xFF, 255);
        public static readonly Color HotWhite = new Color(0.86f, 0.95f, 1f, 1f);
        public static readonly Color Copper = new Color(1f, 0.55f, 0.22f, 1f);

        // ---- Shared pieces ----
        public ParticleSystem Sparks, Glows, Rings, Smoke, Scorch, Motes, Shimmer, Flames, Embers;
        public Material BoltCore, BoltGlow;
        ParticleSystem[] all;
        ParticleSystem[] All => all ?? (all = new[] { Sparks, Glows, Rings, Smoke, Scorch, Motes, Shimmer, Flames, Embers });
        readonly List<FxBolt> bolts = new List<FxBolt>();
        AnimationCurve taper;

        const int LightCount = 6;
        readonly Light[] lights = new Light[LightCount];
        readonly float[] lightBorn = new float[LightCount], lightLife = new float[LightCount], lightPeak = new float[LightCount];
        readonly Transform[] lightFollow = new Transform[LightCount];
        readonly Vector3[] lightOffset = new Vector3[LightCount];

        readonly Dictionary<string, ISpellEffect> effects = new Dictionary<string, ISpellEffect>();
        float clock;   // the effects' own time (Speed applied)
        public static float Now => Instance != null ? Instance.clock : 0f;

        public static void Ensure(Transform parent)
        {
            if (Instance != null || NetworkBootstrap.IsHeadless) return;
            var go = new GameObject("SpellFx");
            if (parent != null) go.transform.SetParent(parent, false);
            go.AddComponent<SpellFx>();
        }

        public void Register(string id, ISpellEffect fx) => effects[id] = fx;

        /// <summary>Every phase played, before the effect (SparkCam follows the tutorial spark).</summary>
        public static event Action<string, FxPhase, Transform, Transform> Played;

        /// <summary>The server said so (or the FX Lab did): play this ability's phase.</summary>
        public static void Play(string id, FxPhase phase, Transform caster, Transform target, float seconds)
        {
            if (Instance == null || id == null || caster == null) return;
            Played?.Invoke(id, phase, caster, target);
            if (Instance.effects.TryGetValue(id, out ISpellEffect fx)) fx.Play(phase, caster, target, seconds);
        }

        private void Awake()
        {
            Instance = this;
            FxTextures.Ensure();
            taper = new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.12f, 1f), new Keyframe(0.85f, 0.9f), new Keyframe(1f, 0.25f));

            BoltCore = Mat("BoltCore", FxTextures.Line, new Color(5f, 7.5f, 9f, 1f), 1f, core: 1.2f, corePow: 3f);
            BoltGlow = Mat("BoltGlow", FxTextures.Line, new Color(0.22f, 0.85f, 1f) * 4.5f, 1f, core: 0f);
            BoltCore.SetFloat("_Line", 1f);
            BoltGlow.SetFloat("_Line", 1f);
            BoltGlow.SetFloat("_Distort", 0.06f);
            BoltGlow.SetVector("_NoiseST", new Vector4(3f, 0.5f, -6f, 0f));

            // Sparks: stretched along their speed, white-hot cores, gravity, bounce off the world.
            Sparks = System("Sparks", Mat("Sparks", FxTextures.Spark, Color.white * 5f, 1f, core: 1.4f, corePow: 2f), 320, ParticleSystemRenderMode.Stretch, ps =>
            {
                var m = ps.main; m.gravityModifier = 1f;
                var r = ps.GetComponent<ParticleSystemRenderer>(); r.velocityScale = 0.035f; r.lengthScale = 1.2f; r.maxParticleSize = 0.2f;
                var lv = ps.limitVelocityOverLifetime; lv.enabled = true; lv.drag = 1.1f; lv.multiplyDragByParticleSize = false; lv.multiplyDragByParticleVelocity = false;
                Fade(ps, 0.0f, 0.75f);
                var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1), new Keyframe(1, 0.35f)));
                var c = ps.collision; c.enabled = true; c.type = ParticleSystemCollisionType.World; c.mode = ParticleSystemCollisionMode.Collision3D;
                c.bounce = 0.42f; c.dampen = 0.28f; c.lifetimeLoss = 0.12f; c.radiusScale = 0.2f; c.maxCollisionShapes = 64;
                c.collidesWith = ~(1 << 5); c.enableDynamicColliders = false;
            });
            // Glows: soft round light (the charge orb, flashes). Size and colour per emit.
            Glows = System("Glows", Mat("Glows", FxTextures.Glow, Color.white * 3f, 1f, core: 1f, corePow: 4f), 120, ParticleSystemRenderMode.Billboard, ps =>
            {
                Fade(ps, 0f, 1f);
                var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.75f), new Keyframe(0.3f, 1f), new Keyframe(1, 1.1f)));
            });
            // Rings: flat on the ground, racing outward.
            Rings = System("Rings", Mat("Rings", FxTextures.Ring, new Color(0.37f, 0.95f, 1f) * 3f, 1f, core: 0.6f, corePow: 3f), 16, ParticleSystemRenderMode.HorizontalBillboard, ps =>
            {
                var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.15f, 0, 5f), new Keyframe(1, 1f, 0.2f, 0)));
                Fade(ps, 0f, 0.4f);
            });
            // Smoke: ozone, pale blue-grey, alpha blended, eaten away by the noise as it rises.
            var smokeMat = Mat("Smoke", FxTextures.Smoke, new Color(0.78f, 0.86f, 0.92f, 1f), 0f, core: 0f);
            smokeMat.SetFloat("_Erode", 1.05f); smokeMat.SetFloat("_ErodeSoft", 0.3f); smokeMat.SetFloat("_Distort", 0.12f);
            smokeMat.SetVector("_NoiseST", new Vector4(0.8f, 0.8f, 0.05f, 0.18f));
            smokeMat.SetColor("_EdgeColor", new Color(0.3f, 0.9f, 1f) * 0.5f);
            smokeMat.SetFloat("_SoftFade", 0.8f);
            Smoke = System("Smoke", smokeMat, 40, ParticleSystemRenderMode.Billboard, ps =>
            {
                var m = ps.main; m.gravityModifier = -0.03f; m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.45f), new Keyframe(1, 1.5f)));
                var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
                var lv = ps.limitVelocityOverLifetime; lv.enabled = true; lv.drag = 1.6f; lv.multiplyDragByParticleSize = false; lv.multiplyDragByParticleVelocity = false;
                var no = ps.noise; no.enabled = true; no.strength = 0.25f; no.frequency = 0.6f; no.scrollSpeed = 0.3f; no.quality = ParticleSystemNoiseQuality.Low;
                Fade(ps, 0.12f, 0.9f);
            });
            // Scorch: a dark soft mark on the ground that erodes away.
            var scorchMat = Mat("Scorch", FxTextures.Smoke, new Color(0.05f, 0.06f, 0.07f, 0.75f), 0f, core: 0f);
            scorchMat.SetFloat("_Erode", 1.0f); scorchMat.SetFloat("_ErodeSoft", 0.25f); scorchMat.SetFloat("_SoftFade", 0.15f);
            scorchMat.SetColor("_EdgeColor", new Color(1f, 0.45f, 0.15f) * 0.0f);
            Scorch = System("Scorch", scorchMat, 12, ParticleSystemRenderMode.HorizontalBillboard, ps =>
            {
                var m = ps.main; m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                Fade(ps, 0.02f, 0.8f);
            });
            // Motes: little cyan embers drifting off and fading.
            Motes = System("Motes", Mat("Motes", FxTextures.Spark, new Color(0.37f, 0.95f, 1f) * 4f, 1f, core: 1.2f, corePow: 2f), 80, ParticleSystemRenderMode.Billboard, ps =>
            {
                var m = ps.main; m.gravityModifier = -0.04f;
                var no = ps.noise; no.enabled = true; no.strength = 0.6f; no.frequency = 1.4f; no.scrollSpeed = 0.8f; no.quality = ParticleSystemNoiseQuality.Low;
                var lv = ps.limitVelocityOverLifetime; lv.enabled = true; lv.drag = 2.2f; lv.multiplyDragByParticleSize = false; lv.multiplyDragByParticleVelocity = false;
                FadeFlicker(ps);
            });
            // Flames: licking fire, white so the emit colour picks the hue (Recharge's red life), eaten away as it rises.
            var flameMat = Mat("Flames", FxTextures.Smoke, Color.white * 2.2f, 0.35f, core: 0.35f, corePow: 3f);   // mostly alpha-blended and not too hot, so a red emit stays red over a blue sky and under bloom
            flameMat.SetFloat("_Erode", 1.1f); flameMat.SetFloat("_ErodeSoft", 0.35f); flameMat.SetFloat("_Distort", 0.22f);
            flameMat.SetVector("_NoiseST", new Vector4(1.2f, 1.2f, 0f, -0.9f));
            flameMat.SetColor("_EdgeColor", new Color(1f, 0.25f, 0.08f) * 1.2f);
            flameMat.SetFloat("_SoftFade", 0.2f);
            Flames = System("Flames", flameMat, 60, ParticleSystemRenderMode.Billboard, ps =>
            {
                var m = ps.main; m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(0.3f, 1f), new Keyframe(1, 0.35f)));
                var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-1f, 1f);
                Fade(ps, 0.1f, 0.6f);
            });
            // Embers: little white-hot points whose hue comes from the emit colour (wisp trails, gold and red motes).
            Embers = System("Embers", Mat("Embers", FxTextures.Spark, Color.white * 4f, 1f, core: 1.0f, corePow: 2f), 260, ParticleSystemRenderMode.Billboard, ps =>
            {
                var no = ps.noise; no.enabled = true; no.strength = 0.15f; no.frequency = 1.2f; no.scrollSpeed = 0.6f; no.quality = ParticleSystemNoiseQuality.Low;
                var lv = ps.limitVelocityOverLifetime; lv.enabled = true; lv.drag = 1.5f; lv.multiplyDragByParticleSize = false; lv.multiplyDragByParticleVelocity = false;
                var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0.3f)));
                Fade(ps, 0f, 0.5f);
            });
            // Heat shimmer (Medium and High).
            Shader dsh = Resources.Load<Shader>("Fx/WRFxDistort");
            if (dsh != null)
            {
                var dm = new Material(dsh) { name = "FxShimmer" };
                dm.SetTexture("_MainTex", FxTextures.Ring);
                dm.SetTexture("_NoiseTex", FxTextures.Noise);
                Shimmer = System("Shimmer", dm, 8, ParticleSystemRenderMode.Billboard, ps =>
                {
                    var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.2f, 0, 3f), new Keyframe(1, 1f)));
                    Fade(ps, 0f, 0.3f);
                });
            }

            for (int i = 0; i < 16; i++) bolts.Add(new FxBolt(transform, BoltCore, BoltGlow, taper));
            for (int i = 0; i < LightCount; i++)
            {
                var go = new GameObject("FxLight");
                go.transform.SetParent(transform, false);
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                l.renderMode = LightRenderMode.ForcePixel;
                l.enabled = false;
                lights[i] = l;
            }

            Register("spark", new SparkFx(this));
            Register("recharge", new RechargeFx(this));
            ApplyQuality();
            Debug.Log("[WaterRoad] fx: spell effects ready (" + QualityNames[Quality] + ")");
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        void ApplyQuality()
        {
            if (Sparks == null) return;
            var c = Sparks.collision;
            c.quality = Quality == 0 ? ParticleSystemCollisionQuality.Low : ParticleSystemCollisionQuality.Medium;
        }

        float appliedSpeed = -1f;

        private void Update()
        {
            float dt = Dt;
            clock += dt;
            if (!Mathf.Approximately(appliedSpeed, Speed))
            {
                appliedSpeed = Speed;
                foreach (ParticleSystem ps in All)
                    if (ps != null) { var m = ps.main; m.simulationSpeed = Speed; }
            }
            foreach (var kv in effects) kv.Value.Tick(dt);
            TickLights();
        }

        // ---- Building ----

        static Shader fxShader;

        /// <summary>A WRFx material. additive 1 adds light, 0 is alpha blended; colour is HDR.</summary>
        public static Material Mat(string name, Texture tex, Color hdr, float additive, float core = 0f, float corePow = 5f)
        {
            if (fxShader == null) fxShader = Resources.Load<Shader>("Fx/WRFx");
            var m = new Material(fxShader != null ? fxShader : Shader.Find("Sprites/Default")) { name = "Fx" + name };
            m.SetTexture("_MainTex", tex);
            m.SetTexture("_NoiseTex", FxTextures.Noise);
            m.SetColor("_Color", hdr);
            m.SetFloat("_Additive", additive);
            m.SetFloat("_CoreBoost", core);
            m.SetFloat("_CorePow", corePow);
            m.renderQueue = 3000 + (additive > 0.5f ? 10 : 0);
            return m;
        }

        internal static readonly List<ParticleSystemVertexStream> streams = new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV,
            ParticleSystemVertexStream.UV2, ParticleSystemVertexStream.AnimBlend, ParticleSystemVertexStream.AgePercent,
            ParticleSystemVertexStream.StableRandomX, ParticleSystemVertexStream.Custom1X,
        };

        ParticleSystem System(string name, Material m, int max, ParticleSystemRenderMode mode, Action<ParticleSystem> setup)
        {
            var go = new GameObject("Fx" + name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.startSpeed = 0f;
            main.startLifetime = 1f;
            main.startSize = 1f;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var em = ps.emission; em.enabled = true; em.rateOverTime = 0f;
            var sh = ps.shape; sh.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = m;
            r.renderMode = mode;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            r.sortMode = ParticleSystemSortMode.None;
            r.minParticleSize = 0f;
            r.maxParticleSize = 2f;
            r.SetActiveVertexStreams(streams);
            setup?.Invoke(ps);
            ps.Play();
            return ps;
        }

        /// <summary>Alpha over life: up by fadeIn, held, down to 0 from fadeOut.</summary>
        static void Fade(ParticleSystem ps, float fadeIn, float fadeOut)
        {
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            var alphas = fadeIn > 0f
                ? new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeIn), new GradientAlphaKey(1f, fadeOut), new GradientAlphaKey(0f, 1f) }
                : new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, fadeOut), new GradientAlphaKey(0f, 1f) };
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, alphas);
            col.color = g;
        }

        static void FadeFlicker(ParticleSystem ps)
        {
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.4f, 0.2f), new GradientAlphaKey(1f, 0.35f), new GradientAlphaKey(0.5f, 0.6f), new GradientAlphaKey(0.8f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
        }

        // ---- Emitting (no allocations: EmitParams is a struct) ----

        public static void Emit(ParticleSystem ps, Vector3 pos, Vector3 vel, float size, float life, Color32 col, float rotation = 0f)
        {
            if (ps == null) return;
            var e = new ParticleSystem.EmitParams
            {
                position = pos,
                velocity = vel,
                startSize = size,
                startLifetime = life,
                startColor = col,
                rotation = rotation,
                applyShapeToPosition = false,
            };
            ps.Emit(e, 1);
        }

        public int LiveParticles()
        {
            int n = 0;
            foreach (ParticleSystem ps in All)
                if (ps != null) n += ps.particleCount;
            return n;
        }

        public int LiveLights()
        {
            int n = 0;
            for (int i = 0; i < LightCount; i++) if (lights[i].enabled) n++;
            return n;
        }

        public FxBolt Bolt()
        {
            foreach (FxBolt b in bolts) if (!b.Busy) { b.Busy = true; return b; }
            return null;   // all in use: skip this one rather than grow mid-fight
        }

        /// <summary>A short point-light pulse: up at once, falling off by the square. follow keeps it on a moving
        /// thing (offset is local to it). Lights never live past half a second.</summary>
        public int Pulse(Vector3 at, Color c, float peak, float range, float life, Transform follow = null)
        {
            life = Mathf.Min(life, 0.48f);
            int best = -1;
            float oldest = float.MaxValue;
            for (int i = 0; i < LightCount; i++)
            {
                if (!lights[i].enabled) { best = i; break; }
                if (lightBorn[i] < oldest) { oldest = lightBorn[i]; best = i; }
            }
            Light l = lights[best];
            l.transform.position = at;
            l.color = c;
            l.range = range;
            l.intensity = peak;
            l.enabled = true;
            lightBorn[best] = clock;
            lightLife[best] = life;
            lightPeak[best] = peak;
            lightFollow[best] = follow;
            lightOffset[best] = follow != null ? follow.InverseTransformPoint(at) : Vector3.zero;
            return best;
        }

        void TickLights()
        {
            for (int i = 0; i < LightCount; i++)
            {
                Light l = lights[i];
                if (!l.enabled) continue;
                float t = (clock - lightBorn[i]) / Mathf.Max(lightLife[i], 1e-3f);
                if (t >= 1f) { l.enabled = false; lightFollow[i] = null; continue; }
                float k = (1f - t);
                l.intensity = lightPeak[i] * k * k * (0.85f + 0.15f * Mathf.PerlinNoise(clock * 40f, i));
                if (lightFollow[i] != null) l.transform.position = lightFollow[i].TransformPoint(lightOffset[i]);
            }
        }

        // ---- Helpers for effects ----

        static readonly List<Renderer> rbuf = new List<Renderer>(32);

        /// <summary>Where a body is: the union of its visible meshes' bounds (fallback: a 1.8 m person at the transform).</summary>
        public static Bounds BodyBounds(Transform t)
        {
            if (t == null) return new Bounds(Vector3.zero, Vector3.one);
            rbuf.Clear();
            t.GetComponentsInChildren(false, rbuf);
            bool any = false;
            Bounds b = default;
            for (int i = 0; i < rbuf.Count; i++)
            {
                Renderer r = rbuf[i];
                if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer || !r.enabled) continue;
                if (r.bounds.size.sqrMagnitude < 1e-4f || r.bounds.size.y > 12f) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (!any) b = new Bounds(t.position + Vector3.up * 0.9f, new Vector3(0.6f, 1.8f, 0.6f));
            return b;
        }

        static readonly RaycastHit[] hits = new RaycastHit[8];

        /// <summary>The ground (or floor) under a point, ignoring bodies' own colliders where it can.</summary>
        public static Vector3 GroundBelow(Vector3 p, out Vector3 normal, Transform skip = null)
        {
            normal = Vector3.up;
            int n = Physics.RaycastNonAlloc(p + Vector3.up * 0.5f, Vector3.down, hits, 8f, ~(1 << 5), QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vector3 at = new Vector3(p.x, p.y - 1f, p.z);
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                if (hits[i].collider is CharacterController || hits[i].rigidbody != null) continue;
                if (skip != null && hits[i].collider.transform.IsChildOf(skip)) continue;
                if (hits[i].distance < best) { best = hits[i].distance; at = hits[i].point; normal = hits[i].normal; found = true; }
            }
            if (!found && Terrain.activeTerrain != null)
            {
                at.y = Terrain.activeTerrain.SampleHeight(p) + Terrain.activeTerrain.transform.position.y;
            }
            return at;
        }

        /// <summary>Where a player's casting hand is (the right hand of their body), else in front of the chest.</summary>
        public static Vector3 HandOf(Transform caster)
        {
            if (caster == null) return Vector3.zero;
            PlayerCharacter pc = caster.GetComponent<PlayerCharacter>();
            Transform hand = pc != null && pc.Person != null ? pc.Person.Hand(true) : null;
            Vector3 fwd = caster.forward; fwd.y = 0f; if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward; fwd.Normalize();
            if (hand != null) return hand.position + fwd * 0.12f;
            return caster.position + Vector3.up * 1.25f + fwd * 0.45f + caster.right * 0.2f;
        }

        /// <summary>Dev: the most live particles and lights over a few seconds, logged and noted.</summary>
        public IEnumerator Stats(float seconds)
        {
            float end = Time.unscaledTime + seconds;
            int most = 0, lightsMost = 0;
            while (Time.unscaledTime < end)
            {
                most = Mathf.Max(most, LiveParticles());
                lightsMost = Mathf.Max(lightsMost, LiveLights());
                yield return null;
            }
            string line = $"fx stats: at most {most} live particles, {lightsMost} lights over {seconds:0.#} s ({QualityNames[Quality]}); {Received} phases from the server so far";
            Debug.Log("[WaterRoad] " + line);
            Hud.Note(line);
        }

        // ---- FX Lab (dev): cast an effect here, no server ----

        Transform labDummy;

        /// <summary>Plays an ability's whole cast from the local player at their target, or at a spot ahead.
        /// times: how many casts, gap seconds apart.</summary>
        public static void Lab(string id, int times = 1, float gap = 1.8f)
        {
            if (Instance == null) return;
            Instance.StartCoroutine(Instance.LabRun(id, Mathf.Max(1, times), gap));
        }

        IEnumerator LabRun(string id, int times, float gap)
        {
            for (int n = 0; n < times; n++)
            {
                PlayerCharacter me = PlayerCharacter.Local;
                if (me == null) yield break;
                Transform target = null;
                var cb = me.GetComponent<Combat.Combatant>();
                if (cb != null && cb.Target.Value != null) target = cb.Target.Value.transform;
                if (target == null)
                {
                    if (labDummy == null) labDummy = new GameObject("FxLabSpot").transform;
                    Vector3 fwd = me.transform.forward; fwd.y = 0f; fwd.Normalize();
                    Vector3 at = me.transform.position + fwd * 10f;
                    at = GroundBelow(at + Vector3.up * 3f, out _);
                    labDummy.position = at;
                    target = labDummy;
                }
                float ready = 1f;
                var def = Data.GameData.Get()?.Ability(id);
                if (def != null && def.readying > 0f) ready = def.readying;
                Debug.Log($"[WaterRoad] fx: lab {id} at {(target == labDummy ? "a spot ahead" : target.name)}");
                Play(id, FxPhase.Begin, me.transform, target, ready);
                float until = clock + ready;
                while (clock < until) yield return null;
                Play(id, FxPhase.Release, me.transform, target, 0f);
                Play(id, FxPhase.Impact, me.transform, target, 0f);
                float next = clock + gap;
                while (clock < next) yield return null;
            }
        }
    }
}
