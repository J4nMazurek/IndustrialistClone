// Pipe fixtures: URP's Lit, but one material has all their colours and textures, so that a whole fixture is drawn at
// once. It uses the textures of the shared materials. See FixtureSurface.hlsl.
Shader "Machines/Fixture Lit"
{
    Properties
    {
        [NoScaleOffset] _Colors("Colours, one pixel each (alpha = half of the smoothness)", 2D) = "white" {}
        _Metallic("Metallic of the bare metal", Range(0, 1)) = 0.75

        [Header(Plain)]
        [NoScaleOffset] _PlainMap("Colour", 2D) = "white" {}
        [NoScaleOffset] _PlainMask("Mask", 2D) = "white" {}
        [Normal][NoScaleOffset] _PlainNormal("Normal map", 2D) = "bump" {}

        [Header(Paint)]
        [NoScaleOffset] _PaintMap("Colour", 2D) = "white" {}
        [NoScaleOffset] _PaintMask("Mask", 2D) = "white" {}
        [Normal][NoScaleOffset] _PaintNormal("Normal map", 2D) = "bump" {}

        [Header(Old paint)]
        [NoScaleOffset] _OldPaintMap("Colour", 2D) = "white" {}
        [NoScaleOffset] _OldPaintMask("Mask", 2D) = "white" {}
        [Normal][NoScaleOffset] _OldPaintNormal("Normal map", 2D) = "bump" {}

        // The passes of Lit expect these
        [HideInInspector] _BaseMap("Not used", 2D) = "white" {}
        [HideInInspector] _BaseColor("Not used", Color) = (1, 1, 1, 1)
        [HideInInspector] _Cutoff("Not used", Float) = 0.5
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Lit"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment LitPassFragment
            #define _NORMALMAP 1

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _LIGHT_FALLOFF_QUADRATIC
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_REFLECTION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SCREEN_SPACE_IRRADIANCE
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile_fragment _ _VOLUMETRIC_FOG
            #pragma multi_compile_fragment _FOG_ANALYTIC _FOG_VOLUMETRIC
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _EXPOSURE
            #include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer

            #include "FixtureSurface.hlsl"

            // Lit doesn't pass on the second texture coordinates. This fills in macros it has for VR, which this game
            // doesn't need, so that its own file can be used as it is.
            #undef UNITY_VERTEX_OUTPUT_STEREO
            #undef UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO
            #define UNITY_VERTEX_OUTPUT_STEREO float2 fixture : TEXCOORD8;
            #define UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output) output.fixture = input.staticLightmapUV
            #define InitializeStandardLitSurfaceData(uv, surface) GetFixtureSurface(input.fixture, uv, surface)

            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "FixtureSurface.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing

            #include "FixtureSurface.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile _ _WRITE_SMOOTHNESS
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            #include "FixtureSurface.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
