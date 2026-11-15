// EdgePals pets: toon-lit fluffy fur drawn as shells baked into the pet's mesh, plus the face
// decal and fur tuft cards, all in one draw call.
//
// Per vertex:  colour.rgb = fur colour, colour.a = fur length mask (0 short .. 1 long)
//              uv0 = fur noise coordinates (metres), uv1 = face/tuft cell coordinates
//              uv2.x = shell (0 = base surface .. 1 = outermost shell)
//              uv2.y = kind (0 = fur/body, 1 = face decal, 2 = tuft card)
Shader "EdgePals/FluffShell"
{
    Properties
    {
        _FaceAtlas ("Face Atlas (4x2 cells)", 2D) = "white" {}
        _FurNoise ("Fur Noise", 2D) = "gray" {}
        _FaceFrame ("Face Frame", Float) = 0
        _TuftCell ("Tuft Cell", Float) = 6
        _FurLength ("Fur Length (m)", Range(0, 0.15)) = 0.05
        _FurDensity ("Strands Per Metre", Range(5, 200)) = 70
        _FurThinning ("Strand Thinning", Range(0, 1.5)) = 0.85
        _FurGravity ("Fur Droop", Range(0, 2)) = 0.5
        _RootShade ("Root Shade", Range(0.3, 1)) = 0.72
        _TipShade ("Tip Shade", Range(0.8, 1.5)) = 1.1
        _ShadowTint ("Shadow Tint", Color) = (0.80, 0.76, 0.94, 1)
        _RampThreshold ("Light Band Threshold", Range(-1, 1)) = 0.0
        _RampSoftness ("Light Band Softness", Range(0.001, 1)) = 0.3
        _LitBoost ("Lit Side Strength", Range(0.5, 2)) = 1.0
        _RimStrength ("Rim Strength", Range(0, 1)) = 0.45
        _RimPower ("Rim Power", Range(0.5, 8)) = 2.2
        _FurTint ("Fur Colour (wardrobe tint)", Color) = (1, 1, 1, 1)
        [HideInInspector] _FurMotion ("Fur Motion (set by PetFur)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }

        HLSLINCLUDE
        #include "EdgePalsCommon.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _FaceAtlas_ST;
            float4 _FurNoise_ST;
            float _FaceFrame;
            float _TuftCell;
            float _FurLength;
            float _FurDensity;
            half _FurThinning;
            float _FurGravity;
            half _RootShade;
            half _TipShade;
            half4 _ShadowTint;
            half _RampThreshold;
            half _RampSoftness;
            half _LitBoost;
            half _RimStrength;
            half _RimPower;
            float4 _FurMotion;
            half4 _FurTint;
        CBUFFER_END

        TEXTURE2D(_FaceAtlas);
        SAMPLER(sampler_FaceAtlas);
        TEXTURE2D(_FurNoise);
        SAMPLER(sampler_FurNoise);

        float3 _LightDirection;

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            half4  color      : COLOR;
            float2 uv0        : TEXCOORD0;
            float2 uv1        : TEXCOORD1;
            float2 uv2        : TEXCOORD2;
        };

        // Shell extrusion: out along the normal, drooping and trailing more towards the tips.
        float3 FurPositionWS(Attributes input, out float3 normalWS)
        {
            normalWS = TransformObjectToWorldNormal(input.normalOS);
            float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
            float shell = input.uv2.x;
            float furLength = _FurLength * input.color.a * shell;
            float bend = shell * shell * _FurLength * input.color.a;
            positionWS += normalWS * furLength;
            positionWS += (float3(0.0, -_FurGravity, 0.0) + _FurMotion.xyz) * bend;
            return positionWS;
        }

        // Atlas cell (4 columns x 2 rows) for face frames and the tuft card.
        float2 CellUV(float2 uv, float cell)
        {
            float column = fmod(cell, 4.0);
            float row = floor(cell / 4.0);
            return float2((column + saturate(uv.x)) * 0.25, (1.0 - row) * 0.5 + saturate(uv.y) * 0.5);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardFur"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex FurVert
            #pragma fragment FurFrag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                half4  color      : TEXCOORD2;
                float2 furUV      : TEXCOORD3;
                float2 cellUV     : TEXCOORD4;
                float2 shellKind  : TEXCOORD5;
                half   fog        : TEXCOORD6;
            };

            Varyings FurVert(Attributes input)
            {
                Varyings output;
                float3 normalWS;
                float3 positionWS = FurPositionWS(input, normalWS);
                output.positionWS = positionWS;
                output.normalWS = normalWS;
                output.fog = EP_FogFactor(positionWS);
                output.positionCS = TransformWorldToHClip(EP_CurveWorld(positionWS));
                output.color = input.color;
                output.furUV = input.uv0 * _FurDensity;
                output.cellUV = input.uv1;
                output.shellKind = input.uv2;
                return output;
            }

            half4 FurFrag(Varyings input) : SV_Target
            {
                float shell = input.shellKind.x;
                float kind = input.shellKind.y;
                // Wardrobe fur colour (P10): multiplies the fur and tufts; the face decal below ignores it.
                half3 albedo = input.color.rgb * _FurTint.rgb;
                half rim = _RimStrength;

                if (kind > 1.5)
                {
                    // Tuft card: a fluffy cut-out in the fur colour.
                    half4 tuft = SAMPLE_TEXTURE2D(_FaceAtlas, sampler_FaceAtlas, CellUV(input.cellUV, _TuftCell));
                    clip(tuft.a - 0.5);
                    albedo *= tuft.rgb;
                }
                else if (kind > 0.5)
                {
                    // Face decal: eyes, mouth and blush for the current expression.
                    half4 face = SAMPLE_TEXTURE2D(_FaceAtlas, sampler_FaceAtlas, CellUV(input.cellUV, _FaceFrame));
                    clip(face.a - 0.5);
                    albedo = face.rgb;
                    rim *= 0.2;
                }
                else if (shell > 0.0)
                {
                    // Strands: each shell keeps fewer noise texels, so strands taper to fine tips.
                    half strand = SAMPLE_TEXTURE2D(_FurNoise, sampler_FurNoise, input.furUV).r;
                    clip(strand - shell * _FurThinning);
                    albedo *= lerp(_RootShade, _TipShade, shell);
                }
                else
                {
                    // Base skin under the fur: a touch darker, like the shade at the roots.
                    albedo *= lerp(1.0, _RootShade, input.color.a);
                }

                float3 normalWS = normalize(input.normalWS);
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half ndotl = (half)dot(normalWS, mainLight.direction);
                half lit = smoothstep(_RampThreshold - _RampSoftness, _RampThreshold + _RampSoftness, ndotl) * mainLight.shadowAttenuation;

                half3 ambient = EP_Hemisphere(normalWS);
                half3 color = albedo * lerp(ambient * _ShadowTint.rgb, mainLight.color * _LitBoost + ambient * 0.25, lit);

                // Fluffy glow on the silhouette, strongest on the outer shells.
                float3 viewWS = normalize(_WorldSpaceCameraPos - input.positionWS);
                half fresnel = pow(1.0 - saturate((half)dot(normalWS, viewWS)), _RimPower);
                color += fresnel * rim * (0.6 + 0.6 * shell) * (half3)_EP_RimColor.rgb * (0.4 + 0.6 * lit);

                return half4(EP_ApplyFog(color, input.fog), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                float  shell      : TEXCOORD0;
            };

            ShadowVaryings ShadowVert(Attributes input)
            {
                ShadowVaryings output;
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 positionWS = EP_CurveWorld(TransformObjectToWorld(input.positionOS.xyz));
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                output.positionCS = positionCS;
                output.shell = input.uv2.x + input.uv2.y;
                return output;
            }

            half4 ShadowFrag(ShadowVaryings input) : SV_Target
            {
                // Only the base surface casts: shells and cards would cost a lot for a soft shadow.
                clip(0.01 - input.shell);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                float  shell      : TEXCOORD0;
            };

            DepthVaryings DepthVert(Attributes input)
            {
                DepthVaryings output;
                float3 normalWS;
                output.positionCS = TransformWorldToHClip(EP_CurveWorld(FurPositionWS(input, normalWS)));
                output.shell = input.uv2.x + input.uv2.y;
                return output;
            }

            half4 DepthFrag(DepthVaryings input) : SV_Target
            {
                clip(0.01 - input.shell);
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
