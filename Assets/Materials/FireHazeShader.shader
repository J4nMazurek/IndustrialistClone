// The inside of a furnace: an even haze in the colour of the fire, and walls that glow where they face it.
// Drawn on a box the size of the furnace. Where the box has a window at the back, no daylight comes through a full fire.
Shader "Machines/FireHaze"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1, 0.42, 0.1, 1)
        _Strength ("Strength, 0 = out", Range(0, 1)) = 1
        _Density ("How thick the haze is, per metre", Range(0, 1)) = 0.16
        _Middle ("Extra light around the flame", Range(0, 2)) = 0.7
        _Walls ("How much the walls glow", Range(0, 4)) = 1.3
        _Reach ("How far that reaches, metres", Range(0.5, 20)) = 5
        _XRayFade ("How much of it goes in the x-ray view", Range(0, 1)) = 0.8
    }

    SubShader
    {
        // After the glass, before the flame itself
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        Cull Front
        ZWrite Off
        ZTest Always

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Strength, _Density, _Middle, _Walls, _Reach, _XRayFade;
            CBUFFER_END
            float _XRayView;   // 0 to 1, XRayView sets it

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
            };

            Varyings Vert(float4 position : POSITION)
            {
                Varyings output;
                output.world = TransformObjectToWorld(position.xyz);
                output.position = TransformWorldToHClip(output.world);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 eye = GetCameraPositionWS();
                float3 way = normalize(input.world - eye);
                float depth = LinearEyeDepth(SampleSceneDepth(input.position.xy / _ScaledScreenParams.xy), _ZBufferParams);
                float seen = depth / max(dot(way, -UNITY_MATRIX_V[2].xyz), 0.001);   // metres to the first solid thing

                // Where the look goes into the box and out of it. The box runs from -0.5 to 0.5.
                float3 from = TransformWorldToObject(eye), dir = mul((float3x3)UNITY_MATRIX_I_M, way);
                float3 a = (-0.5 - from) / dir, b = (0.5 - from) / dir;
                float enter = max(max(max(min(a.x, b.x), min(a.y, b.y)), min(a.z, b.z)), 0);
                float leave = min(min(max(a.x, b.x), max(a.y, b.y)), max(a.z, b.z));
                float through = min(leave, seen) - enter;
                clip(through - 0.001);

                float cover = 1 - exp(-through * _Density * _Strength);
                bool isHole = seen > leave + 0.4;
                if (isHole) cover = max(cover, saturate(_Strength * 3));

                // The flame stands in the middle, so what passes close to it is brighter
                float3 middle = TransformObjectToWorld(float3(0, 0, 0));
                float2 flat = way.xz / max(length(way.xz), 0.001);
                float beside = abs(dot(eye.xz - middle.xz, float2(-flat.y, flat.x)));
                float3 color = _Color.rgb * cover * (0.4 + _Middle * exp(-beside * beside * 0.35));

                if (!isHole)
                {
                    float3 hit = eye + way * seen;
                    float3 normal = normalize(cross(ddy(hit), ddx(hit)));
                    if (dot(normal, way) > 0) normal = -normal;
                    float3 flame = float3(middle.x, clamp(hit.y, middle.y - 9, middle.y), middle.z) - hit;
                    float away = length(flame);
                    color += _Color.rgb * _Walls * _Strength * saturate(dot(normal, flame / away)) * exp(-max(away - 2, 0) / _Reach) * (1 - cover);
                }
                half show = 1 - _XRayFade * _XRayView;
                return half4(color * show, cover * show);
            }
            ENDHLSL
        }
    }
}
