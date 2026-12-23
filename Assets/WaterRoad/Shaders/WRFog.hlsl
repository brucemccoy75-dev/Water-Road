// Water Road's own fog (12-17, "Give the world depth"): aerial perspective instead of one flat wall.
// Clear near you, building slowly with distance, thicker low in the valley than up on the peaks,
// warm and bright toward the sun and cool away from it, and capped so far ridges stay as layered
// silhouettes. Over the open Sea at the west end a thicker haze keeps it without a far shore.
// The old close fog (under the canopy, under water, in the dungeon) blends in through _WRFog2.y.
// World/Atmosphere.cs sets every value each frame; all zero (the editor, map renders) means no fog.
#ifndef WR_FOG_INCLUDED
#define WR_FOG_INCLUDED

float4 _WRFog;        // x density per metre, y height falloff (m), z clear distance (m), w most it can cover
float4 _WRFog2;       // x close-fog density (exp squared), y close-fog blend, z Sea haze per metre, w valley floor height
half4 _WRFogWarm;     // toward the sun
half4 _WRFogCool;     // away from it
half4 _WRFogClose;    // the close fog's colour
float4 _WRFogSun;     // xyz: direction to the sun
float4 _WRLandmark;   // xy: where the Reborn's clock tower stands (x, z), z: its foot, w: how much haze it keeps (0 = none set)

float WR_RiverZ(float x) { return 400.0 + 60.0 * sin(x / 300.0) + 25.0 * sin(x / 97.0); }

// How much fog lies between the camera and a world point, and its colour.
float WR_FogAmount(float3 world, out half3 col)
{
    float3 dv = world - _WorldSpaceCameraPos;
    float d = max(length(dv), 1e-3);
    float ymid = (_WorldSpaceCameraPos.y + world.y) * 0.5;
    float hf = exp(-max(ymid - _WRFog2.w, 0.0) / max(_WRFog.y, 1.0));
    float aerial = (1.0 - exp(-max(d - _WRFog.z, 0.0) * _WRFog.x * (0.45 + 0.9 * hf))) * _WRFog.w;
    // The Sea (WorldLayout.Sea: full west of x 420, gone by 580, south of the river; and all water off the map there).
    float sea = (1.0 - smoothstep(420.0, 580.0, world.x)) * step(world.z, WR_RiverZ(world.x));
    sea = max(sea, (1.0 - smoothstep(500.0, 750.0, world.x)) * step(world.z, 0.0));
    // Seen from far up the valley, the whole west end (the wall across the river's mouth and the range
    // behind it) goes into the same sea mist, north of the river as well as south: no lit half-wall.
    float west = (1.0 - smoothstep(80.0, 260.0, world.x)) * smoothstep(600.0, 1000.0, d);
    sea = max(sea * 0.97, west) * step(4.0, world.y);   // not the dungeon, which lies under the map's edge there
    aerial = max(aerial, (1.0 - exp(-d * _WRFog2.z)) * sea);
    // The clock tower stands out of the haze above the treetops, so it can be steered by from the Waking Stone.
    if (_WRLandmark.w > 0.0)
    {
        float lm = (1.0 - smoothstep(14.0, 18.0, distance(world.xz, _WRLandmark.xy))) * smoothstep(12.0, 24.0, world.y - _WRLandmark.z);
        aerial *= lerp(1.0, _WRLandmark.w, lm);
    }
    float mie = saturate((dot(dv / d, _WRFogSun.xyz) + 0.2) / 1.2);
    mie *= mie * mie;
    half3 acol = lerp(_WRFogCool.rgb, _WRFogWarm.rgb, mie);
    float close = 1.0 - exp(-(d * _WRFog2.x) * (d * _WRFog2.x));
    col = lerp(acol, _WRFogClose.rgb, _WRFog2.y);
    return saturate(lerp(aerial, close, _WRFog2.y));
}

half3 WR_ApplyFog(half3 color, float3 world)
{
    half3 col;
    float f = WR_FogAmount(world, col);
    return lerp(color, col, f);
}

// For additive effects (light shafts): fade out with the fog instead of tinting.
half WR_FogFade(float3 world)
{
    half3 col;
    return 1.0 - WR_FogAmount(world, col);
}
#endif
