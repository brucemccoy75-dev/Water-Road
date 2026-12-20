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
        _Skyline ("Painted far ranges", Range(0, 1)) = 1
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
            half _HorizonSharp, _GlowSize, _GlowStrength, _DiscSize, _Stars, _Skyline;
            CBUFFER_END

            half4 _WRFogWarm, _WRFogCool;   // Atmosphere's haze colours (globals, linear)

            // ---- The painted skyline (Bruce 12-20, "can't we just paint a skyline"): three ranges of far
            // mountains drawn in the sky itself, behind everything, in the haze's own colours. Each is a ridge
            // outline round the horizon (noise sampled on a circle, so no seam), flat-toned, with soft facets
            // carried down from the crest on the sun's side and snow on the highest tops.
            float SkHash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float SkNoise(float2 p)
            {
                float2 i = floor(p), f = p - i;
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = SkHash(i), b = SkHash(i + float2(1, 0)), c = SkHash(i + float2(0, 1)), d = SkHash(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }
            // Height of a range's crest (degrees above the horizon) at azimuth az (radians).
            float SkRidge(float az, float4 shape, float seed, int octaves)
            {
                // shape: x base, y height, z frequency, w sharpness (0 rounded, 1 knife ridges)
                float h = 0.0, w = 1.0, tot = 0.0, f = shape.z;
                float2 c = float2(cos(az), sin(az));
                [unroll] for (int o = 0; o < 5; o++)
                {
                    if (o >= octaves) break;
                    float n = SkNoise(c * f + float2(seed * 7.3 + o * 13.1, seed * 3.9 + o * 5.7));
                    float r = 1.0 - abs(n * 2.0 - 1.0);
                    h += lerp(n, r * r, shape.w) * w;
                    tot += w; w *= 0.5; f *= 2.03;
                }
                return shape.x + shape.y * h / tot;
            }
            float SkSlope(float az, float4 shape, float seed)
            {
                const float d = 0.026;
                return (SkRidge(az + d, shape, seed, 3) - SkRidge(az - d, shape, seed, 3)) / (2.0 * d);
            }
            half3 SkRange(half3 c, float az, float el, float pxDeg, float4 shape, float seed, half haze, half dark, half snow,
                          float sunSide, half3 hor)
            {
                if (el > shape.x + shape.y + 1.0) return c;
                float top = SkRidge(az, shape, seed, 5);
                float below = top - el;
                half cover = saturate(below / max(pxDeg, 1e-4) + 0.5);
                if (cover <= 0.0) return c;
                // Facets: the crest's slope carried down diagonally away from the sun, both ways blended so
                // there is no line where the sun swaps sides.
                float k = 0.0122 * below;
                float fR = tanh(-SkSlope(az - k, shape, seed) * 0.08), fL = tanh(SkSlope(az + k, shape, seed) * 0.08);
                float fac = lerp(fL, fR, saturate(sunSide * 1.5 + 0.5)) * exp(-below / 9.0);
                half lit = saturate(0.55 + 0.38 * fac);
                half3 rock = _WRFogCool.rgb * (0.82 - dark);
                half3 col = lerp(rock * 0.78, rock * 0.55 + _WRFogWarm.rgb * 0.45, lit);
                if (snow > 0.0)
                {
                    half sn = saturate((3.2 + (SkNoise(float2(az * 60.0, el * 0.4 + seed)) - 0.5) * 3.0 - below) / 1.2) * saturate((top - 11.5) / 3.0);
                    col = lerp(col, half3(0.88, 0.9, 0.93) * (0.75 + 0.35 * lit) * max(_WRFogWarm.rgb, _WRFogCool.rgb), sn * snow);
                }
                half hz = saturate(haze + (1.0 - haze) * 0.55 * saturate(1.0 - (el + 4.0) / 18.0));
                col = lerp(col, hor, hz);
                return lerp(c, col, cover);
            }

            #define SK_BACK float4(4.0, 13.0, 1.5, 0.5)
            #define SK_MID  float4(2.0, 8.5, 2.4, 0.35)
            #define SK_NEAR float4(0.5, 5.5, 3.2, 0.2)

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
                // The painted far ranges (over the stars' lowest band, under the sun's glow and disc).
                half skyCover = 0;
                if (_Skyline > 0.5 && up < 0.55)
                {
                    float el = degrees(asin(clamp(up, -1.0, 1.0)));
                    float az = atan2(d.x, d.z);
                    float pxDeg = max(fwidth(el), 0.01);
                    float2 sd = normalize(_SunDir.xz + float2(1e-4, 0));
                    float sunSide = sin(atan2(sd.x, sd.y) - az);   // + when the sun is to the right
                    // None over the open Sea at the west end: it runs out into the haze with no far shore.
                    half open = 1.0 - smoothstep(0.55, 0.85, -d.x);
                    half3 m = c;
                    // Calm, low ranges (12-20 test: 26-degree knife ridges read as busy): crests mostly 6-12 degrees,
                    // still clear of the in-map edge mountains from the hill.
                    m = SkRange(m, az, el, pxDeg, SK_BACK, 1.0, 0.62, 0.0, 1.0, sunSide, _Horizon.rgb);
                    m = SkRange(m, az, el, pxDeg, SK_MID, 2.0, 0.42, 0.07, 0.0, sunSide, _Horizon.rgb);
                    m = SkRange(m, az, el, pxDeg, SK_NEAR, 3.0, 0.28, 0.15, 0.0, sunSide, _Horizon.rgb);
                    c = lerp(c, m, open);
                    skyCover = open * saturate((max(SkRidge(az, SK_BACK, 1.0, 3), max(SkRidge(az, SK_MID, 2.0, 3), SkRidge(az, SK_NEAR, 3.0, 3))) + 0.5 - el) / 1.5);
                }
                // Stars at night (Atmosphere fades them in with the dark): one in a few hundred cells of a fine
                // grid over the sky holds a small soft point, fading out toward the horizon.
                if (_Stars > 0.001 && up > 0)
                {
                    float3 p = d * 260.0;
                    float3 ip = floor(p);
                    float3 fp = frac(p) - 0.5;
                    float hsh = frac(sin(dot(ip, float3(12.9898, 78.233, 37.719))) * 43758.5453);
                    float star = step(0.9965, hsh) * saturate(1 - length(fp) * 2.6);
                    c += star * _Stars * saturate(up * 4) * (1 - skyCover) * (0.55 + 0.45 * frac(hsh * 91.7));
                }
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
