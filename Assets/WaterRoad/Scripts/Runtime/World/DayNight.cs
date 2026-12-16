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

        /// <summary>The 24-hour face: dawn is 6:00.</summary>
        public static float Hour => (6f + Phase * 24f) % 24f;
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
        public static float Daylight => Step(-0.12f, 0.2f, SunHeight(Phase));

        public static bool IsNight => SunHeight(Phase) < -0.05f;

        /// <summary>A GLSL smoothstep (edges either way round).</summary>
        public static float Step(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }
    }
}
