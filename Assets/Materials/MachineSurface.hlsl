#ifndef MACHINE_SURFACE_INCLUDED
#define MACHINE_SURFACE_INCLUDED

// URP's Lit with the baked map of a machine on top: red = ambient occlusion, green = grime, blue = wear, alpha = 1 minus
// dust. A material without a map isn't changed. URP's own files are used as they are. This adds
// to them by filling in macros that they have, but that this game doesn't need (for the debug view of mipmaps and for
// VR). Every pass has to include this file instead of LitInput.hlsl, because the SRP batcher only works if the numbers
// of the material are the same in all passes.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/DebugMipmapStreamingMacros.hlsl"

#undef UNITY_TEXTURE_STREAMING_DEBUG_VARS
#define UNITY_TEXTURE_STREAMING_DEBUG_VARS float4 _BakedMap_TexelSize; half4 _WearColor; half _Dirt; half _Wear; half _WearMetallic; half _WearSmoothness
#include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"

TEXTURE2D(_BakedMap);   SAMPLER(sampler_BakedMap);
TEXTURE2D(_GrungeMap);  SAMPLER(sampler_GrungeMap);

// The same for all machines, set by MachineLook
half _MachineOcclusion, _MachineContact, _MachineDirt, _MachineWear, _MachineCooling;
half4 _MachineGrime, _MachineDust;
float _MachineGrungeSize;

void AddBakedMap(float4 machineUV, inout SurfaceData surface)
{
    // Without a map Unity gives its own tiny red texture, with an alpha of 0, which would mean dust everywhere
    if (_BakedMap_TexelSize.z < 32) return;

    half4 baked = SAMPLE_TEXTURE2D(_BakedMap, sampler_BakedMap, machineUV.xy);
    half2 grunge = SAMPLE_TEXTURE2D(_GrungeMap, sampler_GrungeMap, machineUV.zw / max(_MachineGrungeSize, 0.01)).rg;

    // The map is soft. The fine grunge decides where exactly the paint is gone, which gives sharp edges.
    half wear = baked.b * _Wear * _MachineWear;
    wear = smoothstep(grunge.r, grunge.r + 0.2, wear * 1.2);
    surface.albedo = lerp(surface.albedo, _WearColor.rgb, wear);
    surface.metallic = lerp(surface.metallic, _WearMetallic, wear);
    surface.smoothness = lerp(surface.smoothness, _WearSmoothness, wear);

    // Dark grime in corners and in streaks, light dust and mud on top of it
    half grime = saturate(baked.g * _Dirt * _MachineDirt * (0.5 + grunge.g));
    half dust = saturate((1.0 - baked.a) * _Dirt * _MachineDirt * (0.45 + 1.1 * grunge.g));
    surface.albedo = lerp(lerp(surface.albedo, _MachineGrime.rgb, grime), _MachineDust.rgb, dust);
    half dirt = max(grime, dust);
    surface.metallic *= 1.0 - dirt;
    surface.smoothness = lerp(surface.smoothness, 0.12, dirt);

    // Glowing steel cools down from its edges
    surface.emission *= 1.0 - 0.75 * baked.b * _MachineCooling;

    // Occlusion only dims the light from the sky. A little of it on the colour also shows in the sun.
    surface.occlusion *= lerp(1.0, baked.r, _MachineOcclusion);
    surface.albedo *= lerp(1.0, baked.r, _MachineContact);
}

#endif
