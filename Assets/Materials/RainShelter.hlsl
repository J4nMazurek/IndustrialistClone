// Where machines keep the rain away. The map is drawn by RainShelter.cs.
#ifndef RAIN_SHELTER_INCLUDED
#define RAIN_SHELTER_INCLUDED

#define LOWEST_ROOF 1.0   // metres, the same as in RainShelter.cs

TEXTURE2D(_RainShelter);
float4 _RainShelterArea;   // middle x and z, 1 / size, 0 = there is no map

// Height of the highest thing at a place on the ground, 0 outside the map
float GetRoof (float2 place)
{
    float2 uv = (place - _RainShelterArea.xy) * _RainShelterArea.z;
    if (_RainShelterArea.w == 0 || max(abs(uv.x), abs(uv.y)) > 0.5) return 0;
    return SAMPLE_TEXTURE2D_LOD(_RainShelter, sampler_LinearClamp, uv + 0.5, 0).r;
}

// Is there something over a drop, on the way it came? lean = metres sideways for every metre up.
bool IsSheltered (float3 drop, float2 lean)
{
    for (int i = 0; i < 10; i++)
    {
        float up = i * 2.0;
        if (GetRoof(drop.xz + lean * up) > drop.y + up + 0.05) return true;
    }
    return false;
}

// 0 = open sky, 1 = under a roof, with a soft edge
float GetDryness (float2 place)
{
    const float2 around[5] = { float2(0, 0), float2(0.3, 0.1), float2(-0.1, 0.3), float2(-0.3, -0.1), float2(0.1, -0.3) };
    float dry = 0;
    for (int i = 0; i < 5; i++) dry += step(LOWEST_ROOF, GetRoof(place + around[i])) * 0.2;
    return dry;
}

#endif
