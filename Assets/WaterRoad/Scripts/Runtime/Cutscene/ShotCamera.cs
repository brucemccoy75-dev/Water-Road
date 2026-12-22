using Unity.Cinemachine;
using UnityEngine;

namespace WaterRoad.Cutscenes
{
    /// <summary>
    /// One shot's camera move, on the same object as its CinemachineCamera. The numbers are the storyboard's
    /// (Tools/storyboard/scenes/&lt;name&gt;/stage.py): metres on the scene's own stage, x east, y north, z above the
    /// ground (or the water) under that point, lens in mm on a 36 mm wide frame. The stage (CutsceneStage.Point)
    /// says where that is in the world. Cutscene calls Apply each frame of the shot.
    /// </summary>
    [RequireComponent(typeof(CinemachineCamera))]
    public sealed class ShotCamera : MonoBehaviour
    {
        public enum Ease { Linear, Smooth, Out, Whip }

        public int frame;                       // which of the stage's coordinate frames (0 = the scene's centre)
        public Vector3 from, to;                // where the camera is at the start and the end of the shot
        public Vector3 lookFrom, lookTo;        // what it looks at
        public float lensFrom = 35f, lensTo = 35f;
        public float rollFrom, rollTo;          // degrees
        public Ease ease = Ease.Smooth;
        public float fstop;                     // 0 = everything sharp
        public Vector3 focus;                   // sharp here (same coordinates); used when fstop > 0
        public bool returns;                    // glides from its pose into the player's own camera

        CinemachineCamera vcam;
        public CinemachineCamera Camera => vcam != null ? vcam : (vcam = GetComponent<CinemachineCamera>());

        public static float Curve(Ease e, float u)
        {
            u = Mathf.Clamp01(u);
            switch (e)
            {
                case Ease.Smooth: return u * u * (3f - 2f * u);
                case Ease.Out: return 1f - Mathf.Pow(1f - u, 1.6f);
                case Ease.Whip: { float w = Mathf.Clamp01((u - 0.12f) / 0.2f); return w * w * (3f - 2f * w); }
                default: return u;
            }
        }

        /// <summary>Set the Cinemachine camera for this moment. Returns how far off the sharp plane is, metres.</summary>
        public float Apply(CutsceneStage stage, float u, in Pose play, float playFov, float aspect, Vector2 clip)
        {
            float e = Curve(ease, u);
            Vector3 pos = Vector3.Lerp(stage.Point(frame, from), stage.Point(frame, to), e);
            Vector3 look = Vector3.Lerp(stage.Point(frame, lookFrom), stage.Point(frame, lookTo), e);
            Quaternion rot = Quaternion.LookRotation(look - pos, Vector3.up);
            float fov = FovOf(Mathf.Lerp(lensFrom, lensTo, e), aspect);
            float roll = Mathf.Lerp(rollFrom, rollTo, e);
            if (returns)
            {
                pos = Vector3.Lerp(pos, play.position, e);
                rot = Quaternion.Slerp(rot, play.rotation, e);
                fov = Mathf.Lerp(fov, playFov, e);
            }
            transform.SetPositionAndRotation(pos, rot);
            LensSettings l = Camera.Lens;
            l.FieldOfView = fov;
            l.Dutch = roll;
            l.NearClipPlane = clip.x;
            l.FarClipPlane = clip.y;
            Camera.Lens = l;
            return Vector3.Dot(stage.Point(frame, focus) - pos, rot * Vector3.forward);
        }

        /// <summary>The upright field of view that shows as much from side to side as this lens does on a 36 mm frame.</summary>
        public static float FovOf(float mm, float aspect) => 2f * Mathf.Atan(18f / Mathf.Max(1f, mm) / Mathf.Max(0.1f, aspect)) * Mathf.Rad2Deg;
    }
}
