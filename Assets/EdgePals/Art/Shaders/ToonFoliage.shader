// EdgePals/Toon plus wind sway for leaves, flowers and grass. Vertex alpha is the sway
// weight: 0 at the roots (never moves), 1 at the tips.
Shader "EdgePals/ToonFoliage"
{
    Properties
    {
        _BaseColor ("Base Colour", Color) = (1, 1, 1, 1)
        _BaseMap ("Palette / Base Texture", 2D) = "white" {}
        [ToggleUI] _UseVertexColor ("Multiply By Vertex Colour", Float) = 1
        _ShadowTint ("Shadow Tint", Color) = (0.74, 0.80, 0.88, 1)
        _RampThreshold ("Light Band Threshold", Range(-1, 1)) = 0.0
        _RampSoftness ("Light Band Softness", Range(0.001, 1)) = 0.25
        _LitBoost ("Lit Side Strength", Range(0.5, 2)) = 1.0
        _RimStrength ("Rim Strength", Range(0, 1)) = 0.25
        _RimPower ("Rim Power", Range(0.5, 8)) = 3
        _WindStrength ("Wind Strength (m)", Range(0, 0.5)) = 0.08
        _WindSpeed ("Wind Speed", Range(0, 5)) = 1.6
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardToonFoliage"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ToonVert
            #pragma fragment ToonFrag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #define EP_FOLIAGE
            #include "EdgePalsToonPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ToonShadowVert
            #pragma fragment ToonNullFrag
            #define EP_FOLIAGE
            #include "EdgePalsToonPass.hlsl"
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
            #pragma vertex ToonDepthVert
            #pragma fragment ToonNullFrag
            #define EP_FOLIAGE
            #include "EdgePalsToonPass.hlsl"
            ENDHLSL
        }
    }

    FallBack Off
}
