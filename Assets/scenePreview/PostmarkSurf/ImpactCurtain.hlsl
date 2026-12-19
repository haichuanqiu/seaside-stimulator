#ifndef POSTMARK_IMPACT_CURTAIN
#define POSTMARK_IMPACT_CURTAIN

// Reference time for the water sheet. Foam can touch down earlier.
float ImpactTime(float x)
{
    float t=(BreakZ(x,0)+LipImpactAge+34.5)/3.65;
    [unroll] for(int k=0;k<3;k++)
        t+=(BreakZ(x,t*(TWO_PI*3.65/45))+LipImpactAge-CrestZ(x,t))/3.65;
    // The shore blend in BreakerAge advances the collapse. Solve the
    // same profile age here so the lip and its roller share one clock.
    [branch] if(CrestZ(x,t)>-2)
    {
        float lo=(30.5+.035*x)/3.65;
        float hi=min(t,(40.5+.035*x)/3.65);
        [loop] for(int j=0;j<8;j++)
        {
            float mid=.5*(lo+hi);
            float age=BreakerAge(x,mid*(TWO_PI*3.65/45),CrestZ(x,mid));
            if(age<LipImpactAge)lo=mid;else hi=mid;
        }
        t=.5*(lo+hi);
    }
    return t;
}

// Foam and spray share the same rim-to-pool motion.
float LipLanding(float elapsed)
{
    return smoothstep(-.16,.16,elapsed);
}

float LipBaseRadius(float id)
{
    return .32+.12*FoamHash(float2(id,5.9));
}

// Shared cross-wave scale for the volume and the spray at its waterline.
float FoamBandWidth(float secondsFromImpact)
{
    return lerp(.86,1.16,smoothstep(-2.45,-1.4,secondsFromImpact));
}

// The spray clears the same rounded leading edge as the visible foam.
float MediumRadius(float r)
{
    float excess=max(0,r-.27);
    return min(r,.27)+.17*excess/(.17+excess);
}

float TouchdownRadius(float radius,float cluster)
{
    return MediumRadius(radius*(1.94+.18*cluster));
}

// LipTipQ is the furthest throw. The lower rim lies on the return
// branch. Fit the trough of the baked profile, bounded to the lip so an
// open shoulder never picks up the distant pool. Evaluate once per station.
float2 FoamRoot(float age)
{
    const float mid=LipTipQ+.26;
    const float stepQ=.18;
    float2 uv=float2(mid/44+.5,(age+16)/34);
    float2 du=float2(stepQ/44,0);
    float left=SAMPLE_TEXTURE2D_LOD(_BreakSections,sampler_BreakSections,uv-du,0).y;
    float center=SAMPLE_TEXTURE2D_LOD(_BreakSections,sampler_BreakSections,uv,0).y;
    float right=SAMPLE_TEXTURE2D_LOD(_BreakSections,sampler_BreakSections,uv+du,0).y;
    float curvature=max(.0001,left+right-2*center);
    float q=mid+stepQ*clamp(.5*(left-right)/curvature,-.45,1);
    // A still-descending shoulder has no lower edge to carry foam yet.
    float formed=smoothstep(-.018,.013,right-center);
    return float2(q,formed);
}

float4 FallingHead(float x,float crest,float time,float drift,float radius,float elapsed)
{
    float q=FoamRoot(BreakerAge(x,time*(TWO_PI*3.65/45),crest)).x;
    float2 front; float w;
    float2 tip=SectionAt(x,crest+q,time,drift,front,w).xy;
    float r=MediumRadius(radius*(1.32+.62*smoothstep(-.43,0,elapsed)));
    return float4(x,_SeaLevel+tip.y,crest+q+tip.x,r);
}

// Estimate the merged shoulder at release, using the same size distribution
// as the parent balls. Interpolate across stations so a sheet stays continuous.
float FoamShoulder(float x)
{
    float id=floor(x/.44);
    float f=frac(x/.44);
    float cluster=FoamNoise(float2(x*.57,14.7));
    float left=LipBaseRadius(id);
    float right=LipBaseRadius(id+1);
    float mean=.25*(LipBaseRadius(id-1)+left+right+LipBaseRadius(id+2));
    float r=TouchdownRadius(lerp(mean,lerp(left,right,f),.55),cluster);
    // The smooth union adds up to k/4 at the seam.
    return r+.028;
}

// Shared with RollLipBall. The impact crown follows the inherited lobe.
float BallFrontZ(float x,float time,float crest,float age,float seed,float cluster,out float2 local,out float bed)
{
    float z=RollerFront(x,RollerTravel(time),crest,age,BeachArc(x)).x;
    z+=.12*(seed-.5)+.26*(cluster-.5);
    local=AuthoredShoreXZ(float2(x,z));
    bed=SAMPLE_TEXTURE2D_LOD(_BeachHeight,sampler_BeachHeight,(local+float2(64,32))/128,0).r;
    return z;
}

float ContactZ(float x,float time)
{
    float crest=CrestZ(x,time);
    float age=BreakerAge(x,time*(TWO_PI*3.65/45),crest);
    float2 local; float bed;
    return BallFrontZ(x,time,crest,age,FoamHash(float2(round(x/.44),5.9)),
                      FoamNoise(float2(x*.57,14.7)),local,bed)
           -.16*max(0,time-ImpactTime(x));
}

// Invert displacement on the pool side only, never up the barrel wall.
float3 ContactSurface(float x,float target,float time,float drift,out float2 front,out float w)
{
    float crest=CrestZ(x,time);
    float rest=crest+9.8;
    [loop] for(int n=0;n<2;n++)
    {
        float dx=SectionAt(x,rest,time,drift,front,w).x;
        rest=clamp(rest+.78*(target-rest-dx),crest+8.05,crest+13.5);
    }
    float2 h=SectionAt(x,rest,time,drift,front,w).xy;
    return float3(x,_SeaLevel+h.y,rest+h.x);
}

// Bracket the first contact of the growing lower hemisphere with the pool.
// Only run the section lookup for stations in the active splash interval.
float FoamHit(float x,float refTime,float now)
{
    float lo=-.43,hi=0;
    float radius=LipBaseRadius(round(x/.44));
    float parent=TouchdownRadius(radius,FoamNoise(float2(x*.57,14.7)));
    [loop] for(int k=0;k<5;k++)
    {
        float e=.5*(lo+hi);
        float t=refTime+e,drift=_SurfDrift+(t-now);
        float crest=CrestZ(x,t);
        float2 front; float w;
        float4 head=FallingHead(x,crest,t,drift,radius,e);
        float ride=LipLanding(e);
        float z=lerp(head.z,crest+4.82,ride);
        float pool=ContactSurface(x,z,t,drift,front,w).y;
        // Match LipGroup's handoff to the rolling parent, whose centre
        // sits 0.33 radii above the pool. Ignore isolated fading specks.
        float gap=lerp(head.y-head.w-pool,
                       -.67*parent*(1-.10*smoothstep(0,.16,-e)),ride);
        if(gap>0)lo=e;else hi=e;
    }
    return refTime+hi;
}

float SplashCenterZ(float x,float birth,float drift)
{
    float e=birth-ImpactTime(x);
    float crest=CrestZ(x,birth);
    float4 head=FallingHead(x,crest,birth,drift,LipBaseRadius(round(x/.44)),e);
    return lerp(head.z,ContactZ(x,birth),LipLanding(e));
}

void CurtainVertex(float3 source,float side,float4 seed,inout Output o)
{
    float station=source.x,u=source.z,layer=source.y-10;
    station=.44*round(station/.44);
    float refTime=ImpactTime(station);
    float period=45.0/3.65;
    float time=_RideClock-period*round((_RideClock-refTime)/period);
    [branch] if(time<refTime-.43 || time>refTime+.92)return;
    float launch=FoamHit(station,refTime,time);
    float elapsed=time-launch;

    float duration=layer==0 ? .79+.09*seed.y : .72+.15*seed.y;
    float age=elapsed/duration;
    [branch] if(age<=0 || age>=1)return;

    // Test the actual folded section, including the shore fade in BreakerAge.
    float crest=CrestZ(station,time);
    float2 front; float w;
    SectionAt(station,crest+LipTipQ,time,_SurfDrift,front,w);
    float gate=smoothstep(.78,.98,w)*smoothstep(3.68,4.47,front.y)
              *(1-smoothstep(4.98,5.94,front.y))*smoothstep(0,.095,age);
    [branch] if(gate<=0)return;

    float variation=FoamNoise(float2(side*2.5+11.4*seed.x,layer+8.2*seed.w));
    float3 p;
    if(layer==0)
    {
        // Expand in world XZ so the displaced wave cannot pinch the ring.
        float radius=(1.63+.52*seed.y)*(.08+.92*age*(2-age));
        float x=station+side*radius;
        float targetZ=ContactZ(station,time)+(2*u-1)*radius;
        p=ContactSurface(x,targetZ,time,_SurfDrift,front,w);
        p.y+=.075;
        gate*=smoothstep(-.22,.12,2*u-1)*.86*(1-smoothstep(.44,.98,age));
    }
    else
    {
        // The strike advances along +X while each row leaves the water.
        // Feed the sheet from that moving point, then give it free flight.
        float flight=max(0,elapsed-(1-u)*.355);
        float birth=time-flight;
        float peel=clamp(2.64/max(.16,ImpactTime(station+1.32)-ImpactTime(station-1.32)),4,10);
        float bx=station+peel*(elapsed-flight);
        float sn,cs;
        // Overlap three sectors around the same centre at the waterline.
        // Only the free tips splay independently, leaving no fixed open side.
        float phase=TWO_PI*FoamHash(float2(round(station/.44),21.7));
        float angle=phase+(layer-1)*(TWO_PI/3)+side*1.26;
        sincos(angle,sn,cs);
        float centerZ=SplashCenterZ(bx,birth,_SurfDrift-flight);
        // Clear the continuous foam bank, not just the centre sphere.
        // The base stays partly inside the fringe; the tips clear it in flight.
        float shoulder=FoamShoulder(bx)*smoothstep(.78,.98,w);
        float2 foot=float2(bx,centerZ)+float2(cs,sn*FoamBandWidth(birth-refTime))*shoulder*.98;
        float3 root=ContactSurface(foot.x,foot.y,birth,_SurfDrift-flight,front,w);
        float scallop=FoamNoise(float2(5.6*side+seed.x*19,seed.w*11));
        float span=.46+.105*seed.y-.06*side*side+.18*(scallop-.48);
        float twist=(seed.z-.5)*.72+.18*(variation-.5);
        float2 radial=float2(cs,sn)+float2(-sn,cs)*twist;
        float2 speed=float2(peel*.96,3.65)+radial*(1.85+1.2*seed.x);
        p=root+float3(0,.015,0);
        p.xz+=speed*flight;
        p.y+=10.6*flight*(span-flight);
        gate*=smoothstep(0,.036,flight)*(1-smoothstep(span-.14,span-.038,flight));
        gate*=1-smoothstep(.84,1,abs(side));
    }
    o.clip=TransformWorldToHClip(p);
    o.uv=float4(side,u,age,variation);
    o.state=float4(layer,0,0,-2);
    o.tint=half4(seed.xyz,gate*w*smoothstep(.44,1.45,o.clip.w)*(1-smoothstep(70,115,o.clip.w)));
}

half4 CurtainColor(Output i)
{
    float side=i.uv.x,u=i.uv.y,age=i.uv.z;
    float layer=round(i.state.x);
    float phase=i.tint.x*12.7+.53*layer;
    // The base of each fan feeds the surface pool as the sheet lifts.
    float release=smoothstep(.18,.71,age+.052*(i.uv.w-.5));
    if(layer>0)release=smoothstep(.38,.85,age);
    float noise=FoamNoise(float2(3.67*side+phase,2.35*u-.65*age+4.9*i.tint.y));
    float fill;
    float3 col;
    if(layer==0)
    {
        float r=length(float2(side,2*u-1))+.115*(noise-.5)+.065*(i.uv.w-.5);
        float rim=.73+.17*age;
        float gap=abs(r-rim);
        float border=1-smoothstep(.006,.047,gap);
        float holes=smoothstep(.37,.6,noise+.18*sin(7*side+phase));
        // The floating balls supply the foam. Keep only faint ripple arcs.
        fill=border*holes*.42;
        col=lerp(float3(.085,.66,.88),float3(.89,1.02,1.02),max(border,smoothstep(.52,.68,noise)));
    }
    else
    {
        float torn=FoamNoise(float2(side*8.53+phase+.43*u,3.96*u-age*.93));
        float tongues=FoamNoise(float2(6.4*side+phase+.23*u,phase+.45*u));
        float lip=.43+.59*smoothstep(.25,.76,tongues);
        float margin=lip-u-.12*(noise-.48)-.08*(torn-.49)-.14*side*side;
        float rim=1-smoothstep(.018,.149,margin+.13*(torn-.5));
        float light=smoothstep(.28,.55,u+.25*noise-.19*i.uv.w);
        fill=smoothstep(.0,.062,margin)*smoothstep(.018,.16,u);
        // A rising, scalloped cut opens holes at the foot, leaving short
        // connecting strands. The rim follows its own ballistic lifetime.
        float drain=smoothstep(.59,.97,age+.095*(i.uv.w-.5));
        float cells=FoamNoise(float2(13.38*side+phase+noise,7.7*u-1.04*age));
        float channels=FoamNoise(float2(5.8*side+phase+.4*noise,1.5*u-.74*age));
        float cut=release*(.55+.47*(channels-.5)+.31*(torn-.5))+.35*drain;
        float neck=u-cut+(.21*(cells-.5)+.14*(noise-.5))*release;
        float edgeWidth=clamp(fwidth(neck),.021,.09);
        fill*=smoothstep(-edgeWidth,edgeWidth,neck);
        float breakup=.32*noise+.42*torn+.26*cells;
        fill*=smoothstep(-.08,.095,breakup-(.21+.53*drain)*release);
        fill*=1-.38*drain;
        rim=max(rim,release*(1-smoothstep(.015,.09,neck)));
        // Open gaps between tongues but retain a common foot.
        float fingers=.62*channels+.26*torn+.12*cells;
        fill*=smoothstep(.13,.29,fingers-.33*u-.095*release+.24*(1-smoothstep(.15,.45,u)));
        col=lerp(float3(.045,.55,.81),float3(.39,.91,1),light);
        col=lerp(col,float3(.95,1.04,1.06),max(rim,smoothstep(.56,.72,noise+.19*u)));
    }
    float opacity=saturate(fill*i.tint.a*_RollerDensity);
    // Shed the spent tips before their transparent faces can hide other jets.
    if(layer>0)opacity=smoothstep(.14,.72,opacity);
    clip(opacity-.025);
    return half4(col*opacity,opacity);
}
#endif
