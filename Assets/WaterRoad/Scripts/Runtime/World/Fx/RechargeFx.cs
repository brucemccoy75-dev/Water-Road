using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// Recharge (Inventor): the Inventor pays with their own body for Charge. Bruce 12-20: "an old scale changing
    /// the balance in the player". An antique brass balance, drawn in glowing lines, swings into being over the
    /// caster's head and weighs life against current. About 2.7 s, five beats:
    ///  1. The price (0 s): a red flash at the chest, red sparks off the body. The scale draws itself out from
    ///     its pivot (beam, finials, hanging ring, chains, pans) with a faint dial ring behind it.
    ///  2. Weighing (0.05-1.05 s): red wisps of life rise from the chest and pour into the left pan, which fills
    ///     with red flame; the beam tips down on that side (a real spring, so it swings and wobbles).
    ///  3. The swap (1.05 s): the right pan flares with the Architect's cyan, the beam swings over, the red flame
    ///     in the left pan gutters out, and current crackles down from the right pan to the caster.
    ///  4. Paid (1.55 s): cyan wisps pour into the chest, a cyan burst and a ring on the ground. The beam settles
    ///     level: the balance restored.
    ///  5. Dissolve (2.0-2.7 s): the scale fades, shedding golden embers.
    /// Instant cast, so it plays from Release; Begin and Impact mean nothing to it. Under ~250 live particles.
    /// </summary>
    public sealed class RechargeFx : ISpellEffect
    {
        const float Swap = 1.05f, Pour = 1.55f, FadeFrom = 2.0f, Wince = 2.2f, End = 2.7f;
        const float HalfBeam = 0.72f, ChainLen = 0.42f, PanR = 0.18f, Above = 0.42f;   // Bruce 12-20: smaller, close over the head
        const float K = 0.85f;   // the ornaments (pivot, finials, ring, dial) scale with the beam
        const int Slots = 4, RimPts = 20, HaloPts = 40, BeamPts = 9, HangPts = 19;
        const int RedWisps = 9, CyanWisps = 7;
        const float Tick50 = 0.02f;   // trails and glows are laid at 50 Hz, whatever the frame rate

        static readonly Color32 Gold = new Color32(255, 186, 92, 255);
        static readonly Color32 PaleGold = new Color32(255, 228, 170, 255);
        static readonly Color32 Red = new Color32(255, 52, 36, 255);
        static readonly Color32 DeepRed = new Color32(200, 20, 16, 255);
        static readonly Color32 CyanC = SpellFx.Cyan;
        static readonly Color32 White = new Color32(235, 248, 255, 255);

        sealed class Wisp { public float start, life, seed; public Vector3 side; public bool arrived; }

        /// <summary>The scale's lines: a white-hot core and a soft glow, chains with links painted on.</summary>
        sealed class Rig
        {
            public LineRenderer beamCore, beamGlow, finL, finR, pivCore, pivGlow, hangCore, hangGlow, haloCore, haloGlow, postCore, postGlow;
            public LineRenderer[] chains = new LineRenderer[6], rimCore = new LineRenderer[2], rimGlow = new LineRenderer[2], bowl = new LineRenderer[2];
            public LineRenderer[] All;
        }

        sealed class Cast
        {
            public Transform caster;
            public bool active;
            public float born, height, angle, angVel, nextTick;
            public bool swapped, poured, winced;
            public int arrived;
            public readonly Wisp[] red = new Wisp[RedWisps], cyan = new Wisp[CyanWisps];
            public readonly FxBolt[] bolts = new FxBolt[2];
            public float nextJag;
            public Rig rig;
            public readonly FxOutline outline = new FxOutline();
            public Vector3 pivot, endL, endR, panL, panR, chest;
        }

        readonly SpellFx fx;
        readonly Cast[] casts = new Cast[Slots];
        readonly Material core, glow, chain;
        readonly AnimationCurve beamTaper = new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0.55f));
        readonly Vector3[] buf = new Vector3[HaloPts];

        public RechargeFx(SpellFx fx)
        {
            this.fx = fx;
            // Antique brass, glowing: warm gold, a touch of white at the core. Line renderers set _Line.
            core = SpellFx.Mat("ScaleCore", FxTextures.Line, new Color(4.2f, 2.8f, 1.2f, 1f), 1f, core: 0.9f, corePow: 3f);
            glow = SpellFx.Mat("ScaleGlow", FxTextures.Line, new Color(1f, 0.58f, 0.18f) * 2.4f, 1f, core: 0f);
            chain = SpellFx.Mat("ScaleChain", FxTextures.Chain, new Color(3.4f, 2.3f, 1.0f, 1f), 1f, core: 0.5f, corePow: 3f);
            core.SetFloat("_Line", 1f); glow.SetFloat("_Line", 1f); chain.SetFloat("_Line", 1f);
            glow.SetFloat("_Distort", 0.03f);
            glow.SetVector("_NoiseST", new Vector4(2f, 0.5f, -0.6f, 0f));
            chain.SetTextureScale("_MainTex", new Vector2(1f / 0.09f, 1f));   // one pair of links every 9 cm (Tile mode: u is metres)
            for (int i = 0; i < Slots; i++)
            {
                casts[i] = new Cast();
                for (int k = 0; k < RedWisps; k++) casts[i].red[k] = new Wisp();
                for (int k = 0; k < CyanWisps; k++) casts[i].cyan[k] = new Wisp();
            }
        }

        // ---- Building the rig (once per slot, on first use) ----

        LineRenderer Line(string name, Material m, int n, bool loop, float width, LineTextureMode mode = LineTextureMode.Stretch)
        {
            var go = new GameObject("Scale" + name);
            go.transform.SetParent(fx.transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = m;
            lr.useWorldSpace = true;
            lr.positionCount = n;
            lr.loop = loop;
            lr.numCapVertices = 0;
            lr.numCornerVertices = 1;
            lr.textureMode = mode;
            lr.alignment = LineAlignment.View;
            lr.widthMultiplier = width;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            lr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            lr.allowOcclusionWhenDynamic = false;
            lr.enabled = false;
            return lr;
        }

        Rig Build()
        {
            var r = new Rig();
            r.beamCore = Line("Beam", core, BeamPts, false, 0.045f); r.beamCore.widthCurve = beamTaper;
            r.beamGlow = Line("BeamGlow", glow, BeamPts, false, 0.24f); r.beamGlow.widthCurve = beamTaper;
            r.finL = Line("FinialL", core, 4, true, 0.026f);
            r.finR = Line("FinialR", core, 4, true, 0.026f);
            r.pivCore = Line("Pivot", core, 4, true, 0.034f);
            r.pivGlow = Line("PivotGlow", glow, 4, true, 0.17f);
            r.hangCore = Line("Hanger", core, HangPts, false, 0.026f);
            r.hangGlow = Line("HangerGlow", glow, HangPts, false, 0.12f);
            r.haloCore = Line("Dial", core, HaloPts, true, 0.012f);
            r.haloGlow = Line("DialGlow", glow, HaloPts, true, 0.07f);
            for (int i = 0; i < 6; i++) r.chains[i] = Line("Chain", chain, 2, false, 0.036f, LineTextureMode.Tile);
            for (int i = 0; i < 2; i++)
            {
                r.rimCore[i] = Line("Rim", core, RimPts, true, 0.032f);
                r.rimGlow[i] = Line("RimGlow", glow, RimPts, true, 0.17f);
                r.bowl[i] = Line("Bowl", core, RimPts, true, 0.024f);
            }
            r.postCore = Line("Post", core, 2, false, 0.022f);
            r.postGlow = Line("PostGlow", glow, 2, false, 0.12f);
            r.All = new[] { r.beamCore, r.beamGlow, r.finL, r.finR, r.pivCore, r.pivGlow, r.hangCore, r.hangGlow, r.haloCore, r.haloGlow, r.postCore, r.postGlow,
                r.chains[0], r.chains[1], r.chains[2], r.chains[3], r.chains[4], r.chains[5],
                r.rimCore[0], r.rimCore[1], r.rimGlow[0], r.rimGlow[1], r.bowl[0], r.bowl[1] };
            return r;
        }

        // ---- Phases from the server ----

        Cast For(Transform caster)
        {
            foreach (Cast c in casts) if (c.active && c.caster == caster) return c;   // cast again: start over
            foreach (Cast c in casts) if (!c.active) return c;
            Cast oldest = casts[0];
            foreach (Cast c in casts) if (c.born < oldest.born) oldest = c;
            return oldest;
        }

        public void Play(FxPhase phase, Transform caster, Transform target, float seconds)
        {
            if (phase != FxPhase.Release || caster == null) return;   // instant: it all happens from the release
            Cast c = For(caster);
            if (c.rig == null) c.rig = Build();
            Stop(c);
            float now = SpellFx.Now;
            Bounds body = SpellFx.BodyBounds(caster);
            c.caster = caster;
            c.active = true;
            c.born = now;
            c.nextTick = now;
            c.nextJag = now;
            c.height = Mathf.Clamp(body.max.y - caster.position.y, 1.2f, 2.6f);
            // The crown of the head, not the renderers' bounds (skinned bounds and gear stand well above it).
            PlayerCharacter who = caster.GetComponent<PlayerCharacter>();
            Transform head = who != null && who.Person != null ? who.Person.Head : null;
            if (head != null && head != who.Person.transform) c.height = Mathf.Clamp(head.position.y - caster.position.y + 0.2f, 1.0f, 2.6f);
            c.angle = 0f; c.angVel = 0f;
            c.swapped = c.poured = c.winced = false;
            c.arrived = 0;
            for (int k = 0; k < RedWisps; k++)
            {
                Wisp w = c.red[k];
                w.start = 0.06f + k * 0.055f + Random.Range(0f, 0.03f); w.life = Random.Range(0.45f, 0.58f); w.seed = Random.value * 10f;
                w.side = Random.onUnitSphere * 0.28f; w.side.y = Mathf.Abs(w.side.y) * 0.3f; w.arrived = false;
            }
            for (int k = 0; k < CyanWisps; k++)
            {
                Wisp w = c.cyan[k];
                w.start = Swap + 0.08f + k * 0.045f + Random.Range(0f, 0.02f); w.life = Random.Range(0.36f, 0.44f); w.seed = Random.value * 10f;
                w.side = Random.onUnitSphere * 0.25f; w.side.y = Mathf.Abs(w.side.y) * 0.25f; w.arrived = false;
            }
            if (SpellFx.Quality > 0) c.outline.Begin(caster);
            Place(c, 0f, 0f);
            Price(c);
        }

        void Stop(Cast c)
        {
            c.active = false;
            c.outline.End();
            if (c.rig != null) foreach (LineRenderer lr in c.rig.All) lr.enabled = false;
            for (int i = 0; i < c.bolts.Length; i++) if (c.bolts[i] != null) { c.bolts[i].Release(); c.bolts[i] = null; }
        }

        // ---- Per frame ----

        public void Tick(float dt)
        {
            float now = SpellFx.Now;
            foreach (Cast c in casts)
            {
                if (!c.active) continue;
                if (c.caster == null) { Stop(c); continue; }
                float t = now - c.born;
                if (t >= End) { Stop(c); continue; }
                Swing(c, t, dt);
                Place(c, t, Master(t));
                if (!c.swapped && t >= Swap) { c.swapped = true; SwapBeat(c); }
                if (!c.poured && t >= Pour) { c.poured = true; Paid(c); }
                if (!c.winced && t >= Wince) { c.winced = true; WinceBeat(c); }
                int guard = 0;
                while (now >= c.nextTick && guard++ < 4) { c.nextTick += Tick50; Emit50(c, c.nextTick - c.born); }
                if (now >= c.nextTick) c.nextTick = now + Tick50;   // a long hitch: skip ahead, don't burst
                Crackle(c, t, now);
                Outline(c, t);
            }
        }

        static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        /// <summary>The whole scale's opacity: in fast, out slow.</summary>
        static float Master(float t) => Smooth(t / 0.22f) * (1f - Smooth((t - FadeFrom) / (End - FadeFrom)));

        float Fill(Cast c, float t)
        {
            int launched = 0;
            foreach (Wisp w in c.red) if (t >= w.start) launched++;
            return (launched * 0.35f + c.arrived * 0.65f) / RedWisps;
        }

        /// <summary>The beam is a damped spring chasing where the weight says it should lie (positive: the left,
        /// red side down), so it overshoots, swings back and wobbles like old brass on a knife edge.</summary>
        void Swing(Cast c, float t, float dt)
        {
            float target = t < 0.15f ? 0f : t < Swap ? 26f * Fill(c, t) : t < Pour ? -21f : 0f;
            const float w = 9f, z = 0.45f;
            float left = Mathf.Min(dt, 0.1f);
            while (left > 0f)
            {
                float h = Mathf.Min(left, 1f / 120f);
                left -= h;
                c.angVel += (w * w * (target - c.angle) - 2f * z * w * c.angVel) * h;
                c.angle += c.angVel * h;
            }
        }

        void Place(Cast c, float t, float alpha)
        {
            Rig r = c.rig;
            Vector3 basePos = c.caster.position;
            float sink = Smooth((t - FadeFrom) / (End - FadeFrom));   // it settles down onto the head as it fades
            c.pivot = basePos + Vector3.up * (c.height + Above - 0.3f * sink);
            c.chest = basePos + Vector3.up * (c.height * 0.64f);

            // Face whoever is watching: the beam runs across their screen so the tipping reads.
            Camera cam = Camera.main;
            Vector3 right = cam != null ? cam.transform.right : c.caster.right;
            right.y = 0f;
            if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
            right.Normalize();
            Vector3 fwd = Vector3.Cross(right, Vector3.up);
            float a = c.angle * Mathf.Deg2Rad;
            Vector3 along = right * Mathf.Cos(a) - Vector3.up * Mathf.Sin(a);   // toward the right end; +angle drops the left
            Vector3 beamUp = right * Mathf.Sin(a) + Vector3.up * Mathf.Cos(a);

            float grow = Smooth(t / 0.3f);
            float drop = Smooth((t - 0.1f) / 0.3f);
            float L = HalfBeam * grow;
            c.endL = c.pivot - along * L;
            c.endR = c.pivot + along * L;
            c.panL = c.endL - Vector3.up * (ChainLen * drop);
            c.panR = c.endR - Vector3.up * (ChainLen * drop);
            if (alpha <= 0.002f) { foreach (LineRenderer lr in r.All) lr.enabled = false; return; }

            float flicker = 0.88f + 0.12f * Mathf.PerlinNoise(SpellFx.Now * 9f, c.born);
            float A = alpha * flicker;

            for (int i = 0; i < BeamPts; i++) buf[i] = Vector3.Lerp(c.endL, c.endR, i / (float)(BeamPts - 1));
            Set(r.beamCore, BeamPts, A, Color.white);
            Set(r.beamGlow, BeamPts, A * 0.8f, Color.white);

            float fin = A * Smooth((t - 0.2f) / 0.15f);
            Diamond(r.finL, c.endL, -along, beamUp, 0.13f * K, 0.045f * K, fin);
            Diamond(r.finR, c.endR, along, beamUp, 0.13f * K, 0.045f * K, fin);

            // The pivot: an upright diamond, a short hanger and a ring to hang the whole thing from.
            buf[0] = c.pivot + Vector3.up * (0.13f * K); buf[1] = c.pivot + right * (0.075f * K);
            buf[2] = c.pivot - Vector3.up * (0.11f * K); buf[3] = c.pivot - right * (0.075f * K);
            Set(r.pivCore, 4, A, Color.white);
            Set(r.pivGlow, 4, A * 0.9f, Color.white);
            float hang = Smooth((t - 0.05f) / 0.25f);
            Vector3 top = c.pivot + Vector3.up * ((0.13f + 0.2f * hang) * K);
            buf[0] = c.pivot + Vector3.up * (0.13f * K); buf[1] = top;
            float ringR = 0.065f * K;
            Vector3 ringC = top + Vector3.up * ringR;
            for (int i = 0; i < HangPts - 2; i++)
            {
                float th = -Mathf.PI * 0.5f + i / (float)(HangPts - 3) * Mathf.PI * 2f;
                buf[2 + i] = ringC + (right * Mathf.Cos(th) + Vector3.up * Mathf.Sin(th)) * ringR;
            }
            Set(r.hangCore, HangPts, A * hang, Color.white);
            Set(r.hangGlow, HangPts, A * hang * 0.8f, Color.white);

            // The post: the scale stands on the caster. A thread of gold rises from the crown of the head to the pivot.
            float rise = Smooth(t / 0.2f);
            Vector3 crown = c.caster.position + Vector3.up * (c.height + 0.04f);
            Vector3 foot = c.pivot - Vector3.up * (0.11f * K);
            buf[0] = crown; buf[1] = Vector3.Lerp(crown, foot, rise);
            Set(r.postCore, 2, A * 0.9f, Color.white);
            Set(r.postGlow, 2, A * 0.6f, Color.white);

            // The dial ring behind the pivot, square to the camera.
            Vector3 cr = cam != null ? cam.transform.right : right, cu = cam != null ? cam.transform.up : Vector3.up;
            float haloR = 0.5f * K * Smooth((t - 0.05f) / 0.4f);
            for (int i = 0; i < HaloPts; i++)
            {
                float th = i / (float)HaloPts * Mathf.PI * 2f;
                buf[i] = c.pivot + (cr * Mathf.Cos(th) + cu * Mathf.Sin(th)) * haloR;
            }
            Set(r.haloCore, HaloPts, A * 0.45f, Color.white);
            Set(r.haloGlow, HaloPts, A * 0.25f, Color.white);

            // Pans and chains. The left pan warms red as life fills it; the right goes pale and hot at the swap.
            float redHeat = RedHeat(c, t), cyanHeat = CyanHeat(t);
            Color tintL = Color.Lerp(Color.white, new Color(1f, 0.42f, 0.34f), redHeat);
            Color tintR = Color.Lerp(Color.white, new Color(0.6f, 0.92f, 1f), cyanHeat);
            float panA = A * drop;
            Pan(r, 0, c.panL, c.endL, right, fwd, panA, tintL);
            Pan(r, 1, c.panR, c.endR, right, fwd, panA, tintR);
        }

        void Pan(Rig r, int side, Vector3 centre, Vector3 hook, Vector3 right, Vector3 fwd, float a, Color tint)
        {
            for (int i = 0; i < RimPts; i++)
            {
                float th = i / (float)RimPts * Mathf.PI * 2f;
                buf[i] = centre + (right * Mathf.Cos(th) + fwd * Mathf.Sin(th)) * PanR;
            }
            Set(r.rimCore[side], RimPts, a, tint);
            Set(r.rimGlow[side], RimPts, a * 0.75f, tint);
            Vector3 low = centre - Vector3.up * (0.065f * K);
            for (int i = 0; i < RimPts; i++)
            {
                float th = i / (float)RimPts * Mathf.PI * 2f;
                buf[i] = low + (right * Mathf.Cos(th) + fwd * Mathf.Sin(th)) * (PanR * 0.5f);
            }
            Set(r.bowl[side], RimPts, a * 0.8f, tint);
            for (int k = 0; k < 3; k++)
            {
                float th = (90f + 120f * k) * Mathf.Deg2Rad;
                buf[0] = hook;
                buf[1] = centre + (right * Mathf.Cos(th) + fwd * Mathf.Sin(th)) * PanR;
                Set(r.chains[side * 3 + k], 2, a, Color.white);
            }
        }

        void Diamond(LineRenderer lr, Vector3 at, Vector3 dir, Vector3 up, float len, float wide, float a)
        {
            buf[0] = at; buf[1] = at + dir * (len * 0.4f) + up * wide;
            buf[2] = at + dir * len; buf[3] = at + dir * (len * 0.4f) - up * wide;
            Set(lr, 4, a, Color.white);
        }

        void Set(LineRenderer lr, int n, float alpha, Color tint)
        {
            alpha = Mathf.Clamp01(alpha);
            lr.enabled = alpha > 0.002f;
            if (!lr.enabled) return;
            for (int i = 0; i < n; i++) lr.SetPosition(i, buf[i]);
            Color c = new Color(tint.r, tint.g, tint.b, alpha);
            lr.startColor = c;
            lr.endColor = c;
        }

        /// <summary>How much life burns in the left pan: builds as the wisps land, gutters out after the swap.</summary>
        float RedHeat(Cast c, float t) => Mathf.Clamp01(c.arrived / (float)RedWisps * 1.2f) * (1f - Smooth((t - Swap) / 0.55f));
        static float CyanHeat(float t) => t < Swap ? 0f : Mathf.Clamp01(1f - (t - Swap) / 1.1f);

        // ---- The beats ----

        void Price(Cast c)
        {
            // The cost, paid at once: a red flash at the chest, red sparks off the body, a gold light over the head.
            SpellFx.Emit(fx.Glows, c.chest, Vector3.zero, 0.7f, 0.14f, Red);
            SpellFx.Emit(fx.Glows, c.chest, Vector3.zero, 0.35f, 0.08f, PaleGold);
            fx.Pulse(c.chest, new Color(1f, 0.25f, 0.18f), 1.6f, 4f, 0.3f, c.caster);
            fx.Pulse(c.pivot, new Color(1f, 0.72f, 0.38f), 2.2f, 5f, 0.45f, c.caster);
            int n = SpellFx.Count(12);
            for (int i = 0; i < n; i++)
            {
                Vector3 d = (Random.onUnitSphere + Vector3.up * 0.4f).normalized;
                SpellFx.Emit(fx.Sparks, c.chest + d * 0.2f, d * Random.Range(1.2f, 3f), Random.Range(0.02f, 0.04f), Random.Range(0.3f, 0.6f), Random.value < 0.7f ? Red : PaleGold);
            }
        }

        void SwapBeat(Cast c)
        {
            // The balance turns: the right pan flares cyan, the life in the left pan is spent.
            SpellFx.Emit(fx.Glows, c.panR, Vector3.zero, 0.75f, 0.16f, CyanC);
            SpellFx.Emit(fx.Glows, c.panR, Vector3.zero, 0.45f, 0.09f, White);
            fx.Pulse(c.panR, new Color(0.45f, 0.68f, 1f), 2.6f, 5f, 0.4f, c.caster);
            int n = SpellFx.Count(14);
            for (int i = 0; i < n; i++)
            {
                Vector3 d = Random.onUnitSphere;
                SpellFx.Emit(fx.Sparks, c.panR + d * 0.1f, d * Random.Range(1.5f, 3.5f) + Vector3.up, Random.Range(0.02f, 0.035f), Random.Range(0.3f, 0.6f), Random.value < 0.7f ? CyanC : White);
            }
            int m = SpellFx.Count(10);
            for (int i = 0; i < m; i++)
                SpellFx.Emit(fx.Embers, c.panL + Random.insideUnitSphere * 0.12f, Vector3.up * Random.Range(0.5f, 1.1f) + Random.insideUnitSphere * 0.3f, Random.Range(0.04f, 0.07f), Random.Range(0.5f, 0.9f), DeepRed);
        }

        void Paid(Cast c)
        {
            // Charge lands in the body: a cyan burst at the chest, a ring on the ground, embers round the body.
            SpellFx.Emit(fx.Glows, c.chest, Vector3.zero, 1.1f, 0.2f, CyanC);
            SpellFx.Emit(fx.Glows, c.chest, Vector3.zero, 0.6f, 0.1f, White);
            fx.Pulse(c.chest, new Color(0.45f, 0.68f, 1f), 3f, 6f, 0.4f, c.caster);
            Vector3 ground = SpellFx.GroundBelow(c.caster.position + Vector3.up * 0.5f, out Vector3 gn, c.caster);
            if (c.caster.position.y - ground.y < 2f)
            {
                SpellFx.Emit(fx.Rings, ground + gn * 0.06f, Vector3.zero, 1.9f, 0.35f, CyanC);
                SpellFx.Emit(fx.Rings, ground + gn * 0.06f, Vector3.zero, 1.2f, 0.22f, White);
            }
            int n = SpellFx.Count(16);
            for (int i = 0; i < n; i++)
            {
                Vector3 d = (Random.onUnitSphere + Vector3.up * 0.3f).normalized;
                SpellFx.Emit(fx.Sparks, c.chest + d * 0.15f, d * Random.Range(1.5f, 4f), Random.Range(0.02f, 0.04f), Random.Range(0.35f, 0.7f), Random.value < 0.7f ? CyanC : White);
            }
            int m = SpellFx.Count(10);
            for (int i = 0; i < m; i++)
            {
                Vector3 p = c.caster.position + Vector3.up * Random.Range(0.2f, c.height) + Random.insideUnitSphere * 0.35f;
                SpellFx.Emit(fx.Motes, p, Vector3.up * Random.Range(0.3f, 0.8f), Random.Range(0.03f, 0.05f), Random.Range(0.7f, 1.2f), Random.value < 0.8f ? CyanC : White);
            }
            if (PlayerCharacter.Local != null && c.caster == PlayerCharacter.Local.transform) PlayerMotor.Shake(0.07f);
        }

        /// <summary>Bruce 12-20: as the scale settles onto the head, the body winces - the health it cost. Every
        /// client plays it on its own copy of the effect, so everyone sees it.</summary>
        void WinceBeat(Cast c)
        {
            PlayerCharacter pc = c.caster.GetComponent<PlayerCharacter>();
            if (pc != null && pc.Person != null) pc.Person.Act("hit");
            SpellFx.Emit(fx.Glows, c.chest, Vector3.zero, 0.55f, 0.12f, Red);
            int n = SpellFx.Count(8);
            for (int i = 0; i < n; i++)
            {
                Vector3 d = (Random.onUnitSphere + Vector3.up * 0.2f).normalized;
                SpellFx.Emit(fx.Sparks, c.chest + d * 0.15f, d * Random.Range(0.8f, 2f), Random.Range(0.015f, 0.03f), Random.Range(0.25f, 0.45f), Random.value < 0.8f ? Red : DeepRed);
            }
            if (PlayerCharacter.Local != null && c.caster == PlayerCharacter.Local.transform) PlayerMotor.Shake(0.05f);
        }

        /// <summary>The steady stuff, laid 50 times a second: the pivot's glow, wisp trails, pan fire, the dial's
        /// orbiting sparks, and embers shed as the scale dissolves.</summary>
        void Emit50(Cast c, float t)
        {
            float alpha = Master(t);
            if (alpha > 0.01f)
            {
                SpellFx.Emit(fx.Glows, c.pivot, Vector3.zero, 0.38f * alpha, 0.06f, new Color32(Gold.r, Gold.g, Gold.b, (byte)(150 * alpha)));
                SpellFx.Emit(fx.Glows, c.pivot, Vector3.zero, 0.14f * alpha, 0.05f, PaleGold);
            }

            // Two sparks run round the dial.
            if (SpellFx.Quality > 0 && alpha > 0.05f && t > 0.2f)
            {
                Camera cam = Camera.main;
                Vector3 cr = cam != null ? cam.transform.right : Vector3.right, cu = cam != null ? cam.transform.up : Vector3.up;
                for (int k = 0; k < 2; k++)
                {
                    float th = t * 2.4f + k * Mathf.PI;
                    Vector3 p = c.pivot + (cr * Mathf.Cos(th) + cu * Mathf.Sin(th)) * (0.5f * K);
                    SpellFx.Emit(fx.Embers, p, Vector3.zero, 0.05f * alpha, 0.2f, Gold);
                }
            }

            // Wisps of life rising to the left pan.
            foreach (Wisp w in c.red)
            {
                float u = (t - w.start) / w.life;
                if (u < 0f) continue;
                if (u >= 1f)
                {
                    if (!w.arrived)
                    {
                        w.arrived = true; c.arrived++;
                        SpellFx.Emit(fx.Glows, c.panL, Vector3.zero, 0.3f, 0.08f, Red);
                        SpellFx.Emit(fx.Sparks, c.panL, Random.insideUnitSphere * 1.2f + Vector3.up, 0.025f, 0.35f, Red);
                    }
                    continue;
                }
                Vector3 p = Curve(c.chest, c.panL + Vector3.up * 0.04f, w, u, 0.45f);
                SpellFx.Emit(fx.Embers, p, Vector3.zero, Mathf.Lerp(0.055f, 0.035f, u), 0.2f, u < 0.15f ? PaleGold : Red);
            }

            // Charge pouring down from the right pan into the chest.
            foreach (Wisp w in c.cyan)
            {
                float u = (t - w.start) / w.life;
                if (u < 0f || u >= 1f) continue;
                Vector3 p = Curve(c.panR - Vector3.up * 0.03f, c.chest, w, u, -0.1f);
                SpellFx.Emit(fx.Embers, p, Vector3.zero, Mathf.Lerp(0.04f, 0.06f, u), 0.18f, u > 0.85f ? White : CyanC);
            }

            // Red flame in the left pan while life burns there.
            float heat = RedHeat(c, t);
            for (float chance = heat * SpellFx.CountScale * 1.1f; heat > 0.02f && chance > 0f; chance -= 1f)
            {
                if (Random.value >= chance) break;
                Vector2 d = Random.insideUnitCircle * (PanR * 0.65f);
                Vector3 p = c.panL + new Vector3(d.x, 0.03f, d.y);
                SpellFx.Emit(fx.Flames, p, Vector3.up * Random.Range(0.25f, 0.55f), Random.Range(0.14f, 0.24f) * (0.6f + 0.4f * heat), Random.Range(0.35f, 0.5f), Random.value < 0.8f ? new Color32(255, 34, 22, 240) : new Color32(255, 90, 30, 225), Random.value * 6.28f);
            }
            if (heat > 0.02f) SpellFx.Emit(fx.Glows, c.panL + Vector3.up * 0.06f, Vector3.zero, 0.45f * heat, 0.06f, new Color32(Red.r, Red.g, Red.b, (byte)(170 * heat)));

            // The right pan's cyan, fading after the swap.
            float cy = CyanHeat(t);
            if (cy > 0.02f)
            {
                SpellFx.Emit(fx.Glows, c.panR + Vector3.up * 0.04f, Vector3.zero, 0.45f * cy, 0.06f, new Color32(CyanC.r, CyanC.g, CyanC.b, (byte)(170 * cy)));
                if (Random.value < cy * 0.5f * SpellFx.CountScale)
                    SpellFx.Emit(fx.Embers, c.panR + Random.insideUnitSphere * 0.1f, Vector3.up * Random.Range(0.2f, 0.6f), 0.04f, Random.Range(0.3f, 0.5f), CyanC);
            }

            // Dissolving: golden embers drift up off the beam and chains as it fades.
            if (t > FadeFrom && alpha > 0.02f && Random.value < 0.8f * SpellFx.CountScale)
            {
                Vector3 p = Random.value < 0.6f
                    ? Vector3.Lerp(c.endL, c.endR, Random.value)
                    : Vector3.Lerp(Random.value < 0.5f ? c.endL : c.endR, Random.value < 0.5f ? c.panL : c.panR, Random.value);
                SpellFx.Emit(fx.Embers, p, Vector3.up * Random.Range(0.2f, 0.5f) + Random.insideUnitSphere * 0.1f, Random.Range(0.03f, 0.05f), Random.Range(0.5f, 0.9f), Gold);
            }
        }

        static readonly Color OutlineGold = new Color(2.2f, 1.4f, 0.48f), OutlineCyan = new Color(0.55f, 2.0f, 2.5f), OutlineRed = new Color(2.6f, 0.35f, 0.25f);

        /// <summary>The body traced in gold: it runs up from the feet as the scale appears, holds faintly while
        /// life is weighed, then flashes cyan as the Charge pours in and fades with the scale.</summary>
        void Outline(Cast c, float t)
        {
            float feet = c.caster.position.y - 0.05f, top = c.caster.position.y + c.height + 0.1f;
            float sweep = Mathf.Lerp(feet, top, Smooth(t / 0.3f));
            if (t > 0.3f) sweep = top + 10f;
            float strength;
            Color col = OutlineGold;
            if (t < 0.45f) strength = 1f;
            else if (t < Pour) strength = Mathf.Lerp(1f, 0.35f, Smooth((t - 0.45f) / 0.4f));
            else
            {
                float k = (t - Pour) / 0.5f;
                col = Color.Lerp(OutlineCyan, OutlineGold, Smooth(k));
                strength = Mathf.Lerp(1.3f, 0f, Smooth(k));
            }
            // The wince (Bruce 12-20): the body flashes red for a moment as the cost lands.
            float w = (t - Wince) / 0.35f;
            if (w >= 0f && w < 1f) { col = OutlineRed; strength = 1.1f * (1f - w) * (1f - w); }
            c.outline.Draw(col, strength, sweep);
        }

        /// <summary>A wisp's path: a bowed curve from a to b that swings out to its own side and wavers.</summary>
        static Vector3 Curve(Vector3 a, Vector3 b, Wisp w, float u, float lift)
        {
            Vector3 mid = (a + b) * 0.5f + w.side + Vector3.up * lift;
            float e = 1f - (1f - u) * (1f - u);   // fast off the start, easing in
            float v = Mathf.Lerp(u, e, 0.5f);
            Vector3 p = (1f - v) * (1f - v) * a + 2f * (1f - v) * v * mid + v * v * b;
            float wob = Mathf.Sin(v * 9f + w.seed) * 0.05f * Mathf.Sin(v * Mathf.PI);
            return p + new Vector3(wob, 0f, Mathf.Cos(v * 7f + w.seed) * 0.05f * Mathf.Sin(v * Mathf.PI));
        }

        /// <summary>Current crackling down from the right pan to the caster just after the swap.</summary>
        void Crackle(Cast c, float t, float now)
        {
            const float from = Swap + 0.04f, until = Swap + 0.42f;
            bool on = t >= from && t < until;
            if (!on)
            {
                for (int i = 0; i < c.bolts.Length; i++) if (c.bolts[i] != null) { c.bolts[i].Release(); c.bolts[i] = null; }
                return;
            }
            if (now < c.nextJag) return;
            c.nextJag = now + 0.03f;
            int count = SpellFx.Quality == 0 ? 1 : 2;
            float fade = 1f - (t - from) / (until - from);
            for (int i = 0; i < count; i++)
            {
                if (c.bolts[i] == null) c.bolts[i] = fx.Bolt();
                FxBolt b = c.bolts[i];
                if (b == null) continue;
                if (Random.value < 0.2f) { b.Hide(); continue; }
                Vector3 to = c.chest + Random.insideUnitSphere * 0.25f;
                b.CoreWidth = 0.035f; b.GlowWidth = 0.22f;
                b.Shape(c.panR - Vector3.up * 0.06f, to, 0.12f, Random.value < 0.4f ? 1 : 0, 1f, fade * Random.Range(0.6f, 1f), 1f);
            }
        }
    }
}
