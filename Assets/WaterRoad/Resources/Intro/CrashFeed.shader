// The car crash's picture on the screen (CrashIntro, drawn by IMGUI): blur with the turn of the head, a soft glow
// round the lights, edges that close in while the invention has the driver's eyes, grain, the white of the hit and
// the fades. Pass 1 and 2 make the small blurred copy the glow comes from.
Shader "Hidden/WaterRoad/CrashFeed"
{
    Properties
    {
        _MainTex ("Picture", 2D) = "black" {}
        _Glow ("Glow", 2D) = "black" {}
        _Edge ("Edges", Float) = 0.55
        _Flash ("Flash", Float) = 0
        _Black ("Black", Float) = 0
        _T ("Time", Float) = 0
        _Half ("Half view (tan)", Vector) = (1, 1, 0, 0)
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex, _Glow;
    float4 _MainTex_TexelSize, _Half, _Step;
    float4x4 _Turn;     // from this frame's view to the last one's
    float _Edge, _Flash, _Black, _T;
    float Hash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }
    ENDCG
    SubShader
    {
        Cull Off ZWrite Off ZTest Always Blend Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            fixed4 frag(v2f_img i) : SV_Target
            {
                float3 ray = mul((float3x3)_Turn, float3((i.uv * 2 - 1) * _Half.xy, 1));
                float2 was = ray.xy / max(ray.z, 0.05) / _Half.zw * 0.5 + 0.5;
                float2 d = clamp((was - i.uv) * 0.6, -0.16, 0.16);
                float jit = Hash(i.uv * 517.0 + _T);
                float3 c = 0;
                for (int k = 0; k < 10; k++) c += LinearToGammaSpace(tex2Dlod(_MainTex, float4(saturate(i.uv + d * ((k + jit) / 10.0)), 0, 0)).rgb);
                c = c / 10.0 + tex2D(_Glow, i.uv).rgb * 0.5;
                float2 p = (i.uv - 0.5) * float2(1, _MainTex_TexelSize.w / _MainTex_TexelSize.z);
                float inner = 0.35 * _MainTex_TexelSize.w / _MainTex_TexelSize.z;
                c = lerp(c, float3(0.008, 0.012, 0.031), saturate((length(p) - inner) / (0.58 - inner)) * _Edge);
                c = lerp(c, float3(1, 0.98, 0.94), _Flash);
                float n = 0.5 + (Hash(floor(i.uv * _MainTex_TexelSize.zw * 0.5) + floor(_T * 30.0) * 7.0) - 0.5) * 0.35;
                c = lerp(c, c < 0.5 ? 2 * c * n : 1 - 2 * (1 - c) * (1 - n), 0.16);
                return fixed4(saturate(c) * (1 - _Black), 1);    // the screen the GUI draws on takes display values
            }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target
            {
                float3 c = 0;
                for (int x = 0; x < 2; x++) for (int y = 0; y < 2; y++) c += LinearToGammaSpace(tex2D(_MainTex, i.uv + (float2(x, y) * 2 - 1) * _MainTex_TexelSize.xy).rgb);
                return float4(saturate((c * 0.25 * 0.72 - 0.5) * 2.6 + 0.5), 1);
            }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target
            {
                float3 c = 0;
                float w = 0;
                for (int k = -6; k <= 6; k++) { float g = exp(-k * k / 14.0); c += tex2D(_MainTex, i.uv + _Step.xy * k * _MainTex_TexelSize.xy).rgb * g; w += g; }
                return float4(c / w, 1);
            }
            ENDCG
        }
    }
}
