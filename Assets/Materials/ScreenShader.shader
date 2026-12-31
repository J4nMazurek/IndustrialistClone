// The screens on the machines: a picture of few, big dots that glows by itself. MachineScreens gives it the picture.
// Every dot stays sharp from close by, without shimmering from far away.
Shader "Custom/Screen"
{
    Properties
    {
        [NoScaleOffset] _Picture ("Picture", 2D) = "black" {}
        _Glow ("Glow", Range(0, 6)) = 1.7
        _Gaps ("Dark lines between the dots", Range(0, 1)) = 0.35
        _Glass ("Reflection at the edges", Range(0, 1)) = 0.05
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_Picture); SAMPLER(sampler_Picture);
        CBUFFER_START(UnityPerMaterial)
            float4 _Picture_TexelSize;
            float _Glow, _Gaps, _Glass;
        CBUFFER_END

        struct Attributes { float4 position : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Varyings
        {
            float4 position : SV_POSITION;
            float2 uv : TEXCOORD0;
            float3 normal : TEXCOORD1;
            float3 view : TEXCOORD2;
            float fog : TEXCOORD3;
        };

        Varyings Vert(Attributes input)
        {
            UNITY_SETUP_INSTANCE_ID(input);
            Varyings output;
            float3 world = TransformObjectToWorld(input.position.xyz);
            output.position = TransformWorldToHClip(world);
            output.uv = input.uv;
            output.normal = TransformObjectToWorldNormal(input.normal);
            output.view = GetWorldSpaceViewDir(world);
            output.fog = ComputeFogFactor(output.position.z);
            return output;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            half4 Frag(Varyings input) : SV_Target
            {
                float2 size = _Picture_TexelSize.zw;
                float2 dots = input.uv * size;
                float2 perPixel = max(fwidth(dots), 1e-4);

                // Only the last bit of a dot blends into the next one, as wide as one pixel of the screen
                float2 edge = floor(dots + 0.5);
                float2 sharp = edge + clamp((dots - edge) / perPixel, -0.5, 0.5);
                half3 color = SAMPLE_TEXTURE2D_GRAD(_Picture, sampler_Picture, sharp / size, ddx(input.uv), ddy(input.uv)).rgb;

                // The gaps only show when a dot is a few pixels big
                float2 inside = abs(frac(dots) - 0.5) * 2;
                float gap = max(smoothstep(0.7, 1, inside.x), smoothstep(0.7, 1, inside.y));
                color *= 1 - _Gaps * gap * saturate(1.6 - 4 * max(perPixel.x, perPixel.y));

                half facing = saturate(dot(normalize(input.normal), normalize(input.view)));
                color = color * _Glow + _Glass * pow(1 - facing, 3);
                return half4(MixFog(color, input.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            half Frag(Varyings input) : SV_Target { return input.position.z; }
            ENDHLSL
        }
    }
}
