// Graphics Plus: heat haze. Hot air shimmering above flames: the finished picture is
// displaced by a moving ripple inside a column above each flame. The mod passes up to eight
// flames each frame, already in screen space.
Shader "Hidden/GraphicsPlus/Heat Haze"
{
    Properties
    {
        _MainTex ("", 2D) = "black" {}
    }

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            // Per flame: xy = where the flame is on screen (0..1), z = its size in screen
            // heights, w = how strong (0 = unused).
            float4 _Flames[8];
            float _HazeStrength;   // displacement in screen heights at full strength

            half4 Frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv;
                float aspect = _MainTex_TexelSize.z / max(_MainTex_TexelSize.w, 1.0);
                float amount = 0.0;
                [unroll]
                for (int k = 0; k < 8; k++)
                {
                    float4 flame = _Flames[k];
                    float2 d = uv - flame.xy;
                    d.x *= aspect;
                    // A column rising from the flame: narrow at the base, wider and fading higher up.
                    float height = flame.z * 2.6;
                    float rise = saturate(d.y / height);
                    float width = flame.z * (0.45 + 0.55 * rise);
                    float across = d.x / max(width, 1e-4);
                    float inside = saturate(1.0 - across * across) * saturate(d.y / (flame.z * 0.15) + 1.0) * (1.0 - rise);
                    amount += inside * flame.w;
                }
                amount = saturate(amount);
                if (amount <= 0.0) return tex2D(_MainTex, uv);

                // Ripples that rise: two waves crossing, moving up the screen.
                float t = _Time.y;
                float2 p = float2(uv.x * aspect, uv.y);
                float2 ripple;
                ripple.x = sin(p.y * 95.0 - t * 7.0 + sin(p.x * 60.0 + t * 1.3) * 1.7);
                ripple.y = sin(p.y * 70.0 - t * 5.5 + p.x * 41.0) * 0.6;
                float2 offset = ripple * amount * _HazeStrength;
                offset.x /= aspect;
                return tex2D(_MainTex, uv + offset);
            }
            ENDCG
        }
    }
    Fallback Off
}
