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
            public Color top, horizon, bottom, sun, glow, ambSky, ambEq, ambGround, warm, cool;
            public float fog, aerial, sunI, pitch, yaw;
        }

        static readonly Profile Forest = new Profile
        {
            top = new Color32(0x5E, 0x8F, 0xBE, 255), horizon = new Color32(0xC6, 0xD0, 0xCC, 255), bottom = new Color32(0x9A, 0xA7, 0xA6, 255),
            sun = new Color32(0xFF, 0xDC, 0xB0, 255), glow = new Color32(0xFF, 0xCF, 0x8E, 255),
            ambSky = new Color(0.66f, 0.6f, 0.5f), ambEq = new Color(0.48f, 0.47f, 0.42f), ambGround = new Color(0.22f, 0.25f, 0.31f),
            warm = new Color32(0xF2, 0xD3, 0xA6, 255), cool = new Color32(0xB4, 0xC4, 0xC2, 255),
            fog = 0.0105f, aerial = 0.0019f,   // thicker haze (Bruce 12-20: "we see too far")
            sunI = 1.35f, pitch = 26f, yaw = -35f,
        };
        static readonly Profile Plains = new Profile
        {
            top = new Color32(0x4F, 0x87, 0xC4, 255), horizon = new Color32(0xC4, 0xD6, 0xDF, 255), bottom = new Color32(0x9C, 0xAE, 0xB8, 255),
            sun = new Color32(0xFF, 0xEC, 0xD2, 255), glow = new Color32(0xFF, 0xE2, 0xB0, 255),
            ambSky = new Color(0.62f, 0.66f, 0.7f), ambEq = new Color(0.52f, 0.52f, 0.48f), ambGround = new Color(0.24f, 0.27f, 0.33f),
            warm = new Color32(0xF4, 0xDD, 0xB4, 255), cool = new Color32(0xB2, 0xC4, 0xD0, 255),
            fog = 0.0075f, aerial = 0.0015f,
            sunI = 1.5f, pitch = 32f, yaw = -10f,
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

        // Water Road's own fog (Shaders/WRFog.hlsl, 12-17): aerial perspective, not one flat wall.
        static readonly int FogId = Shader.PropertyToID("_WRFog"), Fog2Id = Shader.PropertyToID("_WRFog2"),
            WarmId = Shader.PropertyToID("_WRFogWarm"), CoolId = Shader.PropertyToID("_WRFogCool"),
            CloseId = Shader.PropertyToID("_WRFogClose"), LandmarkId = Shader.PropertyToID("_WRLandmark"), FogSunId = Shader.PropertyToID("_WRFogSun"),
            SkyTopId = Shader.PropertyToID("_WRSkyTop"), SkyHorizonId = Shader.PropertyToID("_WRSkyHorizon"), SkyGlowId = Shader.PropertyToID("_WRSkyGlow");
        const float HazeHeight = 220f, ValleyFloor = 10f, ClearDay = 26f, ClearNight = 12f, MostDay = 0.9f, MostNight = 0.96f;
        const float SeaHazeDay = 0.0045f, SeaHazeNight = 0.008f;
        static readonly Color CanopyFog = new Color(0.36f, 0.43f, 0.37f), UnderwaterFog = new Color(0.14f, 0.28f, 0.29f);
        static readonly Color SunsetHaze = new Color(1f, 0.72f, 0.5f);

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

        /// <summary>How thick the distance haze is, 1 = as tuned (F10 dev panel slider, saved per machine).</summary>
        public static float HazeScale
        {
            get { if (hazeScale < 0f) hazeScale = PlayerPrefs.GetFloat("wr.haze", 1f); return hazeScale; }
            set { hazeScale = Mathf.Clamp(value, 0.2f, 3f); PlayerPrefs.SetFloat("wr.haze", hazeScale); }
        }
        static float hazeScale = -1f;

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
            DayNight.TickSunrise(Time.deltaTime, CrashIntro.Playing || TerminalIntro.Playing || PlayerCharacter.Local == null);   // the arrival flight plays it on (ArrivalFlight jumps it to dawn)
            float phase = DayNight.SkyPhase, h = DayNight.SunHeight(phase), arc = DayNight.ArcAt(phase);
            float day = DayNight.Step(-0.12f, 0.2f, h);
            float golden = (1f - DayNight.Step(0f, 0.55f, Mathf.Abs(h))) * DayNight.Step(-0.25f, 0.02f, h);   // near the horizon (a longer golden hour, 12-17)
            float sunUp = DayNight.Step(-0.02f, 0.25f, h), moonUp = DayNight.Step(0.02f, -0.25f, h);

            // Aerial haze: warm toward the sun, cool away from it, golden at sunrise and sunset, night-blue in the dark.
            Color warm = Color.Lerp(Color.Lerp(a.warm, b.warm, t), SunsetHaze, golden * 0.6f);
            Color cool = Color.Lerp(Color.Lerp(a.cool, b.cool, t), SunsetSky, golden * 0.25f);
            warm = Color.Lerp(NightFog, warm, day); cool = Color.Lerp(NightFog, cool, day);
            float aerial = Mathf.Lerp(a.aerial, b.aerial, t) * Mathf.Lerp(2.4f, 1f, day) * HazeScale;
            Color horizon = Color.Lerp(cool, warm, 0.35f);
            RenderSettings.fogColor = horizon;
            // URP's own Lit materials (few, close) keep Unity's fog: a thin exp-squared stand-in for the haze.
            RenderSettings.fogDensity = aerial * 1.4f;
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
            Color warmTint = new Color(1.1f, 0.92f, 0.8f);
            Color daySky = Color.Lerp(a.ambSky, b.ambSky, t), dayEq = Color.Lerp(a.ambEq, b.ambEq, t);
            RenderSettings.ambientSkyColor = Color.Lerp(NightAmbSky, Color.Lerp(daySky, daySky * warmTint, golden * 0.4f), day);
            RenderSettings.ambientEquatorColor = Color.Lerp(NightAmbEq, Color.Lerp(dayEq, dayEq * warmTint, golden * 0.4f), day);
            RenderSettings.ambientGroundColor = Color.Lerp(NightAmbGround, Color.Lerp(a.ambGround, b.ambGround, t), day);

            // The close fog: under the canopy (greener and nearer), under water (murky teal), in the dungeon
            // (DungeonMood's dark). It blends over the aerial haze.
            float c = ForestMood.Canopy;
            Color closeCol = CanopyFog; float closeDensity = Mathf.Lerp(a.fog, b.fog, t) * (1f + c * 0.6f), blend = c * 0.5f;
            if (c > 0.001f)
            {
                float dim = 1f - c * 0.4f;
                RenderSettings.ambientSkyColor *= dim;
                RenderSettings.ambientEquatorColor *= dim;
                if (sun != null) sun.intensity *= 1f - c * 0.25f;
            }
            closeCol = Color.Lerp(NightFog, closeCol, day * 0.85f + 0.15f);
            float below = DungeonMood.Below;
            if (below > 0f)
            {
                closeCol = Color.Lerp(closeCol, DungeonMood.Fog, below);
                closeDensity = Mathf.Lerp(closeDensity, DungeonMood.FogDensity, below);
                blend = Mathf.Max(blend, below);
            }
            if (PlayerMotor.CameraUnderwater)
            {
                closeCol = UnderwaterFog; closeDensity = 0.16f; blend = 1f;
            }
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, closeCol, blend);
            RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity, closeDensity, blend);
            Vector3 toSun = sun != null ? -sun.transform.forward : Vector3.up;
            Shader.SetGlobalVector(FogId, new Vector4(aerial, HazeHeight, Mathf.Lerp(ClearNight, ClearDay, day), Mathf.Lerp(MostNight, MostDay, day)));
            Shader.SetGlobalVector(Fog2Id, new Vector4(closeDensity, blend, Mathf.Lerp(SeaHazeNight, SeaHazeDay, day), ValleyFloor));
            Shader.SetGlobalVector(LandmarkId, new Vector4(EstateLayout.TowerAt.x, EstateLayout.TowerAt.y, WorldLayout.WaterLevel + 1.7f, 0.5f));
            Shader.SetGlobalColor(WarmId, warm.linear);
            Shader.SetGlobalColor(CoolId, cool.linear);
            Shader.SetGlobalColor(CloseId, closeCol.linear);
            Shader.SetGlobalVector(FogSunId, toSun);
            Color skyTop = Color.Lerp(NightTop, Color.Lerp(a.top, b.top, t), day);
            Color skyGlow = h >= 0f ? Color.Lerp(Color.Lerp(a.glow, b.glow, t), SunsetGlow, golden * 0.7f) : MoonGlow * moonUp;
            // The river reflects the sky's own colours (Shaders/River.shader, 12-17).
            Shader.SetGlobalColor(SkyTopId, skyTop.linear);
            Shader.SetGlobalColor(SkyHorizonId, RenderSettings.fogColor.linear);
            Shader.SetGlobalColor(SkyGlowId, skyGlow.linear);
            if (sky != null)
            {
                sky.SetColor("_Top", skyTop);
                sky.SetColor("_Horizon", RenderSettings.fogColor);
                sky.SetColor("_Bottom", Color.Lerp(NightBottom, Color.Lerp(a.bottom, b.bottom, t), day));
                sky.SetColor("_SunColor", skyGlow);
                if (sun != null) sky.SetVector("_SunDir", -sun.transform.forward);
                if (sky.HasProperty("_Stars")) sky.SetFloat("_Stars", Mathf.Clamp01(1f - day * 1.4f));
            }
            if (Camera.main != null) Camera.main.backgroundColor = RenderSettings.fogColor;
        }
    }
}
