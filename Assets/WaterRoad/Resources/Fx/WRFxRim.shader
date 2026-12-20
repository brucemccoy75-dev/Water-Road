// Recharge's body outline (World/Fx/FxOutline): the caster's own skinned meshes drawn once more, a hair larger,
// as an additive fresnel rim in HDR gold (or cyan) so the body is traced in light. _SweepY is a world height: only
// what is below it shows, with a bright band at the front, so the outline runs up the body from the feet.
// Lives in Resources so a build includes it.
Shader "WaterRoad/FxRim"
{
    Properties
    {
        [HDR] _Color ("Colour (HDR)", Color) = (3.2, 2.0, 0.7, 1)
        _Alpha ("Strength", Float) = 1
        _Push ("Push out along normals (m)", Float) = 0.012
        _Power ("Fresnel power", Float) = 3.2
        _SweepY ("Sweep front (world y)", Float) = 10000
        _Band ("Sweep front band (m)", Float) = 0.22
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "FxRim"
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            float _Alpha, _Push, _Power, _SweepY, _Band;
            CBUFFER_END

            struct A { float4 pos : POSITION; float3 n : NORMAL; };
            struct V { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 ws : TEXCOORD1; };

            V vert(A a)
            {
                V v;
                float3 n = TransformObjectToWorldNormal(a.n);
                v.ws = TransformObjectToWorld(a.pos.xyz) + n * _Push;
                v.n = n;
                v.pos = TransformWorldToHClip(v.ws);
                return v;
            }

            half4 frag(V v) : SV_Target
            {
                float3 view = normalize(GetWorldSpaceViewDir(v.ws));
                half rim = pow(1.0 - saturate(abs(dot(normalize(v.n), view))), _Power);
                half below = saturate((_SweepY - v.ws.y) / 0.04);
                half front = saturate(1.0 - abs(_SweepY - v.ws.y) / max(_Band, 1e-3));
                half a = below * rim + front * front * (0.12 + rim);   // edges only: no fill, so the body reads as traced, not gilded
                return half4(_Color.rgb * (a * _Alpha), 0);
            }
            ENDHLSL
        }
    }
}
