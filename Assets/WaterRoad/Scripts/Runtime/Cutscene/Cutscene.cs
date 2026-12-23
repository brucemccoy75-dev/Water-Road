using System;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Timeline;
using WaterRoad.World;

namespace WaterRoad.Cutscenes
{
    /// <summary>
    /// Plays a storyboarded cutscene (Tools/storyboard/README.md) in the real world, client only. One prefab per
    /// scene in Resources/Cutscenes, built by Water Road > Build Cutscenes from the storyboard's scene.json:
    ///  - a PlayableDirector with the scene's Timeline: a Cinemachine track with one clip per shot, and the lines;
    ///  - one CinemachineCamera per shot with its move (ShotCamera);
    ///  - the scene's CutsceneStage (people, props, sounds, light).
    ///
    /// It runs from PlayerMotor.Director, after the follow camera has set the pose play will resume from, so there
    /// is one place a frame happens and the CinemachineBrain only exists while a scene plays. The HUD is hidden and
    /// the keys are off (Hud.IntroPlaying). Esc, a death, a lost player or a lost connection all end it the same
    /// way: Finish puts everything back and calls done. The server keeps the player safe meanwhile (GameServer.Scenes.cs).
    /// </summary>
    [DefaultExecutionOrder(5000)]
    public sealed class Cutscene : MonoBehaviour
    {
        public static Cutscene Current { get; private set; }
        public static bool Playing => Current != null;
        /// <summary>Tests: how many scenes this client has played to their end, skipped or not.</summary>
        public static int Finished { get; private set; }

        const float SkipFade = 0.25f, FadeIn = 0.35f, Outro = 0.6f;

        [SerializeField] PlayableDirector director;
        [SerializeField] CutsceneStage stage;

        struct Shot { public string id; public float from, length; public ShotCamera cam; }
        readonly List<Shot> shots = new List<Shot>();

        string id;
        Action<bool> onDone;
        float clock, length, skipAt = -1f, endedAt = -1f, lastFrame;
        PlayerCharacter me;
        Camera cam;
        float playFov;
        Vector2 playClip;
        Pose play;
        CinemachineBrain brain;
        Volume volume;
        DepthOfField dof;
        bool hudWasHidden, recording;
        string who, line;
        float lineAlpha;
        Font font;

        public float Seconds => clock;
        public string ShotId { get; private set; } = "";
        /// <summary>For the story record (Dev/StoryRecord.cs): how long this shot lasts, and the line on the picture now (null: none).</summary>
        public float ShotLength { get; private set; }
        public string SpokenBy => who;
        public string Spoken => line;

        /// <summary>Play Resources/Cutscenes/&lt;id&gt;. done(skipped) is called when the player has control again.
        /// False: it can't be played here and nothing has changed.</summary>
        public static bool Play(string id, Action<bool> done)
        {
            if (NetworkBootstrap.IsHeadless || Playing || Hud.IntroPlaying) return false;
            if (PlayerCharacter.Local == null || PlayerCharacter.Local.Vitals.Dead.Value || Camera.main == null) return false;
            // A test bot whose script doesn't expect a scene (waitscene, skipscene) is told the moment in words, as before scenes.
            string script = Arg("-script");
            if (script != null && !script.Contains("scene")) return false;
            var prefab = Resources.Load<GameObject>("Cutscenes/" + id);
            if (prefab == null) { Debug.LogWarning($"[WaterRoad] no cutscene {id}"); return false; }
            var go = Instantiate(prefab);
            go.name = "Cutscene " + id;
            var c = go.GetComponent<Cutscene>();
            c.id = id;
            bool ok = false;
            try { ok = c.Begin(); }
            catch (Exception e) { Debug.LogException(e); }
            if (!ok)
            {
                Debug.LogWarning($"[WaterRoad] cutscene {id} can't play here");
                c.PutBack();
                Destroy(go);
                return false;
            }
            c.onDone = done;
            return true;
        }

        /// <summary>End the scene now: a quick fade, then exactly the state it would have ended in.</summary>
        public static void Skip()
        {
            if (Current != null && Current.skipAt < 0f) Current.skipAt = 0f;
        }

        bool Begin()
        {
            me = PlayerCharacter.Local;
            cam = Camera.main;
            playFov = cam.fieldOfView;
            playClip = new Vector2(cam.nearClipPlane, cam.farClipPlane);
            play = new Pose(cam.transform.position, cam.transform.rotation);
            if (!stage.Build()) return false;

            var timeline = (TimelineAsset)director.playableAsset;
            length = (float)timeline.duration;
            brain = cam.gameObject.AddComponent<CinemachineBrain>();
            brain.UpdateMethod = CinemachineBrain.UpdateMethods.ManualUpdate;
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
            foreach (TrackAsset track in timeline.GetOutputTracks())
            {
                if (!(track is CinemachineTrack)) continue;
                director.SetGenericBinding(track, brain);
                foreach (TimelineClip c in track.GetClips())
                {
                    var v = ((CinemachineShot)c.asset).VirtualCamera.Resolve(director);
                    shots.Add(new Shot { id = c.displayName, from = (float)c.start, length = (float)c.duration, cam = v.GetComponent<ShotCamera>() });
                }
            }
            if (shots.Count == 0) return false;
            shots.Sort((a, b) => a.from.CompareTo(b.from));
            director.RebuildGraph();

            BuildVolume();
            font = Resources.Load<Font>("Fonts/NunitoSans-Medium");
            hudWasHidden = Hud.Hidden;
            Hud.Hidden = true;
            Hud.CloseWindows();
            string video = Arg("-scenevideo");
            if (video != null && !IntroRecorder.Active) { recording = true; IntroRecorder.Begin(video); }
            lastFrame = Time.unscaledTime;
            Current = this;
            PlayerMotor.Director = Direct;
            Debug.Log($"[WaterRoad] cutscene {id} starts: {shots.Count} shots, {length:F1} s");
            return true;
        }

        static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        void BuildVolume()
        {
            var go = new GameObject("Cutscene Volume");
            go.transform.SetParent(transform, false);
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 80;
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.profile = p;
            ColorAdjustments grade = p.Add<ColorAdjustments>();
            grade.postExposure.Override(stage.Exposure);
            Vignette v = p.Add<Vignette>();
            v.intensity.Override(0.28f);
            v.smoothness.Override(0.5f);
            dof = p.Add<DepthOfField>();
            dof.mode.Override(DepthOfFieldMode.Bokeh);
            dof.active = false;
        }

        // ------------------------------------------------------------------ the frame

        /// <summary>PlayerMotor calls this in LateUpdate, after the follow camera.</summary>
        void Direct(Transform camera)
        {
            if (Current != this) return;
            play = new Pose(camera.position, camera.rotation);
            lastFrame = Time.unscaledTime;
            // A long frame (the first one, a loading hitch) must not eat a shot.
            float dt = Mathf.Min(HoloBody.Step, 0.1f);
            if (skipAt >= 0f) skipAt += dt;
            if (skipAt > SkipFade) { Finish(true); return; }
            try { Frame(dt); }
            catch (Exception e) { Debug.LogException(e); Finish(true); return; }
            clock += dt;
            if (clock >= length) Finish(false);
        }

        void Frame(float dt)
        {
            line = null;
            director.time = Mathf.Min(clock, length - 0.001f);
            director.Evaluate();
            Shot s = shots[0];
            foreach (Shot x in shots) if (clock >= x.from) s = x;
            if (s.id != ShotId) { ShotId = s.id; ShotLength = s.length; Debug.Log($"[WaterRoad] cutscene {id} shot {s.id} at {clock:F2}"); }
            float at = clock - s.from;
            stage.Tick(s.id, at, s.length, dt);
            float sharp = s.cam.Apply(stage, at / s.length, play, playFov, cam.aspect, playClip);
            brain.ManualUpdate();
            stage.Seen(cam.transform);
            volume.weight = Mathf.Clamp01((length - clock) / 1.5f);   // the look of it goes as the camera comes home
            dof.active = s.cam.fstop > 0f;
            if (dof.active)
            {
                dof.focusDistance.Override(Mathf.Max(0.3f, sharp));
                dof.aperture.Override(s.cam.fstop);
                dof.focalLength.Override(Mathf.Lerp(s.cam.lensFrom, s.cam.lensTo, at / s.length));
            }
        }

        /// <summary>A line of dialogue for this frame (SubtitleClip).</summary>
        public void Say(string speaker, string text, float at, float seconds)
        {
            who = speaker;
            line = text;
            lineAlpha = Mathf.Clamp01(at / 0.15f) * Mathf.Clamp01((seconds - at) / 0.2f);
        }

        private void Update()
        {
            if (Current != this)
            {
                if (endedAt >= 0f && Time.unscaledTime - endedAt > Outro + 0.5f) Destroy(gameObject);
                return;
            }
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) Skip();
            // The body is gone, dead, or its camera has stopped running: never leave anyone watching a frozen picture.
            if (me == null || PlayerCharacter.Local != me || me.Vitals.Dead.Value || cam == null || Time.unscaledTime - lastFrame > 2f)
            {
                Debug.Log($"[WaterRoad] cutscene {id} broke off at {clock:F1} s");
                Finish(true);
            }
        }

        // ------------------------------------------------------------------ the end

        void Finish(bool skipped)
        {
            if (Current != this) return;
            PutBack();
            endedAt = Time.unscaledTime;
            fadeFrom = skipped && skipAt >= 0f;
            Finished++;
            Debug.Log($"[WaterRoad] cutscene {id} {(skipped ? "skipped" : "done")} at {clock:F1} s");
            Action<bool> done = onDone;
            onDone = null;
            done?.Invoke(skipped);
        }

        bool fadeFrom, back;

        void PutBack()
        {
            if (back) return;
            back = true;
            if (Current == this) Current = null;
            if (PlayerMotor.Director == Direct) PlayerMotor.Director = null;
            if (stage != null) { try { stage.Strike(); } catch (Exception e) { Debug.LogException(e); } }
            if (director != null) director.Stop();
            if (brain != null) DestroyImmediate(brain);
            if (cam != null)
            {
                cam.fieldOfView = playFov;
                cam.nearClipPlane = playClip.x;
                cam.farClipPlane = playClip.y;
                cam.transform.SetPositionAndRotation(play.position, play.rotation);
            }
            if (volume != null) Destroy(volume.gameObject);
            if (length > 0f) Hud.Hidden = hudWasHidden;
            if (recording) Invoke(nameof(StopRecording), 1f);
        }

        void StopRecording() { recording = false; IntroRecorder.Stop(); }

        private void OnDestroy()
        {
            PutBack();
            if (recording) StopRecording();
        }

        // ------------------------------------------------------------------ bars, lines, fades

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            GUI.depth = -900;
            float W = Screen.width, H = Screen.height;
            if (Current != this)
            {
                float left = 1f - (Time.unscaledTime - endedAt) / Outro;
                if (fadeFrom && endedAt >= 0f && left > 0f) Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, left));
                return;
            }
            // The bars are in from the first frame and slide away as the camera glides home.
            float bars = H * 0.1f * Mathf.SmoothStep(0f, 1f, (length - clock) / 0.9f);
            Fill(new Rect(0, 0, W, bars), Color.black);
            Fill(new Rect(0, H - bars, W, bars), Color.black);
            if (line != null) DrawLine(W, H);
            float black = Mathf.Max(1f - clock / FadeIn, skipAt >= 0f ? skipAt / SkipFade : 0f);
            if (black > 0f) Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, Mathf.Clamp01(black)));
        }

        void DrawLine(float W, float H)
        {
            int size = Mathf.Max(11, Mathf.RoundToInt(H * 0.03f));
            var body = new GUIStyle { font = font, fontSize = size, alignment = TextAnchor.LowerCenter, wordWrap = true };
            var name = new GUIStyle(body) { fontSize = Mathf.RoundToInt(size * 0.72f), fontStyle = FontStyle.Bold };
            float w = W * 0.7f, x = (W - w) / 2f, foot = H * 0.885f;
            float h = body.CalcHeight(new GUIContent(line), w);
            Words(new Rect(x, foot - h - size * 1.15f, w, size), who, name, new Color(1f, 0.82f, 0.48f, lineAlpha));
            Words(new Rect(x, foot - h, w, h), line, body, new Color(0.957f, 0.918f, 0.847f, lineAlpha));
        }

        static void Words(Rect r, string text, GUIStyle st, Color c)
        {
            st.normal.textColor = new Color(0, 0, 0, c.a * 0.85f);
            foreach (Vector2 d in new[] { new Vector2(1.5f, 1.5f), new Vector2(-1.5f, 1.5f), new Vector2(1.5f, -1.5f), new Vector2(-1.5f, -1.5f) })
                GUI.Label(new Rect(r.x + d.x, r.y + d.y, r.width, r.height), text, st);
            st.normal.textColor = c;
            GUI.Label(r, text, st);
        }

        static void Fill(Rect r, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

#if UNITY_EDITOR
        /// <summary>The builder wires the prefab.</summary>
        public void Wire(PlayableDirector d, CutsceneStage s) { director = d; stage = s; }
#endif
    }
}
