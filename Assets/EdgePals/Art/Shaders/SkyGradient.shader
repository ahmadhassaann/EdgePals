// Background sky drawn on a dome around the camera: a three-colour gradient from the world
// palette, a soft sun disc with a halo, and optional drifting cloud bands. Drawn first and
// never writes depth, so everything else simply draws over it. Not curved and not fogged:
// the sky is where the fog colour comes from.
Shader "EdgePals/SkyGradient"
{
    Properties
    {
        _HorizonSharpness ("Horizon Sharpness", Range(0.2, 4)) = 0.8
        _SunSize ("Sun Size (radians)", Range(0.01, 0.3)) = 0.07
        _SunHaloStrength ("Sun Halo Strength", Range(0, 1)) = 0.25
        _SunHaloPower ("Sun Halo Tightness", Range(1, 64)) = 12
        _CloudColor ("Cloud Colour", Color) = (1, 1, 1, 1)
        _CloudAmount ("Cloud Amount", Range(0, 1)) = 0.35
        _CloudScale ("Cloud Scale", Range(0.1, 4)) = 1.1
        _CloudSpeed ("Cloud Drift Speed", Range(0, 0.2)) = 0.015
    }

    SubShader
    {
        Tags { "RenderType" = "Background" "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" "PreviewType" = "Skybox" }
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ForwardSky"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex SkyVert
            #pragma fragment SkyFrag
            #include "EdgePalsCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _HorizonSharpness;
                half _SunSize;
                half _SunHaloStrength;
                half _SunHaloPower;
                half4 _CloudColor;
                half _CloudAmount;
                float _CloudScale;
                float _CloudSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings SkyVert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half4 SkyFrag(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.positionWS - _WorldSpaceCameraPos);
                float up = direction.y;

                half3 color;
                if (up >= 0.0)
                {
                    color = lerp(_EP_SkyHorizon.rgb, _EP_SkyTop.rgb, (half)pow(saturate(up), _HorizonSharpness));
                }
                else
                {
                    color = lerp(_EP_SkyHorizon.rgb, _EP_SkyBottom.rgb, (half)saturate(-up * 4.0));
                }

                if (_CloudAmount > 0.001)
                {
                    float2 cloudUV = direction.xz / max(up + 0.12, 0.05) * _CloudScale + _Time.y * _CloudSpeed;
                    float c = EP_ValueNoise(cloudUV) * 0.65 + EP_ValueNoise(cloudUV * 2.3 + 7.1) * 0.35;
                    float threshold = 1.0 - _CloudAmount;
                    half mask = (half)(smoothstep(threshold, threshold + 0.12, c) * smoothstep(0.02, 0.22, up));
                    color = lerp(color, _CloudColor.rgb, mask * 0.85);
                }

                Light mainLight = GetMainLight();
                float sunDot = dot(direction, mainLight.direction);
                half disc = (half)smoothstep(cos(_SunSize), cos(_SunSize * 0.6), sunDot);
                half halo = (half)pow(saturate(sunDot), _SunHaloPower) * _SunHaloStrength;
                color += mainLight.color * (disc + halo);

                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
