// Emissive cartoon surface for stars, crystals, lava and sparkles. Softly lit by the sky
// ambient plus an emission that can pulse. Ripples along the track so rows of items do not
// pulse in lockstep.
Shader "EdgePals/ToonGlow"
{
    Properties
    {
        _BaseColor ("Base Colour", Color) = (1, 0.85, 0.3, 1)
        _BaseMap ("Base Texture", 2D) = "white" {}
        [ToggleUI] _UseVertexColor ("Multiply By Vertex Colour", Float) = 0
        _EmissionColor ("Emission Colour", Color) = (1, 0.75, 0.25, 1)
        _EmissionStrength ("Emission Strength", Range(0, 3)) = 0.6
        _PulseSpeed ("Pulse Speed", Range(0, 10)) = 3
        _PulseAmount ("Pulse Amount", Range(0, 1)) = 0.35
        _RimStrength ("Rim Strength", Range(0, 2)) = 0.6
        _RimPower ("Rim Power", Range(0.5, 8)) = 2.5
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardGlow"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex GlowVert
            #pragma fragment GlowFrag
            #include "EdgePalsCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _UseVertexColor;
                half4 _EmissionColor;
                half _EmissionStrength;
                half _PulseSpeed;
                half _PulseAmount;
                half _RimStrength;
                half _RimPower;
            CBUFFER_END

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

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

            Varyings GlowVert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionWS = positionWS;
                output.fog = EP_FogFactor(positionWS);
                output.positionCS = TransformWorldToHClip(EP_CurveWorld(positionWS));
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.color = input.color;
                return output;
            }

            half4 GlowFrag(Varyings input) : SV_Target
            {
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                albedo.rgb *= lerp(half3(1.0, 1.0, 1.0), input.color.rgb, _UseVertexColor);

                float3 normalWS = normalize(input.normalWS);
                Light mainLight = GetMainLight();
                half ndotl = (half)saturate(dot(normalWS, mainLight.direction) * 0.5 + 0.5);
                half3 color = albedo.rgb * (EP_Hemisphere(normalWS) * 0.6 + mainLight.color * ndotl * 0.6);

                half pulse = 1.0 + _PulseAmount * (half)sin(_Time.y * _PulseSpeed + input.positionWS.z * 0.5);
                color += _EmissionColor.rgb * _EmissionStrength * pulse;

                float3 viewWS = normalize(_WorldSpaceCameraPos - input.positionWS);
                half fresnel = pow(1.0 - saturate((half)dot(normalWS, viewWS)), _RimPower);
                color += fresnel * _RimStrength * (half3)_EP_RimColor.rgb;

                return half4(EP_ApplyFog(color, input.fog), 1.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
