using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// One lighting, sky and fog profile per biome, blended by where the local player stands:
    /// the Forest has a warm low sun and river fog, the Plains a higher bright light, cool
    /// shadows and haze on the mountains. The fog is the sky's horizon colour, so distant
    /// mountains sink into the sky instead of standing out against it. Client only.
    /// </summary>
    public sealed class Atmosphere : MonoBehaviour
    {
        [SerializeField] private Light sun;

        struct Profile
        {
            public Color top, horizon, bottom, sun, glow, ambSky, ambEq, ambGround;
            public float fog, sunI, pitch, yaw;
        }

        static readonly Profile Forest = new Profile
        {
            top = new Color32(0x5E, 0x8F, 0xBE, 255), horizon = new Color32(0xC6, 0xD0, 0xCC, 255), bottom = new Color32(0x9A, 0xA7, 0xA6, 255),
            sun = new Color32(0xFF, 0xDC, 0xB0, 255), glow = new Color32(0xFF, 0xCF, 0x8E, 255),
            ambSky = new Color(0.66f, 0.6f, 0.5f), ambEq = new Color(0.48f, 0.47f, 0.42f), ambGround = new Color(0.22f, 0.25f, 0.31f),
            fog = 0.0105f, sunI = 1.35f, pitch = 34f, yaw = -35f,
        };
        static readonly Profile Plains = new Profile
        {
            top = new Color32(0x4F, 0x87, 0xC4, 255), horizon = new Color32(0xC4, 0xD6, 0xDF, 255), bottom = new Color32(0x9C, 0xAE, 0xB8, 255),
            sun = new Color32(0xFF, 0xEC, 0xD2, 255), glow = new Color32(0xFF, 0xE2, 0xB0, 255),
            ambSky = new Color(0.62f, 0.66f, 0.7f), ambEq = new Color(0.52f, 0.52f, 0.48f), ambGround = new Color(0.24f, 0.27f, 0.33f),
            fog = 0.0075f, sunI = 1.5f, pitch = 48f, yaw = -10f,
        };

        Material sky;
        float open = -1f;

        private void Start()
        {
            if (sun == null) sun = FindAnyObjectByType<Light>();
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            if (!NetworkBootstrap.IsHeadless && RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_Top"))
            {
                sky = new Material(RenderSettings.skybox);   // a copy, so play never edits the asset
                RenderSettings.skybox = sky;
            }
        }

        private void LateUpdate()
        {
            if (NetworkBootstrap.IsHeadless) return;
            Vector3 p = PlayerCharacter.Local != null ? PlayerCharacter.Local.transform.position
                      : Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            // Across the transition band: how open it is where you stand (the ragged tree line, not a
            // straight x), eased over a couple of seconds so the light never jumps.
            float target = Wilds.Openness(p.x, p.z);
            open = open < 0f ? target : Mathf.Lerp(open, target, 1f - Mathf.Exp(-Time.deltaTime * 0.8f));
            float t = Mathf.SmoothStep(0f, 1f, open);
            Profile a = Forest, b = Plains;

            RenderSettings.fogColor = Color.Lerp(a.horizon, b.horizon, t);
            RenderSettings.fogDensity = Mathf.Lerp(a.fog, b.fog, t);
            if (sun != null)
            {
                sun.color = Color.Lerp(a.sun, b.sun, t);
                sun.intensity = Mathf.Lerp(a.sunI, b.sunI, t);
                sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(a.pitch, b.pitch, t), Mathf.Lerp(a.yaw, b.yaw, t), 0f);
            }
            RenderSettings.ambientSkyColor = Color.Lerp(a.ambSky, b.ambSky, t);
            RenderSettings.ambientEquatorColor = Color.Lerp(a.ambEq, b.ambEq, t);
            RenderSettings.ambientGroundColor = Color.Lerp(a.ambGround, b.ambGround, t);

            // Under the canopy: greener, closer fog and less light from the sky (ForestMood smooths it).
            float c = ForestMood.Canopy;
            if (c > 0.001f)
            {
                RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, new Color(0.36f, 0.43f, 0.37f), c * 0.55f);
                RenderSettings.fogDensity *= 1f + c * 0.6f;
                float dim = 1f - c * 0.4f;
                RenderSettings.ambientSkyColor *= dim;
                RenderSettings.ambientEquatorColor *= dim;
                if (sun != null) sun.intensity *= 1f - c * 0.25f;
            }
            // Under the water (PlayerMotor.Camera.cs): close, murky teal.
            if (PlayerMotor.CameraUnderwater)
            {
                RenderSettings.fogColor = new Color(0.14f, 0.28f, 0.29f);
                RenderSettings.fogDensity = 0.16f;
            }
            if (sky != null)
            {
                sky.SetColor("_Top", Color.Lerp(a.top, b.top, t));
                sky.SetColor("_Horizon", RenderSettings.fogColor);
                sky.SetColor("_Bottom", Color.Lerp(a.bottom, b.bottom, t));
                sky.SetColor("_SunColor", Color.Lerp(a.glow, b.glow, t));
                if (sun != null) sky.SetVector("_SunDir", -sun.transform.forward);
            }
            if (Camera.main != null) Camera.main.backgroundColor = RenderSettings.fogColor;
        }
    }
}
