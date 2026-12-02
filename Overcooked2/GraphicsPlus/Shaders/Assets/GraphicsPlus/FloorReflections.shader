// Graphics Plus: Floor Reflections. The kitchen floor (and only the floor: level, at the
// kitchen's floor height, inside the kitchen) reflects what stands on it: chefs, counters,
// pans. Found by marching the reflected view ray across the depth of the picture, so only what
// is on screen can be reflected; reflections fade out towards the screen's edges and with
// distance from the floor.
Shader "Hidden/GraphicsPlus/Floor Reflections"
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
            #include "GraphicsPlusScreen.cginc"

            // x = floor height, y = how far either side still counts as floor, z = strength,
            // w = how far rays travel (metres).
            float4 _Floor;
            float4 _KitchenMin;   // xz = the kitchen's corner
            float4 _KitchenMax;

            static const int Steps = 28;

            half4 Frag(v2f_img i) : SV_Target
            {
                half4 colour = tex2D(_MainTex, i.uv);
                float2 duv = DepthUV(i.uv);
                float depth = EyeDepth(duv);
                float3 world = WorldPosition(duv, depth);

                // Only the floor.
                if (abs(world.y - _Floor.x) > _Floor.y) return colour;
                float2 inside = min(world.xz - _KitchenMin.xz, _KitchenMax.xz - world.xz);
                float margin = saturate(min(inside.x, inside.y) / 0.75);
                if (margin <= 0.0) return colour;
                float3 dx = ddx(world), dy = ddy(world);
                float3 n = normalize(cross(dy, dx));
                if (abs(n.y) < 0.92) return colour;

                float3 view = normalize(world - _GPCameraPos.xyz);
                float3 ray = float3(view.x, -view.y, view.z);   // mirrored in the floor
                float jitter = Noise(i.pos.xy);

                half3 found = 0;
                float weight = 0;
                float travelled = 0.05;
                float stepLength = _Floor.w / Steps;
                [loop]
                for (int k = 0; k < Steps; k++)
                {
                    travelled += stepLength * (0.6 + 0.8 * frac(jitter + k * 0.618));
                    float3 p = world + ray * travelled;
                    float3 toP = p - _GPCameraPos.xyz;
                    float pDepth = dot(toP, _GPCameraForward.xyz);
                    if (pDepth <= 0.1) break;
                    // Where p is on screen: the same corner rays, inverted.
                    float3 local = toP / pDepth;     // world ray with unit view depth
                    float2 suv = float2(
                        dot(local - _GPRayBL.xyz, _GPRayBR.xyz - _GPRayBL.xyz) / dot(_GPRayBR.xyz - _GPRayBL.xyz, _GPRayBR.xyz - _GPRayBL.xyz),
                        dot(local - _GPRayBL.xyz, _GPRayTL.xyz - _GPRayBL.xyz) / dot(_GPRayTL.xyz - _GPRayBL.xyz, _GPRayTL.xyz - _GPRayBL.xyz));
                    if (any(suv < 0.0) || any(suv > 1.0)) break;
                    float sceneDepth = EyeDepth(suv);
                    float behind = pDepth - sceneDepth;
                    if (behind > 0.02 && behind < 0.8)
                    {
                        found = tex2Dlod(_MainTex, float4(PictureUV(suv), 0, 0)).rgb;
                        float2 edge = min(suv, 1.0 - suv);
                        weight = saturate(min(edge.x, edge.y) * 8.0) * (1.0 - travelled / _Floor.w);
                        break;
                    }
                }

                // A little Fresnel: stronger the flatter the view, but never faint from above.
                float fresnel = lerp(0.5, 1.0, pow(1.0 - abs(view.y), 3.0));
                float amount = saturate(weight * fresnel * _Floor.z * margin * 1.2);
                colour.rgb = lerp(colour.rgb, found, amount);
                return colour;
            }
            ENDCG
        }
    }
    Fallback Off
}
