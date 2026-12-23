Shader "Custom/PlacementPreview"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (0.2, 0.7, 2.0, 1)
        _FillAlpha ("Fill Alpha", Range(0,1)) = 0.2
        _RimPower ("Rim Power", Range(0.5, 8)) = 2.5
        _RimStrength ("Rim Strength", Range(0, 5)) = 2
        _LineDensity ("Scanline Density", Float) = 6
        _LineSpeed ("Scanline Speed", Float) = 0.5
        _LineStrength ("Scanline Strength", Range(0,1)) = 0.1
        _PulseSpeed ("Pulse Speed", Float) = 3
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            half  _FillAlpha, _RimPower, _RimStrength;
            half  _LineDensity, _LineSpeed, _LineStrength, _PulseSpeed;
        CBUFFER_END
        ENDHLSL

        // Pass 1: depth only, so overlapping inner faces don't stack up
        Pass
        {
            Name "PreviewDepth"
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite On
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert (float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }
            half4 frag () : SV_Target { return 0; }
            ENDHLSL
        }

        // Pass 2: transparent tinted fill + fresnel rim + scanlines
        Pass
        {
            Name "PreviewFill"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS   = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));

                half fresnel = pow(1.0 - saturate(dot(n, v)), _RimPower) * _RimStrength;
                half scan    = step(0.5, frac(i.positionWS.y * _LineDensity - _Time.y * _LineSpeed)) * _LineStrength;
                half pulse   = 0.85 + 0.15 * sin(_Time.y * _PulseSpeed);

                half  alpha = saturate((_FillAlpha + fresnel + scan) * pulse) * _Color.a;
                half3 col   = _Color.rgb * (1.0 + fresnel);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}