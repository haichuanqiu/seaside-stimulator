#ifndef GOODWATER_FOAM_FILM_INCLUDED
#define GOODWATER_FOAM_FILM_INCLUDED

float _FoamRelief;

float FoamHash(float2 cell)
{
    float3 q = frac(cell.xyx * float3(0.1031, 0.1030, 0.0973));
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float FoamNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f*f*(3-2*f);
    return lerp(lerp(FoamHash(i),FoamHash(i+float2(1,0)),f.x),
                lerp(FoamHash(i+float2(0,1)),FoamHash(i+1),f.x),f.y);
}

// Depth measures the present wash on water and the deepest wash of the last
// uprush on sand. It bends the strokes along the individual wave's contour.
float2 SwashMarks(float2 p, float depth, float width, float loading, float life)
{
    float bend = FoamNoise(p*0.51);
    float sweep = FoamNoise(p*1.07 + float2(bend*1.6, -bend));
    float bristle = FoamNoise(p*5.2 + 2.1*sweep);
    float fleck = FoamNoise(p*13.6 + float2(1.7*bristle,-1.4*sweep));
    float grit = FoamNoise(p*28.5 + 2.3*fleck);
    float stroke = 0.66*sweep + 0.25*bend + 0.09*bristle;
    float drainage = 1-saturate(life);
    float d = depth / max(width,0.05);

    // A scalloped raised lip, cooler on its underside. Local variation makes
    // sections join, thin out or break off without perforating the white body.
    float lipCenter = 0.16 + 0.24*(sweep-0.5) + 0.13*(bristle-0.5) + 0.06*(fleck-0.5);
    float lipWidth = (0.033 + 0.16*smoothstep(0.24,0.76,stroke))*(1-0.60*drainage);
    float lipOffset = d-lipCenter;
    float aa = clamp(fwidth(d),0.012,0.09);
    float lip = 1-smoothstep(lipWidth,lipWidth+aa,abs(lipOffset));
    lip *= smoothstep(0.16,0.30,stroke-0.40*drainage);
    float lightEdge = 1-smoothstep(lipWidth*0.22,lipWidth+aa,
        abs(lipOffset+lipWidth*(0.31+0.8*(fleck-0.5))));
    // Short flecks crowd the seaward shoulder, tapering into space behind the lip.
    float shoulder = 1-smoothstep(0.02,0.36,abs(lipOffset-lipWidth));
    float dryBrush = 0.52*bristle + 0.33*fleck + 0.15*grit;
    float tuft = smoothstep(0.53,0.66,dryBrush - 0.18*drainage) * shoulder;
    lip = max(lip,tuft);

    // Short curling strokes between larger windows of water and bare sand.
    float2 q = p*0.64 + float2(1.9*bend, sweep) + float2(0.8,-1.15)*min(d,2.1);
    float curl = FoamNoise(q);
    float turn = FoamNoise(q*1.83 + float2(curl*1.45,-curl) + 9);
    float path = curl + (turn-0.5)*0.28 + (bristle-0.5)*0.093 + (fleck-0.5)*0.03;
    float spread = (0.019+0.085*smoothstep(0.38,0.77,stroke))*(1-0.78*drainage);
    float edge = max(0.012,fwidth(path));
    float trail = 1-smoothstep(spread,spread+edge,abs(path-0.49));
    trail *= smoothstep(0.29,0.52,turn+0.20*(bend-0.5)-drainage*0.35);
    trail *= smoothstep(0.02,0.45,loading) * (0.74+0.26*sweep);
    float coverage = max(lip, trail) * smoothstep(0,0.23,life);
    float highlight = saturate(max(lightEdge*lip,trail*(0.20+0.62*stroke)) + (dryBrush-0.5)*0.82 + tuft*0.31);
    return float2(coverage,highlight);
}

// Broad sheets follow the wave and shallow depth, with a few scallops at the edge.
float CloudWash(float2 p, float depth, float width, float3 coast, float waveScale)
{
    float broad=FoamNoise(p*.78);
    float detailGate=smoothstep(.58,.76,FoamNoise(p*.48+17));
    float scallop=(FoamNoise(p*3.4)-.5)*detailGate;
    float d=depth/max(width,.05);
    float edge=.68+.43*(broad-.5)+.15*scallop;
    float wash=(1-smoothstep(edge-.14,edge+.14,d))*smoothstep(.12,.59,coast.z+.23*(broad-.5));
    float crest=.57*smoothstep(.25,.43,coast.y)*smoothstep(.27,.58,broad);
    // Break the landward rim before the water mesh intersects the beach.
    float rimWidth=lerp(.035,.105,broad);
    float rim=smoothstep(0,rimWidth,depth);
    return saturate(waveScale*4)*coast.x*max(wash,crest)*rim;
}

float FoamPerlinGradient(float2 cell, float2 offset)
{
    float angle=FoamHash(cell)*6.2831853;
    float s,c;
    sincos(angle,s,c);
    return dot(float2(c,s),offset);
}

float FoamPerlin(float2 p)
{
    float2 cell=floor(p), f=frac(p);
    float2 u=f*f*f*(f*(6*f-15)+10);
    return lerp(
        lerp(FoamPerlinGradient(cell,f),FoamPerlinGradient(cell+float2(1,0),f-float2(1,0)),u.x),
        lerp(FoamPerlinGradient(cell+float2(0,1),f-float2(0,1)),FoamPerlinGradient(cell+1,f-1),u.x),u.y);
}

static const half3 SandcastleFoamColor=half3(1.04,1.07,1.04);

float SandcastleFoam(float2 p, float coverage)
{
    float2 noiseUV=p*3.1;
    float detailWeight=1-smoothstep(.22,.7,max(length(ddx(noiseUV)),length(ddy(noiseUV))));
    float dissolve=FoamPerlin(noiseUV)*.22+FoamPerlin(noiseUV*2.03+17)*.065*detailWeight;
    // Compress dense coverage into the dissolve range so fresh wash already
    // has openings, then let the falling coverage widen them during retreat.
    float dissolveCoverage=coverage/(.47+1.9*coverage);
    float edge=dissolveCoverage-(.34+dissolve);
    edge=min(edge,coverage-.045);
    float aa=max(fwidth(edge)*.5,1e-5);
    // Keep the dense wash connected. As coverage falls, the threshold opens
    // irregular gaps at fixed world positions instead of fading the whole sheet.
    return smoothstep(-aa,aa,edge);
}
#endif
