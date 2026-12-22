using System;
using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// The day and night (Bruce 12-15). One day is the ration day: a dawn every 2 real hours
    /// (GameServer.DawnSeconds), so the light comes up just as the stones put out their rations. About 62%
    /// of it is daylight (sunrise at 6:00 on the 24-hour face, sunset near 21:00), the rest night.
    /// The server's clock is the one that counts: it sends it with the player state and clients keep the
    /// offset (DayNight.Sync), so everyone's sky matches and a dev /time moves it for all.
    /// Atmosphere reads this for the sun, moon, sky, fog and ambient light.
    /// </summary>
    public static class DayNight
    {
        public const double DaySeconds = 7200;     // keep equal to GameServer.DawnSeconds
        public const float DayFrac = 0.62f;        // the share of the day the sun is up

        static double offset;

        /// <summary>Client: the server's clock arrived (seconds); keep the difference from ours.</summary>
        public static void Sync(double serverClock)
        {
            if (serverClock > 0) offset = serverClock - NowUnix();
        }

        static double NowUnix() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;

        /// <summary>The world clock in seconds (server: real time plus the dev shift; clients: synced).</summary>
        public static double Clock => NowUnix() + offset;

        /// <summary>Server: move the world clock (dev /time). Clients get it with the next state.</summary>
        public static void SetShift(double seconds) => offset = seconds;
        public static double Shift => offset;

        /// <summary>0 at dawn, through the day to DayFrac at sunset, the night, and back to 1.</summary>
        public static float Phase => PhaseAt(Clock);
        public static float PhaseAt(double clock) => (float)((((clock % DaySeconds) + DaySeconds) % DaySeconds) / DaySeconds);

        // ---- The waking sunrise (Bruce 12-20) ----
        // Every time you come into the world the server sets the clock to 7:00 (GameServer.MorningOnSpawn) and
        // tells the client (PlayerActions.TargetSunrise); the client's sky then starts in the dark at 4:00 and
        // races up to the real time in a few seconds: a "next day" feeling. Only the look lags (SkyPhase, Hour,
        // Daylight); Phase/IsNight, which the server's rules read, stay on the real clock.
        public const float SunriseFromHour = 4f, SunriseHold = 1.5f, SunriseSeconds = 11f;
        const double SunriseLag = (7f - SunriseFromHour) / 24.0 * DaySeconds;   // clock seconds the sky starts behind
        static float sunriseClock = -1f;     // seconds of the show played so far (-1: none)

        /// <summary>Client: start the sunrise show (held while the opening terminal plays).</summary>
        public static void BeginSunrise() => sunriseClock = 0f;

        /// <summary>Client: advance the show (Atmosphere calls this each frame).</summary>
        public static void TickSunrise(float dt, bool hold)
        {
            if (sunriseClock < 0f || hold) return;
            sunriseClock += dt;
            if (sunriseClock > SunriseHold + SunriseSeconds) sunriseClock = -1f;
        }

        public static bool SunriseShowing => sunriseClock >= 0f;

        /// <summary>Client: jump a playing sunrise to this share of the way up (the arrival flight starts it near dawn,
        /// so a new player flies down the river in the golden light and lands in the morning, Bruce 12-20).</summary>
        public static void SunriseAt(float share)
        {
            if (sunriseClock < 0f) return;
            sunriseClock = Mathf.Max(sunriseClock, SunriseHold + Mathf.Clamp01(share) * SunriseSeconds);
        }

        /// <summary>How far behind the real clock the sky is right now (seconds of clock).</summary>
        static double SkyLag
        {
            get
            {
                if (sunriseClock < 0f) return 0;
                float t = Mathf.Clamp01((sunriseClock - SunriseHold) / SunriseSeconds);
                // Slow out of the dark, quick through the dawn, easing into the morning.
                float e = t * t * t * (t * (6f * t - 15f) + 10f);
                return SunriseLag * (1f - e);
            }
        }

        // ---- A cutscene's own time of day (Cutscene/): only the look, only here ----
        static float held = -1f, releasedAt = -1f, releaseSeconds;

        /// <summary>Client: the sky stands at this phase, whatever the clock says, until ReleaseSky.</summary>
        public static void HoldSky(float phase) { held = phase; releasedAt = -1f; }

        /// <summary>Client: the sky goes back to the clock over this many seconds.</summary>
        public static void ReleaseSky(float seconds)
        {
            if (held < 0f || releasedAt >= 0f) return;
            releasedAt = Time.unscaledTime;
            releaseSeconds = Mathf.Max(0.01f, seconds);
        }

        /// <summary>The phase the sky shows: the real phase, unless the waking sunrise is playing or a cutscene holds it.</summary>
        public static float SkyPhase
        {
            get
            {
                float real = PhaseAt(Clock - SkyLag);
                if (held < 0f) return real;
                if (releasedAt < 0f) return held;
                float t = (Time.unscaledTime - releasedAt) / releaseSeconds;
                if (t >= 1f) { held = -1f; return real; }
                // The short way round the day.
                float d = Mathf.Repeat(real - held + 0.5f, 1f) - 0.5f;
                return Mathf.Repeat(held + d * t * t * (3f - 2f * t), 1f);
            }
        }

        /// <summary>The 24-hour face as the sky shows it: dawn is 6:00.</summary>
        public static float Hour => (6f + SkyPhase * 24f) % 24f;
        public static string HourText { get { float h = Hour; return $"{Mathf.FloorToInt(h):00}:{Mathf.FloorToInt((h % 1f) * 60f):00}"; } }

        /// <summary>The sun's height, -1..1: 0 on the horizon, 1 at noon, -1 at midnight.</summary>
        public static float SunHeight(float phase)
        {
            if (phase < DayFrac) return Mathf.Sin(Mathf.PI * phase / DayFrac);
            return -Mathf.Sin(Mathf.PI * (phase - DayFrac) / (1f - DayFrac));
        }

        /// <summary>How far across its arc the sun (by day) or the moon (by night) is, 0..1, east to west.</summary>
        public static float ArcAt(float phase) => phase < DayFrac ? phase / DayFrac : (phase - DayFrac) / (1f - DayFrac);

        /// <summary>0 deep night .. 1 full day, eased across dusk and dawn.</summary>
        public static float Daylight => Step(-0.12f, 0.2f, SunHeight(SkyPhase));

        public static bool IsNight => SunHeight(Phase) < -0.05f;

        /// <summary>A GLSL smoothstep (edges either way round).</summary>
        public static float Step(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }
    }
}
