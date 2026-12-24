// The car crash (CrashIntro): the road, the car, the invention and the driver, seen by the scene's own two cameras.
// It carries its own dusk: sky light, a low sun, a moon, two headlights, the invention's glow and fog, all given by
// CrashIntro each frame, so nothing of the game's own light, time of day or weather reaches it. The light model and
// tone curve are the ones the approved mock-up used (Tools/crash-intro/scene.js, three.js).
// _Kind: 0 lit, 1 its own colour, 2 sky, 3 the river, 4 headlight beams, 5 a picture as it is (the mirror).
// _Body: 1 the driver, cut away above the collar for the driver's own eyes; 2 seen only in the mirror; 3 seen only by their own eyes (the arms).
Shader "WaterRoad/CrashSet"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _Tint ("Tint (linear)", Vector) = (1, 1, 1, 1)
        _Emit ("Glow (linear)", Vector) = (0, 0, 0, 0)
        _Rough ("Roughness", Float) = 1
        _Metal ("Metal", Float) = 0
        _Kind ("Kind", Float) = 0
        _Body ("Body", Float) = 0
        _Fog ("Fog", Float) = 1
        _Cut ("Cut out below", Float) = 0
        _VC ("Vertex colours", Float) = 0
        _Src ("Src", Float) = 1
        _Dst ("Dst", Float) = 0
        _ZW ("ZWrite", Float) = 1
        _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "CrashSet"
            Tags { "LightMode"="UniversalForward" }
            Blend [_Src] [_Dst]
            ZWrite [_ZW]
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _BaseColor, _Tint, _Emit;
            float _Rough, _Metal, _Kind, _Body, _Fog, _Cut, _VC, _Src, _Dst, _ZW, _Cull;
            CBUFFER_END

            // Set by CrashIntro for the whole scene.
            float4 _CrSpotPos[2], _CrSpotDir[2];    // xyz, intensity in pos.w
            float4 _CrPointPos[2], _CrPointCol[2];  // pos.w = range, col.w = decay
            float4 _CrEye;                          // xyz the driver's eyes, w exposure
            float4x4 _CrCarInv;
            float _CrBeam;

            struct A { float4 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float4 col : COLOR; };
            struct V { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float2 uv : TEXCOORD2; float3 col : TEXCOORD3; float3 obj : TEXCOORD4; };

            V vert(A a)
            {
                V v;
                v.world = TransformObjectToWorld(a.pos.xyz);
                v.normal = TransformObjectToWorldNormal(a.normal);
                v.pos = TransformWorldToHClip(v.world);
                v.uv = a.uv;
                v.col = _VC > 0.5 ? a.col.rgb : float3(1, 1, 1);
                v.obj = a.pos.xyz;
                return v;
            }

            float3 ToS(float3 c) { c = max(c, 0); return c <= 0.0031308 ? c * 12.92 : 1.055 * pow(c, 1.0 / 2.4) - 0.055; }
            float3 ToL(float3 c) { c = max(c, 0); return c <= 0.04045 ? c / 12.92 : pow((c + 0.055) / 1.055, 2.4); }
            float Hash2(float2 p) { return frac(sin(dot(p, float2(12.9, 78.2))) * 43758.5); }
            float Hash3(float3 p) { return frac(sin(dot(p, float3(12.9, 78.2, 37.7))) * 43758.5); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash2(i), Hash2(i + float2(1, 0)), f.x), lerp(Hash2(i + float2(0, 1)), Hash2(i + float2(1, 1)), f.x), f.y);
            }

            // The filmic curve (ACES as three.js fits it), exposure included.
            float3 Tone(float3 c)
            {
                c *= _CrEye.w / 0.6;
                c = float3(dot(c, float3(0.59719, 0.35458, 0.04823)), dot(c, float3(0.07600, 0.90834, 0.01566)), dot(c, float3(0.02840, 0.13383, 0.83777)));
                c = (c * (c + 0.0245786) - 0.000090537) / (c * (0.983729 * c + 0.4329510) + 0.238081);
                c = float3(dot(c, float3(1.60475, -0.53108, -0.07367)), dot(c, float3(-0.10208, 1.10813, -0.00605)), dot(c, float3(-0.00327, -0.07276, 1.07602)));
                return saturate(c);
            }

            float3 Lit(float3 n, float3 view, float3 l, float3 light, float3 diff, float3 f0, float a2)
            {
                float nl = saturate(dot(n, l));
                float3 h = normalize(l + view);
                float nh = saturate(dot(n, h)), vh = saturate(dot(view, h)), nv = saturate(dot(n, view));
                float3 f = f0 + (1.0 - f0) * exp2((-5.55473 * vh - 6.98316) * vh);
                float g = 0.5 / max(nl * sqrt(a2 + (1 - a2) * nv * nv) + nv * sqrt(a2 + (1 - a2) * nl * nl), 1e-5);
                float d = nh * nh * (a2 - 1.0) + 1.0;
                return light * nl * (diff / PI + f * g * a2 / (PI * d * d));
            }

            float Fade(float d, float range, float decay)
            {
                float w = saturate(1.0 - pow(d / range, 4.0));
                return w * w / max(pow(d, decay), 0.01);
            }

            half4 frag(V v, bool front : SV_IsFrontFace) : SV_Target
            {
                bool eyes = distance(_WorldSpaceCameraPos, _CrEye.xyz) < 0.004;
                if (_Body > 2.5) clip(eyes ? 1.0 : -1.0);
                else if (_Body > 0.5 && eyes)
                {
                    float3 c = mul(_CrCarInv, float4(v.world, 1)).xyz;
                    clip(_Body > 1.5 || (c.y > 1.03 && c.z < 0.13) ? -1.0 : 1.0);
                }
                float3 toCam = _WorldSpaceCameraPos - v.world;
                float3 view = normalize(toCam);

                if (_Kind > 4.5) return half4(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, float2(v.uv.x, 1.0 - v.uv.y)).rgb * _Tint.rgb, 1);
                if (_Kind > 3.5)
                {
                    float e = pow(abs(dot(normalize(v.normal), view)), 1.6);
                    return half4(ToL(float3(1, 0.86, 0.62) * _CrBeam * v.uv.y * v.uv.y * e), 1);
                }
                if (_Kind > 2.5)
                {
                    float2 w = float2(v.obj.x, -v.obj.z);
                    float a = Noise(float2(w.x * 0.05, w.y * 0.35)) * 0.6 + Noise(float2(w.x * 0.2, w.y * 1.1)) * 0.4;
                    float dusk = 1.0 - smoothstep(-420.0, -60.0, w.y);
                    return half4(ToL(lerp(float3(0.045, 0.06, 0.11), float3(0.75, 0.36, 0.24), smoothstep(0.35, 0.85, a) * dusk + 0.12)), 1);
                }
                if (_Kind > 1.5)
                {
                    float3 n = normalize(v.obj);
                    n.z = -n.z;
                    float y = n.y;
                    float3 c = lerp(float3(0.20, 0.17, 0.22), float3(0.07, 0.10, 0.20), smoothstep(-0.02, 0.22, y));
                    c = lerp(c, float3(0.012, 0.02, 0.055), smoothstep(0.15, 0.75, y));
                    float g = pow(max(0.0, dot(normalize(float3(n.x, 0.0001, n.z)), normalize(float3(0.35, 0, -1)))), 3.0);
                    c += float3(0.75, 0.30, 0.13) * g * exp(-abs(y - 0.01) * 11.0);
                    float3 q = floor(n * 230.0);
                    c += float3(0.7, 0.8, 1.0) * step(0.9975, Hash3(q)) * smoothstep(0.12, 0.4, y) * 0.6 * Hash3(q + 3.0);
                    return half4(ToL(c), 1);
                }

                float4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, v.uv);
                clip(tex.a - _Cut);
                float3 albedo = tex.rgb * _BaseColor.rgb * _Tint.rgb * v.col;
                float alpha = tex.a * _Tint.a;
                float3 col = albedo;
                if (_Kind < 0.5)
                {
                    float3 n = normalize(v.normal) * (front ? 1.0 : -1.0);
                    float3 diff = albedo * (1.0 - _Metal), f0 = lerp(float3(0.04, 0.04, 0.04), albedo, _Metal);
                    float a2 = pow(max(_Rough, 0.0525), 4.0);
                    // Sky and ground light, the last of the sun, the moon (colours linear).
                    col = diff / PI * 0.85 * lerp(float3(0.0116, 0.0103, 0.0144), float3(0.1589, 0.2384, 0.4793), n.y * 0.5 + 0.5) + _Emit.rgb * tex.rgb;
                    col += Lit(n, view, normalize(float3(35, 14, 100)), float3(1, 0.3231, 0.1070) * 0.6, diff, f0, a2);
                    col += Lit(n, view, normalize(float3(40, 60, 20)), float3(0.2747, 0.4342, 1) * 0.55, diff, f0, a2);
                    for (int i = 0; i < 2; i++)
                    {
                        float3 to = _CrSpotPos[i].xyz - v.world;
                        float d = length(to);
                        to /= d;
                        float cone = smoothstep(0.92106, 1.0, dot(-to, _CrSpotDir[i].xyz));
                        if (cone > 0) col += Lit(n, view, to, float3(1, 0.7913, 0.5089) * _CrSpotPos[i].w * cone * Fade(d, 190.0, 1.25), diff, f0, a2);
                        to = _CrPointPos[i].xyz - v.world;
                        d = length(to);
                        if (d < _CrPointPos[i].w) col += Lit(n, view, to / d, _CrPointCol[i].rgb * Fade(d, _CrPointPos[i].w, _CrPointCol[i].w), diff, f0, a2);
                    }
                }
                col = ToS(Tone(col));
                float f = 0.0052 * length(toCam);
                col = lerp(col, float3(0.1686, 0.2078, 0.3137), _Fog * (1.0 - exp(-f * f)));
                return half4(ToL(col), alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
