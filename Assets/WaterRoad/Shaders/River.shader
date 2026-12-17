// The river and the Sea: shallow-to-deep colour by how much water the eye looks through (from
// the depth texture), a broken foam line where the water meets the bank, procedural ripples
// flowing downstream that catch the sun, and a sky-tinted Fresnel at grazing angles. No textures.
Shader "WaterRoad/River"
{
    Properties
    {
        _Shallow ("Shallow", Color) = (0.36, 0.62, 0.58, 0.55)
        _Deep ("Deep", Color) = (0.12, 0.3, 0.33, 0.92)
        _DepthRange ("Depth to deep (m)", Float) = 3.5
        _Foam ("Foam", Color) = (0.87, 0.89, 0.86, 1)
        _FoamWidth ("Foam width (m)", Float) = 0.7
        _SkyTint ("Sky reflection", Color) = (0.75, 0.82, 0.84, 1)
        _Flow ("Flow (xz m/s)", Vector) = (0.6, 0, 0.05, 0)
        _RippleScale ("Ripple scale", Float) = 0.55
        _RippleStrength ("Ripple strength", Range(0, 1)) = 0.35
        _Spec ("Sun glints", Range(0, 4)) = 1.6
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            Name "Water"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "WRFog.hlsl"
            #include "WRCarry.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Shallow, _Deep, _Foam, _SkyTint;
            float4 _Flow;
            float _DepthRange, _FoamWidth, _RippleScale, _RippleStrength, _Spec;
            CBUFFER_END

            struct A { float4 pos : POSITION; };
            struct V
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float4 screen : TEXCOORD1;
                float fog : TEXCOORD2;
            };

            // People standing or swimming in the water (World/WaterBodies.cs): no bank foam round them, so a
            // swimmer doesn't wear a white band at the waterline.
            float4 _WRBodies[8];
            float _WRBodyCount;

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), u.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), u.x), u.y);
            }
            // Height of the ripples: two layers of noise drifting downstream at different speeds.
            float ripple(float2 p)
            {
                float t = _Time.y;
                float2 f = _Flow.xz;
                return noise(p * _RippleScale - f * t * 0.6) * 0.6 + noise(p * _RippleScale * 2.3 + float2(f.y, -f.x) * t * 0.4 - f * t) * 0.4;
            }

            V vert(A a)
            {
                V v;
                VertexPositionInputs p = GetVertexPositionInputs(a.pos.xyz);
                v.pos = p.positionCS;
                v.world = p.positionWS;
                v.screen = ComputeScreenPos(p.positionCS);
                v.fog = ComputeFogFactor(p.positionCS.z);
                return v;
            }

            half4 frag(V v) : SV_Target
            {
                float2 uv = v.screen.xy / v.screen.w;
                float scene = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float surface = LinearEyeDepth(v.pos.z, _ZBufferParams);
                float3 view = normalize(_WorldSpaceCameraPos - v.world);
                // Metres of water along the view ray, turned into roughly vertical depth.
                float through = max(0, scene - surface);
                float depth = through * saturate(abs(view.y) + 0.15);

                half4 col = lerp(_Shallow, _Deep, saturate(depth / _DepthRange));

                // Ripples: a normal from the height field's slope.
                float2 p = v.world.xz;
                float e = 0.15;
                float h = ripple(p);
                float3 n = normalize(float3((h - ripple(p + float2(e, 0))) * _RippleStrength / e * 0.3, 1,
                                            (h - ripple(p + float2(0, e))) * _RippleStrength / e * 0.3));

                // Sky at grazing angles, and sun glints.
                float fres = pow(1 - saturate(dot(n, view)), 4);
                col.rgb = lerp(col.rgb, _SkyTint.rgb, fres * 0.65);
                col.a = lerp(col.a, 1, fres * 0.5);
                Light sun = GetMainLight(TransformWorldToShadowCoord(v.world));
                float3 hv = normalize(sun.direction + view);
                float spec = pow(saturate(dot(n, hv)), 180) * _Spec;
                col.rgb += sun.color * spec * sun.shadowAttenuation;
                col.rgb *= lerp(0.75, 1, sun.shadowAttenuation);
                col.rgb += WR_CarryLight(v.world, n) * 0.35;   // a carried light glows on the water

                // Foam where the bank comes up through the water, broken up and flowing.
                float edge = 1 - saturate(depth / _FoamWidth);
                float broken = noise(p * 1.7 - _Flow.xz * _Time.y * 1.5) * 0.7 + 0.3 * noise(p * 5.1 + _Time.y * 0.3);
                float foam = step(0.55 - edge * 0.5, broken * edge + edge * 0.35) * saturate(edge * 3);
                for (int bi = 0; bi < 8; bi++)
                {
                    if (bi >= (int)_WRBodyCount) break;
                    float2 bd = p - _WRBodies[bi].xz;
                    foam *= saturate((dot(bd, bd) - 0.5) * 1.5);
                }
                col.rgb = lerp(col.rgb, _Foam.rgb, foam * 0.85);
                col.a = max(col.a, foam * 0.9);

                col.rgb = WR_ApplyFog(col.rgb, v.world);
                return col;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
