// Cartoon water for rivers, ponds and waterfalls. Two scrolling layers of procedural noise
// give moving colour and toon highlight bands; vertex alpha paints foam at edges. No depth
// texture, no normal maps, no transparency - cheap enough for the Low tier.
Shader "EdgePals/ToonWater"
{
    Properties
    {
        _ShallowColor ("Shallow Colour", Color) = (0.55, 0.90, 0.92, 1)
        _DeepColor ("Deep Colour", Color) = (0.26, 0.66, 0.85, 1)
        _FoamColor ("Foam Colour", Color) = (0.97, 1.0, 1.0, 1)
        _WaveScale ("Wave Scale", Range(0.05, 2)) = 0.35
        _FlowDirection ("Flow Direction (xy)", Vector) = (0, 1, 0, 0)
        _FlowSpeed ("Flow Speed", Range(0, 5)) = 0.8
        _HighlightStrength ("Highlight Strength", Range(0, 1)) = 0.6
        [ToggleUI] _UseMeshUV ("Use Mesh UV (waterfalls)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardWater"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex WaterVert
            #pragma fragment WaterFrag
            #include "EdgePalsCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FoamColor;
                float _WaveScale;
                float4 _FlowDirection;
                float _FlowSpeed;
                half _HighlightStrength;
                half _UseMeshUV;
            CBUFFER_END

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
                float2 flowUV     : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                half   foam       : TEXCOORD2;
                half   fog        : TEXCOORD3;
            };

            Varyings WaterVert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.fog = EP_FogFactor(positionWS);
                output.positionCS = TransformWorldToHClip(EP_CurveWorld(positionWS));
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                float2 worldUV = positionWS.xz;
                float2 meshUV = input.uv * float2(4.0, 12.0);
                output.flowUV = lerp(worldUV, meshUV, _UseMeshUV) * _WaveScale;
                output.foam = input.color.a;
                return output;
            }

            half4 WaterFrag(Varyings input) : SV_Target
            {
                float2 flow = normalize(_FlowDirection.xy + 1e-4) * _FlowSpeed * _Time.y;
                float n1 = EP_ValueNoise(input.flowUV + flow);
                float n2 = EP_ValueNoise(input.flowUV * 1.7 - flow * 0.6 + 13.7);
                float n = (n1 + n2) * 0.5;

                half3 color = lerp(_DeepColor.rgb, _ShallowColor.rgb, (half)smoothstep(0.25, 0.75, n));

                // Toon highlight lines where the two layers agree.
                half band = (half)(smoothstep(0.60, 0.64, n) * (1.0 - smoothstep(0.68, 0.72, n)));
                color = lerp(color, _FoamColor.rgb, band * _HighlightStrength);

                half foam = (half)smoothstep(0.35, 0.55, input.foam * (0.6 + 0.6 * n));
                color = lerp(color, _FoamColor.rgb, foam);

                Light mainLight = GetMainLight();
                half ndotl = (half)saturate(dot(normalize(input.normalWS), mainLight.direction));
                color *= 0.85 + 0.15 * ndotl;

                return half4(EP_ApplyFog(color, input.fog), 1.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
