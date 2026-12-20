// The river and the Sea (rewritten 12-17, "Make the river water look great").
//  - Lit like everything else: the water's colour is what survives the trip through it (deep water
//    swallows red first) plus light scattered inside it, all lit by the real sun or moon and the sky.
//    Night water goes dark by itself; so does the foam.
//  - See-through: the bed shows through the shallows, bent by the ripples (the opaque texture).
//  - Reflections: what is on screen first (banks, trees, people), then the sky's own colours.
//  - Ripples are carried by the current (two-phase flow map), at two sizes, rougher where it runs fast.
//  - Shore: the last few centimetres fade into the bank; thin foam lines lap in and out.
//  - Rapids (WRWater.hlsl lists): whitewater from fast water, ledges and rocks; foam pillows on the
//    rocks' upstream faces and streaks behind them; standing waves that hold still while water runs through.
// Textures (_RippleTex, _FoamTex) are baked by the world builder; nothing is downloaded.
Shader "WaterRoad/River"
{
    Properties
    {
        _RippleTex ("Ripples (RG slope, B height)", 2D) = "bump" {}
        _FoamTex ("Foam (R clumps, G lace)", 2D) = "black" {}
        _Absorb ("Absorption per metre (rgb)", Vector) = (0.55, 0.16, 0.2, 0)
        _Scatter ("Light scattered in the water", Color) = (0.05, 0.16, 0.15, 1)
        _Foam ("Foam", Color) = (0.92, 0.95, 0.95, 1)
        _Ripple ("Ripple strength", Range(0, 1)) = 0.22
        _Spec ("Sun glints", Range(0, 20)) = 9
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            Name "Water"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "WRFog.hlsl"
            #include "WRWater.hlsl"
            #include "WRCarry.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _RippleTex_ST, _FoamTex_ST;
            float4 _Absorb;
            half4 _Scatter, _Foam;
            float _Ripple, _Spec;
            CBUFFER_END
            TEXTURE2D(_RippleTex); SAMPLER(sampler_RippleTex);
            TEXTURE2D(_FoamTex); SAMPLER(sampler_FoamTex);

            // People standing or swimming in the water (World/WaterBodies.cs): no shore foam round them.
            float4 _WRBodies[8];
            float _WRBodyCount;

            struct A { float4 pos : POSITION; };
            struct V
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float4 screen : TEXCOORD1;
                float rough : TEXCOORD2;
            };

            V vert(A a)
            {
                V v;
                float3 w = TransformObjectToWorld(a.pos.xyz);
                float r = 0.0;
                // No dynamic branch round the loops below: FXC (d3d11) crashed compiling this vertex
                // program while they sat inside one. The river's shape goes on through a mask instead.
                float onRiver = step(0.5, _WRWater.y) * step(0.0, w.x) * step(w.x, 2000.0) * step(0.0, w.z) * step(w.z, 800.0);
                {
                    w.y = lerp(w.y, WR_SurfaceY(w.x), onRiver);
                    // Standing waves where the water runs hard (rapids, below a ledge): they sit still while
                    // the water runs through them, as real rapids do. A pillow piles up on each rock's
                    // upstream face, with a hole just behind it.
                    float across;
                    float ch = WR_Channel(w.xz, across);
                    float rap = WR_Rapid(w.x) * ch;
                    float st = rap * 0.8 + WR_Steep(w.x) * 4.0;
                    [loop] for (int i = 0; i < 4; i++)
                    {
                        if (i >= (int)_WRLedgeCount) break;
                        float dd = w.x - _WRLedges[i].x - _WRLedges[i].z;
                        st += _WRLedges[i].y * 0.8 * exp(-max(dd, 0.0) / 10.0) * step(0.0, dd);
                    }
                    r = saturate(st) * ch;
                    float wave = sin(w.x * 1.3 + sin(w.z * 0.7) * 1.2) * 0.6 + sin(w.x * 2.1 - w.z * 0.9 + 1.7) * 0.4;
                    float rk = 0.0;
                    if (rap > 0.001)
                    {
                        float2 t = normalize(float2(1.0, WR_RiverSlope(w.x)));
                        [loop] for (int k = 0; k < 24; k++)
                        {
                            if (k >= (int)_WRRockCount) break;
                            float2 q = w.xz - _WRRocks[k].xy;
                            float R = _WRRocks[k].z, dd = max(length(q), 0.01), al = dot(q, t), la = dot(q, float2(-t.y, t.x));
                            rk += 0.3 * R * exp(-pow((dd - R) / (0.6 * R), 2.0)) * WR_SStep(0.3, -1.0, al / dd)
                                - 0.2 * R * exp(-pow(al - 1.6 * R, 2.0) / (R * R) - la * la / (R * R * 0.5));
                        }
                    }
                    r *= onRiver;
                    w.y += (wave * 0.3 * r + rk * ch) * onRiver;
                }
                v.world = w;
                v.rough = r;
                v.pos = TransformWorldToHClip(w);
                v.screen = ComputeScreenPos(v.pos);
                return v;
            }

            // The ripple normal, carried by the current: two copies a half-period apart, cross-faded, so the
            // pattern drifts with the flow but never stretches; the phase is jittered by a slow noise to hide
            // the pulse.
            float3 FlowNormal(float2 p, float2 vel, float scale, float strength)
            {
                const float T = 1.2;
                float o = SAMPLE_TEXTURE2D(_FoamTex, sampler_FoamTex, p * 0.013).b;
                float a = frac(_Time.y / T + o), b = frac(_Time.y / T + o + 0.5), w = abs(0.5 - a) * 2.0;
                float3 A = SAMPLE_TEXTURE2D(_RippleTex, sampler_RippleTex, (p - vel * a * T) * scale).rgb;
                float3 B = SAMPLE_TEXTURE2D(_RippleTex, sampler_RippleTex, (p - vel * b * T) * scale + 0.37).rgb;
                float3 m = lerp(A, B, w) * 2.0 - 1.0;
                return float3(-m.x * strength, 1.0, -m.y * strength);
            }

            // Foam carried by the current, sampled in the channel's own frame and drawn out along it:
            // x the clumps, y the lace inside them.
            float2 FlowFoam(float2 p, float2 vel, float scale)
            {
                float2 t = normalize(float2(1.0, WR_RiverSlope(p.x))), n = float2(-t.y, t.x);
                float2 q = float2(dot(p, t) * 0.4, dot(p, n)), u = float2(dot(vel, t) * 0.4, dot(vel, n));
                const float T = 1.6;
                float a = frac(_Time.y / T), b = frac(_Time.y / T + 0.5), w = abs(0.5 - a) * 2.0;
                return lerp(SAMPLE_TEXTURE2D(_FoamTex, sampler_FoamTex, (q - u * a * T) * scale).rg,
                            SAMPLE_TEXTURE2D(_FoamTex, sampler_FoamTex, (q - u * b * T) * scale + 0.53).rg, w);
            }

            half3 SkyColour(float3 d)
            {
                half3 c = lerp(_WRSkyHorizon.rgb, _WRSkyTop.rgb, pow(saturate(d.y), 0.4));
                float g = saturate(dot(d, _WRFogSun.xyz));
                return c + _WRSkyGlow.rgb * pow(g, 7.0) * 0.55;
            }

            float EyeDepth(float3 world) { return -TransformWorldToView(world).z; }
            // Screen reads inside the reflection march, at mip 0: a loop that can break has no derivatives.
            float SceneDepthLod(float2 uv)
            {
                uv = ClampAndScaleUVForBilinear(UnityStereoTransformScreenSpaceTex(uv), _CameraDepthTexture_TexelSize.xy);
                return SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, uv, 0).r;
            }
            half3 SceneColorLod(float2 uv)
            {
                uv = ClampAndScaleUVForBilinear(UnityStereoTransformScreenSpaceTex(uv), _CameraOpaqueTexture_TexelSize.xy);
                return SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture, sampler_CameraOpaqueTexture, uv, 0).rgb;
            }

            half4 frag(V v) : SV_Target
            {
                float2 uv = v.screen.xy / v.screen.w;
                float sceneEye = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float surfEye = LinearEyeDepth(v.pos.z, _ZBufferParams);
                float3 view = normalize(_WorldSpaceCameraPos - v.world);
                float2 p = v.world.xz;
                Light sun = GetMainLight(TransformWorldToShadowCoord(v.world));
                half sunVis = sun.shadowAttenuation;
                half3 sky = SampleSH(float3(0, 1, 0));
                // The light the water itself is lit by: sun (or moon) from above, and the sky.
                half3 lit = sun.color * saturate(sun.direction.y) * lerp(0.55, 1.0, sunVis) * 0.55 + sky * 0.55;

                // Seen from under the surface (diving): dark green-blue, the light above blurred through.
                if (_WorldSpaceCameraPos.y < v.world.y)
                {
                    half3 above = SampleSceneColor(uv);
                    half3 c = lerp(_Scatter.rgb * lit * 2.0, above * half3(0.35, 0.6, 0.6), 0.35);
                    return half4(c, 0.85);
                }

                // ---- the current, rapids and whitewater ----
                float speed, rapid;
                float2 vel = WR_Flow(p, speed, rapid);
                float steep = WR_Steep(p.x);
                float jump = 0.0, tongue = 0.0;
                [loop] for (int li = 0; li < 4; li++)
                {
                    if (li >= (int)_WRLedgeCount) break;
                    float d = p.x - _WRLedges[li].x, w = _WRLedges[li].z;
                    jump += exp(-pow((d - w * 0.9) / 2.6, 2.0)) * min(_WRLedges[li].y, 1.0) + exp(-max(d - w, 0.0) / 9.0) * step(w * 0.6, d) * 0.35;
                    tongue += exp(-pow(d / (w * 0.7), 2.0));
                }
                float wake = 0.0;
                if (rapid > 0.001)
                {
                    float2 t = normalize(float2(1.0, WR_RiverSlope(p.x)));
                    [loop] for (int k = 0; k < 24; k++)
                    {
                        if (k >= (int)_WRRockCount) break;
                        float2 r = p - _WRRocks[k].xy;
                        float R = _WRRocks[k].z, al = dot(r, t), la = dot(r, float2(-t.y, t.x)), dd = length(r);
                        wake += exp(-max(al, 0.0) / (R * 5.0)) * (1.0 - WR_SStep(R * (0.6 + al * 0.18), R * (1.1 + al * 0.25), abs(la))) * WR_SStep(-0.2 * R, 0.4 * R, al) * 0.9;
                        wake += exp(-pow(max(dd - R, 0.0) / (0.35 * R + 0.15), 1.5)) * WR_SStep(0.5 * R, -0.8 * R, al) * 1.2;
                    }
                }
                float2 fA = FlowFoam(p, vel, 0.07), fB = FlowFoam(p * 2.3 + 3.1, vel * 2.3, 0.07);
                float churn = saturate((fA.x * 0.65 + fB.x * 0.35 - 0.08) * 2.3);
                float lace = saturate(fA.y * 0.5 + fB.y * 0.7);
                float white = saturate(rapid * 0.55 + WR_SStep(3.5, 6.5, speed) * 0.4 + jump * 1.3 + v.rough * 0.6 + wake) * (1.0 - saturate(tongue) * 0.75);
                // Foam is a broken lace over the clumps, not a sheet: soft edges, and only the strands are
                // fully white (the first cut drew flat white blobs with hard edges over most of a rapid).
                float e0 = 0.84 - 0.5 * white;
                float clump = WR_SStep(e0, e0 + 0.3, churn);
                // Where the water really boils (the Mouth, the heart of a rapid) the whole surface churns: a
                // lace of white everywhere, not only where the clump texture happens to have a clump.
                // At the Mouth the river bursts out from under the great wall: it boils white for the
                // first few tens of metres below the wall's foot, fading as it runs off downstream.
                float acrossM;
                float atWall = (1.0 - WR_SStep(4.0, 38.0, p.x - _WRWater.z)) * saturate(WR_Channel(p, acrossM) * 1.6);
                white = max(white, atWall);
                float boil = max(WR_SStep(0.7, 1.0, rapid + wake * 0.3) * (1.0 - saturate(tongue)), atWall);
                float foamAmt = saturate(clump * (0.25 + 0.85 * lace) + boil * (0.2 + 0.75 * lace)) * min(white * 2.2, 1.0);

                // ---- ripples: rougher where it runs fast, glassy on a ledge's tongue ----
                float rough = clamp(0.35 + speed * 0.1 + white * 1.2, 0.0, 2.0) * (1.0 - saturate(tongue) * 0.6);
                float3 n = normalize(FlowNormal(p, vel, 0.085, _Ripple * rough) + FlowNormal(p, vel, 0.31, _Ripple * 0.55 * rough) * float3(1, 0, 1));

                // ---- see-through: the bed, bent by the ripples ----
                float thick = max(sceneEye - surfEye, 0.0);
                float vdep = thick * saturate(abs(view.y) + 0.15);   // roughly the vertical depth here
                float2 ruv = uv + n.xz * 0.06 * saturate(vdep / 1.5) / max(surfEye * 0.08, 1.0);
                float rEye = LinearEyeDepth(SampleSceneDepth(ruv), _ZBufferParams);
                if (rEye < surfEye) { ruv = uv; rEye = sceneEye; }
                float th2 = max(rEye - surfEye, 0.0);
                half3 bed = SampleSceneColor(ruv);
                half3 trans = exp(-_Absorb.rgb * th2 * 0.85);
                half3 scatter = _Scatter.rgb * lit;
                half3 body = bed * trans + scatter * (1.0 - trans);
                body = lerp(body, lit * half3(0.32, 0.46, 0.45), white * 0.55);   // aerated water: bubbles turn it pale

                // ---- reflections: what is on screen, then the sky ----
                float3 R = reflect(-view, n); R.y = abs(R.y);
                half3 refl = SkyColour(R);
                if (_WRWater2.z > 0.5)
                {
                    float t = 0.6;
                    [loop] for (int s = 0; s < 22; s++)
                    {
                        float3 q = v.world + R * t;
                        float4 c = TransformWorldToHClip(q);
                        if (c.w <= 0.0) break;
                        float4 sp = ComputeScreenPos(c);
                        float2 su = sp.xy / sp.w;
                        if (su.x < 0.0 || su.x > 1.0 || su.y < 0.0 || su.y > 1.0) break;
                        float se = LinearEyeDepth(SceneDepthLod(su), _ZBufferParams), re = EyeDepth(q);
                        if (re > se + 0.05 && re - se < t * 0.5 + 1.5 && se < _ProjectionParams.z * 0.95)
                        {
                            float ed = min(min(su.x, 1.0 - su.x), min(su.y, 1.0 - su.y));
                            refl = lerp(refl, SceneColorLod(su), WR_SStep(0.0, 0.08, ed));
                            break;
                        }
                        t *= 1.32;
                    }
                }
                float F = (0.02 + 0.98 * pow(1.0 - saturate(dot(n, view)), 5.0)) * (1.0 - white * 0.6);
                half3 col = lerp(body, refl, F);

                // Sun or moon glints.
                float3 hv = normalize(sun.direction + view);
                float g = pow(saturate(dot(n, hv)), lerp(900.0, 120.0, saturate(rough - 0.3)));
                col += sun.color * sunVis * g * _Spec * (1.0 - white * 0.7);
                col += WR_CarryLight(v.world, n) * 0.35;   // a carried light glows on the water

                // ---- foam, lit like everything else ----
                // Foam is a white diffuser lit by the whole sky: in a shadow (the Mouth Wall's) it stays pale
                // instead of going darker than the water round it.
                half3 dome = max(sky, (_WRSkyTop.rgb * 0.6 + _WRSkyHorizon.rgb * 0.4) * 0.75);   // the probe runs dim here
                half3 foamCol = _Foam.rgb * (sun.color * saturate(sun.direction.y) * sunVis * 0.75 + dome * 0.85);
                foamCol *= 0.8 + 0.3 * clamp(n.x * 2.0 + n.z, -0.5, 0.5);
                float lap = WR_SStep(0.55, 1.0, sin(vdep * 22.0 - _Time.y * 1.7 + churn * 5.0)) * (1.0 - WR_SStep(0.0, 0.35, vdep))
                          * WR_SStep(0.25, 0.6, SAMPLE_TEXTURE2D(_FoamTex, sampler_FoamTex, p * 0.22 + float2(_Time.y * 0.02, 0)).r);
                float shore = (1.0 - WR_SStep(0.0, 0.06, vdep)) * 0.35 * churn;
                float fa = saturate(foamAmt + lap * 0.55 + shore);
                [loop] for (int bi = 0; bi < 8; bi++)
                {
                    if (bi >= (int)_WRBodyCount) break;
                    float2 bd = p - _WRBodies[bi].xz;
                    fa *= saturate((dot(bd, bd) - 0.5) * 1.5);
                }
                col = lerp(col, foamCol, fa * 0.8);

                col = WR_ApplyFog(col, v.world);
                // The last few centimetres: the bank shows through (already fogged in the opaque picture).
                half3 dry = SampleSceneColor(uv);
                // Wider and uneven (12-20): 10-35 cm, so the waterline feathers into the shallows instead of a
                // clean cut along the bank.
                float feather = 0.1 + 0.25 * SAMPLE_TEXTURE2D(_FoamTex, sampler_FoamTex, p * 0.09).r;
                col = lerp(dry, col, WR_SStep(0.0, feather, vdep) * 0.85 + 0.15 * WR_SStep(0.0, 0.02, vdep));
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
