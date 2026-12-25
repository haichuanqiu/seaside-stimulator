
Shader "PearlTide/Coral Bay Next/Procedural Tropical Sky"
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

            #include "Assets/PearlTide/Shaders/ProceduralTropicalSky.cginc"
            float4 frag(v2f i) : SV_Target { return TropicalSky(i); }
            ENDCG
        }
    }

    Fallback Off
}
