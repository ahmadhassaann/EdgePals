#ifndef EDGEPALS_COMMON_INCLUDED
#define EDGEPALS_COMMON_INCLUDED

// Shared by every EdgePals shader: the world palette globals, the curved-world bend and the
// cheap distance fog. Globals are pushed once per frame (or per palette change) by
// EdgePals.Visuals.PaletteApplier, so they live outside any UnityPerMaterial buffer.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

float4 _EP_SkyTop;
float4 _EP_SkyHorizon;
float4 _EP_SkyBottom;
float4 _EP_FogColor;
float4 _EP_FogParams;      // x: start distance, y: end distance, z: maximum fog amount
float4 _EP_AmbientColor;   // hemisphere light from the sky side
float4 _EP_GroundTint;     // hemisphere light from the ground side
float4 _EP_RimColor;
float  _EP_CurveStrength;  // downward bend per metre squared of distance ahead
float  _EP_CurveSide;      // sideways bend per metre squared

// The curved world. Geometry is bent down (and optionally sideways) by the square of its
// distance ahead of the camera, so the track rolls away over a soft horizon. Applied in
// every pass, including shadows, so shadows land where the bent geometry is.
float3 EP_CurveWorld(float3 positionWS)
{
    float dz = positionWS.z - _WorldSpaceCameraPos.z;
    float bend = dz * dz;
    positionWS.y -= _EP_CurveStrength * bend;
    positionWS.x += _EP_CurveSide * bend;
    return positionWS;
}

// Linear distance fog towards the palette's fog colour, evaluated per vertex.
half EP_FogFactor(float3 positionWS)
{
    float distanceToCamera = distance(positionWS, _WorldSpaceCameraPos);
    float range = max(0.001, _EP_FogParams.y - _EP_FogParams.x);
    return (half)(saturate((distanceToCamera - _EP_FogParams.x) / range) * _EP_FogParams.z);
}

half3 EP_ApplyFog(half3 color, half fog)
{
    return lerp(color, (half3)_EP_FogColor.rgb, fog);
}

// Soft sky/ground ambient: surfaces facing up get the sky colour, facing down the ground tint.
half3 EP_Hemisphere(float3 normalWS)
{
    return lerp((half3)_EP_GroundTint.rgb, (half3)_EP_AmbientColor.rgb, (half)saturate(normalWS.y * 0.5 + 0.5));
}

// Cheap procedural value noise, used by water and sky clouds instead of a texture.
float EP_Hash(float2 p)
{
    return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
}

float EP_ValueNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float a = EP_Hash(i);
    float b = EP_Hash(i + float2(1.0, 0.0));
    float c = EP_Hash(i + float2(0.0, 1.0));
    float d = EP_Hash(i + float2(1.0, 1.0));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

#endif
