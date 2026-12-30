// Falling rain, set up by Rain.cs. The drops stay in place in the world while the camera moves through them.
Shader "Custom/Rain"
{
    Properties
    {
        _Speed ("Speed in m/s", Range(1, 40)) = 13
        _Opacity ("Opacity", Range(0, 2)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+100" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha, Zero One

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "RainShelter.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Speed, _Opacity;
            CBUFFER_END
            float _RainAmount;
            float4 _RainCentre, _RainSize;   // w of the size: 0 = around you, 1 = seen from above
            float4 _RainDrop;                // length, half width, slant, strength
            half4 _RainColor;

            struct Attributes { float3 place : POSITION; float3 corner : TEXCOORD0; };
            struct Varyings { float4 position : SV_POSITION; float2 corner : TEXCOORD0; half alpha : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 size = _RainSize.xyz;
                float3 local = input.place - _RainCentre.xyz / size;
                local.y -= _Time.y * _Speed * (0.8 + 0.4 * input.corner.z) / size.y;   // not all equally fast
                local = frac(local) - 0.5;

                float2 lean = float2(0.944, 0.33) * _RainDrop.z;   // the wind, the same way as in SkyShader
                float3 middle = _RainCentre.xyz + local * size;
                middle.xz -= lean * local.y * size.y;

                float3 along = normalize(float3(-lean.x, 1, -lean.y));
                float3 toCamera = _WorldSpaceCameraPos - middle;
                float away = length(toCamera);
                float3 right = normalize(cross(along, toCamera));
                float3 world = middle + along * input.corner.y * _RainDrop.x + right * input.corner.x * _RainDrop.y;

                float edge = saturate((1 - max(max(abs(local.x), abs(local.z)), abs(local.y)) * 2) * 5);
                // Nothing right in front of the camera, and from above nothing in the upper half
                float near = lerp(saturate((away - 0.8) * 0.8), saturate((away / max(_WorldSpaceCameraPos.y, 1) - 0.5) * 4), _RainSize.w);
                output.alpha = saturate((_RainAmount - input.corner.z) * 8) * edge * near * _RainDrop.w * _Opacity;
                // From above the roofs hide those drops anyway
                if (_RainSize.w < 1 && output.alpha > 0.001 && IsSheltered(middle, -lean)) output.alpha *= _RainSize.w;
                output.position = output.alpha > 0.001 ? TransformWorldToHClip(world) : float4(0, 0, 0, 0);
                output.corner = input.corner.xy;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half across = 1 - input.corner.x * input.corner.x;
                half along = sin(input.corner.y * PI);
                return half4(_RainColor.rgb * 1.15, input.alpha * across * along);
            }
            ENDHLSL
        }
    }
}
