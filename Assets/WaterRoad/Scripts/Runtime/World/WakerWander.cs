using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// The strangers who woke with you (Bruce 12-20): they don't stand about, they run. Each one dashes
    /// between spots near where they woke, stops a moment to stare round, and is off again. Client only
    /// (the wakers are scenery, not networked, and nobody talks to them), so the body's run animation
    /// comes from the moving transform (PersonBody reads its owner's speed).
    /// </summary>
    public sealed class WakerWander : MonoBehaviour
    {
        /// <summary>How far from where they woke they range, and keep this far from Ruth and her fire.</summary>
        public const float Roam = 9f, ClearOfRuth = 4.5f;

        Vector3 home, target;
        float speed, pauseUntil;
        Transform ruth;
        System.Random rng;

        private void Start()
        {
            home = transform.position;
            target = home;
            rng = new System.Random(unchecked((int)PersonBodyHash(name)));
            Talker r = Talker.Find("greeter_1");
            ruth = r != null ? r.transform : null;
            pauseUntil = Time.time + (float)rng.NextDouble() * 1.5f;
        }

        static uint PersonBodyHash(string s)
        {
            uint h = 2166136261;
            foreach (char c in s) { h ^= c; h *= 16777619; }
            return h;
        }

        float Range(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        /// <summary>A dry spot near home, clear of Ruth; a few tries, else home.</summary>
        Vector3 PickTarget()
        {
            for (int k = 0; k < 8; k++)
            {
                float a = Range(0f, Mathf.PI * 2f), d = Range(2f, Roam);
                Vector3 p = home + new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                float g = Water.GroundY(p);
                if (float.IsNegativeInfinity(g) || Water.Depth(new Vector3(p.x, g, p.z)) > 0.35f) continue;
                if (ruth != null && Flat(p - ruth.position) < ClearOfRuth) continue;
                if (Mathf.Abs(g - home.y) > 2.5f) continue;
                p.y = g;
                return p;
            }
            return home;
        }

        static float Flat(Vector3 d) { d.y = 0; return d.magnitude; }

        private void Update()
        {
            if (Time.time < pauseUntil) return;
            Vector3 to = target - transform.position; to.y = 0;
            if (to.magnitude < 0.3f)
            {
                // Arrived: look about for a breath (sometimes none: a panicked turn and off again).
                pauseUntil = Time.time + (rng.NextDouble() < 0.3 ? Range(0f, 0.4f) : Range(0.8f, 2.6f));
                target = PickTarget();
                speed = rng.NextDouble() < 0.7 ? Range(3.6f, 5.4f) : Range(1.6f, 2.4f);   // mostly running, sometimes a stumbling walk
                return;
            }
            float step = Mathf.Min(speed * Time.deltaTime, to.magnitude);
            Vector3 p = transform.position + to.normalized * step;
            float g = Water.GroundY(p);
            if (!float.IsNegativeInfinity(g)) p.y = g;
            transform.position = p;
            Quaternion face = Quaternion.LookRotation(to.normalized);
            transform.rotation = Quaternion.Slerp(transform.rotation, face, 1f - Mathf.Exp(-Time.deltaTime * 8f));
        }
    }
}
