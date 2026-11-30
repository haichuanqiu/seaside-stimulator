// Trace broad bands of sunlight refracted through the wave field. Positions are
// anchored at the surface, so their direction stays consistent as the swimmer turns.
float3 WaterLightShafts(float3 eye, float3 ray, float metres, Light sun, float seaLevel, float waveTime)
{
    float3 toSun = _CoralBayDaylight.y > .5 ? _CoralBaySunDirection.xyz : sun.direction;
    float day = saturate(_CoralBayDaylight.y > .5 ? _CoralBayDaylight.x : sun.direction.y * 3 + .15) * smoothstep(.04,.38,toSun.y);
    if (day < .01 || metres < .3) return 0;
    float3 underwaterSun = -refract(-toSun,float3(0,1,0),.75);
    float span = min(metres,48);
    float sum = 0;
    [unroll] for (int k=0;k<4;k++)
    {
        float d = (k+.5)*span*.25;
        float3 p = eye + ray*d;
        float depth = max(0,seaLevel-p.y);
        float2 entry = p.xz + underwaterSun.xz*(depth/max(.5,underwaterSun.y));
        float2 uv = entry*.16 + float2(.019,-.012)*waveTime;
        float warp = sin(dot(uv,float2(.46,.71))+.2*sin(uv.y*.7));
        float bands = .5+.5*cos(uv.x*1.56+uv.y*.72+1.7*warp);
        float envelope = .5+.5*sin(uv.y*.57-uv.x*.28+warp);
        sum += pow(bands,8)*envelope*exp(-.035*d-.065*depth);
    }
    return float3(.50,.87,1) * (sum*.25*span*.045) * day;
}

