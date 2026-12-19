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

#include "Assets/CoralBayNext/Shaders/MeadowColor.hlsl"

// Both passes sample the same two scales at the root, never at the wind-displaced tip.
float2 MeadowPalette(float2 p)
{
    float2 rotated = float2(.8*p.x+.6*p.y, -.6*p.x+.8*p.y);
    float broad = MeadowPerlin(rotated*.106 + 2.4);
    float fine = MeadowPerlin(p*.391 + float2(broad,-broad)*.65);
    return saturate(.5 + float2(broad,fine));
}

// Scale the colour contrast around the midpoint without moving the patches.
float MeadowColourWeight(float weight)
{
    return .5+.65*(weight-.5);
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
half3 MeadowPigment(half3 cool,half3 warm,float tip,float mark,float mask,float3 world,float tuftHue,float2 palette)
{
#if defined(_MEADOW_AERIAL)
    half exposure=palette.x;
    half densityShade=smoothstep(.09,.72,mask);
    half3 leaf=lerp(warm,cool,.27+.26*densityShade+.14*(1-exposure));
    half3 temperature=lerp(half3(.84,.97,1.12),half3(1.16,1.04,.84),exposure);
    half value=.93+.14*palette.y;
    half3 field=leaf*temperature*value;
    float nearWeight=1-smoothstep(12,65,MeadowViewSpan(world));
    float accent=(MeadowColourWeight(tuftHue)-.5)*nearWeight;
    return field*(1+accent*half3(.25,.06,-.19))*lerp(.99,1.065,tip*nearWeight);
#else
    float density=smoothstep(.04,1,mask);
    half3 rim=warm*half3(1.20,1.05,.92);
    half3 core=lerp(cool,warm,.18+.10*tip);
    half3 base=lerp(rim,core,density);
    // Stable warm and cool green variations keep the painted value hierarchy.
    float hue=smoothstep(.22,.78,.55*palette.x+.20*palette.y+.25*tuftHue+.05*(mark-.5));
    half3 closeTint=base*lerp(half3(.77,.97,1.27),half3(1.32,1.07,.73),MeadowColourWeight(hue))*lerp(.96,1.05,tip);
    return closeTint;
#endif
}

half3 MeadowLeafVariation(float3 world,float tuftHue,float t,float2 palette)
{
    float value=smoothstep(.24,.76,.48*palette.x+.34*palette.y+.18*tuftHue);
    float detail=1-smoothstep(45,105,MeadowViewSpan(world));
    half3 variation=lerp(half3(.79,.97,1.22),half3(1.30,1.04,.78),MeadowColourWeight(value));
    return lerp(half3(1,1,1),variation*lerp(.92,1.10,t),detail);
}

half3 MeadowCrownPigment(half3 cool,half3 warm,float t,float mask,
    float3 world,float hue,float2 palette,float lengthScale)
{
    half3 tint=MeadowPigment(cool,warm,t,hue*t,mask,world,hue,palette);
#if defined(_MEADOW_AERIAL) || defined(MEADOW_FIELD_TILE)
    tint*=MeadowLeafVariation(world,hue,t,palette);
#endif
#if defined(_MEADOW_AERIAL)
    float shortTuft=1-smoothstep(.36,1.05,lengthScale);
    float sandyMargin=1-smoothstep(.22,.55,mask);
    half3 paleLeaf=lerp(half3(.49,.42,.12),half3(.59,.49,.15),MeadowColourWeight(hue));
    tint=lerp(tint,paleLeaf,.82*shortTuft*sandyMargin);
#endif
    return tint;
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
    return skylight+direct*sun.shadowAttenuation*lerp(lum.xxx,sun.color,.58);
}

TEXTURE2D(_BrushMap);
SAMPLER(sampler_BrushMap);
TEXTURE2D(_FlagstoneMask);
SAMPLER(sampler_FlagstoneMask);
float4 _FlagstoneMaskMapping;
float MeadowBrushMask(float original,float2 gardenUV,float fill,float2 worldXZ)
{
    float2 uv=(gardenUV-.5)*.5+.5;
    float edit=SAMPLE_TEXTURE2D_LOD(_BrushMap,sampler_BrushMap,uv,0).r;
    float2 roadUV=(worldXZ-_FlagstoneMaskMapping.xy)*_FlagstoneMaskMapping.zw;
    float exclusion=SAMPLE_TEXTURE2D_LOD(_FlagstoneMask,sampler_FlagstoneMask,roadUV,0).r;
    if (any(roadUV<0) || any(roadUV>1)) exclusion=0;
    return (fill>.5 ? max(0,edit) : original*(1+min(0,edit)))*(1-exclusion);
}
