Shader "Custom/PlacementPreview"
{
    Properties
    {
        [HideInInspector] [HDR] _Color ("Color, set by PlacementPreview", Color) = (0.2, 0.7, 2.0, 1)
        _FillAlpha ("Fill Alpha", Range(0,1)) = 0.2
        _RimPower ("Rim Power", Range(0.5, 8)) = 2.5
        _RimStrength ("Rim Strength", Range(0, 5)) = 2
        _LineDensity ("Scanline Density", Float) = 6
        _LineSpeed ("Scanline Speed", Float) = 0.5
        _LineStrength ("Scanline Strength", Range(0,1)) = 0.1
        _PulseSpeed ("Pulse Speed", Float) = 3
        _OutlineMeters ("Outline Width (meters)", Range(0, 1)) = 0.25
        _OutlineMinPixels ("Outline Min (px at 1080p)", Range(0, 128)) = 3
        _OutlineMaxPixels ("Outline Max (px at 1080p)", Range(0, 128)) = 32
        _OutlineAlpha ("Outline Alpha", Range(0,1)) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Depth test", Float) = 4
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
            half  _OutlineMeters, _OutlineMinPixels, _OutlineMaxPixels, _OutlineAlpha;
        CBUFFER_END

        // The mask only holds 0 to 1 in every channel. The root keeps dark colours precise.
        #define OUTLINE_RANGE 4.0
        half3 PackOutline(half3 color)   { return sqrt(saturate(color / OUTLINE_RANGE)); }
        half3 UnpackOutline(half3 color) { return color * color * OUTLINE_RANGE; }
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
            ZTest [_ZTest]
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

        // Pass 3: visible silhouette in its own colour, drawn into a mask by PlacementOutlinePass.cs
        Pass
        {
            Name "PreviewOutlineMask"
            Tags { "LightMode"="PlacementOutlineMask" }
            ZWrite Off
            ZTest [_ZTest]
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert (float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }
            half4 frag () : SV_Target { return half4(PackOutline(_Color.rgb), 1); }
            ENDHLSL
        }

        // Passes 4 to 6 are fullscreen and run by PlacementOutlinePass.cs. They use a jump flood:
        // every pixel finds the offset to its nearest mask pixel, so wide outlines stay cheap.
        Pass
        {
            Name "PreviewFloodInit"
            Tags { "LightMode"="PlacementOutline" }
            Blend Off
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                int2 pixel = int2(i.texcoord * _BlitTexture_TexelSize.zw);
                float offset = LOAD_TEXTURE2D_X(_BlitTexture, pixel).a > 0.5 ? 0 : 10000;   // 10000 = nothing found
                return float4(offset, offset, 0, 0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "PreviewFloodStep"
            Tags { "LightMode"="PlacementOutline" }
            Blend Off
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _OutlineStep;

            float4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                int2 size  = int2(_BlitTexture_TexelSize.zw);
                int2 pixel = int2(i.texcoord * size);
                int  jump  = (int)_OutlineStep;

                float2 best = 10000;
                float  bestDist = 1e9;
                for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        int2   p = clamp(pixel + int2(x, y) * jump, 0, size - 1);
                        float2 o = LOAD_TEXTURE2D_X(_BlitTexture, p).rg;
                        if (o.x > 5000) continue;
                        o += p - pixel;
                        float d = dot(o, o);
                        if (d < bestDist) { bestDist = d; best = o; }
                    }
                return float4(best, 0, 0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "PreviewOutline"
            Tags { "LightMode"="PlacementOutline" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _OutlinePixels;   // from PlacementOutlinePass.cs, depends on the camera distance
            TEXTURE2D_X(_OutlineMask);

            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                int2   pixel  = int2(i.texcoord * _BlitTexture_TexelSize.zw);
                float2 offset = LOAD_TEXTURE2D_X(_BlitTexture, pixel).rg;
                float  dist   = length(offset);

                // Outside only, the fill already covers the inside
                float line01 = dist < 0.5 ? 0 : saturate(_OutlinePixels + 0.5 - dist);
                if (line01 <= 0) return 0;

                // Takes the colour of what it goes around, so blue and red can stand side by side
                half4 nearest = LOAD_TEXTURE2D_X(_OutlineMask, pixel + int2(round(offset)));
                return half4(UnpackOutline(nearest.rgb / max(nearest.a, 0.01)), line01 * _OutlineAlpha);
            }
            ENDHLSL
        }
    }
}
