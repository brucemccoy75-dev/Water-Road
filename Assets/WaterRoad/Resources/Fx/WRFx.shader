// Spell and impact effects (World/Fx/SpellFx): one shader for every particle and bolt, additive or alpha
// blended by _Additive (premultiplied output, so one blend state serves both and they sort together).
//  - HDR colour: _Color above 1 is what makes the bloom pick an effect up. Vertex colour picks the hue.
//  - _CoreBoost whitens the brightest part of the shape (a white-hot core inside a cyan glow).
//  - Soft particles from the camera depth texture (_SoftFade m) and a near-camera fade (_NearFade m).
//  - Noise erosion over the particle's life: _Erode times its age, or Custom1.x from the system, eats the
//    shape away along the noise with a soft edge that can glow (_EdgeColor). Smoke dies this way.
//  - _Distort pushes the shape's UVs by the scrolling noise (licking, unstable shapes).
//  - Flipbook frame blending: UV2 + AnimBlend from the texture sheet module.
//  - Water Road's own fog (WRFog.hlsl): additive fades out with it, alpha blended is tinted by it.
// Vertex streams the particle systems use (SpellFx.Streams): Position, Color, UV, UV2, AnimBlend,
// AgePercent, StableRandom.x, Custom1.x -> TEXCOORD0 = uv.xy uv2.zw, TEXCOORD1 = blend, age, rand, erode.
// Line renderers only give TEXCOORD0.xy: their materials set _Line 1 so the missing streams read as nothing.
// It lives in Resources so a build includes it (it has no keywords, so every variant it needs is the one).
Shader "WaterRoad/Fx"
{
    Properties
    {
        [HDR] _Color ("Colour (HDR)", Color) = (1, 1, 1, 1)
        _MainTex ("Shape", 2D) = "white" {}
        _NoiseTex ("Noise", 2D) = "gray" {}
        _NoiseST ("Noise scale (xy) scroll (zw)", Vector) = (1, 1, 0, 0)
        _Additive ("Additive (1) or alpha (0)", Range(0, 1)) = 1
        _CoreBoost ("White-hot core", Range(0, 2)) = 0
        _CorePow ("Core tightness", Range(1, 12)) = 5
        _Erode ("Erode by age", Range(0, 1.5)) = 0
        _ErodeSoft ("Erode edge softness", Range(0.02, 0.6)) = 0.18
        [HDR] _EdgeColor ("Erode edge glow", Color) = (0, 0, 0, 0)
        _Distort ("Shape distortion by noise", Range(0, 0.4)) = 0
        _SoftFade ("Soft particle distance (m)", Float) = 0.35
        _NearFade ("Near camera fade (m)", Float) = 0.5
        _Line ("Line renderer (no particle streams)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Pass
        {
            Name "Fx"
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Assets/WaterRoad/Shaders/WRFog.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            half4 _Color;
            float4 _NoiseST;
            half _Additive, _CoreBoost, _CorePow, _Erode, _ErodeSoft, _Distort, _SoftFade, _NearFade, _Line;
            half4 _EdgeColor;
            CBUFFER_END

            struct A
            {
                float4 pos : POSITION;
                half4 col : COLOR;
                float4 uv : TEXCOORD0;
                float4 d : TEXCOORD1;
            };
            struct V
            {
                float4 pos : SV_POSITION;
                half4 col : COLOR;
                float4 uv : TEXCOORD0;
                float4 d : TEXCOORD1;
                float3 ws : TEXCOORD2;
                float4 screen : TEXCOORD3;
                float eye : TEXCOORD4;
            };

            V vert(A a)
            {
                V v;
                v.ws = TransformObjectToWorld(a.pos.xyz);
                v.pos = TransformWorldToHClip(v.ws);
                v.col = a.col;
                v.uv = float4(a.uv.xy * _MainTex_ST.xy + _MainTex_ST.zw, a.uv.zw * _MainTex_ST.xy + _MainTex_ST.zw);
                v.d = _Line > 0.5 ? float4(0, 0, 0, 0) : a.d;   // a line renderer has no TEXCOORD1 (it reads as 0,0,0,1)
                if (_Line > 0.5) v.uv.zw = v.uv.xy;
                v.screen = ComputeScreenPos(v.pos);
                v.eye = -TransformWorldToView(v.ws).z;
                return v;
            }

            half4 frag(V v) : SV_Target
            {
                float rnd = v.d.z;
                float2 nuv = v.uv.xy * _NoiseST.xy + _NoiseST.zw * _Time.y + rnd * float2(7.13, 3.71);
                half4 n = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nuv);
                float2 duv = (n.rg - 0.5) * _Distort;
                half4 s0 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, v.uv.xy + duv);
                half4 s1 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, v.uv.zw + duv);
                half4 s = lerp(s0, s1, saturate(v.d.x));
                half shape = s.a;

                // Erosion: 0 keeps everything, 1 has eaten it all; the boundary can glow.
                half erode = saturate(max(v.d.w, v.d.y * _Erode));
                half t = n.b - erode * (1 + _ErodeSoft) + _ErodeSoft;
                half mask = saturate(t / _ErodeSoft);
                half edge = erode > 0.001 ? mask * (1 - mask) * 4 : 0;

                half a = shape * mask * v.col.a * _Color.a;
                half3 tint = _Color.rgb * v.col.rgb * s.rgb;
                half peak = max(tint.r, max(tint.g, tint.b));
                half core = saturate(pow(saturate(shape), _CorePow) * _CoreBoost);
                half3 rgb = lerp(tint, peak * half3(0.9, 0.96, 1.0), core) + _EdgeColor.rgb * edge * shape;

                // Soft against the scene, and gone right at the lens.
                float2 suv = v.screen.xy / max(v.screen.w, 1e-4);
                float scene = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                a *= saturate((scene - v.eye) / max(_SoftFade, 1e-3));
                a *= saturate((v.eye - _ProjectionParams.y - 0.05) / max(_NearFade, 1e-3));

                half3 fogged = WR_ApplyFog(rgb, v.ws);
                rgb = lerp(fogged, rgb * WR_FogFade(v.ws), _Additive);
                return half4(rgb * a, a * (1 - _Additive));
            }
            ENDHLSL
        }
    }
}
