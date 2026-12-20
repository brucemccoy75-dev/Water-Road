using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace WaterRoad
{
    /// <summary>
    /// Records the opening (the terminal, then the arrival flight) for review videos: -introvideo &lt;folder&gt;.
    /// While it runs the game steps at a fixed 30 fps (Time.captureFramerate), every frame is saved as a PNG and
    /// the audio mix is captured with AudioRenderer into audio.wav, so ffmpeg can join them in sync. The
    /// cutscenes read their clock from Seconds while it is Active, so a slow frame never skips a beat.
    /// </summary>
    public sealed class IntroRecorder : MonoBehaviour
    {
        public const int Fps = 30;
        static IntroRecorder instance;
        string dir;
        int frame;
        readonly List<float> audio = new List<float>();

        public static bool Active => instance != null;
        /// <summary>Seconds of recorded time so far (frames / 30).</summary>
        public static float Seconds => instance != null ? instance.frame / (float)Fps : 0f;

        /// <summary>The folder from -introvideo, or null.</summary>
        public static string Requested()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-introvideo");
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        public static void Begin(string folder)
        {
            if (instance != null || string.IsNullOrEmpty(folder)) return;
            Directory.CreateDirectory(folder);
            var go = new GameObject("Intro Recorder");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<IntroRecorder>();
            instance.dir = folder;
            Time.captureFramerate = Fps;
            AudioRenderer.Start();
            Debug.Log("[WaterRoad] intro recording to " + folder);
        }

        private void LateUpdate()
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"f{frame:00000}.png"));
            int n = AudioRenderer.GetSampleCountForCaptureFrame();
            int ch = Channels;
            using (var buf = new Unity.Collections.NativeArray<float>(n * ch, Unity.Collections.Allocator.Temp))
            {
                AudioRenderer.Render(buf);
                for (int i = 0; i < buf.Length; i++) audio.Add(buf[i]);
            }
            frame++;
        }

        static int Channels => AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;

        public static void Stop()
        {
            if (instance == null) return;
            IntroRecorder r = instance;
            instance = null;
            AudioRenderer.Stop();
            Time.captureFramerate = 0;
            int ch = Channels, rate = AudioSettings.outputSampleRate;
            using (var w = new BinaryWriter(File.Create(Path.Combine(r.dir, "audio.wav"))))
            {
                int bytes = r.audio.Count * 2;
                w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16); w.Write((short)1); w.Write((short)ch); w.Write(rate); w.Write(rate * ch * 2); w.Write((short)(ch * 2)); w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data")); w.Write(bytes);
                foreach (float f in r.audio) w.Write((short)Mathf.Clamp(f * 32767f, -32768f, 32767f));
            }
            Debug.Log($"[WaterRoad] intro recorded: {r.frame} frames, {r.audio.Count / ch} samples at {rate} Hz, {ch} ch -> {r.dir}");
            Destroy(r.gameObject);
        }

        private void OnDestroy() { if (instance == this) Stop(); }
    }
}
