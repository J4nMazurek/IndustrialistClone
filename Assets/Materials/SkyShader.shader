// The sky: a gradient, the sun with a glow around it, the moon and stars, and soft clouds that drift.
// The horizon has the same colour as the fog, so the ground fades into it. Daylight.cs sets both,
// and changes the colours and the clouds with the time of day and the weather.
Shader "Custom/Sky"
{
    Properties
    {
        _HorizonColor ("Horizon", Color) = (0.74, 0.81, 0.87, 1)
        _ZenithColor ("Zenith", Color) = (0.16, 0.36, 0.66, 1)
        _Falloff ("Horizon height", Range(0.1, 1)) = 0.42

        [Header(Sun)]
        [HDR] _SunColor ("Sun", Color) = (6, 5, 3.6, 1)
        _SunSize ("Size in degrees", Range(0.1, 5)) = 1.1
        _GlowStrength ("Glow", Range(0, 1)) = 0.55

        [Header(Clouds)]
        _CloudColor ("Colour", Color) = (1, 0.98, 0.95, 1)
        _CloudShade ("Shaded side", Color) = (0.66, 0.72, 0.8, 1)
        _CloudCover ("Cover", Range(0, 1)) = 0.42
        _CloudScale ("Scale", Range(0.1, 4)) = 1.1
        _CloudSpeed ("Speed", Range(0, 0.1)) = 0.006
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _HorizonColor, _ZenithColor, _SunColor, _CloudColor, _CloudShade;
                float _Falloff, _SunSize, _GlowStrength, _CloudCover, _CloudScale, _CloudSpeed;
            CBUFFER_END
            #define WIND float2(0.944, 0.33)   // the way it blows, the same as in RainShader and the smoke
            float3 _SunDirection, _MoonDirection;   // towards them
            float _SkyNight;        // 0 = day, 1 = night
            float _CloudMove;       // how far the wind has blown the clouds
            float4 _SkyFlash;       // direction and strength of lightning far away

            struct Varyings { float4 position : SV_POSITION; float3 direction : TEXCOORD0; };

            Varyings Vert(float4 position : POSITION)
            {
                Varyings output;
                output.position = TransformObjectToHClip(position.xyz);
                output.direction = position.xyz;
                return output;
            }

            float Hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x),
                            lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), f.x), f.y);
            }

            float Clouds(float2 p)
            {
                float sum = 0, size = 0.5;
                for (int i = 0; i < 5; i++)
                {
                    sum += Noise(p) * size;
                    p = mul(float2x2(1.6, 1.2, -1.2, 1.6), p) + 17.3;
                    size *= 0.5;
                }
                return sum;
            }

            // One star in some of the cells of a grid around the camera
            float Stars(float3 view)
            {
                float3 p = view * 70, cell = floor(p);
                float random = Hash(cell.xy + cell.z * 37.1);
                float3 middle = cell + 0.5 + 0.3 * (float3(random, frac(random * 57.3), frac(random * 113.7)) * 2 - 1);
                float size = lerp(0.06, 0.13, frac(random * 331.9));
                return smoothstep(size, size * 0.4, length(p - middle)) * step(0.8, frac(random * 91.7));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 view = normalize(input.direction);
                float height = saturate(view.y);
                half3 color = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(height, _Falloff) * smoothstep(0, 0.06, height));

                float toSun = saturate(dot(view, _SunDirection));
                half3 light = _SunColor.rgb / max(max(_SunColor.r, _SunColor.g), max(_SunColor.b, 0.00001));
                float above = smoothstep(0, 0.12, height);   // none on the horizon, because the fog has no glow either
                color += light * (pow(toSun, 8) * 0.25 + pow(toSun, 90) * 0.7) * _GlowStrength * above * (1 - _SkyNight);

                float toMoon = saturate(dot(view, _MoonDirection));
                const half3 moonlight = half3(0.75, 0.86, 1);
                color += moonlight * (pow(toMoon, 60) * 0.06 + pow(toMoon, 900) * 0.12) * _GlowStrength * _SkyNight;

                float edge = cos(radians(_SunSize)), inside = cos(radians(_SunSize * 0.8));
                float sun = smoothstep(edge, inside, toSun);

                // Clouds on a flat layer, so they get smaller towards the horizon
                float2 place = view.xz / max(view.y + 0.08, 0.02) * _CloudScale - WIND * _CloudMove;
                float thick = Clouds(place);
                float limit = lerp(0.75, 0.25, _CloudCover);
                float cover = smoothstep(limit, limit + 0.22, thick) * smoothstep(0.03, 0.25, height);
                float towardsSun = Clouds(place + lerp(_SunDirection.xz, _MoonDirection.xz, _SkyNight) * 0.18);   // thinner on the lit side
                half3 cloud = lerp(_CloudShade.rgb, _CloudColor.rgb, saturate(0.55 + (thick - towardsSun) * 3));
                cloud += light * pow(toSun, 12) * 0.3 * _GlowStrength * (1 - _SkyNight);

                // Lights up the clouds from behind, brightest where they are thin
                float flash = _SkyFlash.w * pow(saturate(dot(view, _SkyFlash.xyz)), 26);
                cloud += half3(0.34, 0.4, 0.54) * flash * saturate(1.3 - thick);

                color += _SunColor.rgb * sun * (1 - cover);
                if (_SkyNight > 0)
                {
                    float moon = smoothstep(cos(radians(1.25)), cos(radians(1.1)), toMoon);
                    float spots = 0.72 + 0.28 * smoothstep(0.3, 0.6, Noise((view.xy - _MoonDirection.xy) * 110 + 5));
                    color += Stars(view) * 0.8 * _SkyNight * _SkyNight * above * (1 - moon) * (1 - cover);
                    color = lerp(color, moonlight * spots * 1.5, moon * _SkyNight * (1 - cover));
                }
                color = lerp(color, cloud, cover * 0.85);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
