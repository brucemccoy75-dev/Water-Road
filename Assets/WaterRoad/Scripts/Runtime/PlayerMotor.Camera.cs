using UnityEngine;
using WaterRoad.World;

namespace WaterRoad
{
    /// <summary>
    /// Keeping the player in view (Bruce 12-14) in dense woods and tight dungeons:
    /// - Walls, cliffs and the ground pull the camera in at once, and it eases back out when the
    ///   way clears, so it never pops (most noticeable in the dungeon's corridors).
    /// - Trees, bushes, posts and small props do not move the camera: they fade out with a
    ///   screen-door dither while they stand between you and the camera, and fill back in after
    ///   (World/CameraFade.cs, the _DitherFade switch in Shaders/Stylized.shader).
    /// - Under the water the view goes murky teal (Atmosphere reads CameraUnderwater).
    /// </summary>
    public sealed partial class PlayerMotor
    {
        const float CameraRadius = 0.25f, CameraMin = 0.7f, CameraEaseOut = 2.5f;
        float camDist = -1f;
        /// <summary>Tests: how far behind the player the camera sits now.</summary>
        public float CameraDistanceNow => camDist;
        readonly RaycastHit[] camHits = new RaycastHit[24];

        float OccludedDistance(Vector3 pivot, Vector3 back, float want)
        {
            float target = want;
            int n = Physics.SphereCastNonAlloc(pivot, CameraRadius, back, camHits, want, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = camHits[i];
                if (h.collider == null || h.distance <= 0f) continue;
                if (h.transform == transform || h.transform.IsChildOf(transform)) continue;
                if (!CameraFade.Blocks(h.collider)) continue;
                target = Mathf.Min(target, Mathf.Max(CameraMin, h.distance - 0.15f));
            }
            float dt = Time.deltaTime;
            if (camDist < 0f || target < camDist) camDist = target;   // in at once: never show the inside of a wall
            else camDist = Mathf.MoveTowards(camDist, target, dt * (CameraEaseOut + (target - camDist) * 1.5f));
            return camDist;
        }

        void AfterCamera(Vector3 pivot)
        {
            if (cam == null) return;
            CameraFade.Tick(cam.position, pivot, transform);
            Underwater(cam.position);
        }

        /// <summary>The camera is below the water's surface (Atmosphere makes the fog murky teal).</summary>
        public static bool CameraUnderwater { get; private set; }

        static void Underwater(Vector3 camPos) =>
            CameraUnderwater = camPos.y < WorldLayout.WaterLevel - 0.05f && Water.Depth(camPos) > 0.3f;
    }
}
