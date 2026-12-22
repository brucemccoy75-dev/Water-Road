using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// The river as a compass: a running-water loop, synthesised at start-up, played from the point of
    /// the river nearest the local player. It is loud on the bank and fades out about 150 m into the
    /// woods, so lost under the trees you can still hear which way the water is, and walk toward it.
    /// Client only.
    /// </summary>
    public sealed class RiverSound : MonoBehaviour
    {
        AudioSource source;
        /// <summary>A cutscene turns the river down (1 = as it is).</summary>
        public static float Duck = 1f;

        private void Start()
        {
            if (NetworkBootstrap.IsHeadless) { enabled = false; return; }
            var go = new GameObject("River Sound");
            go.transform.SetParent(transform, false);
            source = go.AddComponent<AudioSource>();
            source.clip = MakeClip();
            source.loop = true;
            source.spatialBlend = 0.75f;           // mostly placed, so you can turn toward it
            source.rolloffMode = AudioRolloffMode.Custom;
            source.SetCustomCurve(AudioSourceCurveType.CustomRolloff,
                new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.12f, 0.75f), new Keyframe(0.45f, 0.22f), new Keyframe(1f, 0f)));
            source.minDistance = 4f;
            source.maxDistance = 160f;
            source.dopplerLevel = 0f;
            source.volume = 0.55f;
            source.Play();
        }

        private void Update()
        {
            Vector3 p = PlayerCharacter.Local != null ? PlayerCharacter.Local.transform.position
                      : Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            Vector3 w = NearestWater(p);
            source.transform.position = w;
            // Rapids roar (12-17): louder and a little lower by the white water.
            float rapid = Water.RapidAt(w.x);
            source.volume = (0.55f + 0.35f * rapid) * Duck;
            source.pitch = 1f - 0.12f * rapid;
        }

        /// <summary>The nearest point of the river's edge (the Sea counts as river).</summary>
        public static Vector3 NearestWater(Vector3 p)
        {
            Vector3 best = p;
            float bestSq = float.MaxValue;
            for (float dx = -90f; dx <= 90f; dx += 10f)
            {
                float x = Mathf.Clamp(p.x + dx, 0f, WorldLayout.SizeX);
                float rz = WorldLayout.RiverZ(x);
                float z = p.z >= rz ? rz + 12f : rz - 12f - WorldLayout.Sea(x) * 420f;
                if ((p.z >= rz && p.z < z) || (p.z < rz && p.z > z)) z = p.z;   // standing in it
                var q = new Vector3(x, WorldLayout.WaterLevel, z);
                float d = (q - p).sqrMagnitude;
                if (d < bestSq) { bestSq = d; best = q; }
            }
            return best;
        }

        /// <summary>Six seconds of running water: a low brown-noise rush, a mid hiss, and bubbling
        /// bursts of resonant noise, faded tail-into-head so it loops without a seam.</summary>
        static AudioClip MakeClip()
        {
            const int rate = 22050;
            const float seconds = 6f, fade = 0.6f;
            int n = (int)(rate * seconds), f = (int)(rate * fade);
            var raw = new float[n + f];
            var rnd = new System.Random(1977);
            float brown = 0f, lp = 0f, bp1 = 0f, bp2 = 0f, burst = 0f, burstTarget = 0f, freq = 900f;
            for (int i = 0; i < raw.Length; i++)
            {
                float w = (float)rnd.NextDouble() * 2f - 1f;
                brown = Mathf.Clamp(brown + w * 0.02f, -1f, 1f) * 0.998f;
                lp += (w - lp) * 0.18f;                                  // the hiss
                // Bubbles: a resonant band whose pitch and loudness wander.
                if (rnd.NextDouble() < 0.0012) { burstTarget = (float)rnd.NextDouble(); freq = 500f + (float)rnd.NextDouble() * 1300f; }
                burst += (burstTarget - burst) * 0.002f;
                float c = 2f * Mathf.Sin(Mathf.PI * freq / rate);
                bp1 += c * (w - bp1 - bp2 * 0.3f);
                bp2 += c * bp1;
                raw[i] = brown * 1.6f + (w - lp) * 0.12f + lp * 0.35f + bp2 * 0.08f * burst;
            }
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = raw[i];
            for (int i = 0; i < f; i++)
            {
                float t = i / (float)f;
                data[i] = raw[n + i] * (1f - t) + raw[i] * t;
            }
            float peak = 0.001f;
            foreach (float v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
            for (int i = 0; i < n; i++) data[i] = data[i] / peak * 0.8f;
            var clip = AudioClip.Create("River", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
