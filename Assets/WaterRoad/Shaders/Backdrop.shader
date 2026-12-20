// The valley walls beyond the play area (12-17, "Give the world depth"): huge, unreachable mountains
// drawn only as far silhouettes. Vertex colours, plain sun and sky light, no shadows, Water Road fog.
Shader "WaterRoad/Backdrop"
{
    Properties
    {
        _Tint ("Tint", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+10" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Backdrop"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "WRFog.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            CBUFFER_END

            struct A { float4 pos : POSITION; float3 normal : NORMAL; half4 color : COLOR; };
            struct V { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; half4 color : COLOR; };

            V vert(A a)
            {
                V v;
                v.world = TransformObjectToWorld(a.pos.xyz);
                v.normal = TransformObjectToWorldNormal(a.normal);
                v.pos = TransformWorldToHClip(v.world);
                v.color = a.color * _Tint;
                return v;
            }

            half4 frag(V v) : SV_Target
            {
                // Faceted (12-20): the face normal from screen derivatives, half blended with the smooth one, so
                // ridges catch the sun on one side and fall into shade on the other (it was one flat grey wall).
                float3 fn = normalize(cross(ddy(v.world), ddx(v.world)));
                if (dot(fn, v.normal) < 0) fn = -fn;
                float3 n = normalize(lerp(normalize(v.normal), fn, 0.6));
                Light sun = GetMainLight();
                half ndl = saturate(dot(n, sun.direction) * 0.9 + 0.1);
                half3 color = v.color.rgb * (SampleSH(n) * 0.85 + sun.color * ndl);
                return half4(WR_ApplyFog(color, v.world), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 vert(float4 pos : POSITION) : SV_POSITION { return TransformObjectToHClip(pos.xyz); }
            half frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}
