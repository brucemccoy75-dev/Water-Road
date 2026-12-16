// A stylized sky: a three-stop gradient (zenith, horizon, below the horizon) with a soft glow
// and a small disc around the sun (the moon at night), and stars at night. Atmosphere drives the
// colours per biome and time of day on a runtime copy.
Shader "WaterRoad/GradientSky"
{
    Properties
    {
        _Top ("Zenith", Color) = (0.36, 0.56, 0.76, 1)
        _Horizon ("Horizon", Color) = (0.78, 0.83, 0.82, 1)
        _Bottom ("Below horizon", Color) = (0.62, 0.66, 0.66, 1)
        _SunColor ("Sun glow", Color) = (1, 0.84, 0.6, 1)
        _SunDir ("Direction to the sun", Vector) = (0.4, 0.55, 0.7, 0)
        _HorizonSharp ("Horizon sharpness", Range(0.5, 8)) = 2.6
        _GlowSize ("Glow size", Range(1, 64)) = 7
        _GlowStrength ("Glow strength", Range(0, 2)) = 0.55
        _DiscSize ("Disc size", Range(100, 5000)) = 1400
        _Stars ("Stars (night)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Top, _Horizon, _Bottom, _SunColor;
            float4 _SunDir;
            half _HorizonSharp, _GlowSize, _GlowStrength, _DiscSize, _Stars;
            CBUFFER_END

            struct A { float4 pos : POSITION; };
            struct V { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            V vert(A a)
            {
                V v;
                v.pos = TransformObjectToHClip(a.pos.xyz);
                v.dir = a.pos.xyz;
                return v;
            }

            half4 frag(V v) : SV_Target
            {
                float3 d = normalize(v.dir);
                float up = d.y;
                half3 c;
                if (up >= 0)
                    c = lerp(_Horizon.rgb, _Top.rgb, pow(saturate(up), 1.0 / _HorizonSharp));
                else
                    c = lerp(_Horizon.rgb, _Bottom.rgb, saturate(-up * 6));
                float3 s = normalize(_SunDir.xyz);
                float cs = saturate(dot(d, s));
                c += _SunColor.rgb * pow(cs, _GlowSize) * _GlowStrength;
                c += _SunColor.rgb * smoothstep(1 - 1.0 / _DiscSize, 1 - 0.6 / _DiscSize, cs) * 1.6;
                // Stars at night (Atmosphere fades them in with the dark): one in a few hundred cells of a fine
                // grid over the sky holds a small soft point, fading out toward the horizon.
                if (_Stars > 0.001 && up > 0)
                {
                    float3 p = d * 260.0;
                    float3 ip = floor(p);
                    float3 fp = frac(p) - 0.5;
                    float hsh = frac(sin(dot(ip, float3(12.9898, 78.233, 37.719))) * 43758.5453);
                    float star = step(0.9965, hsh) * saturate(1 - length(fp) * 2.6);
                    c += star * _Stars * saturate(up * 4) * (0.55 + 0.45 * frac(hsh * 91.7));
                }
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
