// Counts for every part of a model how many of its pixels are in sight. Only for RoomViewsFinder.
Shader "Hidden/Part Number"
{
    SubShader
    {
        Cull Back   // like in the game, so a wall hides nothing from behind
        ZTest LEqual

        Pass   // what hides other things
        {
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "UnityCG.cginc"

            float4 Vertex(float4 position : POSITION) : SV_POSITION { return UnityObjectToClipPos(position); }
            float4 Fragment() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            ZWrite Off

            HLSLPROGRAM
            #pragma target 5.0
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "UnityCG.cginc"

            RWStructuredBuffer<uint> _Seen : register(u1);
            int _Part;

            float4 Vertex(float4 position : POSITION) : SV_POSITION { return UnityObjectToClipPos(position); }

            [earlydepthstencil]
            float4 Fragment() : SV_Target
            {
                InterlockedAdd(_Seen[_Part], 1);
                return 1;
            }
            ENDHLSL
        }
    }
}
