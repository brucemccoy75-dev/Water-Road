using UnityEngine;

namespace WaterRoad.Cutscenes
{
    /// <summary>
    /// What a cutscene shows: the people, props, sounds and light of one scene, on the scene's prefab beside
    /// Cutscene. Cutscene owns the clock, cameras, bars, lines and skipping; the stage only has to put everything
    /// where it belongs at a given moment, and take all of it away again in Strike, whenever that comes.
    /// </summary>
    public abstract class CutsceneStage : MonoBehaviour
    {
        /// <summary>How many stops brighter (or darker) the scene is than the game at the same hour.</summary>
        public virtual float Exposure => 0f;

        /// <summary>Build the set. False: it can't be played here (nothing was changed).</summary>
        public abstract bool Build();

        /// <summary>This moment: the shot, seconds into it, its length, and the time since the last frame.</summary>
        public abstract void Tick(string shot, float s, float length, float dt);

        /// <summary>The camera is in place for this frame: anything that has to face it can.</summary>
        public virtual void Seen(Transform camera) { }

        /// <summary>Take everything away and give the world back. Called once, at the end, on a skip, or if the scene breaks off.</summary>
        public abstract void Strike();

        /// <summary>A point of the storyboard's stage (x east, y north, z metres above the ground or water there) in the world.</summary>
        public abstract Vector3 Point(int frame, Vector3 p);
    }
}
