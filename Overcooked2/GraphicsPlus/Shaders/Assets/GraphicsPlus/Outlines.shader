// Graphics Plus: ink outlines. Draws a line wherever the depth of the scene jumps (the edge of
// a chef, a counter, a pan against the floor) or bends sharply (a crease), in a darker shade of
// what is underneath, so the kitchen looks inked like a cartoon.
Shader "Hidden/GraphicsPlus/Outlines"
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
            sampler2D_float _CameraDepthTexture;

            // x = line width in pixels, y = how dark (0..1), z = depth jump that counts as an
            // edge (fraction of the distance), w = how far away lines fade out (metres).
            float4 _Ink;
            // Miniature's sharp band (x = near, y = far, metres; see the Miniature shader): lines
            // fade out where Miniature blurs, so they never sit sharp on a blurred tree.
            // x = 0, y = huge when Miniature is off.
            float4 _InkBand;

            float Depth(float2 uv)
            {
                return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv));
            }

            half4 Frag(v2f_img i) : SV_Target
            {
                half4 colour = tex2D(_MainTex, i.uv);
                float2 uv = i.uv;
                #if UNITY_UV_STARTS_AT_TOP
                if (_MainTex_TexelSize.y < 0.0) uv.y = 1.0 - uv.y;
                #endif

                float2 step = abs(_MainTex_TexelSize.xy) * _Ink.x;
                float c = Depth(uv);
                float l = Depth(uv - float2(step.x, 0));
                float r = Depth(uv + float2(step.x, 0));
                float d = Depth(uv - float2(0, step.y));
                float u = Depth(uv + float2(0, step.y));

                // Silhouettes: something nearer next to something further away.
                float jump = max(max(c - l, c - r), max(c - d, c - u)) / c;
                float edge = smoothstep(_Ink.z, _Ink.z * 2.0, jump);
                // Creases: the surface bends (second difference), weaker.
                float bend = (abs(l + r - 2.0 * c) + abs(d + u - 2.0 * c)) / c;
                edge = max(edge, smoothstep(_Ink.z * 0.8, _Ink.z * 2.0, bend) * 0.7);
                // Far scenery and the sky get no lines, nor what Miniature blurs.
                edge *= saturate((_Ink.w - c) / (_Ink.w * 0.25));
                // A silhouette's line lies on the far side of the edge; judge it by the nearer
                // thing that makes the edge (a blurred tree in front of the floor).
                float nearest = min(c, min(min(l, r), min(d, u)));
                float outside = max((_InkBand.x - nearest) / nearest, (c - _InkBand.y) / c);
                edge *= 1.0 - saturate(outside * 12.0);

                half3 ink = colour.rgb * (1.0 - _Ink.y) * half3(0.85, 0.8, 0.9);
                colour.rgb = lerp(colour.rgb, ink, edge);
                return colour;
            }
            ENDCG
        }
    }
    Fallback Off
}
