
Shader "PearlTide/Seaside/Coastal Water"
{
    Properties
    {
        [Header(Ocean Mode)]
        [Toggle(_INFINITEOCEAN_ON)]
        _InfiniteOcean("Infinite Ocean", Float) = 0
        _OceanHorizonStart("Ocean Horizon Fade Start", Float) = 10000
        _OceanHorizonEnd("Ocean Horizon Fade End", Float) = 30000

        [Header(Water Colors)]
        _ShallowColor("Shallow Color", Color) = (0.12, 0.65, 0.59, 1)
        _DeepColor("Deep Color", Color) = (0.02, 0.22, 0.32, 1)
        _TimeOfDayTint("Time of Day Tint", Color) = (1, 1, 1, 1)

        [Header(Depth Settings)]
        _FadeDepth("Transparency Depth", Range(0.1, 50)) = 8
        _ColorDepth("Color Absorption Depth", Range(0.1, 50)) = 10

        [Header(Transparency)]
        _MinAlpha("Shallow Alpha", Range(0, 1)) = 0.05
        _OpacityCurve("Opacity Curve", Range(0.2, 5)) = 1.5

        [Header(Shore Edge Fade)]
        _ShoreFadeDistance("Shore Fade Distance", Range(0.001, 2)) = 0.1
        _ShoreFadePower("Shore Fade Smoothness", Range(0.2, 5)) = 1

        [Header(Water Normal)]
        [Normal] _NormalMap("Water Normal", 2D) = "bump" {}
        _NormalStrength("Normal Strength", Range(0, 1)) = 0.10

        [Header(Reflection)]
        _ReflectionStrength("Reflection Strength", Range(0, 2)) = 1
        _ReflectionRoughness("Reflection Roughness", Range(0, 1)) = 0.18
        _SkyVariation("Sky Reflection Variation", Range(0, 2)) = 0.35
        _HorizonDarkness("Horizon Darkness", Range(0, 1)) = 0.25

        [Header(Large Scale Waves)]
        _LargeWaveStrength("Large Wave Strength", Range(0, 1)) = 0.045
        _LargeWaveScale("Large Wave Scale", Range(0.005, 0.5)) = 0.018
        _LargeWaveSpeed("Large Wave Speed", Range(0, 2)) = 0.12
        _MediumWaveStrength("Medium Wave Strength", Range(0, 1)) = 0.025

        [Header(Distance Wave Control)]
        _MediumWaveFadeStart("Medium Wave Fade Start", Float) = 80
        _MediumWaveFadeEnd("Medium Wave Fade End", Float) = 500
        _LargeWaveFadeStart("Large Wave Fade Start", Float) = 200
        _LargeWaveFadeEnd("Large Wave Fade End", Float) = 1800
        _DistantWaveMinimum("Distant Large Wave Minimum", Range(0, 1)) = 0.18
        _DistantNormalMinimum("Distant Normal Minimum", Range(0, 1)) = 0.08

        [Header(Foreground Wave Control)]
        _NearSmoothStart("Near Smooth Start", Float) = 15
        _NearSmoothEnd("Near Smooth End", Float) = 100
        _NearDetailMinimum("Near Detail Minimum", Range(0, 1)) = 0.72
        _RegularWaveStrength("Regular Wave Strength", Range(0, 0.3)) = 0.055

        [Header(Sunset Reflection)]
        _SunsetReflectionStrength("Sunset Reflection Strength", Range(0, 2)) = 0.38
        _SunsetReflectionWidth("Sunset Reflection Width", Range(1, 16)) = 5

        [Header(Sunset Arc Gradient)]
        _SunsetArcMinWidth("Min Horizontal Radius", Range(0.01, 3)) = 0.25
        _SunsetArcMaxWidth("Max Horizontal Radius", Range(0.01, 3)) = 1.1
        _SunsetArcMinHeight("Min Vertical Radius", Range(0.01, 3)) = 0.2
        _SunsetArcMaxHeight("Max Vertical Radius", Range(0.01, 3)) = 1.4
        _SunsetArcGrowthStart("Growth Start Elevation", Range(-12, 10)) = -2
        _SunsetArcGrowthEnd("Growth End Elevation", Range(0, 30)) = 12
        _SunsetArcSoftness("Sunset Arc Falloff", Range(0.2, 5)) = 1.4
        _SunsetArcColorStrength("Sunset Arc Color Strength", Range(0, 2)) = 0.85
        _SunsetArcWaveStrength("Sunset Arc Wave Highlights", Range(0, 2)) = 0.4
        _SunsetArcCenterColor("Sunset Arc Center Color", Color) = (1, 0.76, 0.34, 1)
        _SunsetArcOuterColor("Sunset Arc Outer Color", Color) = (1, 0.40, 0.17, 1)

        [Header(Sun Glitter Controls)]
        _SunGlitterIntensity("Sun Glitter Intensity", Range(0, 12)) = 3.5
        _SunGlitterSharpness("Sun Glitter Sharpness", Range(0.1, 2)) = 1
        _SunGlitterBreakup("Sun Glitter Breakup", Range(0, 1)) = 0.55
        _SunGlitterHDR("Sun Glitter HDR Boost", Range(0, 8)) = 2
        _SunGlitterDensity("Sun Glitter Sparkle Density", Range(0, 1)) = 0.55
        _SunGlitterWidth("Sun Glitter Path Width", Range(0.2, 3)) = 1

        [Header(Sun Column)]
        _SunColumnIntensity("Column HDR Intensity", Range(0, 30)) = 3
        _SunColumnWhiteStrength("Column White Strength", Range(0, 1)) = 0.8
        _SunColumnHalfWidth("Column Half Width Pixels At 1080p", Range(1, 100)) = 16
        _SunColumnEdgeSoftness("Column Edge Softness Pixels At 1080p", Range(0.1, 60)) = 10
        _SunColumnWaveVariation("Column Wave Variation", Range(0, 1)) = 0.75

        [Header(Sun Column Fade)]
        _SunColumnFadeLength("Column Fade Length Screen Heights", Range(0.05, 2)) = 0.65
        _SunColumnFadePower("Column Fade Power", Range(0.2, 5)) = 1.5
        _SunColumnFadeOutStart("Column Fade Out Start Elevation", Range(0, 45)) = 8
        _SunColumnFadeOutEnd("Column Fade Out End Elevation", Range(0, 60)) = 20

        [Header(Sun Column Water Highlights)]
        _SunColumnBreakup("Column Breakup", Range(0, 1)) = 0.9
        _SunColumnStreakDensity("Column Streak Density", Range(2, 100)) = 36
        _SunColumnStreakSharpness("Column Streak Sharpness", Range(0.5, 12)) = 4
        _SunColumnDistortion("Column Wave Distortion", Range(0, 2)) = 0.65
        _SunColumnFlowSpeed("Column Flow Speed", Range(0, 3)) = 0.35

        [Header(Twilight Transition)]
        _TwilightStartElevation("Twilight Start Elevation", Range(-24, 0)) = -16
        _TwilightEndElevation("Twilight End Elevation", Range(2, 30)) = 20
        _TwilightWarmStrength("Twilight Warm Strength", Range(0, 2)) = 0.85
        _TwilightHorizonSpread("Twilight Horizon Spread", Range(0.05, 1)) = 0.45

        [Header(Refraction)]
        _RefractionStrength("Underwater Distortion", Range(0, 0.03)) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
        }

        Pass
        {
            Name "CoastalWater"
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha, SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma shader_feature_local _INFINITEOCEAN_ON

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _CoralIslandWaves;
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            float4 _PearlTideDaylight;
            float4 _PearlTideSunDirection;
            float4 _PearlTideMoonDirection;

            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _ShallowColor;
                float4 _DeepColor;
                float4 _TimeOfDayTint;
                float _InfiniteOcean;
                float _OceanHorizonStart;
                float _OceanHorizonEnd;
                float _FadeDepth;
                float _ColorDepth;
                float _MinAlpha;
                float _OpacityCurve;
                float _ShoreFadeDistance;
                float _ShoreFadePower;
                float _NormalStrength;
                float _RefractionStrength;
                float _ReflectionStrength;
                float _ReflectionRoughness;
                float _SkyVariation;
                float _HorizonDarkness;
                float _LargeWaveStrength;
                float _LargeWaveScale;
                float _LargeWaveSpeed;
                float _MediumWaveStrength;
                float _MediumWaveFadeStart;
                float _MediumWaveFadeEnd;
                float _LargeWaveFadeStart;
                float _LargeWaveFadeEnd;
                float _DistantWaveMinimum;
                float _DistantNormalMinimum;
                float _NearSmoothStart;
                float _NearSmoothEnd;
                float _NearDetailMinimum;
                float _RegularWaveStrength;
                float _SunsetReflectionStrength;
                float _SunsetReflectionWidth;
                float _SunsetArcMinWidth;
                float _SunsetArcMaxWidth;
                float _SunsetArcMinHeight;
                float _SunsetArcMaxHeight;
                float _SunsetArcGrowthStart;
                float _SunsetArcGrowthEnd;
                float _SunsetArcSoftness;
                float _SunsetArcColorStrength;
                float _SunsetArcWaveStrength;
                float4 _SunsetArcCenterColor;
                float4 _SunsetArcOuterColor;
                float _SunGlitterIntensity;
                float _SunGlitterSharpness;
                float _SunGlitterBreakup;
                float _SunGlitterHDR;
                float _SunGlitterDensity;
                float _SunGlitterWidth;
                float _SunColumnIntensity;
                float _SunColumnWhiteStrength;
                float _SunColumnHalfWidth;
                float _SunColumnEdgeSoftness;
                float _SunColumnWaveVariation;
                float _SunColumnFadeLength;
                float _SunColumnFadePower;
                float _SunColumnFadeOutStart;
                float _SunColumnFadeOutEnd;
                float _SunColumnBreakup;
                float _SunColumnStreakDensity;
                float _SunColumnStreakSharpness;
                float _SunColumnDistortion;
                float _SunColumnFlowSpeed;
                float _TwilightStartElevation;
                float _TwilightEndElevation;
                float _TwilightWarmStrength;
                float _TwilightHorizonSpread;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;

                #if defined(_INFINITEOCEAN_ON)
                    float2 clipXY = input.positionOS.xy * 2.0;
                    #if UNITY_REVERSED_Z
                        float farClip = 0.0;
                    #else
                        float farClip = 1.0;
                    #endif
                    o.positionCS = float4(clipXY, farClip, 1.0);
                    o.positionWS = 0.0;
                #else
                    o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                    o.positionCS = TransformWorldToHClip(o.positionWS);
                #endif

                return o;
            }

            float SmoothRange(float a, float b, float x)
            {
                return smoothstep(a, max(a + 0.0001, b), x);
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float3 Noise2DGrad(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float2 du = 6.0 * f * (1.0 - f);

                float a = Hash21(i);
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));

                float ab = lerp(a, b, u.x);
                float cd = lerp(c, d, u.x);
                float value = lerp(ab, cd, u.y);
                float gx = lerp(b - a, d - c, u.y) * du.x;
                float gy = (cd - ab) * du.y;

                return float3(value, gx, gy);
            }

            float Noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);

                float a = Hash21(i);
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));

                return lerp(
                    lerp(a, b, u.x),
                    lerp(c, d, u.x),
                    u.y
                );
            }

            float2 EvaluateLargeWaves(float2 p, float t)
            {
                float s = _LargeWaveScale;

                float2 q1 = p * s +
                    float2(t * _LargeWaveSpeed, t * 0.035);

                float2 q2 = p * s * 0.47 +
                    float2(-t * 0.025, t * _LargeWaveSpeed * 0.4);

                float2 q3 = p * s * 1.8 +
                    float2(t * 0.075, -t * 0.055);

                float3 n1 = Noise2DGrad(q1);
                float3 n2 = Noise2DGrad(q2);
                float n3 = Noise2D(q3);

                float2 slope =
                    n1.yz * 0.32 +
                    n2.yz * 0.192;

                float modulation = 0.45 + 0.55 * saturate(
                    n1.x * 0.5 +
                    n2.x * 0.3 +
                    n3 * 0.2
                );

                return slope * modulation * _LargeWaveStrength;
            }

            float EvaluateTwilight(float sunElevation)
            {
                return saturate(
                    SmoothRange(
                        _TwilightStartElevation,
                        -2.0,
                        sunElevation
                    ) *
                    (1.0 - SmoothRange(
                        5.0,
                        _TwilightEndElevation,
                        sunElevation
                    ))
                );
            }

            float3 EvaluateReflectedSky(
                float3 R,
                float3 sunDir,
                float daylight,
                float night,
                float sunElevation,
                float twilight
            )
            {
                float elevation = saturate(R.y);

                float3 nightSky = lerp(
                    float3(0.012, 0.075, 0.155),
                    float3(0.006, 0.025, 0.085),
                    SmoothRange(0.0, 0.85, elevation)
                );

                float3 daySky = lerp(
                    float3(0.34, 0.68, 0.82),
                    float3(0.055, 0.35, 0.72),
                    SmoothRange(0.0, 0.9, elevation)
                );

                float2 sunXZ = normalize(
                    sunDir.xz + float2(0.00001, 0)
                );

                float2 reflectedXZ = normalize(
                    R.xz + float2(0.00001, 0)
                );

                float facingSun = clamp(
                    dot(reflectedXZ, sunXZ),
                    -1.0,
                    1.0
                );

                float angularCoverage = SmoothRange(
                    -0.65, 0.85, facingSun
                );

                float solarDay = SmoothRange(
                    -12.0, 10.0, sunElevation
                );

                float daylightBase = lerp(
                    solarDay,
                    saturate(daylight),
                    SmoothRange(3.0, 16.0, sunElevation)
                );

                float localDaylight = daylightBase *
                    lerp(0.65, 1.0, angularCoverage);

                float deepNightInfluence =
                    (1.0 - solarDay) * (1.0 - twilight);

                localDaylight *=
                    1.0 - saturate(night) * deepNightInfluence;

                float3 sky = lerp(
                    nightSky,
                    daySky,
                    saturate(localDaylight)
                );

                float horizonBand = 1.0 - SmoothRange(
                    0.01,
                    _TwilightHorizonSpread,
                    elevation
                );

                float warmFacing = SmoothRange(
                    -0.45, 0.95, facingSun
                );

                float3 warmColor = lerp(
                    float3(0.95, 0.34, 0.105),
                    float3(1.0, 0.66, 0.29),
                    SmoothRange(0.02, 0.3, elevation)
                );

                float warmAmount =
                    twilight *
                    warmFacing *
                    horizonBand *
                    _TwilightWarmStrength;

                sky = lerp(
                    sky,
                    warmColor,
                    saturate(warmAmount * 0.7)
                );

                float darkHorizon =
                    1.0 - SmoothRange(0.0, 0.22, elevation);

                sky *= 1.0 - darkHorizon * _HorizonDarkness;

                return max(sky, 0.0);
            }

            float3 GetSunDirection()
            {
                return SafeNormalize(
                    _PearlTideSunDirection.xyz +
                    float3(0.000001, 0, 0)
                );
            }

            float2 GetSunHorizonUV(out float markerValid)
            {
                markerValid = 0.0;

                float3 sunDir = GetSunDirection();

                float4 sunClip = TransformWorldToHClip(
                    _WorldSpaceCameraPos +
                    sunDir * 10000.0
                );

                if (sunClip.w <= 0.00001)
                    return float2(-10.0, -10.0);

                float sunScreenX =
                    sunClip.x / sunClip.w * 0.5 + 0.5;

                #if UNITY_REVERSED_Z
                    float farDepth = 0.0;
                #else
                    float farDepth = 1.0;
                #endif

                float3 bottomRay =
                    ComputeWorldSpacePosition(
                        float2(sunScreenX, 0.0),
                        farDepth,
                        UNITY_MATRIX_I_VP
                    ) - _WorldSpaceCameraPos;

                float3 topRay =
                    ComputeWorldSpacePosition(
                        float2(sunScreenX, 1.0),
                        farDepth,
                        UNITY_MATRIX_I_VP
                    ) - _WorldSpaceCameraPos;

                float rayDeltaY = topRay.y - bottomRay.y;

                if (abs(rayDeltaY) <= 0.000001)
                    return float2(-10.0, -10.0);

                float horizonY =
                    -bottomRay.y / rayDeltaY;

                markerValid = 1.0;

                return float2(sunScreenX, horizonY);
            }

            float EvaluateSunsetArc(
                float2 uv,
                float2 markerUV,
                float markerValid,
                float sunElevation
            )
            {
                if (markerValid < 0.5)
                    return 0.0;

                float growth = smoothstep(
                    _SunsetArcGrowthStart,
                    max(
                        _SunsetArcGrowthStart + 0.001,
                        _SunsetArcGrowthEnd
                    ),
                    sunElevation
                );

                float horizontalRadius = lerp(
                    _SunsetArcMinWidth,
                    _SunsetArcMaxWidth,
                    growth
                );

                float verticalRadius = lerp(
                    _SunsetArcMinHeight,
                    _SunsetArcMaxHeight,
                    growth
                );

                float2 pixelDelta =
                    (uv - markerUV) *
                    _ScaledScreenParams.xy;

                float screenHeight =
                    max(1.0, _ScaledScreenParams.y);

                float2 ellipseDelta = float2(
                    pixelDelta.x /
                    (
                        screenHeight *
                        max(0.01, horizontalRadius)
                    ),
                    pixelDelta.y /
                    (
                        screenHeight *
                        max(0.01, verticalRadius)
                    )
                );

                float radialDistance =
                    length(ellipseDelta);

                float mask = 1.0 - smoothstep(
                    0.0,
                    1.0,
                    radialDistance
                );

                return pow(
                    saturate(mask),
                    max(0.2, _SunsetArcSoftness)
                );
            }

            float EvaluateSunColumn(
                float2 uv,
                float2 horizonUV,
                float markerValid,
                float3 world,
                float3 normalWS,
                float timeValue
            )
            {
                if (markerValid < 0.5)
                    return 0.0;

                float distanceBelowHorizon =
                    horizonUV.y - uv.y;

                if (distanceBelowHorizon <= 0.0)
                    return 0.0;

                float fadeDistance = saturate(
                    distanceBelowHorizon /
                    max(0.001, _SunColumnFadeLength)
                );

                float distanceFade = pow(
                    1.0 - smoothstep(
                        0.0,
                        1.0,
                        fadeDistance
                    ),
                    max(0.2, _SunColumnFadePower)
                );

                float pixelScale =
                    _ScaledScreenParams.y / 1080.0;

                float halfWidth =
                    max(0.1, _SunColumnHalfWidth) *
                    pixelScale;

                float edgeSoftness =
                    max(0.1, _SunColumnEdgeSoftness) *
                    pixelScale;

                float2 waveUV =
                    world.xz * 0.045 +
                    float2(
                        timeValue * _SunColumnFlowSpeed,
                        -timeValue * _SunColumnFlowSpeed * 0.7
                    );

                float largeNoise = Noise2D(waveUV);

                float mediumNoise = Noise2D(
                    waveUV * 2.7 +
                    float2(17.3, 9.1)
                );

                float smallNoise = Noise2D(
                    waveUV * 7.1 +
                    float2(3.4, 21.6)
                );

                float combinedNoise =
                    largeNoise * 0.5 +
                    mediumNoise * 0.35 +
                    smallNoise * 0.15;

                float waveOffset =
                    (combinedNoise - 0.5) *
                    halfWidth *
                    _SunColumnDistortion *
                    0.65;

                waveOffset +=
                    normalWS.x *
                    halfWidth *
                    _SunColumnDistortion *
                    0.5;

                float horizontalPixels =
                    (uv.x - horizonUV.x) *
                    _ScaledScreenParams.x;

                float warpedX =
                    abs(horizontalPixels - waveOffset);

                float columnWidthMask =
                    1.0 - smoothstep(
                        halfWidth,
                        halfWidth + edgeSoftness,
                        warpedX
                    );

                float streakPhase =
                    distanceBelowHorizon *
                    _SunColumnStreakDensity;

                streakPhase +=
                    (largeNoise - 0.5) *
                    _SunColumnDistortion *
                    1.8;

                streakPhase +=
                    (mediumNoise - 0.5) *
                    _SunColumnDistortion *
                    0.8;

                streakPhase +=
                    timeValue *
                    _SunColumnFlowSpeed *
                    0.35;

                float streakWave =
                    0.5 + 0.5 *
                    cos(streakPhase * 6.2831853);

                float streaks = pow(
                    saturate(streakWave),
                    max(0.5, _SunColumnStreakSharpness)
                );

                float irregularStreaks = saturate(
                    streaks *
                    (0.45 + combinedNoise * 1.1)
                );

                float normalVariation = lerp(
                    0.55,
                    1.25,
                    saturate(normalWS.y)
                );

                float breakup = lerp(
                    1.0,
                    irregularStreaks,
                    _SunColumnBreakup
                );

                float waveVariation = lerp(
                    1.0,
                    normalVariation *
                    (0.65 + combinedNoise * 0.7),
                    _SunColumnWaveVariation
                );

                return saturate(
                    columnWidthMask *
                    distanceFade *
                    breakup *
                    waveVariation
                );
            }

            float4 frag(Varyings input) : SV_Target
            {
                float2 uv =
                    GetNormalizedScreenSpaceUV(
                        input.positionCS
                    );

                float markerValid = 0.0;
                float2 markerUV = float2(-10.0, -10.0);

                #if defined(_INFINITEOCEAN_ON)
                    markerUV = GetSunHorizonUV(markerValid);
                #endif

                float3 arcSunDir = GetSunDirection();

                float arcSunElevation = degrees(
                    asin(
                        clamp(arcSunDir.y, -1.0, 1.0)
                    )
                );

                float sunsetArc = EvaluateSunsetArc(
                    uv,
                    markerUV,
                    markerValid,
                    arcSunElevation
                );

                float3 world = input.positionWS;
                float oceanDistance = 0.0;

                #if defined(_INFINITEOCEAN_ON)
                    #if UNITY_REVERSED_Z
                        float farDepth = 0.0;
                    #else
                        float farDepth = 1.0;
                    #endif

                    float3 farWorld =
                        ComputeWorldSpacePosition(
                            uv,
                            farDepth,
                            UNITY_MATRIX_I_VP
                        );

                    float3 rayDir = SafeNormalize(
                        farWorld - _WorldSpaceCameraPos
                    );

                    if (rayDir.y >= -0.000001)
                        discard;

                    float oceanHeight =
                        GetObjectToWorldMatrix()._m13;

                    float rayDistance =
                        (oceanHeight - _WorldSpaceCameraPos.y) /
                        rayDir.y;

                    if (rayDistance <= 0.0)
                        discard;

                    oceanDistance = rayDistance;

                    world = _WorldSpaceCameraPos +
                        rayDir * rayDistance;
                #endif

                float rawDepth = SampleSceneDepth(uv);

                #if UNITY_REVERSED_Z
                    bool hasGeometry = rawDepth > 0.0001;
                #else
                    bool hasGeometry = rawDepth < 0.9999;
                #endif

                float depth;

                if (hasGeometry)
                {
                    #if !UNITY_REVERSED_Z
                        rawDepth = lerp(
                            UNITY_NEAR_CLIP_VALUE,
                            1.0,
                            rawDepth
                        );
                    #endif

                    float3 floorWorld =
                        ComputeWorldSpacePosition(
                            uv,
                            rawDepth,
                            UNITY_MATRIX_I_VP
                        );

                    float waterDistance = length(
                        world - _WorldSpaceCameraPos
                    );

                    float floorDistance = length(
                        floorWorld - _WorldSpaceCameraPos
                    );

                    if (floorDistance < waterDistance - 0.001)
                        discard;

                    depth = max(
                        0.0,
                        world.y - floorWorld.y
                    );
                }
                else
                {
                    depth =
                        max(_FadeDepth, _ColorDepth) * 10.0;
                }

                float fade = 1.0 - exp(
                    -depth / max(0.01, _FadeDepth)
                );

                fade = pow(
                    saturate(fade),
                    _OpacityCurve
                );

                float alpha = lerp(
                    _MinAlpha,
                    1.0,
                    fade
                );

                float shoreT = saturate(
                    depth /
                    max(0.001, _ShoreFadeDistance)
                );

                float shoreFade =
                    shoreT * shoreT * (3.0 - 2.0 * shoreT);

                alpha *= pow(
                    shoreFade,
                    _ShoreFadePower
                );

                float absorption = 1.0 - exp(
                    -depth / max(0.01, _ColorDepth)
                );

                float3 waterBody = lerp(
                    _ShallowColor.rgb,
                    _DeepColor.rgb,
                    saturate(absorption)
                ) * _TimeOfDayTint.rgb;

                float2 position = world.xz;
                float2 p = position * 0.05;
                float2 islandWaves = _CoralIslandWaves.w > 0 ? _CoralIslandWaves.xy : float2(1,1);
                float t = _Time.y * islandWaves.y;

                float cameraDistance = distance(
                    _WorldSpaceCameraPos,
                    world
                );

                float mediumDistanceFade =
                    1.0 - SmoothRange(
                        _MediumWaveFadeStart,
                        _MediumWaveFadeEnd,
                        cameraDistance
                    );

                float largeDistanceFade = lerp(
                    1.0,
                    _DistantWaveMinimum,
                    SmoothRange(
                        _LargeWaveFadeStart,
                        _LargeWaveFadeEnd,
                        cameraDistance
                    )
                );

                float normalDistanceFade = lerp(
                    1.0,
                    _DistantNormalMinimum,
                    SmoothRange(
                        50.0,
                        700.0,
                        cameraDistance
                    )
                );

                float nearSmooth = SmoothRange(
                    _NearSmoothStart,
                    _NearSmoothEnd,
                    cameraDistance
                );

                float nearDetailStrength = lerp(
                    _NearDetailMinimum,
                    1.0,
                    nearSmooth
                );

                float3 n1 = UnpackNormal(
                    SAMPLE_TEXTURE2D(
                        _NormalMap,
                        sampler_NormalMap,
                        p + float2(
                            t * 0.015,
                            t * 0.009
                        )
                    )
                );

                float3 n2 = UnpackNormal(
                    SAMPLE_TEXTURE2D(
                        _NormalMap,
                        sampler_NormalMap,
                        p * 1.37 +
                        float2(
                            -t * 0.012,
                            t * 0.017
                        )
                    )
                );

                float2 drift =
                    n1.xy * 0.65 +
                    n2.xy * 0.35;

                float2 bend = sin(
                    float2(
                        dot(
                            position,
                            float2(0.07, 0.13)
                        ),
                        dot(
                            position,
                            float2(-0.11, 0.06)
                        )
                    ) + t * float2(0.19, -0.14)
                );

                float2 phase =
                    position * 0.75 +
                    bend * 2.2 +
                    drift * 0.45;

                float2 angles = float2(
                    dot(
                        phase,
                        float2(0.5, 0.86)
                    ) - t * 1.6,
                    dot(
                        phase,
                        float2(-0.83, 0.56)
                    ) - t * 1.25
                );

                float2 waveVisibility =
                    1.0 - smoothstep(
                        0.22,
                        0.95,
                        fwidth(angles)
                    );

                float footprint = max(
                    length(ddx(position)),
                    length(ddy(position))
                );

                float detailVisibility =
                    1.0 - smoothstep(
                        0.8,
                        4.0,
                        footprint
                    );

                float regularWaveFade =
                    1.0 - SmoothRange(
                        35.0,
                        260.0,
                        cameraDistance
                    );

                float2 regularWaves =
                    cos(angles) *
                    waveVisibility *
                    _RegularWaveStrength *
                    regularWaveFade;

                drift =
                    drift * detailVisibility +
                    regularWaves;

                float2 largeSlope =
                    EvaluateLargeWaves(position, t);

                float2 mediumP =
                    position * 0.115 +
                    float2(
                        t * 0.045,
                        -t * 0.025
                    );

                float3 mediumNoise =
                    Noise2DGrad(mediumP);

                float2 mediumSlope =
                    mediumNoise.yz *
                    0.24 *
                    _MediumWaveStrength;

                float2 totalSlope =
                    drift *
                    _NormalStrength *
                    normalDistanceFade *
                    nearDetailStrength +
                    largeSlope *
                    largeDistanceFade +
                    mediumSlope *
                    mediumDistanceFade;

                totalSlope *= islandWaves.x;
                float3 normalWS = normalize(
                    float3(
                        totalSlope.x,
                        1.0,
                        totalSlope.y
                    )
                );

                float3 viewDir = SafeNormalize(
                    _WorldSpaceCameraPos - world
                );

                float3 sunDir = GetSunDirection();

                float3 moonDir = SafeNormalize(
                    _PearlTideMoonDirection.xyz +
                    float3(0.000001, 0, 0)
                );

                float sunElevation = degrees(
                    asin(
                        clamp(sunDir.y, -1.0, 1.0)
                    )
                );

                float moonElevation = degrees(
                    asin(
                        clamp(moonDir.y, -1.0, 1.0)
                    )
                );

                float twilight =
                    EvaluateTwilight(sunElevation);

                float3 reflected =
                    reflect(-viewDir, normalWS);

                reflected.y =
                    max(0.001, reflected.y);

                reflected = normalize(reflected);

                float active =
                    saturate(_PearlTideDaylight.y);

                float daylight = lerp(
                    1.0,
                    saturate(_PearlTideDaylight.x),
                    active
                );

                float night =
                    saturate(_PearlTideDaylight.w) * active;

                float3 reflectedSky =
                    EvaluateReflectedSky(
                        reflected,
                        sunDir,
                        daylight,
                        night,
                        sunElevation,
                        twilight
                    );

                float2 variationUV =
                    position * 0.012 +
                    float2(
                        t * 0.004,
                        -t * 0.003
                    );

                float variation =
                    Noise2D(variationUV) * 0.7 +
                    Noise2D(
                        variationUV * 2.3 +
                        float2(17.4, 8.2)
                    ) * 0.3;

                float skyVariationFade = lerp(
                    1.0,
                    0.25,
                    SmoothRange(
                        100.0,
                        1200.0,
                        cameraDistance
                    )
                );

                reflectedSky *= 1.0 +
                    (variation - 0.5) *
                    0.28 *
                    _SkyVariation *
                    skyVariationFade;

                float arcWarmth =
                    sunsetArc *
                    twilight *
                    _TwilightWarmStrength;

                float arcColorBlend = saturate(
                    arcWarmth *
                    _SunsetArcColorStrength
                );

                float arcInner = pow(
                    saturate(sunsetArc),
                    1.5
                );

                float3 arcWarmColor = lerp(
                    _SunsetArcOuterColor.rgb,
                    _SunsetArcCenterColor.rgb,
                    arcInner
                );

                reflectedSky = lerp(
                    reflectedSky,
                    arcWarmColor,
                    arcColorBlend
                );

                float NdotV =
                    saturate(dot(normalWS, viewDir));

                float fresnel =
                    0.02 +
                    0.98 *
                    pow(1.0 - NdotV, 5.0);

                float reflectionWeight = saturate(
                    saturate(
                        fresnel * _ReflectionStrength
                    ) +
                    0.035 * _ReflectionStrength
                );

                float3 water = lerp(
                    waterBody,
                    reflectedSky,
                    reflectionWeight
                );

                // Original sun reflection.
                float directVisibility =
                    SmoothRange(
                        -1.5,
                        3.0,
                        sunElevation
                    );

                float sunWarmth =
                    1.0 - SmoothRange(
                        3.0,
                        35.0,
                        sunElevation
                    );

                float3 sunReflectionColor = lerp(
                    float3(1.0, 0.96, 0.86),
                    float3(1.0, 0.67, 0.34),
                    sunWarmth
                );

                float3 halfDir =
                    SafeNormalize(sunDir + viewDir);

                float NdotL =
                    saturate(dot(normalWS, sunDir));

                float NdotH =
                    saturate(dot(normalWS, halfDir));

                float VdotH =
                    saturate(dot(viewDir, halfDir));

                float roughness =
                    max(0.075, _ReflectionRoughness);

                float a = roughness * roughness;
                float a2 = a * a;

                float d =
                    NdotH * NdotH *
                    (a2 - 1.0) + 1.0;

                float D =
                    a2 /
                    max(0.0001, PI * d * d);

                float k =
                    (roughness + 1.0) *
                    (roughness + 1.0) *
                    0.125;

                float Gv = NdotV /
                    max(
                        0.0001,
                        NdotV * (1.0 - k) + k
                    );

                float Gl = NdotL /
                    max(
                        0.0001,
                        NdotL * (1.0 - k) + k
                    );

                float F =
                    0.02 +
                    0.98 *
                    pow(1.0 - VdotH, 5.0);

                float ggx =
                    D * Gv * Gl * F /
                    max(0.001, 4.0 * NdotV);

                float sunAlignment =
                    saturate(
                        dot(reflected, sunDir)
                    );

                float pathWidth =
                    max(0.2, _SunGlitterWidth);

                float path = pow(
                    sunAlignment,
                    28.0 / pathWidth
                );

                float narrowPath = pow(
                    sunAlignment,
                    95.0 / pathWidth
                );

                float2 glitterUV =
                    position * 0.85 +
                    float2(
                        t * 0.17,
                        -t * 0.12
                    );

                float glitterA =
                    Noise2D(glitterUV);

                float glitterB = Noise2D(
                    glitterUV * 3.7 +
                    float2(9.2, 17.8)
                );

                float glitterMask = smoothstep(
                    0.27,
                    0.79,
                    glitterA * 0.58 +
                    glitterB * 0.42
                );

                float breakup = lerp(
                    1.0,
                    0.18 + 1.55 * glitterMask,
                    _SunGlitterBreakup
                );

                float2 microUV =
                    position * 2.7 +
                    float2(
                        t * 0.37,
                        -t * 0.29
                    );

                float microA =
                    Noise2D(microUV);

                float microB = Noise2D(
                    microUV * 2.9 +
                    float2(13.7, 6.1)
                );

                float microThreshold = lerp(
                    0.91,
                    0.63,
                    _SunGlitterDensity
                );

                float sparkle = smoothstep(
                    microThreshold,
                    0.99,
                    microA * 0.57 +
                    microB * 0.43
                );

                sparkle *= sparkle;

                float glitterLOD =
                    1.0 - smoothstep(
                        0.7,
                        3.0,
                        footprint
                    );

                breakup = lerp(
                    1.0,
                    breakup,
                    glitterLOD
                );

                sparkle *= glitterLOD;

                float baseSpec =
                    ggx * _SunGlitterSharpness;

                // 让高光对波浪法线的变化更敏感。
float waveSpec = pow(
    saturate(NdotH),
    lerp(256.0, 48.0, _ReflectionRoughness)
);

// 波浪局部朝向决定亮片出现的位置。
float waveFacing = saturate(
    dot(normalWS, halfDir)
);

float glintVariation = smoothstep(
    0.85,
    0.99,
    waveFacing
);

// 保留宽光路的位置，但减少固定亮膜。
float broadLight =
    (0.015 * path +
     0.25 * baseSpec) *
    breakup;

// 亮片由动态法线控制。
float hdrGlints =
    (
        narrowPath *
        sparkle *
        waveSpec *
        3.0 +
        baseSpec *
        glintVariation *
        sparkle *
        0.65
    ) *
    _SunGlitterHDR;

                float3 directReflection =
                    sunReflectionColor *
                    (broadLight + hdrGlints) *
                    _SunGlitterIntensity *
                    directVisibility *
                    NdotL;

                // Original sunset reflection.
                float2 sunsetNoiseUV =
                    position * 0.003 +
                    float2(
                        t * 0.006,
                        -t * 0.004
                    );

                float sunsetNoise =
                    Noise2D(sunsetNoiseUV) * 0.65 +
                    Noise2D(
                        sunsetNoiseUV * 2.4 +
                        float2(19.3, 7.6)
                    ) * 0.35;

                float waveFacingSun =
                    saturate(
                        dot(normalWS, sunDir)
                    );

                float waveWarmth = lerp(
                    0.65,
                    1.25,
                    waveFacingSun
                );

                float sunsetVariation = lerp(
                    0.72,
                    1.18,
                    sunsetNoise
                );

                float sunsetAmount =
                    sunsetArc *
                    sunsetVariation *
                    waveWarmth *
                    twilight *
                    _SunsetReflectionStrength *
                    _TwilightWarmStrength *
                    _SunsetArcWaveStrength;

                float3 sunsetPath =
                    arcWarmColor *
                    sunsetAmount *
                    0.75;

                // Original sun column.
                float columnMask = 0.0;

                #if defined(_INFINITEOCEAN_ON)
                    columnMask = EvaluateSunColumn(
                        uv,
                        markerUV,
                        markerValid,
                        world,
                        normalWS,
                        t
                    );
                #endif

                float3 columnColor = lerp(
                    sunReflectionColor,
                    float3(1.0, 1.0, 1.0),
                    saturate(_SunColumnWhiteStrength)
                );

                float columnSunriseVisibility =
                    directVisibility *
                    SmoothRange(
                        -1.0,
                        0.0,
                        sunElevation
                    );

                float columnFadeOut =
                    1.0 - SmoothRange(
                        _SunColumnFadeOutStart,
                        _SunColumnFadeOutEnd,
                        sunElevation
                    );

                float columnVisibility =
                    columnSunriseVisibility *
                    columnFadeOut;

                float3 sunColumnReflection =
                    columnColor *
                    columnMask *
                    columnVisibility *
                    _SunColumnIntensity;

                // Original moon reflection.
                float moonVisibility =
                    SmoothRange(
                        -3.0,
                        8.0,
                        moonElevation
                    ) *
                    (1.0 - SmoothRange(
                        -10.0,
                        2.0,
                        sunElevation
                    ));

                float moonAlignment =
                    saturate(
                        dot(reflected, moonDir)
                    );

                float moonGlint = pow(
                    moonAlignment,
                    lerp(
                        180.0,
                        28.0,
                        _ReflectionRoughness
                    )
                );

                float3 moonReflection =
                    float3(0.32, 0.48, 0.72) *
                    moonGlint *
                    moonVisibility *
                    0.12;

                // ==========================================
                // ONLY FUNCTIONAL CHANGE:
                // REFLECTION-AWARE ALPHA
                // ==========================================

                float3 reflectionLight =
                    directReflection +
                    sunsetPath +
                    sunColumnReflection +
                    moonReflection;

                // Keep the original reflection RGB.
                water += reflectionLight;

                // Strong reflected highlights should
                // reduce visibility of underwater objects.
                float reflectedLuminance = dot(
                    max(reflectionLight, 0.0),
                    float3(0.2126, 0.7152, 0.0722)
                );

                float highlightCoverage =
                    1.0 - exp(
                        -reflectedLuminance * 1.5
                    );

                // Grazing-angle sky reflection also
                // increases water opacity.
                float fresnelCoverage =
                    saturate(reflectionWeight * 0.9);

                // Combine reflection coverages without
                // changing their visual shapes.
                float reflectionCoverage =
                    1.0 -
                    (1.0 - highlightCoverage) *
                    (1.0 - fresnelCoverage);

                // Preserve the original shoreline fade.
                reflectionCoverage *= pow(
                    shoreFade,
                    _ShoreFadePower
                );

                // Combine original water opacity
                // with reflection opacity.
                alpha = 1.0 -
                    (1.0 - alpha) *
                    (1.0 - saturate(reflectionCoverage));

                // ==========================================
                // ORIGINAL OCEAN HORIZON FADE
                // ==========================================

                #if defined(_INFINITEOCEAN_ON)
                    float horizonFade =
                        1.0 - SmoothRange(
                            _OceanHorizonStart,
                            _OceanHorizonEnd,
                            oceanDistance
                        );

                    alpha *= horizonFade;
                #endif

                alpha = saturate(alpha);

                float3 color = water * alpha;

                // Original refraction.
                if (
                    _RefractionStrength > 0 &&
                    hasGeometry &&
                    depth > 0 &&
                    alpha < 0.99
                )
                {
                    float3 slopeWS = float3(
                        normalWS.x,
                        0,
                        normalWS.z
                    );

                    float2 offset =
                        TransformWorldToViewDir(
                            slopeWS,
                            false
                        ).xy;

                    #if UNITY_UV_STARTS_AT_TOP
                        offset.y = -offset.y;
                    #endif

                    offset.x *=
                        _ScaledScreenParams.y /
                        _ScaledScreenParams.x;

                    float2 refractedUV =
                        uv +
                        offset *
                        _RefractionStrength *
                        SmoothRange(
                            0.0,
                            0.45,
                            depth
                        );

                    if (
                        all(refractedUV > 0) &&
                        all(refractedUV < 1)
                    )
                    {
                        float refractedDepth =
                            SampleSceneDepth(
                                refractedUV
                            );

                        #if UNITY_REVERSED_Z
                            bool hasRefractedGeometry =
                                refractedDepth > 0.0001;
                        #else
                            bool hasRefractedGeometry =
                                refractedDepth < 0.9999;

                            refractedDepth = lerp(
                                UNITY_NEAR_CLIP_VALUE,
                                1.0,
                                refractedDepth
                            );
                        #endif

                        if (hasRefractedGeometry)
                        {
                            float3 refractedWorld =
                                ComputeWorldSpacePosition(
                                    refractedUV,
                                    refractedDepth,
                                    UNITY_MATRIX_I_VP
                                );

                            float submerged =
                                SmoothRange(
                                    0.0,
                                    0.15,
                                    world.y -
                                    refractedWorld.y
                                );

                            color += (
                                SampleSceneColor(
                                    refractedUV
                                ) -
                                SampleSceneColor(uv)
                            ) *
                            (
                                (1.0 - alpha) *
                                submerged
                            );
                        }
                    }
                }

                return float4(color, alpha);
            }

            ENDHLSL
        }
    }

    FallBack Off
}
