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

// Broad, world-anchored colour masses shared by adjoining patches.
float MeadowViewSpan(float3 world)
{
    return unity_OrthoParams.w>.5 ? unity_OrthoParams.y :
        2*abs(TransformWorldToView(world).z)/max(.1,abs(UNITY_MATRIX_P._m11));
}

float MeadowTurfCover(float pigment,float growthScale,float fullCover,float localGround,float3 world)
{
    if (fullCover>0) return smoothstep(0,fullCover,pigment);
    float cover=smoothstep(.005,.34,pigment*growthScale);
#if defined(_MEADOW_AERIAL)
    float distant=smoothstep(15,70,MeadowViewSpan(world));
    cover=lerp(cover,smoothstep(0,.94,pigment),distant)*(1-.92*localGround*distant);
#endif
    return cover;
}

float MeadowCorner(float2 p)
{
    float3 h=frac(p.xyx*float3(.1031,.1030,.0973));
    h+=dot(h,h.yzx+33.33);
    return frac((h.x+h.y)*h.z);
}
float MeadowWash(float2 worldXZ)
{
    float2 p=worldXZ*.049;
    p+=float2(sin(p.y*.71),cos(p.x*.63))*.76;
    float2 cell=floor(p), f=frac(p);
    f=f*f*(3-2*f);
    return lerp(lerp(MeadowCorner(cell),MeadowCorner(cell+float2(1,0)),f.x),
                lerp(MeadowCorner(cell+float2(0,1)),MeadowCorner(cell+1),f.x),f.y);
}

// The red field sets the large value shapes. The green field reserves
// broken paint for their margins and the bases of rocks.
half3 MeadowPigment(half3 cool,half3 warm,float3 paint,float tip,float mark,float mask,float3 world,float tuftHue,half3 pigmentMap)
{
    float2 worldXZ=world.xz;
#if defined(_MEADOW_AERIAL)
    // Longtail's continuous turf reads as one pigment under the palms.
    // Density supplies the sand-to-meadow transition; only the blades carry tuft hue.
    float inner=smoothstep(.10,.88,mask);
    float wash=MeadowWash(worldXZ);
    half3 field=lerp(warm,cool,.06+.86*inner);
    field*=lerp(.97,1.03,wash);
    // Longtail stores sun exposure and smaller brush marks alongside planting
    // density. Blue is zero on painted maps and one on legacy white masks.
    half exposure=pigmentMap.r;
    half densityShade=smoothstep(.09,.72,mask);
    half3 leaf=lerp(warm,cool,.27+.26*densityShade+.14*(1-exposure));
    half3 temperature=lerp(half3(.84,.97,1.12),half3(1.16,1.04,.84),exposure);
    half value=.93+.14*pigmentMap.g;
    field=lerp(leaf*temperature*value,field,pigmentMap.b);
    float nearWeight=1-smoothstep(12,65,MeadowViewSpan(world));
    float accent=(tuftHue-.5)*nearWeight;
    return field*(1+accent*half3(.25,.06,-.19))*lerp(.99,1.065,tip*nearWeight);
#else
    float density=smoothstep(.04,1,mask);
    half3 rim=warm*half3(1.20,1.05,.92);
    half3 core=lerp(cool,warm,.18+.10*tip);
    half3 base=lerp(rim,core,density);
    // Stable warm and cool green variations keep the painted value hierarchy.
    float patch=MeadowLushness(worldXZ*1.65+float2(8.7,-4.1));
    float hue=smoothstep(.22,.78,.55*patch+.20*paint.r+.25*tuftHue+.05*(mark-.5));
    half3 closeTint=base*lerp(half3(.77,.97,1.27),half3(1.32,1.07,.73),hue)*lerp(.96,1.05,tip);
    return closeTint;
#endif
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
TEXTURE2D(_FlagstoneMask);
SAMPLER(sampler_FlagstoneMask);
float4 _FlagstoneMaskMapping;
float MeadowBrushMask(float original,float2 gardenUV,float fill,float2 worldXZ)
{
    float2 uv=(gardenUV-.5)*.5+.5;
    float2 edit=SAMPLE_TEXTURE2D_LOD(_BrushMap,sampler_BrushMap,uv,0).rg;
    float2 roadUV=(worldXZ-_FlagstoneMaskMapping.xy)*_FlagstoneMaskMapping.zw;
    float exclusion=SAMPLE_TEXTURE2D_LOD(_FlagstoneMask,sampler_FlagstoneMask,roadUV,0).r;
    if (any(roadUV<0) || any(roadUV>1)) exclusion=0;
    return (fill>.5 ? edit.r : original*(1-edit.g))*(1-exclusion);
}
