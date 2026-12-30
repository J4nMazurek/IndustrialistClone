// The x-ray look of construction mode, drawn by BlueprintPass.cs. Everything is flat quads that face up,
// and the shapes on them are worked out per pixel, so they stay sharp at every zoom.
Shader "Custom/Blueprint"
{
    Properties
    {
        _Darken ("Darken", Color) = (0.36, 0.43, 0.56, 1)
        _GridColor ("Grid", Color) = (0.55, 0.75, 1, 0.1)
        [HideInInspector] _MainTex ("Icon to copy", 2D) = "black" {}   // Graphics.Blit only fills it if it's listed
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

        // Copies an icon into the array of pictures. Dark edges would show up when it gets small, hence the alpha.
        Pass
        {
            Name "BlueprintPicture"
            ZTest Always
            Blend Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert (float4 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(position.xyz);
                o.uv = uv;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                return half4(color.rgb * color.a, color.a);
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
            #define PLACES 16         // for items, the same as in PipeContents.cs

            float4 _LayerAlpha;       // pipes and ports, power, guides
            // Wires: phase and strength, negative = backwards. Pipe networks: phase, strength and where their contents start.
            StructuredBuffer<float4> _BlueprintStates;
            StructuredBuffer<float4> _BlueprintContents;   // see PipeContents.Write
            TEXTURE2D_ARRAY(_Pictures);
            SAMPLER(sampler_Pictures);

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
                nointerpolation float2 state : TEXCOORD2;   // pipes: how far things moved within a cell, and strength
                nointerpolation float4 leaving : TEXCOORD3;    // pipes: what is on its way out of the cell
                nointerpolation float4 entering : TEXCOORD4;   // and what is on its way in
                half4 color : COLOR;
            };

            Varyings vert (Attributes v)
            {
                int shape = (int)v.shape.w;
                uint packed = (uint)(v.more.w + 0.5);   // never negative, and uints divide faster
                float4 state = _BlueprintStates[packed / 4];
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
                o.state = state.xy;
                o.leaving = o.entering = 0;
                if (shape == PIPE)
                {
                    uint number = (uint)(v.more.z + 0.5), start = (uint)(state.z + 0.5);
                    uint order = (number >> 12) & 15, moved = (uint)state.x;
                    if (number >> 16)
                    {
                        o.leaving = _BlueprintContents[start];
                        o.state.x = order - state.x;
                    }
                    else
                    {
                        // Every item keeps its place in the list while it goes through the cells
                        uint place = (number >> 4) & 255 ? order + PLACES - moved : order;
                        o.leaving = _BlueprintContents[start + (place & (PLACES - 1))];
                        o.entering = _BlueprintContents[start + ((place + PLACES - 1) & (PLACES - 1))];
                        o.state.x = frac(state.x);
                    }
                }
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

            // Puts something in front, both already multiplied by their alpha
            half4 Over (half4 front, half4 back) { return front + back * (1 - front.a); }

            // The way a side goes: 1 = out of the cell, -1 = into it, 0 = nothing moves there
            float GetWay (int side, int entries, int exits) { return exits & side ? 1 : entries & side ? -1 : 0; }

            // How far along its way through the cell a point is, from -0.5 to 0.5. It runs around the corners,
            // and fits the next cell at every edge.
            float GetAlong (float2 p, int entries, int exits)
            {
                float2 a = saturate(abs(p));
                float x = GetWay(p.x > 0 ? 2 : 8, entries, exits), y = GetWay(p.y > 0 ? 1 : 4, entries, exits);
                if (x * y < 0)
                {
                    float2 q = max(1 - (x < 0 ? a : a.yx), 1e-3);   // first the way in, then the way out
                    return atan2(q.x, q.y) / HALF_PI - 0.5;
                }
                return 0.5 * (x * y > 0 ? x * max(a.x, a.y) : x * a.x + y * a.y);
            }

            // Liquids are a stream with soft waves, gases are puffs and molten metal glows between darker crust.
            // The patterns go along with the flow, and stand still where nothing moves.
            half4 Fluid (Varyings i, float2 p, float middle, int entries, int exits)
            {
                float pixels = i.info.z, full = frac(i.leaving.w);
                int look = (int)i.leaving.w;   // FluidLook
                float width = lerp(0.08, 0.36, full), across = saturate(middle / width);
                float2 a = abs(p);
                float dead = GetWay(a.x > a.y ? (p.x > 0 ? 2 : 8) : (p.y > 0 ? 1 : 4), entries, exits) == 0
                    ? saturate((max(a.x, a.y) - 0.3) * 3) : 0;
                if ((entries | exits) == 0) dead = 1;
                float along = dead > 0.5 ? (a.x > a.y ? p.x : p.y) * 0.5 : GetAlong(p, entries, exits) + i.state.x;   // cells
                float close = saturate((pixels - 4) / 5);   // patterns are only noise from far away
                half3 color = i.leaving.rgb;
                float shown = saturate(full * 8);

                if (look == 1)
                {
                    // Two puffs per cell, with a thin haze in between
                    float2 q = float2(frac(along * 2) - 0.5, middle);
                    float r = lerp(0.16, 0.36, full), d = length(q) - r;
                    float puff = lerp(0.6, Cover(d, pixels), close);
                    float haze = Cover(middle - r * 0.8, pixels) * 0.3;
                    color *= 1.15 - 0.55 * saturate(dot(q, q) / (r * r));
                    float cover = max(puff * Cover(middle - r, pixels), haze) * shown;
                    return half4(color, 1) * cover;
                }

                float cover = Cover(middle - width, pixels) * shown;
                if (look == 2)
                {
                    float crust = sin(TWO_PI * along + middle * 5) * sin(TWO_PI * 2 * along - middle * 7 + 1.3);
                    crust = smoothstep(0.1, 0.45, crust) * close * (0.4 + 0.6 * across);
                    color = color * lerp(2.2, 0.75, across) + 0.02;
                    return half4(color * (1 - 0.85 * crust), 1) * cover;
                }

                float wave = 0.5 - 0.5 * cos(PI * along);   // every 2 cells
                wave *= wave * i.state.y * (1 - dead);
                color = color * (1.1 - 0.5 * across * across + 0.5 * wave) + 0.1 * wave   // round, like a tube
                    + 0.06 * saturate(1 - across * 2.5);   // with a shine, or crude oil looks empty
                return half4(color, 1) * cover;
            }

            half4 Item (float2 p, float4 item, float pixels)
            {
                float size = frac(item.w);
                if (size <= 0.01) return 0;
                float r = max(0.5, 2.2 / pixels) * size, d = length(p) - r;
                float body = Cover(d, pixels), outer = Cover(d - max(0.07, 1 / pixels), pixels);
                float rim = Cover(abs(d + 0.07) - max(0.07, 0.5 / pixels), pixels);
                half3 color = lerp(item.rgb, 0.35, rim * saturate(1 - Luminance(item.rgb) * 14));   // or coal is too dark to see
                half4 result = half4(color * body, outer);

                // Its picture, as soon as that is big enough to see
                float2 uv = p / (r * 2.5);
                float visible = saturate((pixels - 14) / 6) * (item.w >= 1 ? 1 : 0);
                if (visible > 0 && max(abs(uv.x), abs(uv.y)) < 0.5)
                {
                    // Darker behind bright things and lighter behind dark ones like coal
                    half3 back = lerp(0.1 + item.rgb, item.rgb * 0.45, saturate(Luminance(item.rgb) * 5));
                    result.rgb = lerp(result.rgb, back * body, visible * (1 - rim));
                    float level = log2(64 / (r * 2.5 * pixels));
                    half4 picture = SAMPLE_TEXTURE2D_ARRAY_LOD(_Pictures, sampler_Pictures, uv + 0.5, floor(item.w) - 1, level);
                    picture.rgb *= 1.6;
                    result = Over(picture * visible, result);
                }
                return result;
            }

            // At most one item is on its way along each side
            half4 Items (Varyings i, float2 p, int entries, int exits)
            {
                float moved = i.state.x;
                if ((entries | exits) == 0) return Item(p, i.leaving, i.info.z);

                const float2 sides[4] = { float2(0, 1), float2(1, 0), float2(0, -1), float2(-1, 0) };
                float2 nearest = 9;
                float4 item = 0;
                for (int n = 0; n < 4; n++)
                {
                    int way = (int)GetWay(1 << n, entries, exits);
                    if (way == 0) continue;
                    float2 q = p - sides[n] * 2 * (way > 0 ? moved : 1 - moved);
                    if (dot(q, q) >= dot(nearest, nearest)) continue;
                    nearest = q;
                    item = way > 0 ? i.leaving : i.entering;
                }
                // They grow and shrink where a line just starts or stops
                float size = frac(item.w), change = 1;
                if (exits == 0) change = saturate((1 - moved) * 4);
                else if (entries == 0) change = saturate(moved * 4);
                item.w = floor(item.w) + size * change;
                return Item(nearest, item, i.info.z);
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
                    // Seen as a see-through tube with its contents. north is up. See BlueprintView.GetNumber.
                    int bits = (int)(number + 0.5), sides = bits & 15, entries = (bits >> 4) & 15, exits = (bits >> 8) & 15;
                    float d = length(p);
                    if (sides & 1) d = min(d, Segment(p, float2(0, 1.5)));
                    if (sides & 2) d = min(d, Segment(p, float2(1.5, 0)));
                    if (sides & 4) d = min(d, Segment(p, float2(0, -1.5)));
                    if (sides & 8) d = min(d, Segment(p, float2(-1.5, 0)));
                    float middle = d;
                    d -= 0.42;
                    float wall = max(0.09, 1.3 / pixels);
                    float inside = Cover(d, pixels), rim = Cover(abs(d + wall * 0.5) - wall * 0.5, pixels);
                    float shadow = Cover(d - max(0.07, 1 / pixels), pixels);
                    result = half4(color * max(rim, inside * 0.05), max(rim, max(inside * 0.75, shadow * 0.55)));
                    if (bits >> 16) result = lerp(Over(Fluid(i, p, middle, entries, exits), result), half4(color, 1), rim);
                    else result = Over(Items(i, p, entries, exits), result);
                }
                else if (shape == ARROW)
                {
                    // It stands still, because what is in the pipes moves. The dark edge keeps it readable on top of that.
                    float d = Chevron(p, 0.75, max(0.2, 0.8 / pixels));
                    float cover = Cover(d, pixels), outer = Cover(d - max(0.2, 0.9 / pixels), pixels);
                    result = half4(lerp(color, half3(1, 1, 1), 0.7) * 0.85 * cover, max(cover, outer * 0.6));
                    // Far away every other one is enough. number = its place along the way.
                    if (frac(number / 2) > 0.25) result *= saturate((pixels / 0.24 - 14) / 4);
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
