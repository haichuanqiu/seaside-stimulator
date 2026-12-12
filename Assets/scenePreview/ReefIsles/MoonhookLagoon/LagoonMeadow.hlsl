#ifndef LAGOON_MEADOW_INCLUDED
#define LAGOON_MEADOW_INCLUDED
// Smooth body and trailing water displacement. No frame-dependent winner selection.
float4 _ReefBody[4], _ReefTail[4];
float _ReefCount;
float2 ReefPush(float3 p)
{
    float2 sum = 0;
    [loop] for (int i=0;i<(int)_ReefCount;i++)
    {
        float3 motion = _ReefBody[i].xyz - _ReefTail[i].xyz;
        float3 d = p - _ReefTail[i].xyz;
        d -= motion*saturate(dot(d,motion)/max(.001,dot(motion,motion)));
        float w = 1-smoothstep(.22,1.75,length(d*float3(1,.78,1)));
        sum += w*(d.xz*rsqrt(.04+dot(d.xz,d.xz)) + .48*motion.xz);
    }
    return sum * rsqrt(1 + dot(sum,sum)*.48);
}

float MeadowHash(float2 p)
{
    float3 q = frac(p.xyx * float3(.1031,.1030,.0973));
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}
float MeadowNoise(float2 p)
{
    float2 cell = floor(p), f = frac(p);
    f = f*f*(3.0-2.0*f);
    return lerp(lerp(MeadowHash(cell), MeadowHash(cell+float2(1,0)), f.x),
                lerp(MeadowHash(cell+float2(0,1)), MeadowHash(cell+1), f.x), f.y);
}
float LagoonLeafOccupancy(float2 worldXZ, float density)
{
    return density > 0 && MeadowHash(worldXZ * 43.7) <= density ? 1 : 0;
}
float MeadowGradient(float2 cell, float2 offset)
{
    uint direction = (uint)(MeadowHash(cell) * 8.0);
    float2 axis = direction < 4u ? float2(1,0) : float2(.707107,.707107);
    if ((direction & 1u) != 0u) axis = float2(-axis.y,axis.x);
    if ((direction & 2u) != 0u) axis = -axis;
    return dot(axis,offset);
}

float MeadowPerlin(float2 p)
{
    float2 cell = floor(p), f = frac(p);
    float2 w = f*f*f*(f*(f*6-15)+10);
    return lerp(lerp(MeadowGradient(cell,f), MeadowGradient(cell+float2(1,0), f-float2(1,0)),w.x),
                lerp(MeadowGradient(cell+float2(0,1),f-float2(0,1)),MeadowGradient(cell+1,f-1),w.x),w.y);
}

TEXTURE2D(_CoralClearance);
SAMPLER(sampler_CoralClearance);
TEXTURE2D(_PaintedContour);
SAMPLER(sampler_PaintedContour);

// Only the sub-cell clearance around individual corals needs finer resolution.
float AnemoneGrowth(float2 uv, float painted)
{
    return painted * SAMPLE_TEXTURE2D_LOD(_CoralClearance,sampler_CoralClearance,uv,0).r;
}

// Local variation in posture only. The mask determines where stems grow.
float PolypBank(float2 p, out float2 slope)
{
    float2 q = float2(.819*p.x+.574*p.y,-.574*p.x+.819*p.y);
    float broad = MeadowNoise(q*float2(.27,.43)+13.8);
    float2 tuftUV = p*1.13+broad*1.65;
    float2 cell = floor(tuftUV), f = frac(tuftUV), w = f*f*(3-2*f);
    float a = MeadowHash(cell), b = MeadowHash(cell+float2(1,0));
    float c = MeadowHash(cell+float2(0,1)), d = MeadowHash(cell+1);
    float fine = lerp(lerp(a,b,w.x),lerp(c,d,w.x),w.y);
    slope = 6*f*(1-f)*float2(lerp(b-a,d-c,w.y),lerp(c-a,d-b,w.x));
    return smoothstep(.145,.835,.57*broad+.43*fine);
}

half3 ShelfTint(float2 p, float detail, float pink, float density)
{
    // Broad colour washes survive at distance. Rotate and warp the finer octave.
    float2 q = float2(.91*p.x+.415*p.y,-.415*p.x+.91*p.y);
    float broad = MeadowPerlin(q*.069+21.4);
    float fine = MeadowPerlin(p*.218 + float2(broad,-broad)*1.25);
    float tone = saturate(.42 + .81*broad + .47*fine*detail);
    half3 green = lerp(half3(.116,.195,.035),half3(.32,.30,.035),tone);
    half3 sparse = lerp(half3(.215,.126,.29),half3(.395,.22,.37),tone);
    half3 roots = lerp(half3(.62,.285,.47),half3(.94,.52,.61),tone);
    // Keep the reef's silhouette soft once the actual stems have faded out.
    float warmth = lerp(.39,1.0,detail)*smoothstep(.02,.93,density);
    return lerp(green,lerp(sparse,roots,warmth),pink);
}

float MeadowTone(float2 p)
{
    float2 q = p * .25;
    float2 r = float2(.8*q.x-.6*q.y,.6*q.x+.8*q.y) * 2.13 + 17.3;
    float detail = .53*MeadowPerlin(q) + .31*MeadowPerlin(r) + .16*MeadowPerlin(q*4.61+8.7);
    return saturate(.36+detail*1.38);
}
half3 MeadowBase(float2 p)
{
    return lerp(half3(.116,.195,.035),half3(.32,.30,.035),MeadowTone(p));
}
half3 CompanionAlgaeBase(float2 p)
{
    return lerp(half3(.32,.215,.345),half3(.455,.29,.405),MeadowTone(p));
}
half3 CompanionAlgaeLit(float2 p, half rootLight)
{
    return CompanionAlgaeBase(p)*lerp(.99h,1.045h,saturate(rootLight));
}
#endif
