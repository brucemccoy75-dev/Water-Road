// The river's shape and current for shaders (12-17, "Make the river water look great"): shared by
// River.shader (flow, rapids, rock wakes) and Ground.shader (wet banks, caustics). World/Water.cs holds
// the same numbers for the game and World/RiverLook.cs hands them over as globals at start-up.
// Every global left at zero (the editor before play, map renders) means: no water effects on the ground,
// and a calm river.
#ifndef WR_WATER_INCLUDED
#define WR_WATER_INCLUDED

float4 _WRWater;          // x water level, y 1 once set (overworld), z the river mouth's x (its current ends there), w channel half width
float4 _WRWater2;         // x downstream current m/s, y how much of it the ripples show, z quality (1 high, 0 low)
float4 _WRRapids[4];      // x start, y end, z strength 0..1, w metres it builds up over from its upstream (+x) end
float _WRRapidCount;
float4 _WRRocks[24];      // x, z, radius, unused
float _WRRockCount;
float4 _WRLedges[4];      // x, drop (m), half length (m) of the slope: water on the +x side is lower
float _WRLedgeCount;
half4 _WRSkyTop, _WRSkyHorizon, _WRSkyGlow;   // the sky's own colours (Atmosphere), for reflections

float WR_SStep(float a, float b, float x) { float t = saturate((x - a) / (b - a)); return t * t * (3.0 - 2.0 * t); }

// The river's middle line and its slope (WorldLayout.RiverZ).
float WR_RiverMid(float x) { return 400.0 + 60.0 * sin(x / 300.0) + 25.0 * sin(x / 97.0); }
float WR_RiverSlope(float x) { return 0.2 * cos(x / 300.0) + (25.0 / 97.0) * cos(x / 97.0); }

// The water's height at x (Water.SurfaceY): the level, stepped down at each ledge.
float WR_SurfaceY(float x)
{
    float y = _WRWater.x;
    [loop] for (int i = 0; i < 4; i++)
    {
        if (i >= (int)_WRLedgeCount) break;
        y -= _WRLedges[i].y * WR_SStep(_WRLedges[i].x - _WRLedges[i].z, _WRLedges[i].x + _WRLedges[i].z, x);
    }
    return y;
}

// How steeply the surface falls at x (m per m).
float WR_Steep(float x) { return abs(WR_SurfaceY(x - 0.5) - WR_SurfaceY(x + 0.5)); }

// 0..1: how hard the water runs here beyond the plain current (the rapids list).
float WR_Rapid(float x)
{
    float r = 0.0;
    [loop] for (int i = 0; i < 4; i++)
    {
        if (i >= (int)_WRRapidCount) break;
        float4 q = _WRRapids[i];
        float k = q.z * WR_SStep(q.x, q.x + 30.0, x) * (1.0 - WR_SStep(q.y - max(q.w, 0.02), q.y + 0.01, x));
        r = max(r, k);
    }
    return r;
}

// Distance across the channel from its middle, and how much of the channel's current runs here (1 in
// the middle, easing off to the banks; Water.Current's own curve).
float WR_Channel(float2 p, out float across)
{
    across = p.y - WR_RiverMid(p.x);
    float a = abs(across);
    float k = 1.0 - WR_SStep(5.0, _WRWater.w, a);
    // Past the channel the water slows to nothing within a few metres (the Sea, the bank shallows).
    float live = 1.0 - WR_SStep(_WRWater.w, _WRWater.w + 10.0, a);
    float onMap = WR_SStep(_WRWater.z, _WRWater.z + 90.0, p.x) * step(p.x, 2000.0);
    return (0.35 + 0.65 * k) * live * onMap;
}

// The current at p (xz) in m/s as the eye should see it: downstream along the river's line, faster in
// rapids and on steep water, bending round the rocks (flow round a cylinder).
float2 WR_Flow(float2 p, out float speed, out float rapid)
{
    float across;
    float c = WR_Channel(p, across);
    float2 t = -normalize(float2(1.0, WR_RiverSlope(p.x)));   // toward the west and the sea (12-24)
    rapid = WR_Rapid(p.x) * c;
    float s = _WRWater2.x * _WRWater2.y * c * (1.0 + rapid * 1.2 + WR_Steep(p.x) * 7.0);
    float2 v = t * s;
    if (rapid > 0.001)
    {
        [loop] for (int i = 0; i < 24; i++)
        {
            if (i >= (int)_WRRockCount) break;
            float2 r = p - _WRRocks[i].xy;
            float R = _WRRocks[i].z * 1.05, dd = max(length(r), 0.001);
            if (dd < R * 5.0)
            {
                float2 n = r / dd;
                float k2 = R * R / (dd * dd);
                float2 vv = v - k2 * (2.0 * dot(v, n) * n - v);
                v = dd < R ? float2(0, 0) : lerp(vv, v, WR_SStep(R * 3.0, R * 5.0, dd));
            }
        }
    }
    speed = length(v);
    return v;
}
#endif
