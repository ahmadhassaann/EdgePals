// See-through soap bubble for power-up pickups, the Bubble Shield and the Paw Magnet arc:
// nearly clear in the middle, a coloured fresnel rim, and a soft fixed highlight. Curved and
// fogged like the world. One pass, no textures.
Shader "EdgePals/Bubble"
{
    Properties
    {
        _BaseColor ("Body Tint (alpha = body opacity)", Color) = (0.75, 0.9, 1, 0.12)
        _RimColor ("Rim Colour", Color) = (0.6, 0.85, 1, 0.9)
        _RimPower ("Rim Power", Range(0.5, 8)) = 2.2
        _Highlight ("Highlight Strength", Range(0, 1)) = 0.6
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
            Name "ForwardBubble"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex BubbleVert
            #pragma fragment BubbleFrag
            #include "EdgePalsCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _RimColor;
                half _RimPower;
                half _Highlight;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float3 viewDirWS  : TEXCOORD1;
                half4  color      : TEXCOORD2;
                half   fog        : TEXCOORD3;
            };

            Varyings BubbleVert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.fog = EP_FogFactor(positionWS);
                output.positionCS = TransformWorldToHClip(EP_CurveWorld(positionWS));
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewDirWS = GetWorldSpaceViewDir(positionWS);
                output.color = input.color;
                return output;
            }

            half4 BubbleFrag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float3 v = normalize(input.viewDirWS);
                half rim = (half)pow(1.0 - saturate(dot(n, v)), _RimPower);

                // A fixed "window" highlight up and to the left, so it reads as a bubble in any light.
                half spot = (half)smoothstep(0.82, 0.95, dot(n, normalize(float3(-0.45, 0.75, -0.5))));

                half3 color = lerp(_BaseColor.rgb, _RimColor.rgb, rim) * input.color.rgb + spot * _Highlight;
                // Vertex alpha is the generator's sway weight, not opacity, so it is ignored.
                half alpha = saturate(lerp(_BaseColor.a, _RimColor.a, rim) + spot * _Highlight);
                return half4(EP_ApplyFog(color, input.fog), alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
