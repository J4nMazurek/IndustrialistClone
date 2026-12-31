// Smoke, steam and dust: soft clouds that always face the camera. The sun and the sky light them, so they get dark
// at night. As a cloud gets older its thin parts disappear first.
Shader "Custom/Smoke"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("RG facing, B lasting, A density", 2D) = "white" {}
        [HideInInspector] _Opacity ("Opacity, set by MachineEffects", Range(0, 1)) = 1
        _Softness ("Fades out near other things, metres", Range(0.05, 3)) = 0.8
        _NearFade ("Fades out near the camera, metres", Range(0.1, 5)) = 2
        _XRayFade ("How much of it goes in the x-ray view", Range(0, 1)) = 0.8
        _Wrap ("Light that goes through", Range(0, 1)) = 0.55
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float _Opacity, _Softness, _NearFade, _Wrap, _XRayFade;
            CBUFFER_END
            float _XRayView;   // 0 to 1, XRayView sets it
            float4 _SmokeFire;         // a big fire: where it is, and how far it reaches. MachineEffects sets both.
            half4 _SmokeFireColor;

            struct Attributes { float4 position : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 position : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                float fog : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.world = TransformObjectToWorld(input.position.xyz);
                output.position = TransformWorldToHClip(output.world);
                output.color = input.color;
                output.uv = input.uv;
                output.fog = ComputeFogFactor(output.position.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 cloud = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);

                // The alpha of a particle goes from 1 to 0 while it gets older
                half age = 1 - input.color.a;
                half alpha = cloud.a * smoothstep(age - 0.45, age + 0.55, cloud.b + 0.3) * min(1, input.color.a * 1.6);

                float eye = LinearEyeDepth(input.world, GetWorldToViewMatrix());
                float behind = LinearEyeDepth(SampleSceneDepth(input.position.xy / _ScaledScreenParams.xy), _ZBufferParams);
                alpha *= saturate((behind - eye) / _Softness) * saturate((eye - 0.3) / _NearFade) * _Opacity;
                alpha *= 1 - _XRayFade * _XRayView;
                clip(alpha - 0.002);

                // Every cloud is turned another way, so find out which way its picture lies in the world
                float3 dx = ddx(input.world), dy = ddy(input.world);
                float2 ux = ddx(input.uv), uy = ddy(input.uv);
                float turned = ux.x * uy.y - uy.x * ux.y < 0 ? -1 : 1;
                float3 right = normalize((dx * uy.y - dy * ux.y) * turned);
                float3 up = normalize((dy * ux.x - dx * uy.x) * turned);
                float3 front = -GetViewForwardDir();
                half2 facing = cloud.rg * 2 - 1;
                float3 normal = normalize(right * facing.x + up * facing.y + front * sqrt(saturate(1 - dot(facing, facing))));

                Light sun = GetMainLight();
                half lit = saturate((dot(normal, sun.direction) + _Wrap) / (1 + _Wrap));
                half3 color = input.color.rgb * (sun.color * lit * 0.6 + SampleSH(normal));

                float3 toFire = _SmokeFire.xyz - input.world;
                half near = saturate(1 - length(toFire) / max(_SmokeFire.w, 0.01)) * step(0.01, _SmokeFire.w);
                half fromFire = saturate((dot(normal, normalize(toFire)) + _Wrap) / (1 + _Wrap));
                color += input.color.rgb * _SmokeFireColor.rgb * (near * near * fromFire);

                color = MixFog(color, input.fog) * (1 - 0.75 * _XRayFade * _XRayView);
                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
