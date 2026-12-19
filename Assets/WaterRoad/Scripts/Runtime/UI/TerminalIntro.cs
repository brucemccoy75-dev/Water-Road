using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WaterRoad
{
    /// <summary>
    /// The opening (Beat 1, 12-19): an Architect terminal inserts the player as a new subject. About 27 s, client
    /// only, once per character (the server's intro_seen flag; Hud.IntroUpdate starts it).
    ///
    /// The terminal types its prompts and answers itself: name, a subject code (a GUID made from the character's
    /// name, so it is always the same and can turn up later), the cause of death by era, COMMIT. A security feed
    /// on the right shows the subject being built on a dark stage, cyan lattice from the feet up, then skin; a
    /// flicker rolls it back to the age-25 baseline. Lights slam on for the test pass and the subject wakes up:
    /// the feed fills the screen and it panics for six seconds (whip turns, flinches, hard cuts between three
    /// cameras, a rising heartbeat and alarm, BPM climbing in red) until it turns and stares into the lens and
    /// the picture freezes on its eyes. ANOMALY COUNT ticks to 1,204,887. SCRUB MEMORY? hangs, and an N types
    /// itself with no key sound (INPUT SOURCE: NONE). INSERT SUBJECT? Y, a hard cut to white and the river's
    /// roar, and the game fades in at the Waking Stone.
    ///
    /// Built from code like the rest of the client: the body is HumanBodies.Create with the player's own look,
    /// on layer 31 at y 4000 with its own camera rendering to a texture, wearing IntroSubject.shader (no scene
    /// lights or fog); the feed is drawn through IntroFeed.shader; every sound is synthesised here. The schedule
    /// is the table in Build() plus the timed blocks in Update/DrawFeed. Esc or Space aborts the insertion.
    /// Bot clients (-script) skip it after a second unless -introshots &lt;folder&gt; asks for screenshots.
    /// </summary>
    public sealed class TerminalIntro : MonoBehaviour
    {
        // ---- the schedule (seconds) ----
        const float FeedOn = 6.0f, HoloFrom = 6.4f, HoloTo = 8.6f, SolidFrom = 8.0f, SolidTo = 10.8f;
        const float Revert = 8.9f, Finished = 11.0f, Wake = 12.0f, Panic = 12.4f, Stare = 16.4f, Freeze = 18.0f;
        const float CutWhite = 25.0f, End = 27.0f;
        public const float Length = End;

        public static bool Playing => current != null && !current.handedOver;

        static TerminalIntro current;
        Action<bool> onDone;
        bool handedOver, skipped;
        float start, white;
        string name_, code, cause;

        // ---- terminal lines ----
        sealed class Line
        {
            public float t, cps;             // start, characters per second (0 = all at once)
            public string text;
            public Func<float, string> live; // text that changes with time (the progress bar, the count)
            public Color color;
            public bool append, keys, silent;// on the previous row; key clicks; no click at all (the N)
            public int shownLast;
        }
        readonly List<Line> lines = new List<Line>();

        // ---- stage ----
        const int Layer = 31;
        static readonly Vector3 StagePos = new Vector3(0f, 4000f, 0f);
        GameObject stage;
        Camera cam;
        RenderTexture rt;
        Transform body, head, chest;
        Animator anim;
        readonly List<Material> mats = new List<Material>();
        Material shadowMat, feedMat;
        float headY = 1.62f;
        bool frozen, woke, flinch1, flinch2;
        float yaw, yawVel;

        // ---- look ----
        Font font;
        Texture2D whiteTex, scanTex, vignetteTex;
        static readonly Color Cyan = new Color(0.37f, 0.95f, 1f);
        static readonly Color Dim = new Color(0.25f, 0.55f, 0.6f);
        static readonly Color Amber = new Color(1f, 0.72f, 0.25f);
        static readonly Color Red = new Color(1f, 0.22f, 0.2f);
        static readonly Color Screen0 = new Color(0.02f, 0.035f, 0.045f);

        // ---- sound ----
        AudioSource hum, drone, alarm, roar;
        readonly List<AudioSource> pool = new List<AudioSource>();
        AudioClip cKey, cBeep, cRelay, cClunk, cGlitch, cBeat, cGasp, cSub, cCrash, cStatic;
        float nextBeat;

        // ---- screenshots for the test (-introshots folder) ----
        string shotDir;
        int shotIndex;
        static readonly float[] ShotTimes = { 4.2f, 7.4f, 9.0f, 10.4f, 11.6f, 13.2f, 14.4f, 15.6f, 17.4f, 18.8f, 21.0f, 23.2f, 25.2f, 26.3f };
        bool bot;

        // ---- recording (-introvideo folder): a fixed 30 fps clock, a PNG per frame and the mix as a WAV ----
        string recDir;
        int recFrame;
        readonly List<float> recAudio = new List<float>();
        float Dt => recDir != null ? 1f / 30f : Time.unscaledDeltaTime;

        /// <summary>Start the opening for this character. `done(skipped)` is called when the player gets control
        /// (at the cut to white; the white then fades by itself).</summary>
        public static void Play(PlayerCharacter me, Action<bool> done)
        {
            if (current != null) Destroy(current.gameObject);
            var go = new GameObject("Terminal Intro");
            DontDestroyOnLoad(go);
            current = go.AddComponent<TerminalIntro>();
            current.onDone = done;
            current.Begin(me);
        }

        public static string SubjectCode(string name)
        {
            uint h = PersonBody.Hash("subject:" + (name ?? "").ToLowerInvariant());
            var r = new System.Random((int)h);
            var b = new byte[16];
            r.NextBytes(b);
            b[7] = (byte)((b[7] & 0x0F) | 0x40);   // looks like a v4 GUID
            return new Guid(b).ToString();
        }

        void Begin(PlayerCharacter me)
        {
            name_ = me != null && !string.IsNullOrEmpty(me.CharacterName.Value) ? me.CharacterName.Value.ToUpperInvariant() : "UNNAMED";
            code = SubjectCode(name_);
            bool stone = me != null && me.Era.Value == "stone_age";
            cause = stone ? "THROUGH THE ICE, BIG RIVER" : "HIGHWAY, EYES ON PHONE 1.0 S";
            string[] args = Environment.GetCommandLineArgs();
            bot = Array.IndexOf(args, "-script") >= 0;
            int si = Array.IndexOf(args, "-introshots");
            if (si >= 0 && si + 1 < args.Length) { shotDir = args[si + 1]; System.IO.Directory.CreateDirectory(shotDir); }
            int vi = Array.IndexOf(args, "-introvideo");
            if (vi >= 0 && vi + 1 < args.Length)
            {
                recDir = args[vi + 1];
                System.IO.Directory.CreateDirectory(recDir);
                Time.captureFramerate = 30;
                AudioRenderer.Start();
            }

            font = Resources.Load<Font>("Fonts/ChakraPetch-Medium");
            whiteTex = Texture2D.whiteTexture;
            MakeTextures();
            MakeSounds();
            Build();
            BuildStage(me);
            start = Time.unscaledTime;
            Debug.Log($"[WaterRoad] terminal intro starts ({name_} {code})");
        }

        float T => recDir != null ? recFrame / 30f : Time.unscaledTime - start;

        // ------------------------------------------------------------------ the script

        void Add(float t, string text, Color c, float cps = 0f, bool append = false, bool keys = false, bool silent = false, Func<float, string> live = null)
            => lines.Add(new Line { t = t, text = text, color = c, cps = cps, append = append, keys = keys, silent = silent, live = live });

        void Build()
        {
            Add(0.5f, "ARCHITECT OS v9.41.7      BATCH 0451 / RIVER SECTOR 3", Dim);
            Add(0.75f, "--------------------------------------------------", Dim);
            Add(1.2f, "> INSERT NEW SUBJECT? Y/N  ", Cyan, 42f);
            Add(2.05f, "Y", Color.white, 0f, append: true, keys: true);
            Add(2.5f, "> SUBJECT NAME: ", Cyan, 70f);
            Add(2.85f, name_, Color.white, 16f, append: true, keys: true);
            Add(3.55f, "> SUBJECT CODE: ", Cyan, 70f);
            Add(3.85f, code, Color.white, 70f, append: true, keys: true);
            Add(4.5f, "> RECORD: DECEASED", Dim, 75f);
            Add(4.9f, "  CAUSE: " + cause, Dim, 75f);
            Add(5.6f, "> COMMIT? Y/N  ", Cyan, 42f);
            Add(6.0f, "Y", Color.white, 0f, append: true, keys: true);
            Add(6.3f, "", Cyan, 0f, live: ProgressText);
            Add(Revert, "! FLAW AT 79 YRS. REVERTING TO AGE 25 BASELINE", Amber, 80f);
            Add(Finished, "FINISHED.", Cyan);
            Add(Finished + 0.4f, "RUNNING TEST PASS...", Cyan, 50f);
            Add(Freeze + 0.6f, "", Red, 0f, live: CountText);
            Add(19.8f, "TEST PASS COMPLETE.", Cyan, 45f);
            Add(20.4f, "> SCRUB MEMORY? Y/N  ", Cyan, 36f);
            Add(22.4f, "N", Color.white, 0f, append: true, silent: true);
            Add(22.9f, "  INPUT SOURCE: [NONE]", new Color(0.75f, 0.3f, 0.3f), 30f);
            Add(23.9f, "> INSERT SUBJECT? Y/N  ", Cyan, 42f);
            Add(24.6f, "Y", Color.white, 0f, append: true, keys: true);
        }

        string ProgressText(float t)
        {
            float p = Mathf.Clamp01((t - 6.3f) / (Finished - 0.1f - 6.3f));
            // The rollback at the flaw: the bar slips back, then catches up.
            if (t > Revert && t < Revert + 0.7f) p -= 0.18f * (1f - (t - Revert) / 0.7f);
            int n = Mathf.RoundToInt(Mathf.Clamp01(p) * 20f);
            return "CREATING SUBJECT... [" + new string('#', n) + new string('-', 20 - n) + "] " + Mathf.RoundToInt(Mathf.Clamp01(p) * 100f) + "%";
        }

        string CountText(float t)
        {
            float u = Mathf.Clamp01((t - (Freeze + 0.9f)) / 0.9f);
            long n = 1204861 + (long)Mathf.Round(26 * u * u * (3f - 2f * u));
            return "LOGGING...  ANOMALY COUNT: " + n.ToString("N0");
        }

        // ------------------------------------------------------------------ frame

        private void Update()
        {
            float t = T;
            Keyboard kb = Keyboard.current;
            if (!handedOver)
            {
                bool skip = kb != null && (kb.escapeKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame);
                if (bot && shotDir == null && recDir == null && t > 1f) skip = true;
                if (recDir != null) skip = false;
                if (skip) { skipped = true; Debug.Log("[WaterRoad] terminal intro skipped at " + t.ToString("0.0") + " s"); start = Time.unscaledTime - CutWhite; t = CutWhite; StopAll(); }
                Sounds(t);
                UpdateStage(t);
                if (t >= CutWhite) HandOver();
            }
            else
            {
                if (roar != null) roar.volume = Mathf.Max(0f, 0.7f * (1f - (t - CutWhite) / 2.4f));
                if (t > End + 0.6f) { StopRecording(); Destroy(gameObject); return; }
            }
            white = t < CutWhite ? 0f : t < CutWhite + 0.6f ? 1f : Mathf.Clamp01(1f - (t - CutWhite - 0.6f) / (End - CutWhite - 0.6f));
            if (shotDir != null && shotIndex < ShotTimes.Length && t >= ShotTimes[shotIndex])
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(shotDir, $"intro-{shotIndex++:00}-{t:00.0}s.png"));
            if (recDir != null)
            {
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(recDir, $"f{recFrame:00000}.png"));
                int n = AudioRenderer.GetSampleCountForCaptureFrame();
                int ch = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
                using (var buf = new Unity.Collections.NativeArray<float>(n * ch, Unity.Collections.Allocator.Temp))
                {
                    AudioRenderer.Render(buf);
                    for (int i = 0; i < buf.Length; i++) recAudio.Add(buf[i]);
                }
                recFrame++;
            }
        }

        void StopRecording()
        {
            if (recDir == null) return;
            AudioRenderer.Stop();
            Time.captureFramerate = 0;
            int ch = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2, rate = AudioSettings.outputSampleRate;
            using (var w = new System.IO.BinaryWriter(System.IO.File.Create(System.IO.Path.Combine(recDir, "audio.wav"))))
            {
                int bytes = recAudio.Count * 2;
                w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16); w.Write((short)1); w.Write((short)ch); w.Write(rate); w.Write(rate * ch * 2); w.Write((short)(ch * 2)); w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data")); w.Write(bytes);
                foreach (float f in recAudio) w.Write((short)Mathf.Clamp(f * 32767f, -32768f, 32767f));
            }
            Debug.Log($"[WaterRoad] terminal intro recorded: {recFrame} frames, {recAudio.Count / ch} samples at {rate} Hz, {ch} ch -> {recDir}");
            recDir = null;
        }

        void HandOver()
        {
            handedOver = true;
            StopAll();
            Play(cCrash, skipped ? 0.5f : 0.9f);
            Play(cGasp, 0.9f, 0.95f);
            if (roar != null) { roar.volume = 0.7f; roar.Play(); }
            if (stage != null) Destroy(stage);
            if (rt != null) { rt.Release(); Destroy(rt); rt = null; }
            Debug.Log("[WaterRoad] terminal intro done" + (skipped ? " (skipped)" : ""));
            onDone?.Invoke(skipped);
        }

        private void OnDestroy()
        {
            if (current == this) current = null;
            StopRecording();
            if (stage != null) Destroy(stage);
            if (rt != null) { rt.Release(); Destroy(rt); }
            foreach (Material m in mats) if (m != null) Destroy(m);
            if (shadowMat != null) Destroy(shadowMat);
            if (feedMat != null) Destroy(feedMat);
        }

        // ------------------------------------------------------------------ the stage

        void BuildStage(PlayerCharacter me)
        {
            stage = new GameObject("Intro Stage");
            stage.transform.position = StagePos;
            DontDestroyOnLoad(stage);

            var camGo = new GameObject("Intro Camera");
            camGo.transform.SetParent(stage.transform, false);
            cam = camGo.AddComponent<Camera>();
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.05f, 0.07f);
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 60f;
            cam.allowHDR = false;
            cam.allowMSAA = true;
            rt = new RenderTexture(1280, 720, 24) { name = "Intro Feed", antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.depth = -50;

            var root = new GameObject("Subject");
            root.transform.SetParent(stage.transform, false);
            body = root.transform;
            string seed = me != null ? me.CharacterName.Value : "subject";
            HumanLook look = HumanLook.From(me != null ? me.Look.Value : null, seed);
            ModularHuman mh = HumanBodies.Available ? HumanBodies.Create(body, look, seed) : null;
            if (mh != null)
            {
                anim = mh.Anim;
                anim.updateMode = recDir != null ? AnimatorUpdateMode.Normal : AnimatorUpdateMode.UnscaledTime;
                anim.SetBool("Grounded", true);
                anim.Update(0.5f);                // settle into the idle pose
                anim.speed = 0f;                  // a mannequin until the test pass
                head = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
                chest = anim.isHuman ? (anim.GetBoneTransform(HumanBodyBones.UpperChest) ?? anim.GetBoneTransform(HumanBodyBones.Chest)) : null;
                if (head != null) headY = head.position.y - StagePos.y;
            }
            else
            {
                // A clone without the paid parts: a plain figure, so the scene still works.
                Prim(PrimitiveType.Capsule, new Vector3(0, 0.9f, 0), new Vector3(0.45f, 0.9f, 0.3f), new Color(0.8f, 0.7f, 0.6f));
                head = Prim(PrimitiveType.Sphere, new Vector3(0, 1.62f, 0), Vector3.one * 0.26f, new Color(0.85f, 0.72f, 0.6f));
            }

            Shader sh = Resources.Load<Shader>("Intro/IntroSubject");
            foreach (Renderer r in body.GetComponentsInChildren<Renderer>(true))
            {
                r.gameObject.layer = Layer;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                Material[] src = r.sharedMaterials, dst = new Material[src.Length];
                for (int i = 0; i < src.Length; i++)
                {
                    var m = new Material(sh);
                    if (src[i] != null)
                    {
                        Texture tex = src[i].HasProperty("_BaseMap") ? src[i].GetTexture("_BaseMap") : src[i].mainTexture;
                        if (tex != null) m.SetTexture("_BaseMap", tex);
                        if (src[i].HasProperty("_BaseColor")) m.SetColor("_BaseColor", src[i].GetColor("_BaseColor"));
                    }
                    m.SetFloat("_Base", StagePos.y);
                    mats.Add(m);
                    dst[i] = m;
                }
                r.sharedMaterials = dst;   // the tints stay: they are property blocks on _BaseColor
            }
            foreach (Transform tr in body.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = Layer;
            foreach (LODGroup g in body.GetComponentsInChildren<LODGroup>(true)) g.ForceLOD(0);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(floor.GetComponent<Collider>());
            floor.name = "Contact Shadow";
            floor.layer = Layer;
            floor.transform.SetParent(stage.transform, false);
            floor.transform.localPosition = new Vector3(0, 0.002f, 0);
            floor.transform.localRotation = Quaternion.Euler(90, 0, 0);
            floor.transform.localScale = new Vector3(2.4f, 2.4f, 1);
            shadowMat = new Material(sh);
            shadowMat.SetFloat("_Shadow", 1f);
            floor.GetComponent<Renderer>().sharedMaterial = shadowMat;

            feedMat = new Material(Resources.Load<Shader>("Intro/IntroFeed"));
            SetMats(0f, 0f, 0f);
        }

        Transform Prim(PrimitiveType type, Vector3 at, Vector3 scale, Color c)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(body, false);
            go.transform.localPosition = at;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c };
            return go.transform;
        }

        void SetMats(float holo, float solid, float glitch)
        {
            foreach (Material m in mats)
            {
                m.SetFloat("_Holo", holo);
                m.SetFloat("_Solid", solid);
                m.SetFloat("_Glitch", glitch);
            }
        }

        static float Ease(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        void UpdateStage(float t)
        {
            if (cam == null || frozen) return;
            if (t >= Freeze) { frozen = true; cam.enabled = false; return; }   // the texture keeps the last frame

            // Build: lattice then skin, both rising past the top of the head.
            float top = headY + 0.35f;
            float glitch = t > Revert && t < Revert + 0.45f ? 1f : 0f;
            if (t > Stare + 1.2f) glitch = Mathf.PingPong(t * 7f, 1f) > 0.85f ? 0.5f : 0f;
            SetMats(Ease(HoloFrom, HoloTo, t) * top, Ease(SolidFrom, SolidTo, t) * top - (glitch > 0f && t < Finished ? 0.5f : 0f), glitch);

            // Lights: the dark construct, slammed white for the test pass.
            Color dark = new Color(0.03f, 0.05f, 0.07f), lit = new Color(0.86f, 0.88f, 0.87f);
            Color bg = Color.Lerp(dark, lit, Mathf.Clamp01((t - Finished) / 0.12f));
            cam.backgroundColor = bg;
            shadowMat.SetColor("_VoidColor", bg);

            // The subject: a mannequin, then awake and panicking, then the stare.
            if (anim != null)
            {
                if (t >= Wake && !woke) { woke = true; anim.speed = 1f; }
                if (t >= 13.15f && !flinch1) { flinch1 = true; anim.SetTrigger("Hit"); }
                if (t >= 14.75f && !flinch2) { flinch2 = true; anim.SetTrigger("Hit"); }
                anim.SetFloat("Speed", t > Panic && t < Stare ? 1.1f : 0f);
            }
            float want = 0f;
            if (t > Panic)
            {
                float[] at = { 12.4f, 13.1f, 13.6f, 14.2f, 14.7f, 15.3f, 15.8f, Stare };
                float[] to = { 70f, -85f, 150f, 25f, -125f, 60f, -35f, 0f };
                for (int i = 0; i < at.Length; i++) if (t >= at[i]) want = to[i];
            }
            yaw = Mathf.SmoothDampAngle(yaw, want, ref yawVel, t > Stare ? 0.12f : 0.09f, 2000f, Dt);
            body.localRotation = Quaternion.Euler(0, yaw, 0);

            Shot(t);
        }

        // Head and chest are set after the Animator, every frame.
        private void LateUpdate()
        {
            if (handedOver || frozen || body == null) return;
            float t = T;
            if (chest != null && woke)
            {
                float rate = t > Panic ? 3.2f : 1.4f;   // panting
                chest.localRotation *= Quaternion.Euler(Mathf.Sin(t * Mathf.PI * 2f * rate) * (t > Panic ? 5f : 2.5f), 0, 0);
            }
            if (head == null || anim == null) return;
            if (!woke) { head.rotation = Quaternion.AngleAxis(24f, body.right) * head.rotation; return; }   // asleep, chin down
            if (t < Stare)
            {
                // Darting: the head leads the body and jerks between points.
                float k = Mathf.Floor(t * 4.5f);
                float hy = (Mathf.PerlinNoise(k * 0.37f, 1.3f) - 0.5f) * 110f, hp = (Mathf.PerlinNoise(2.1f, k * 0.41f) - 0.5f) * 40f;
                float wakeUp = Ease(Wake, Wake + 0.35f, t);
                head.rotation = Quaternion.AngleAxis(hy * wakeUp, Vector3.up) * Quaternion.AngleAxis(hp * wakeUp + (1f - wakeUp) * 24f, body.right) * head.rotation;
            }
            else
            {
                // The stare: straight down the lens, trembling.
                Vector3 to = cam.transform.position - head.position;
                Quaternion look = Quaternion.LookRotation(to.normalized, Vector3.up);
                Quaternion face = Quaternion.LookRotation(body.forward, Vector3.up);
                Quaternion turn = look * Quaternion.Inverse(face);
                float tremble = (Mathf.PerlinNoise(t * 9f, 0.5f) - 0.5f) * 3f;
                head.rotation = Quaternion.Slerp(Quaternion.identity, turn, Ease(Stare, Stare + 0.3f, t)) * Quaternion.Euler(tremble, tremble * 0.7f, 0) * head.rotation;
            }
        }

        int lastShot = -1;

        void Shot(float t)
        {
            Vector3 headAt = new Vector3(0, headY, 0);
            Vector3 pos, aim;
            float fov, shake = 0f;
            int shot;
            if (t < Panic) { shot = 0; }
            else if (t < Stare)
            {
                float[] cuts = { 12.4f, 13.3f, 14.1f, 14.8f, 15.4f, 15.9f };
                int[] which = { 2, 1, 3, 2, 1, 3 };
                shot = which[0];
                for (int i = 0; i < cuts.Length; i++) if (t >= cuts[i]) shot = which[i];
            }
            else shot = 4;
            float panic = Ease(Panic, Stare, t);
            switch (shot)
            {
                case 1:   // high corner security camera
                    pos = new Vector3(2.4f, 3.0f, 2.9f); aim = new Vector3(0, 1.0f, 0); fov = 46f; shake = 0.4f + panic; break;
                case 2:   // side, handheld
                    pos = new Vector3(-1.8f, 1.55f, 0.7f); aim = headAt - new Vector3(0, 0.15f, 0); fov = 34f; shake = 1.2f + panic * 2f; break;
                case 3:   // low, looking up
                    pos = new Vector3(0.9f, 0.45f, -1.5f); aim = headAt; fov = 44f; shake = 1f + panic * 2f; break;
                case 4:   // the stare: push in to the eyes
                {
                    float u = Ease(Stare, Freeze, t);
                    Vector3 eyes = headAt + new Vector3(0, 0.07f, 0.06f);
                    pos = eyes + new Vector3(0, 0, Mathf.Lerp(1.4f, 0.42f, u));
                    aim = eyes; fov = Mathf.Lerp(30f, 24f, u); shake = 0.35f;
                    break;
                }
                default:  // front, a slow drift round the build
                {
                    float a = Mathf.Lerp(-10f, 8f, Mathf.InverseLerp(FeedOn, Panic, t)) * Mathf.Deg2Rad;
                    float d = Mathf.Lerp(4.4f, 3.6f, Mathf.InverseLerp(FeedOn, Panic, t));
                    pos = new Vector3(Mathf.Sin(a) * d, 1.25f, Mathf.Cos(a) * d); aim = new Vector3(0, 0.95f, 0); fov = 34f;
                    break;
                }
            }
            if (shot != lastShot && lastShot >= 0 && shot != 4) Play(cStatic, 0.18f, UnityEngine.Random.Range(0.9f, 1.2f));
            lastShot = shot;
            cam.transform.localPosition = pos;
            cam.transform.localRotation = Quaternion.LookRotation(aim - pos, Vector3.up)
                * Quaternion.Euler((Mathf.PerlinNoise(t * 5f, 0.1f) - 0.5f) * shake * 2.4f, (Mathf.PerlinNoise(0.7f, t * 5f) - 0.5f) * shake * 2.4f, (Mathf.PerlinNoise(t * 3f, 4f) - 0.5f) * shake);
            cam.fieldOfView = fov;
        }

        // ------------------------------------------------------------------ drawing

        private void OnGUI()
        {
            GUI.depth = -1000;
            float SW = Screen.width, SH = Screen.height, s = SH / 1080f;
            float t = T;
            if (!handedOver)
            {
                Fill(new Rect(0, 0, SW, SH), Screen0);
                DrawTerminal(t, SW, SH, s);
                DrawFeed(t, SW, SH, s);
                // Phosphor screen over everything: scanlines and a vignette.
                GUI.color = new Color(1, 1, 1, 0.55f);
                GUI.DrawTextureWithTexCoords(new Rect(0, 0, SW, SH), scanTex, new Rect(0, 0, 1, SH / (3f * Mathf.Max(1f, s))));
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(0, 0, SW, SH), vignetteTex);
                var hint = Style(Mathf.RoundToInt(20 * s), new Color(Cyan.r, Cyan.g, Cyan.b, 0.35f));
                hint.alignment = TextAnchor.LowerRight;
                GUI.Label(new Rect(0, 0, SW - 24 * s, SH - 18 * s), "[ESC] ABORT INSERTION", hint);
            }
            if (white > 0f) Fill(new Rect(0, 0, SW, SH), new Color(1f, 1f, 0.97f, white));
        }

        void DrawTerminal(float t, float SW, float SH, float s)
        {
            int size = Mathf.RoundToInt(29 * s);
            float x0 = SW * 0.04f, y = SH * 0.08f, lineH = size * 1.45f, x = x0;
            // While the feed fills the screen the terminal steps back.
            float back = t > Panic && t < Freeze + 0.4f ? 0.25f : 1f;
            Line last = null;
            float cursorX = x0, cursorY = y;
            bool typing = false;
            foreach (Line l in lines)
            {
                if (t < l.t) break;
                string full = l.live != null ? l.live(t) : l.text;
                int shown = l.cps <= 0f ? full.Length : Mathf.Min(full.Length, Mathf.FloorToInt((t - l.t) * l.cps));
                if (shown > l.shownLast && !l.silent && (l.keys || l.cps > 0f)) Play(l.keys ? cKey : cKey, l.keys ? 0.55f : 0.22f, UnityEngine.Random.Range(0.85f, 1.25f));
                if (l.live == null && l.shownLast < full.Length && shown >= full.Length && !l.keys && !l.silent && l.text.StartsWith(">")) Play(cBeep, 0.18f);
                l.shownLast = shown;
                if (!l.append) { if (last != null) y += lineH; x = x0; }
                string part = full.Substring(0, shown);
                Color c = l.color; c.a *= back;
                if (l.color == Red && t > Freeze) c = Color.Lerp(Red, Cyan, 0f);
                GUIStyle st = Style(size, c);
                Glow(new Rect(x, y, SW, lineH), part, st, c);
                x += st.CalcSize(new GUIContent(part)).x;
                cursorX = x; cursorY = y;
                typing = shown < full.Length;
                last = l;
            }
            // The block cursor: steady while typing, blinking while it waits (and it waits a long time on SCRUB MEMORY).
            bool on = typing || Mathf.Repeat(t, 0.9f) < 0.5f;
            if (on && t > 0.2f) Fill(new Rect(cursorX + 3 * s, cursorY + size * 0.18f, size * 0.55f, size * 1.05f), new Color(Cyan.r, Cyan.g, Cyan.b, 0.85f * back));

            // The red warning under the log, during the panic and after.
            if (t > 13.0f && t < CutWhite)
            {
                bool blink = t > Freeze || Mathf.Repeat(t, 0.5f) < 0.33f;
                if (blink)
                {
                    var w = Style(Mathf.RoundToInt(34 * s), Red);
                    w.alignment = TextAnchor.MiddleCenter;
                    Glow(new Rect(0, SH * 0.012f, SW, 46 * s), "WARNING: UNEXPECTED SUBJECT AWARENESS DETECTED", w, Red);
                }
            }
        }

        void DrawFeed(float t, float SW, float SH, float s)
        {
            if (t < FeedOn || rt == null && !frozen) return;
            float appear = Mathf.Clamp01((t - FeedOn) / 0.35f);
            // Docked on the right; full screen for the panic; back to the dock on the freeze.
            float w0 = SW * 0.46f, h0 = w0 * 9f / 16f;
            Rect dock = new Rect(SW * 0.515f, SH * 0.5f - h0 * 0.6f, w0, h0);
            float w1 = SW * 0.9f, h1 = Mathf.Min(w1 * 9f / 16f, SH * 0.84f); w1 = h1 * 16f / 9f;
            Rect full = new Rect((SW - w1) * 0.5f, (SH - h1) * 0.46f, w1, h1);
            float big = Ease(Panic, Panic + 0.35f, t) * (1f - Ease(Freeze + 0.15f, Freeze + 0.55f, t));
            Rect r = Lerp(dock, full, big);
            // The whole monitor judders with the heartbeat while the subject panics.
            if (t > Panic && t < Freeze)
            {
                float k = Ease(Panic, Stare, t) * 9f * s, beat = Mathf.Max(0f, 1f - (nextBeat - t) * 6f);
                r.x += (Mathf.PerlinNoise(t * 11f, 0.3f) - 0.5f) * k * 2f;
                r.y += (Mathf.PerlinNoise(0.6f, t * 11f) - 0.5f) * k * 2f - beat * 4f * s;
            }
            // Switch on like an old monitor: a line that opens up.
            r = new Rect(r.x, r.center.y - r.height * 0.5f * Mathf.Max(0.02f, appear), r.width, r.height * Mathf.Max(0.02f, appear));

            Fill(new Rect(r.x - 3 * s, r.y - 3 * s, r.width + 6 * s, r.height + 6 * s), new Color(Cyan.r, Cyan.g, Cyan.b, 0.25f));
            if (Event.current.type == EventType.Repaint && rt != null)
            {
                float tear = (t > Revert && t < Revert + 0.45f) ? 0.8f : (t >= Freeze && t < Freeze + 0.2f) ? 1f : t > Panic && t < Freeze ? 0.12f + 0.25f * Ease(Panic, Freeze, t) : 0.04f;
                if (lastShotChange(t)) tear = 1f;
                feedMat.SetFloat("_Tear", tear);
                feedMat.SetFloat("_Red", t > 13.0f && t < Freeze ? (Mathf.Repeat(t, 0.5f) < 0.33f ? 0.35f : 0.12f) : t >= Freeze ? 0.28f : 0f);
                feedMat.SetFloat("_Freeze", t >= Freeze + 0.2f ? 0.5f : 0f);
                feedMat.SetFloat("_Grain", t > Panic && t < Freeze ? 0.14f : 0.08f);
                feedMat.SetFloat("_Lines", r.height / Mathf.Max(1.5f, 2.5f * s));
                feedMat.SetFloat("_T", t);
                Graphics.DrawTexture(r, rt, feedMat);
            }

            // Overlay: camera, REC, timecode, and the subject's vitals during the panic.
            int fs = Mathf.RoundToInt(23 * s);
            var o = Style(fs, new Color(0.95f, 1f, 1f, 0.9f));
            int camNo = t < Panic ? 1 : t >= Stare ? 4 : lastShot;
            string tc = $"{(int)(t / 60):00}:{(int)t % 60:00}:{(int)(t * 30) % 30:00}";
            GUI.Label(new Rect(r.x + 14 * s, r.y + 10 * s, r.width, 30 * s), $"SUBJECT FEED   CAM 0{Mathf.Max(1, camNo)}   {name_}", o);
            if (t < Freeze)
            {
                if (Mathf.Repeat(t, 1f) < 0.6f) Fill(new Rect(r.xMax - 128 * s, r.y + 18 * s, 14 * s, 14 * s), Red);
                GUI.Label(new Rect(r.xMax - 100 * s, r.y + 10 * s, 100 * s, 30 * s), "REC", o);
            }
            else GUI.Label(new Rect(r.xMax - 150 * s, r.y + 10 * s, 150 * s, 30 * s), "SIGNAL HELD", Style(fs, Red));
            GUI.Label(new Rect(r.x + 14 * s, r.yMax - 32 * s, r.width, 30 * s), tc, o);
            if (t > Wake)
            {
                float hr = Mathf.Lerp(72f, 196f, Ease(Wake, Freeze, t));
                if (t >= Freeze) hr = 0f;
                var v = Style(Mathf.RoundToInt(30 * s), t > 13f && t < Freeze ? new Color(1f, 0.9f, 0.85f) : Amber);
                v.alignment = TextAnchor.UpperRight;
                float vx = r.xMax - 460 * s, vy = r.yMax - 150 * s;
                string pupil = (4f + 5.2f * Ease(Wake, Stare, t)).ToString("0.0");
                string txt = t >= Freeze ? "HR  ---\nRESP  ---\nPUPIL  ---" : $"HR  {hr:0} BPM\nRESP  {Mathf.Lerp(14f, 52f, Ease(Wake, Freeze, t)):0}/MIN\nPUPIL  {pupil} MM";
                GUI.Label(new Rect(vx, vy, 440 * s, 140 * s), txt, v);
            }
        }

        int feedShot = -1;
        float shotChangedAt = -9f;
        bool lastShotChange(float t)
        {
            if (lastShot != feedShot) { feedShot = lastShot; shotChangedAt = t; }
            return t - shotChangedAt < 0.08f && t > Panic;
        }

        static Rect Lerp(Rect a, Rect b, float u) => new Rect(Mathf.Lerp(a.x, b.x, u), Mathf.Lerp(a.y, b.y, u), Mathf.Lerp(a.width, b.width, u), Mathf.Lerp(a.height, b.height, u));

        void Fill(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, whiteTex);
            GUI.color = old;
        }

        GUIStyle Style(int size, Color c)
        {
            var st = new GUIStyle { font = font, fontSize = Mathf.Max(8, size), wordWrap = false, richText = false, alignment = TextAnchor.UpperLeft };
            st.normal.textColor = c;
            return st;
        }

        // Text with a soft phosphor bloom: four faint copies around it.
        static void Glow(Rect r, string text, GUIStyle st, Color c)
        {
            if (string.IsNullOrEmpty(text)) return;
            Color main = st.normal.textColor;
            st.normal.textColor = new Color(c.r, c.g, c.b, c.a * 0.16f);
            float d = Mathf.Max(1f, st.fontSize / 14f);
            GUI.Label(new Rect(r.x - d, r.y, r.width, r.height), text, st);
            GUI.Label(new Rect(r.x + d, r.y, r.width, r.height), text, st);
            GUI.Label(new Rect(r.x, r.y - d, r.width, r.height), text, st);
            GUI.Label(new Rect(r.x, r.y + d, r.width, r.height), text, st);
            st.normal.textColor = main;
            GUI.Label(r, text, st);
        }

        void MakeTextures()
        {
            scanTex = new Texture2D(1, 3, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            scanTex.SetPixels(new[] { new Color(0, 0, 0, 0.55f), new Color(0, 0, 0, 0f), new Color(0, 0, 0, 0.1f) });
            scanTex.Apply();
            const int n = 128;
            vignetteTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n - 0.5f, dy = (y + 0.5f) / n - 0.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) * 1.414f;
                    px[y * n + x] = new Color(0, 0, 0, Mathf.SmoothStep(0f, 0.8f, Mathf.Clamp01((d - 0.45f) / 0.55f)));
                }
            vignetteTex.SetPixels(px);
            vignetteTex.Apply();
        }

        // ------------------------------------------------------------------ sound

        void Sounds(float t)
        {
            if (hum != null) hum.volume = Mathf.Clamp01(t / 1.2f) * 0.32f;
            // Build drone: rises with the bar, cut at FINISHED.
            if (t >= 6.3f && t < Finished) { if (!drone.isPlaying) drone.Play(); drone.volume = 0.22f; drone.pitch = Mathf.Lerp(0.6f, 1.7f, (t - 6.3f) / (Finished - 6.3f)) * (t > Revert && t < Revert + 0.5f ? 0.7f : 1f); }
            else if (drone.isPlaying) drone.Stop();
            Once(ref sRelay, 0.5f, t, () => Play(cRelay, 0.5f));
            Once(ref sGlitch, Revert, t, () => Play(cGlitch, 0.6f));
            Once(ref sClunk, Finished, t, () => Play(cClunk, 0.9f));
            Once(ref sWake, Wake, t, () => Play(cGasp, 0.85f, 1.05f));
            Once(ref sGasp2, 13.6f, t, () => Play(cGasp, 0.6f, 1.25f));
            Once(ref sGasp3, 15.1f, t, () => Play(cGasp, 0.7f, 1.35f));
            Once(ref sFreeze, Freeze, t, () => { Play(cStatic, 0.8f, 0.7f); alarm.Stop(); });
            Once(ref sN, 22.4f, t, () => Play(cSub, 1f));
            // Heartbeat: from the wake, faster and louder to the freeze, then nothing.
            if (t > Wake && t < Freeze && t >= nextBeat)
            {
                float bpm = Mathf.Lerp(84f, 196f, Ease(Wake, Freeze, t));
                Play(cBeat, Mathf.Lerp(0.55f, 1f, Ease(Wake, Stare, t)), 1f + 0.12f * Ease(Wake, Freeze, t));
                nextBeat = t + 60f / bpm;
            }
            if (t > 13.0f && t < Freeze && !alarm.isPlaying) alarm.Play();
            if (alarm.isPlaying) alarm.volume = 0.14f;
            // Panting between the gasps.
            if (t > Panic && t < Stare && t >= nextPant) { Play(cGasp, 0.25f, UnityEngine.Random.Range(1.5f, 1.8f)); nextPant = t + UnityEngine.Random.Range(0.32f, 0.5f); }
        }

        bool sRelay, sGlitch, sClunk, sWake, sGasp2, sGasp3, sFreeze, sN;
        float nextPant;

        static void Once(ref bool done, float at, float t, Action a)
        {
            if (done || t < at) return;
            done = true;
            a();
        }

        void StopAll()
        {
            foreach (AudioSource a in pool) if (a != null) a.Stop();
            if (hum != null) hum.Stop();
            if (drone != null) drone.Stop();
            if (alarm != null) alarm.Stop();
        }

        void Play(AudioClip c, float vol, float pitch = 1f)
        {
            if (c == null) return;
            AudioSource free = null;
            foreach (AudioSource a in pool) if (!a.isPlaying) { free = a; break; }
            if (free == null) free = pool[0];
            free.clip = c;
            free.volume = vol;
            free.pitch = pitch;
            free.Play();
        }

        AudioSource Source(bool loop)
        {
            var a = gameObject.AddComponent<AudioSource>();
            a.spatialBlend = 0f;
            a.loop = loop;
            a.playOnAwake = false;
            a.ignoreListenerPause = true;
            return a;
        }

        void MakeSounds()
        {
            for (int i = 0; i < 10; i++) pool.Add(Source(false));
            hum = Source(true); hum.clip = Synth.Hum(); hum.volume = 0f; hum.Play();
            drone = Source(true); drone.clip = Synth.Drone();
            alarm = Source(true); alarm.clip = Synth.Alarm();
            roar = Source(true); roar.clip = Synth.Roar();
            cKey = Synth.Key(); cBeep = Synth.Beep(); cRelay = Synth.Relay(0.5f); cClunk = Synth.Relay(1.6f);
            cGlitch = Synth.Glitch(); cBeat = Synth.Beat(); cGasp = Synth.Gasp(); cSub = Synth.Sub();
            cCrash = Synth.Crash(); cStatic = Synth.Static();
        }

        /// <summary>Every sound in the opening, made at start-up (22 kHz mono).</summary>
        static class Synth
        {
            const int Rate = 22050;
            static System.Random rng = new System.Random(451);
            static float N() => (float)rng.NextDouble() * 2f - 1f;

            static AudioClip Make(string name, float[] d)
            {
                float peak = 0.0001f;
                foreach (float v in d) peak = Mathf.Max(peak, Mathf.Abs(v));
                for (int i = 0; i < d.Length; i++) d[i] = d[i] / peak * 0.92f;
                var c = AudioClip.Create("intro_" + name, d.Length, 1, Rate, false);
                c.SetData(d, 0);
                return c;
            }

            static float[] Buf(float seconds) => new float[Mathf.CeilToInt(seconds * Rate)];

            // Loops: the tail is cross-faded into the head and then cut, so the seam does not click.
            static AudioClip Loop(string name, float[] d, float fade)
            {
                int f = Mathf.CeilToInt(fade * Rate), n = d.Length - f;
                var o = new float[n];
                for (int i = 0; i < n; i++) o[i] = d[i];
                for (int i = 0; i < f; i++) { float u = (float)i / f; o[i] = d[i] * u + d[n + i] * (1f - u); }
                return Make(name, o);
            }

            public static AudioClip Hum()
            {
                float[] d = Buf(4.2f);
                float lp = 0f;
                for (int i = 0; i < d.Length; i++)
                {
                    float t = (float)i / Rate;
                    lp += (N() - lp) * 0.05f;
                    d[i] = Mathf.Sin(t * 60f * 6.2832f) * 0.5f + Mathf.Sin(t * 120f * 6.2832f) * 0.25f + lp * 1.6f;
                }
                return Loop("hum", d, 0.2f);
            }

            public static AudioClip Drone()
            {
                float[] d = Buf(4.2f);
                for (int i = 0; i < d.Length; i++)
                {
                    float t = (float)i / Rate;
                    float s = 0f;
                    for (int h = 1; h <= 5; h++) s += Mathf.Sin(t * 110f * h * 6.2832f) / h;
                    d[i] = s * (0.8f + 0.2f * Mathf.Sin(t * 6.2832f * 3f)) + Mathf.Sin(t * 164.8f * 6.2832f) * 0.4f;
                }
                return Loop("drone", d, 0.2f);
            }

            public static AudioClip Alarm()
            {
                float[] d = Buf(0.8f);
                for (int i = 0; i < d.Length; i++)
                {
                    float t = (float)i / Rate;
                    float f = t < 0.4f ? 760f : 980f;
                    float local = t % 0.4f;
                    float env = Mathf.Clamp01(local / 0.01f) * Mathf.Clamp01((0.3f - local) / 0.02f);
                    float x = Mathf.Sin(t * f * 6.2832f);
                    d[i] = Mathf.Clamp(x * 2.2f, -1f, 1f) * env;
                }
                return Make("alarm", d);
            }

            public static AudioClip Roar()
            {
                float[] d = Buf(4.2f);
                float a = 0f, b = 0f;
                for (int i = 0; i < d.Length; i++)
                {
                    a += (N() - a) * 0.08f;
                    b += (N() - b) * 0.4f;
                    d[i] = a * 2.5f + b * 0.35f;
                }
                return Loop("roar", d, 0.3f);
            }

            public static AudioClip Key()
            {
                float[] d = Buf(0.035f);
                for (int i = 0; i < d.Length; i++)
                {
                    float t = (float)i / Rate;
                    d[i] = N() * Mathf.Exp(-t * 260f) + Mathf.Sin(t * 1900f * 6.2832f) * Mathf.Exp(-t * 420f) * 0.6f;
                }
                return Make("key", d);
            }

            public static AudioClip Beep()
            {
                float[] d = Buf(0.1f);
                for (int i = 0; i < d.Length; i++)
                {
                    float t = (float)i / Rate;
                    d[i] = Mathf.Sin(t * 1046f * 6.2832f) * Mathf.Clamp01(t / 0.005f) * Mathf.Clamp01((0.1f - t) / 0.03f);
                }
                return Make("beep", d);
            }

            public static AudioClip Relay(float weight)
            {
                float[] d = Buf(0.35f);
                for (int i = 0; i < d.Length; i++)
                {
                    float t = (float)i / Rate;
                    float t2 = Mathf.Max(0f, t - 0.045f);
                    d[i] = N() * Mathf.Exp(-t * 180f) * 0.7f + N() * Mathf.Exp(-t2 * 200f) * (t > 0.045f ? 0.5f : 0f)
                         + Mathf.Sin(t * 85f * 6.2832f) * Mathf.Exp(-t * (30f / weight)) * weight;
                }
                return Make("relay" + weight, d);
            }

            public static AudioClip Glitch()
            {
                float[] d = Buf(0.42f);
                float held = 0f;
                for (int i = 0; i < d.Length; i++)
                {
                    if (i % 37 == 0) held = N();
                    float t = (float)i / Rate;
                    bool gate = Mathf.Repeat(t * 23f, 1f) < 0.6f;
                    d[i] = (gate ? held : 0f) * (1f - t / 0.42f) + Mathf.Sin(t * 50f * 6.2832f) * 0.3f;
                }
                return Make("glitch", d);
            }

            public static AudioClip Static()
            {
                float[] d = Buf(0.22f);
                for (int i = 0; i < d.Length; i++) { float t = (float)i / Rate; d[i] = N() * (1f - t / 0.22f); }
                return Make("static", d);
            }

            public static AudioClip Beat()
            {
                float[] d = Buf(0.45f);
                for (int i = 0; i < d.Length; i++)
                {
                    float t = (float)i / Rate;
                    float t2 = t - 0.14f;
                    float lub = Mathf.Sin(t * 52f * 6.2832f) * Mathf.Exp(-t * 24f);
                    float dub = t2 > 0f ? Mathf.Sin(t2 * 64f * 6.2832f) * Mathf.Exp(-t2 * 30f) * 0.7f : 0f;
                    d[i] = (lub + dub) * Mathf.Clamp01(t / 0.004f) + N() * Mathf.Exp(-t * 300f) * 0.15f;
                }
                return Make("beat", d);
            }

            public static AudioClip Gasp()
            {
                // A sharp inhale: breathy noise through a rising band, then cut.
                float[] d = Buf(0.6f);
                float lp1 = 0f, lp2 = 0f;
                for (int i = 0; i < d.Length; i++)
                {
                    float t = (float)i / Rate;
                    float k = Mathf.Lerp(0.12f, 0.32f, t / 0.6f);
                    lp1 += (N() - lp1) * k;
                    lp2 += (lp1 - lp2) * k;
                    float band = lp1 - lp2;
                    float env = Mathf.Clamp01(t / 0.07f) * Mathf.Clamp01((0.5f - t) / 0.12f);
                    float voice = Mathf.Sin(t * Mathf.Lerp(320f, 520f, t / 0.6f) * 6.2832f) * 0.12f;
                    d[i] = (band * 3f + voice * band * 6f) * env;
                }
                return Make("gasp", d);
            }

            public static AudioClip Sub()
            {
                // The N: a swell out of nothing into a sub drop.
                float[] d = Buf(2.2f);
                float lp = 0f;
                for (int i = 0; i < d.Length; i++)
                {
                    float t = (float)i / Rate;
                    lp += (N() - lp) * 0.03f;
                    float swell = t < 0.5f ? (t / 0.5f) * (t / 0.5f) : 0f;
                    float drop = t >= 0.5f ? Mathf.Sin((t - 0.5f) * Mathf.Lerp(48f, 32f, (t - 0.5f) / 1.7f) * 6.2832f) * Mathf.Exp(-(t - 0.5f) * 2.2f) : 0f;
                    d[i] = lp * 4f * swell + drop;
                }
                return Make("sub", d);
            }

            public static AudioClip Crash()
            {
                float[] d = Buf(2.6f);
                float lp = 0f;
                for (int i = 0; i < d.Length; i++)
                {
                    float t = (float)i / Rate;
                    lp += (N() - lp) * Mathf.Lerp(0.6f, 0.08f, t / 2.6f);
                    d[i] = lp * Mathf.Exp(-t * 1.4f) + Mathf.Sin(t * 40f * 6.2832f) * Mathf.Exp(-t * 3f) * 0.6f;
                }
                return Make("crash", d);
            }
        }
    }
}
