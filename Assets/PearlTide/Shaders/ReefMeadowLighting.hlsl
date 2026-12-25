#ifndef CORAL_BAY_REEF_MEADOW_LIGHTING_INCLUDED
#define CORAL_BAY_REEF_MEADOW_LIGHTING_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
float4 _PearlTideDaylight;

half ReefDaylight()
{
    return _PearlTideDaylight.y > .5 ? saturate(_PearlTideDaylight.x) : 1;
}

// Match GoodWaterSeabed's submerged diffuse plane. Billboard normals
// rotate with the camera and would make the bank change colour on orbit.
half3 ShadeMeadow(float3 world, float4 positionCS, half3 albedo)
{
    InputData input = (InputData)0;
    input.positionWS = world;
    input.normalWS = half3(0,1,0);
    input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(world);
    input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
    input.bakedGI = SampleSH(input.normalWS);
    input.shadowMask = half4(1,1,1,1);
    #if defined(_MAIN_LIGHT_SHADOWS_SCREEN) && !defined(_SURFACE_TYPE_TRANSPARENT)
        input.shadowCoord = ComputeScreenPos(TransformWorldToHClip(world));
    #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
        input.shadowCoord = TransformWorldToShadowCoord(world);
    #endif

    SurfaceData surface = (SurfaceData)0;
    surface.albedo = albedo;
    surface.alpha = 1;
    surface.occlusion = 1;
    surface.normalTS = half3(0,0,1);
    surface.smoothness = .15h;
    return UniversalFragmentPBR(input, surface).rgb;
}
#endif
