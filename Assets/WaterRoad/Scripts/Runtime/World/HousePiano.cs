using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>The piano in the music room. You hear it through the walls, a slow waltz with a note missing, and it stops
    /// the moment you are in the room with it. A while after you have gone it goes on from where it was.</summary>
    public sealed class HousePiano : MonoBehaviour
    {
        const int Rate = 22050;
        const float Beat = 0.62f;
        AudioSource source;
        float quietUntil;

        private void Start()
        {
            if (NetworkBootstrap.IsHeadless) { enabled = false; return; }
            source = gameObject.AddComponent<AudioSource>();
            source.clip = Waltz(); source.loop = true; source.spatialBlend = 1f; source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear; source.minDistance = 6f; source.maxDistance = 46f;
            // Heard through walls: the brightness stays in the room.
            gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 1700f;
            source.volume = 0f;
        }

        private void Update()
        {
            PlayerCharacter me = PlayerCharacter.Local;
            Vector3 p = me != null ? me.transform.position : Vector3.one * 9999f;
            bool near = (p - transform.position).sqrMagnitude < 60f * 60f;
            if (near && DungeonLayout.RoomAt(p)?.id == "music") quietUntil = Time.time + 7f;
            bool play = near && Time.time >= quietUntil;
            if (play && !source.isPlaying) { source.UnPause(); if (!source.isPlaying) source.Play(); }
            // It does not fade when you walk in: it stops.
            if (!play && source.isPlaying) source.Pause();
            source.volume = Mathf.MoveTowards(source.volume, play ? 0.5f : 0f, Time.deltaTime * 0.35f);
        }

        static AudioClip Waltz()
        {
            // Bars of three: the left hand's bass and two chords, and over it a tune that never lands (-1 is a rest).
            int[] bass = { 45, 40, 41, 40, 45, 38, 40, 45 };
            int[][] chord = { new[] { 57, 60, 64 }, new[] { 56, 59, 64 }, new[] { 57, 60, 65 }, new[] { 56, 59, 62 }, new[] { 57, 60, 64 }, new[] { 57, 62, 65 }, new[] { 56, 59, 64 }, new[] { 57, 60, 64 } };
            int[] tune = { 76, -1, 72, 71, 74, -1, 72, -1, 69, 68, -1, 71, 76, 77, 76, 74, -1, 69, 71, -1, 68, -1, -1, -1 };
            var d = new float[(int)(bass.Length * 3 * Beat * Rate)];
            for (int bar = 0; bar < bass.Length; bar++)
            {
                Note(d, bar * 3, bass[bar], 0.30f, 2.6f);
                for (int k = 1; k < 3; k++) foreach (int n in chord[bar]) Note(d, bar * 3 + k, n, 0.09f, 1.1f);
            }
            for (int i = 0; i < tune.Length; i++) if (tune[i] > 0) Note(d, i + (i % 3 == 2 ? 0.06f : 0f), tune[i], 0.26f, 2.2f);
            var c = AudioClip.Create("house_waltz", d.Length, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        /// <summary>A struck string: a few harmonics, each dying faster than the last, a little out of tune.</summary>
        static void Note(float[] d, float beat, int midi, float loud, float ring)
        {
            float hz = 440f * Mathf.Pow(2f, (midi - 69) / 12f) * (midi % 5 == 0 ? 0.9935f : 1.001f);
            int from = (int)(beat * Beat * Rate), n = (int)(ring * 1.6f * Rate);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, v = 0f;
                for (int h = 1; h <= 5; h++) v += Mathf.Sin(2f * Mathf.PI * hz * h * t * (1f + 0.0004f * h * h)) * Mathf.Exp(-t * (1.6f + h * 1.1f) / ring * 1.4f) / (h * h * 0.7f + 0.3f);
                d[(from + i) % d.Length] += v * loud * Mathf.Min(1f, t * 180f) * Mathf.Clamp01((n - i) / 900f);
            }
        }
    }
}
