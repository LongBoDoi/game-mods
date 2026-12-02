// Graphics Plus: Light Shafts. Sunlight scattered by the air between the camera and the
// kitchen, shadowed by whatever blocks the sun (walls, trees, roofs, chefs), so beams fall
// through gaps and shadows have visible volume. What blocks the sun comes from the mod's own
// view from the sun (Sun Depth), so it works whatever the game's shadow settings.
//   0: march (half size), 1: blur, 2: add to the picture.
Shader "Hidden/GraphicsPlus/Light Shafts"
{
    Properties
    {
        _MainTex ("", 2D) = "black" {}
    }

    CGINCLUDE
    #include "GraphicsPlusScreen.cginc"

    sampler2D _GPSunDepth;
    float4x4 _GPSunWorldToLocal;
    float4 _GPSunRange;        // x = near, y = far, z = half the view's width (metres)
    sampler2D _ShaftTex;
    float4 _ShaftTex_TexelSize;
    // x = density, y = how far to march (metres).
    float4 _ShaftParams;
    float4 _ShaftLightDir;     // xyz = towards the sun
    float4 _ShaftColour;       // rgb = the sun's colour times strength
    float2 _BlurStep;

    // Lit (1) or in the sun's shadow (0). Outside the sun's view: lit.
    float Lit(float3 world)
    {
        float3 local = mul(_GPSunWorldToLocal, float4(world, 1)).xyz;
        float2 uv = local.xy / (2.0 * _GPSunRange.z) + 0.5;
        if (any(uv < 0.0) || any(uv > 1.0)) return 1.0;
        float depth = (local.z - _GPSunRange.x) / (_GPSunRange.y - _GPSunRange.x);
        float blocker = tex2Dlod(_GPSunDepth, float4(uv, 0, 0)).r;
        return depth <= blocker + 0.004 ? 1.0 : 0.0;
    }

    static const int Steps = 40;

    half4 FragMarch(v2f_img i) : SV_Target
    {
        float2 duv = DepthUV(i.uv);
        float depth = min(EyeDepth(duv), _ShaftParams.y);
        float3 ray = WorldRay(duv);
        float jitter = Noise(i.pos.xy);
        float lit = 0;
        [loop]
        for (int k = 0; k < Steps; k++)
        {
            float t = (k + jitter) / Steps * depth;
            lit += Lit(_GPCameraPos.xyz + ray * t);
        }
        lit /= Steps;
        // Light scattered towards the camera, more when looking towards the sun.
        float3 view = normalize(ray);
        float g = 0.35;
        float cosine = dot(view, _ShaftLightDir.xyz);
        float phase = (1.0 - g * g) / pow(1.0 + g * g - 2.0 * g * cosine, 1.5) * 0.25;
        float amount = lit * depth * _ShaftParams.x * phase;
        return half4(amount, lit, 0, 1);
    }

    half4 FragBlur(v2f_img i) : SV_Target
    {
        half2 sum = tex2D(_ShaftTex, i.uv).rg * 0.2270270;
        sum += tex2D(_ShaftTex, i.uv + _BlurStep * 1.3846154).rg * 0.3162162;
        sum += tex2D(_ShaftTex, i.uv - _BlurStep * 1.3846154).rg * 0.3162162;
        sum += tex2D(_ShaftTex, i.uv + _BlurStep * 3.2307692).rg * 0.0702703;
        sum += tex2D(_ShaftTex, i.uv - _BlurStep * 3.2307692).rg * 0.0702703;
        return half4(sum, 0, 1);
    }

    half4 FragApply(v2f_img i) : SV_Target
    {
        half4 colour = tex2D(_MainTex, i.uv);
        half2 shafts = tex2D(_ShaftTex, i.uv).rg;   // made from this picture, so the same way up
        // Air in the sun brightens; air in shadow a little less, so beams read as beams.
        colour.rgb += _ShaftColour.rgb * shafts.r;
        return colour;
    }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragMarch
            #pragma target 3.0
        ENDCG }

        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragBlur
            #pragma target 3.0
        ENDCG }

        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragApply
            #pragma target 3.0
        ENDCG }
    }
    Fallback Off
}
