// Fire on a simple closed shape, made by flame() of the modelling script. The shape itself is never seen: it is thickest
// where it faces the camera and fades to nothing at its outline. Noise runs to the tip and tears it open.
// Texture coordinates: x goes round the flame, y from 0 at the burner to 1 at the tip.
// Code can change the three colours and the strength of one flame with a MaterialPropertyBlock.
Shader "Machines/Flame"
{
    Properties
    {
        [HDR] _EdgeColor ("Edge", Color) = (0.85, 0.075, 0.004, 1)
        [HDR] _BodyColor ("Body", Color) = (1.55, 0.36, 0.022, 1)
        [HDR] _CoreColor ("Core", Color) = (2.7, 1.35, 0.26, 1)
        _Strength ("Strength, 0 = out", Range(0, 1)) = 1
        [NoScaleOffset] _NoiseMap ("Noise (Flame_Mask)", 2D) = "grey" {}
        _Speed ("Speed, flame lengths per second", Range(0, 4)) = 1.3
        _Widen ("Times as wide in the middle", Range(1, 10)) = 1
        _Room ("It never gets wider than this, metres from its middle", Float) = 2.6
        _Torn ("How torn the tip is", Range(0, 2)) = 1
        _Cover ("How much it hides what is behind it", Range(0, 1)) = 0.85
        _Softness ("Fades out near other things, metres", Range(0.005, 1)) = 0.06
        _XRayFade ("How much of it goes in the x-ray view", Range(0, 1)) = 0.8
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        Cull Back
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            // BuildGlow switches this off for a machine that stands still. Not a shader_feature, or a build lacks the version without
            #pragma multi_compile_local _ _EMISSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_NoiseMap); SAMPLER(sampler_NoiseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _EdgeColor, _BodyColor, _CoreColor;
                float _Strength, _Speed, _Torn, _Cover, _Softness, _XRayFade, _Widen, _Room;
            CBUFFER_END
            float _XRayView;   // 0 to 1, XRayView sets it

            struct Attributes
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float4 noise : TEXCOORD2;    // two places in the noise
                float2 along : TEXCOORD3;    // x: 0 at the burner, 1 at the tip. y: fog
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                #ifdef _EMISSION
                    bool isOut = _Strength <= 0.001;
                #else
                    bool isOut = true;
                #endif
                output.world = TransformObjectToWorld(input.position.xyz);
                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                // What is in the middle moves out the most, so the small flames at the side stay inside the walls.
                // At the burner it stays as narrow as it is, so you can still see what burns.
                float wider = lerp(1, _Widen, smoothstep(0.06, 0.42, input.uv.y));
                float2 out_ = output.world.xz - origin.xz;
                output.world.xz = origin.xz + out_ * wider / (1 + (wider - 1) * saturate(length(out_) / _Room));
                // All corners in one place, so a flame that is out costs nothing
                output.position = isOut ? float4(0, 0, 0, 1) : TransformWorldToHClip(output.world);
                output.normal = TransformObjectToWorldNormal(input.normal);

                // Flames next to each other don't move together
                float time = _Time.y * _Speed + dot(origin, float3(0.37, 0.71, 0.53));
                output.noise.xy = float2(input.uv.x, input.uv.y * 0.7 - time * 0.7);
                output.noise.zw = float2(input.uv.x * 2, input.uv.y * 1.4 - time * 1.9);
                output.along = float2(input.uv.y, ComputeFogFactor(output.position.z));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half facing = saturate(dot(normalize(input.normal), GetWorldSpaceNormalizeViewDir(input.world)));
                half noise = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, input.noise.xy).r * 0.65
                           + SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, input.noise.zw).g * 0.35;

                // A weak flame is shorter and thinner
                half along = saturate(input.along.x / max(lerp(0.35, 1, _Strength), 0.01));
                half density = pow(facing, 1.3) * (1 - pow(along, 1.6)) * 1.75 * lerp(0.55, 1, _Strength) - noise * (0.55 + 0.75 * _Torn * along);

                half alpha = smoothstep(0, 0.5, density) * smoothstep(-0.02, 0.1, input.along.x) * saturate(_Strength * 5);
                float eye = LinearEyeDepth(input.world, GetWorldToViewMatrix());
                float behind = LinearEyeDepth(SampleSceneDepth(input.position.xy / _ScaledScreenParams.xy), _ZBufferParams);
                alpha *= saturate((behind - eye) / _Softness) * (1 - _XRayFade * _XRayView);

                half3 color = lerp(_EdgeColor.rgb, _BodyColor.rgb, smoothstep(0.05, 0.45, density));
                color = lerp(color, _CoreColor.rgb, smoothstep(0.7, 1.3, density));
                color = MixFog(color, input.along.y);
                return half4(color * alpha, alpha * _Cover);
            }
            ENDHLSL
        }
    }
}
