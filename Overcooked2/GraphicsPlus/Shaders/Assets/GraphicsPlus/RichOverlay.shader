// Graphics Plus: Rich Materials. A second, additive layer drawn over a moving object's own
// material (chefs, food, pans, plates): glossy highlights from the sun and every real-time light,
// reflections of the kitchen (its reflection probe) on smooth and metal surfaces, and a soft rim.
// The game's own shading underneath is untouched, so chef colours, highlights and burnt food
// still work as the game draws them. Reads the same properties as Team17's materials:
// _DiffuseMap, _Roughness, _Metallic, or the packed map _SAORRoughnessGMetallicBAO.
Shader "GraphicsPlus/Rich Overlay"
{
    Properties
    {
        _DiffuseMap ("Diffuse", 2D) = "white" {}
        _SAORRoughnessGMetallicBAO ("Roughness (R) Metallic (G) AO (B)", 2D) = "white" {}
        _UsePacked ("Use packed map", Float) = 0
        _Roughness ("Roughness", Range(0, 1)) = 0.6
        _Metallic ("Metallic", Range(0, 1)) = 0
        _RichSkin ("Skin or cloth (less gloss, more rim)", Float) = 0
    }

    CGINCLUDE
    #include "UnityCG.cginc"
    #include "Lighting.cginc"
    #include "AutoLight.cginc"

    sampler2D _DiffuseMap;
    float4 _DiffuseMap_ST;
    sampler2D _SAORRoughnessGMetallicBAO;
    float _UsePacked;
    float _Roughness;
    float _Metallic;
    float _RichSkin;
    // x = highlights, y = reflections, z = rim (set by the mod for every material at once).
    float4 _GraphicsPlusRich;
    // The kitchen filmed from its middle (the mod's own cubemap, so the game's materials keep
    // their own reflections), and how many mip levels it has.
    samplerCUBE _GraphicsPlusReflections;
    float _GraphicsPlusReflectionMips;

    struct Surface
    {
        half3 albedo;
        half roughness;
        half metallic;
        half occlusion;
    };

    Surface Read(float2 uv)
    {
        Surface s;
        s.albedo = tex2D(_DiffuseMap, uv).rgb;
        half4 packed = tex2D(_SAORRoughnessGMetallicBAO, uv);
        s.roughness = lerp(_Roughness, packed.r, _UsePacked);
        s.metallic = lerp(_Metallic, packed.g, _UsePacked);
        s.occlusion = lerp(1.0, packed.b, _UsePacked);
        s.roughness = clamp(lerp(s.roughness, max(s.roughness, 0.7), _RichSkin), 0.08, 1.0);
        return s;
    }

    // GGX highlight with a Schlick Fresnel, normalised the usual way.
    half3 Highlight(Surface s, half3 n, half3 v, half3 l, half3 colour)
    {
        half3 h = normalize(l + v);
        half nl = saturate(dot(n, l));
        half nh = saturate(dot(n, h));
        half lh = saturate(dot(l, h));
        half a = s.roughness * s.roughness;
        half a2 = a * a;
        half d = nh * nh * (a2 - 1.0) + 1.0;
        half D = a2 / (UNITY_PI * d * d + 1e-5);
        half k = a * 0.5;
        half vis = 0.25 / ((lh * lh) * (1.0 - k) + k);
        half3 f0 = lerp(half3(0.04, 0.04, 0.04), s.albedo, s.metallic);
        half3 F = f0 + (1.0 - f0) * pow(1.0 - lh, 5.0);
        return D * vis * F * nl * colour;
    }
    ENDCG

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "IgnoreProjector"="True" }

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Blend One One
            ZWrite Off
            ZTest LEqual

            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile_fwdbase nolightmap nodynlightmap nodirlightmap
            #pragma skip_variants VERTEXLIGHT_ON

            struct V2F
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                half3 normal : TEXCOORD2;
                SHADOW_COORDS(3)
            };

            V2F Vert(appdata_base v)
            {
                V2F o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.texcoord, _DiffuseMap);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                TRANSFER_SHADOW(o);
                return o;
            }

            half4 Frag(V2F i) : SV_Target
            {
                Surface s = Read(i.uv);
                half3 n = normalize(i.normal);
                half3 v = normalize(_WorldSpaceCameraPos - i.world);
                half nv = saturate(dot(n, v));
                half3 colour = 0;

                // The sun (or the main light).
                half shadow = SHADOW_ATTENUATION(i);
                half3 l = normalize(_WorldSpaceLightPos0.xyz);
                colour += Highlight(s, n, v, l, _LightColor0.rgb * shadow) * _GraphicsPlusRich.x * (1.0 - 0.6 * _RichSkin);

                // Reflections of the kitchen: strongest on smooth and metal surfaces, at grazing angles.
                half3 r = reflect(-v, n);
                half mip = s.roughness * (1.7 - 0.7 * s.roughness) * _GraphicsPlusReflectionMips;
                half3 env = texCUBElod(_GraphicsPlusReflections, float4(r, mip)).rgb;
                half3 f0 = lerp(half3(0.04, 0.04, 0.04), s.albedo, s.metallic);
                half smooth = 1.0 - s.roughness;
                half3 fresnel = f0 + (max(smooth.xxx, f0) - f0) * pow(1.0 - nv, 5.0);
                colour += env * fresnel * smooth * s.occlusion * _GraphicsPlusRich.y * (1.0 - 0.8 * _RichSkin);

                // A soft rim of sky light, so chefs and food stand out from the floor.
                half rim = pow(1.0 - nv, 4.0) * saturate(n.y * 0.5 + 0.6);
                colour += rim * unity_AmbientSky.rgb * _GraphicsPlusRich.z * (0.6 + 0.6 * _RichSkin);

                return half4(colour, 0);
            }
            ENDCG
        }

        Pass
        {
            Tags { "LightMode"="ForwardAdd" }
            Blend One One
            ZWrite Off
            ZTest LEqual

            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile_fwdadd_fullshadows

            struct V2F
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                half3 normal : TEXCOORD2;
                LIGHTING_COORDS(3, 4)
            };

            V2F Vert(appdata_base v)
            {
                V2F o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.texcoord, _DiffuseMap);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                TRANSFER_VERTEX_TO_FRAGMENT(o);
                return o;
            }

            half4 Frag(V2F i) : SV_Target
            {
                Surface s = Read(i.uv);
                half3 n = normalize(i.normal);
                half3 v = normalize(_WorldSpaceCameraPos - i.world);
                half3 l = normalize(UnityWorldSpaceLightDir(i.world));
                UNITY_LIGHT_ATTENUATION(attenuation, i, i.world);
                // Glints from fires, stoves and lamps on pans, plates and chefs.
                half3 colour = Highlight(s, n, v, l, _LightColor0.rgb * attenuation) * _GraphicsPlusRich.x * (1.0 - 0.6 * _RichSkin);
                return half4(colour, 0);
            }
            ENDCG
        }
    }
    Fallback Off
}
