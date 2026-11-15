#ifndef EDGEPALS_TOON_PASS_INCLUDED
#define EDGEPALS_TOON_PASS_INCLUDED

// Vertex/fragment code shared by EdgePals/Toon and EdgePals/ToonFoliage. Foliage defines
// EP_FOLIAGE before including this file to switch on the wind sway.

#include "EdgePalsCommon.hlsl"

CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _BaseColor;
    half4 _ShadowTint;
    half _UseVertexColor;
    half _RampThreshold;
    half _RampSoftness;
    half _RimStrength;
    half _RimPower;
    half _LitBoost;
    half _WindStrength;
    half _WindSpeed;
CBUFFER_END

TEXTURE2D(_BaseMap);
SAMPLER(sampler_BaseMap);

// Set by URP while rendering the shadow map.
float3 _LightDirection;

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float2 uv         : TEXCOORD0;
    half4  color      : COLOR;
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float2 uv         : TEXCOORD0;
    float3 normalWS   : TEXCOORD1;
    float3 positionWS : TEXCOORD2;
    half4  color      : TEXCOORD3;
    half   fog        : TEXCOORD4;
};

// Wind sway for foliage, weighted by vertex alpha (0 = rooted, 1 = free to sway).
float3 EP_Wind(float3 positionWS, half sway)
{
#if defined(EP_FOLIAGE)
    float phase = _Time.y * _WindSpeed + positionWS.x * 0.35 + positionWS.z * 0.21;
    positionWS.x += sin(phase) * _WindStrength * sway;
    positionWS.z += cos(phase * 0.8) * _WindStrength * 0.5 * sway;
#endif
    return positionWS;
}

Varyings ToonVert(Attributes input)
{
    Varyings output;
    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    positionWS = EP_Wind(positionWS, input.color.a);

    output.positionWS = positionWS;
    output.fog = EP_FogFactor(positionWS);
    output.positionCS = TransformWorldToHClip(EP_CurveWorld(positionWS));
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    output.color = input.color;
    return output;
}

half4 ToonFrag(Varyings input) : SV_Target
{
    half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
    albedo.rgb *= lerp(half3(1.0, 1.0, 1.0), input.color.rgb, _UseVertexColor);

    float3 normalWS = normalize(input.normalWS);
    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
    Light mainLight = GetMainLight(shadowCoord);

    // Two soft bands instead of a smooth gradient: the core of the cartoon look.
    half ndotl = (half)dot(normalWS, mainLight.direction);
    half lit = smoothstep(_RampThreshold - _RampSoftness, _RampThreshold + _RampSoftness, ndotl);
    lit *= mainLight.shadowAttenuation;

    half3 ambient = EP_Hemisphere(normalWS);
    half3 shadowSide = ambient * _ShadowTint.rgb;
    half3 litSide = mainLight.color * _LitBoost + ambient * 0.25;
    half3 color = albedo.rgb * lerp(shadowSide, litSide, lit);

    // Rim light: a soft glow on the silhouette that makes rounded shapes read as soft toys.
    float3 viewWS = normalize(_WorldSpaceCameraPos - input.positionWS);
    half fresnel = pow(1.0 - saturate((half)dot(normalWS, viewWS)), _RimPower);
    color += fresnel * _RimStrength * (half3)_EP_RimColor.rgb * (0.35 + 0.65 * lit);

    return half4(EP_ApplyFog(color, input.fog), 1.0);
}

struct ShadowVaryings
{
    float4 positionCS : SV_POSITION;
};

ShadowVaryings ToonShadowVert(Attributes input)
{
    ShadowVaryings output;
    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    positionWS = EP_CurveWorld(EP_Wind(positionWS, input.color.a));
    float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
    float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));

#if UNITY_REVERSED_Z
    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
#else
    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
#endif

    output.positionCS = positionCS;
    return output;
}

ShadowVaryings ToonDepthVert(Attributes input)
{
    ShadowVaryings output;
    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    output.positionCS = TransformWorldToHClip(EP_CurveWorld(EP_Wind(positionWS, input.color.a)));
    return output;
}

half4 ToonNullFrag(ShadowVaryings input) : SV_Target
{
    return 0;
}

#endif
