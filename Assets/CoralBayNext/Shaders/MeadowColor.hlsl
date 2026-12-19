#ifndef CORAL_BAY_MEADOW_COLOR
#define CORAL_BAY_MEADOW_COLOR

// Tiled 16-period gradient noise. Inputs are in lattice units, independent of the island UVs.
TEXTURE2D(_MeadowPerlin);
SAMPLER(sampler_MeadowPerlin);
float MeadowPerlin(float2 p)
{
    return (SAMPLE_TEXTURE2D_LOD(_MeadowPerlin, sampler_MeadowPerlin, p * (1.0/16.0), 0).r - .5) / .81;
}
#endif
