// The arrival flight (ArrivalFlight): the inside of the network cord the subject is sent down. Drawn from
// inside (no culling), unlit, no fog. uv.x goes round the tube, uv.y is metres along it (0 at the far end,
// _Len at the open mouth on the riverbed). Dark lanes, cyan packets racing toward the mouth, a ring every
// few metres, and the last metres burning to white: the light at the end of the cord. The cap over the
// mouth has uv.y past _Len, so it is pure light.
Shader "WaterRoad/IntroCord"
{
    Properties
    {
        _Len ("Length", Float) = 50
        _Glow ("Glow", Color) = (0.37, 0.95, 1, 1)
        _Speed ("Packet speed", Float) = 26
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "IntroCord"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float _Len, _Speed;
            half4 _Glow;
            CBUFFER_END

            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            float Hash(float n) { return frac(sin(n * 12.9898) * 43758.5453); }

            V vert(A a)
            {
                V v;
                v.pos = TransformObjectToHClip(a.pos.xyz);
                v.uv = a.uv;
                return v;
            }

            half4 frag(V v) : SV_Target
            {
                float around = v.uv.x, d = v.uv.y;
                if (d > _Len + 0.5) return half4(3, 3.2, 3.2, 1);
                const float lanes = 36.0;
                float k = floor(around * lanes);
                float inLane = abs(frac(around * lanes) - 0.5);
                half3 col = half3(0.006, 0.014, 0.03);
                // The lane walls: faint lines between the strands.
                col += _Glow.rgb * 0.07 * step(0.46, inLane);
                // Packets: dashes running down each strand at its own speed toward the mouth.
                float sp = _Speed * (0.7 + Hash(k) * 0.8);
                float dash = frac((d - _Time.y * sp) * 0.09 + Hash(k + 3.1));
                half packet = smoothstep(0.93, 0.992, dash) * (1.0 - smoothstep(0.992, 1.0, dash));
                packet *= 1.0 - smoothstep(0.1, 0.24, inLane);
                col += _Glow.rgb * packet * (1.6 + Hash(k + 7.0));
                // A bright packet now and then, white hot.
                half hot = step(0.93, Hash(k + floor((d - _Time.y * sp) * 0.09 + Hash(k + 3.1)) * 17.0)) * packet;
                col += hot * 2.5;
                // Rings every 7 m, slightly braided.
                float ring = abs(frac((d + sin(around * 6.2832 * 3.0) * 0.25) / 7.0) - 0.5);
                col += _Glow.rgb * smoothstep(0.47, 0.5, ring) * 0.9;
                // The mouth: the last metres burn out to white.
                half mouth = smoothstep(_Len - 14.0, _Len, d);
                col = lerp(col, half3(2.6, 2.9, 3.0), mouth * mouth);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
