// Makes the ground darker where it is wet, with rings where drops land. Set up by Rain.cs.
// It lies over the floor and only changes what is drawn there already, so the floor keeps its own material.
Shader "Custom/WetGround"
{
    Properties
    {
        _Darkness ("How dark wet ground gets", Range(0, 1)) = 0.22
        _Shine ("How much sky it reflects", Range(0, 1)) = 0.7
        _Rings ("Rings", Range(0, 1)) = 0.2
    }

    SubShader
    {
        // The last of the solid things, so the x-ray view goes over it
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest+49" "RenderType"="Opaque" "IgnoreProjector"="True" }
        ZWrite Off
        Offset -1, -1
        Blend One SrcAlpha, Zero One

        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "RainShelter.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Darkness, _Shine, _Rings;
            CBUFFER_END
            float _RainAmount, _RainWet;
            half4 _RainColor;

            struct Varyings { float4 position : SV_POSITION; float3 world : TEXCOORD0; };

            Varyings Vert(float4 corner : POSITION)
            {
                Varyings output;
                output.world = float3(_WorldSpaceCameraPos.x + corner.x * 450, 0.01, _WorldSpaceCameraPos.z + corner.z * 450);
                output.position = TransformWorldToHClip(output.world);
                return output;
            }

            float3 Hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yxz + 33.33);
                return frac((q.xxy + q.yzz) * q.zyx);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(cell).x, Hash(cell + float2(1, 0)).x, f.x),
                            lerp(Hash(cell + float2(0, 1)).x, Hash(cell + 1).x, f.x), f.y);
            }

            // One drop per square at a time, each time somewhere else in it
            float Rings(float2 p, float size, float pixel)
            {
                float2 cell = floor(p / size);
                float time = _Time.y * 2 + Hash(cell).x * 10, age = frac(time);
                float3 random = Hash(cell + floor(time) * 7.3);
                float away = length(p - (cell + 0.3 + 0.4 * random.xy) * size);
                float thick = max(0.008, pixel);
                float ring = saturate(1 - abs(away - age * size * 0.17) / thick) * (0.008 / thick);
                return ring * (1 - age) * step(random.z, _RainAmount);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.world.xz;
                float3 view = _WorldSpaceCameraPos - input.world;
                float away = length(view);
                // Daylight.cs always sets linear fog. The floor below has it already, so this fades out with it.
                float fog = saturate(-TransformWorldToView(input.world).z * unity_FogParams.z + unity_FogParams.w);

                // Gets wet in patches first, and the last to dry are the puddles
                float patches = Noise(p * 0.16) * 0.6 + Noise(p * 0.55 + 7) * 0.4;
                float wet = smoothstep(0, 0.35, patches + _RainWet * 1.35 - 1);
                float open = 1 - GetDryness(p + (patches - 0.5) * 0.8);   // not a perfectly straight edge
                wet *= open;
                float puddle = smoothstep(0.52, 0.66, patches) * wet;

                float grazing = pow(1 - saturate(view.y / away), 4);
                half3 light = unity_FogColor.rgb * grazing * _Shine * lerp(0.35, 1, puddle) * wet;

                float pixel = max(fwidth(p.x), fwidth(p.y));
                float rings = Rings(p, 0.45, pixel) + Rings(p + 31.7, 0.7, pixel);
                light += _RainColor.rgb * rings * _Rings * open * saturate(1.3 - pixel * 35);   // only up close

                float keep = 1 - _Darkness * wet * lerp(0.75, 1.15, puddle) - grazing * _Shine * 0.5 * wet;
                return half4(light * fog, lerp(1, keep, fog));
            }
            ENDHLSL
        }

        // Draws how high a machine is into the map of RainShelter.cs, seen from above. The highest one stays.
        Pass
        {
            Name "RainShelter"
            Tags { "LightMode"="RainShelter" }   // so nothing else draws it
            ZTest Always
            ZWrite Off
            Cull Off
            Offset 0, 0
            BlendOp Max
            Blend One One

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "RainShelter.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Darkness, _Shine, _Rings;
            CBUFFER_END

            struct Varyings { float4 position : SV_POSITION; float height : TEXCOORD0; };

            Varyings Vert(float4 position : POSITION)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(position.xyz);
                float2 place = (world.xz - _RainShelterArea.xy) * _RainShelterArea.z * 2;
                #if UNITY_UV_STARTS_AT_TOP
                    place.y = -place.y;
                #endif
                output.position = float4(place, 0.5, 1);
                output.height = world.y;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target { return input.height; }
            ENDHLSL
        }
    }
}
