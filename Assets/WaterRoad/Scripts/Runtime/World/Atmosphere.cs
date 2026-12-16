using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// One lighting, sky and fog profile per biome, blended by where the local player stands:
    /// the Forest has a warm low sun and river fog, the Plains a higher bright light, cool
    /// shadows and haze on the mountains. The fog is the sky's horizon colour, so distant
    /// mountains sink into the sky instead of standing out against it. Client only.
    /// Day and night (Bruce 12-15): DayNight moves the sun across the sky, warms the light at sunrise and
    /// sunset, and at night gives the sky to a dim blue moon.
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

        // Night (Bruce 12-15, DayNight): moonlight, a deep blue sky and fog, ambient low but never black (the
        // Light slot's candle, torch and orb matter now). Gamma colours, like the dungeon's: 0.07 reads black.
        static readonly Color NightTop = new Color(0.035f, 0.05f, 0.11f), NightBottom = new Color(0.05f, 0.06f, 0.09f);
        static readonly Color NightFog = new Color(0.075f, 0.09f, 0.14f), MoonGlow = new Color(0.78f, 0.82f, 0.95f);
        static readonly Color NightAmbSky = new Color(0.30f, 0.34f, 0.48f), NightAmbEq = new Color(0.21f, 0.23f, 0.30f), NightAmbGround = new Color(0.10f, 0.11f, 0.14f);
        static readonly Color MoonLight = new Color(0.62f, 0.70f, 0.95f);
        const float MoonIntensity = 0.38f;
        // Sunrise and sunset: low orange sun, a warm horizon.
        static readonly Color SunsetSun = new Color(1f, 0.6f, 0.34f), SunsetSky = new Color(0.95f, 0.62f, 0.45f), SunsetGlow = new Color(1f, 0.55f, 0.3f);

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

            // The time of day (DayNight): the sun crosses from east to west and sets; the moon has the night.
            float phase = DayNight.Phase, h = DayNight.SunHeight(phase), arc = DayNight.ArcAt(phase);
            float day = DayNight.Step(-0.12f, 0.2f, h);
            float golden = (1f - DayNight.Step(0f, 0.4f, Mathf.Abs(h))) * DayNight.Step(-0.25f, 0.02f, h);   // near the horizon
            float sunUp = DayNight.Step(-0.02f, 0.25f, h), moonUp = DayNight.Step(0.02f, -0.25f, h);

            Color dayFog = Color.Lerp(Color.Lerp(a.horizon, b.horizon, t), SunsetSky, golden * 0.5f);
            RenderSettings.fogColor = Color.Lerp(NightFog, dayFog, day);
            RenderSettings.fogDensity = Mathf.Lerp(a.fog, b.fog, t) * Mathf.Lerp(1.25f, 1f, day);
            if (sun != null)
            {
                if (h >= 0f)
                {
                    // Low in the morning and evening, the biome's own height at noon; yaw -90 shines west (morning sun in the east).
                    float pitch = Mathf.Lerp(4f, Mathf.Lerp(a.pitch, b.pitch, t), h);
                    sun.color = Color.Lerp(Color.Lerp(a.sun, b.sun, t), SunsetSun, golden * 0.75f);
                    sun.intensity = Mathf.Lerp(a.sunI, b.sunI, t) * sunUp;
                    sun.transform.rotation = Quaternion.Euler(pitch, Mathf.Lerp(-90f, 90f, arc), 0f);
                }
                else
                {
                    sun.color = MoonLight;
                    sun.intensity = MoonIntensity * moonUp;
                    sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(10f, 46f, -h), Mathf.Lerp(-70f, 70f, arc), 0f);
                }
            }
            Color warm = new Color(1.1f, 0.92f, 0.8f);
            Color daySky = Color.Lerp(a.ambSky, b.ambSky, t), dayEq = Color.Lerp(a.ambEq, b.ambEq, t);
            RenderSettings.ambientSkyColor = Color.Lerp(NightAmbSky, Color.Lerp(daySky, daySky * warm, golden * 0.4f), day);
            RenderSettings.ambientEquatorColor = Color.Lerp(NightAmbEq, Color.Lerp(dayEq, dayEq * warm, golden * 0.4f), day);
            RenderSettings.ambientGroundColor = Color.Lerp(NightAmbGround, Color.Lerp(a.ambGround, b.ambGround, t), day);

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
                sky.SetColor("_Top", Color.Lerp(NightTop, Color.Lerp(a.top, b.top, t), day));
                sky.SetColor("_Horizon", RenderSettings.fogColor);
                sky.SetColor("_Bottom", Color.Lerp(NightBottom, Color.Lerp(a.bottom, b.bottom, t), day));
                sky.SetColor("_SunColor", h >= 0f ? Color.Lerp(Color.Lerp(a.glow, b.glow, t), SunsetGlow, golden * 0.7f) : MoonGlow * moonUp);
                if (sun != null) sky.SetVector("_SunDir", -sun.transform.forward);
                if (sky.HasProperty("_Stars")) sky.SetFloat("_Stars", Mathf.Clamp01(1f - day * 1.4f));
            }
            if (Camera.main != null) Camera.main.backgroundColor = RenderSettings.fogColor;
        }
    }
}
