using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WaterRoad
{
    /// <summary>
    /// How a Modern character died (12-24): 22 s, client only, played before the terminal (TerminalIntro), which then
    /// types INSERT NEW SUBJECT over the black it ends on.
    ///
    /// Through the character's own eyes: a mountain road at dusk, one hand on the wheel and the other busy with an
    /// invention on the dash; a glimpse of their own face in the mirror; a sign for a sharp turn; the invention
    /// sparks and the eyes go down to it; it starts to work; a moose bellows, the eyes come up, and the barrier is
    /// already there. Then from outside: the car leaves the cliff, and black.
    ///
    /// The storyboard and film Bruce approved are in Tools/crash-intro; the set is that scene's own (CrashSet), and
    /// the numbers here are its numbers. They are written in the mock-up's axes, with the car driving toward -Z
    /// (Z() and C() turn a point and a rotation to Unity's), and in the mock-up's seconds: the glance in the mirror was
    /// made a glimpse, so from there on the game runs Cut seconds ahead of the mock-up. Esc or Space skips to the
    /// terminal. Bot clients (-script) do not play it unless -introvideo or -introshots asks.
    /// </summary>
    public sealed class CrashIntro : MonoBehaviour
    {
        // ---- the schedule, in the mock-up's seconds ----
        const float Mirror = 3.8f, Cut = 2.24f, CutAt = 4.05f;
        const float Spark = 8.8f, Spark2 = 10.55f, Spark3 = 11.75f, Alive = 13.1f, Moose = 14.9f, Hit = 15.55f, Wide = 18.3f, Black = 23.4f;
        public const float Length = 22.4f;      // the game's seconds
        const float Speed = 21f;                // m/s, 47 mph

        public static bool Playing => current != null;

        static CrashIntro current;
        Action onDone;
        float start, recStart;
        bool recording, over;

        const int Layer = 31;
        static readonly Vector3 StagePos = new Vector3(0f, 1000f, 0f);   // high above the world, near enough for floats to hold the small things still
        const float Aspect = 1280f / 544f;

        GameObject stage;
        CrashSet set;
        Camera cam, mirrorCam;
        RenderTexture rt, mirrorRt, glowA, glowB;
        Material feed;
        AudioSource sound;
        Texture2D plain;

        string shotDir;
        int shotIndex;
        static readonly float[] ShotTimes = { 1.0f, 2.2f, 3.5f, 4.2f, 5.5f, 6.65f, 8.5f, 9.6f, 11.5f, 12.85f, 13.0f, 13.25f, 13.33f, 13.6f, 15.0f, 16.2f, 17.6f, 19.5f };

        /// <summary>Play the crash for this character; `done` is called on the black at the end, or on a skip.
        /// False (and nothing plays) for the Stone Age, for bots, and when the set is not here.</summary>
        public static bool Play(PlayerCharacter me, Action done)
        {
            if (me == null || me.Era.Value == "stone_age") return false;
            string[] args = Environment.GetCommandLineArgs();
            int si = Array.IndexOf(args, "-introshots");
            string video = IntroRecorder.Requested();
            if (Array.IndexOf(args, "-script") >= 0 && video == null && si < 0) return false;
            if (current != null) Destroy(current.gameObject);
            var go = new GameObject("Crash Intro");
            DontDestroyOnLoad(go);
            var c = go.AddComponent<CrashIntro>();
            c.onDone = done;
            if (si >= 0 && si + 1 < args.Length) { c.shotDir = args[si + 1]; System.IO.Directory.CreateDirectory(c.shotDir); }
            bool ready = false;
            try { ready = c.Build(me); }
            catch (Exception e) { Debug.LogException(e); }
            if (!ready) { Debug.LogWarning("[WaterRoad] crash intro could not be built, skipped"); Destroy(go); return false; }
            current = c;
            if (video != null) { IntroRecorder.Begin(video); c.recording = true; c.recStart = IntroRecorder.Seconds; }
            c.start = Time.unscaledTime;
            if (c.sound != null) { c.worldVolume = AudioListener.volume; AudioListener.volume = 0f; }
            if (c.sound != null) c.sound.Play();
            Debug.Log("[WaterRoad] crash intro starts");
            return true;
        }

        float T => recording ? IntroRecorder.Seconds - recStart : Time.unscaledTime - start;

        // ------------------------------------------------------------------ building

        Transform car, wheel, dev, needle, bonnet, label, driver, crack, far, sky;
        readonly Transform[] cones = new Transform[2], arcs = new Transform[16];
        struct Flying { public Transform t; public Vector3 p, v, w; public Quaternion r; public float life, at, size; }
        readonly List<Flying> sparks = new List<Flying>(), shards = new List<Flying>(), dust = new List<Flying>(), pieces = new List<Flying>();
        Transform body;
        ModularHuman human;
        readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
        readonly List<(Transform t, Vector3 p, Quaternion r)> rest = new List<(Transform, Vector3, Quaternion)>();
        System.Random rng = new System.Random(11);
        float R() => (float)rng.NextDouble();

        bool Build(PlayerCharacter me)
        {
            stage = new GameObject("Crash Stage");
            stage.transform.position = StagePos;
            DontDestroyOnLoad(stage);
            set = CrashSet.Load(stage.transform, Layer);
            if (set == null) return false;
            car = set["car"]; wheel = set["wheel"]; dev = set["dev"]; needle = set["needle"]; bonnet = set["bonnet"];
            label = set["tag"]; driver = set["driver"]; crack = set["crack"]; far = set["far"];
            wheelRest = wheel.localRotation;
            for (int i = 0; i < 2; i++) cones[i] = set["cone" + i];
            for (int i = 0; i < arcs.Length; i++) arcs[i] = set["arc" + i];

            GameObject prim = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh ball = prim.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(prim);
            prim = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh cube = prim.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(prim);
            Material skyMat = set.Make("sky", Vector4.one, kind: 2, fog: false, twoSided: true);
            skyMat.SetFloat("_ZW", 0f);
            skyMat.renderQueue = 1000;
            sky = set.Part("Sky", stage.transform, ball, skyMat);
            sky.localScale = Vector3.one * 1800f;

            Loose(cube);
            Driver(me);
            Cameras();

            feed = new Material(Resources.Load<Shader>("Intro/CrashFeed"));
            plain = Texture2D.whiteTexture;
            var clip = Resources.Load<AudioClip>("Intro/CrashSound");
            if (clip != null)
            {
                sound = gameObject.AddComponent<AudioSource>();
                sound.clip = clip;
                sound.spatialBlend = 0f;
                sound.playOnAwake = false;
                sound.ignoreListenerPause = true;
                sound.ignoreListenerVolume = true;  // the world is turned down under it, so the quiet is quiet
                sound.volume = 0.8f;
            }
            Frame(0f);
            return true;
        }

        /// <summary>Everything that flies: sparks from the invention, the barrier's pieces, glass and stones.</summary>
        void Loose(Mesh cube)
        {
            Material spark = set.Make("spark", new Vector4(5f, 4.2f, 2.2f, 1f), kind: 1, fog: false);
            void Burst(float at, int n, float k)
            {
                for (int i = 0; i < n; i++)
                    sparks.Add(new Flying { t = set.Part("Spark", dev, cube, spark), at = at, life = 0.25f + R() * 0.5f,
                        v = new Vector3((R() - 0.5f) * 1.5f, R() * 1.35f + 0.25f, (R() - 0.3f) * 1.3f) * k });
            }
            Burst(Spark, 46, 1f); Burst(Spark2, 26, 0.75f); Burst(Spark3, 34, 0.85f);

            for (int i = 0; i < 4; i++)
            {
                Transform t = set["piece" + i];
                float spin = i < 3 ? 5f : 6f;
                pieces.Add(new Flying { t = t, p = Z(t.localPosition), r = t.localRotation, w = new Vector3(R() - 0.5f, R() - 0.5f, R() - 0.5f) * spin,
                    v = i < 3 ? new Vector3((i - 1) * 3.2f + R(), 3f + R() * 3f, -9f - R() * 7f) : new Vector3(1.5f, 5f, -9f - R() * 7f) });
            }

            Material glass = set.Make("shard", new Vector4(0.624f, 0.791f, 1f, 1f), 0.1f, 0.3f, twoSided: true);
            glass.SetVector("_Emit", new Vector4(0.041f, 0.087f, 0.167f, 0f));
            for (int i = 0; i < 90; i++)
            {
                float s = 0.006f + R() * 0.02f;
                var m = set.OwnMesh(new Mesh());
                m.vertices = new[] { new Vector3(0, s, 0), new Vector3(-s * (0.4f + R()), -s * 0.6f, 0), new Vector3(s * (0.4f + R()), -s * 0.5f, -0.002f) };
                m.triangles = new[] { 0, 1, 2 };
                m.RecalculateNormals();
                m.RecalculateBounds();
                shards.Add(new Flying { t = set.Part("Glass", car, m, glass), p = new Vector3(-0.65f + R() * 1.3f, 1f + R() * 0.4f, -0.95f + R() * 0.35f),
                    v = new Vector3((R() - 0.5f) * 1.3f, (R() - 0.2f) * 1.1f, 1.5f + R() * 2.2f), w = new Vector3(R(), R(), R()) * 9f });
            }

            Transform stone = set["dust"];
            for (int i = 0; i < 60; i++)
            {
                Transform t = set.Part("Stone", set.Root, stone.GetComponent<MeshFilter>().sharedMesh, stone.GetComponent<MeshRenderer>().sharedMaterials);
                dust.Add(new Flying { t = t, size = 0.5f + R(), p = new Vector3(R() * 5f - 0.5f, 0.1f + R() * 0.5f, -1.3f - R()),
                    v = new Vector3((R() - 0.5f) * 7f, 1f + R() * 5f, -4f - R() * 12f) });
            }
            stone.gameObject.SetActive(false);
        }

        /// <summary>The player's own body at the wheel. Without the people parts the car drives on with nobody in it.</summary>
        void Driver(PlayerCharacter me)
        {
            body = new GameObject("Driver").transform;
            body.SetParent(car, false);
            body.localRotation = Quaternion.Euler(0f, 180f, 0f);    // the rig rests facing backwards; its animations turn it
            string seed = me.CharacterName.Value;
            human = HumanBodies.Available ? HumanBodies.Create(body, HumanLook.From(me.Look.Value, seed), seed) : null;
            if (human == null) return;
            human.Anim.enabled = false;     // posed here, from the rig's rest pose
            foreach (Renderer r in body.GetComponentsInChildren<Renderer>(true))
            {
                string slot = r.name;
                int at = slot.IndexOf('@');
                if (at > 0) slot = slot.Substring(0, at);
                bool hidden = slot == "Hair" || slot == "Beard" || slot == "Eyes" || slot == "Brows" || slot == "Arms" || slot == "Hands";
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                Material[] src = r.sharedMaterials, dst = new Material[src.Length];
                for (int i = 0; i < src.Length; i++)
                {
                    Material m = dst[i] = set.Make("", Vector4.one, slot == "Eyes" ? 0.25f : slot == "Head" || hidden ? 0.62f : 0.95f, twoSided: true);
                    m.SetFloat("_Body", hidden ? 2f : 1f);
                    if (src[i] == null) continue;
                    Texture tex = src[i].HasProperty("_BaseMap") ? src[i].GetTexture("_BaseMap") : src[i].mainTexture;
                    if (tex != null) m.SetTexture("_BaseMap", tex);
                    if (src[i].HasProperty("_BaseColor")) m.SetColor("_BaseColor", src[i].GetColor("_BaseColor"));
                }
                r.sharedMaterials = dst;    // the tints stay: they are property blocks on _BaseColor
            }
            foreach (Transform t in body.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = Layer;
                if (t.GetComponent<Renderer>() == null) bones[t.name] = t;     // a worn part can share a bone's name (Head)
                rest.Add((t, t.localPosition, t.localRotation));
            }
            human.ForceLevel(0);
            Arms(HumanLook.From(me.Look.Value, seed).Female);
            foreach (string b in new[] { "pelvis", "neck_01", "Head", "upperarm_l", "lowerarm_l", "hand_l", "upperarm_r", "lowerarm_r", "hand_r", "thigh_l", "calf_l", "foot_l", "thigh_r", "calf_r", "foot_r" })
                if (!bones.ContainsKey(b)) { Debug.LogWarning("[WaterRoad] crash intro: no bone " + b); body.gameObject.SetActive(false); human = null; return; }
        }

        /// <summary>The driver's own view of their arms. The game's bodies are slimmed for being seen from a few metres off and
        /// fall apart at arm's length, so these are the full-detail hands, in the character's skin, with a plain sleeve.
        /// They come from a body of slightly other proportions: each joint's piece is laid along the same joint here.</summary>
        void Arms(bool female)
        {
            if (!set.Arms.TryGetValue(female ? "F" : "M", out CrashSet.ArmsData arms)) return;
            Vector3 Here(string b) => bones.TryGetValue(b, out Transform t) ? car.InverseTransformPoint(t.position) : Vector3.zero;
            Vector3 There(string b) { int i = arms.joints.IndexOf(b); return i >= 0 ? arms.at[i] : Vector3.zero; }
            Matrix4x4 Along(Func<string, Vector3> at, string b)
            {
                string s = b.Substring(b.Length - 2), next;
                if (b.StartsWith("upperarm")) next = "lowerarm" + s;
                else if (b.StartsWith("lowerarm")) next = "hand" + s;
                else if (b.StartsWith("hand")) next = "middle_01" + s;
                else
                {
                    string finger = b.Substring(0, b.IndexOf('_'));
                    int k = b[finger.Length + 2] - '0';
                    // The last joint has nothing after it: it goes on the way the one before it went.
                    if (k >= 4) return Matrix4x4.TRS(at(b), Quaternion.LookRotation(at(b) - at($"{finger}_03{s}"), at("index_01" + s) - at("pinky_01" + s)), Vector3.one);
                    next = k == 3 ? $"{finger}_04_leaf{s}" : $"{finger}_0{k + 1}{s}";
                }
                return Matrix4x4.TRS(at(b), Quaternion.LookRotation(at(next) - at(b), at("index_01" + s) - at("pinky_01" + s)), Vector3.one);
            }
            var joints = new Transform[arms.joints.Count];
            var binds = new Matrix4x4[joints.Length];
            for (int i = 0; i < joints.Length; i++)
            {
                if (!bones.TryGetValue(arms.joints[i], out joints[i])) { Debug.LogWarning("[WaterRoad] crash intro: no joint " + arms.joints[i]); return; }
                binds[i] = joints[i].worldToLocalMatrix * car.localToWorldMatrix * Along(Here, arms.joints[i]) * Along(There, arms.joints[i]).inverse;
            }
            Renderer head = null;
            foreach (Renderer r in body.GetComponentsInChildren<Renderer>(true)) if (r.name == "Head") head = r;
            void Wear(Mesh mesh, Material m)
            {
                m.SetFloat("_Body", 3f);
                mesh.bindposes = binds;
                var go = new GameObject("Driver " + mesh.name) { layer = Layer };
                go.transform.SetParent(body, false);
                var r = go.AddComponent<SkinnedMeshRenderer>();
                r.sharedMesh = mesh;
                r.bones = joints;
                r.rootBone = body;
                r.quality = SkinQuality.Bone4;
                r.localBounds = new Bounds(Vector3.up, Vector3.one * 4f);
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (head == null || mesh != arms.skin) return;
                var tint = new MaterialPropertyBlock();     // the same skin as the face
                head.GetPropertyBlock(tint);
                if (tint.isEmpty) head.GetPropertyBlock(tint, 0);
                r.SetPropertyBlock(tint);
            }
            Material skin = set.Make("", new Vector4(0.72f, 0.72f, 0.72f, 1f), 0.62f, twoSided: true);
            if (head != null) { skin.SetTexture("_BaseMap", head.sharedMaterial.GetTexture("_BaseMap")); skin.SetColor("_BaseColor", head.sharedMaterial.GetColor("_BaseColor")); }
            Wear(arms.skin, skin);
            Wear(arms.sleeve, set.Make("", female ? new Vector4(0.045f, 0.061f, 0.095f, 1f) : new Vector4(0.028f, 0.069f, 0.058f, 1f), 1f, twoSided: true));
        }

        void Cameras()
        {
            Camera Make(string name, float depth, RenderTexture target)
            {
                var go = new GameObject(name);
                go.transform.SetParent(stage.transform, false);
                var c = go.AddComponent<Camera>();
                c.cullingMask = 1 << Layer;
                c.clearFlags = CameraClearFlags.SolidColor;
                c.backgroundColor = Color.black;
                c.farClipPlane = 1500f;
                c.allowHDR = false;
                c.allowMSAA = true;
                c.targetTexture = target;
                c.depth = depth;
                return c;
            }
            int w = Mathf.Clamp(Mathf.Min(Screen.width, Mathf.RoundToInt(Screen.height * Aspect)), 640, 2560), h = Mathf.RoundToInt(w / Aspect);
            // Drawn at up to twice the size and shrunk on the way to the screen: the game's pipeline has no other smoothing here.
            int big = Mathf.Min(w * 2, 3840);
            rt = new RenderTexture(big, Mathf.RoundToInt(big / Aspect), 24) { name = "Crash" };
            mirrorRt = new RenderTexture(1200, 368, 24) { name = "Crash Mirror" };
            glowA = new RenderTexture(w / 4, h / 4, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear) { name = "Crash Glow" };
            glowB = new RenderTexture(w / 4, h / 4, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear) { name = "Crash Glow B" };
            mirrorCam = Make("Crash Mirror Camera", -52f, mirrorRt);
            mirrorCam.nearClipPlane = 0.05f;
            mirrorCam.fieldOfView = 16f;
            cam = Make("Crash Camera", -51f, rt);
            set.Picture("mirror", mirrorRt);
            set.Glow("mirror", 0.6f, 0.6f, 0.62f);     // a dim old glass
        }

        // ------------------------------------------------------------------ small sums (the mock-up's own)

        static Vector3 Z(Vector3 p) => new Vector3(p.x, p.y, -p.z);
        static Quaternion C(Quaternion q) => new Quaternion(-q.x, -q.y, q.z, q.w);
        static Quaternion Turn(Vector3 axis, float radians) => Quaternion.AngleAxis(radians * Mathf.Rad2Deg, axis);
        static Quaternion Xyz(float x, float y, float z) => Turn(Vector3.right, x) * Turn(Vector3.up, y) * Turn(Vector3.forward, z);
        static Quaternion Yxz(float x, float y, float z) => Turn(Vector3.up, y) * Turn(Vector3.right, x) * Turn(Vector3.forward, z);
        static float S(float a, float b, float t) { t = Mathf.Clamp01((t - a) / (b - a)); return t * t * (3f - 2f * t); }
        static float Flash(float t, float at, float d) => t >= at && t < at + d ? 1f - (t - at) / d : 0f;
        static float Sparks(float t, float a, float b, float c) => Flash(t, Spark, a) + Flash(t, Spark2, b) + Flash(t, Spark3, c);
        static float Hash(double x, double y) { double s = Math.Sin(x * 127.1 + y * 311.7) * 43758.5453; return (float)(s - Math.Floor(s)); }
        static float Noise(float x, float y)
        {
            float i = Mathf.Floor(x), j = Mathf.Floor(y), u = S(0, 1, x - i), v = S(0, 1, y - j);
            return Mathf.Lerp(Mathf.Lerp(Hash(i, j), Hash(i + 1, j), u), Mathf.Lerp(Hash(i, j + 1), Hash(i + 1, j + 1), u), v);
        }

        /// <summary>Seconds since the barrier, slowed right down once the car is through it, until the outside view.</summary>
        static float Tau(float t)
        {
            float u = t - Hit;
            if (u < 0f) return u;
            if (t < Wide) return u < 0.10f ? u : 0.10f + (u - 0.10f) * 0.17f;
            return 0.5f + (t - Wide) * 0.56f;
        }

        // ---- where the driver looks: seconds of the game, up, left (radians), field of view ----
        static readonly Vector3 Eye = new Vector3(-0.37f, 1.2f, 0f);
        static Vector2 Toward(float x, float y, float z)
        {
            Vector3 d = new Vector3(x, y, z) - Eye;
            return new Vector2(Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude), Mathf.Atan2(-d.x, -d.z));
        }
        static readonly Vector2 Road = new Vector2(-0.115f, -0.03f), Glass = Toward(0f, 1.338f, -0.47f), Work = Toward(-0.045f, 0.825f, -0.42f);
        static readonly (float t, Vector2 a, float fov)[] Look =
        {
            (0f, Road, 53f), (1.05f, new Vector2(-0.11f, -0.01f), 52f),
            (1.42f, Work + new Vector2(0.03f, 0.05f), 36f), (2.75f, Work + new Vector2(0.02f, 0.03f), 33f), (3.1f, Road, 50f),
            // The glimpse: the eyes flick up and are gone again, never quite centred on the mirror.
            (Mirror, new Vector2(-0.11f, -0.02f), 50f), (Mirror + 0.27f, Vector2.Lerp(Road, Glass, 0.80f), 30f), (Mirror + 0.60f, Vector2.Lerp(Road, Glass, 0.83f), 29f), (Mirror + 0.88f, new Vector2(-0.09f, -0.05f), 48f),
            (8.1f - Cut, new Vector2(-0.05f, -0.10f), 44f), (Spark + 0.07f - Cut, new Vector2(-0.06f, -0.06f), 46f),
            (Spark + 0.40f - Cut, Work, 30f), (10.4f - Cut, Work + new Vector2(0.01f, 0f), 26f), (Alive - Cut, Work + new Vector2(-0.004f, 0.01f), 21f),
            (Moose + 0.06f - Cut, Work + new Vector2(-0.004f, 0.01f), 19.5f), (Moose + 0.21f - Cut, new Vector2(-0.03f, 0.012f), 33f),
            (Hit - Cut, new Vector2(-0.012f, 0f), 20f), (Hit + 0.25f - Cut, new Vector2(-0.16f, 0.03f), 48f),
            (Hit + 1.1f - Cut, new Vector2(-0.20f, -0.10f), 50f), (Wide - Cut, new Vector2(-0.33f, -0.10f), 54f),
        };
        static Vector3 Gaze(float t)
        {
            int i = 0;
            while (i < Look.Length - 2 && t >= Look[i + 1].t) i++;
            float k = S(Look[i].t, Look[i + 1].t, t);
            Vector2 a = Vector2.Lerp(Look[i].a, Look[i + 1].a, k);
            return new Vector3(a.x, a.y, Mathf.Lerp(Look[i].fov, Look[i + 1].fov, k));
        }

        // ------------------------------------------------------------------ the driver's body

        Vector3 At(string b) => Z(bones[b].position - StagePos);
        void TurnBone(string b, Quaternion q) { Transform t = bones[b]; t.rotation = C(q) * t.rotation; }
        void Aim(string b, string child, Vector3 d) => TurnBone(b, Quaternion.FromToRotation((At(child) - At(b)).normalized, d.normalized));

        void Reach(string s, Vector3 target, Vector3 pole)
        {
            string u = "upperarm_" + s, l = "lowerarm_" + s, h = "hand_" + s;
            Vector3 a = At(u), d = target - a;
            float l1 = Vector3.Distance(At(l), a), l2 = Vector3.Distance(At(h), At(l)), len = Mathf.Min(d.magnitude, (l1 + l2) * 0.998f);
            d.Normalize();
            float x = (l1 * l1 - l2 * l2 + len * len) / (2f * len), y = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - x * x));
            Vector3 side = (pole - d * Vector3.Dot(pole, d)).normalized;
            Aim(u, l, d * x + side * y);
            Aim(l, h, a + d * len - At(l));
        }

        static readonly string[] Fingers = { "index", "middle", "ring", "pinky" };

        /// <summary>Turn the hand so its fingers point along `f` with the index side toward `t`, and close it.</summary>
        void Hand(string s, Vector3 f, Vector3 t, Vector4 curl, float thumb)
        {
            string h = "hand_" + s;
            if (!bones.ContainsKey("middle_01_" + s) || !bones.ContainsKey("index_01_" + s) || !bones.ContainsKey("pinky_01_" + s)) return;
            Vector3 f0 = (At("middle_01_" + s) - At(h)).normalized, t0 = At("index_01_" + s) - At("pinky_01_" + s);
            t0 = (t0 - f0 * Vector3.Dot(t0, f0)).normalized;
            f.Normalize();
            t = (t - f * Vector3.Dot(t, f)).normalized;
            Quaternion Basis(Vector3 a, Vector3 b) => Quaternion.LookRotation(Vector3.Cross(a, b), b);
            TurnBone(h, Basis(f, t) * Quaternion.Inverse(Basis(f0, t0)));
            float sign = s == "r" ? -1f : 1f;
            Vector3 palm = Vector3.Cross(f, t) * sign, ax = Vector3.Cross(f, palm);
            for (int i = 0; i < 4; i++)
                for (int k = 1; k < 4; k++)
                    if (bones.ContainsKey($"{Fingers[i]}_0{k}_{s}")) TurnBone($"{Fingers[i]}_0{k}_{s}", Turn(ax, curl[i] * (k == 1 ? 0.8f : 1f)));
            for (int k = 1; k < 4; k++)
                if (bones.ContainsKey($"thumb_0{k}_{s}")) TurnBone($"thumb_0{k}_{s}", Turn(f, sign * thumb * (k == 1 ? 1f : 0.5f)) * Turn(ax, thumb * 0.5f));
        }

        /// <summary>1 while the eyes are on the mirror.</summary>
        static float Glance(float t) => S(Mirror, Mirror + 0.2f, t) * (1f - S(Mirror + 0.62f, Mirror + 0.85f, t));

        /// <summary>Pose the driver and the screwdriver, with the car at rest on the stage's origin.</summary>
        void Pose(float t, float m, Vector3 gaze)
        {
            float air = S(Hit + 0.05f, Hit + 1.6f, m);
            Quaternion wheelTurn = C(wheel.localRotation);     // its own tilt and the steering
            // The busy hand: small turns of the screwdriver, a flinch at every spark, still once it works.
            float twist = Mathf.Sin(t * 2.6f) * 0.9f * S(0f, 1f, t), up = 0.004f + 0.006f * Mathf.Max(0f, Mathf.Sin(t * 1.3f)), dx = 0f, dz = 0f;
            foreach (float s in new[] { Spark, Spark2, Spark3 })
            {
                float u = m - s;
                if (u <= 0f || u >= 0.9f) continue;
                float k = Mathf.Exp(-u * 5f) * S(0f, 0.05f, u);
                up += 0.06f * k; dx += 0.05f * k; dz += 0.06f * k;
            }
            if (m > Alive) { float k = S(Alive + 0.2f, Alive + 0.9f, m) * 0.05f; up += k; dx += k; dz += k; twist *= 1f - k * 20f; }
            Vector3 tip = C(dev.localRotation) * new Vector3(-0.05f, 0.036f, 0.036f) + Z(dev.localPosition) + new Vector3(dx, up, dz);
            Vector3 tilt = new Vector3(0.42f, 0.8f, 0.5f).normalized;
            Quaternion held = Quaternion.FromToRotation(Vector3.up, tilt) * Turn(Vector3.up, twist);
            driver.localPosition = Z(tip + tilt * 0.055f + new Vector3(-0.02f, 0.22f, 0.02f) * air);
            driver.localRotation = C(held * Turn(Vector3.forward, air * 1.4f));

            if (human == null) return;
            foreach (var (b, p, r) in rest) { b.localPosition = p; b.localRotation = r; }
            body.localPosition = Vector3.zero;
            Vector3 X = Vector3.right;
            TurnBone("pelvis", Turn(X, 0.16f));
            foreach (string s in new[] { "l", "r" })
            {
                Aim("thigh_" + s, "calf_" + s, new Vector3(s == "l" ? -0.1f : 0.1f, 0.02f, -1f));
                Aim("calf_" + s, "foot_" + s, new Vector3(0f, -0.8f, -0.55f));
            }
            TurnBone("neck_01", Turn(X, -0.2f));
            Vector3 head = At("Head");
            body.localPosition = Z(new Vector3(Eye.x - head.x, Eye.y - 0.075f - head.y, Eye.z + 0.13f - head.z));
            // The face the mirror catches: turned only part of the way to it.
            float glance = Glance(t);
            Vector3 face = Vector3.Lerp(new Vector3(gaze.x, gaze.y, 0f), new Vector3(0.20f, -0.92f, 0.04f), glance);
            TurnBone("Head", Yxz(face.x * 0.6f, face.y * 0.6f, face.z));

            // Left hand at ten o'clock on the wheel.
            Vector3 hub = Z(car.InverseTransformPoint(wheel.position));
            Vector3 ax = wheelTurn * Vector3.forward, rim = wheelTurn * new Vector3(-0.54f, 0.84f, 0f), along = wheelTurn * new Vector3(0.84f, 0.54f, 0f);
            Reach("l", wheelTurn * new Vector3(-0.10f, 0.155f, 0f) + hub + rim * 0.045f + ax * 0.062f + new Vector3(0f, -0.02f, 0f), new Vector3(-0.5f, -1f, 0.1f));
            Hand("l", -ax - rim * 0.35f + along * 0.1f, along, Vector4.one * 0.95f, 0.5f);
            // Right hand round the screwdriver, thrown open and up by the crash.
            Vector3 f = new Vector3(-0.7f, -0.12f, -0.6f);
            Reach("r", tip + tilt * 0.108f + new Vector3(0.075f, 0.03f, 0.075f) + new Vector3(0.05f, 0.16f, 0.10f) * air, new Vector3(0.8f, -1f, 0.35f));
            Hand("r", f, Turn(f.normalized, twist * 0.22f) * new Vector3(-0.4f, -0.25f, 0.6f), air > 0f ? new Vector4(0.35f, 0.4f, 0.45f, 0.5f) : new Vector4(0.44f, 0.58f, 0.76f, 0.85f), air > 0f ? 0.1f : 0.55f);
        }

        // ------------------------------------------------------------------ one frame

        /// <summary>The whole scene at `t` seconds. Nothing is carried from frame to frame, so a slow one loses nothing.</summary>
        void Frame(float t)
        {
            float m = t < CutAt ? t : t + Cut;      // the mock-up's clock
            if (m >= Black) { cam.enabled = mirrorCam.enabled = false; return; }
            bool wide = m >= Wide;
            float tau = m < Hit ? t - (Hit - Cut) : Tau(m), after = m - Hit;
            Vector3 gaze = Gaze(Mathf.Min(t, Wide - Cut));

            car.localPosition = Vector3.zero;
            car.localRotation = Quaternion.identity;
            wheel.localRotation = wheelRest * C(Turn(Vector3.forward, 0.05f * Mathf.Sin(t * 1.1f) + 0.02f * Mathf.Sin(t * 3.7f)));

            // The invention sits in its bracket until the crash, then drifts up.
            float drift = after > 0f && !wide ? after : 0f;
            dev.localPosition = Z(new Vector3(-0.03f + 0.02f * drift, 0.80f + 0.155f * drift * Mathf.Min(1f, drift * 1.3f), -0.42f - 0.05f * drift));
            dev.localRotation = C(Xyz(0.42f + 0.35f * drift, -0.12f + 0.3f * drift, -0.12f * drift));
            Pose(t, m, gaze);
            Invention(t, m);

            // The car: along the road, then off it.
            float x = 2f + 0.10f * Mathf.Sin(t * 0.8f), y = 0f, z = 2.5f - Speed * tau, rx = 0f, ry = 0.006f * Mathf.Sin(t * 0.9f), rz = 0f;
            if (tau >= 0f)
            {
                float k = Mathf.Max(0f, tau - 0.12f);
                z = 2.5f - 15.5f * tau;
                y = 1.6f * k - 4.9f * k * k;
                rx = tau < 0.12f ? tau * 0.5f : 0.06f - 1.15f * (1f - Mathf.Exp(-1.1f * k));
                rz = -0.16f * k - 0.05f * k * k;
                ry = 0.05f * k;
            }
            float shake = after < 0f ? (Noise(t * 19f, 3f) - 0.5f) * 0.006f + (Noise(t * 47f, 5f) - 0.5f) * 0.0025f : 0f;
            car.localPosition = Z(new Vector3(x, y + shake * 0.6f, z));
            car.localRotation = C(Yxz(rx, ry, rz));
            far.localPosition = new Vector3(0f, 0f, -Mathf.Max(0f, z));

            set["inn"].gameObject.SetActive(!wide);
            set["mirror"].gameObject.SetActive(!wide);
            set["ext"].gameObject.SetActive(wide);
            bonnet.gameObject.SetActive(!wide);
            label.gameObject.SetActive(!wide);
            driver.gameObject.SetActive(!wide);
            dev.gameObject.SetActive(!wide);
            if (human != null) body.gameObject.SetActive(!wide);
            foreach (Transform c in cones) c.gameObject.SetActive(wide);
            crack.gameObject.SetActive(after > 0f && !wide);

            Wreck(t, tau, after, wide);
            Lights(t, m, z, wide);
            Eyes(t, m, z, gaze, shake, wide);
        }

        Quaternion wheelRest = Quaternion.identity;

        void Invention(float t, float m)
        {
            // How brightly the tube burns: a sleepy pulse, a stutter while it is being fixed, then steady and strong.
            float g;
            if (m > Hit) g = 0.9f + 0.8f * Noise(t * 24f, 7f);
            else if (m < Spark) g = 0.62f + 0.14f * Mathf.Sin(t * 4f);
            else if (m < Alive) g = 0.40f + 0.35f * (Noise(t * 13f, 4f) > 0.45f ? 1f : 0f) * Noise(t * 31f, 2f) + 3.2f * Sparks(m, 0.35f, 0.22f, 0.3f);
            else g = Mathf.Lerp(0.4f, 1.55f, S(Alive, Alive + 0.7f, m));
            float b = 0.25f + g * 1.5f;
            set.Glow("tube", 0.1119f * b, 0.8879f * b, b);
            glow = 0.02f + g * 0.075f;
            bool works = m > Alive;
            set.Glow("led", works ? 0.1f : 2.4f, works ? 0.05f : 0.2f, 0.05f);
            set.Glow("led2", 0.1f, m > Alive + 0.25f ? 2.6f : 0.12f, 0.15f);
            float dial = works ? S(Alive + 0.1f, Alive + 0.9f, m) : Mathf.Clamp01(0.22f + 0.25f * Noise(t * 6f, 1f) + 0.5f * Sparks(m, 0.4f, 0.3f, 0.3f));
            needle.localRotation = C(Turn(Vector3.forward, Mathf.Lerp(0.95f, -0.75f, dial)));

            foreach (Flying s in sparks)
            {
                float u = m - s.at;
                bool on = u >= 0f && u < s.life;
                if (s.t.gameObject.activeSelf != on) s.t.gameObject.SetActive(on);
                if (!on) continue;
                float e = (1f - Mathf.Exp(-u * 3f)) / 3f;
                s.t.localPosition = Z(new Vector3(-0.052f, 0.10f - 1.6f * u * u, -0.02f) + s.v * e);
                s.t.localRotation = Quaternion.LookRotation(Z(s.v));
                s.t.localScale = new Vector3(0.0016f, 0.0016f, 0.013f) * (1f - u / s.life);
            }
            for (int i = 0; i < arcs.Length; i++)
            {
                float at = i < 4 ? Spark : i < 8 ? Spark2 : i < 12 ? Spark3 : 13.02f, d = (i < 4 ? 0.3f : i < 8 ? 0.18f : i < 12 ? 0.24f : 0.12f) * 0.4f;
                at += i % 4 * 0.045f;
                arcs[i].gameObject.SetActive(m >= at && m < at + d);
            }
        }

        float glow;

        void Wreck(float t, float tau, float after, bool wide)
        {
            float k = Mathf.Max(0f, tau), fall = -4.9f * k * k;
            if (after > 0f && !wide)
            {
                float e = after < 0.1f ? after : 0.1f + (after - 0.1f) * 0.22f;
                bonnet.localRotation = C(Xyz(e * 2.2f, 0f, e * 0.9f));
                bonnet.localPosition = Z(new Vector3(e * 0.8f, 0.3f * S(0f, 0.1f, e) + e * 6f, e * 1.5f));
            }
            label.localRotation = C(Xyz(0.06f * Mathf.Sin(t * 3f) + (after > 0f ? -1.2f * S(0f, 0.5f, after) : 0f), 0f, 0.05f * Mathf.Sin(t * 2.3f)));
            foreach (Flying s in shards)
            {
                bool on = after > 0f && !wide;
                if (s.t.gameObject.activeSelf != on) s.t.gameObject.SetActive(on);
                if (!on) continue;
                float e = after < 0.12f ? after : 0.12f + (after - 0.12f) * 0.13f;
                s.t.localPosition = Z(s.p + s.v * e);
                s.t.localRotation = C(Xyz(s.w.x * e * 3f + s.w.y, s.w.y * e * 2f, s.w.z * e * 3f));
            }
            foreach (Flying p in pieces)
            {
                p.t.localPosition = Z(p.p + p.v * k + new Vector3(0f, fall, 0f));
                p.t.localRotation = p.r * C(Xyz(p.w.x * k, p.w.y * k, p.w.z * k));
            }
            foreach (Flying d in dust)
            {
                if (d.t.gameObject.activeSelf != k > 0f) d.t.gameObject.SetActive(k > 0f);
                d.t.localScale = Vector3.one * d.size;
                d.t.localPosition = Z(d.p + d.v * k + new Vector3(0f, fall, 0f));
                d.t.localRotation = C(Xyz(k * d.v.x, k * 4f, 0f));
            }
        }

        readonly Vector4[] spotPos = new Vector4[2], spotDir = new Vector4[2], pointPos = new Vector4[2], pointCol = new Vector4[2];

        static Vector4 With(Vector3 v, float w) => new Vector4(v.x, v.y, v.z, w);

        void Lights(float t, float m, float z, bool wide)
        {
            // One headlight circuit fails after the barrier.
            float beam = m > Hit && !wide ? 110f * (Noise(t * 30f, 2f) > 0.3f ? 1f : 0.2f) : 210f;
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -0.6f : 0.6f;
                Vector3 from = car.TransformPoint(new Vector3(x, 0.7f, 2.55f)), to = car.TransformPoint(new Vector3(x * 1.5f, 0f, 26f));
                spotPos[i] = With(from, beam);
                spotDir[i] = With((to - from).normalized, 0f);
            }
            pointPos[0] = With(dev.TransformPoint(new Vector3(-0.052f, 0.09f, -0.02f)), 3f);
            pointCol[0] = wide ? Vector4.zero : new Vector4(0.1119f * glow, 0.8879f * glow, glow, 1.8f);
            pointPos[1] = With(car.TransformPoint(new Vector3(-0.1f, 1f, 0.45f)), 1.3f);
            pointCol[1] = wide ? Vector4.zero : new Vector4(0.035f, 0.058f, 0.10f, 2f) * 0.8f;
            pointCol[1].w = 2f;
            Shader.SetGlobalVectorArray("_CrSpotPos", spotPos);
            Shader.SetGlobalVectorArray("_CrSpotDir", spotDir);
            Shader.SetGlobalVectorArray("_CrPointPos", pointPos);
            Shader.SetGlobalVectorArray("_CrPointCol", pointCol);
            Shader.SetGlobalMatrix("_CrCarInv", car.worldToLocalMatrix);
            Shader.SetGlobalFloat("_CrBeam", wide ? 0.30f : 0.05f);

            // Signs and studs answer the headlights.
            float answer = Mathf.Clamp(Mathf.Pow(24f / Mathf.Max(7f, z + 1f), 1.15f), 0.03f, 2.1f) * (1f + 2.2f * Flash(m, Moose + 0.12f, 0.16f));
            if (wide) answer = 0.35f;
            set.Glow("refl", answer, answer, answer);
            set.Glow("reflR", wide ? 0.5f : 1.1f + 0.8f * answer, 0.12f, 0.06f);
            float toSign = z - (Speed * (Hit - 8.5f) + 2.5f), sign = toSign > 0f ? Mathf.Clamp(Mathf.Pow(26f / Mathf.Max(6f, toSign), 1.2f), 0.03f, 1.7f) : 0.05f;
            set.Glow("warn", sign, sign, sign);
        }

        Quaternion wasTurn;
        float wasFov;
        bool cutShot = true;

        void Eyes(float t, float m, float z, Vector3 gaze, float shake, bool wide)
        {
            Transform c = cam.transform;
            Quaternion turn;
            if (!wide)
            {
                Vector3 e = Eye + new Vector3(shake * 0.4f, shake, 0f);
                float px = gaze.x + shake * 0.9f, py = gaze.y + (Noise(t * 2.1f, 8f) - 0.5f) * 0.012f, roll = 0.008f * Mathf.Sin(t * 1.3f);
                if (m > Spark && m < Alive)
                {
                    float u = Sparks(m, 0.3f, 0.3f, 0.3f);
                    px += u * 0.06f * (Noise(t * 40f, 1f) - 0.5f);
                    py += u * 0.06f * (Noise(t * 40f, 6f) - 0.5f);
                    e.z += u * 0.02f;
                }
                float w = m - Hit;
                if (w > 0f)
                {
                    float k = Mathf.Exp(-w * 4.5f);
                    e.z -= 0.17f * S(0f, 0.05f, w) * Mathf.Exp(-w * 2.2f);
                    e.y += 0.03f * S(0f, 0.6f, w);
                    px += k * 0.20f * Mathf.Sin(w * 62f);
                    py += k * 0.13f * Mathf.Sin(w * 47f + 1f);
                    roll += k * 0.22f * Mathf.Sin(w * 38f);
                }
                cam.fieldOfView = gaze.z;
                cam.nearClipPlane = 0.03f;
                turn = C(Yxz(px, py, roll));
                c.localPosition = car.localPosition + car.localRotation * Z(e);
                c.localRotation = car.localRotation * turn;
            }
            else
            {
                float u = m - Wide;
                Vector3 p = new Vector3(33f - 0.7f * u, -9f - 1.9f * u, -37f - 0.6f * u), at = Z(car.localPosition);
                Vector3 look = new Vector3(Mathf.Lerp(0f, at.x, 0.85f), Mathf.Lerp(-5f, at.y, 0.80f) - 1.5f, Mathf.Lerp(-6f, at.z, 0.84f));
                cam.fieldOfView = Mathf.Lerp(33f, 29f, S(0f, 5f, u));
                cam.nearClipPlane = 0.5f;
                turn = Quaternion.LookRotation(Z(look - p)) * Turn(Vector3.forward, 0.02f + 0.01f * u);
                c.localPosition = Z(p);
                c.localRotation = turn;
            }
            sky.localPosition = c.localPosition;
            Shader.SetGlobalVector("_CrEye", With(c.position, wide ? 1.7f : 1.25f));

            // The mirror's own view, only while it can be seen.
            mirrorCam.enabled = !wide && (m < Spark + 0.6f || m > Moose) && m < Hit;
            if (mirrorCam.enabled)
            {
                Transform mc = mirrorCam.transform;
                Vector3 from = car.TransformPoint(new Vector3(0.02f, 1.345f, 0.47f)), to = car.TransformPoint(new Vector3(Eye.x + 0.012f + 0.75f * (1f - Glance(t)), Eye.y + 0.022f, -0.05f));   // at other times it shows the empty back seat
                mc.position = from;
                mc.rotation = Quaternion.LookRotation(to - from, car.up);
            }

            // Blur with the turn of the head and the narrowing of the eyes, against the last frame.
            if (cutShot || wide && !wasWide) { wasTurn = turn; wasFov = cam.fieldOfView; cutShot = false; }
            wasWide = wide;
            float now = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), was = Mathf.Tan(wasFov * 0.5f * Mathf.Deg2Rad);
            blur = Matrix4x4.Rotate(Quaternion.Inverse(wasTurn) * turn);
            half = new Vector4(now * Aspect, now, was * Aspect, was);
            wasTurn = turn;
            wasFov = cam.fieldOfView;
        }

        bool wasWide;
        Matrix4x4 blur = Matrix4x4.identity;
        Vector4 half = Vector4.one;

        int frames;
        float slowest;

        private void LateUpdate()
        {
            if (over) return;
            float t = T;
            if (t > 1f) { frames++; slowest = Mathf.Max(slowest, Time.unscaledDeltaTime); }
            Keyboard kb = Keyboard.current;
            bool skip = !recording && shotDir == null && kb != null && (kb.escapeKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame);
            if (skip || t >= Length)
            {
                over = true;
                Debug.Log("[WaterRoad] crash intro done" + (skip ? $" (skipped at {t:0.0} s)" : "") + (frames > 0 && !recording ? $", {frames / Mathf.Max(0.1f, t - 1f):0} fps, slowest frame {slowest * 1000f:0} ms" : ""));
                Unhush();
                current = null;     // the terminal takes the screen in this same frame
                Destroy(gameObject);
                onDone?.Invoke();
                return;
            }
            // The picture follows the sound if loading or a stall pulled them apart.
            if (!recording && sound != null && sound.isPlaying && Mathf.Abs(sound.time - t) > 0.12f) { start = Time.unscaledTime - sound.time; t = sound.time; }
            // The glow, from the last picture drawn.
            Graphics.Blit(rt, glowA, feed, 1);
            feed.SetVector("_Step", new Vector4(1f, 0f, 0f, 0f));
            Graphics.Blit(glowA, glowB, feed, 2);
            feed.SetVector("_Step", new Vector4(0f, 1f, 0f, 0f));
            Graphics.Blit(glowB, glowA, feed, 2);
            Frame(t);
            if (shotDir != null && shotIndex < ShotTimes.Length && t >= ShotTimes[shotIndex])
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(shotDir, $"crash-{shotIndex++:00}-{t:00.0}s.png"));
        }

        private void OnGUI()
        {
            if (over) return;
            GUI.depth = -1000;
            float SW = Screen.width, SH = Screen.height, t = T, m = t < CutAt ? t : t + Cut, s = SH / 1080f;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, SW, SH), plain);
            GUI.color = Color.white;
            if (Event.current.type == EventType.Repaint && m < Black)
            {
                float w = Mathf.Min(SW, SH * Aspect), h = w / Aspect, after = m - Hit;
                feed.SetTexture("_Glow", glowA);
                feed.SetMatrix("_Turn", blur);
                feed.SetVector("_Half", half);
                feed.SetFloat("_T", t);
                feed.SetFloat("_Edge", m > Spark && m < Moose + 0.08f ? Mathf.Lerp(0.6f, 0.92f, S(Spark, Moose, m)) : 0.55f);
                feed.SetFloat("_Flash", after >= 0f && after < 0.3f ? (after < 0.045f ? 0.95f : 0.75f * (1f - after / 0.3f)) : 0f);
                feed.SetFloat("_Black", Mathf.Max(1f - S(0f, 0.7f, t), S(Black - 1.7f, Black - 0.1f, m)));
                Graphics.DrawTexture(new Rect((SW - w) * 0.5f, (SH - h) * 0.5f, w, h), rt, feed, 0);
            }
            if (hint == null) hint = new GUIStyle { font = Resources.Load<Font>("Fonts/ChakraPetch-Medium"), alignment = TextAnchor.LowerRight };
            hint.fontSize = Mathf.RoundToInt(20 * s);
            hint.normal.textColor = new Color(1f, 1f, 1f, 0.28f);
            GUI.Label(new Rect(0, 0, SW - 24 * s, SH - 18 * s), "[ESC] SKIP", hint);
        }

        GUIStyle hint;

        float worldVolume = -1f;
        void Unhush() { if (worldVolume >= 0f) AudioListener.volume = worldVolume; worldVolume = -1f; }

        private void OnDestroy()
        {
            Unhush();
            if (current == this) current = null;
            if (stage != null) Destroy(stage);
            set?.Release();
            foreach (RenderTexture r in new[] { rt, mirrorRt, glowA, glowB }) if (r != null) { r.Release(); Destroy(r); }
            if (feed != null) Destroy(feed);
        }
    }
}
