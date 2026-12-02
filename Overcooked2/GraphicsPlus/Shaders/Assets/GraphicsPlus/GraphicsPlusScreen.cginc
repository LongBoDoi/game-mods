// Graphics Plus: what the screen-space effects share. Positions come from the depth texture
// and four view rays the mod sets per camera (one per screen corner, scaled so that the ray's
// length along the view is 1), which works the same on every graphics API.
#ifndef GRAPHICSPLUS_SCREEN
#define GRAPHICSPLUS_SCREEN

#include "UnityCG.cginc"

sampler2D _MainTex;
float4 _MainTex_TexelSize;
sampler2D_float _CameraDepthTexture;

// World-space view rays at the corners: bottom-left, top-left, top-right, bottom-right.
float4 _GPRayBL, _GPRayTL, _GPRayTR, _GPRayBR;
// The same in the camera's own space (x right, y up, z forward, z = 1).
float4 _GPViewBL, _GPViewTR;
float4 _GPCameraPos;      // xyz = camera position
float4 _GPCameraForward;  // xyz = camera forward

// The texture coordinates to read depth with: the picture may arrive upside down (Direct3D,
// anti-aliased targets), the depth never does.
float2 DepthUV(float2 uv)
{
#if UNITY_UV_STARTS_AT_TOP
    if (_MainTex_TexelSize.y < 0.0) uv.y = 1.0 - uv.y;
#endif
    return uv;
}

// And back, to read the picture at a place found with depth coordinates.
float2 PictureUV(float2 duv)
{
#if UNITY_UV_STARTS_AT_TOP
    if (_MainTex_TexelSize.y < 0.0) duv.y = 1.0 - duv.y;
#endif
    return duv;
}

float EyeDepth(float2 duv)
{
    return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(duv, 0, 0)));
}

float3 WorldRay(float2 duv)
{
    float3 bottom = lerp(_GPRayBL.xyz, _GPRayBR.xyz, duv.x);
    float3 top = lerp(_GPRayTL.xyz, _GPRayTR.xyz, duv.x);
    return lerp(bottom, top, duv.y);
}

float3 WorldPosition(float2 duv, float depth)
{
    return _GPCameraPos.xyz + WorldRay(duv) * depth;
}

// Camera-space position (z forward) of a pixel at a depth.
float3 ViewPosition(float2 duv, float depth)
{
    float2 xy = lerp(_GPViewBL.xy, _GPViewTR.xy, duv);
    return float3(xy * depth, depth);
}

// Where a camera-space point lands on screen, in depth coordinates.
float2 ViewToUV(float3 p)
{
    float2 xy = p.xy / p.z;
    return (xy - _GPViewBL.xy) / (_GPViewTR.xy - _GPViewBL.xy);
}

// Interleaved gradient noise: a cheap per-pixel rotation that blurs away.
float Noise(float2 pixel)
{
    return frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715))));
}

#endif
