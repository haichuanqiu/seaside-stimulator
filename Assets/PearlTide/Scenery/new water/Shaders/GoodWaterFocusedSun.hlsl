#include "GoodWaterSunProjection.hlsl"
TEXTURE2D(_FocusedSun); SAMPLER(sampler_FocusedSun);
float _HasFocusedSun, _CloseFocusQuality, _FocusResolution;

// Receiver-driven light paths: invoked only by shallow water fragments that
// survive the camera depth test. No camera-sized or island-sized light pass.
float2 BeamOffset(Varyings surface, float2 offset, float depth, float2 baseSlope,
                  float3 towardSun, float2 correction)
{
    surface.rest+=offset;
    float2 slope=baseSlope+ShoalRippleSlope(surface,depth,_CausticPatternFrequency)+ContactWave(surface.world.xz+offset).yz;
    float3 normal=normalize(float3(-slope.x,1,-slope.y));
    return (correction + RefractedRaySlope(towardSun,normal)) * max(0,depth+dot(baseSlope,offset));
}
float VisibleSunFlux(float3 bottom,float footprint,float3 towardSun)
{
    float2 shadowSlope=ShadowRaySlope(towardSun);
    float2 correction=FocusRayCorrection(towardSun,shadowSlope);
    float2 entry=bottom.xz-shadowSlope*max(0,_SeaLevel-bottom.y);
    Varyings surface=WaterSurfaceAt(float3(entry.x,_SeaLevel,entry.y));
    float depth=clamp(surface.world.y-bottom.y,0,_PearlTideUltraQuality>.5?18:6);
    float4 contact=ContactWave(surface.world.xz);
    float3 interaction=ObjectInteraction(surface,contact.w);
    float2 drift=float2(sin(_GWTime*.17),cos(_GWTime*.13));
    float2 spectrum=SmoothWaveSlope(surface.rest*(_CausticPatternFrequency/32)+drift*.013,1);
    float2 baseSlope=-surface.normal.xz/max(.25,surface.normal.y)+interaction.yz
                    +spectrum*_DetailStrength*lerp(.36,1,surface.coast.x);
    float2 target=bottom.xz-surface.world.xz;
    float2 offset=target-shadowSlope*depth;
    // Refine the entry point locally without re-evaluating the long swells.
    [loop] for (int j=1;j<(int)_CloseFocusQuality;j++)
        offset+=.7*clamp(target-offset-BeamOffset(surface,offset,depth,baseSlope,towardSun,correction),-.45,.45);
    float h=min(.035/_CausticPatternFrequency+footprint*.6,.18/_CausticPatternFrequency);
    float2 ex=float2(h,0), ez=ex.yx;
    // Forward differences reuse one centre ray. Central differences use the
    // opposite ray on each axis. Compile the refraction calculation only once.
    bool central=_CloseFocusQuality>=2;
    float2 dx=0,dz=0;
    [loop] for (int tap=0;tap<(central?4:3);tap++)
    {
        float2 delta=(tap==0 || tap==2) ? ex : ez;
        if (tap>=2) delta=central ? -delta : float2(0,0);
        float2 beam=BeamOffset(surface,offset+delta,depth,baseSlope,towardSun,correction);
        if (tap==0) dx=beam;
        else if (tap==1) dz=beam;
        else if (!central) { dx-=beam; dz-=beam; }
        else if (tap==2) dx-=beam;
        else dz-=beam;
    }
    float spacing=central?2*h:h;
    dx/=spacing;
    dz/=spacing;
    float area=(1+dx.x)*(1+dz.y)-dx.y*dz.x;
    // Fold width can drop below one screen pixel, especially towards the
    // horizon. Broaden that peak in proportion to its projected footprint.
    float blur=.22+min(1.5,.55*fwidth(area)+footprint);
    float flux=sqrt(1+blur*blur)*rsqrt(area*area+blur*blur);
    float foam=0;
    if(depth<1.55*_FoamWidth || surface.coast.y>.23) foam=LagoonFoam(surface,depth).x;
    return flux*lerp(1,.12,smoothstep(.035,.43,_FoamStrength*max(foam,interaction.x)));
}
float3 SeabedCaustics(float3 bottom, float depth, float missedFloor, Light sun)
{
    float2 uv = SandHistoryUV(bottom.xz);
    float2 border = min(uv,1-uv);
    float direct = smoothstep(.025,.43,sun.direction.y);
    float footprint=max(length(ddx(bottom.xz)),length(ddy(bottom.xz)));
    bool extended=_PearlTideUltraQuality>.5 && _CloseFocusQuality>0;
    float limit=extended?18:5.8;
    float edge=extended?1:smoothstep(0,.035,min(border.x,border.y));
    if (_HasFocusedSun < .5 || direct == 0 || depth<=.035 || depth>=limit ||
        missedFloor>=1 || edge<=0) return 0;
    float flux;
    [branch] if (_CloseFocusQuality>0)
        flux=VisibleSunFlux(bottom,footprint,sun.direction);
    else
    {
        float texels=footprint*_FocusResolution/128;
        float lod=max(.85,log2(max(1,texels)));
        flux=SAMPLE_TEXTURE2D_LOD(_FocusedSun,sampler_FocusedSun,uv,lod).r;
    }
    float excess=max(0,flux-1);
    float contrast=.17*clamp(flux-1,-.6,0)+1.35*excess*excess/(.48+excess*(1+.87*excess));
    float envelope = smoothstep(.035,.32,depth)*(1-smoothstep(extended?4:2.2,limit,depth))*(1-missedFloor)*edge;
    float shadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(bottom));
    return _Caustics*contrast*envelope*direct*shadow*sun.color;
}
