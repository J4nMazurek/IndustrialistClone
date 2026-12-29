// The x-ray look of construction mode, drawn by BlueprintPass.cs. Everything is flat quads that face up,
// and the shapes on them are worked out per pixel, so they stay sharp at every zoom.
Shader "Custom/Blueprint"
{
    Properties
    {
        _Darken ("Darken", Color) = (0.36, 0.43, 0.56, 1)
        _GridColor ("Grid", Color) = (0.55, 0.75, 1, 0.1)
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        ZWrite Off
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Darken, _GridColor;
        CBUFFER_END

        float _BlueprintFade;         // 0 = first person, 1 = construction mode
        ENDHLSL

        // Darkens what is already on screen
        Pass
        {
            Name "BlueprintDarken"
            ZTest Always
            Blend DstColor Zero

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert (uint id : SV_VertexID) : SV_POSITION { return GetFullScreenTriangleVertexPosition(id); }
            half4 frag () : SV_Target { return half4(lerp(half3(1, 1, 1), _Darken.rgb, _BlueprintFade), 1); }
            ENDHLSL
        }

        // Lines between the cells, only on the ground
        Pass
        {
            Name "BlueprintGrid"
            ZTest LEqual
            Offset -1, -1
            Blend SrcAlpha One

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Varyings { float4 positionCS : SV_POSITION; float2 ground : TEXCOORD0; };

            Varyings vert (uint id : SV_VertexID)
            {
                // Two triangles around the camera, big enough for the whole view
                float2 corner = float2(id == 1 || id == 2 || id == 4 ? 1 : -1, id >= 2 && id != 3 ? 1 : -1);
                Varyings o;
                o.ground = corner * 150 + _WorldSpaceCameraPos.xz;
                o.positionCS = TransformWorldToHClip(float3(o.ground.x, 0.02, o.ground.y));
                return o;
            }

            float Line (float2 p, float size)
            {
                p /= size;
                float2 pixel = max(fwidth(p), 1e-5);
                float2 near = abs(frac(p - 0.5) - 0.5) / pixel;
                return saturate(1 - min(near.x, near.y)) * saturate((0.12 - max(pixel.x, pixel.y)) * 20);
            }

            half4 frag (Varyings i) : SV_Target
            {
                float strength = max(Line(i.ground, 1) * 0.6, Line(i.ground, 10));
                return half4(_GridColor.rgb, _GridColor.a * strength * _BlueprintFade);
            }
            ENDHLSL
        }

        // All the lines and markers
        Pass
        {
            Name "BlueprintShapes"
            ZTest Always
            Blend One OneMinusSrcAlpha   // so a glow can add light and an outline can take it away

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag

            // The same numbers as BlueprintMesh.Shape
            #define PIPE 0
            #define ARROW 1
            #define WIRE 2
            #define ITEM_PORT 3
            #define FLUID_PORT 4
            #define POWER 5
            #define LIT 6
            #define TILE 7

            #define REACH 1.6         // how far a quad goes past its shape, for the glow
            #define WIRE_SPACING 3.0  // metres between two pulses, the same as in BlueprintView.cs

            float4 _LayerAlpha;       // pipes and ports, power, guides
            StructuredBuffer<float2> _BlueprintStates;   // wires: phase and strength, negative = backwards. Pipe networks: 0 and strength.

            struct Attributes
            {
                float3 positionWS : POSITION;
                float4 shape : TEXCOORD0;   // corner x and y (wires: side and metres along it), half size, shape
                float4 more : TEXCOORD1;    // direction x and z, a number for the shape, layer + 4 * state
                float4 color : COLOR;       // sRGB
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 local : TEXCOORD0;
                nointerpolation float3 info : TEXCOORD1;    // shape, its number, pixels per unit of local
                nointerpolation float2 state : TEXCOORD2;
                half4 color : COLOR;
            };

            Varyings vert (Attributes v)
            {
                int shape = (int)v.shape.w;
                uint packed = (uint)(v.more.w + 0.5);   // never negative, and uints divide faster
                float2 state = _BlueprintStates[packed / 4];
                float2 forward = v.more.xy;
                float2 right = float2(forward.y, -forward.x);

                // Small things keep a minimum size in pixels, so they stay readable from far away
                float depth = abs(TransformWorldToHClip(v.positionWS).w);
                float pixels = _ScreenParams.y * 0.5 * abs(UNITY_MATRIX_P._m11) / depth;   // per metre
                float smallest = shape == ITEM_PORT || shape == FLUID_PORT ? 10 : shape == POWER ? 8
                    : shape == LIT ? 13 : shape == WIRE ? 1.6 : shape == ARROW ? 3.5 : 0;
                float size = max(v.shape.z, smallest * _ScreenParams.y / 1080 / pixels);
                if (shape == LIT && v.more.z > 0.5) size *= 1.08 + 0.08 * sin(_Time.y * 5);   // the selected one

                Varyings o;
                float2 offset;
                if (shape == WIRE)
                {
                    offset = right * v.shape.x * size * REACH * 2;
                    o.local = float2(v.shape.x * REACH * 2, v.shape.y);
                }
                else
                {
                    o.local = v.shape.xy * (shape == PIPE ? 1 : REACH);
                    offset = (right * o.local.x + forward * o.local.y) * size;
                }

                o.positionCS = TransformWorldToHClip(v.positionWS + float3(offset.x, 0, offset.y));
                o.info = float3(shape, v.more.z, size * pixels);
                o.state = state;
                o.color.rgb = SRGBToLinear(v.color.rgb);
                o.color.a = v.color.a * _LayerAlpha[packed % 4];
                return o;
            }

            float Segment (float2 p, float2 end)
            {
                return length(p - end * saturate(dot(p, end) / dot(end, end)));
            }

            // Distance to a chevron that points up
            float Chevron (float2 p, float width, float thick)
            {
                p.x = abs(p.x);
                float2 tip = float2(0, width * 0.5), end = float2(width, -width * 0.5);
                float2 along = end - tip, q = p - tip;
                return length(q - along * saturate(dot(q, along) / dot(along, along))) - thick;
            }

            // A plate with a point at the front
            float ItemShape (float2 p)
            {
                p.x = abs(p.x);
                float front = dot(p - float2(0, 1), float2(0.6, 0.8));
                return max(max(p.x - 0.68, -p.y - 0.7), front);
            }

            // A drop with the point at the front
            float FluidShape (float2 p)
            {
                p = float2(abs(p.x), p.y + 0.16);
                const float r1 = 0.7, r2 = 0.05, h = 1.1;
                float b = (r1 - r2) / h, a = sqrt(1 - b * b), k = dot(p, float2(-b, a));
                if (k < 0) return length(p) - r1;
                if (k > a * h) return length(p - float2(0, h)) - r2;
                return dot(p, float2(a, b)) - r1;
            }

            float Bolt (float2 p)
            {
                const float2 v[6] = { float2(0.12, 0.62), float2(-0.36, -0.1), float2(-0.04, -0.1),
                    float2(-0.12, -0.62), float2(0.36, 0.1), float2(0.04, 0.1) };
                float d = dot(p - v[0], p - v[0]), s = 1;
                for (int i = 0, j = 5; i < 6; j = i, i++)
                {
                    float2 e = v[j] - v[i], w = p - v[i];
                    float2 b = w - e * saturate(dot(w, e) / dot(e, e));
                    d = min(d, dot(b, b));
                    bool3 c = bool3(p.y >= v[i].y, p.y < v[j].y, e.x * w.y > e.y * w.x);
                    if (all(c) || all(!c)) s = -s;
                }
                return s * sqrt(d);
            }

            float Cover (float distance, float pixels) { return saturate(0.5 - distance * pixels); }

            // A filled shape with a dark outline and a glow around it
            half4 Badge (float2 p, float d, half3 color, float pixels, float glow)
            {
                float body = Cover(d, pixels), outer = Cover(d - max(0.12, 1.5 / pixels), pixels);
                float edge = saturate((REACH - max(abs(p.x), abs(p.y))) * 3);
                half3 light = color * glow * exp(-max(d, 0) * 4) * edge;
                return half4(lerp(half3(0.005, 0.01, 0.02), color, body) * outer + light * (1 - outer), outer * 0.9);
            }

            half4 frag (Varyings i) : SV_Target
            {
                int shape = (int)(i.info.x + 0.5);
                float number = i.info.y, pixels = i.info.z;
                float2 p = i.local;
                half3 color = i.color.rgb;
                half4 result = 0;

                if (shape == PIPE)
                {
                    // number = the sides it is open to, north is up. Seen as a see-through tube.
                    int sides = (int)(number + 0.5);
                    float d = length(p);
                    if (sides & 1) d = min(d, Segment(p, float2(0, 1.5)));
                    if (sides & 2) d = min(d, Segment(p, float2(1.5, 0)));
                    if (sides & 4) d = min(d, Segment(p, float2(0, -1.5)));
                    if (sides & 8) d = min(d, Segment(p, float2(-1.5, 0)));
                    d -= 0.42;
                    float wall = max(0.09, 1.3 / pixels);
                    float inside = Cover(d, pixels), rim = Cover(abs(d + wall * 0.5) - wall * 0.5, pixels);
                    float shadow = Cover(d - max(0.07, 1 / pixels), pixels);
                    result = half4(color * max(rim, inside * 0.22), max(rim, max(inside * 0.6, shadow * 0.55)));
                }
                else if (shape == ARROW)
                {
                    // Brighter where a wave runs over it, if there is something in the pipes
                    float wave = frac(number / 5 - _Time.y * 0.9);
                    wave = i.state.y * pow(wave, 5);
                    float cover = Cover(Chevron(p, 0.75, max(0.2, 0.8 / pixels)), pixels);
                    result = half4(lerp(color, half3(1, 1, 1), 0.55 + 0.45 * wave), 1) * cover;
                    result.rgb *= 0.7 + 0.15 * i.state.y + 0.5 * wave;
                }
                else if (shape == WIRE)
                {
                    float strength = abs(i.state.y), d = abs(p.x) - 1;   // negative = the other way
                    float t = (p.y - i.state.x) / WIRE_SPACING;
                    t = i.state.y > 0 ? frac(t) : 1 - frac(t);
                    float pulse = strength <= 0 ? 0 : t * t * t;
                    float body = Cover(d, pixels), outer = Cover(d - max(0.4, 1.2 / pixels), pixels);
                    half3 light = color * lerp(0.3, 0.55, strength) + lerp(color, half3(1, 1, 1), 0.6) * pulse * strength;
                    float glow = pulse * strength * 0.5 * exp(-max(d, 0) * 1.6) * saturate((REACH * 2 - abs(p.x)) * 1.5);
                    result = half4(light * body + color * glow * (1 - outer), max(body, outer * 0.6));
                }
                else if (shape == ITEM_PORT || shape == FLUID_PORT)
                {
                    float d = shape == ITEM_PORT ? ItemShape(p) : FluidShape(p);
                    result = Badge(p, d, color, pixels, number);
                    float mark = Cover(Chevron(p + float2(0, 0.12), 0.34, 0.1), pixels) * Cover(d, pixels);
                    result.rgb = lerp(result.rgb, half3(0.01, 0.015, 0.03), mark * 0.85);
                }
                else if (shape == POWER || shape == LIT)
                {
                    float d = (abs(p.x) + abs(p.y) - 0.95) * 0.7071;
                    result = Badge(p, d, color, pixels, shape == LIT ? 0.9 : 0.25);
                    bool refused = shape == LIT && number < -0.5;
                    float2 q = abs(p);
                    float cross = max(abs(q.x - q.y) * 0.7071 - 0.1, q.x + q.y - 0.72);
                    float mark = Cover(refused ? cross : Bolt(p), pixels);
                    result.rgb = lerp(result.rgb, half3(0.01, 0.01, 0.02), mark * 0.9);
                    if (shape == LIT)
                    {
                        float ring = Cover(abs(length(p) - 1.25) - max(0.07, 1 / pixels), pixels);
                        result = lerp(result, half4(color, 1), ring);
                    }
                }
                else if (shape == TILE)
                {
                    // The cell a pipe has to go. number = how strongly it is filled.
                    float2 q = abs(p);
                    float d = max(q.x, q.y) - 0.94;
                    float rim = Cover(abs(d + 0.08) - max(0.07, 1 / pixels), pixels);
                    rim *= step(0.3, min(q.x, q.y) + number);   // only the corners while it's empty
                    float inside = Cover(d, pixels);
                    float a = max(rim, inside * (0.18 + 0.3 * number));
                    result = half4(color * a, a);
                }
                return result * i.color.a;
            }
            ENDHLSL
        }
    }
}
