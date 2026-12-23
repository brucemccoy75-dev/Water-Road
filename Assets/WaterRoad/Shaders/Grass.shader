// Water Road's grass, flowers, reeds and moss tufts, drawn as GPU-instanced terrain details.
// Meshes carry vertex colour: rgb = a colour multiplier (flowers carry their petal colour), alpha = how
// far up the blade (0 root, 1 tip), which drives the root-to-tip colour and how much the wind bends it.
// Colour comes from the same large-scale drift as the ground (Ground.hlsl), plus dry patches, so grass
// and soil match. Gusts roll across in the wind's direction and lift the colour a touch. Blades shrink
// away near the draw distance instead of popping, and bend aside around the local player.
// Receives shadows, casts none (cheap, and reads cleaner in a stylized world).
Shader "WaterRoad/Grass"
{
    Properties
    {
        _BaseColor ("Root colour", Color) = (0.33, 0.4, 0.17, 1)
        _TipColor ("Tip colour", Color) = (0.79, 0.77, 0.44, 1)
        _DryColor ("Dry patch colour", Color) = (0.79, 0.64, 0.35, 1)
        _DryAmount ("Dry patches", Range(0, 1)) = 0.35
        _UseMacro ("Take the ground's colour drift", Range(0, 1)) = 1
        _WindStrength ("Wind bend (m at 1 m)", Range(0, 1)) = 0.28
        _WindSpeed ("Wind speed", Float) = 1
        _FadeDistance ("Shrink out by (m)", Float) = 75
        _Translucency ("Back-light glow", Range(0, 1)) = 0.35
        _GustBright ("Gust brightening", Range(0, 0.5)) = 0.12
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Ground.hlsl"

    CBUFFER_START(UnityPerMaterial)
    half4 _BaseColor, _TipColor, _DryColor;
    half _DryAmount, _UseMacro, _WindStrength, _WindSpeed, _FadeDistance, _Translucency, _GustBright;
    CBUFFER_END
    // Extra ambient, linear, set globally by World/DungeonMood (the estate's grounds, night sight).
    half3 _WRAmbientAdd;

    float4 _WR_Pusher;     // xyz = the local player's feet, w = push radius (0 = none)
    float _WR_GrassFade;   // a global override of the draw-out distance (0 = use the material's)

    struct A { float4 pos : POSITION; float3 normal : NORMAL; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };

    // The bent world position of a vertex, plus the gust at its root (for colour).
    float3 Bend(A a, out float gust, out float3 origin)
    {
        origin = TransformObjectToWorld(float3(0, 0, 0));
        float3 w = TransformObjectToWorld(a.pos.xyz);
        float h = a.color.a;
        // Shrink toward the root near the draw distance.
        float fadeAt = _WR_GrassFade > 0 ? _WR_GrassFade : _FadeDistance;
        float d = distance(GetCameraPositionWS(), origin);
        float s = 1 - smoothstep(fadeAt * 0.7, fadeAt, d);
        w = origin + (w - origin) * s;
        float3 wind = WR_Wind(origin.xz + (w.xz - origin.xz) * 0.3, _WindStrength, _WindSpeed);
        gust = wind.z;
        float bend = h * h;
        float2 push = wind.xy * bend;
        // Step aside around the player.
        if (_WR_Pusher.w > 0)
        {
            float2 away = origin.xz - _WR_Pusher.xz;
            float dl = length(away);
            float k = (1 - smoothstep(_WR_Pusher.w * 0.4, _WR_Pusher.w, dl)) * step(abs(origin.y - _WR_Pusher.y), 2);
            push += (away / max(dl, 0.01)) * k * 0.45 * bend * step(0.001, _WindStrength);   // props (no wind) stay put
        }
        w.xz += push;
        w.y -= dot(push, push) * 0.35 * h;   // bending shortens the blade a little
        return w;
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "WRFog.hlsl"
            #include "WRCarry.hlsl"

            struct V
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                half4 color : TEXCOORD1;   // rgb = final albedo, a = height up the blade
                float fog : TEXCOORD2;
                float3 normal : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            V vert(A a)
            {
                V v = (V)0;
                UNITY_SETUP_INSTANCE_ID(a);
                UNITY_TRANSFER_INSTANCE_ID(a, v);
                float gust; float3 origin;
                float3 w = Bend(a, gust, origin);
                v.world = w;
                v.pos = TransformWorldToHClip(w);
                v.fog = ComputeFogFactor(v.pos.z);
                // Normals lean up, so a field lights like the ground it grows from, not like 1000 cards.
                v.normal = normalize(lerp(TransformObjectToWorldNormal(a.normal), float3(0, 1, 0), 0.65));

                half3 col = lerp(_BaseColor.rgb, _TipColor.rgb, a.color.a);
                float dry = smoothstep(0.55, 0.8, WR_Fbm(origin.xz / 14.0 + 31.7)) * _DryAmount;
                col = lerp(col, _DryColor.rgb * lerp(0.75, 1.0, a.color.a), dry);
                col *= a.color.rgb;
                col *= lerp(half3(1, 1, 1), WR_MacroTint(origin.xz), _UseMacro);
                col *= 0.9 + WR_Hash(origin.xz * 3.1) * 0.2;           // each clump a touch different
                col *= 1 + gust * _GustBright * a.color.a;              // gusts flash the tips
                v.color = half4(col, a.color.a);
                return v;
            }

            half4 frag(V v) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(v);
                half3 albedo = v.color.rgb;
                float3 n = normalize(v.normal);
                float2 screenUV = GetNormalizedScreenSpaceUV(v.pos);
                half ao = lerp(0.55, 1, v.color.a);   // self-shadowed roots
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor aof = GetScreenSpaceAmbientOcclusion(screenUV);
                    ao *= aof.indirectAmbientOcclusion;
                #endif
                half3 color = (SampleSH(n) + _WRAmbientAdd) * albedo * ao;
                Light sun = GetMainLight(TransformWorldToShadowCoord(v.world), v.world, half4(1, 1, 1, 1));
                // Shadow only: the main light's distanceAttenuation is unity_LightData.z, a per-draw value
                // that instanced terrain details never get (it reads 0), so it blacked out every blade.
                half3 lit = sun.color * sun.shadowAttenuation;
                half ndl = saturate(dot(n, sun.direction) * 0.7 + 0.3);   // wrapped, blades are thin
                color += albedo * lit * ndl;
                // Back-light: tips glow when you look toward the sun through them.
                float3 view = normalize(GetWorldSpaceViewDir(v.world));
                half back = pow(saturate(dot(-view, sun.direction)), 4) * _Translucency * v.color.a;
                color += albedo * lit * back;
                color += albedo * WR_CarryLight(v.world, n) * ao;   // the light you carry
                color = WR_ApplyFog(color, v.world);
                return half4(color, 1);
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
            struct V { float4 pos : SV_POSITION; };
            V vert(A a)
            {
                V v;
                UNITY_SETUP_INSTANCE_ID(a);
                float g; float3 o;
                v.pos = TransformWorldToHClip(Bend(a, g, o));
                return v;
            }
            half frag(V v) : SV_Target { return v.pos.z; }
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
            struct V { float4 pos : SV_POSITION; float3 normal : TEXCOORD0; };
            V vert(A a)
            {
                V v;
                UNITY_SETUP_INSTANCE_ID(a);
                float g; float3 o;
                v.pos = TransformWorldToHClip(Bend(a, g, o));
                v.normal = float3(0, 1, 0);
                return v;
            }
            half4 frag(V v) : SV_Target { return half4(v.normal, 0); }
            ENDHLSL
        }
    }
}
