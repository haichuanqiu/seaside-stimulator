#ifndef GOODWATER_SUN_PROJECTION_INCLUDED
#define GOODWATER_SUN_PROJECTION_INCLUDED

// Horizontal travel per metre of depth, in the same world space as the shadow map.
float2 ShadowRaySlope(float3 towardSun)
{
    return -towardSun.xz / max(.025, towardSun.y);
}

float2 RefractedRaySlope(float3 towardSun, float3 normal)
{
    float3 ray = refract(-towardSun, normal, .75);
    return ray.xz / max(.25, -ray.y);
}

// Keep the flat-water centre on the shadow ray. A tilted surface contributes
// the change in refraction relative to flat water, preserving local focusing.
float2 FocusRayCorrection(float3 towardSun, float2 shadowSlope)
{
    return shadowSlope - RefractedRaySlope(towardSun, float3(0,1,0));
}
#endif
