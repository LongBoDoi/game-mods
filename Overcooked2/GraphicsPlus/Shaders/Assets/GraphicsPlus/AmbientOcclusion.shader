// Graphics Plus: Better AO. Ambient occlusion measured in metres around each point, with its
// surface direction rebuilt from the depth of its neighbours: corners, the base of counters and
// the ground under chefs and pans darken, flat floors don't. Applied to the opaque scene before
// transparent effects (smoke, fire) and before the game's colour grading.
//   0: estimate (into a texture), 1-2: blur across then down (keeping edges), 3: apply.
Shader "Hidden/GraphicsPlus/Ambient Occlusion"
{
    Properties
    {
        _MainTex ("", 2D) = "black" {}
    }

    CGINCLUDE
    #include "GraphicsPlusScreen.cginc"

    sampler2D _AOTex;
    float4 _AOTex_TexelSize;
    // x = radius (metres), y = strength, z = samples, w = how far away it fades out (metres).
    float4 _AOParams;
    float2 _BlurStep;

    static const int MaxSamples = 16;
    static const float3 Kernel[16] =
    {
        float3( 0.5381, 0.1856, 0.4319), float3( 0.1379, 0.2486, 0.4430),
        float3( 0.3371, 0.5679, 0.0057), float3(-0.6999,-0.0451, 0.0019),
        float3( 0.0689,-0.1598, 0.8547), float3( 0.0560, 0.0069, 0.1843),
        float3(-0.0146, 0.1402, 0.0762), float3( 0.0100,-0.1924, 0.0344),
        float3(-0.3577,-0.5301, 0.4358), float3(-0.3169, 0.1063, 0.0158),
        float3( 0.0103,-0.5869, 0.0046), float3(-0.0897,-0.4940, 0.3287),
        float3( 0.7119,-0.0154, 0.0918), float3(-0.0533, 0.0596, 0.5411),
        float3( 0.0352,-0.0631, 0.5460), float3(-0.4776, 0.2847, 0.0271)
    };

    // The surface direction from the nearer of each pair of neighbours (no halo at edges).
    float3 ViewNormal(float2 duv, float3 p)
    {
        float2 t = abs(_MainTex_TexelSize.xy);
        float3 l = ViewPosition(duv - float2(t.x, 0), EyeDepth(duv - float2(t.x, 0)));
        float3 r = ViewPosition(duv + float2(t.x, 0), EyeDepth(duv + float2(t.x, 0)));
        float3 d = ViewPosition(duv - float2(0, t.y), EyeDepth(duv - float2(0, t.y)));
        float3 u = ViewPosition(duv + float2(0, t.y), EyeDepth(duv + float2(0, t.y)));
        float3 dx = abs(r.z - p.z) < abs(p.z - l.z) ? r - p : p - l;
        float3 dy = abs(u.z - p.z) < abs(p.z - d.z) ? u - p : p - d;
        return normalize(cross(dy, dx));
    }

    half4 FragEstimate(v2f_img i) : SV_Target
    {
        float2 duv = DepthUV(i.uv);
        float depth = EyeDepth(duv);
        if (depth > _AOParams.w) return half4(1, depth, 0, 0);
        float3 p = ViewPosition(duv, depth);
        float3 n = ViewNormal(duv, p);
        if (dot(n, p) > 0) n = -n;   // face the camera

        float angle = Noise(i.pos.xy) * 6.2831853;
        float s, c;
        sincos(angle, s, c);
        float3 random = float3(c, s, 0);
        float3 tangent = normalize(random - n * dot(random, n));
        float3 bitangent = cross(n, tangent);
        float3x3 tbn = float3x3(tangent, bitangent, n);

        int count = (int)_AOParams.z;
        float radius = _AOParams.x;
        float occlusion = 0.0;
        [unroll]
        for (int k = 0; k < MaxSamples; k++)
        {
            if (k >= count) break;
            // Never along the surface itself: there depth precision alone decides, which
            // draws stripes on flat floors seen at an angle.
            float3 dir = Kernel[k];
            float len = length(dir);
            dir = normalize(float3(dir.xy, max(dir.z, 0.35 * len))) * len;
            float3 offset = mul(dir, tbn);
            float scale = lerp(0.2, 1.0, (k + 1.0) / MaxSamples);
            float3 q = p + offset * radius * scale;
            float2 quv = ViewToUV(q);
            float sceneDepth = EyeDepth(quv);
            float range = saturate(radius / max(abs(p.z - sceneDepth), 1e-3));
            float bias = 0.03 + 0.004 * p.z;
            occlusion += (sceneDepth < q.z - bias ? 1.0 : 0.0) * range;
        }
        occlusion /= max(count, 1);
        float fade = saturate((_AOParams.w - depth) / (_AOParams.w * 0.3));
        float ao = 1.0 - occlusion * _AOParams.y * fade;
        return half4(saturate(ao), depth, 0, 0);
    }

    // Blur that keeps the edges of things: neighbours at another depth count less.
    half4 FragBlur(v2f_img i) : SV_Target
    {
        half2 centre = tex2D(_AOTex, i.uv).rg;
        float total = 1.0;
        float sum = centre.r;
        [unroll]
        for (int k = 1; k <= 4; k++)
        {
            float2 o = _BlurStep * k;
            half2 a = tex2D(_AOTex, i.uv + o).rg;
            half2 b = tex2D(_AOTex, i.uv - o).rg;
            float wa = exp(-k * k * 0.12) * saturate(1.0 - abs(a.g - centre.g) / (centre.g * 0.04 + 0.01));
            float wb = exp(-k * k * 0.12) * saturate(1.0 - abs(b.g - centre.g) / (centre.g * 0.04 + 0.01));
            sum += a.r * wa + b.r * wb;
            total += wa + wb;
        }
        return half4(sum / total, centre.g, 0, 0);
    }

    half4 FragApply(v2f_img i) : SV_Target
    {
        half4 colour = tex2D(_MainTex, i.uv);
        half ao = tex2D(_AOTex, i.uv).r;   // made from this picture, so the same way up
        colour.rgb *= ao;
        return colour;
    }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragEstimate
            #pragma target 3.0
        ENDCG }

        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragBlur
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
