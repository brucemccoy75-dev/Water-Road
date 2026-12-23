// Water Road's ground: a terrain shader that blends instead of stitching. It reads the terrain's own
// paint (control) maps, six layers, and for each pixel:
//  - reads the paint through a small two-scale wobble (about 1 m and 0.3 m), so layer borders fray into
//    tufts and bays instead of following the 1 m paint grid;
//  - blends layers by height (alpha of each texture: grass clumps, pebbles, slab joints), tightly, so
//    grass grows between stones and earth shows between clumps instead of the two cross-fading;
//  - lights a normal map per layer (rg = normal, b = cavity AO), so stones and joints catch the sun;
//  - darkens a damp rim where living ground meets bare ground;
//  - maps rock from the side on slopes (triplanar), so it never stretches down hills;
//  - breaks tiling by blending each texture with a rotated, rescaled copy of itself in noise patches;
//  - tints living layers with the large-scale colour drift shared with the grass (Ground.hlsl);
//  - fades detail and relief to each layer's average colour with distance, so far ground never repeats.
// Biome knobs (GroundProfile): cavity tint, per-layer sheen, sparkle; all off or mild for the temperate valley.
// Lighting matches Stylized.shader (sun + shadows + light cookie for cloud shadows, SH ambient, SSAO,
// extra lights, fog). Built for a terrain with Draw Instanced off; one pass for up to 6 layers.
Shader "WaterRoad/Ground"
{
    Properties
    {
        [NoScaleOffset] _Ctrl0 ("Control 0 (layers 0-3)", 2D) = "red" {}
        [NoScaleOffset] _Ctrl1 ("Control 1 (layers 4-7)", 2D) = "black" {}
        [NoScaleOffset] _L0 ("Layer 0 (alpha = height)", 2D) = "grey" {}
        [NoScaleOffset] _L1 ("Layer 1", 2D) = "grey" {}
        [NoScaleOffset] _L2 ("Layer 2", 2D) = "grey" {}
        [NoScaleOffset] _L3 ("Layer 3", 2D) = "grey" {}
        [NoScaleOffset] _L4 ("Layer 4", 2D) = "grey" {}
        [NoScaleOffset] _L5 ("Layer 5", 2D) = "grey" {}
        [NoScaleOffset] _N0 ("Relief 0 (rg normal, b AO)", 2D) = "bump" {}
        [NoScaleOffset] _N1 ("Relief 1", 2D) = "bump" {}
        [NoScaleOffset] _N2 ("Relief 2", 2D) = "bump" {}
        [NoScaleOffset] _N3 ("Relief 3", 2D) = "bump" {}
        [NoScaleOffset] _N4 ("Relief 4", 2D) = "bump" {}
        [NoScaleOffset] _N5 ("Relief 5", 2D) = "bump" {}
        _TileA ("Tile size m, layers 0-3", Vector) = (8, 8, 8, 8)
        _TileB ("Tile size m, layers 4-5", Vector) = (8, 8, 8, 8)
        _LiveA ("Takes the colour drift, layers 0-3 (0..1)", Vector) = (1, 0.3, 1, 0.3)
        _LiveB ("Takes the colour drift, layers 4-5 (0..1)", Vector) = (0, 1, 0, 0)
        _Avg0 ("Average colour 0", Color) = (0.5, 0.5, 0.5, 1)
        _Avg1 ("Average colour 1", Color) = (0.5, 0.5, 0.5, 1)
        _Avg2 ("Average colour 2", Color) = (0.5, 0.5, 0.5, 1)
        _Avg3 ("Average colour 3", Color) = (0.5, 0.5, 0.5, 1)
        _Avg4 ("Average colour 4", Color) = (0.5, 0.5, 0.5, 1)
        _Avg5 ("Average colour 5", Color) = (0.5, 0.5, 0.5, 1)
        _HeightBlend ("Height blend strength", Range(0, 2)) = 0.9
        _HeightDepth ("Height blend softness", Range(0.02, 1)) = 0.22
        _FarStart ("Fade to flat colour from (m)", Float) = 45
        _FarEnd ("Fully flat colour at (m)", Float) = 140
        _TextureStrength ("Texture contrast", Range(0, 1.5)) = 0.75
        _TerrainSize ("Terrain size (x, z metres)", Vector) = (2000, 800, 0, 0)
        _Fray ("Paint edge fray (m)", Range(0, 2)) = 0.65
        _NormalStrength ("Relief strength", Range(0, 2)) = 1
        _RimDark ("Damp rim darkening", Range(0, 0.5)) = 0.18
        _RimWidth ("Damp rim sharpness", Range(1, 6)) = 2.4
        _CavityTint ("Cavity ambient tint", Color) = (1, 1, 1, 1)
        _SheenA ("Sheen, layers 0-3", Vector) = (0, 0, 0, 0)
        _SheenB ("Sheen, layers 4-5", Vector) = (0, 0, 0, 0)
        _SheenPower ("Sheen tightness", Float) = 40
        _Sparkle ("Sparkle on bright layers", Range(0, 4)) = 0
        _Strata ("Rock bands: x from, x full, band height m, strength", Vector) = (0, 0, 6, 0)
        _StrataA ("Band colour A", Color) = (0.66, 0.38, 0.23, 1)
        _StrataB ("Band colour B", Color) = (0.73, 0.48, 0.30, 1)
        _StrataC ("Band colour C", Color) = (0.79, 0.63, 0.44, 1)
        _StrataD ("Band colour D", Color) = (0.58, 0.34, 0.23, 1)
        _StrataE ("Band colour E", Color) = (0.75, 0.56, 0.41, 1)
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Ground.hlsl"

    CBUFFER_START(UnityPerMaterial)
    float4 _TileA, _TileB, _LiveA, _LiveB;
    half4 _Avg0, _Avg1, _Avg2, _Avg3, _Avg4, _Avg5;
    half _HeightBlend, _HeightDepth, _FarStart, _FarEnd, _TextureStrength;
    float4 _TerrainSize;
    half _Fray, _NormalStrength, _RimDark, _RimWidth;
    half4 _CavityTint, _SheenA, _SheenB;
    half _SheenPower, _Sparkle;
    float4 _Strata;
    half4 _StrataA, _StrataB, _StrataC, _StrataD, _StrataE;
    CBUFFER_END
    // Extra ambient, linear, set globally by World/DungeonMood (the estate's grounds, night sight).
    half3 _WRAmbientAdd;

    TEXTURE2D(_Ctrl0); SAMPLER(sampler_Ctrl0);
    TEXTURE2D(_Ctrl1);
    TEXTURE2D(_L0); SAMPLER(sampler_L0);
    TEXTURE2D(_L1); TEXTURE2D(_L2); TEXTURE2D(_L3); TEXTURE2D(_L4); TEXTURE2D(_L5);
    TEXTURE2D(_N0); TEXTURE2D(_N1); TEXTURE2D(_N2); TEXTURE2D(_N3); TEXTURE2D(_N4); TEXTURE2D(_N5);
    ENDHLSL

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry-100" "RenderPipeline"="UniversalPipeline" "TerrainCompatible"="True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "WRFog.hlsl"
            #include "WRCarry.hlsl"
            #include "WRWater.hlsl"

            struct A { float4 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct V
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float fog : TEXCOORD3;
            };

            V vert(A a)
            {
                V v = (V)0;
                v.world = TransformObjectToWorld(a.pos.xyz);
                v.normal = TransformObjectToWorldNormal(a.normal);
                v.pos = TransformWorldToHClip(v.world);
                v.uv = a.uv;
                v.fog = ComputeFogFactor(v.pos.z);
                return v;
            }

            // One layer: the texture blended with a rotated, rescaled copy in noise patches (anti-tiling).
            // The relief map takes the same two reads; its normal is rotated back for the turned copy.
            void Layer(TEXTURE2D_PARAM(tex, smp), TEXTURE2D_PARAM(rel, smp2), float2 xz, float tile, float mixer,
                       out half4 col, out half3 rlf)
            {
                float2 uv = xz / tile;
                float2 uv2 = float2(uv.x * 0.799 - uv.y * 0.602, uv.x * 0.602 + uv.y * 0.799) * 0.71 + 0.37;
                col = lerp(SAMPLE_TEXTURE2D(tex, smp, uv), SAMPLE_TEXTURE2D(tex, smp, uv2), mixer);
                half3 ra = SAMPLE_TEXTURE2D(rel, smp, uv).rgb;
                half3 rb = SAMPLE_TEXTURE2D(rel, smp, uv2).rgb;
                half2 na = ra.rg * 2 - 1, nb = rb.rg * 2 - 1;
                // uv2 is uv turned by +37 degrees, so a slope read there points 37 degrees off: turn it back.
                nb = half2(nb.x * 0.799 + nb.y * 0.602, -nb.x * 0.602 + nb.y * 0.799);
                rlf = half3(lerp(na, nb, mixer), lerp(ra.b, rb.b, mixer));
            }

            half4 frag(V v) : SV_Target
            {
                float2 xz = v.world.xz;
                // Fray: read the paint a little off to the side, by two scales of noise, so borders break up.
                float2 fray = float2(WR_Noise(xz / 1.4 + 3.1) + WR_Noise(xz / 0.35 + 9.7) * 0.34,
                                     WR_Noise(xz / 1.4 + 17.3) + WR_Noise(xz / 0.35 + 23.9) * 0.34) - 0.67;
                float2 cuv = v.uv + fray * (_Fray * 2) / max(_TerrainSize.xy, 1);
                half4 c0 = SAMPLE_TEXTURE2D(_Ctrl0, sampler_Ctrl0, cuv);
                half4 c1 = SAMPLE_TEXTURE2D(_Ctrl1, sampler_Ctrl0, cuv);
                half w[6] = { c0.r, c0.g, c0.b, c0.a, c1.r, c1.g };

                float dist = distance(GetCameraPositionWS(), v.world);
                half far = smoothstep(_FarStart, _FarEnd, dist);
                float mixer = smoothstep(0.3, 0.7, WR_Noise(xz / 11.0 + 7.3));
                half4 t[6]; half3 r[6];
                Layer(TEXTURE2D_ARGS(_L0, sampler_L0), TEXTURE2D_ARGS(_N0, sampler_L0), xz, _TileA.x, mixer, t[0], r[0]);
                Layer(TEXTURE2D_ARGS(_L1, sampler_L0), TEXTURE2D_ARGS(_N1, sampler_L0), xz, _TileA.y, mixer, t[1], r[1]);
                Layer(TEXTURE2D_ARGS(_L2, sampler_L0), TEXTURE2D_ARGS(_N2, sampler_L0), xz, _TileA.z, mixer, t[2], r[2]);
                Layer(TEXTURE2D_ARGS(_L3, sampler_L0), TEXTURE2D_ARGS(_N3, sampler_L0), xz, _TileA.w, mixer, t[3], r[3]);
                Layer(TEXTURE2D_ARGS(_L4, sampler_L0), TEXTURE2D_ARGS(_N4, sampler_L0), xz, _TileB.x, mixer, t[4], r[4]);
                Layer(TEXTURE2D_ARGS(_L5, sampler_L0), TEXTURE2D_ARGS(_N5, sampler_L0), xz, _TileB.y, mixer, t[5], r[5]);
                // Rock (layer 4) on slopes is mapped from the side too (triplanar), so it never stretches down a
                // hillside and its strata run level on cliffs. Only where there's rock and the ground tilts.
                float3 nGeo = normalize(v.normal);
                float3 tx = normalize(float3(1, 0, 0) - nGeo * nGeo.x);
                float3 bz = cross(tx, nGeo);
                if (w[4] > 0.01 && nGeo.y < 0.94)
                {
                    float3 bw = pow(abs(nGeo), 4);
                    bw /= (bw.x + bw.y + bw.z);
                    half4 tX, tZ; half3 rX, rZ;
                    Layer(TEXTURE2D_ARGS(_L4, sampler_L0), TEXTURE2D_ARGS(_N4, sampler_L0), v.world.zy, _TileB.x, mixer, tX, rX);
                    Layer(TEXTURE2D_ARGS(_L4, sampler_L0), TEXTURE2D_ARGS(_N4, sampler_L0), v.world.xy, _TileB.x, mixer, tZ, rZ);
                    // Each projection's slope as a world-space push (u, v axes of that projection), then back onto
                    // the terrain's own tangent frame.
                    float3 pTop = tx * r[4].x + bz * r[4].y;
                    float3 pX = float3(0, rX.y, rX.x);
                    float3 pZ = float3(rZ.x, rZ.y, 0);
                    float3 pw = pTop * bw.y + pX * bw.x + pZ * bw.z;
                    t[4] = t[4] * bw.y + tX * bw.x + tZ * bw.z;
                    r[4] = half3(dot(pw, tx), dot(pw, bz), r[4].z * bw.y + rX.z * bw.x + rZ.z * bw.z);
                }
                half3 avg[6] = { _Avg0.rgb, _Avg1.rgb, _Avg2.rgb, _Avg3.rgb, _Avg4.rgb, _Avg5.rgb };
                half live[6] = { _LiveA.x, _LiveA.y, _LiveA.z, _LiveA.w, _LiveB.x, _LiveB.y };
                half sheen[6] = { _SheenA.x, _SheenA.y, _SheenA.z, _SheenA.w, _SheenB.x, _SheenB.y };
                // Badlands (12-17): on the Plains the rock is layered sediment, bands that run level with world
                // height, wavering a little, each its own shade of rust, ochre and cream.
                half sx = smoothstep(_Strata.x, max(_Strata.y, _Strata.x + 1), v.world.x) * _Strata.w;
                // Not on the edge mountains: banded only east of the forest they read as a seam down the range.
                float edgeD = min(min(v.world.x, 2000.0 - v.world.x), min(v.world.z, 800.0 - v.world.z));
                sx *= smoothstep(105.0, 145.0, edgeD);
                if (sx > 0.001 && w[4] > 0.01)
                {
                    float yb = v.world.y + (WR_Noise(xz / 23.0) - 0.5) * 4.0 + (WR_Noise(xz / 5.0) - 0.5) * 0.8;
                    float band = floor(yb / max(_Strata.z, 0.5));
                    half hh = frac(sin(band * 12.9898 + 4.1) * 43758.5453);
                    half3 bc = hh < 0.2 ? _StrataA.rgb : hh < 0.4 ? _StrataB.rgb : hh < 0.6 ? _StrataC.rgb : hh < 0.8 ? _StrataD.rgb : _StrataE.rgb;
                    half detail = Luminance(t[4].rgb) / max(Luminance(avg[4]), 0.05);
                    t[4].rgb = lerp(t[4].rgb, bc * detail, sx);
                    avg[4] = lerp(avg[4], bc, sx);
                }

                // Height blend: a layer wins where its own height (texture alpha) plus its paint is
                // highest; the others fall away over _HeightDepth. A breakup noise keeps edges ragged.
                float edgeNoise = (WR_Noise(xz / 1.7) - 0.5) * 0.25;
                half hmax = 0;
                half hw[6];
                [unroll] for (int i = 0; i < 6; i++)
                {
                    half present = saturate(w[i] * 12);
                    hw[i] = (w[i] + (t[i].a + edgeNoise) * _HeightBlend * present) * present;
                    hmax = max(hmax, hw[i]);
                }
                half sum = 0;
                [unroll] for (int j = 0; j < 6; j++)
                {
                    hw[j] = max(hw[j] - hmax + _HeightDepth, 0) * saturate(w[j] * 12);
                    sum += hw[j];
                }
                sum = max(sum, 1e-4);

                half3 tint = WR_MacroTint(xz);
                half shade = WR_MacroShade(xz);
                half3 albedo = 0;
                half2 slope = 0;
                half cavity = 0, gloss = 0, liveW = 0;
                [unroll] for (int k = 0; k < 6; k++)
                {
                    // Texture detail around the layer's average colour, softened (contrast), then faded out.
                    half3 near = avg[k] + (t[k].rgb - avg[k]) * _TextureStrength;
                    half3 col = lerp(near, avg[k], far);
                    col *= lerp(shade.xxx, tint, live[k]);
                    half wk = hw[k] / sum;
                    albedo += col * wk;
                    slope += r[k].rg * wk;
                    cavity += r[k].b * wk;
                    gloss += sheen[k] * wk;
                    liveW += live[k] * w[k];
                }
                // Damp rim: where living ground and bare ground share the paint, the bare side darkens.
                half bareW = saturate(1 - liveW);
                half rim = saturate(1 - abs(liveW - bareW) * _RimWidth) * bareW * 2;
                albedo *= 1 - saturate(rim) * _RimDark * (1 - far);

                // Wet banks (12-17, the river): the ground darkens over the last few tens of centimetres above
                // the water, wider where it runs rough. Below the surface, caustics (after the sun, further down).
                half underW = 0;
                if (_WRWater.y > 0.5 && v.world.x > 0 && v.world.x < 2000 && v.world.z > 0 && v.world.z < 800)
                {
                    float above = v.world.y - WR_SurfaceY(v.world.x);
                    // The muddy strip (Bruce 12-20, "the edge looks weird"): grass gave way to bare silt and
                    // pebbles from the bed up to about half a metre above the water, its top edge ragged, so the
                    // green no longer runs straight down into the river.
                    float mudTop = 0.45 + WR_Rapid(v.world.x) * 0.3 + WR_Steep(v.world.x) * 0.6;
                    float mudEdge = above + (WR_Noise(xz * 0.45 + 31.7) - 0.5) * 0.38 + (WR_Noise(xz * 2.3 + 4.9) - 0.5) * 0.14;
                    half mud = (1 - WR_SStep(mudTop * 0.5, mudTop, mudEdge)) * (1 - far * 0.4);
                    if (mud > 0.001)
                    {
                        half3 earth = lerp(avg[3] + (t[3].rgb - avg[3]) * _TextureStrength, avg[3], far);
                        half3 mudCol = earth * half3(0.74, 0.7, 0.6);
                        float2 pq = xz * 3.1;
                        float2 cell = floor(pq);
                        float ph = WR_Hash(cell);
                        float2 po = (float2(WR_Hash(cell + 7.1), WR_Hash(cell + 3.3)) - 0.5) * 0.45;
                        half peb = (1 - smoothstep(0.1, 0.2, length(frac(pq) - 0.5 - po))) * step(0.5, ph) * (1 - far);
                        mudCol = lerp(mudCol, half3(0.5, 0.48, 0.44) * (0.7 + 0.5 * WR_Hash(cell + 1.7)), peb * 0.75);
                        albedo = lerp(albedo, mudCol, mud);
                        slope = lerp(slope, r[3].rg * 0.7, mud);
                        cavity = lerp(cavity, min(r[3].b, 1 - peb * 0.3), mud);
                    }
                    float wetH = 0.3 + WR_Rapid(v.world.x) * 0.5 + WR_Steep(v.world.x) * 1.5;
                    half wet = (1 - WR_SStep(0, wetH, above + (WR_Noise(xz * 0.8) - 0.5) * 0.12)) * step(-1.5, above);
                    albedo *= lerp(1, 0.6, wet * (1 - far * 0.5));
                    underW = saturate(-above * 4) * exp(-max(-above, 0) * 0.9);
                }

                // Relief: the blended layer normal on the terrain's own normal, fading out with distance.
                half relief = _NormalStrength * (1 - far);
                slope *= relief;
                float3 n = normalize(nGeo + tx * slope.x + bz * slope.y);
                half ao = lerp(1, cavity, relief);
                float3 view = normalize(GetWorldSpaceViewDir(v.world));
                float2 screenUV = GetNormalizedScreenSpaceUV(v.pos);
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor aof = GetScreenSpaceAmbientOcclusion(screenUV);
                    ao *= aof.indirectAmbientOcclusion;
                #endif
                // Hollows take the cavity tint (blue in snow), so shadowed relief carries colour.
                half3 cavCol = lerp(_CavityTint.rgb, half3(1, 1, 1), ao);
                half3 color = (SampleSH(n) + _WRAmbientAdd) * albedo * ao * cavCol;
                Light sun = GetMainLight(TransformWorldToShadowCoord(v.world), v.world, half4(1, 1, 1, 1));
                half ndl = saturate(dot(n, sun.direction));
                half sunVis = sun.shadowAttenuation * sun.distanceAttenuation;
                color += albedo * sun.color * sunVis * ndl * lerp(0.8, 1, ao);
                if (underW > 0.001)
                {
                    // Caustics: two drifting cell layers of light focused by the ripples, strongest in the shallows.
                    float2 cq = xz * 0.55; float ct = _Time.y * 0.6;
                    float ca = WR_Noise(cq + float2(ct, 0)), cb = WR_Noise(mul(float2x2(0.8, 0.6, -0.6, 0.8), cq * 1.2) - float2(0, ct * 0.8));
                    half k = pow(saturate(1 - abs(ca + cb - 1)), 7);
                    color += albedo * sun.color * sunVis * ndl * k * 1.6 * underW * (1 - far);
                }
                // Sheen (wet rock, ice) and sparkle (snow): both off for most layers.
                if (gloss > 0.001 || _Sparkle > 0.001)
                {
                    float3 hv = normalize(sun.direction + view);
                    half ndh = saturate(dot(n, hv));
                    color += sun.color * sunVis * gloss * pow(ndh, _SheenPower) * (1 - far * 0.5);
                    float2 cell = floor(xz * 40);
                    half glint = step(0.997, WR_Hash(cell + floor(view.xz * 3))) * step(0.5, ndl);
                    color += sun.color * sunVis * glint * _Sparkle * saturate(1 - liveW) * (1 - far);
                }

                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = v.world;
                    inputData.normalizedScreenSpaceUV = screenUV;
                    uint count = GetAdditionalLightsCount();
                    #if USE_CLUSTER_LIGHT_LOOP
                    UNITY_LOOP for (uint li = 0; li < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); li++)
                    {
                        Light l = GetAdditionalLight(li, v.world, half4(1, 1, 1, 1));
                        color += albedo * l.color * l.distanceAttenuation * l.shadowAttenuation * saturate(dot(n, l.direction));
                    }
                    #endif
                    LIGHT_LOOP_BEGIN(count)
                        Light l = GetAdditionalLight(lightIndex, v.world, half4(1, 1, 1, 1));
                        color += albedo * l.color * l.distanceAttenuation * l.shadowAttenuation * saturate(dot(n, l.direction));
                    LIGHT_LOOP_END
                #endif

                color += albedo * WR_CarryLight(v.world, n) * lerp(0.7, 1, ao);   // the light you carry

                color = WR_ApplyFog(color, v.world);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct A { float4 pos : POSITION; float3 normal : NORMAL; };
            struct V { float4 pos : SV_POSITION; };
            V vert(A a)
            {
                V v;
                float3 w = TransformObjectToWorld(a.pos.xyz);
                float3 n = TransformObjectToWorldNormal(a.normal);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 ld = normalize(_LightPosition - w);
                #else
                    float3 ld = _LightDirection;
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(w, n, ld));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                v.pos = cs;
                return v;
            }
            half4 frag(V v) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct A { float4 pos : POSITION; };
            struct V { float4 pos : SV_POSITION; };
            V vert(A a) { V v; v.pos = TransformObjectToHClip(a.pos.xyz); return v; }
            half frag(V v) : SV_Target { return v.pos.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct A { float4 pos : POSITION; float3 normal : NORMAL; };
            struct V { float4 pos : SV_POSITION; float3 normal : TEXCOORD0; };
            V vert(A a) { V v; v.pos = TransformObjectToHClip(a.pos.xyz); v.normal = TransformObjectToWorldNormal(a.normal); return v; }
            half4 frag(V v) : SV_Target { return half4(NormalizeNormalPerPixel(v.normal), 0); }
            ENDHLSL
        }
    }
    Fallback "Universal Render Pipeline/Terrain/Lit"
}
