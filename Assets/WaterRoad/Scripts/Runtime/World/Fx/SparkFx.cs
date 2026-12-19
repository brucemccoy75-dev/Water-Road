using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// Spark (Inventor): a crackling cyan lightning bolt. Bruce 12-19: Inventor shocks carry the Architect's
    /// cyan as a story hint - a blue-white hot core, cyan edges, a few copper sparks. Five beats, fast in and
    /// slow out:
    ///  1. Anticipation (the readying): cyan light gathers at the hand, sparks are pulled into it, tiny arcs
    ///     crackle round it, and a faint light grows in the last half second.
    ///  2. Release: a white flash frame at the hand and a burst of sparks.
    ///  3. Travel: a jagged bolt (re-jagged every 25 ms, forks) races hand to target in ~40 ms and flickers out
    ///     by ~150 ms, shedding sparks that fall.
    ///  4. Impact: flash, a cyan light pulse, a ring racing out over the ground, heat shimmer, copper and white
    ///     sparks that bounce, arcs crawling over the body for 0.4 s.
    ///  5. Linger: ozone smoke eaten away over ~1.5 s, embers drifting off, a faint scorch fading on the ground.
    /// Budget: under 300 live particles for one cast, lights under half a second.
    /// </summary>
    public sealed class SparkFx : ISpellEffect
    {
        const float BoltReach = 0.04f, BoltLife = 0.15f, ArcLife = 0.42f, Rejag = 0.025f;
        const int Slots = 6;

        sealed class Cast
        {
            public Transform caster, target;
            public bool charging;
            public float chargeStart, chargeLen, nextCrackle, nextGather;
            public int chargeLight = -1;
            public FxBolt[] crackle = new FxBolt[3];
            public float[] crackleUntil = new float[3];

            public bool bolting;
            public FxBolt bolt;
            public float boltStart, nextJag;
            public Vector3 from, to;
            public bool impactPending;
            public float impactAt;

            public float arcsUntil, nextArc;
            public FxBolt[] arcs = new FxBolt[3];
            public Bounds body;

            public bool Idle => !charging && !bolting && !impactPending && arcsUntil <= 0f;
        }

        readonly SpellFx fx;
        readonly Cast[] casts = new Cast[Slots];

        static readonly Color32 CyanC = SpellFx.Cyan;
        static readonly Color32 White = new Color32(235, 248, 255, 255);
        static readonly Color32 CopperC = SpellFx.Copper;
        static readonly Color32 Pale = new Color32(170, 235, 255, 255);

        public SparkFx(SpellFx fx)
        {
            this.fx = fx;
            for (int i = 0; i < Slots; i++) casts[i] = new Cast();
        }

        Cast For(Transform caster, bool make)
        {
            foreach (Cast c in casts) if (c.caster == caster && !c.Idle) return c;
            if (!make) return null;
            foreach (Cast c in casts) if (c.Idle) { c.caster = caster; return c; }
            return null;
        }

        public void Play(FxPhase phase, Transform caster, Transform target, float seconds)
        {
            float now = SpellFx.Now;
            switch (phase)
            {
                case FxPhase.Begin:
                {
                    Cast c = For(caster, true);
                    if (c == null) return;
                    EndCharge(c);
                    c.target = target;
                    c.charging = true;
                    c.chargeStart = now;
                    c.chargeLen = Mathf.Max(0.2f, seconds);
                    c.nextCrackle = now;
                    c.nextGather = now;
                    break;
                }
                case FxPhase.Cancel:
                {
                    Cast c = For(caster, false);
                    if (c == null || !c.charging) return;
                    // The gathered charge bleeds off: a soft pop and a few sparks drifting down.
                    Vector3 hand = SpellFx.HandOf(caster);
                    SpellFx.Emit(fx.Glows, hand, Vector3.zero, 0.35f, 0.18f, CyanC);
                    for (int i = 0; i < SpellFx.Count(6); i++)
                        SpellFx.Emit(fx.Sparks, hand, Random.insideUnitSphere * 1.2f, Random.Range(0.02f, 0.035f), Random.Range(0.25f, 0.5f), CyanC);
                    EndCharge(c);
                    break;
                }
                case FxPhase.Release:
                {
                    Cast c = For(caster, true);
                    if (c == null) return;
                    EndCharge(c);
                    if (target != null) c.target = target;
                    Release(c, now);
                    break;
                }
                case FxPhase.Impact:
                {
                    Cast c = For(caster, false);
                    if (c == null) { c = For(caster, true); if (c == null) return; c.target = target; Impact(c, now); return; }
                    if (target != null) c.target = target;
                    if (c.bolting) { c.impactPending = true; c.impactAt = c.boltStart + BoltReach; }
                    else Impact(c, now);
                    break;
                }
            }
        }

        static Vector3 AimPoint(Transform target, out Bounds b)
        {
            b = SpellFx.BodyBounds(target);
            Vector3 p = b.center;
            p.y += b.extents.y * 0.2f;
            return p;
        }

        // ---- 1. Anticipation ----

        void TickCharge(Cast c, float now, float dt)
        {
            if (c.caster == null) { EndCharge(c); return; }
            float k = Mathf.Clamp01((now - c.chargeStart) / c.chargeLen);
            if (now - c.chargeStart > c.chargeLen + 0.8f) { EndCharge(c); return; }   // the release never came
            Vector3 hand = SpellFx.HandOf(c.caster);
            float ease = k * k * (3f - 2f * k);

            // The orb: short-lived glows so it follows the hand and flickers by itself.
            if (Random.value < 0.9f)
                SpellFx.Emit(fx.Glows, hand + Random.insideUnitSphere * 0.02f, Vector3.zero, Mathf.Lerp(0.1f, 0.5f, ease) * Random.Range(0.8f, 1.2f), 0.06f,
                    new Color32(CyanC.r, CyanC.g, CyanC.b, (byte)Mathf.Lerp(90f, 170f, ease)));
            if (Random.value < 0.7f)
                SpellFx.Emit(fx.Glows, hand, Vector3.zero, Mathf.Lerp(0.06f, 0.24f, ease), 0.04f, White);

            // Sparks pulled inward from all round, more as it builds.
            float rate = Mathf.Lerp(18f, 70f, ease) * SpellFx.CountScale;
            while (now >= c.nextGather)
            {
                c.nextGather += 1f / Mathf.Max(rate, 1f);
                Vector3 dir = Random.onUnitSphere;
                float r = Random.Range(0.35f, 0.8f), life = Random.Range(0.14f, 0.24f);
                SpellFx.Emit(fx.Sparks, hand + dir * r, -dir * (r / life) + Vector3.up * (life * 4.9f), Random.Range(0.018f, 0.03f), life, Random.value < 0.8f ? CyanC : White);
            }

            // Tiny arcs crackling round the hand.
            int arcs = SpellFx.Quality == 0 ? 1 : SpellFx.Quality == 1 ? 2 : 3;
            if (now >= c.nextCrackle)
            {
                c.nextCrackle = now + Random.Range(0.025f, 0.06f);
                int i = Random.Range(0, arcs);
                if (c.crackle[i] == null) c.crackle[i] = fx.Bolt();
                FxBolt b = c.crackle[i];
                if (b != null)
                {
                    Vector3 a = hand + Random.insideUnitSphere * 0.06f;
                    Vector3 e = hand + Random.onUnitSphere * Mathf.Lerp(0.2f, 0.45f, ease);
                    b.CoreWidth = 0.035f; b.GlowWidth = 0.2f;
                    b.Shape(a, e, 0.32f, ease > 0.5f ? 1 : 0, 1f, Mathf.Lerp(0.8f, 1f, ease), 1f);
                    c.crackleUntil[i] = now + 0.06f;
                }
            }
            for (int i = 0; i < c.crackle.Length; i++)
                if (c.crackle[i] != null && now > c.crackleUntil[i]) c.crackle[i].Hide();

            // A faint light in the last half second (lights live under 0.5 s).
            if (c.chargeLight < 0 && c.chargeLen - (now - c.chargeStart) <= 0.45f)
                c.chargeLight = fx.Pulse(hand, new Color(0.5f, 0.75f, 1f), 1.1f, 3.5f, 0.45f, c.caster);
        }

        void EndCharge(Cast c)
        {
            c.charging = false;
            c.chargeLight = -1;
            for (int i = 0; i < c.crackle.Length; i++)
                if (c.crackle[i] != null) { c.crackle[i].Release(); c.crackle[i] = null; }
        }

        // ---- 2 and 3. Release and travel ----

        void Release(Cast c, float now)
        {
            Vector3 hand = SpellFx.HandOf(c.caster);
            Vector3 fwd = c.caster.forward;
            Vector3 aim = c.target != null ? AimPoint(c.target, out c.body) : hand + fwd * 12f;
            Vector3 dir = (aim - hand).normalized;

            // The flash frame: a white star and a bloom of light at the hand.
            SpellFx.Emit(fx.Glows, hand, Vector3.zero, 0.9f, 0.09f, White);
            SpellFx.Emit(fx.Glows, hand, Vector3.zero, 1.6f, 0.14f, CyanC);
            SpellFx.Emit(fx.Glows, hand + dir * 0.1f, Vector3.zero, 0.25f, 0.07f, White);
            fx.Pulse(hand, new Color(0.55f, 0.75f, 1f), 3.5f, 6f, 0.22f);
            int n = SpellFx.Count(22);
            for (int i = 0; i < n; i++)
            {
                Vector3 v = (dir + Random.insideUnitSphere * 0.9f).normalized * Random.Range(2.5f, 7f);
                SpellFx.Emit(fx.Sparks, hand, v, Random.Range(0.03f, 0.06f), Random.Range(0.2f, 0.5f), Random.value < 0.75f ? White : CyanC);
            }
            if (PlayerCharacter.Local != null && c.caster == PlayerCharacter.Local.transform) PlayerMotor.Shake(0.12f);

            if (c.bolt != null) c.bolt.Release();   // a new bolt while the last still shows: never orphan one
            if (c.impactPending) { c.impactPending = false; Impact(c, now); }
            c.bolt = fx.Bolt();
            c.bolting = c.bolt != null;
            c.boltStart = now;
            c.nextJag = now;
            c.from = hand;
            c.to = aim;
            if (c.bolt != null) { c.bolt.CoreWidth = 0.09f; c.bolt.GlowWidth = 0.55f; }
        }

        void TickBolt(Cast c, float now)
        {
            float age = now - c.boltStart;
            if (c.target != null) c.to = AimPoint(c.target, out c.body);
            if (c.caster != null) c.from = SpellFx.HandOf(c.caster);
            if (age >= BoltLife || c.bolt == null)
            {
                c.bolt?.Release(); c.bolt = null; c.bolting = false;
                if (c.impactPending) { c.impactPending = false; Impact(c, now); }
                return;
            }
            if (c.impactPending && now >= c.impactAt) { c.impactPending = false; Impact(c, now); }
            if (now < c.nextJag) return;
            c.nextJag = now + Rejag;
            float reach = Mathf.Clamp01(age / BoltReach);
            float fade = age < BoltReach ? 1f : 1f - (age - BoltReach) / (BoltLife - BoltReach);
            float flicker = Random.Range(0.6f, 1f);
            float len = Vector3.Distance(c.from, c.to);
            c.bolt.Shape(c.from, c.to, Mathf.Clamp(0.7f / Mathf.Max(len, 1f), 0.035f, 0.12f), SpellFx.Quality == 0 ? 1 : 3, reach, fade * flicker, Mathf.Lerp(0.7f, 1.1f, fade));

            // Sparks shed from the bolt, falling.
            int n = SpellFx.Count(3);
            for (int i = 0; i < n; i++)
            {
                Vector3 p = c.bolt.PathPoint(Random.Range(1, Mathf.Max(2, Mathf.CeilToInt(reach * (FxBolt.Points - 1)))));
                SpellFx.Emit(fx.Sparks, p, Random.insideUnitSphere * 1.6f + Vector3.down * 0.5f, Random.Range(0.015f, 0.03f), Random.Range(0.25f, 0.55f), Random.value < 0.7f ? CyanC : White);
            }
        }

        // ---- 4 and 5. Impact and linger ----

        void Impact(Cast c, float now)
        {
            Vector3 hit = c.target != null ? AimPoint(c.target, out c.body) : c.to;
            Vector3 back = c.caster != null ? (SpellFx.HandOf(c.caster) - hit).normalized : Vector3.up;

            SpellFx.Emit(fx.Glows, hit, Vector3.zero, 1.6f, 0.11f, White);
            SpellFx.Emit(fx.Glows, hit, Vector3.zero, 3.2f, 0.24f, CyanC);
            SpellFx.Emit(fx.Glows, hit + back * 0.25f, Vector3.zero, 0.5f, 0.06f, White);
            fx.Pulse(hit + back * 0.6f, new Color(0.45f, 0.68f, 1f), 3.2f, 6.5f, 0.4f);   // bluer than the cyan: cyan light on grass reads green

            Vector3 ground = SpellFx.GroundBelow(hit, out Vector3 gn, c.target);
            float drop = hit.y - ground.y;
            if (drop < 4f)
            {
                Vector3 g = ground + gn * 0.06f;
                SpellFx.Emit(fx.Rings, g, Vector3.zero, 3.4f, 0.32f, CyanC);
                SpellFx.Emit(fx.Rings, g, Vector3.zero, 1.6f, 0.2f, White);
                SpellFx.Emit(fx.Scorch, ground + gn * 0.03f, Vector3.zero, Random.Range(1.1f, 1.5f), 4f, new Color32(255, 255, 255, 200), Random.value * 6.28f);
            }
            if (SpellFx.Distortion) SpellFx.Emit(fx.Shimmer, hit, Vector3.zero, 2.6f, 0.35f, new Color32(255, 255, 255, 255));

            // Sparks: copper and white, out and up, bouncing on the ground.
            int n = SpellFx.Count(40);
            for (int i = 0; i < n; i++)
            {
                Vector3 d = (Random.onUnitSphere + back * 0.6f + Vector3.up * 0.7f).normalized;
                bool copper = Random.value < 0.45f;
                SpellFx.Emit(fx.Sparks, hit + d * 0.1f, d * Random.Range(2.5f, 7.5f), Random.Range(0.03f, copper ? 0.07f : 0.055f), Random.Range(0.5f, 1.3f), copper ? CopperC : (Random.value < 0.6f ? White : CyanC));
            }
            // Embers drifting off, the ozone smoke.
            int m = SpellFx.Count(12);
            for (int i = 0; i < m; i++)
                SpellFx.Emit(fx.Motes, hit + Random.insideUnitSphere * 0.3f, Random.insideUnitSphere * 1.2f + Vector3.up * 0.6f, Random.Range(0.03f, 0.06f), Random.Range(0.7f, 1.4f), Random.value < 0.8f ? CyanC : White);
            int sm = SpellFx.Count(6);
            for (int i = 0; i < sm; i++)
                SpellFx.Emit(fx.Smoke, hit + Random.insideUnitSphere * 0.25f, Random.insideUnitSphere * 0.4f + Vector3.up * Random.Range(0.4f, 0.8f), Random.Range(0.6f, 0.95f), Random.Range(1.3f, 1.8f), new Color32(255, 255, 255, 120), Random.value * 6.28f);

            // Arcs crawling over the body.
            c.arcsUntil = now + ArcLife;
            c.nextArc = now;
        }

        void TickArcs(Cast c, float now)
        {
            if (now >= c.arcsUntil)
            {
                for (int i = 0; i < c.arcs.Length; i++) if (c.arcs[i] != null) { c.arcs[i].Release(); c.arcs[i] = null; }
                c.arcsUntil = 0f;
                return;
            }
            if (now < c.nextArc) return;
            c.nextArc = now + 0.045f;
            if (c.target != null) c.body = SpellFx.BodyBounds(c.target);
            Bounds b = c.body;
            float left = (c.arcsUntil - now) / ArcLife;
            int count = SpellFx.Quality == 0 ? 1 : SpellFx.Quality == 1 ? 2 : 3;
            for (int i = 0; i < c.arcs.Length; i++)
            {
                if (i >= count) continue;
                if (c.arcs[i] == null) c.arcs[i] = fx.Bolt();
                FxBolt a = c.arcs[i];
                if (a == null) continue;
                if (Random.value < 0.25f) { a.Hide(); continue; }   // gaps make it crackle
                Vector3 p = OnBody(b), q = OnBody(b);
                a.CoreWidth = 0.04f; a.GlowWidth = 0.28f;
                a.Shape(p, q, 0.2f, Random.value < 0.4f ? 1 : 0, 1f, Mathf.Clamp01(left * 1.5f), 1f);
                if (Random.value < 0.4f) SpellFx.Emit(fx.Sparks, q, Random.insideUnitSphere * 1.5f, 0.02f, 0.3f, CyanC);
            }
        }

        /// <summary>A point on the skin of a body's bounds (an ellipsoid a little inside the box).</summary>
        static Vector3 OnBody(Bounds b)
        {
            Vector3 d = Random.onUnitSphere;
            Vector3 e = b.extents * 1.05f;
            return b.center + new Vector3(d.x * e.x, d.y * e.y, d.z * e.z);
        }

        public void Tick(float dt)
        {
            float now = SpellFx.Now;
            foreach (Cast c in casts)
            {
                if (c.charging) TickCharge(c, now, dt);
                if (c.bolting) TickBolt(c, now);
                else if (c.impactPending) { c.impactPending = false; Impact(c, now); }
                if (c.arcsUntil > 0f) TickArcs(c, now);
            }
        }
    }
}
