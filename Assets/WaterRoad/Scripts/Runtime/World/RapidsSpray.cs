using System.Collections.Generic;
using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// Spray and drifting foam at the boulders of the rapids (12-17): droplets thrown up where the current
    /// hits a rock's upstream face, and a few flat foam blobs riding off behind it. The water shader draws
    /// the white wakes themselves; this only adds what rises off the surface. Client only; built by the
    /// world builder on the "Rapids" object.
    /// </summary>
    public sealed class RapidsSpray : MonoBehaviour
    {
        static readonly Color Foam = new Color32(0xDD, 0xE3, 0xDC, 255);
        readonly List<(ParticleSystem ps, Color c)> made = new List<(ParticleSystem, Color)>();
        float nextTint;

        private void Start()
        {
            if (NetworkBootstrap.IsHeadless) { enabled = false; return; }
            foreach (Vector3 b in Water.Boulders)
            {
                if (b.z < 0.95f) continue;   // the small ones only get the shader's wake
                Vector3 c = Water.BoulderAt(b);
                float r = b.z;
                Vector3 face = c + Vector3.right * (r * 0.9f) + Vector3.up * 0.15f;
                Add(MouthFoam.Make(transform, "Spray", face, new Vector3(0.4f, 0.1f, r * 1.4f), rate: 10f * r,
                    life: (0.5f, 1.1f), size: (0.12f, 0.35f), speed: (1.2f, 2.6f), up: 1.1f, colour: Foam, alpha: 0.8f, gravity: 1f), 0.8f);
                Add(MouthFoam.Make(transform, "Foam", c + Vector3.left * (r * 1.6f) + Vector3.up * 0.04f, new Vector3(r, 0.05f, r * 0.8f), rate: 2.2f * r,
                    life: (2f, 3.5f), size: (0.6f, 1.3f), speed: (1.6f, 2.8f), up: 0f, colour: Foam, alpha: 0.55f, gravity: 0f), 0.55f);
            }
        }

        void Add(ParticleSystem ps, float alpha)
        {
            Color c = Foam; c.a = alpha;
            made.Add((ps, c));
        }

        private void Update()
        {
            if (Time.time < nextTint) return;
            nextTint = Time.time + 0.5f;
            MouthFoam.Tint(made);
        }
    }
}
