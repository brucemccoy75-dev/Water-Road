using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>The still room's things, hanging where they were when somebody stopped them. They turn so slowly that you
    /// only see it when you look away and back.</summary>
    public sealed class HouseStill : MonoBehaviour
    {
        private void Update()
        {
            if (NetworkBootstrap.IsHeadless) { enabled = false; return; }
            Camera cam = Camera.main;
            if (cam == null || (cam.transform.position - transform.position).sqrMagnitude > 40f * 40f) return;
            float t = Time.deltaTime;
            for (int i = 0; i < transform.childCount; i++)
                transform.GetChild(i).Rotate(new Vector3(0.6f * ((i * 7) % 5 - 2), 1.4f * ((i * 3) % 4 - 1.5f), 0.5f * ((i * 5) % 3 - 1)) * t, Space.World);
        }
    }
}
