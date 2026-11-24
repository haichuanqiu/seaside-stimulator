// Coherent colour and flow across the turf and the foliage rooted in it.
// A stationary, metre-scale growth pattern shared by blades and turf.
float MeadowLushness(float2 p)
{
    float bend = sin(dot(p,float2(.27,.38)));
    float field = .56*sin(dot(p,float2(.63,.19))+bend)
                + .32*sin(dot(p,float2(-.34,.85))-.7*bend)
                + .12*sin(dot(p,float2(1.27,-.67)));
    return smoothstep(-.62,.62,field);
}

float MeadowFlow(float2 p)
{
    return sin(p.x*.43 + sin(p.y*.34))*.65 + sin(p.y*.78+p.x*.15)*.26;
}
TEXTURE2D(_PaintGroups);
SAMPLER(sampler_PaintGroups);

// The red field sets the large value shapes. The green field reserves
// broken paint for their margins and the bases of rocks.
half3 MeadowPigment(half3 cool,half3 warm,float3 paint,float tip,float mark,float mask,float2 worldXZ,float tuftHue)
{
    float density=smoothstep(.04,1,mask);
    half3 rim=warm*half3(1.20,1.05,.92);
    half3 core=lerp(cool,warm,.18+.10*tip);
    half3 base=lerp(rim,core,density);
    // Stable warm and cool green variations keep the painted value hierarchy.
    float patch=MeadowLushness(worldXZ*1.65+float2(8.7,-4.1));
    float hue=smoothstep(.22,.78,.55*patch+.20*paint.r+.25*tuftHue+.05*(mark-.5));
    return base*lerp(half3(.77,.97,1.27),half3(1.32,1.07,.73),hue)
        *lerp(.96,1.05,tip);
}

float2 MeadowMaskUV(float2 uv,float3 paint)
{
    // A few decimetres of broken contour on the worn path at this island's scale.
    return uv+(paint.gb-.45)*float2(.013,.019);
}

half3 MeadowLight(float3 world)
{
    Light sun=GetMainLight(TransformWorldToShadowCoord(world));
    half3 skylight=max(0,SampleSH(half3(0,1,0)));
    half direct=saturate(sun.direction.y*.75+.25);
    half lum=dot(sun.color,half3(.2126,.7152,.0722));
    return skylight+direct*(sun.shadowAttenuation*lerp(lum.xxx,sun.color,.58)
        +(1-sun.shadowAttenuation)*lum*half3(.22,.23,.21));
}

TEXTURE2D(_BrushMap);
SAMPLER(sampler_BrushMap);
float MeadowBrushMask(float original,float2 gardenUV,float fill)
{
    float2 uv=(gardenUV-.5)*.5+.5;
    float2 edit=SAMPLE_TEXTURE2D_LOD(_BrushMap,sampler_BrushMap,uv,0).rg;
    return fill>.5 ? edit.r : original*(1-edit.g);
}
