#ifndef POSTMARK_CREST_VOLUME
#define POSTMARK_CREST_VOLUME

// A narrow shoulder grows into a thick rolling head, then empties into
// the impact sheets. Adjacent patches share the same broad undulations.
float FoamLoad(float x,float t,float age)
{
    float curl=smoothstep(-2.7,2.35,age)*(1-smoothstep(3.32,4.98,age));
    float bank=FoamNoise(float2(.29*x-.17*t,6.2+.34*t));
    float patchNoise=FoamNoise(float2(.76*x+.39*t,.56*t+1.87));
    float swell=smoothstep(.24,.79,.72*bank+.28*patchNoise);
    return saturate(.06+.27*swell+curl*(.51+.33*swell));
}

// A single rounded peak with zero velocity at birth and death. Skew
// shifts the peak slightly earlier without introducing a hold interval.
float ParcelEnvelope(float age,float skew)
{
    float u=age+skew*age*(1-age);
    float bell=4*u*(1-u);
    return bell*bell;
}

// Birth is always at the tip. Older foam lags in the folded surface's
// material coordinate, so it climbs back over the lip without lifting off.
float4 LipParcel(float id,float station,float cycle,float life,float time,
                 float gate,float curl,float rootQ,int lane,float elapsed,float buildup)
{
    float phase=frac(cycle);
    float generation=floor(cycle);
    float a=FoamHash(float2(id,generation+1.81));
    float b=FoamHash(float2(id+82.7,generation-4.32));
    float c=FoamHash(float2(generation,id+12.32));
    // Offset successive births along the rim, never out from the surface.
    // The offset stays fixed throughout each parcel's lifetime.
    float loose=1-curl;
    float patch=FoamNoise(float2(station*1.19,7.31));
    float birthIndex=4*generation-lane;
    float shift=frac(birthIndex*.381966+station*.73+(a-.5)*.34);
    float x=station+.35*(shift-.5)+.08*loose*(patch-.5);
    float crest=CrestZ(x,time);
    // Release a little before the next birth. Some parcels stay almost
    // attached while the slower ones trace the back of the folded sheet.
    float peak=.165+.085*a;
    float release=peak*(.78+.22*c);
    float trail=max(0,phase-release);
    trail*=smoothstep(0,.10,trail);
    // The same slip distribution feeds both the rim and the remnants.
    float slip=(1-saturate(_LipFollow))*lerp(1-b*b,.55+.45*b,buildup);
    // Reserve the parcel that will hit the pool for the leading edge.
    // Its age at contact stays constant from birth to retirement.
    float hitPhase=phase-elapsed/life;
    if(hitPhase>=.125 && hitPhase<.375)slip*=.16;
    float back=trail*slip*lerp(.07,1.34,curl)*(.87+.26*patch);
    // Spread continuously along the curl. As it closes, stop increasing
    // the separation between the older foam and the advancing waterline.
    float reach=back+(rootQ-LipTipQ)*smoothstep(.03,.36,back);
    float travel=back/(.55+back);
    reach=lerp(reach,travel*(1.15+.31*patch)*(1-.32*smoothstep(-.12,.50,elapsed)),buildup);
    float q=rootQ-reach;
    float2 front; float w;
    float2 skin=SectionAt(x,crest+q,time,_SurfDrift,front,w).xy;
    float3 pos=float3(x,_SeaLevel+skin.y,crest+q+skin.x);

    // Sample the load at birth for a stable size, but gate visibility by
    // the current fold. A parcel born before curling must not leave a gap.
    float birth=time-phase*life;
    float past=CrestZ(x,birth);
    past+=45*round((crest-past)/45);
    float birthAge=BreakerAge(x,birth*(TWO_PI*3.65/45),past);
    float load=FoamLoad(x,_SurfDrift-phase*life,birthAge);
    // Limit the peak before applying age. Compressing the whole curve
    // kept shrinking balls close to full size and hid their replacements.
    // Determine retention at birth. Only parcels that live through the
    // collision keep their bulk longer; dying ones never grow back.
    float retain=smoothstep(.04,.38,hitPhase)*(1-smoothstep(.61,.99+.14*c,hitPhase));
    float death=lerp(.64+.24*c+.05*curl,1,retain);
    float u=saturate((phase-peak)/(death-peak));
    float fade=lerp(u,u*u*u,retain);
    float size=smoothstep(0,peak,phase)*(1-smoothstep(0,1,fade));
    // Once the lip has landed, only the roller can supply new births.
    if(hitPhase<0)size=0;
    float variety=FoamHash(float2(id+46.7,generation-17.3));
    float cluster=smoothstep(.19,.82,patch);
    float scatter=lerp(.52,1.48,.54*cluster+.46*variety);
    float onset=(cluster-.5)*1.32+(variety-.5)*.84;
    float radius=(.36+.20*load+.09*c)*gate;
    radius*=lerp(1,scatter,loose)*smoothstep(-4.1,-1.35,front.y+onset);
    radius=MediumRadius(radius)*lerp(.85,1.10,variety)*size;
    return float4(pos,radius);
}

// All generations start on the same edge. Faster slip is less common,
// so the wake thins continuously instead of forming a second row.
float4 RollingParcel(float id,float cycle,float duration,float3 front,float radius,
                     float bunch,float lift,float slipRange)
{
    float generation=floor(cycle);
    float u=frac(cycle);
    float seed=FoamHash(float2(id,generation+18.7));
    float slip=FoamHash(float2(generation-3.1,id+2.4));
    float drift=slipRange*slip*slip;
    float lag=duration*u*(.055+drift);
    float trail=smoothstep(.52,1.72,drift);
    float density=1-.46*smoothstep(.44,4.45,lag);
    float r=MediumRadius(radius*ParcelEnvelope(u,.18+.22*seed-.66*trail)*(.91+.16*seed)*density);
    float3 p=front;
    p.x+=bunch+.095*(seed-.5);
    p.z-=lag;
    p.y+=r*(.19+.46*4*u*(1-u))-lift*smoothstep(.15,1.72,lag);
    return float4(p,r);
}

void RollLipBall(float id,float x,float time,float crest,float age,float elapsed,float radius,
                 out float4 first,out float4 second,out float4 core,out float3 center)
{
    float seed=FoamHash(float2(id,5.9));
    float t=max(0,elapsed);
    // Neighbours share the time of breakup and gather around irregular
    // centres. Thin patches empty first while dense groups retain volume.
    float cluster=FoamNoise(float2(x*.57,14.7));
    // Individual lobes turn over quickly. The breaker keeps feeding them
    // while it crosses the shelf, independent of the rider's set timer.
    float life=10.8+2.8*cluster;
    float endFade=1-smoothstep(life-2.4,life,t);
    float spent=smoothstep(.08,2.55,t);
    float keep=lerp(1.44,1.01+.22*cluster,spent);
    float duration=1.12+.37*FoamHash(float2(id,25.9));
    float cycle=t/duration;
    float bunch=.115*sin(2.81*x+3.7*cluster);
    float2 local; float bed;
    float z=BallFrontZ(x,time,crest,age,seed,cluster,local,bed);
    // Invert the horizontal displacement on the receiving branch only.
    float rest=lerp(crest+9.8,z,smoothstep(6.45,9.85,age));
    float2 coords; float w;
    float dx=Section(x,rest,coords,w).x;
    rest+=.82*(z-rest-dx);
    float2 h=Section(x,rest,coords,w).xy;
    Varyings water=(Varyings)0;
    // Runout samples in world space. Use the actual front here, not
    // the residual of the approximate inverse on the unfolding sheet.
    water.world=float3(x,_SeaLevel+h.y,z);
    [branch] if(w<.99)
    {
        float tide=WaterSurfaceAt(float3(x,_SeaLevel,rest)).world.y;
        water.world.y+=(tide-_SeaLevel)*(1-w);
    }
    float baseY=water.world.y;
    Runout(water,coords);
    float wet=smoothstep(.005,.21,water.world.y-_SeaLevel-bed);
    wet*=1-smoothstep(_IslandFootprint.y-5,_IslandFootprint.y+1,local.y);
    // Spend the remaining volume on the shore film as the water thins.
    // Sample the bottom at the bent front, including the wave's flanks.
    float volume=BayShelter(local.x,RollerTravel(time)-BeachArc(x).x)*(1-smoothstep(-1.22,-.10,bed));
    float size=radius*wet*endFade*keep*volume;
    center=water.world;
    float lift=center.y-baseY;
    float slipRange=2.23+.48*cluster;
    // Overlap births by roughly two thirds of a lifetime. Keep one
    // generation close to the leading edge while the others fall behind.
    first=RollingParcel(id,cycle+.34,duration,center,size,bunch,lift,slipRange);
    // Offset the renewal periods so both leading parcels cannot repeatedly
    // shrink and regrow together after the impact.
    float secondLife=duration*(1.19+.21*seed);
    second=RollingParcel(id+417,t/secondLife+.08+.10*seed,secondLife,center,size,-.65*bunch,lift,.53);
    float delay=.29+.08*seed;
    // Let the slower remnants outlive the front's renewal cycle.
    float tailLife=1.94+.42*cluster;
    float tailAge=max(0,t-duration*delay);
    core=RollingParcel(id+913,tailAge/tailLife+.11+.12*seed,tailLife,center,size,.47*bunch,lift,slipRange);
    // Let the broken front keep rolling. Drain the trailing parcels first,
    // varying their persistence across patches instead of thinning in sync.
    float drain=smoothstep(.15,1.65+.85*cluster,t);
    second.w*=lerp(1,.72+.23*cluster,drain);
    core.w*=lerp(1,.34+.44*cluster,drain);
    // Keep the parent through the first renewal even for slow cycles.
    float inherited=TouchdownRadius(radius*wet*volume,cluster)*(1-smoothstep(0,1.23,cycle));
    inherited*=1-.10*smoothstep(0,.16,-elapsed);
    float4 parent=float4(center+float3(0,.33*inherited,-.16*t),inherited);
    float turnover=smoothstep(.76,1.04,cycle);
    first=lerp(parent,first,turnover);
    center.z-=2.36*smoothstep(.1,2.4,t);
}

// Retire high remnants on the folded surface. Reuse their slots at the
// pool only at zero radius, so an old centre never dives into the roller.
float4 RenewAtSurface(float4 oldFoam,float4 rolling,float elapsed,float3 window)
{
    oldFoam.w*=1-smoothstep(window.x,window.y,elapsed);
    rolling.w*=smoothstep(window.y,window.z,elapsed);
    return elapsed<window.y ? oldFoam : rolling;
}

// Limit separation across the fold while keeping along-crest jitter.
// A soft knee avoids snapping to a fixed spacing. Keep the constraint
// through retirement so a shrinking parcel cannot jump back up the face.
float4 OverlapFoam(float4 lower,float4 upper,float weight)
{
    float2 gap=upper.yz-lower.yz;
    float span=.82*(lower.w+max(.14,upper.w))+.025;
    float distanceYZ=length(gap);
    float excess=max(0,distanceYZ-span+.08);
    float pull=excess*excess/(excess+.08);
    upper.yz-=gap*(weight*pull/max(.001,distanceYZ));
    return upper;
}

void LipGroup(float id,float spacing,float time,out float4 first,out float4 second,
              out float4 third,out float4 fourth,out float3 lip)
{
    float x=id*spacing;
    float crest=CrestZ(x,time);
    float elapsed=time-ImpactTime(x);
    float2 front; float w;
    float q=LipTipQ-.19;
    float2 h=SectionAt(x,crest+q,time,_SurfDrift,front,w).xy;
    lip=float3(x,_SeaLevel+h.y,crest+q+h.x);
    // One continuous width envelope for the entire front, independent
    // of individual parcel lifetimes. A narrow rim grows into the fold.
    float curl=smoothstep(-2.6,LipImpactAge,front.y);
    float gate=smoothstep(.62,.97,w);
    float buildup=smoothstep(-1.30,-.08,elapsed);
    float band=lerp(.24,.78,curl)+.36*buildup;
    first=second=third=fourth=float4(lip,0);
    [branch] if(elapsed<.64)
    {
        float2 root=FoamRoot(front.y);
        float lifetime=1.32+.34*FoamHash(float2(id,8.51));
        float offset=FoamHash(float2(id,32.46));
        float cycle=_SurfDrift/lifetime+offset;
        // Order the four existing parcels by their phase at impact, not
        // their current age. The one aged [1/8,3/8) is still on the rim.
        float hitCycle=(_SurfDrift-elapsed)/lifetime+offset;
        int atRim=(int)floor(4*frac(hitCycle-.125));
        [loop] for(int lane=0;lane<4;lane++)
        {
            float4 ball=LipParcel(id+300*lane,x,cycle+lane*.25,lifetime,time,
                                  gate*band*root.y,curl,root.x,lane,elapsed,buildup);
            int rank=(atRim+lane)&3;
            if(rank==0)first=ball;
            else if(rank==3)second=ball;
            else if(rank==2)third=ball;
            else fourth=ball;
        }
    }
    [branch] if(elapsed>-.16)
    {
        float hit=CrestZ(x,time-elapsed);
        float zone=(1-smoothstep(41,76,abs(x)))*smoothstep(-65,-36,hit)*(1-smoothstep(-2,17,hit));
        float born=smoothstep(.62,.97,zone);
        float4 a,b,core;
        float3 anchor;
        RollLipBall(id,x,time,crest,front.y,elapsed,LipBaseRadius(id)*born,a,b,core,anchor);
        float ride=LipLanding(elapsed);
        lip=lerp(lip,anchor,ride);
        first=lerp(first,a,ride);
        second=RenewAtSurface(second,b,elapsed,float3(-.16,-.055,.18));
        fourth.w*=1-smoothstep(.17,.64,elapsed);
        fourth=OverlapFoam(first,fourth,smoothstep(-.16,-.035,elapsed));
        third=RenewAtSurface(third,core,elapsed,float3(.16,.41,.73));
    }
    // The older pair already exists before the final rim parcel is born.
    // Stop coupling once the slot is reused by the rolling whitewater.
    if(elapsed>-.40 && elapsed<.41)
    {
        third=OverlapFoam(fourth,third,smoothstep(-.40,-.12,elapsed));
    }
}

void CrestHull(float3 source,float2 corner,float4 seed,inout Output o)
{
    float id=seed.x, spacing=seed.y;
    float x=id*spacing;
    // The water repeats every 45 m, including the incoming curl visible
    // offshore before the ride clock wraps. Reuse the second hull at each
    // station once the previous runout is gone and before the next curl.
    const float period=45.0/3.65;
    float impact=ImpactTime(x);
    float time=_RideClock;
    if(seed.z>.5)
        time+=time-impact>.5*period ? -period : period;
    float crest=CrestZ(x,time);
    float phase=time*(TWO_PI*3.65/45);
    float age=BreakerAge(x,phase,crest);
    float3 center=0;
    float dt=time-impact;
    if(age < -6 || dt>14 || (dt<0 && age>6.6) || spacing<=0 || crest>68)return;
    bool rolling=dt>1.18;
    // Medium lobes only reach the adjacent slab. Use the freed slots for
    // one more shoulder per station without increasing the tracing budget.
    [loop] for(int j=-1;j<=1;j++)
    {
        float4 mainBall,bud,bead,shoulder;
        float3 anchor;
        LipGroup(id+j,spacing,time,mainBall,bud,bead,shoulder,anchor);
        if(j==-1){o.ball1=mainBall;o.bud1=bud;o.bead0=bead;o.curl1=shoulder;}
        else if(j==0){o.ball2=mainBall;o.bud2=bud;o.tint=bead;o.curl2=shoulder;center=anchor;}
        else {o.ball3=mainBall;o.bud3=bud;o.bead2=bead;o.curl3=shoulder;}
    }
    float maxRadius=max(max(o.ball1.w,o.ball2.w),o.ball3.w);
    maxRadius=max(maxRadius,max(o.bud1.w,max(o.bud2.w,o.bud3.w)));
    maxRadius=max(maxRadius,max(o.bead0.w,max(o.tint.w,o.bead2.w)));
    maxRadius=max(maxRadius,max(o.curl1.w,max(o.curl2.w,o.curl3.w)));
    [branch] if(maxRadius<.009)return;

    // Slight overlap at the proxy boundaries avoids a subpixel gap for
    // grazing views. The depth test resolves duplicate surface samples.
    float3 local=float3(corner,source.z);
    float3 extent=float3(spacing*.5+.024,rolling ? float2(1.12,4.12) : float2(2.47,2.35));
    float invZ=rcp(FoamBandWidth(dt));
    o.ball1.z*=invZ; o.ball2.z*=invZ; o.ball3.z*=invZ;
    o.bud1.z*=invZ; o.bud2.z*=invZ; o.bud3.z*=invZ;
    o.curl1.z*=invZ; o.curl2.z*=invZ; o.curl3.z*=invZ;
    o.bead0.z*=invZ; o.tint.z*=invZ; o.bead2.z*=invZ;
    o.state=float4(center+local*extent,(rolling ? 3 : 2)+.45*invZ);
    o.clip=TransformWorldToHClip(o.state.xyz);
    o.uv=float4(local,extent.x);
}

// Polynomial smooth union. The gradient of the smoothed distance is the
// same weighted blend of the two gradients, including at the saddle.
float4 FoamUnion(float4 field,float3 p,float4 ball,float k)
{
    float3 v=p-ball.xyz;
    float len=max(length(v),.00001);
    // Do not let a vanishing sphere leave a permanent tiny bridge.
    k*=clamp(4.5*ball.w,.001,1);
    float d=len-ball.w+max(0,.009-ball.w);
    float h=saturate(.5+.5*(field.w-d)/k);
    return float4(lerp(field.xyz,v/len,h),lerp(field.w,d,h)-k*h*(1-h));
}

float4 LipField(float3 p,Output i)
{
    float4 f=float4(0,0,0,100);
    float blend=i.state.w>=3 ? .16 : .112;
    f=FoamUnion(f,p,i.ball1,blend);
    f=FoamUnion(f,p,i.ball2,blend);
    f=FoamUnion(f,p,i.ball3,blend);
    f=FoamUnion(f,p,i.bud1,blend);
    f=FoamUnion(f,p,i.bud2,blend);
    f=FoamUnion(f,p,i.bud3,blend);
    [branch] if(max(i.bead0.w,max(i.tint.w,i.bead2.w))>.001)
    {
        f=FoamUnion(f,p,i.bead0,blend);
        f=FoamUnion(f,p,i.tint,blend);
        f=FoamUnion(f,p,i.bead2,blend);
    }
    [branch] if(max(i.curl1.w,max(i.curl2.w,i.curl3.w))>.001)
    {
        f=FoamUnion(f,p,i.curl1,blend);
        f=FoamUnion(f,p,i.curl2,blend);
        f=FoamUnion(f,p,i.curl3,blend);
    }
    return f;
}

half4 CrestVolume(Output i,out float depth)
{
    float3 ray=SafeNormalize(lerp(i.state.xyz-_WorldSpaceCameraPos,-UNITY_MATRIX_V[2].xyz,unity_OrthoParams.w));
    float3 local=i.uv.xyz;
    float3 face=step(.9998,abs(local))*local;
    clip(-dot(face,ray)-.00001);
    float3 extent=float3(i.uv.w,i.state.w>=3 ? float2(1.12,4.12) : float2(2.47,2.35));
    float3 farT=(1-sign(ray)*local)*extent/max(abs(ray),.000001);
    float limit=min(farT.x,min(farT.y,farT.z));
    float t=0;
    float3 scale=float3(1,1,frac(i.state.w)/.45);
    float3 origin=i.state.xyz*scale;
    float3 direction=ray*scale;
    float stepScale=rcp(length(direction));
    // A nearly tangent ray can spend the entire budget approaching a
    // curved edge. Bound the convergence tolerance by the pixel footprint.
    float eyeDepth=lerp(abs(TransformWorldToView(i.state.xyz).z),1.0,unity_OrthoParams.w);
    float pixel=2*eyeDepth/max(1.0,abs(UNITY_MATRIX_P._m11)*_ScaledScreenParams.y);
    float eps=clamp(.68*pixel,.0015,.009);
    float4 field=LipField(origin,i);
    // Overlapping slabs have different neighbour sets and widths. Keep
    // an inside entry as coverage: the preceding surface wins the depth
    // test where it exists, including at a grazing silhouette.
    [loop] for(int j=0;j<17;j++)
    {
        if(field.w<=eps || t>limit)break;
        t+=field.w*stepScale;
        field=LipField(origin+t*direction,i);
    }
    clip(min(eps+.0005-field.w,limit+eps-t));
    float4 hit=TransformWorldToHClip(i.state.xyz+t*ray);
    depth=hit.z/hit.w;
    float3 n=SafeNormalize(field.xyz*scale);
    float3 sun=SafeNormalize(_MainLightPosition.xyz+float3(-.23,.84,.22));
    float key=.64*n.y+.36*dot(n,sun);
    float3 color=lerp(float3(.31,.68,.83),float3(.69,.91,.975),smoothstep(-.65,-.37,key));
    color=lerp(color,float3(.96,1.02,1.04),smoothstep(-.16,-.045,key));
    color=lerp(color,float3(1.02,1.06,1.04),smoothstep(.43,.64,key));
    return half4(color,1);
}
#endif
