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
                float3 n = normalize(lerp(normalize(v.normal), fn, 0.45));
                Light sun = GetMainLight();
                // Wrapped (12-20): faces turned from the sun fall into soft shade, not near-black slabs.
                half ndl = saturate(dot(n, sun.direction) * 0.6 + 0.4);
                half3 color = v.color.rgb * (SampleSH(n) * 0.85 + sun.color * ndl * 0.7);
                // Distance haze that ignores height (12-20): the shared fog thins on high ground, so the far snowy
                // peaks came out crisper than the near slopes. Here every range is hazier than the one before it.
                half3 fogCol;
                float f = WR_FogAmount(v.world, fogCol);
                float d = distance(v.world, _WorldSpaceCameraPos);
                // All of the far-range treatment below fades in over the first 300 m past the map's edge, so where the
                // backdrop meets the terrain both carry the same haze (a hard jagged line showed there otherwise).
                float2 outside = max(max(-v.world.xz, v.world.xz - float2(2000.0, 800.0)), 0.0);
                float w = saturate(length(outside) / 300.0);
                float fShared = f;
                float layered = (1.0 - exp(-max(d - 350.0, 0.0) * _WRFog.x * 1.1)) * min(_WRFog.w, 0.76);
                f = max(f, layered * (1.0 - _WRFog2.y));
                // The shared haze tops out at 90% here, which left the far ranges a flat pale band with no shape:
                // hold them at 84% so their ridges and shade still show through.
                f = min(f, lerp(0.84, 1.0, _WRFog2.y));
                // The far haze a little darker and cooler than the sky behind it, so the ranges stand against it.
                fogCol = lerp(fogCol, fogCol * half3(0.74, 0.8, 0.9), 0.85 * saturate((d - 500.0) / 1500.0) * (1.0 - _WRFog2.y) * w);
                // The haze itself takes the light (12-20): at 80% haze the rock's own shading was all but gone and the
                // far ranges read as one pale band, so sunlit faces glow a little and shaded ones dim, and every
                // ridge keeps its shape inside the haze.
                f = lerp(fShared, f, w);
                half lit = saturate(dot(n, sun.direction));
                half3 col = lerp(color, fogCol, f) * lerp(1.0, 0.78 + 0.4 * lit, f * 0.9 * w);
                return half4(col, 1);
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
