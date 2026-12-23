using System;
using System.IO;
using System.Linq;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using WaterRoad.Cutscenes;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// Water Road > Build Cutscenes: turns an approved storyboard (Tools/storyboard/scenes/&lt;name&gt;/scene.json) into
    /// what the game plays: a Timeline (one Cinemachine clip per shot, as long as the storyboard says, and the
    /// lines) and a prefab with one CinemachineCamera per shot. The lengths and lines come from scene.json; the
    /// camera moves are the table for the scene here. Both assets are committed; run it again after a change to either.
    /// CLI: -executeMethod WaterRoad.EditorTools.CutsceneBuilder.Build
    /// </summary>
    public static class CutsceneBuilder
    {
        const string Dir = "Assets/WaterRoad/Resources/Cutscenes";

        [Serializable] sealed class Line { public string who = "", text = ""; }
        [Serializable] sealed class Shot { public string id = "", title = ""; public float seconds; public Line line = new Line(); }
        [Serializable] sealed class Board { public string title = "", approved = ""; public Shot[] shots = new Shot[0]; }

        struct Move
        {
            public int frame;
            public Vector3 from, to, lookFrom, lookTo, focus;
            public float lens, lensTo, roll, rollTo, fstop;
            public ShotCamera.Ease ease;
            public bool returns;
        }

        [MenuItem("Water Road/Build Cutscenes")]
        public static void Build()
        {
            Directory.CreateDirectory(Dir);
            Make<RaidScene>(RaidScene.Id, RaidMoves);
            Make<EstateScene>(EstateScene.Id, EstateMoves);
            AssetDatabase.SaveAssets();
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        /// <summary>The raid's cameras. East, north, height above the ground there; stage.py's numbers, with the brush
        /// 13.6 m further east (58 m from the stone in the game, 44 in the drawing).</summary>
        static Move RaidMoves(string shot)
        {
            float hx = RaidScene.Hide.x, hy = RaidScene.Hide.y;
            switch (shot)
            {
                case "s1": return new Move { from = V(RaidScene.RunFrom + 6.2f, .6f, 2.5f), to = V(RaidScene.RunTo + 6.2f, .6f, 2.5f), lookFrom = V(RaidScene.RunFrom - 17f, -1.2f, .5f), lookTo = V(RaidScene.RunTo - 17f, -1.2f, 0f), lens = 30, ease = ShotCamera.Ease.Out };
                case "s2": return new Move { from = V(hx + .5f, hy - 6.75f, 1.6f), to = V(hx + .5f, hy - 6.75f, 1.5f), lookFrom = V(hx + 2.7f, hy - 3.4f, 1.4f), lookTo = V(hx + 1.45f, hy - 3f, 1.25f), lens = 46, lensTo = 50, roll = 3, rollTo = -7, ease = ShotCamera.Ease.Whip, fstop = 4, focus = V(hx + 1.2f, hy - 3.2f, 1.3f) };
                case "s3": return new Move { from = V(hx, hy, 1.15f), to = V(hx - .5f, hy - .05f, 1.15f), lookFrom = V(3.5f, -.5f, 1.2f), lookTo = V(3f, -.5f, 1.2f), lens = 70, lensTo = 80, ease = ShotCamera.Ease.Linear, fstop = 2, focus = V(3f, 0, 1) };
                case "s4": return new Move { frame = 1, from = V(1.0f, -7.4f, 1.0f), to = V(1.0f, -7.4f, 1.0f), lookFrom = V(3.55f, -2.6f, .85f), lookTo = V(3.55f, -2.6f, .85f), lens = 40, fstop = 2.8f, focus = V(4.1f, -2.8f, .9f) };
                case "s5": return new Move { frame = 1, from = V(-.6f, -12.6f, .4f), to = V(-.6f, -12.6f, .95f), lookFrom = V(.4f, -8.4f, 1.15f), lookTo = V(.5f, -8.4f, 1.35f), lens = 26 };
                case "s6": return new Move { frame = 1, from = V(1.9f, -11.6f, 1.15f), to = V(2.9f, -11.5f, 1.2f), lookFrom = V(1.3f, -6.5f, 1.05f), lookTo = V(2.0f, -6.2f, 1.2f), lens = 33, lensTo = 32, fstop = 4, focus = V(1.7f, -6.7f, 1.1f) };
                case "s7": return new Move { from = V(hx - 2.7f, hy - .2f, 1.3f), to = V(hx - 2.6f, hy - .2f, 1.28f), lookFrom = V(hx, hy - .04f, 1.1f), lookTo = V(hx, hy - .04f, 1.08f), lens = 48, fstop = 2.8f, focus = V(hx, hy - .3f, 1.1f) };
                case "s8": return new Move { frame = 1, from = V(4.0f, -8.6f, 1.15f), to = V(3.6f, -7.8f, 1.35f), lookFrom = V(2.95f, -5.35f, 1.92f), lookTo = V(2.8f, -5.2f, 2.0f), lens = 38, lensTo = 44, ease = ShotCamera.Ease.Linear, fstop = 2.8f, focus = V(2.6f, -5.2f, 1.95f) };
                case "s9": return new Move { from = V(hx + 4.8f, hy - .7f, 2.15f), to = V(hx + 5.1f, hy - .7f, 2.2f), lookFrom = V(hx - 6f, hy + .2f, 0f), lookTo = V(hx - 6f, hy + .2f, 0f), lens = 30, returns = true };
            }
            throw new ArgumentException("no camera for shot " + shot);
        }

        /// <summary>The estate's cameras, on its plan turned over (x as on the plan, y the other way): stage.py's numbers.</summary>
        static Move EstateMoves(string shot)
        {
            Vector2 st = EstateScene.Stone, own = EstateScene.Own;
            switch (shot)
            {
                case "d1": return new Move { from = V(st.x - 2.15f, st.y + 1.6f, .8f), to = V(st.x - 1.9f, st.y + 1.35f, .85f), lookFrom = V(st.x + 1.75f, st.y - 1.9f, 1.8f), lookTo = V(st.x + 1.75f, st.y - 1.9f, 1.85f), lens = 20 };
                case "d2": return new Move { from = V(st.x - 1.9f, st.y + 1.35f, .85f), to = V(st.x - 1.9f, st.y + 1.35f, .85f), lookFrom = V(st.x + 1.75f, st.y - 1.9f, 1.85f), lookTo = V(st.x + 1.75f, st.y - 1.9f, 1.85f), lens = 20 };
                case "d3": return new Move { from = V(103f, -95f, 7.5f), to = V(102.2f, -100f, 7f), lookFrom = V(92.5f, -165f, 2f), lookTo = V(92.5f, -165f, 2f), lens = 42, ease = ShotCamera.Ease.Linear };
                case "d4": return new Move { from = V(200f, -258f, 50f), to = V(176f, -266f, 50f), lookFrom = V(88f, -128f, 0f), lookTo = V(80f, -128f, 0f), lens = 30, ease = ShotCamera.Ease.Linear };
                case "d5": return new Move { from = V(133f, -126f, 1.5f), to = V(133f, -126f, 7f), lookFrom = V(120f, -70f, 7f), lookTo = V(118f, -72f, 24f), lens = 20 };
                case "d6": return new Move { from = V(133.4f, -90f, 1.7f), to = V(132.6f, -80f, 1.7f), lookFrom = V(130f, -50f, 9f), lookTo = V(131f, -50f, 6.5f), lens = 22 };
                case "d7": return new Move { from = V(own.x - 1.3f, own.y - 4.3f, 2.4f), to = V(own.x - .8f, own.y - 2.9f, 1.7f), lookFrom = V(own.x + .1f, own.y - .6f, .62f), lookTo = V(own.x, own.y - .2f, .74f), lens = 38, fstop = 4, focus = V(own.x, own.y - .1f, .75f) };
                case "d8": return new Move { from = V(st.x - 3.9f, st.y + 2.2f, 1.6f), to = V(st.x - 3.9f, st.y + 2.2f, 1.6f), lookFrom = V(st.x + 3f, st.y - 2.6f, 2.7f), lookTo = V(st.x + 3f, st.y - 2.6f, 2.7f), lens = 21, returns = true };
            }
            throw new ArgumentException("no camera for shot " + shot);
        }

        static void Make<TStage>(string id, Func<string, Move> moves) where TStage : CutsceneStage
        {
            var board = JsonUtility.FromJson<Board>(File.ReadAllText($"Tools/storyboard/scenes/{id}/scene.json"));
            if (string.IsNullOrEmpty(board.approved)) throw new InvalidOperationException($"the storyboard {id} is not approved");

            string timelinePath = $"{Dir}/{id}.playable";
            AssetDatabase.DeleteAsset(timelinePath);
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            AssetDatabase.CreateAsset(timeline, timelinePath);
            timeline.editorSettings.frameRate = 30;

            var root = new GameObject(id);
            var director = root.AddComponent<PlayableDirector>();
            director.playOnAwake = false;
            director.timeUpdateMode = DirectorUpdateMode.Manual;
            director.extrapolationMode = DirectorWrapMode.Hold;
            director.playableAsset = timeline;
            var stage = root.AddComponent<TStage>();
            root.AddComponent<Cutscene>().Wire(director, stage);

            var cams = timeline.CreateTrack<CinemachineTrack>(null, "Shots");
            var lines = timeline.CreateTrack<SubtitleTrack>(null, "Lines");
            double at = 0;
            foreach (Shot s in board.shots)
            {
                var go = new GameObject($"{s.id} {s.title}");
                go.transform.SetParent(root.transform, false);
                var vcam = go.AddComponent<CinemachineCamera>();
                Move m = moves(s.id);
                var sc = go.AddComponent<ShotCamera>();
                sc.frame = m.frame; sc.from = m.from; sc.to = m.to; sc.lookFrom = m.lookFrom; sc.lookTo = m.lookTo;
                sc.lensFrom = m.lens; sc.lensTo = m.lensTo > 0 ? m.lensTo : m.lens; sc.rollFrom = m.roll; sc.rollTo = m.rollTo;
                sc.ease = m.ease; sc.fstop = m.fstop; sc.focus = m.focus; sc.returns = m.returns;

                TimelineClip clip = cams.CreateClip<CinemachineShot>();
                clip.start = at; clip.duration = s.seconds; clip.displayName = s.id;
                var shot = (CinemachineShot)clip.asset;
                shot.DisplayName = s.title;
                shot.VirtualCamera.exposedName = new PropertyName($"{id}.{s.id}");
                director.SetReferenceValue(shot.VirtualCamera.exposedName, vcam);

                if (!string.IsNullOrEmpty(s.line.text))
                {
                    TimelineClip say = lines.CreateClip<SubtitleClip>();
                    double lead = s.seconds > 3f ? 0.5 : 0.35;
                    say.start = at + lead; say.duration = s.seconds - lead - 0.1; say.displayName = s.line.who;
                    var sub = (SubtitleClip)say.asset;
                    sub.who = s.line.who; sub.text = s.line.text;
                }
                at += s.seconds;
            }
            foreach (TimelineClip c in cams.GetClips().Concat(lines.GetClips())) EditorUtility.SetDirty(c.asset);
            EditorUtility.SetDirty(timeline);
            AssetDatabase.SaveAssets();
            PrefabUtility.SaveAsPrefabAsset(root, $"{Dir}/{id}.prefab");
            UnityEngine.Object.DestroyImmediate(root);
            Debug.Log($"[WaterRoad] cutscene {id}: {board.shots.Length} shots, {at:F1} s");
        }
    }
}
