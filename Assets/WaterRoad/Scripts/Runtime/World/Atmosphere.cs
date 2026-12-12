using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// One lighting and fog profile per biome, blended by where the local player stands:
    /// the Forest has a warm low sun and river fog, the Plains a high bright light, cool
    /// shadows and haze on the mountains. Client only; areas never set their own.
    /// </summary>
    public sealed class Atmosphere : MonoBehaviour
    {
        [SerializeField] private Light sun;

        static readonly Color ForestFog = new Color32(0xC9, 0xD2, 0xC2, 255);
        static readonly Color PlainsFog = new Color32(0xB9, 0xD0, 0xDC, 255);
        static readonly Color ForestSun = new Color32(0xF4, 0xD9, 0xA6, 255);
        static readonly Color PlainsSun = new Color32(0xF6, 0xF1, 0xE6, 255);

        private void Start()
        {
            if (sun == null) sun = FindAnyObjectByType<Light>();
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
        }

        private void LateUpdate()
        {
            if (NetworkBootstrap.IsHeadless) return;
            Vector3 p = PlayerCharacter.Local != null ? PlayerCharacter.Local.transform.position
                      : Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WorldLayout.ForestEnd - 120f, WorldLayout.ForestEnd + 120f, p.x));

            RenderSettings.fogColor = Color.Lerp(ForestFog, PlainsFog, t);
            RenderSettings.fogDensity = Mathf.Lerp(0.005f, 0.0028f, t);
            if (sun != null)
            {
                sun.color = Color.Lerp(ForestSun, PlainsSun, t);
                sun.intensity = Mathf.Lerp(1.15f, 1.45f, t);
                sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(24f, 56f, t), Mathf.Lerp(-35f, -10f, t), 0f);
            }
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.58f, 0.6f, 0.55f), new Color(0.55f, 0.65f, 0.75f), t);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.45f, 0.44f, 0.36f), new Color(0.5f, 0.5f, 0.46f), t);
            if (Camera.main != null) Camera.main.backgroundColor = RenderSettings.fogColor;
        }
    }
}
