#ifndef CORAL_BAY_REEF_MEADOW_LIGHTING_INCLUDED
#define CORAL_BAY_REEF_MEADOW_LIGHTING_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
float4 _CoralBayDaylight, _CoralBaySunDirection;

half3 PaintedMeadowLight(float3 world)
{
    Light sun = GetMainLight(TransformWorldToShadowCoord(world));
    half daylight = lerp(.78h, 1.0h, sun.shadowAttenuation);
    // The water's night blend ends at -5 degrees, before the sun rises.
    // Restore the painted daytime palette only once the sun is well up.
    half highSun = _CoralBayDaylight.y > .5 ? smoothstep(.035, .35, _CoralBaySunDirection.y) : 1;
    if (highSun >= 1) return daylight.xxx;

    // Sample the same upward irradiance for the substrate, camera-facing
    // cards and moving tips. Grazing sunlight must not light an entire bank.
    half3 sky = max(0, SampleSH(half3(0,1,0)));
    half3 direct = sun.color * (saturate(sun.direction.y) * sun.distanceAttenuation * sun.shadowAttenuation);
    half3 lowSun = min(daylight, sky + direct);
    return lerp(lowSun, daylight.xxx, highSun);
}

#endif
