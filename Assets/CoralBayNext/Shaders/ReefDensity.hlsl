#ifndef CORAL_BAY_REEF_DENSITY_INCLUDED
#define CORAL_BAY_REEF_DENSITY_INCLUDED

#include "Assets/CoralBayNext/Shaders/MeadowColor.hlsl"
TEXTURE2D(_CoralMask);
SAMPLER(sampler_CoralMask);
float4 _CoralMaskMapping;

// The same final density drives substrate, short cards and tall polyps.
// A fully occupied root keeps a low carpet just below the polyp threshold.
float ReefDensityLimit(float2 worldXZ)
{
    return 1 - .52 * MeadowExclusionAt(TEXTURE2D_ARGS(_CoralMask,sampler_CoralMask),worldXZ,_CoralMaskMapping);
}

TEXTURE2D(_DensityMap);
SAMPLER(sampler_DensityMap);

// Same convention as the island meadow: world XZ center and inverse field size.
float4 _FieldMapping;

// Every draw binds the R8 mask for its own layer.
float ReefDensity(float2 worldXZ)
{
    float2 uv = (worldXZ - _FieldMapping.xy) * _FieldMapping.zw + .5;
    if (any(uv < 0) || any(uv > 1))
        return 0;
    return min(ReefDensityLimit(worldXZ), SAMPLE_TEXTURE2D_LOD(_DensityMap, sampler_DensityMap, uv, 0).r);
}

#endif
