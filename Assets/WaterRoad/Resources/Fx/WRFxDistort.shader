// Heat shimmer for effects (World/Fx/SpellFx): bends the opaque scene (_CameraOpaqueTexture, on in
// PC_Renderer) behind the particle by the scrolling noise, as much as the particle's shape and alpha say.
// Transparents drawn before it are not in the opaque texture, so it goes on early (Queue Transparent-10).
// SpellFx leaves it off at Low effects quality.
Shader "WaterRoad/FxDistort"
{
    Properties
    {
        _MainTex ("Shape", 2D) = "white" {}
        _NoiseTex ("Noise", 2D) = "gray" {}
        _Strength ("Strength (screen UV)", Range(0, 0.1)) = 0.025
        _NoiseST ("Noise scale (xy) scroll (zw)", Vector) = (2, 2, 0.3, 0.7)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "FxDistort"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            half _Strength;
            float4 _NoiseST;
            CBUFFER_END

            struct A { float4 pos : POSITION; half4 col : COLOR; float4 uv : TEXCOORD0; float4 d : TEXCOORD1; };
            struct V { float4 pos : SV_POSITION; half4 col : COLOR; float2 uv : TEXCOORD0; float4 screen : TEXCOORD1; float eye : TEXCOORD2; float rnd : TEXCOORD3; };

            V vert(A a)
            {
                V v;
                float3 ws = TransformObjectToWorld(a.pos.xyz);
                v.pos = TransformWorldToHClip(ws);
                v.col = a.col;
                v.uv = a.uv.xy;
                v.screen = ComputeScreenPos(v.pos);
                v.eye = -TransformWorldToView(ws).z;
                v.rnd = a.d.z;
                return v;
            }

            half4 frag(V v) : SV_Target
            {
                half shape = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, v.uv).a * v.col.a;
                half4 n = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, v.uv * _NoiseST.xy + _NoiseST.zw * _Time.y + v.rnd * 5.3);
                float2 suv = v.screen.xy / max(v.screen.w, 1e-4);
                float scene = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                half soft = saturate((scene - v.eye) / 0.3);
                float2 off = (n.rg - 0.5) * 2 * _Strength * shape * soft / max(v.eye * 0.15, 1);
                half3 c = SampleSceneColor(suv + off);
                return half4(c, saturate(shape * 4) * soft);
            }
            ENDHLSL
        }
    }
}
