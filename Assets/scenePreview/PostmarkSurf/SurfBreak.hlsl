// Fold in material coordinates so the crest can pass above another part
// of the same surface. Each texel stores horizontal throw, rise, air and lip.
#include "BreakerSection.hlsl"
float4 _BoardPose, _BoardMotion;
float _RunoutClock;
struct SurfVaryings
{
    Varyings water;
    float4 wave : TEXCOORD6;
    float2 front : TEXCOORD7; // sheet q, breaker age
    float3 whitewater : TEXCOORD8; // roller, shore foam load, wash influence
};

// Centre of the spent roller, before the local bank and shoreline offsets.
float RollerTravel(float time)
{
    return -34.5+time*3.65+6.37;
}

// Project the seaward half of GoodWater's island ellipse into world
// metres. Round off the tangents before they turn back behind the island.
// x: nearest beach Z, y: local setback, z: influence across the bay.
float3 BeachArc(float x)
{
    float radius=max(.01,_IslandFootprint.w);
    float u=abs(AuthoredShoreXZ(float2(x,0)).x-_IslandFootprint.x)/radius;
    float scale=max(.01,_ShoreMapping.w);
    float rz=radius/max(.01,_IslandFootprint.z)/scale;
    float beach=_BeachOrigin.y+_ShoreMapping.y+_IslandFootprint.y/scale-rz;
    float side=saturate((u-.8)/.26);
    float arc=min(.8,u)+.13*side*(2-side);
    float bend=rz*(1-sqrt(1-arc*arc));
    return float3(beach,bend,(1-smoothstep(1.01,1.84,u))*_TerrainDrivenShore);
}

// Whitewater beyond the two headlands loses its energy in open water.
float BayShelter(float localX,float travelPastBeach)
{
    float u=abs(localX-_IslandFootprint.x)/max(.01,_IslandFootprint.w);
    return 1-_TerrainDrivenShore*smoothstep(.89,1.30,u)*smoothstep(-10.2,3,travelPastBeach);
}

// Hash the four lattice corners with integer operations. A floating
// hash can round the same shared corner to opposite sides of frac()
// when the compiler folds a neighbour offset into a multiply-add.
float RollerNoise(float2 p)
{
    int2 cell=(int2)floor(p);
    uint4 x=(uint)cell.x+uint4(0,1,0,1);
    uint4 y=(uint)cell.y+uint4(0,0,1,1);
    uint4 h=x*0x9e3779b9u+y*0x85ebca6bu+0x27d4eb2du;
    h=(h^(h>>16))*0x7feb352du;
    h=(h^(h>>15))*0x846ca68bu;
    float4 corners=(h>>8)*(1.0/16777216.0);
    float2 f=frac(p);
    f=f*f*(3-2*f);
    float2 row=lerp(corners.xz,corners.yw,f.x);
    return lerp(row.x,row.y,f.y);
}

// Steer the entire front after the barrel has closed. Foam parcels, the
// deformed mesh and the sand history all use the same arrival position.
float3 RollerFront(float x,float travel,float crest,float age,float3 arc)
{
    float spread=smoothstep(4.65,6.5,age);
    float z=crest+4.82+.40*spread+1.15*smoothstep(6.1,9.9,age);
    float bend=arc.z*smoothstep(7.1,10.2,age)*smoothstep(-15,-1,travel-arc.x);
    z+=bend*(arc.y-2.6+.70*(travel-z));
    float bank=RollerNoise(float2(.51*x,.39*z-.88*_SurfDrift));
    float chop=RollerNoise(float2(1.84*x+.37*bank,1.49*z-3.6*_SurfDrift));
    z+=spread*(.65*(bank-.5)+.18*(chop-.5));
    return float3(z,bank,chop);
}

float3 Runout(inout Varyings i,float2 section)
{
    float2 p=i.world.xz;
    float2 local=AuthoredShoreXZ(p);
    float coast=1-smoothstep(_IslandFootprint.y-5,_IslandFootprint.y+1,local.y);
    if(coast<=0 || abs(p.x)>=65 || p.y < -46)return 0;
    // Only one of the two crests, 45 metres apart, can occupy this patch.
    float previous=_RunoutClock>0 ? _RunoutClock : _RideClock+45.0/3.65;
    float d=p.y+34.5+.035*p.x-3.65*_RideClock;
    float time=d>22.5 ? previous : _RideClock;
    float delta=p.y+34.5+.035*p.x-3.65*time;
    // The long tail is confined to the shallow beach. Elsewhere only
    // the short rolling ridge itself needs a surface evaluation.
    [branch] if(delta < -17 || delta > 17 || (delta < -2 && local.y < -4))return 0;
    float crest=CrestZ(p.x,time);
    float age=BreakerAge(p.x,time*(TWO_PI*3.65/45),crest);
    // The profile age saturates near shore. Keep tracking the travelled
    // distance so the spent roller loses height independently of the tube.
    float distancePast=crest-BreakZ(p.x,time*(TWO_PI*3.65/45))-LipImpactAge;
    float strength=smoothstep(5.78,7.46,age)*(1-smoothstep(42,65,abs(p.x)));
    strength*=1-smoothstep(17,52,distancePast);
    if(age<=5.78)return 0;
    float3 arc=BeachArc(p.x);
    float travel=RollerTravel(time);
    float3 front=RollerFront(p.x,travel,crest,age,arc);
    float bank=front.y,chop=front.z;
    float behind=front.x-p.y;
    [branch] if(behind < -1.8 || behind > 20)return 0;
    float bed=SAMPLE_TEXTURE2D_LOD(_BeachHeight,sampler_BeachHeight,(local+float2(64,32))/128,0).r;
    float shoal=smoothstep(-1.55,.05,bed);
    float width=lerp(.78,1.34,smoothstep(6.1,9.9,age))*(.76+.48*bank)*(1-.34*shoal);
    float u=behind/width;
    strength*=coast*BayShelter(local.x,travel-arc.x)*(1-smoothstep(.36,.94,bed));
    strength*=lerp(smoothstep(7.8,9.5,section.x),1,smoothstep(5.78,7.46,section.y));

    // Convert the moving roller to a shallow rush up the sand. The
    // leading edge slows against the slope, then drains more gradually.
    float arrival=front.x-arc.x-arc.y;
    float beach=arc.z*coast*smoothstep(-2,-.68,bed)*(1-smoothstep(.63,1.15,bed));
    float active=beach*smoothstep(-1.6,.2,behind)*(1-smoothstep(13,19,behind));
    float rush=smoothstep(-1.95,3.1,arrival)*(1-smoothstep(3.1,12.6,arrival));
    float head=-.08+(.46+.36*_Runup)*rush+.08*(bank-.5)+.032*(chop-.5);
    i.world.y=lerp(i.world.y,_SeaLevel+head,active);
    float wash=active*(.98*rush+.95*(1-smoothstep(.5,5.6,behind)));
    float2 film=float2(saturate(wash),active);
    [branch] if(u<-.68 || u>2.1)return float3(0,film);

    // In the frame of the bore, creases travel from the back to the nose.
    float envelope=smoothstep(-.68,.12,u)*(1-smoothstep(.35,2.1,u));
    float phase=1.24*u+1.46*_SurfDrift+1.6*bank+.52*chop;
    float folds=RollerNoise(float2(1.17*p.x+.42*bank,phase));
    float cresting=smoothstep(.21,.85,folds);
    float core=1-smoothstep(.08,1.05,abs(u-.22));
    float thickness=envelope*(.19+.29*core+.52*cresting);
    float lift=thickness*(.48+.34*bank+.18*chop);
    float cover=envelope*(.59+.41*cresting);
    i.world.y+=strength*lift*(1-.82*shoal);
    return float3(strength*cover,film);
}

// Both the water and GoodWater's stranded-foam buffer see the same
// unthresholded load. The thin rim stays joined while deeper foam opens up.
float BeachFoam(float3 whitewater,float depth,float ambient)
{
    float wash=whitewater.y;
    float rim=1-smoothstep(.08,.26,depth);
    float lace=1-smoothstep(.30,1.63,depth);
    float film=wash*(.72*rim+.34*lace);
    float exposed=(1-smoothstep(.025,.30,whitewater.x))*(1-whitewater.z);
    return max(ambient*exposed,saturate(film));
}

float4 Section(float x,float restZ,out float2 front,out float weight)
{
    return SectionAt(x,restZ,_RideClock,_SurfDrift,front,weight);
}

// Secondary free swells refract across the outer shelf. Keep the ride
// corridor and the shallow shoreline entirely under their own solvers.
void Swell(inout Varyings i,float2 heading,float lengthM,float height,float phase,float fade)
{
    float k=TWO_PI/lengthM;
    float a=k*dot(i.rest,heading)-sqrt(9.81*k)*_SurfDrift+phase;
    float s,c;
    sincos(a,s,c);
    height*=fade;
    i.world.xz-=heading*(.48*height*s);
    i.world.y+=height*c;
    i.normal.xz+=heading*(height*k*s);
}

SurfVaryings Vert(Attributes input)
{
    SurfVaryings o;
    Varyings i=WaterVertex(input);
    float2 p=i.rest;
    float w;
    float4 s=Section(p.x,p.y,o.front,w);
    // Roll off before the expanding far grid undersamples the wind waves.
    float hold=max(w,smoothstep(.38,.61,w)*smoothstep(-11,-6,o.front.y)*(1-smoothstep(8.6,10,o.front.y)));
    float swell=smoothstep(26,67,length((p-float2(0,32))*float2(.8,1)))*(1-hold);
    swell*=1-smoothstep(76,128,max(abs(p.x),abs(p.y+9)));
    if(swell>.0001)
    {
        Swell(i,float2(.384,.923),23,.39,.9,swell);
        Swell(i,float2(-.805,.593),13,.17,1.7,swell);
        Swell(i,float2(.615,.789),6.7,.079,3.8,swell*(1-smoothstep(60,89,length(p))));
        i.normal=normalize(i.normal);
        i.positionCS=TransformWorldToHClip(i.world);
    }
    o.wave=float4(w,s.yzw);
    [branch] if (w>.00001)
    {
        float2 unused;float m;
        float2 dx=Section(p.x+.13,p.y,unused,m).xy-Section(p.x-.13,p.y,unused,m).xy;
        float2 dz=Section(p.x,p.y+.072,unused,m).xy-Section(p.x,p.y-.072,unused,m).xy;
        float3 n=normalize(cross(float3(0,dz.y,.144+dz.x),float3(.26,dx.y,dx.x)));
        i.normal=normalize(lerp(i.normal,n,hold));
        i.world.y=lerp(i.world.y,_SeaLevel,hold)+s.y;
        i.world.xz=lerp(i.world.xz,p,hold);
        i.world.z+=s.x;
        i.coast*=1-w;
    }
    o.whitewater=Runout(i,o.front);
    i.positionCS=TransformWorldToHClip(i.world);
    i.fog=ComputeFogFactor(i.positionCS.z);
    o.water=i;
    return o;
}

TEXTURE2D(_Whitewater); SAMPLER(sampler_Whitewater);
float4 Lace(float2 p)
{
    return SAMPLE_TEXTURE2D(_Whitewater,sampler_Whitewater,p);
}

// Broad facets follow the folded sheet so highlights can flow around
// the barrel without stretching across the gap below the lip.
float3 BarrelNormal(SurfVaryings surf,float3 macro,float3 normal)
{
    float q=surf.front.x;
    float influence=surf.wave.x*(1-smoothstep(8.5,16,abs(q)));
    float2 uv=float2(surf.water.rest.x,q);
    float2 wave=Lace(uv*float2(.031,.074)+float2(-.005,.021)*_SurfDrift).rg-.5;
    float2 swell=Lace(uv*float2(.069,.126)+wave*.08+float2(.013,-.047)*_SurfDrift).rg-.5;
    float3 tangent=SafeNormalize(float3(1,0,0)-macro*macro.x);
    float3 across=cross(tangent,macro);
    float2 slope=.18*wave+.092*swell;
    return SafeNormalize(lerp(normal,macro+tangent*slope.x+across*slope.y,influence*.94));
}

// Use broad colour planes over the turning sheet.
float3 BreakingWater(SurfVaryings surf,float3 lagoon,float3 n,float3 view,float3 sunDir,float3 specular,float3 reflection)
{
    Varyings i=surf.water;
    float q=surf.front.x, age=surf.front.y;
    float weight=surf.wave.x, rise=surf.wave.y, lip=surf.wave.w;
    float t=_SurfDrift;
    float2 p=float2(i.rest.x,q);
    float glass=smoothstep(-11,-3,age)*(1-smoothstep(5,10,age));
    float face=1-smoothstep(6.2,13.8,abs(q));
    float3 macro=normalize(i.normal);
    float side=saturate(.5+.5*dot(macro,sunDir));
    float high=smoothstep(-.6,4.1,rise);
    float hollow=smoothstep(2.5,4.4,q)*(1-smoothstep(5.5,7.6,q))*glass;
    float thin=saturate(lip*(1-smoothstep(1.24,3.2,abs(q-1.8))));
    float sunThrough=pow(saturate(dot(-view,sunDir)),3);
    float2 curl=Lace(float2(.013*p.x,.036*q)+float2(-.007,.016)*t).rg-.5;
    float turn=.44*sin(.74*p.x+.78*q-.75*t)+.83*curl.x+.26*sin(.39*p.x-1.27*q+.62*t);
    float2 arc=float2(p.x+.3*q+.31*t,q+turn);
    float2 warp=Lace(arc*float2(.04,.074)+float2(.001,.044)*t).rg-.5;
    float tide=FoamNoise(arc*float2(.22,.92)+float2(-.16,.37)*t+.45*warp);
    float foamBand=FoamNoise(arc*float2(.4,1.63)+float2(.19,-.56)*t+.92*warp);
    float wash=.76*tide+.24*foamBand;
    float facet=smoothstep(.475,.542,wash);
    float nv=saturate(abs(dot(n,view)));
    float graze=pow(1-nv,3);
    float3 ray=reflect(-view,n);
    float sky=smoothstep(.065,.18,ray.y+.23*curl.y);

    float light=saturate(.025+.55*high+.145*side+.18*thin+.13*sunThrough+.27*curl.y-.41*hollow);
    float3 body=lerp(float3(.002,.034,.106),float3(.001,.165,.34),smoothstep(.04,.82,light));
    body=lerp(body,float3(.004,.53,.61),smoothstep(.53,1.16,light+.17*facet));
    body*=.74+.21*facet+.25*wash;
    float3 mirror=lerp(float3(.033,.38,.54),float3(.39,.86,1),sky);
    mirror=lerp(mirror,clamp(reflection,0,1.2),.19);
    float shine=smoothstep(.38,.62,ray.y+.35*warp.y)*(.09+.17*high);
    body=lerp(body,mirror,saturate(.56*graze+shine));
    body+=float3(.04,.29,.29)*smoothstep(.63,.91,wash)*(.14+.38*thin+.37*high);
    body+=min(specular,.95)*.32;
    float3 color=lerp(lagoon,body,weight*face*lerp(.31,.99,glass));

    // The aerated skin wraps the nose into the underside of the curl.
    float tear=abs(q-LipTipQ+.10+.29*turn+.24*warp.y);
    float lobe=1-smoothstep(.17,.46,tear-.34*foamBand);
    float feather=thin*glass*smoothstep(.61,1.15,q)*(1-smoothstep(2.36,2.98,q));
    color=lerp(color,float3(.14,.75,.85),feather*.69*lobe);

    // Use the same folded surface coordinates as the rider. The wake
    // splits into scalloped strokes, losing the white caps before the cyan.
    float back=_BoardPose.x-i.world.x;
    float delta=(q-_BoardMotion.z)*1.39+back*(.035+.095*_BoardMotion.w);
    float tail=saturate(back*.23);
    float trail=smoothstep(.02,.64,back)*(1-smoothstep(1.7,4.65,back))
               *_BoardMotion.x*smoothstep(5,6.2,q);
    float4 churn=Lace(p*float2(.067,.153)+float2(-.088,.026)*t);
    float width=.19+.16*back+(.22+.61*tail)*(churn.r-.5);
    float distanceToRail=abs(abs(delta)-width);
    float core=1-smoothstep(.025,.20+.19*tail,distanceToRail);
    float pool=1-smoothstep(.08,.38+.30*tail,abs(delta));
    float shape=max(.62*pool,core)+.77*(churn.g-.5)-.45*tail-.22*churn.a;
    float fill=smoothstep(.05,.17,shape);
    float cap=smoothstep(.38,.48,shape+.15*(churn.r-.5));
    float3 wake=lerp(float3(.09,.63,.82),float3(.93,1.02,1.03),cap);
    return lerp(color,wake,trail*fill*(.63+.36*cap));
}
