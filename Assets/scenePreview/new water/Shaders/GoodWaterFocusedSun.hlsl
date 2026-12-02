TEXTURE2D(_FocusedSun); SAMPLER(sampler_FocusedSun);
float _HasFocusedSun, _CloseFocusQuality, _FocusResolution;
float3 _FocusSunDir;

// Receiver-driven light paths: invoked only by shallow water fragments that
// survive the camera depth test. No camera-sized or island-sized light pass.
float2 BeamOffset(Varyings surface, float2 offset, float depth, float2 baseSlope)
{
    surface.rest+=offset;
    float2 slope=baseSlope+ShoalRippleSlope(surface,depth)+ContactWave(surface.world.xz+offset).yz;
    float3 normal=normalize(float3(-slope.x,1,-slope.y));
    float3 ray=refract(-_FocusSunDir,normal,.75);
    return ray.xz * (max(0,depth+dot(baseSlope,offset))/max(.25,-ray.y));
}
float VisibleSunFlux(float3 bottom,float depth,float footprint)
{
    float3 flatRay=refract(-_FocusSunDir,float3(0,1,0),.75);
    float2 entry=bottom.xz-flatRay.xz*(depth/max(.25,-flatRay.y));
    Varyings surface=WaterSurfaceAt(float3(entry.x,_SeaLevel,entry.y));
    depth=clamp(surface.world.y-bottom.y,0,_CoralBayUltraQuality>.5?18:6);
    float4 contact=ContactWave(surface.world.xz);
    float3 interaction=ObjectInteraction(surface,contact.w);
    float2 drift=float2(sin(_GWTime*.17),cos(_GWTime*.13));
    float2 spectrum=SmoothWaveSlope(surface.rest/32+drift*.013,1);
    float2 baseSlope=-surface.normal.xz/max(.25,surface.normal.y)+interaction.yz
                    +spectrum*_DetailStrength*lerp(.36,1,surface.coast.x);
    float2 target=bottom.xz-surface.world.xz;
    float2 offset=0;
    // Refine the entry point locally without re-evaluating the long swells.
    [loop] for (int j=1;j<(int)_CloseFocusQuality;j++)
        offset+=.7*clamp(target-offset-BeamOffset(surface,offset,depth,baseSlope),-.45,.45);
    float h=clamp(.035+footprint*.6,.035,.18);
    float2 ex=float2(h,0), ez=ex.yx;
    float2 right=BeamOffset(surface,offset+ex,depth,baseSlope);
    float2 up=BeamOffset(surface,offset+ez,depth,baseSlope);
    float2 dx,dz;
    if (_CloseFocusQuality>=2)
    {
        dx=(right-BeamOffset(surface,offset-ex,depth,baseSlope))/(2*h);
        dz=(up-BeamOffset(surface,offset-ez,depth,baseSlope))/(2*h);
    }
    else
    {
        float2 center=BeamOffset(surface,offset,depth,baseSlope);
        dx=(right-center)/h;
        dz=(up-center)/h;
    }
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
    float direct = smoothstep(.025,.43,_FocusSunDir.y);
    float footprint=max(length(ddx(bottom.xz)),length(ddy(bottom.xz)));
    bool extended=_CoralBayUltraQuality>.5 && _CloseFocusQuality>0;
    float limit=extended?18:5.8;
    float edge=extended?1:smoothstep(0,.035,min(border.x,border.y));
    if (_HasFocusedSun < .5 || direct == 0 || depth<=.035 || depth>=limit ||
        missedFloor>=1 || edge<=0) return 0;
    float flux;
    [branch] if (_CloseFocusQuality>0)
        flux=VisibleSunFlux(bottom,depth,footprint);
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
