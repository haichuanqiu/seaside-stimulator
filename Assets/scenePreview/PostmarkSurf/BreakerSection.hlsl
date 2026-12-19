#ifndef POSTMARK_BREAKER_SECTION
#define POSTMARK_BREAKER_SECTION
#include "Assets/scenePreview/new water/Shaders/GoodWaterFoamFilm.hlsl"
TEXTURE2D(_BreakSections); SAMPLER(sampler_BreakSections);
float _RideClock, _SurfDrift;

// Sheet coordinates in SurfWorkshop.Section: q=0 is the roof, q=2
// projects farthest forward, and the sheet returns under itself after 2.2.
static const float LipTipQ=2.0;
static const float LipImpactAge=4.55;
// Shared contact line on the receiving wave for foam, wash and launch.
static const float ImpactRimQ=10.52;

float LipOuterQ(float x,float t,float2 seed)
{
    return LipTipQ+.075+.16*(seed.x-.5)+.033*sin(2.42*t+.86*x+seed.y*3.2);
}

float LipUndersideQ(float x,float t,float2 seed)
{
    return LipTipQ+.21+.36*(seed.x-.5)+.065*sin(2.42*t+.86*x+seed.y*3.2);
}

float LipBreak(float age)
{
    return smoothstep(-4.35,-1.48,age)*(1-smoothstep(4.2,6.35,age));
}

// The same patch breaks into white water on the sheet, on the rolled
// edge, and in the spray. Keep long clear stretches between the bursts.
float CrestGust(float x, float t)
{
    float swell=FoamNoise(float2(.41*x-.32*t,.46*t+13.8));
    float tear=FoamNoise(float2(1.36*x-.96*t,.82*t+5.4));
    return smoothstep(.15,.82,.71*swell+.29*tear);
}

float LipLoad(float x,float t,float age,float gust)
{
    float curl=FoamNoise(float2(.78*x-.43*t,3.32+.67*t));
    return smoothstep(.23,.82,.54*gust+.46*curl+.26*smoothstep(.6,4.4,age));
}
float CrestZ(float x, float time)
{
    float phase=time*(TWO_PI*3.65/45);
    return -34.5+time*3.65+.84*sin(.115*x+phase)+.35*sin(.235*x-2*phase)-.035*x;
}

float BreakZ(float x,float phase)
{
    // Keep the peel monotone along the reef. Short ripples belong on the
    // surface, not in the timing of the entire four-metre cross section.
    return -20+.49*x+.98*sin(.14*x)+.32*sin(.27*x+phase);
}

float BreakerAge(float x,float phase,float crest)
{
    // Match SurfLine.Age. Slow the profile through pocket closure without
    // moving touchdown or blending the overlapping branches of the tube.
    float age=lerp(crest-BreakZ(x,phase),14,smoothstep(-2,8.4,crest));
    float shoulder=smoothstep(.5,LipImpactAge,age)*(1-smoothstep(8.9,16.5,age));
    return lerp(age,LipImpactAge,.54*shoulder);
}

// Both water vertices and free spray evaluate the sheet at a specified time.
// A droplet keeps the position at release even after the lip moves on.
float4 SectionAt(float x,float restZ,float time,float drift,out float2 front,out float weight)
{
    float phase=time*(TWO_PI*3.65/45);
    float raw=CrestZ(x,time);
    float q=45*(frac((restZ-raw)/45+.5)-.5);
    float crest=restZ-q;
    float age=BreakerAge(x,phase,crest);
    front=float2(q,age);
    float reef=(1-smoothstep(41,76,abs(x)))*smoothstep(-65,-36,crest);
    float zone=reef*(1-smoothstep(-2,17,crest));
    weight=zone*(1-smoothstep(16,22,abs(q)));
    float4 data=SAMPLE_TEXTURE2D_LOD(_BreakSections,sampler_BreakSections,saturate(float2(q/44+.5,(age+16)/34)),0);
    float fold=smoothstep(-11,-6,age)*(1-smoothstep(8.6,10,age));
    float flatten=fold*(1-smoothstep(.79,.99,zone));
    data.x*=lerp(zone,smoothstep(.5,.79,zone),fold);
    // Approach the same swell at the shared horizontal position. Leave
    // a little separation so the two folded faces don't become coplanar.
    float shoulderZ=q+.96*data.x;
    data.y=lerp(data.y,2.7*exp(-shoulderZ*shoulderZ/30.25),flatten);
    data.y*=zone*(1+.058*sin(.25*x+2*phase)+.016*sin(.48*x-3*phase));
    data.w*=zone*(1-flatten);
    // Displace the lip as a coherent strip. Keep the two sides of the
    // narrow falling sheet together, without shearing their cross section.
    float band=data.w*smoothstep(-3,-.5,age)*(1-smoothstep(3.8,5.6,age));
    float chop=sin(1.06*x-1.74*drift)+.19*sin(2.12*x+1.88*drift);
    float fringe=FoamNoise(float2(.65*x+.32*drift,.73*drift));
    float tooth=smoothstep(.65,1.93,q)*(1-smoothstep(2.4,3.56,q));
    float plunge=sin(.87*x-1.62*drift+.53*sin(.47*x+drift));
    data.y+=band*(.03*chop+.095*(fringe-.5)+tooth*(.073*plunge+.14*(fringe-.5)));
    data.x+=band*tooth*(.047*chop-.056*plunge);
    // Apply roller chop as a shear in *deformed* space. All branches
    // at the same horizontal position get the same vertical displacement.
    float rz=q+data.x;
    float turbulence=smoothstep(5.25,8.1,age)*(1-smoothstep(9.5,17,age))*zone;
    turbulence*=smoothstep(-3,3,rz)*(1-smoothstep(6,11,rz));
    float froth=FoamNoise(float2(x*.48,rz*.59-.64*drift));
    data.y+=turbulence*(.19*(froth-.36)+.026*chop);
    data.z*=reef*(1-smoothstep(7,19,crest))*lerp(smoothstep(.43,.86,zone),1,smoothstep(2,7,age));
    return data;
}


#endif
