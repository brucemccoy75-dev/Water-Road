using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace WaterRoad.Cutscenes
{
    /// <summary>One spoken line on a cutscene's Timeline: while the clip runs, the line stands at the foot of the picture.</summary>
    [Serializable]
    public sealed class SubtitleClip : PlayableAsset, ITimelineClipAsset
    {
        public string who;
        [TextArea] public string text;

        public ClipCaps clipCaps => ClipCaps.None;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var p = ScriptPlayable<Line>.Create(graph);
            p.GetBehaviour().clip = this;
            return p;
        }

        sealed class Line : PlayableBehaviour
        {
            public SubtitleClip clip;

            public override void ProcessFrame(Playable playable, FrameData info, object playerData)
            {
                if (info.weight > 0f && Cutscene.Current != null)
                    Cutscene.Current.Say(clip.who, clip.text, (float)playable.GetTime(), (float)playable.GetDuration());
            }
        }
    }
}
