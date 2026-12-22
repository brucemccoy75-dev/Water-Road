using UnityEngine.Timeline;

namespace WaterRoad.Cutscenes
{
    /// <summary>The spoken lines of a cutscene (SubtitleClip). Nothing to bind: they are drawn by Cutscene.</summary>
    [TrackClipType(typeof(SubtitleClip))]
    [TrackColor(0.95f, 0.8f, 0.45f)]
    public sealed class SubtitleTrack : TrackAsset { }
}
