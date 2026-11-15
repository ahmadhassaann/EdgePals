// Soft round contact shadow under a racer, drawn as a flat quad. Used on the Low and Medium
// tiers instead of real-time shadow maps. The falloff is computed from the UVs, so it needs
// no texture.
Shader "EdgePals/BlobShadow"
{
    Properties
    {
        _ShadowColor ("Shadow Colour", Color) = (0.22, 0.18, 0.36, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.45
        _Softness ("Edge Softness", Range(0.05, 1)) = 0.6
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Offset -1, -1

        Pass
        {
            Name "ForwardBlob"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex BlobVert
            #pragma fragment BlobFrag
            #include "EdgePalsCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShadowColor;
                half _Opacity;
                half _Softness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half   fog        : TEXCOORD1;
            };

            Varyings BlobVert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.fog = EP_FogFactor(positionWS);
                output.positionCS = TransformWorldToHClip(EP_CurveWorld(positionWS));
                output.uv = input.uv;
                return output;
            }

            half4 BlobFrag(Varyings input) : SV_Target
            {
                half d = (half)(length(input.uv - 0.5) * 2.0);
                half alpha = (1.0 - smoothstep(1.0 - _Softness, 1.0, d)) * _Opacity * (1.0 - input.fog);
                return half4(_ShadowColor.rgb, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
