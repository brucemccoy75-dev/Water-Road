// Water Road's ground: a terrain shader that blends instead of stitching. It reads the terrain's own
// paint (control) maps, six layers, and for each pixel:
//  - blends layers by height (alpha of each texture), so grass pokes through earth and stones show
//    through litter instead of the two cross-fading;
//  - breaks tiling by blending each texture with a rotated, rescaled copy of itself in noise patches;
//  - tints living layers with the large-scale colour drift shared with the grass (Ground.hlsl);
//  - fades to each layer's average colour with distance, so far ground never shows a repeat.
// Lighting matches Stylized.shader (sun + shadows + light cookie for cloud shadows, SH ambient, SSAO,
// extra lights, fog). Built for a terrain with Draw Instanced off; one pass for up to 8 layers.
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
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Ground.hlsl"

    CBUFFER_START(UnityPerMaterial)
    float4 _TileA, _TileB, _LiveA, _LiveB;
    half4 _Avg0, _Avg1, _Avg2, _Avg3, _Avg4, _Avg5;
    half _HeightBlend, _HeightDepth, _FarStart, _FarEnd, _TextureStrength;
    CBUFFER_END

    TEXTURE2D(_Ctrl0); SAMPLER(sampler_Ctrl0);
    TEXTURE2D(_Ctrl1);
    TEXTURE2D(_L0); SAMPLER(sampler_L0);
    TEXTURE2D(_L1); TEXTURE2D(_L2); TEXTURE2D(_L3); TEXTURE2D(_L4); TEXTURE2D(_L5);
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
            half4 Layer(TEXTURE2D_PARAM(tex, smp), float2 xz, float tile, float mixer)
            {
                float2 uv = xz / tile;
                float2 uv2 = float2(uv.x * 0.799 - uv.y * 0.602, uv.x * 0.602 + uv.y * 0.799) * 0.71 + 0.37;
                half4 a = SAMPLE_TEXTURE2D(tex, smp, uv);
                half4 b = SAMPLE_TEXTURE2D(tex, smp, uv2);
                return lerp(a, b, mixer);
            }

            half4 frag(V v) : SV_Target
            {
                float2 xz = v.world.xz;
                half4 c0 = SAMPLE_TEXTURE2D(_Ctrl0, sampler_Ctrl0, v.uv);
                half4 c1 = SAMPLE_TEXTURE2D(_Ctrl1, sampler_Ctrl0, v.uv);
                half w[6] = { c0.r, c0.g, c0.b, c0.a, c1.r, c1.g };

                float mixer = smoothstep(0.3, 0.7, WR_Noise(xz / 11.0 + 7.3));
                half4 t[6];
                t[0] = Layer(TEXTURE2D_ARGS(_L0, sampler_L0), xz, _TileA.x, mixer);
                t[1] = Layer(TEXTURE2D_ARGS(_L1, sampler_L0), xz, _TileA.y, mixer);
                t[2] = Layer(TEXTURE2D_ARGS(_L2, sampler_L0), xz, _TileA.z, mixer);
                t[3] = Layer(TEXTURE2D_ARGS(_L3, sampler_L0), xz, _TileA.w, mixer);
                t[4] = Layer(TEXTURE2D_ARGS(_L4, sampler_L0), xz, _TileB.x, mixer);
                t[5] = Layer(TEXTURE2D_ARGS(_L5, sampler_L0), xz, _TileB.y, mixer);
                half3 avg[6] = { _Avg0.rgb, _Avg1.rgb, _Avg2.rgb, _Avg3.rgb, _Avg4.rgb, _Avg5.rgb };
                half live[6] = { _LiveA.x, _LiveA.y, _LiveA.z, _LiveA.w, _LiveB.x, _LiveB.y };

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

                float dist = distance(GetCameraPositionWS(), v.world);
                half far = smoothstep(_FarStart, _FarEnd, dist);
                half3 tint = WR_MacroTint(xz);
                half shade = WR_MacroShade(xz);
                half3 albedo = 0;
                [unroll] for (int k = 0; k < 6; k++)
                {
                    // Texture detail around the layer's average colour, softened (contrast), then faded out.
                    half3 near = avg[k] + (t[k].rgb - avg[k]) * _TextureStrength;
                    half3 col = lerp(near, avg[k], far);
                    col *= lerp(shade.xxx, tint, live[k]);
                    albedo += col * (hw[k] / sum);
                }

                float3 n = normalize(v.normal);
                float3 view = normalize(GetWorldSpaceViewDir(v.world));
                float2 screenUV = GetNormalizedScreenSpaceUV(v.pos);
                half ao = 1;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor aof = GetScreenSpaceAmbientOcclusion(screenUV);
                    ao = aof.indirectAmbientOcclusion;
                #endif
                half3 color = SampleSH(n) * albedo * ao;
                Light sun = GetMainLight(TransformWorldToShadowCoord(v.world), v.world, half4(1, 1, 1, 1));
                half ndl = saturate(dot(n, sun.direction));
                color += albedo * sun.color * (sun.shadowAttenuation * sun.distanceAttenuation) * ndl;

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

                color = MixFog(color, v.fog);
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
