// Tiny unlit particle shader for dust puffs and sparkles: a soft round blob computed from the
// UVs (no texture), tinted by the particle colour, curved and fogged like the world.
Shader "EdgePals/Particle"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Softness ("Edge Softness", Range(0.05, 1)) = 0.7
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ForwardParticle"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ParticleVert
            #pragma fragment ParticleFrag
            #include "EdgePalsCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Softness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : TEXCOORD1;
                half   fog        : TEXCOORD2;
            };

            Varyings ParticleVert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.fog = EP_FogFactor(positionWS);
                output.positionCS = TransformWorldToHClip(EP_CurveWorld(positionWS));
                output.uv = input.uv;
                output.color = input.color * _BaseColor;
                return output;
            }

            half4 ParticleFrag(Varyings input) : SV_Target
            {
                half d = (half)(length(input.uv - 0.5) * 2.0);
                half alpha = (1.0 - smoothstep(1.0 - _Softness, 1.0, d)) * input.color.a;
                return half4(EP_ApplyFog(input.color.rgb, input.fog), alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
