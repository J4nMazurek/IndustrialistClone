#ifndef MACHINE_FORWARD_INCLUDED
#define MACHINE_FORWARD_INCLUDED

// The forward pass of URP's Lit, which also takes the second texture coordinates along: xy = in the baked map,
// zw = in metres. See MachineSurface.hlsl for how it adds to it.

#include "MachineSurface.hlsl"

#undef UNITY_VERTEX_OUTPUT_STEREO
#undef UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO
#define UNITY_VERTEX_OUTPUT_STEREO float4 machineUV : TEXCOORD8;
#define UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output) output.machineUV = float4(input.staticLightmapUV, input.texcoord)
#define InitializeStandardLitSurfaceData(uv, surface) InitializeStandardLitSurfaceData(uv, surface); AddBakedMap(input.machineUV, surface)

#include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

#endif
