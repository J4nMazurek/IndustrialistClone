// Lights up the button or lever the player looks at. ControlHand draws it over the part itself.
Shader "Custom/Hand"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1, 0.72, 0.15, 1)
        _Pulses ("Pulses per second", Range(0, 5)) = 1.2
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One One
        ZWrite Off
        Offset -1, -1

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Pulses;
            CBUFFER_END

            struct Attributes { float4 position : POSITION; float3 normal : NORMAL; };
            struct Varyings { float4 position : SV_POSITION; float3 normal : TEXCOORD0; float3 view : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.position.xyz);
                output.position = TransformWorldToHClip(world);
                output.normal = TransformObjectToWorldNormal(input.normal);
                output.view = GetWorldSpaceViewDir(world);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half facing = saturate(dot(normalize(input.normal), normalize(input.view)));
                half pulse = 0.8 + 0.2 * sin(_Time.y * _Pulses * TWO_PI);
                return half4(_Color.rgb * (0.3 + 0.7 * (1 - facing)) * _Color.a * pulse, 0);
            }
            ENDHLSL
        }
    }
}
