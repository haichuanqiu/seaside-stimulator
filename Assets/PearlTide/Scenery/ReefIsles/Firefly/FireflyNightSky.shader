
Shader "PearlTide/Firefly Cove/Night Sky"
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

            float SkyHash(float2 cell)
            {
                float3 h = frac(cell.xyx*float3(.1031,.1137,.1379));
                h += dot(h,h.yzx+33.33);
                return frac((h.x+h.y)*h.z);
            }

            // Longitude wraps at an integer cell boundary on every scale.
            float SkyNoise(float2 uv, float period)
            {
                float2 p = uv*period;
                float2 cell = floor(p), f = frac(p);
                float nextX = cell.x+1 >= period ? 0 : cell.x+1;
                f = f*f*(3-2*f);
                return lerp(lerp(SkyHash(cell),SkyHash(float2(nextX,cell.y)),f.x),
                            lerp(SkyHash(cell+float2(0,1)),SkyHash(float2(nextX,cell.y+1)),f.x),f.y);
            }

            float GalaxyStars(float2 uv, float period, float footprint)
            {
                float2 p = uv*period, cell = floor(p);
                float seed = SkyHash(cell+11.7);
                float2 centre = .24+.52*float2(SkyHash(cell+29.3),SkyHash(cell-8.6));
                float radius = lerp(.045,.125,seed*seed);
                float aa = max(.018,footprint*period*.5);
                float cover = saturate(radius/aa);
                return (1-smoothstep(radius-aa,radius+aa,length(frac(p)-centre)))*
                        cover*cover*smoothstep(.42,.94,seed);
            }

            float3 MilkyWay(float3 v, float footprint)
            {
                float3 pole = normalize(float3(.61,.70,-.39));
                float3 axis = normalize(cross(float3(0,1,0),pole));
                float latitude = asin(clamp(dot(v,pole),-1,1));
                float longitude = atan2(dot(v,cross(pole,axis)),dot(v,axis));
                float2 uv = float2(frac(longitude/6.2831853+.5),latitude/6.2831853+.5);
                float drift = SkyNoise(uv,18)-.5;
                float middle = SkyNoise(uv,56);
                float fine = SkyNoise(uv,164);
                float d = latitude+.075*drift+.038*(middle-.5);
                float belt = exp2(-100*d*d);
                float lane = d-.027-.055*drift-.031*(fine-.5);
                float dust = 1-.80*exp2(-2200*lane*lane);
                float clusters = .22+.94*middle*middle+.42*fine;
                float core = smoothstep(-.18,.95,dot(v,normalize(float3(.38,.23,.90))));
                float3 haze = lerp(float3(.040,.057,.114),float3(.162,.117,.142),core);
                float stars = GalaxyStars(uv,315,footprint)+.55*GalaxyStars(uv+float2(0,.19),590,footprint);
                return belt*dust*clusters*(haze+stars*float3(.82,.84,1.0));
            }

            float4 frag(v2f i) : SV_Target
            {
                float night = 1-smoothstep(-.22,.02,normalize(_SunDirection.xyz).y);
                float3 v = normalize(i.direction);
                float visible = night*smoothstep(.018,.16,v.y);
                float footprint = max(length(ddx(v)),length(ddy(v)))/6.2831853;
                float3 starlight = 0;
                if (visible>0) starlight = MilkyWay(v,footprint)*visible;
                float4 sky = TropicalSky(i,starlight);
                // The north shore opens onto the sea. Keep the warm band low
                // and directional so the opposite horizon stays dark.
                float amber = pow(saturate(dot(v,normalize(float3(.32,0,.95)))),18)
                              * exp(-14*abs(v.y-.025));
                float luminance = dot(sky.rgb,float3(.213,.715,.072));
                float preserveMoon = 1-smoothstep(.19,.65,luminance);
                float3 violet = sky.rgb*float3(.80,.62,.89)+float3(.003,.001,.006);
                sky.rgb = lerp(sky.rgb,violet+float3(.045,.016,.004)*amber,night*preserveMoon);
                // Expose the clouds, galactic haze and reflected sky together after compositing.
                sky.rgb *= lerp(1,.46,night);
                return sky;
            }
            ENDCG
        }
    }

    Fallback Off
}
