using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>One floor's lamps and candles: only the ones near you burn. Nothing hides a light behind a wall from the
    /// renderer, and a floor of the house has eighty.</summary>
    public sealed class HouseLights : MonoBehaviour
    {
        const float Reach = 34f;
        Light[] lights;
        float next;

        private void Start()
        {
            if (NetworkBootstrap.IsHeadless) { gameObject.SetActive(false); return; }
            lights = GetComponentsInChildren<Light>(true);
        }

        private void Update()
        {
            if (Time.time < next || lights == null) return;
            next = Time.time + 0.4f;
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 p = cam.transform.position;
            foreach (Light l in lights)
                if (l != null) l.enabled = (l.transform.position - p).sqrMagnitude < (Reach + l.range) * (Reach + l.range) && Mathf.Abs(l.transform.position.y - p.y) < 20f;
        }
    }
}
