// Graphics Plus: what the sun sees, for Light Shafts. A hidden camera looking down the sun's
// direction draws the kitchen with this shader in place of every material: each pixel keeps how
// far along the sun's direction the nearest surface is (0..1 of the camera's depth range).
Shader "Hidden/GraphicsPlus/Sun Depth"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            float4x4 _GPSunWorldToLocal;
            float4 _GPSunRange;   // x = near, y = far

            sampler2D _MainTex;
            float _Cutoff;

            struct V2F { float4 pos : SV_POSITION; float depth : TEXCOORD0; float2 uv : TEXCOORD1; };

            V2F Vert(appdata_base v)
            {
                V2F o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float z = mul(_GPSunWorldToLocal, float4(world, 1)).z;
                o.depth = (z - _GPSunRange.x) / (_GPSunRange.y - _GPSunRange.x);
                o.uv = v.texcoord.xy;
                return o;
            }

            float4 Frag(V2F i) : SV_Target
            {
                // Leaves and fences cut out of their texture let light through their gaps.
                if (_Cutoff > 0.0) clip(tex2D(_MainTex, i.uv).a - _Cutoff);
                return float4(i.depth, 0, 0, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
