using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// A blinking architect light (the mast in the south woods, the beacon on Watch Hill): two short
    /// flashes and a pause, the same rhythm everywhere, so from a distance it reads as made, not natural.
    /// Client only; on the server it does nothing.
    /// </summary>
    public sealed class Beacon : MonoBehaviour
    {
        public Light lamp;
        public Renderer glow;
        public Color color = new Color(0.37f, 0.89f, 0.88f);
        public float period = 2.6f;
        public float intensity = 6f;
        MaterialPropertyBlock block;

        private void Update()
        {
            if (NetworkBootstrap.IsHeadless) { enabled = false; return; }
            float t = Mathf.Repeat(Time.time + transform.position.x * 0.01f, period);
            float on = (t < 0.18f || (t > 0.42f && t < 0.6f)) ? 1f : 0.08f;
            if (lamp != null) lamp.intensity = intensity * on;
            if (glow != null)
            {
                block ??= new MaterialPropertyBlock();
                glow.GetPropertyBlock(block);
                block.SetColor("_EmissionColor", color * (0.4f + on * 5f));
                glow.SetPropertyBlock(block);
            }
        }
    }
}
