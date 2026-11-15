// EdgePals main lit shader: two soft light bands, sky/ground ambient, rim light, optional
// palette texture and vertex colour, curved world, palette fog. Receives the main light's
// shadow only when the active quality tier renders shadows (URP keywords decide).
Shader "EdgePals/Toon"
{
    Properties
    {
        _BaseColor ("Base Colour", Color) = (1, 1, 1, 1)
        _BaseMap ("Palette / Base Texture", 2D) = "white" {}
        [ToggleUI] _UseVertexColor ("Multiply By Vertex Colour", Float) = 0
        _ShadowTint ("Shadow Tint", Color) = (0.78, 0.74, 0.92, 1)
        _RampThreshold ("Light Band Threshold", Range(-1, 1)) = 0.05
        _RampSoftness ("Light Band Softness", Range(0.001, 1)) = 0.18
        _LitBoost ("Lit Side Strength", Range(0.5, 2)) = 1.0
        _RimStrength ("Rim Strength", Range(0, 1)) = 0.35
        _RimPower ("Rim Power", Range(0.5, 8)) = 3
        [HideInInspector] _WindStrength ("Wind Strength", Float) = 0
        [HideInInspector] _WindSpeed ("Wind Speed", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardToon"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ToonVert
            #pragma fragment ToonFrag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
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
            #include "EdgePalsToonPass.hlsl"
            ENDHLSL
        }
    }

    FallBack Off
}
