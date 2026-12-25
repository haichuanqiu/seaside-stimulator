#ifndef GOODWATER_INTERACTION_INCLUDED
#define GOODWATER_INTERACTION_INCLUDED
TEXTURE2D(_ObjectDistance); SAMPLER(sampler_ObjectDistance);
float4 _ObjectRegion;
// x = foam, yz = slope of the small wash rebounding from the object.
float3 ObjectInteraction(Varyings i,float churn)
{
    float2 p=i.world.xz;
    float2 uv=(p-_ObjectRegion.xy)*_ObjectRegion.z+0.5;
    float2 edge=min(uv,1-uv);
    float distanceToSolid=SAMPLE_TEXTURE2D_LOD(_ObjectDistance,sampler_ObjectDistance,saturate(uv),0).r;
    float wake=saturate(churn*0.78);
    if(wake<0.001 && (distanceToSolid>0.52 || min(edge.x,edge.y)<0.015)) return 0;
    // Warp two differently oriented scales before shaping the foam. This keeps
    // cell corners from showing through a close-up of a moving wake.
    float2 q=float2(dot(p,float2(.83,.56)),dot(p,float2(-.56,.83)));
    q-=float2(.07,-.11)*_GWTime;
    float2 warp=float2(FoamNoise(q*1.8),FoamNoise(q*2.1+17));
    float eddy=FoamNoise(q*4.1+1.9*warp);
    float grain=FoamNoise(float2(q.y,-q.x)*13+2.3*warp+eddy);
    float torn=smoothstep(.26,.76,.62*eddy+.38*grain);
    float moving=wake*(.06+.69*torn)*smoothstep(.18,.65,eddy+.18*(grain-.5));
    if(min(edge.x,edge.y)<0.015 || _ObjectRegion.z<=0 || distanceToSolid>.52) return float3(moving,0,0);
    float2 du=float2(_ObjectRegion.w*_ObjectRegion.z,0);
    float2 grad=float2(
        SAMPLE_TEXTURE2D_LOD(_ObjectDistance,sampler_ObjectDistance,uv+du.xy,0).r-
        SAMPLE_TEXTURE2D_LOD(_ObjectDistance,sampler_ObjectDistance,uv-du.xy,0).r,
        SAMPLE_TEXTURE2D_LOD(_ObjectDistance,sampler_ObjectDistance,uv+du.yx,0).r-
        SAMPLE_TEXTURE2D_LOD(_ObjectDistance,sampler_ObjectDistance,uv-du.yx,0).r);
    float2 outward=grad/max(length(grad),0.0001);
    float upstream=saturate(-dot(outward,i.incoming));
    float crest=smoothstep(.025,.46,i.coast.z+0.36*i.coast.y)*i.coast.x;
    float offshoreRise=QuietHeight(p,_GWTime)-QuietHeight(p,_GWTime-.65);
    float offshore=.32*smoothstep(.001,.014,offshoreRise)*(1-i.coast.x);
    float impact=max(wake,(offshore+crest*(.34+.66*upstream))*saturate(_WaveScale*3));
    float width=.065+impact*(.19+.25*eddy);
    float rim=1-smoothstep(width*.24,width+max(.025,fwidth(distanceToSolid)),distanceToSolid);
    float window=smoothstep(.015,.04,min(edge.x,edge.y))*(1-smoothstep(.35,.52,distanceToSolid));
    float fringe=1-smoothstep(.026,.095,abs(distanceToSolid-width*.82));
    float lace=fringe*smoothstep(.48,.72,eddy+.18*(grain-.5));
    float splash=max(rim*(.60+.40*torn),.75*lace)*impact*window;
    float returnWave=sin(distanceToSolid*21-_GWTime*5+eddy)*impact*window;
    return float3(max(moving,splash),outward*returnWave*0.085);
}
#endif
