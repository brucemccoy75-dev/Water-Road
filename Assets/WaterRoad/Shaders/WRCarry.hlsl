// Carried lights (12-17, "Make light sources light the ground"): the candle, torch or orb in the Light
// slot throws a pool of light round its carrier, like a torch held up. Not a Unity point light: its
// inverse-square falloff lit the top of your head and almost nothing on the ground. Here the pool is
// shaped on purpose: full brightness out to about a third of its reach, then a soft edge, and nothing
// on a body near the flame is ever brighter than the ground in the middle of the pool.
// World/CarriedLights.cs sends the eight nearest the camera each frame; none means no light.
#ifndef WR_CARRY_INCLUDED
#define WR_CARRY_INCLUDED

float4 _WRCarryPos[8];   // xyz: the flame, w: reach (m)
float4 _WRCarryCol[8];   // rgb: colour x brightness (linear)
float _WRCarryCount;

half3 WR_CarryLight(float3 world, float3 n)
{
    half3 sum = 0;
    for (int i = 0; i < 8; i++)
    {
        if (i >= (int)_WRCarryCount) break;
        float3 d = _WRCarryPos[i].xyz - world;
        float reach = max(_WRCarryPos[i].w, 0.1);
        // A little flattened: the pool spreads over the ground more than it climbs the trunks.
        float dist = length(float3(d.x, d.y * 1.25, d.z));
        // Full strength out to half the reach, then a soft edge: a useful circle, not a glow.
        float f = saturate((1.0 - dist / reach) * 2.0);
        f = f * f * (3.0 - 2.0 * f);
        // Right by the flame (the carrier's own head and shoulders) it dims, so the body never outshines
        // the ground it is lighting. The ground under the flame is ~2 m off (flattened) and gets it all.
        f *= lerp(0.3, 1.0, smoothstep(0.4, 1.6, dist));
        // Wrapped facing, so grass blades, trunks and the far side of a face still catch some.
        half facing = saturate(dot(n, d * rsqrt(max(dot(d, d), 1e-4))) * 0.6 + 0.4);
        sum += _WRCarryCol[i].rgb * (f * facing);
    }
    return sum;
}

#endif
