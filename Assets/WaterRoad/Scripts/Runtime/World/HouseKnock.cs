using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>The locked closet in the gallery. Stand near it and, sooner or later, something in there knocks: three
    /// times, politely.</summary>
    public sealed class HouseKnock : MonoBehaviour
    {
        AudioSource source;
        AudioClip knock;
        float next = -1f;
        int left;

        private void Start()
        {
            if (NetworkBootstrap.IsHeadless) { enabled = false; return; }
            source = gameObject.AddComponent<AudioSource>();
            source.spatialBlend = 1f; source.dopplerLevel = 0f; source.rolloffMode = AudioRolloffMode.Linear; source.minDistance = 2f; source.maxDistance = 16f;
            const int rate = 22050;
            var d = new float[rate / 4];
            var rng = new System.Random(12);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)rate;
                d[i] = (Mathf.Sin(2f * Mathf.PI * 118f * t) * 0.8f + Mathf.Sin(2f * Mathf.PI * 236f * t) * 0.3f) * Mathf.Exp(-t * 34f) + ((float)rng.NextDouble() - 0.5f) * Mathf.Exp(-t * 160f) * 0.6f;
            }
            knock = AudioClip.Create("house_knock", d.Length, 1, rate, false);
            knock.SetData(d, 0);
        }

        private void Update()
        {
            PlayerCharacter me = PlayerCharacter.Local;
            if (me == null || (me.transform.position - transform.position).sqrMagnitude > 8f * 8f) { next = -1f; left = 0; return; }
            if (next < 0f) { next = Time.time + Random.Range(2.5f, 7f); left = 3; }
            if (Time.time < next) return;
            source.pitch = Random.Range(0.95f, 1.03f);
            source.PlayOneShot(knock, 0.8f);
            next = Time.time + (--left > 0 ? 0.42f : Random.Range(16f, 34f));
            if (left <= 0) left = 3;
        }
    }
}
