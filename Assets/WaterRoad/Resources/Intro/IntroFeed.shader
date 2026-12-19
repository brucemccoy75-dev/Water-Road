// The opening terminal (TerminalIntro): the subject camera's picture as a grainy security feed, drawn by
// IMGUI (Graphics.DrawTexture). Scanlines, grain, colour fringing, a cold CCTV grade, vignette, a rolling
// brightness flicker, tearing bands (_Tear) and a red alarm wash (_Red). _Freeze greys a held frame.
Shader "Hidden/WaterRoad/IntroFeed"
{
    Properties
    {
        _MainTex ("Feed", 2D) = "black" {}
        _Grain ("Grain", Float) = 0.08
        _Tear ("Tear", Float) = 0
        _Red ("Red", Float) = 0
        _Freeze ("Freeze", Float) = 0
        _Lines ("Scanlines", Float) = 360
        _T ("Time", Float) = 0
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always Blend Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Grain, _Tear, _Red, _Freeze, _Lines, _T;

            float Hash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }

            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv;
                float band = floor(uv.y * 36.0);
                float tick = floor(_T * 18.0);
                float pick = step(1.0 - _Tear * 0.55, Hash(float2(band, tick)));
                uv.x += pick * (Hash(float2(band + 3.0, tick)) - 0.5) * 0.12 * _Tear;
                uv.x += sin(uv.y * 220.0 + _T * 40.0) * 0.0015 * _Tear;
                float ca = 0.0012 + _Tear * 0.008;
                float3 c;
                c.r = tex2D(_MainTex, uv + float2(ca, 0)).r;
                c.g = tex2D(_MainTex, uv).g;
                c.b = tex2D(_MainTex, uv - float2(ca, 0)).b;

                float lum = dot(c, float3(0.299, 0.587, 0.114));
                c = lerp(c, lum * float3(0.86, 1.0, 0.98), 0.35);           // cold security camera
                c = lerp(c, float3(lum * 1.25, lum * 0.16, lum * 0.13), saturate(_Red));
                c = lerp(c, lum.xxx * float3(0.85, 0.9, 0.95), _Freeze);
                c *= 0.88 + 0.12 * sin(i.uv.y * _Lines * 3.14159);          // scanlines
                c *= 0.96 + 0.04 * sin(_T * 7.0 + i.uv.y * 3.0);            // rolling flicker
                c += (Hash(i.uv * 913.0 + _T) - 0.5) * (_Grain + _Tear * 0.25);
                float2 d = i.uv - 0.5;
                c *= saturate(1.0 - dot(d, d) * 1.5);                       // vignette
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
