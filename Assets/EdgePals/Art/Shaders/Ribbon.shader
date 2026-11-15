// Soft unlit ribbon for the Zoomies rainbow trail and the speed lines: vertex colour times tint,
// faded towards both edges across the ribbon (uv.y) and towards its tail (uv.x). With a
// non-zero scroll speed it breaks into moving dashes, which is all the speed lines need -
// no particles. Curved and fogged like the world.
Shader "EdgePals/Ribbon"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _TailFade ("Tail Fade", Range(0, 1)) = 1
        _DashCount ("Dashes Along Length", Float) = 0
        _ScrollSpeed ("Dash Scroll Speed", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ForwardRibbon"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex RibbonVert
            #pragma fragment RibbonFrag
            #include "EdgePalsCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _TailFade;
                half _DashCount;
                half _ScrollSpeed;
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

            Varyings RibbonVert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.fog = EP_FogFactor(positionWS);
                output.positionCS = TransformWorldToHClip(EP_CurveWorld(positionWS));
                output.uv = input.uv;
                output.color = input.color * _BaseColor;
                return output;
            }

            half4 RibbonFrag(Varyings input) : SV_Target
            {
                half across = (half)(1.0 - abs(input.uv.y * 2.0 - 1.0));
                half alpha = smoothstep(0.0, 0.6, across) * lerp(1.0, 1.0 - input.uv.x, _TailFade);

                if (_DashCount > 0.0)
                {
                    half dash = (half)frac(input.uv.x * _DashCount - _Time.y * _ScrollSpeed);
                    alpha *= smoothstep(0.0, 0.15, dash) * (1.0 - smoothstep(0.45, 0.6, dash));
                }

                return half4(EP_ApplyFog(input.color.rgb, input.fog), alpha * input.color.a);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
