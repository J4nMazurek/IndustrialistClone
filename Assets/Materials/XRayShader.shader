// The x-ray look of construction mode, drawn by XRayPass.cs. Everything is flat quads that face up,
// and the shapes on them are worked out per pixel, so they stay sharp at every zoom.
// All settings come from XRayView, there is nothing to change on the material.
Shader "Custom/XRay"
{
    Properties
    {
        [HideInInspector] _SceneTint ("Scene tint", Color) = (0.36, 0.43, 0.56, 1)
        [HideInInspector] _GridColor ("Grid", Color) = (0.55, 0.75, 1, 0.1)
        [HideInInspector] _FullColor ("Full node", Color) = (1, 0.16, 0.08, 1)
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
            half4 _SceneTint, _GridColor, _FullColor;
        CBUFFER_END

        float _BackgroundFade;   // for the tint and the grid, 0 = first person, 1 = construction mode
        ENDHLSL

        // Darkens what is already on screen
        Pass
        {
            Name "XRayDarken"
            ZTest Always
            Blend DstColor Zero

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert (uint id : SV_VertexID) : SV_POSITION { return GetFullScreenTriangleVertexPosition(id); }
            half4 frag () : SV_Target { return half4(lerp(half3(1, 1, 1), _SceneTint.rgb, _BackgroundFade), 1); }
            ENDHLSL
        }

        // Lines between the cells, only on the ground
        Pass
        {
            Name "XRayGrid"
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
                return half4(_GridColor.rgb, _GridColor.a * strength * _BackgroundFade);
            }
            ENDHLSL
        }

        // Copies an icon into the array of pictures. Dark edges would show up when it gets small, hence the alpha.
        Pass
        {
            Name "XRayPicture"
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
            Name "XRayShapes"
            ZTest Always
            Blend One OneMinusSrcAlpha   // so a glow can add light and an outline can take it away

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag

            // The same numbers as XRayKind in XRayMesh.cs
            #define PIPE 0
            #define ARROW 1
            #define WIRE 2
            #define ITEM_PORT 3
            #define FLUID_PORT 4
            #define POWER 5
            #define LIT_POWER 6
            #define TILE 7
            #define FIXTURE 8
            #define PORT_PICTURE 9
            #define CABLE 10

            // The same numbers as FixtureKind
            #define ONE_WAY 1
            #define VALVE 2
            #define FILTER 3
            #define OVERFLOW 4
            #define SPLITTER 5
            #define MERGER 6
            #define METER 7
            #define HEAT_GATE 8
            #define DRAIN 9

            // The same numbers as FluidLook
            #define GAS 1
            #define MOLTEN 2

            // The same bits as PipeSides
            #define NORTH 1
            #define EAST 2
            #define SOUTH 4
            #define WEST 8

            // NodeLight + 1, 0 = not lit up
            #define SELECTED 2
            #define REFUSED 3

            #define PLACES 16   // the same as ItemPlaces.Count, a power of two
            #define REACH 1.6   // how far a quad goes past its shape, for the glow

            // Small things keep a minimum size, so they stay readable from far away. By kind, pixels on a 1080p screen.
            static const float SMALLEST[11] = { 0, 3.5, 1.6, 10, 10, 8, 13, 0, 9, 0, 1.3 };

            float4 _LayerAlpha;    // the same order as XRayLayer
            float _ArrowSize;      // metres
            float _PulseSpacing;   // metres
            float _PulseBrightness;
            float _PictureSize;    // pixels

            // Pipe networks: phase in cells, strength, where their contents start.
            // Wires: phase in metres and strength. Nodes of poles and batteries: 1 if they are full. Ports: which picture.
            StructuredBuffer<float4> _XRayStates;
            StructuredBuffer<float4> _XRayContents;   // see PipeContents.Pack
            TEXTURE2D_ARRAY(_Pictures);
            SAMPLER(sampler_Pictures);

            struct Attributes   // see XRayMesh.Vertex
            {
                float3 positionWS : POSITION;
                float4 shape : TEXCOORD0;   // corner x and y (wires: side and metres along it), half size, kind
                float4 more : TEXCOORD1;    // direction x and z, a number for the shape, layer + 4 * state
                float4 color : COLOR;       // sRGB
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 local : TEXCOORD0;
                nointerpolation float3 info : TEXCOORD1;    // kind, its number, pixels per unit of local
                nointerpolation float2 state : TEXCOORD2;   // pipes: how far things moved within a cell, and strength
                nointerpolation float4 leaving : TEXCOORD3;    // pipes: what is on its way out of the cell
                nointerpolation float4 entering : TEXCOORD4;   // and what is on its way in
                half4 color : COLOR;
            };

            // The number of a power node: its color, how it is lit up and what is on it. See XRayMarkers.AddPowerNode.
            int GetNodeColor (float number) { return (int)(number + 0.5) & 3; }
            int GetLight (float number) { return ((int)(number + 0.5) >> 2) & 3; }
            int GetNodeMark (float number) { return (int)(number + 0.5) >> 4; }   // 0 = a bolt, 1 = the way in, 2 = output 1 and so on

            // For pipes, see XRayWorld.PackPipe for the number
            void ReadContents (inout Varyings o, float4 state)
            {
                uint number = (uint)(o.info.y + 0.5), start = (uint)(state.z + 0.5);
                uint order = (number >> 12) & 15, moved = (uint)state.x;
                if (number >> 16)   // a fluid
                {
                    o.leaving = _XRayContents[start];
                    o.state.x = order - state.x;
                    return;
                }
                // Every item keeps its place in the list while it goes through the cells
                bool moves = (number >> 4) & 255;
                uint place = moves ? order + PLACES - moved : order;
                o.leaving = _XRayContents[start + (place & (PLACES - 1))];
                o.entering = _XRayContents[start + ((place + PLACES - 1) & (PLACES - 1))];
                o.state.x = frac(state.x);
            }

            Varyings vert (Attributes v)
            {
                int kind = (int)v.shape.w;
                uint packed = (uint)(v.more.w + 0.5);   // never negative, and uints divide faster
                float4 state = _XRayStates[packed / 4];
                float2 forward = v.more.xy;
                float2 right = float2(forward.y, -forward.x);

                float depth = abs(TransformWorldToHClip(v.positionWS).w);
                float pixels = _ScreenParams.y * 0.5 * abs(UNITY_MATRIX_P._m11) / depth;   // per metre
                float size = max(v.shape.z, SMALLEST[kind] * _ScreenParams.y / 1080 / pixels);
                if (kind == LIT_POWER && GetLight(v.more.z) == SELECTED) size *= 1.08 + 0.08 * sin(_Time.y * 5);   // the selected one

                Varyings o;
                float2 offset;
                if (kind == WIRE || kind == CABLE)
                {
                    offset = right * v.shape.x * size * REACH * 2;
                    o.local = float2(v.shape.x * REACH * 2, v.shape.y);
                }
                else
                {
                    o.local = v.shape.xy * (kind == PIPE ? 1 : REACH);
                    offset = (right * o.local.x + forward * o.local.y) * size;
                }

                o.positionCS = TransformWorldToHClip(v.positionWS + float3(offset.x, 0, offset.y));
                o.info = float3(kind, v.more.z, size * pixels);
                o.state = state.xy;
                o.leaving = o.entering = 0;
                o.color.rgb = SRGBToLinear(v.color.rgb);
                o.color.a = v.color.a * _LayerAlpha[packed % 4];
                if (kind == PIPE) ReadContents(o, state);
                if (kind == PORT_PICTURE && packed >= 4) o.info.y = state.x;
                return o;
            }

            // ---- Shapes. All of these are distances to an edge, negative inside. ----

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

            // ---- Drawing. Colours are multiplied by their alpha already. ----

            // How much of a pixel a shape covers
            float Cover (float distance, float pixels) { return saturate(0.5 - distance * pixels); }

            // A filled shape with a dark outline and a glow around it
            half4 Badge (float2 p, float d, half3 color, float pixels, float glow)
            {
                float body = Cover(d, pixels), outer = Cover(d - max(0.12, 1.5 / pixels), pixels);
                float edge = saturate((REACH - max(abs(p.x), abs(p.y))) * 3);
                half3 light = color * glow * exp(-max(d, 0) * 4) * edge;
                return half4(lerp(half3(0.005, 0.01, 0.02), color, body) * outer + light * (1 - outer), outer * 0.9);
            }

            half4 Over (half4 front, half4 back) { return front + back * (1 - front.a); }

            // ---- What is inside the pipes ----

            // The way a side goes: 1 = out of the cell, -1 = into it, 0 = nothing moves there
            float GetWay (int side, int entries, int exits) { return exits & side ? 1 : entries & side ? -1 : 0; }

            // How far along its way through the cell a point is, from -0.5 to 0.5. It runs around the corners,
            // and fits the next cell at every edge.
            float GetAlong (float2 p, int entries, int exits)
            {
                float2 a = saturate(abs(p));
                float x = GetWay(p.x > 0 ? EAST : WEST, entries, exits);
                float y = GetWay(p.y > 0 ? NORTH : SOUTH, entries, exits);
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
                int look = (int)i.leaving.w;
                float width = lerp(0.08, 0.36, full), across = saturate(middle / width);

                // Towards a side where nothing moves, the pattern fades into one that stands still
                float2 a = abs(p);
                bool isSideways = a.x > a.y;
                int side = isSideways ? (p.x > 0 ? EAST : WEST) : (p.y > 0 ? NORTH : SOUTH);
                float dead = GetWay(side, entries, exits) == 0 ? saturate((max(a.x, a.y) - 0.3) * 3) : 0;
                if ((entries | exits) == 0) dead = 1;
                float along = dead > 0.5 ? (isSideways ? p.x : p.y) * 0.5 : GetAlong(p, entries, exits) + i.state.x;   // cells
                float close = saturate((pixels - 4) / 5);   // patterns are only noise from far away
                half3 color = i.leaving.rgb;
                float shown = saturate(full * 8);

                if (look == GAS)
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
                if (look == MOLTEN)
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

            // item: see PipeContents.Pack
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
                    float level = log2(_PictureSize / (r * 2.5 * pixels));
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
                float2 nearest = 9;   // further away than any of them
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

            // ---- One function for each kind ----

            // A see-through tube with its contents
            half4 Pipe (Varyings i, float2 p, half3 color, float pixels)
            {
                int bits = (int)(i.info.y + 0.5);   // see XRayWorld.PackPipe
                int sides = bits & 15, entries = (bits >> 4) & 15, exits = (bits >> 8) & 15;
                float middle = length(p);   // distance to the middle line
                if (sides & NORTH) middle = min(middle, Segment(p, float2(0, 1.5)));
                if (sides & EAST) middle = min(middle, Segment(p, float2(1.5, 0)));
                if (sides & SOUTH) middle = min(middle, Segment(p, float2(0, -1.5)));
                if (sides & WEST) middle = min(middle, Segment(p, float2(-1.5, 0)));
                float d = middle - 0.42;
                float wall = max(0.09, 1.3 / pixels);
                float inside = Cover(d, pixels), rim = Cover(abs(d + wall * 0.5) - wall * 0.5, pixels);
                float shadow = Cover(d - max(0.07, 1 / pixels), pixels);
                half4 result = half4(color * max(rim, inside * 0.05), max(rim, max(inside * 0.75, shadow * 0.55)));
                if (bits >> 16) result = lerp(Over(Fluid(i, p, middle, entries, exits), result), half4(color, 1), rim);
                else result = Over(Items(i, p, entries, exits), result);
                return result;
            }

            // It stands still, because what is in the pipes and wires moves. The dark edge keeps it readable on top of that.
            half4 Arrow (float2 p, half3 color, float pixels, float order)
            {
                float d = Chevron(p, 0.75, max(0.2, 0.8 / pixels));
                float cover = Cover(d, pixels), outer = Cover(d - max(0.2, 0.9 / pixels), pixels);
                half4 result = half4(lerp(color, half3(1, 1, 1), 0.7) * 0.85 * cover, max(cover, outer * 0.6));
                // Far away every other one is enough
                if (frac(order / 2) > 0.25) result *= saturate((pixels / (_ArrowSize * 0.5) - 14) / 4);
                return result;
            }

            half4 Wire (float2 p, half3 color, float pixels, float phase, float strength)
            {
                float d = abs(p.x) - 1;
                float t = frac((p.y - phase) / _PulseSpacing);
                float pulse = strength <= 0 ? 0 : t * t * t * _PulseBrightness;
                float body = Cover(d, pixels), outer = Cover(d - max(0.4, 1.2 / pixels), pixels);
                half3 light = color * lerp(0.3, 0.55, strength) + lerp(color, half3(1, 1, 1), 0.6) * pulse * strength;
                float glow = pulse * strength * 0.5 * exp(-max(d, 0) * 1.6) * saturate((REACH * 2 - abs(p.x)) * 1.5);
                return half4(light * body + color * glow * (1 - outer), max(body, outer * 0.6));
            }

            // Dashes that run along it while there is something on it, and a thin dark line while there isn't
            half4 Cable (float2 p, half3 color, float pixels, float isOn)
            {
                float d = abs(p.x) - 1;
                float body = Cover(d, pixels), outer = Cover(d - max(0.5, 1.2 / pixels), pixels);
                float dash = smoothstep(0.42, 0.5, abs(frac(p.y * 1.2 - _Time.y * 1.6) - 0.5) + 0.22);
                half3 light = isOn > 0.5 ? color * lerp(0.75, 1.25, dash) : color * 0.28;
                return half4(light * body, max(body, outer * 0.7));
            }

            half4 Port (float2 p, float d, half3 color, float pixels, float glow)
            {
                half4 result = Badge(p, d, color, pixels, glow);
                float mark = Cover(Chevron(p + float2(0, 0.12), 0.34, 0.1), pixels) * Cover(d, pixels);
                result.rgb = lerp(result.rgb, half3(0.01, 0.015, 0.03), mark * 0.85);
                return result;
            }

            float Bar (float2 p, float2 halfSize)
            {
                float2 q = abs(p) - halfSize;
                return max(q.x, q.y);
            }

            // Every color has its own shape too, for players who can't tell the colors apart: a circle for red, a square
            // for blue, a triangle for white, and a diamond for what fits all of them
            float NodeShape (float2 p, int color)
            {
                float2 q = abs(p);
                if (color == 1) return length(p) - 0.76;
                if (color == 2) return max(q.x, q.y) - 0.68;
                if (color == 3) return max(-p.y - 0.62, dot(float2(q.x, p.y), float2(0.8575, 0.5145)) - 0.5);
                return (q.x + q.y - 0.95) * 0.7071;
            }

            // A digit from 1 to 9, out of seven bars like on a pocket calculator
            float Digit (float2 p, int digit)
            {
                // Which of the bars are on: 1 top, 2 right above, 4 right below, 8 bottom, 16 left below, 32 left above, 64 middle
                static const int BARS[10] = { 63, 6, 91, 79, 102, 109, 125, 7, 127, 111 };
                const float2 lying = float2(0.27, 0.075), standing = float2(0.075, 0.27);
                int bars = BARS[clamp(digit, 0, 9)];
                if (digit == 1) p.x += 0.19;   // in the middle
                float d = 10;
                if (bars & 1) d = min(d, Bar(p - float2(0, 0.39), lying));
                if (bars & 2) d = min(d, Bar(p - float2(0.195, 0.195), standing));
                if (bars & 4) d = min(d, Bar(p - float2(0.195, -0.195), standing));
                if (bars & 8) d = min(d, Bar(p - float2(0, -0.39), lying));
                if (bars & 16) d = min(d, Bar(p - float2(-0.195, -0.195), standing));
                if (bars & 32) d = min(d, Bar(p - float2(-0.195, 0.195), standing));
                if (bars & 64) d = min(d, Bar(p, lying));
                return d;
            }

            // An arrow down onto a bar
            float WayIn (float2 p)
            {
                float d = min(Bar(p - float2(0, 0.3), float2(0.08, 0.26)), Bar(p - float2(0, -0.42), float2(0.3, 0.075)));
                return min(d, max(p.y - 0.06, dot(float2(abs(p.x), p.y), float2(0.77, -0.64)) - 0.2));
            }

            // A badge with a bolt. If a tool lights it up it has a ring, and a cross instead if it's refused.
            // A thick ring means that no more power fits through it.
            half4 PowerNode (float2 p, half3 color, float pixels, float number, bool isFull)
            {
                int nodeColor = GetNodeColor(number), light = GetLight(number);
                float d = NodeShape(p, nodeColor);
                half4 result = Badge(p, d, color, pixels, light > 0 ? 0.9 : 0.25);
                float2 q = abs(p);
                float cross = max(abs(q.x - q.y) * 0.7071 - 0.1, q.x + q.y - 0.72);
                float2 middle = nodeColor == 3 ? p * 1.3 + float2(0, 0.2) : p;   // a triangle has less room
                int sign = GetNodeMark(number);
                float symbol = light == REFUSED ? cross : sign == 0 ? Bolt(middle) : sign == 1 ? WayIn(p) : Digit(p, sign - 1);
                float mark = Cover(symbol, pixels) * Cover(d, pixels);
                result.rgb = lerp(result.rgb, half3(0.01, 0.01, 0.02), mark * 0.9);
                if (light > 0)
                {
                    float ring = Cover(abs(length(p) - 1.25) - max(light == SELECTED ? 0.13 : 0.06, 1 / pixels), pixels);
                    result = lerp(result, half4(color, 1), ring);
                }
                if (isFull)
                {
                    float ring = Cover(abs(length(p) - 1.2) - max(0.2, 1.5 / pixels), pixels);
                    result = lerp(result, half4(_FullColor.rgb * (0.75 + 0.25 * sin(_Time.y * 5)), 1), ring);
                }
                return result;
            }

            // The cell a pipe has to go
            half4 Tile (float2 p, half3 color, float pixels, float filled)
            {
                float2 q = abs(p);
                float d = max(q.x, q.y) - 0.94;
                float rim = Cover(abs(d + 0.08) - max(0.07, 1 / pixels), pixels);
                rim *= step(0.3, min(q.x, q.y) + filled);   // only the corners while it's empty
                float inside = Cover(d, pixels);
                float a = max(rim, inside * (0.18 + 0.3 * filled));
                return half4(color * a, a);
            }

            // ---- The symbols of pipe fixtures. Straight on is up. ----

            // Distance to a triangle that points up, with the middle of its base at 0
            float Triangle (float2 p, float width, float height)
            {
                float2 side = normalize(float2(height, width));
                return max(-p.y, dot(float2(abs(p.x), p.y - height), side));
            }

            float FixtureSymbol (float2 p, int fixture)
            {
                float2 m = float2(abs(p.x), p.y);   // most of them are the same on both sides
                float2 aside = float2(-m.y, m.x);   // turned, so up is to the side
                switch (fixture)
                {
                    case ONE_WAY:   // an arrow that ends at a bar
                        return min(Triangle(p + float2(0, 0.62), 0.6, 0.98), Bar(p - float2(0, 0.52), float2(0.6, 0.12)));
                    case VALVE:   // a bow-tie
                        return max(abs(p.y) - 0.62, dot(abs(p) - float2(0.08, 0), float2(0.79, -0.61)));
                    case FILTER:   // a funnel
                    {
                        float cone = max(max(-p.y - 0.62, p.y - 0.1), dot(m - float2(0.17, 0.1), float2(0.8, 0.6)));
                        return min(cone, Bar(p - float2(0, 0.32), float2(0.17, 0.34)));
                    }
                    case OVERFLOW:   // a big arrow, and a little that gets away on both sides
                    {
                        float arrow = min(Triangle(p - float2(0, 0.05), 0.44, 0.62), Bar(p + float2(0, 0.3), float2(0.17, 0.38)));
                        return min(arrow, Triangle(aside - float2(0.25, 0.4), 0.27, 0.3));
                    }
                    case SPLITTER:   // three the same
                    {
                        float lines = min(Bar(p + float2(0, 0.12), float2(0.1, 0.56)), Bar(p, float2(0.5, 0.1)));
                        return min(lines, min(Triangle(p - float2(0, 0.4), 0.27, 0.32), Triangle(aside - float2(0, 0.4), 0.27, 0.32)));
                    }
                    case MERGER:   // two thin lines join a thick one
                    {
                        float arrow = min(Triangle(p - float2(0, 0.12), 0.44, 0.58), Bar(p + float2(0, 0.26), float2(0.15, 0.42)));
                        return min(arrow, Segment(m - float2(0.62, -0.5), float2(-0.62, 0.55)) - 0.09);
                    }
                    case METER:   // a dial
                    {
                        float ring = abs(length(p) - 0.58) - 0.09;
                        return min(ring, min(Segment(p + float2(0.12, 0.14), float2(0.4, 0.46)) - 0.08, length(p + float2(0.12, 0.14)) - 0.14));
                    }
                    case DRAIN:   // a round grate
                    {
                        float slots = min(Bar(p, float2(0.44, 0.07)), Bar(float2(p.x, abs(p.y) - 0.28), float2(0.34, 0.07)));
                        return max(length(p) - 0.66, -slots);
                    }
                }
                return 9;
            }

            // Hot goes straight on and cold to the sides, with a thermometer in the middle
            half3 HeatGate (half3 back, float2 p, float pixels, half3 ink)
            {
                float2 m = float2(abs(p.x), p.y);
                back = lerp(back, half3(0.8, 0.03, 0.01), Cover(Triangle(p - float2(0, 0.42), 0.34, 0.34), pixels));
                back = lerp(back, half3(0.01, 0.15, 0.8), Cover(Triangle(float2(-m.y, m.x) - float2(0.1, 0.42), 0.3, 0.32), pixels));
                float glass = min(length(p + float2(0, 0.42)) - 0.2, Segment(p + float2(0, 0.42), float2(0, 0.62)) - 0.1);
                back = lerp(back, ink, Cover(glass - 0.09, pixels));
                float mercury = min(length(p + float2(0, 0.42)) - 0.17, Segment(p + float2(0, 0.42), float2(0, 0.4)) - 0.06);
                back = lerp(back, half3(0.9, 0.9, 0.9), Cover(glass, pixels));
                return lerp(back, half3(0.8, 0.03, 0.01), Cover(mercury, pixels));
            }

            // A tile over the whole cell with the symbol of what it does, or a picture of what a filter lets through.
            // For the number see XRayMarkers.AddFixture.
            half4 Fixture (float2 p, half3 color, float pixels, float number)
            {
                int bits = (int)(number + 0.5);
                int fixture = bits & 31, picture = (bits >> 6) - 1;
                bool isShut = bits & 32;
                float2 q = abs(p) - 0.76;
                float d = length(max(q, 0)) + min(max(q.x, q.y), 0) - 0.16;
                half4 result = Badge(p, d, color, pixels, 0);
                result.a = max(result.a, Cover(d, pixels));   // or the pipe under it shines through the symbol
                half3 ink = isShut ? half3(1, 1, 1) : half3(0.01, 0.015, 0.03);
                if (picture >= 0)
                {
                    float2 uv = p / 1.7;
                    if (max(abs(uv.x), abs(uv.y)) >= 0.5) return result;
                    float level = log2(_PictureSize / (1.7 * pixels));
                    return Over(SAMPLE_TEXTURE2D_ARRAY_LOD(_Pictures, sampler_Pictures, uv + 0.5, picture, level), result);
                }
                if (fixture == HEAT_GATE) result.rgb = HeatGate(result.rgb, p, pixels, ink);
                else result.rgb = lerp(result.rgb, ink, Cover(FixtureSymbol(p, fixture), pixels));
                return result;
            }

            // What belongs at a port, on a dark plate with an edge in the colour of the port
            half4 PortPicture (float2 p, half3 color, float pixels, float number)
            {
                float close = saturate((pixels - 7) / 4);   // from far away it would only be a dot
                if (number < -0.5 || close <= 0) return 0;
                float2 q = abs(p) - 0.62;
                float d = length(max(q, 0)) + min(max(q.x, q.y), 0) - 0.3;
                half4 result = Badge(p, d, color, pixels, 0);
                result = lerp(result, half4(0.03, 0.045, 0.08, 1), Cover(d + max(0.12, 1.2 / pixels), pixels));
                float2 uv = p / 1.6;
                if (max(abs(uv.x), abs(uv.y)) < 0.5)
                {
                    half4 picture = SAMPLE_TEXTURE2D_ARRAY_LOD(_Pictures, sampler_Pictures, uv + 0.5, (int)(number + 0.5), log2(_PictureSize / (1.6 * pixels)));
                    picture.rgb *= 1.3;
                    result = Over(picture, result);
                }
                return result * close;
            }

            half4 frag (Varyings i) : SV_Target
            {
                int kind = (int)(i.info.x + 0.5);
                float number = i.info.y, pixels = i.info.z;   // see XRayShape.Number
                float2 p = i.local;
                half3 color = i.color.rgb;
                half4 result = 0;

                if (kind == PIPE) result = Pipe(i, p, color, pixels);
                else if (kind == ARROW) result = Arrow(p, color, pixels, number);
                else if (kind == WIRE) result = Wire(p, color, pixels, i.state.x, i.state.y);
                else if (kind == ITEM_PORT || kind == FLUID_PORT)
                    result = Port(p, kind == ITEM_PORT ? ItemShape(p) : FluidShape(p), color, pixels, number);
                else if (kind == POWER || kind == LIT_POWER)
                    result = PowerNode(p, color, pixels, number, kind == POWER && i.state.x > 0.5);
                else if (kind == TILE) result = Tile(p, color, pixels, number);
                else if (kind == FIXTURE) result = Fixture(p, color, pixels, number);
                else if (kind == CABLE) result = Cable(p, color, pixels, i.state.x);
                else if (kind == PORT_PICTURE) result = PortPicture(p, color, pixels, number);
                return result * i.color.a;
            }
            ENDHLSL
        }
    }
}
