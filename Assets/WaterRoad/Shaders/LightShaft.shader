// A cheap shaft of sunlight for the clearings: an additive ribbon whose vertex alpha fades toward its
// ends, faded further by a soft edge across its width and when the camera is close (so walking
// through one never shows a slab), and by fog. No depth write; nothing is lit or shadowed by it.
Shader "WaterRoad/LightShaft"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.9, 0.65, 0.12)
        _NearFade ("Fade within (m)", Float) = 6
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "WRFog.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            half _NearFade;
            CBUFFER_END

            struct A { float4 pos : POSITION; half4 col : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; half4 col : COLOR; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; float fog : TEXCOORD2; };

            V vert(A a)
            {
                UNITY_SETUP_INSTANCE_ID(a);
                V v;
                v.ws = TransformObjectToWorld(a.pos.xyz);
                v.pos = TransformWorldToHClip(v.ws);
                v.col = a.col;
                v.uv = a.uv;
                v.fog = ComputeFogFactor(v.pos.z);
                return v;
            }

            half4 frag(V v) : SV_Target
            {
                half across = 1 - abs(v.uv.x * 2 - 1);
                across = across * across;
                half near = saturate((distance(v.ws, _WorldSpaceCameraPos) - 1.5) / _NearFade);
                half a = _Color.a * v.col.a * across * near;
                half3 c = _Color.rgb * a;
                c *= WR_FogFade(v.ws);
                return half4(c, 0);
            }
            ENDHLSL
        }
    }
}
