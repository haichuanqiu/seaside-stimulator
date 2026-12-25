// Distances are in world metres, using the lagoon material's clarity in both views.
float _DiveCameraLevel;
#include "Assets/PearlTide/Shaders/WaterLightShafts.hlsl"
float3 NightWaterAmbient()
{
    // Carry the island's horizon light into the water column, with red absorbed first.
    return unity_AmbientEquator.rgb * float3(.095,.23,.26) *
        saturate(_PearlTideDaylight.y * _PearlTideDaylight.w);
}
float DiveDaylight(Light sun)
{
    return saturate(_PearlTideDaylight.y > .5 ? _PearlTideDaylight.x : sun.direction.y * 3 + .15);
}
float3 DiveWaterLight(float3 direction, float depth, Light sun, float directScatter)
{
    float3 toSun = _PearlTideDaylight.y > .5 ? _PearlTideSunDirection.xyz : sun.direction;
    float horizon = smoothstep(-.65, .68, direction.y);
    float sunGlow = pow(saturate(.5 + .5 * dot(direction,toSun)), 6);
    float3 blue = _DiveDaylightColor.rgb * float3(.34,.79,.79);
    float3 skylight = _DiveDaylightColor.rgb * float3(1.45,1.78,1.05);
    float3 noon = lerp(blue, skylight, horizon * .80) + sunGlow * float3(.11,.22,.17);
    float ambient = WaterAmbientStrength();
    float3 night = .08 * _ScatterColor.rgb * ambient + NightWaterAmbient() * lerp(.72,1.12,horizon);
    if (_PearlTideDaylight.y > .5)
        night += float3(.06,.18,.21) * sun.color * saturate(sun.direction.y) * _PearlTideDaylight.w;
    return lerp(night, noon * (ambient + directScatter), DiveDaylight(sun)) * (.32 + .68 * exp(-.025 * depth));
}

float3 DiveLightShafts(float3 eye, float3 ray, float metres, Light sun)
{
    return WaterLightShafts(eye, ray, metres, sun, _SeaLevel, _GWTime);
}

float3 DiveTransmit(float3 scene, float3 waterLight, float metres)
{
    float3 extinction = (max(0, _Absorption.rgb) + .065) / max(1, _ClarityDistanceScale * _DiveVisibilityScale);
    // Keep warm reef pigments visible at snorkelling distances. Long paths still lose red first.
    float clearPath = max(0, metres) * lerp(.20,1,smoothstep(6,55,metres));
    return lerp(waterLight, scene, exp(-extinction * clearPath));
}

float2 DiveCellJitter(float2 cell)
{
    float3 h = frac(cell.xyx * float3(.1031,.1030,.0973));
    h += dot(h, h.yzx + 33.33);
    return frac((h.xx + h.yz) * h.zy);
}

// Overlapping wave fronts focus light into irregular arcs. Use the gap between
// the nearest two cell sites to form junctions, then modulate local focus.
float DiveDapple(float3 p, float depth, float path, float3 sunDir)
{
    float2 entry = (p.xz - ShadowRaySlope(sunDir) * depth) * _CausticPatternFrequency;
    float t = .32 * _GWTime * _CausticPatternFrequency;
    float2 q = entry * .81 + float2(.11,-.07) * t;
    q += .34 * sin(float2(dot(entry,float2(.72,.48)), dot(entry,float2(-.39,.85))) + float2(t,-.81*t));
    q += .12 * sin(q.yx * 2.64 + float2(-.63*t,.54*t));

    float2 cell = floor(q), local = frac(q);
    float nearest = 8, second = 8;
    [unroll] for (int y=-1; y<=1; y++)
    {
        [unroll] for (int x=-1; x<=1; x++)
        {
            float2 offset = float2(x,y);
            float2 delta = offset + .5 + .76 * (DiveCellJitter(cell + offset) - .5) - local;
            float d = dot(delta,delta);
            second = min(second,max(nearest,d));
            nearest = min(nearest,d);
        }
    }
    float gap = sqrt(second) - sqrt(nearest);
    float focus = .51 + .27 * sin(dot(q,float2(1.87,-1.16)) + .52*t)
                      + .22 * sin(dot(q,float2(.94,2.31)) - .69*t);
    float strength = smoothstep(.19,.81,focus);
    float width = lerp(.024,.082,strength);
    float footprint = max(length(ddx(q)),length(ddy(q)));
    float blur = max(.009,.6*footprint);
    float core = 1-smoothstep(max(0,width*.28-blur),width+blur,gap);
    float glow = 1-smoothstep(0,.19+blur,gap);
    float light = strength * (.76*core+.24*glow);
    return (light-.08) * (1-smoothstep(.09,.31,footprint)) * (1-smoothstep(5,19,depth))
        * (1-smoothstep(17,43,path));
}
