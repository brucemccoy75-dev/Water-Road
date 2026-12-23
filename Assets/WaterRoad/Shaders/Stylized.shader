// Water Road's lit shader for props, plants and people. Flat palette colour (or a texture), the
// main light with shadows, extra point lights, ambient from the gradient sky and SSAO, plus three
// stylized touches: a soft darkening towards an object's base (the "gradient palette" shading),
// a Fresnel rim light that makes figures read against grass and water, and wind sway for foliage
// (stronger the higher a vertex sits above the object's origin). Emission for architect tech.
Shader "WaterRoad/Stylized"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        _BaseMap ("Texture", 2D) = "white" {}
        _Smoothness ("Smoothness", Range(0, 1)) = 0.2
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 1)
        _Cutoff ("Alpha cut-off", Range(0, 1)) = 0
        _GradeHeight ("Base gradient height (m)", Float) = 3
        _GradeDark ("Base gradient darkening", Range(0, 1)) = 0.22
        _RimColor ("Rim colour", Color) = (1, 0.88, 0.7, 1)
        _RimStrength ("Rim strength", Range(0, 2)) = 0.25
        _RimPower ("Rim power", Range(0.5, 8)) = 3
        _Sway ("Wind sway (m at 10 m up)", Range(0, 1)) = 0
        _SwaySpeed ("Wind speed", Float) = 1.3
        _Dye ("Dye (colour; alpha = how much)", Color) = (1, 1, 1, 0)
        _DyeMid ("Dye: the texture's mean luminance", Float) = 0.2
        _Mute ("Mute toward the earthy world palette", Range(0, 1)) = 0
        _Grime ("Fabric grain and dirt (texture-space noise)", Range(0, 1)) = 0
        [Enum(None, 0, Blocks, 1, Shingles, 2, Leaves, 3, Boards, 4)] _Pattern ("Drawn-on pattern (world space)", Float) = 0
        _PatternSize ("Pattern: a course's height (m)", Float) = 0.6
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull (Off for leaf cards)", Float) = 2
        [HideInInspector] _Arrive ("Being downloaded into place (EstateScene sets it on the estate's materials)", Range(0, 1)) = 0
        [HideInInspector] _DitherFade ("Whole-object see-through (own body, a canopy at the lens)", Range(0, 1)) = 0
        [HideInInspector] _SeeCircle ("Camera see-through circle round the player (set per object by CameraFade)", Range(0, 1)) = 0
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _BaseColor, _EmissionColor, _RimColor, _Dye;
    half _DyeMid;
    half _Mute, _Grime;
    half _Smoothness, _Cutoff, _GradeHeight, _GradeDark, _RimStrength, _RimPower, _Sway, _SwaySpeed;
    half _DitherFade, _SeeCircle;
    half _Pattern, _PatternSize;
    half _Arrive;
    CBUFFER_END

    TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
    // Extra ambient, linear, set globally by DungeonMood under the hill (zero everywhere else).
    half3 _WRAmbientAdd;

    // See-through for the camera (World/CameraFade.cs): a screen-door dither that drops a growing
    // share of pixels in a 4x4 ordered pattern. Used by every pass but the shadow caster, so the
    // depth the lighting reads matches what is drawn and the shadow stays.
    //  - _DitherFade fades the whole object evenly (your own body with the camera pressed close, a
    //    canopy the camera sits in).
    //  - _SeeCircle (Bruce 12-15) opens a soft round window on screen round the player instead: only
    //    the part of a tree or bush that is in front of you and near you on screen thins out, with a
    //    feathered edge, and the rest of it stays solid. The circle is measured in metres at the
    //    player's distance, so it keeps the same size round the body however far the camera is.
    static const float kBayer4[16] =
    {
         0.0 / 16,  8.0 / 16,  2.0 / 16, 10.0 / 16,
        12.0 / 16,  4.0 / 16, 14.0 / 16,  6.0 / 16,
         3.0 / 16, 11.0 / 16,  1.0 / 16,  9.0 / 16,
        15.0 / 16,  7.0 / 16, 13.0 / 16,  5.0 / 16
    };
    // The player's chest (xyz) and whether the circle is on (w), set globally by CameraFade.
    float4 _WRSeeAt;
    static const float kSeeInner = 0.75;   // m: fully open inside this
    static const float kSeeOuter = 1.7;    // m: solid again past this (soft edge in between)
    static const float kSeeMax = 0.9;      // the middle keeps a faint trace, so you still see it's there

    half SeeCircle(float3 world)
    {
        if (_SeeCircle <= 0 || _WRSeeAt.w <= 0) return 0;
        float3 vf = TransformWorldToView(world);
        float3 vp = TransformWorldToView(_WRSeeAt.xyz);
        float df = max(0.05, -vf.z), dp = max(0.05, -vp.z);
        // Only what stands between the camera and you; the trunk behind you stays. Leaves level with
        // your chest still thin (you often stand inside a canopy or a bush), fully from 0.15 m in front,
        // and nothing from 0.35 m behind (a trunk you stand against keeps its bark).
        half front = saturate((dp - df + 0.35) / 0.5);
        // Offset from the chest on screen, in metres at your distance; a little taller than wide.
        float2 o = vf.xy * (dp / df) - vp.xy;
        o.y *= 0.8;
        half ring = 1 - smoothstep(kSeeInner, kSeeOuter, length(o));
        return _SeeCircle * kSeeMax * ring * front;
    }

    void DitherClip(float4 positionCS, float3 world)
    {
        half fade = max(_DitherFade, SeeCircle(world));
        if (fade <= 0) return;
        uint2 p = (uint2)positionCS.xy % 4;
        clip(kBayer4[p.y * 4 + p.x] + 1.0 / 32 - fade);
    }

    // People blending into the world: Mute pulls colours toward a warm, greyed earth tone (the terrain's
    // palette), Grime breaks flat painted areas with a fine fabric grain and soft dirt blotches. Both
    // work in texture space so the pattern stays put on the cloth while the figure animates.
    float WRHash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
    float WRNoise(float2 p)
    {
        float2 i = floor(p), f = frac(p);
        f = f * f * (3 - 2 * f);
        return lerp(lerp(WRHash(i), WRHash(i + float2(1, 0)), f.x), lerp(WRHash(i + float2(0, 1)), WRHash(i + 1), f.x), f.y);
    }
    half3 BlendIn(half3 c, float2 uv)
    {
        if (_Grime > 0)
        {
            float grain = WRNoise(uv * 420) * 0.6 + WRNoise(uv * 160) * 0.4;   // weave-sized speckle
            float dirt = WRNoise(uv * 9) * 0.65 + WRNoise(uv * 23) * 0.35;      // soft stains
            c *= 1 + _Grime * ((grain - 0.5) * 0.22 - smoothstep(0.45, 0.85, dirt) * 0.22);
        }
        if (_Mute > 0)
        {
            half lum = dot(c, half3(0.2126, 0.7152, 0.0722));
            c = lerp(c, lum * half3(1.1, 1.0, 0.8), _Mute);
        }
        return c;
    }

    // Courses of stone, shingles, clipped leaves or boards for big plain walls (the Reborn estate, 12-23), drawn
    // in world space so the models need no texture coordinates. It fades out before it can shimmer in the distance.
    half3 WRPattern(half3 c, float3 w, float3 n)
    {
        if (_Pattern < 0.5) return c;
        float3 a = abs(n);
        float along = a.x > a.z ? w.z : w.x;
        float s = max(_PatternSize, 0.05);
        if (_Pattern > 2.5 && _Pattern < 3.5)
        {
            float2 p = a.y > max(a.x, a.z) ? w.xz : float2(along, w.y);
            float px = max(fwidth(p.x), fwidth(p.y));
            float big = WRNoise(p * 2.1 / s), mid = WRNoise(p * 7.0 / s + 17), fine = WRNoise(p * 21.0 / s + 5);
            mid = lerp(mid, 0.5, saturate(px * 7 / s - 0.4)); fine = lerp(fine, 0.5, saturate(px * 21 / s - 0.4));
            float k = big * 0.35 + mid * 0.35 + fine * 0.5;
            return c * lerp(0.5, 1.5, k) * lerp(half3(1, 1, 1), half3(1.12, 1.04, 0.8), big);
        }
        float2 p = _Pattern > 3.5 ? float2(w.y, along) : float2(along, w.y);
        float wide = _Pattern > 3.5 ? 14.0 : _Pattern > 1.5 ? 1.1 : 2.1;
        float row = floor(p.y / s);
        float u = p.x / (s * wide) + WRHash(float2(row, 3.7)) * 7;
        float2 cell = float2(floor(u), row);
        float2 f = float2(frac(u) * s * wide, frac(p.y / s) * s);
        float tone = WRHash(cell + 0.37);
        float px = max(fwidth(p.x), fwidth(p.y));
        float gap = _Pattern < 1.5 ? 0.028 : 0.014;
        float2 e = min(f, float2(s * wide, s) - f);
        if (_Pattern > 1.5 && _Pattern < 2.5) e.y = f.y;                       // a shingle's lower edge only
        float joint = 1 - smoothstep(gap, gap + 0.02 + px, min(e.x, e.y));
        float shade = lerp(0.84, 1.14, tone);
        if (_Pattern > 1.5 && _Pattern < 2.5) shade *= lerp(1.12, 0.86, f.y / s);
        shade = lerp(shade, 0.6, joint * 0.75);
        shade *= 0.94 + 0.12 * WRNoise(p * 5);
        float far = saturate(px / s * 3 - 0.5);
        shade = lerp(shade, 0.97, far);
        shade *= 0.88 + 0.24 * WRNoise(float2(along, w.y) * 0.23);             // slow stains, near and far
        return c * shade;
    }

    // The estate downloaded into place (Cutscene/EstateScene.cs). Everything past a plane (_WRArrive: its direction and
    // how far along) isn't there yet: a little beyond it only a cyan lattice stands, further on nothing. The edge comes
    // in blocks and glows for a moment. Only materials marked _Arrive, inside a box, while the scene has it switched on.
    float4 _WRArrive;
    float4 _WRArriveParm;   // on, how far the lattice runs ahead (m), a block's size (m), a tick that makes it flicker
    float4 _WRArriveBox;    // x and z from, x and z to
    half WRArrive(float3 w)
    {
        if (_Arrive < 0.5 || _WRArriveParm.x < 0.5) return 0;
        float3 dx = ddx(w), dy = ddy(w);
        float3 n = abs(normalize(cross(dx, dy) + 1e-9));
        float px = max(length(dx), length(dy));
        if (any(w.xz < _WRArriveBox.xy) || any(w.xz > _WRArriveBox.zw)) return 0;
        float s = _WRArriveParm.z;
        float3 cell = floor(w / s);
        float d = dot(w, _WRArrive.xyz) - _WRArrive.w + (WRHash(cell.xz + cell.y * 17.31) - 0.5) * s * 3;
        if (d <= 0) return saturate(1 + d / (s * 2)) * 0.85;
        float pitch = s * 3;
        float3 f = frac(w / pitch);
        float3 l = min(f, 1 - f) * pitch;                                  // metres to the nearest line across each axis
        float wide = max(s * 0.07, px * 0.7);
        bool lit = (l.x < wide && n.x < 0.7) || (l.y < wide && n.y < 0.7) || (l.z < wide && n.z < 0.7);
        float there = 1 - d / max(_WRArriveParm.y, 0.01);
        clip(lit && WRHash(floor(w.xz / pitch) + floor(w.y / pitch) * 7.7 + _WRArriveParm.w) < there * 1.4 ? 1 : -1);
        return 1;
    }

    // Wind: a slow lean plus a quicker flutter, phase from where the object stands.
    float3 Sway(float3 posOS, float3 posWS)
    {
        if (_Sway <= 0) return posWS;
        float3 origin = TransformObjectToWorld(float3(0, 0, 0));
        float h = max(0, posWS.y - origin.y);
        float k = _Sway * (h * h) / 100.0;
        float t = _Time.y * _SwaySpeed;
        float ph = dot(origin.xz, float2(0.13, 0.17));
        float lean = sin(t + ph) * 0.7 + sin(t * 0.37 + ph * 1.7) * 0.5;
        float flutter = sin(t * 4.1 + dot(posWS.xz, float2(1.3, 1.7))) * 0.15;
        posWS.x += (lean + flutter) * k;
        posWS.z += (lean * 0.4 + flutter) * k * 0.6;
        return posWS;
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Cull [_Cull]

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "WRFog.hlsl"
            #include "WRCarry.hlsl"

            struct A { float4 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float grade : TEXCOORD3;
                float fog : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            V vert(A a)
            {
                V v = (V)0;
                UNITY_SETUP_INSTANCE_ID(a);
                UNITY_TRANSFER_INSTANCE_ID(a, v);
                float3 w = TransformObjectToWorld(a.pos.xyz);
                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                v.grade = saturate((w.y - origin.y) / max(0.01, _GradeHeight));
                w = Sway(a.pos.xyz, w);
                v.world = w;
                v.normal = TransformObjectToWorldNormal(a.normal);
                v.pos = TransformWorldToHClip(w);
                v.uv = TRANSFORM_TEX(a.uv, _BaseMap);
                v.fog = ComputeFogFactor(v.pos.z);
                return v;
            }

            half4 frag(V v, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(v);
                DitherClip(v.pos, v.world);
                half arriving = WRArrive(v.world);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, v.uv);
                half4 albedo = tex * _BaseColor;
                // Dye (worn gear on the modular people): the texture's light and shade, recoloured. The mean
                // luminance comes out as the dye colour; _Dye.a blends it over the texture's own colours.
                half lum = dot(tex.rgb, half3(0.2126, 0.7152, 0.0722));
                albedo.rgb = lerp(albedo.rgb, saturate(min(lum / max(_DyeMid, 0.005), 2.2) * _Dye.rgb), _Dye.a);
                clip(albedo.a - _Cutoff);
                albedo.rgb = WRPattern(albedo.rgb, v.world, v.normal);
                albedo.rgb = BlendIn(albedo.rgb, v.uv);
                albedo.rgb *= lerp(1 - _GradeDark, 1, v.grade);

                float3 n = normalize(v.normal) * (front ? 1 : -1);
                float3 view = normalize(GetWorldSpaceViewDir(v.world));
                float2 screenUV = GetNormalizedScreenSpaceUV(v.pos);

                half ao = 1;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor aof = GetScreenSpaceAmbientOcclusion(screenUV);
                    ao = aof.indirectAmbientOcclusion;
                #endif

                // Ambient from the sky's gradient (spherical harmonics).
                half3 color = (SampleSH(n) + _WRAmbientAdd) * albedo.rgb * ao;

                Light sun = GetMainLight(TransformWorldToShadowCoord(v.world), v.world, half4(1, 1, 1, 1));   // with the cloud-shadow cookie
                half ndl = saturate(dot(n, sun.direction));
                half3 lit = sun.color * (sun.shadowAttenuation * sun.distanceAttenuation);
                color += albedo.rgb * lit * ndl;
                float3 hv = normalize(sun.direction + view);
                half spec = pow(saturate(dot(n, hv)), exp2(10 * _Smoothness + 1)) * _Smoothness * 0.6;
                color += lit * spec * ndl;

                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = v.world;
                    inputData.normalizedScreenSpaceUV = screenUV;
                    uint count = GetAdditionalLightsCount();
                    #if USE_CLUSTER_LIGHT_LOOP
                    UNITY_LOOP for (uint li = 0; li < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); li++)
                    {
                        Light l = GetAdditionalLight(li, v.world, half4(1, 1, 1, 1));
                        color += albedo.rgb * l.color * l.distanceAttenuation * l.shadowAttenuation * saturate(dot(n, l.direction));
                    }
                    #endif
                    LIGHT_LOOP_BEGIN(count)
                        Light l = GetAdditionalLight(lightIndex, v.world, half4(1, 1, 1, 1));
                        color += albedo.rgb * l.color * l.distanceAttenuation * l.shadowAttenuation * saturate(dot(n, l.direction));
                    LIGHT_LOOP_END
                #endif

                color += albedo.rgb * WR_CarryLight(v.world, n) * lerp(0.7, 1, ao);   // the light you carry

                // Rim: a warm edge where the surface turns away from the eye, brighter on the lit side.
                half rim = pow(1 - saturate(dot(n, view)), _RimPower) * _RimStrength;
                color += _RimColor.rgb * rim * (0.35 + 0.65 * ndl * sun.shadowAttenuation) * (0.5 + 0.5 * Luminance(sun.color));

                color += _EmissionColor.rgb;
                color = lerp(color, half3(0.5, 2.6, 3.1), arriving);
                color = WR_ApplyFog(color, v.world);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct A { float4 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; };
            V vert(A a)
            {
                V v;
                UNITY_SETUP_INSTANCE_ID(a);
                float3 w = Sway(a.pos.xyz, TransformObjectToWorld(a.pos.xyz));
                float3 n = TransformObjectToWorldNormal(a.normal);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 ld = normalize(_LightPosition - w);
                #else
                    float3 ld = _LightDirection;
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(w, n, ld));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                v.pos = cs;
                v.world = w;
                v.uv = TRANSFORM_TEX(a.uv, _BaseMap);
                return v;
            }
            half4 frag(V v) : SV_Target
            {
                WRArrive(v.world);
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, v.uv).a * _BaseColor.a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; };
            V vert(A a)
            {
                V v;
                UNITY_SETUP_INSTANCE_ID(a);
                v.world = Sway(a.pos.xyz, TransformObjectToWorld(a.pos.xyz));
                v.pos = TransformWorldToHClip(v.world);
                v.uv = TRANSFORM_TEX(a.uv, _BaseMap);
                return v;
            }
            half frag(V v) : SV_Target
            {
                DitherClip(v.pos, v.world);
                WRArrive(v.world);
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, v.uv).a * _BaseColor.a - _Cutoff);
                return v.pos.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct A { float4 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 normal : TEXCOORD0; float2 uv : TEXCOORD1; float3 world : TEXCOORD2; };
            V vert(A a)
            {
                V v;
                UNITY_SETUP_INSTANCE_ID(a);
                v.world = Sway(a.pos.xyz, TransformObjectToWorld(a.pos.xyz));
                v.pos = TransformWorldToHClip(v.world);
                v.normal = TransformObjectToWorldNormal(a.normal);
                v.uv = TRANSFORM_TEX(a.uv, _BaseMap);
                return v;
            }
            half4 frag(V v) : SV_Target
            {
                DitherClip(v.pos, v.world);
                WRArrive(v.world);
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, v.uv).a * _BaseColor.a - _Cutoff);
                return half4(NormalizeNormalPerPixel(v.normal), 0);
            }
            ENDHLSL
        }
    }
    Fallback "Universal Render Pipeline/Lit"
}
