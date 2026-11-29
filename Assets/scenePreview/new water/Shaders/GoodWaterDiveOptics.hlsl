// Distances are in world metres, using the lagoon material's clarity in both views.
float _DiveCameraLevel;
float DiveDaylight(Light sun)
{
    return saturate(_CoralBayDaylight.y > .5 ? _CoralBayDaylight.x : sun.direction.y * 3 + .15);
}
float3 DiveWaterLight(float3 direction, float depth, Light sun)
{
    float3 toSun = _CoralBayDaylight.y > .5 ? _CoralBaySunDirection.xyz : sun.direction;
    float horizon = smoothstep(-.65, .68, direction.y);
    float sunGlow = pow(saturate(.5 + .5 * dot(direction,toSun)), 6);
    float3 blue = _DiveDaylightColor.rgb * float3(.52,.60,.91);
    float3 skylight = _DiveDaylightColor.rgb * float3(2.0,1.65,1.18);
    float3 noon = lerp(blue, skylight, horizon * .80) + sunGlow * float3(.11,.22,.17);
    return lerp(.08 * _ScatterColor.rgb, noon, DiveDaylight(sun)) * (.32 + .68 * exp(-.025 * depth));
}

// Trace broad bands of sunlight refracted through the wave field. Positions are
// anchored at the surface, so their direction stays consistent as the swimmer turns.
float3 DiveLightShafts(float3 eye, float3 ray, float metres, Light sun)
{
    float3 toSun = _CoralBayDaylight.y > .5 ? _CoralBaySunDirection.xyz : sun.direction;
    float day = DiveDaylight(sun) * smoothstep(.04,.38,toSun.y);
    if (day < .01 || metres < .3) return 0;
    float3 underwaterSun = -refract(-toSun,float3(0,1,0),.75);
    float span = min(metres,48);
    float sum = 0;
    [unroll] for (int k=0;k<4;k++)
    {
        float d = (k+.5)*span*.25;
        float3 p = eye + ray*d;
        float depth = max(0,_SeaLevel-p.y);
        float2 entry = p.xz + underwaterSun.xz*(depth/max(.5,underwaterSun.y));
        float2 uv = entry*.16 + float2(.019,-.012)*_GWTime;
        float warp = sin(dot(uv,float2(.46,.71))+.2*sin(uv.y*.7));
        float bands = .5+.5*cos(uv.x*1.56+uv.y*.72+1.7*warp);
        float envelope = .5+.5*sin(uv.y*.57-uv.x*.28+warp);
        sum += pow(bands,8)*envelope*exp(-.035*d-.065*depth);
    }
    return float3(.50,.87,1) * (sum*.25*span*.028) * day;
}

float3 DiveTransmit(float3 scene, float3 waterLight, float metres)
{
    float3 extinction = (max(0, _Absorption.rgb) + .065) / max(1, _ClarityDistanceScale * _DiveVisibilityScale);
    float clearPath = max(0, metres) * lerp(.36,1,smoothstep(1,28,metres));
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
    float3 toLight = -refract(-sunDir,float3(0,1,0),.75);
    float2 entry = p.xz + toLight.xz * depth / max(.5,toLight.y);
    float t = .32 * _GWTime;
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
