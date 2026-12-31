#ifndef FIXTURE_SURFACE_INCLUDED
#define FIXTURE_SURFACE_INCLUDED

// What a pipe fixture looks like in one place. The second texture coordinates say which colour of _Colors it is (x) and
// which texture it has (y: 0 = plain, 1 = paint, 2 = old paint, 3 = bare metal without a texture). Every pass has to
// include this file, because the SRP batcher only works if the numbers of the material are the same in all passes.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"

TEXTURE2D(_Colors);        // one pixel per colour, alpha = half of the smoothness
TEXTURE2D(_PlainMap);      SAMPLER(sampler_PlainMap);
TEXTURE2D(_PlainMask);
TEXTURE2D(_PlainNormal);
TEXTURE2D(_PaintMap);
TEXTURE2D(_PaintMask);
TEXTURE2D(_PaintNormal);
TEXTURE2D(_OldPaintMap);
TEXTURE2D(_OldPaintMask);
TEXTURE2D(_OldPaintNormal);

// Only the texture that is needed is read. The gradients have to be known before the branch.
#define READ_FIXTURE_TEXTURES(name) \
    color = SAMPLE_TEXTURE2D_GRAD(_##name##Map, sampler_PlainMap, uv, dx, dy).rgb; \
    mask = SAMPLE_TEXTURE2D_GRAD(_##name##Mask, sampler_PlainMap, uv, dx, dy); \
    normal = SAMPLE_TEXTURE2D_GRAD(_##name##Normal, sampler_PlainMap, uv, dx, dy);

void GetFixtureSurface(float2 fixture, float2 uv, out SurfaceData surface)
{
    half4 tint = LOAD_TEXTURE2D(_Colors, int2(fixture.x, 0));
    float2 dx = ddx(uv), dy = ddy(uv);

    // Red = metallic, green = occlusion, alpha = smoothness, like the masks of the shared materials
    half3 color = 1;
    half4 mask = half4(_Metallic, 1, 0, 1);
    half4 normal = half4(0.5, 0.5, 1, 1);
    bool hasTexture = fixture.y < 2.5;

    UNITY_BRANCH
    if (fixture.y < 0.5) { READ_FIXTURE_TEXTURES(Plain) }
    else if (fixture.y < 1.5) { READ_FIXTURE_TEXTURES(Paint) }
    else if (hasTexture) { READ_FIXTURE_TEXTURES(OldPaint) }

    surface = (SurfaceData)0;
    surface.albedo = color * tint.rgb;
    surface.metallic = mask.r;
    surface.smoothness = mask.a * tint.a * 2;
    surface.occlusion = mask.g;
    surface.normalTS = hasTexture ? UnpackNormal(normal) : half3(0, 0, 1);
    surface.alpha = 1;
}

#endif
