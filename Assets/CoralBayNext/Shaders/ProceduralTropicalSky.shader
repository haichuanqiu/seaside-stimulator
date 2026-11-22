
Shader "Coral Bay Next/Procedural Tropical Sky"
{
    Properties
    {
        _Exposure ("Exposure", Range(0, 3)) = 1
        _SunDirection ("Direction Toward Sun", Vector) = (0, 0.05, 1, 0)
        [Header(Trade wind cumulus)]
        [Toggle(_ISLAND_CUMULUS)] _CloudsEnabled ("Dynamic cumulus", Float) = 0
        [NoScaleOffset] _CloudVolume ("Cloud density volume", 3D) = "" {}
        [NoScaleOffset] _CloudSheets ("Middle banks and high wisps", 2D) = "black" {}
        _CloudSheetAmount ("Middle and high cloud thickness", Range(0,2)) = 1
        _CloudCoverage ("Cloud coverage", Range(0,1)) = 0.5
        _CloudSpeed ("Cloud wind speed (m/s)", Range(0,50)) = 13
        _CloudLifeSeconds ("Cloud growth cycle (seconds, 0 = hold)", Range(0,300)) = 120
        _CloudWind ("Cloud wind direction (world XZ)", Vector) = (0.65,0.76,0,0)
        [HideInInspector] _IslandCloudClock ("Island cloud clock", Vector) = (0,0,0,0)

        [Header(Day Sky)]
        _DaySaturation ("Day Saturation", Range(0, 2)) = 1
        _DayHorizonColor ("Day Horizon Color", Color) = (0.42, 0.80, 0.96, 1)
        _DayZenithColor ("Day Zenith Color", Color) = (0.09, 0.55, 0.89, 1)

        [Header(Night Sky)]
        _NightBrightness ("Night Brightness", Range(0, 1)) = 0.12

        [Header(Sunrise And Sunset)]
        _SunsetStrength ("Sunset Strength", Range(0, 2)) = 1
        _SunsetFullAngle ("Sunset Full Angle", Range(0, 90)) = 35
        _SunsetFadeAngle ("Sunset Fade Angle", Range(45, 180)) = 100
        _SunsetBandHeight ("Sunset Band Height", Range(0.5, 2)) = 1
        _TwilightPersistence ("Twilight Persistence", Range(0, 1)) = 0.5

        [Header(Daylight Expansion)]
        _SunriseGlowRadius ("Sunrise Glow Radius", Range(5, 120)) = 55
        _DaylightExpansion ("Daylight Expansion", Range(0.5, 3)) = 1
        _DaylightSoftness ("Daylight Edge Softness", Range(1, 90)) = 42
        _OppositeTwilightBrightness ("Opposite Twilight Brightness", Range(0, 1)) = 0.3

        [Header(Sun Disc Color)]
        [HDR] _SunHorizonColor ("Sun Horizon Color", Color) = (0.90, 0.12, 0.035, 1)
        [HDR] _SunMidColor ("Sun Mid Color", Color) = (1.0, 0.60, 0.25, 1)
        [HDR] _SunDayColor ("Sun Day Color", Color) = (1, 1, 1, 1)
        _SunRedEndElevation ("Sun Red End Elevation", Range(-2, 15)) = 3
        _SunWhiteStartElevation ("Sun White Start Elevation", Range(3, 45)) = 18

        [Header(Moon)]
        [Toggle] _MoonEnabled ("Enable Moon", Float) = 1
        _MoonPhase ("Moon Phase 0 New 0.5 Full", Range(0, 1)) = 0.5
        _MoonSize ("Moon Angular Radius", Range(0.1, 5)) = 0.75
        _MoonColor ("Moon Color", Color) = (0.88, 0.92, 1.0, 1)
        _MoonBrightness ("Moon Brightness", Range(0, 3)) = 1
        _MoonDarkSide ("Moon Dark Side Visibility", Range(0, 0.2)) = 0.015
        _MoonEdgeSoftness ("Moon Edge Softness", Range(0.001, 0.2)) = 0.025
        _MoonGlowStrength ("Moon Glow Strength", Range(0, 1)) = 0.12
        _MoonGlowRadius ("Moon Glow Radius", Range(1, 15)) = 4
        _MoonDayVisibility ("Moon Day Visibility", Range(0, 1)) = 0.12
        _MoonRotation ("Moon Phase Rotation", Range(0, 360)) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
        }

        Cull Off
        ZWrite Off
        ZTest LEqual

        Pass
        {
            CGPROGRAM

            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _ISLAND_CUMULUS
            #pragma target 3.0

            #include "UnityCG.cginc"
            #if defined(_ISLAND_CUMULUS)
                #include "IslandCumulus.cginc"
            #endif

            float _Exposure;
            float4 _SunDirection;

            float _DaySaturation;
            float4 _DayHorizonColor;
            float4 _DayZenithColor;

            float _NightBrightness;

            float _SunsetStrength;
            float _SunsetFullAngle;
            float _SunsetFadeAngle;
            float _SunsetBandHeight;
            float _TwilightPersistence;

            float _SunriseGlowRadius;
            float _DaylightExpansion;
            float _DaylightSoftness;
            float _OppositeTwilightBrightness;

            float4 _SunHorizonColor;
            float4 _SunMidColor;
            float4 _SunDayColor;
            float _SunRedEndElevation;
            float _SunWhiteStartElevation;

            float _MoonEnabled;
            float _MoonPhase;
            float _MoonSize;
            float4 _MoonColor;
            float _MoonBrightness;
            float _MoonDarkSide;
            float _MoonEdgeSoftness;
            float _MoonGlowStrength;
            float _MoonGlowRadius;
            float _MoonDayVisibility;
            float _MoonRotation;

            float4 _CoralBayMoonDirection;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;

                o.pos = UnityObjectToClipPos(v.vertex);

                o.direction = mul(
                    (float3x3)unity_ObjectToWorld,
                    v.vertex.xyz
                );

                return o;
            }

            float3 ColorSaturation(float3 c, float amount)
            {
                float l = dot(
                    c,
                    float3(0.2126, 0.7152, 0.0722)
                );

                return lerp(l.xxx, c, amount);
            }

            float3 EvaluateDaySky(float elevationDegrees)
            {
                float t = smoothstep(
                    -3.0,
                    75.0,
                    elevationDegrees
                );

                float3 horizon = _DayHorizonColor.rgb;
                float3 zenith = _DayZenithColor.rgb;

                float3 c = lerp(horizon, zenith, t);

                return ColorSaturation(c, _DaySaturation);
            }

            float3 EvaluateNightSky(float elevationDegrees)
            {
                float t = smoothstep(
                    -3.0,
                    75.0,
                    elevationDegrees
                );

                float3 horizon = float3(
                    0.045,
                    0.105,
                    0.20
                );

                float3 zenith = float3(
                    0.004,
                    0.012,
                    0.045
                );

                return lerp(horizon, zenith, t)
                    * (_NightBrightness / 0.12);
            }

            float3 EvaluateSunsetBands(float elevationDegrees)
            {
                float h = elevationDegrees /
                    max(_SunsetBandHeight, 0.01);

                float3 red = float3(
                    0.70, 0.105, 0.025
                );

                float3 orange = float3(
                    1.00, 0.35, 0.055
                );

                float3 gold = float3(
                    1.00, 0.66, 0.22
                );

                float3 paleGold = float3(
                    0.84, 0.73, 0.43
                );

                float3 teal = float3(
                    0.36, 0.57, 0.56
                );

                float3 blue = float3(
                    0.14, 0.36, 0.56
                );

                float3 deepBlue = float3(
                    0.025, 0.105, 0.24
                );

                float3 c = red;

                c = lerp(
                    c,
                    orange,
                    smoothstep(-1.5, 1.5, h)
                );

                c = lerp(
                    c,
                    gold,
                    smoothstep(1.5, 5.0, h)
                );

                c = lerp(
                    c,
                    paleGold,
                    smoothstep(5.0, 9.0, h)
                );

                c = lerp(
                    c,
                    teal,
                    smoothstep(9.0, 18.0, h)
                );

                c = lerp(
                    c,
                    blue,
                    smoothstep(18.0, 35.0, h)
                );

                c = lerp(
                    c,
                    deepBlue,
                    smoothstep(35.0, 75.0, h)
                );

                return c;
            }

            float EvaluateDaylightCoverage(
                float3 V,
                float3 S,
                float sunElevation
            )
            {
                float emergence = smoothstep(
                    -16.0,
                    -8.0,
                    sunElevation
                );

                float progress = smoothstep(
                    -10.0,
                    18.0,
                    sunElevation
                );

                float3 center = normalize(
                    float3(
                        S.x,
                        max(S.y, 0.0),
                        S.z
                    )
                );

                float angle = degrees(
                    acos(
                        clamp(
                            dot(V, center),
                            -1.0,
                            1.0
                        )
                    )
                );

                float radius = lerp(
                    _SunriseGlowRadius,
                    180.0 + _DaylightSoftness,
                    pow(
                        progress,
                        max(_DaylightExpansion, 0.01)
                    )
                );

                float softness = max(
                    _DaylightSoftness,
                    0.01
                );

                float x = (radius - angle) / softness;

                float coverage = 1.0 /
                (
                    1.0 + exp(
                        clamp(
                            -x * 2.0,
                            -20.0,
                            20.0
                        )
                    )
                );

                coverage *= emergence;

                float fullDay = smoothstep(
                    12.0,
                    22.0,
                    sunElevation
                );

                coverage = lerp(
                    coverage,
                    1.0,
                    fullDay
                );

                return saturate(coverage);
            }

            float EvaluateTwilightWeight(float sunElevation)
            {
                float twilightStart =
                    1.0 - smoothstep(
                        8.0,
                        22.0,
                        sunElevation
                    );

                float twilightEndAngle = lerp(
                    -11.0,
                    -19.0,
                    _TwilightPersistence
                );

                float twilightEnd = smoothstep(
                    twilightEndAngle,
                    -7.0,
                    sunElevation
                );

                return saturate(
                    twilightStart * twilightEnd
                );
            }

            // =========================================
            // SUN DISC COLOR BY ELEVATION
            // =========================================

          float3 EvaluateSunDiscColor(float sunElevation)
{
    float redEnd = _SunRedEndElevation;

    float whiteStart = max(
        redEnd + 0.01,
        _SunWhiteStartElevation
    );

    float midElevation = lerp(
        redEnd,
        whiteStart,
        0.45
    );

    float redToOrange = smoothstep(
        redEnd,
        midElevation,
        sunElevation
    );

    float orangeToWhite = smoothstep(
        midElevation,
        whiteStart,
        sunElevation
    );

    float3 color = lerp(
        _SunHorizonColor.rgb,
        _SunMidColor.rgb,
        redToOrange
    );

    color = lerp(
        color,
        _SunDayColor.rgb,
        orangeToWhite
    );

    return color;
}
            float3 GetMoonDirection(float3 sunDirection)
            {
                float3 supplied =
                    _CoralBayMoonDirection.xyz;

                float suppliedLength = length(supplied);

                if (suppliedLength > 0.001)
                {
                    return supplied / suppliedLength;
                }

                return -sunDirection;
            }

            float3 RenderMoon(
                float3 sky,
                float3 V,
                float3 M,
                float sunElevation
            )
            {
                if (_MoonEnabled < 0.5)
                {
                    return sky;
                }

                float moonElevation = degrees(
                    asin(clamp(M.y, -1.0, 1.0))
                );

                float horizonVisibility = smoothstep(
                    -0.5,
                    1.0,
                    moonElevation
                );

                if (horizonVisibility <= 0.0001)
                {
                    return sky;
                }

                float nightVisibility =
                    1.0 - smoothstep(
                        -4.0,
                        10.0,
                        sunElevation
                    );

                float timeVisibility = lerp(
                    _MoonDayVisibility,
                    1.0,
                    nightVisibility
                );

                float visibility =
                    horizonVisibility * timeVisibility;

                float radiusRadians = radians(
                    max(_MoonSize, 0.01)
                );

                float3 referenceUp = float3(0, 1, 0);

                if (abs(M.y) > 0.98)
                {
                    referenceUp = float3(0, 0, 1);
                }

                float3 right = normalize(
                    cross(referenceUp, M)
                );

                float3 up = normalize(
                    cross(M, right)
                );

                float forward = dot(V, M);

                float2 p = float2(
                    dot(V, right),
                    dot(V, up)
                ) / max(sin(radiusRadians), 0.00001);

                float r2 = dot(p, p);

                float diskRadius = sqrt(max(r2, 0.0));

                float disk = 1.0 - smoothstep(
                    1.0 - _MoonEdgeSoftness,
                    1.0 + _MoonEdgeSoftness,
                    diskRadius
                );

                disk *= step(0.0, forward);

                float z = sqrt(
                    max(1.0 - r2, 0.0)
                );

                float3 surfaceNormal = float3(
                    p.x,
                    p.y,
                    z
                );

                float rotation = radians(_MoonRotation);

                float c = cos(rotation);
                float s = sin(rotation);

                float2 rotated = float2(
                    p.x * c - p.y * s,
                    p.x * s + p.y * c
                );

                surfaceNormal.xy = rotated;

                float phaseAngle =
                    _MoonPhase * 6.28318530718;

                float3 phaseLight = float3(
                    -sin(phaseAngle),
                    0.0,
                    -cos(phaseAngle)
                );

                float illumination = dot(
                    surfaceNormal,
                    phaseLight
                );

                float lit = smoothstep(
                    -0.012,
                    0.012,
                    illumination
                );

                float surfaceBrightness = lerp(
                    _MoonDarkSide,
                    1.0,
                    lit
                );

                float3 moonColor =
                    _MoonColor.rgb *
                    _MoonBrightness *
                    surfaceBrightness;

                float moonAlpha =
                    saturate(disk * visibility);

                sky = lerp(
                    sky,
                    moonColor,
                    moonAlpha
                );

                float angularDistance = degrees(
                    acos(
                        clamp(
                            dot(V, M),
                            -1.0,
                            1.0
                        )
                    )
                );

                float glowRadius = max(
                    _MoonGlowRadius,
                    _MoonSize + 0.01
                );

                float halo = exp(
                    -angularDistance *
                    angularDistance /
                    max(
                        glowRadius * glowRadius,
                        0.0001
                    )
                    * 3.0
                );

                float illuminatedFraction =
                    0.5 * (1.0 - cos(phaseAngle));

                sky += _MoonColor.rgb *
                    halo *
                    _MoonGlowStrength *
                    _MoonBrightness *
                    illuminatedFraction *
                    visibility *
                    (1.0 - disk);

                return sky;
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 V = normalize(i.direction);
                float3 S = normalize(_SunDirection.xyz);

                float viewElevation = degrees(
                    asin(clamp(V.y, -1.0, 1.0))
                );

                float sunElevation = degrees(
                    asin(clamp(S.y, -1.0, 1.0))
                );

                float3 daySky = EvaluateDaySky(
                    viewElevation
                );

                float3 nightSky = EvaluateNightSky(
                    viewElevation
                );

                // 1. Daylight expansion.

                float daylightCoverage =
                    EvaluateDaylightCoverage(
                        V,
                        S,
                        sunElevation
                    );

                float colorCoverage = pow(
                    daylightCoverage,
                    0.75
                );

                float brightnessCoverage = pow(
                    daylightCoverage,
                    1.15
                );

                const float3 luminanceWeights =
                    float3(
                        0.2126,
                        0.7152,
                        0.0722
                    );

                float nightLum = dot(
                    nightSky,
                    luminanceWeights
                );

                float dayLum = dot(
                    daySky,
                    luminanceWeights
                );

                float3 nightChroma =
                    nightSky / max(nightLum, 0.0001);

                float3 dayChroma =
                    daySky / max(dayLum, 0.0001);

                float3 mixedChroma = lerp(
                    nightChroma,
                    dayChroma,
                    colorCoverage
                );

                float mixedLum = lerp(
                    nightLum,
                    dayLum,
                    brightnessCoverage
                );

                float3 sky = mixedChroma * mixedLum;

                // 2. Sunset color bands.

                float twilightWeight =
                    EvaluateTwilightWeight(
                        sunElevation
                    );

                float2 sunXZ = S.xz;
                float2 viewXZ = V.xz;

                float sunLen = length(sunXZ);
                float viewLen = length(viewXZ);

                float facing = dot(
                    sunXZ / max(sunLen, 0.0001),
                    viewXZ / max(viewLen, 0.0001)
                );

                float angleFromSun = degrees(
                    acos(
                        clamp(
                            facing,
                            -1.0,
                            1.0
                        )
                    )
                );

                float directionalWeight =
                    1.0 - smoothstep(
                        _SunsetFullAngle,
                        max(
                            _SunsetFadeAngle,
                            _SunsetFullAngle + 0.1
                        ),
                        angleFromSun
                    );

                float3 glowCenter = normalize(
                    float3(
                        S.x,
                        max(S.y, 0.0),
                        S.z
                    )
                );

                float angularDistance = degrees(
                    acos(
                        clamp(
                            dot(V, glowCenter),
                            -1.0,
                            1.0
                        )
                    )
                );

                float radialGlow =
                    1.0 - smoothstep(
                        0.0,
                        max(
                            _SunriseGlowRadius,
                            5.0
                        ) + 45.0,
                        angularDistance
                    );

                float sunsetBlend = saturate(
                    twilightWeight *
                    directionalWeight *
                    radialGlow *
                    _SunsetStrength
                );

                float3 sunsetSky =
                    EvaluateSunsetBands(
                        viewElevation
                    );

                sky = lerp(
                    sky,
                    sunsetSky,
                    sunsetBlend
                );

                // 3. Golden glow.

                float sunAlignment = saturate(
                    dot(V, S)
                );

                float glow = pow(
                    sunAlignment,
                    12.0
                );

                float glowVisible =
                    smoothstep(
                        -10.0,
                        -1.0,
                        sunElevation
                    ) *
                    (
                        1.0 - smoothstep(
                            10.0,
                            30.0,
                            sunElevation
                        )
                    );

                float3 glowColor = float3(
                    1.0,
                    0.53,
                    0.16
                );

                sky += glowColor *
                    glow *
                    glowVisible *
                    0.16 *
                    _SunsetStrength;

                // =====================================
                // 4. SUN DISC
                // Only the disc color is changed.
                // Position and angular size preserved.
                // =====================================

                float disc = smoothstep(
                    0.9992,
                    0.9996,
                    dot(V, S)
                );

                float3 sunDiscColor =
    EvaluateSunDiscColor(sunElevation);
sky += sunDiscColor *
    disc *
    1.2;

                // 5. Stars.

                float3 starCell = floor(
                    V * 420.0
                );

                float starHash = frac(
                    sin(
                        dot(
                            starCell,
                            float3(
                                127.1,
                                311.7,
                                74.7
                            )
                        )
                    ) * 43758.5453
                );

                float3 starOffset =
                    frac(V * 420.0) - 0.5;

                float star = step(
                    0.9975,
                    starHash
                ) *
                (
                    1.0 - smoothstep(
                        0.08,
                        0.32,
                        length(starOffset)
                    )
                );

                float starsVisible =
                    1.0 - smoothstep(
                        0.1,
                        0.85,
                        daylightCoverage
                    );

                float daytimeStarSuppression =
                    1.0 - smoothstep(
                        8.0,
                        20.0,
                        sunElevation
                    );

                starsVisible *= daytimeStarSuppression;

                sky += star *
                    starsVisible *
                    smoothstep(
                        0.02,
                        0.2,
                        V.y
                    ) *
                    float3(
                        0.65,
                        0.75,
                        1.0
                    );

                // 6. Moon.

                float3 M = GetMoonDirection(S);

                sky = RenderMoon(
                    sky,
                    V,
                    M,
                    sunElevation
                );

                // 7. Exposure.
                #if defined(_ISLAND_CUMULUS)
                    sky = RenderIslandClouds(sky,V,S,M);
                #endif

                sky = max(
                    sky * _Exposure,
                    0.0
                );

                return float4(sky, 1.0);
            }

            ENDCG
        }
    }

    Fallback Off
}
