#ifndef CORAL_BAY_REEF_DENSITY_INCLUDED
#define CORAL_BAY_REEF_DENSITY_INCLUDED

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
    return SAMPLE_TEXTURE2D_LOD(_DensityMap, sampler_DensityMap, uv, 0).r;
}

#endif
