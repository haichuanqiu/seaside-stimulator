// Trace broad bands of sunlight refracted through the wave field. Positions are
// anchored at the surface, so their direction stays consistent as the swimmer turns.
#ifndef GOODWATER_ULTRA_DECLARED
float _PearlTideUltraQuality;
#endif
// Trilight ambient colours already contain the day/night controller's intensity.
// Normalize against the island's typical daytime horizon in linear light.
float WaterAmbientStrength()
{
    return max(0, Luminance(max(0, SampleSH(float3(0, 0, 1))))) / .35;
}
float3 WaterLightShafts(float3 eye, float3 ray, float metres, Light sun, float seaLevel, float waveTime)
{
    float3 toSun = _PearlTideDaylight.y > .5 ? _PearlTideSunDirection.xyz : sun.direction;
    float day = saturate(_PearlTideDaylight.y > .5 ? _PearlTideDaylight.x : sun.direction.y * 3 + .15) * smoothstep(.04,.38,toSun.y);
    if (day < .01 || metres < .3) return 0;
    float3 underwaterSun = -refract(-toSun,float3(0,1,0),.75);
    float span = min(metres,48);
    float sum = 0;
    int steps = _PearlTideUltraQuality > .5 ? 32 : 8;
    [loop] for (int k=0;k<steps;k++)
    {
        float d = (k+.5)*span/steps;
        float3 p = eye + ray*d;
        float depth = max(0,seaLevel-p.y);
        float2 entry = p.xz + underwaterSun.xz*(depth/max(.5,underwaterSun.y));
        float2 uv = entry*.16 + float2(.019,-.012)*waveTime;
        float warp = sin(dot(uv,float2(.46,.71))+.2*sin(uv.y*.7));
        float bands = .5+.5*cos(uv.x*1.56+uv.y*.72+1.7*warp);
        float envelope = .5+.5*sin(uv.y*.57-uv.x*.28+warp);
        float visibility = 1;
        #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
        if (_PearlTideUltraQuality > .5)
            visibility = MainLightRealtimeShadow(TransformWorldToShadowCoord(p));
        #endif
        sum += visibility*pow(bands,16)*envelope*exp(-.035*d-.065*depth);
    }
    // A bounded lighting gain. Callers apply it to transmitted and scattered
    // light separately so a shaft cannot paint a cyan floor over a dark reef.
    float gain = 1-exp(-sum/steps*span*.16);
    return float3(1,.96,.84) * gain * day;
}

