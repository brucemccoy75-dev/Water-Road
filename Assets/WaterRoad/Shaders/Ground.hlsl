// Shared by the ground (Ground.shader) and the grass (Grass.shader), so grass and the ground under it
// drift through the same colours: cheap procedural noise, the large-scale "macro" colour drift
// (green, gold, ochre over 20 to 250 m) and the wind with gusts that roll across the valley.
#ifndef WATERROAD_GROUND_INCLUDED
#define WATERROAD_GROUND_INCLUDED

float WR_Hash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float WR_Noise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    float2 u = f * f * (3 - 2 * f);
    float a = WR_Hash(i), b = WR_Hash(i + float2(1, 0)), c = WR_Hash(i + float2(0, 1)), d = WR_Hash(i + float2(1, 1));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

float WR_Fbm(float2 p)
{
    return WR_Noise(p) * 0.55 + WR_Noise(p * 2.07 + 17.1) * 0.3 + WR_Noise(p * 4.13 + 41.7) * 0.15;
}

// The colour multiplier for living ground at a world xz: a 250 m drift between green and gold,
// a 40 m wobble, and ochre where it's driest. Grass uses the same call, so the two always match.
half3 WR_MacroTint(float2 xz)
{
    float big = WR_Fbm(xz / 250.0 + 3.7);
    float mid = WR_Fbm(xz / 40.0 + 11.3);
    half3 green = half3(0.86, 1.04, 0.80);
    half3 gold  = half3(1.10, 1.00, 0.78);
    half3 ochre = half3(1.08, 0.86, 0.66);
    half3 c = lerp(green, gold, smoothstep(0.35, 0.65, big));
    c = lerp(c, ochre, smoothstep(0.62, 0.8, mid) * 0.55);
    c *= 0.92 + mid * 0.16;
    return c;
}

// A softer version for dirt, litter and rock: only brightness, so nothing turns green.
half WR_MacroShade(float2 xz)
{
    return 0.9 + WR_Fbm(xz / 30.0 + 5.1) * 0.2;
}

// Wind at a world xz: a steady lean, a flutter, and gusts, bands of stronger wind that roll across
// the valley in the wind's direction. Returns the push in xz (metres for a blade tip 1 m up) and,
// in z, the gust strength 0..1 (the grass shader brightens a little under a gust, like real fields).
float4 _WR_Wind;   // xy = direction, z = strength multiplier (0 = use 1), w = gust speed (0 = use 1)

float3 WR_Wind(float2 xz, float strength, float speed)
{
    float2 dir = dot(_WR_Wind.xy, _WR_Wind.xy) > 0.001 ? normalize(_WR_Wind.xy) : float2(0.8, 0.6);
    float boost = _WR_Wind.z > 0 ? _WR_Wind.z : 1;
    float gustSpeed = (_WR_Wind.w > 0 ? _WR_Wind.w : 1) * speed;
    float t = _Time.y;
    float along = dot(xz, dir);
    float across = dot(xz, float2(-dir.y, dir.x));
    // Gusts: long soft bands moving downwind at about 6 m/s, broken up across the wind.
    float g = WR_Noise(float2(along * 0.035 - t * 0.21 * gustSpeed, across * 0.02));
    g = smoothstep(0.45, 0.85, g);
    float lean = 0.35 + 0.65 * g;
    float flutter = sin(t * 3.1 * speed + along * 0.9 + across * 0.4) * 0.12 + sin(t * 5.3 * speed + across * 1.7) * 0.06;
    float2 push = dir * (lean + flutter * (0.5 + g)) * strength * boost;
    return float3(push, g);
}

#endif
