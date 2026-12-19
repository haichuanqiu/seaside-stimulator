#ifndef POSTMARK_CREST_MIST
#define POSTMARK_CREST_MIST

// Approximate the top branch of the current wave. The water writes depth
// after the camera depth texture is copied, so fade inside the volume too.
float MistWaterY(float x,float z,float crest,float tip)
{
    float2 front; float unused;
    float behind=max(0,tip-(z-crest));
    float q=LipTipQ-.55*sqrt(behind)-.48*behind;
    float offset=SectionAt(x,crest+q,_RideClock,_SurfDrift,front,unused).x;
    q=clamp(q+.75*(z-crest-q-offset),-12,LipTipQ);
    return _SeaLevel+SectionAt(x,crest+q,_RideClock,_SurfDrift,front,unused).y;
}

// Reconstruct a patch of the shedding edge from the two surf clocks for pause,
// scrubbing and wavelength wrap without a persistent particle buffer.
struct MistSample
{
    float3 p;
    float supply;
};

MistSample MistAt(float station,float2 seed,float age,bool haze)
{
    float time=_RideClock-age;
    float released=_SurfDrift-age;
    float gust=FoamNoise(float2(.38*station-.21*released,.52*released+13.8));
    float comb=FoamNoise(float2(1.05*station+.46*gust,.91*released+.23*station));
    float sweep=FoamNoise(float2(.53*station+.34*released,.97*released-4.77));
    float x=station+.61*(gust-.5)+.25*(sweep-.5);
    float phase=time*(TWO_PI*3.65/45);
    float crest=CrestZ(x,time);
    crest+=45*round((BreakZ(x,phase)+1-crest)/45);
    float2 coords; float w;
    float2 lip=SectionAt(x,crest+LipTipQ,time,released,coords,w).xy;
    float roof=SectionAt(x,crest,time,released,coords,w).y;
    float shedding=smoothstep(-4.6,-1.45,coords.y)*(1-smoothstep(3.72,6.48,coords.y));
    float strength=smoothstep(.22,.76,.52*gust+.35*comb+.13*sweep);
    float wind=saturate(_Wind/6);
    MistSample s;
    s.supply=shedding*w*(haze ? .47+.59*strength : .16+.96*strength)*(.42+.95*wind);

    // Linear drag relative to horizontally still air, plus gravity.
    // V0 * carry is forward and bounded, gravity integrates to -g*tau*lag.
    // Wind controls tearing, deflection and spreading, not a scrolling UV.
    float tau=haze ? .019+.015*seed.x : .052+.056*seed.x;
    float carry=tau*(1-exp(-age/tau));
    float lag=max(0,age-carry);
    // Partial time derivative of CrestZ at the release station.
    float speed=3.65+(TWO_PI*3.65/45)*(.84*cos(.115*x+phase)-.70*cos(.235*x-2*phase));
    float z=crest+LipTipQ+lip.x+.15+speed*carry;
    float settle=9.81*tau*lag;

    // Approximate deflection of the entrained air around the curved lip.
    // Slip grows quadratically at release. The square-root leading edge
    // turns over smoothly and levels off once the crest has passed.
    float slip=speed*lag;
    float bend=sqrt(saturate(1-exp(-slip/(1.27-.41*wind+.28*seed.y))));
    float loft=(.20+.73*gust+.58*seed.y)*(.57+.76*wind);
    if(haze)loft+=.27*comb+.68*(seed.y-.5);
    // The outer sheath detaches over a range of heights on the turning
    // front. The youngest drops still follow the falling water.
    float edge=lip.y+.1+(.03+.16*seed.x)*max(0,roof-lip.y);
    float y=lerp(edge,roof+loft,bend*(.71+.29*smoothstep(0,.37,age)))-settle;
    // Neighbouring paths turn together around the same spatial eddies.
    float lateral=.28*sin(.96*x+1.12*y-.21*z)+.12*sin(1.62*x-.91*y+.32*z);
    lateral+=.36*(sweep-.5)*bend;
    s.p=float3(x+lateral*bend,_SeaLevel+y,z);
    return s;
}

// Age determines where spray was shed. Its long axis follows two points
// of the same crest at that release time, independent of the flight path.
void MistHull(float3 source,float2 xy,float4 seed,inout Output o)
{
    bool haze=source.y==14;
    // Stagger the history samples along and across the crest. Neither
    // station spacing nor interval boundaries should show through.
    float cell=frac(9.88854*seed.z+seed.y*7.27+seed.x);
    float station=source.x+(cell-.5)*(haze ? 1.14 : .68);
    float gate=(1-smoothstep(41,55,abs(station)))*_Density;
    [branch] if(gate<.002)return;
    float lifetime=haze ? 1.92+.61*seed.y : .99+.29*seed.y;
    // Advance each parcel's age, not its emission point. As time and age
    // advance together, MistAt sees a constant release time. Recycle
    // only after extinction and phase-offset the whole bank per station.
    float u=frac(_SurfDrift/lifetime+seed.z+seed.x+.19*seed.y);
    float age=lifetime*u;
    float time=_RideClock-age;
    float phase=time*(TWO_PI*3.65/45);
    float crest=CrestZ(station,time);
    crest+=45*round((BreakZ(station,phase)+1-crest)/45);
    float stage=BreakerAge(station,phase,crest);
    [branch] if(stage < -7 || stage>9 || crest>10 || crest < -65)return;

    float halfSpan=haze ? 1.45 : .89;
    MistSample a=MistAt(station-halfSpan,seed.xy,age,haze);
    MistSample b=MistAt(station+halfSpan,seed.xy,age,haze);
    float supply=(a.supply+b.supply)*.5;
    float3 center=(a.p+b.p)*.5;
    gate*=supply*(1-smoothstep(.36,1,u));
    gate*=smoothstep(-64,-36,crest)*(1-smoothstep(-3,8,crest));
    float range=distance(center,_WorldSpaceCameraPos);
    gate*=1-smoothstep(70,115,range);
    [branch] if(gate<.001)return;

    float3 radius;
    if(haze)
    {
        radius=float3(2.1+1.53*seed.x+.44*age,.56+.38*age,.87+.54*age);
        gate*=smoothstep(.21,.74,age)*.225/(radius.x*radius.z);
    }
    else
    {
        float spreading=sqrt(.023+(.064+.013*_Wind)*age);
        radius=float3(1.27+1.51*cell+.45*age,.11+.58*spreading+.19*seed.x,.29+.78*spreading);
        float cluster=smoothstep(.37,.81,cell+.24*(seed.x-.5));
        gate*=smoothstep(.005,.18,age)*(.135+1.17*cluster)/radius.x;
    }
    gate*=smoothstep(length(radius)*.72,length(radius)*1.11,range);
    [branch] if(gate<.001)return;

    float3 axis=normalize(b.p-a.p);
    float3 outward=normalize(float3(0,1,haze ? .16 : 1.15*(1-u)));
    float3 crossAxis=normalize(cross(axis,outward));
    float3 normal=cross(crossAxis,axis);
    float3 local=float3(xy,source.z);
    float3 delta=local*radius;
    float3 world=center+axis*delta.x+normal*delta.y+crossAxis*delta.z;
    float3 ray=lerp(world-_WorldSpaceCameraPos,-UNITY_MATRIX_V[2].xyz,unity_OrthoParams.w);
    float3 view=float3(dot(ray,axis),dot(ray,normal),dot(ray,crossAxis));
    float now=CrestZ(center.x,_RideClock);
    now+=45*round((crest-now)/45);
    float2 front; float w;
    float tip=LipTipQ+SectionAt(center.x,now+LipTipQ,_RideClock,_SurfDrift,front,w).x;
    float gap=center.y-MistWaterY(center.x,center.z,now,tip);
    o.clip=TransformWorldToHClip(world);
    o.volumeRay=float4(view/radius,clamp(log2(1+.065*range),.25,3.8));
    o.mistShape=float4(radius,cell);
    o.mistOrigin=float4(world,age);
    o.uv=float4(local,seed.y);
    o.tint=half4(gap,normal.y,seed.x,gate);
    o.state=float2(u,haze ? 6 : 5);
}

// A broad translucent body with a tapering, light-catching curved rim.
half4 MistVolume(Output i,out float depth)
{
    float3 ray=normalize(i.volumeRay.xyz);
    float3 surface=i.uv.xyz;
    float3 face=step(.9998,abs(surface))*surface;
    clip(-dot(face,ray)-.00001);
    float3 closest=surface-dot(surface,ray)*ray;
    float spanSq=1-dot(closest,closest);
    clip(spanSq-.00001);
    float chord=sqrt(max(spanSq,0));
    depth=VolumeEntryDepth(i,-chord-dot(surface,ray));

    bool haze=i.state.y>5.5;
    float3 radius=i.mistShape.xyz;
    float3 worldDir=normalize(lerp(i.mistOrigin.xyz-_WorldSpaceCameraPos,-UNITY_MATRIX_V[2].xyz,unity_OrthoParams.w));
    float seed=i.tint.z;
    const int slices=5;
    float stepLength=2*chord/slices;
    float rayScale=length(ray*radius);
    float absorb=stepLength*rayScale*i.tint.a;
    float3 atMid=i.mistOrigin.xyz-worldDir*(rayScale*dot(surface,ray));
    float transmission=1;
    float3 scattered=0;
    [unroll] for(int k=0;k<slices;k++)
    {
        float off=(k+.5)*stepLength-chord;
        float3 local=closest+ray*off;
        float3 p=atMid+worldDir*(rayScale*off);
        float3 delta=local*radius;
        float gap=i.tint.x*i.tint.y+delta.y;
        float water=smoothstep(-.12,.22,gap);
        float2 flow=float2(.028*p.x+.012*p.z,.115*p.y-.093*p.z);
        float2 bend=SAMPLE_TEXTURE2D_LOD(_Whitewater,sampler_Whitewater,flow,i.volumeRay.w+1.4).rg-.5;
        float2 torn=SAMPLE_TEXTURE2D_LOD(_Whitewater,sampler_Whitewater,
            float2(.07*p.x+.026*p.y,.19*p.y-.157*p.z)+.13*bend,i.volumeRay.w+1.0).rg-.5;
        float shell=smoothstep(0,.34,1-dot(local,local));
        float bow=(local.x*local.x-.24)*(.55+.52*seed);
        float2 d=local.yz+float2(bow*(haze ? .39 : 1),.31*local.x)+.69*bend+.31*torn;
        float width=1-.71*local.x*local.x;
        float field=1-dot(d,d)/width+1.04*bend.x+.52*torn.y;
        float feather=smoothstep(.15,.92,field);
        float rim=1-smoothstep(.042,.15,abs(d.x-.29+.22*d.y));
        float stroke=rim*smoothstep(.23,.67,field)*smoothstep(.12,.8,i.mistShape.w);
        float density=haze ? feather*.76 : .074*feather+.19*smoothstep(.54,.65,field)+.83*stroke;
        density*=shell*water;
        float light=smoothstep(-.22,.36,d.x+.51*bend.y+.21*torn.x);
        float3 rgb=lerp(float3(.22,.68,.85),float3(.8,1,1),light);
        rgb=lerp(rgb,float3(1.08,1.12,1.09),haze ? .16 : stroke*.85);
        float alpha=1-exp2(-density*absorb);
        scattered+=transmission*alpha*rgb;
        transmission*=1-alpha;
    }
    // Catch the sun on just a few of the shedding arcs. Find the point
    // nearest the curved spine in local space so the highlight stays on
    // the volume, even when looking down the length of the crest.
    // The glint is broadest when the deflection has levelled off.
    float pick=smoothstep(.58,.89,i.uv.w)*smoothstep(.73,.94,i.mistShape.w);
    pick*=smoothstep(.17,.44,i.state.x)*(1-smoothstep(.57,.89,i.state.x));
    [branch] if(!haze && pick>0)
    {
        float curve=.87+.72*seed;
        float2 diff=closest.yz+float2((closest.x*closest.x-.24)*curve-.14,.31*closest.x);
        float2 slope=ray.yz+float2(2*closest.x*curve,.31)*ray.x;
        float t=clamp(-dot(diff,slope)/max(.02,dot(slope,slope)),-chord,chord);
        float3 pt=closest+ray*t;
        float2 d=pt.yz+float2((pt.x*pt.x-.24)*curve-.14,.31*pt.x);
        float width=(.104+.17*seed)*saturate(1-1.31*pt.x*pt.x);
        float rim=(1-smoothstep(.38*width,width+.108,length(d)))*smoothstep(.012,.09,width);
        float gap=i.tint.x*i.tint.y+pt.y*radius.y;
        float a=rim*pick*saturate(1.78*i.tint.a)*smoothstep(0,.27,gap)*smoothstep(.04,.29,chord);
        scattered=lerp(scattered,float3(.79,1.03,1.05),a);
        transmission*=1-a;
    }
    return half4(scattered,1-transmission);
}

#endif
