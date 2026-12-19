// The opening terminal (TerminalIntro): the subject on the Architect's test stage. One shader for the
// body and the floor under it, with no scene lights, fog or shadows, so the stage looks the same at any
// time of day. Above _Holo nothing is drawn; between _Solid and _Holo the body is a cyan lattice with a
// bright leading edge (the "wireframe"); below _Solid it is its own texture under a fixed studio key light.
// Heights are metres above _Base (the stage floor). _Glitch tears the body sideways in bands.
// _Shadow 1 turns a quad into the soft contact shadow on the void floor (uv radial, fades to _VoidColor).
Shader "WaterRoad/IntroSubject"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _HoloColor ("Holo Color", Color) = (0.37, 0.95, 1, 1)
        _VoidColor ("Void Color", Color) = (0.86, 0.88, 0.87, 1)
        _Base ("Floor height", Float) = 0
        _Solid ("Solid up to", Float) = 10
        _Holo ("Lattice up to", Float) = 10
        _Glitch ("Glitch", Float) = 0
        _Shadow ("Is shadow", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "IntroSubject"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _HoloColor, _VoidColor;
            float _Base, _Solid, _Holo, _Glitch, _Shadow;
            CBUFFER_END

            struct A { float4 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float2 uv : TEXCOORD2; };

            float Hash(float n) { return frac(sin(n) * 43758.5453); }

            V vert(A a)
            {
                V v;
                float3 w = TransformObjectToWorld(a.pos.xyz);
                // Tear: some horizontal bands jump sideways for a frame or two.
                float band = floor(w.y * 9.0) + floor(_Time.y * 24.0) * 13.0;
                float jump = step(0.72, Hash(band)) * (Hash(band + 7.0) - 0.5);
                w.x += jump * _Glitch * 0.22;
                v.world = w;
                v.normal = TransformObjectToWorldNormal(a.normal);
                v.pos = TransformWorldToHClip(w);
                v.uv = TRANSFORM_TEX(a.uv, _BaseMap);
                return v;
            }

            half4 frag(V v) : SV_Target
            {
                if (_Shadow > 0.5)
                {
                    float r = length(v.uv - 0.5) * 2.0;
                    half dark = (1.0 - smoothstep(0.0, 1.0, r)) * 0.42;
                    return half4(_VoidColor.rgb * (1.0 - dark), 1);
                }
                float h = v.world.y - _Base;
                clip(_Holo - h);
                float3 n = normalize(v.normal);
                float3 view = normalize(GetCameraPositionWS() - v.world);
                half fres = pow(1.0 - saturate(dot(n, view)), 2.0);

                if (h > _Solid)
                {
                    // The lattice: thin lines on a 7 cm world grid, plus the silhouette.
                    float3 g = abs(frac(v.world * 14.0) - 0.5);
                    half grid = step(0.43, max(max(g.x, g.y), g.z));
                    half edge = 1.0 - saturate((_Holo - h) / 0.05);
                    half on = max(max(grid, step(0.6, fres)), edge);
                    clip(on - 0.5);
                    return half4(_HoloColor.rgb * (0.75 + fres * 0.6 + edge * 1.8), 1);
                }

                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, v.uv) * _BaseColor;
                float3 key = normalize(float3(0.45, 0.8, 0.55));
                float3 fill = normalize(float3(-0.6, 0.3, 0.4));
                half light = 0.62 + saturate(dot(n, key)) * 0.75 + saturate(dot(n, fill)) * 0.18;
                half3 col = tex.rgb * light + fres * 0.22;
                // The scan line where the skin is being laid down.
                half band = 1.0 - saturate((_Solid - h) / 0.06);
                col = lerp(col, _HoloColor.rgb * 1.6, band);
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
