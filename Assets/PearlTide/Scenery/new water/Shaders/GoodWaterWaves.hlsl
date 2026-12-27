#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
TEXTURE2D(_PlanarReflection); SAMPLER(sampler_PlanarReflection);
TEXTURE2D(_Spectrum); SAMPLER(sampler_Spectrum);
#define GOODWATER_ULTRA_DECLARED
float _PearlTideUltraQuality;
float4 _Spectrum_TexelSize;
TEXTURE2D(_BeachHeight); SAMPLER(sampler_BeachHeight);
float4 _BeachOrigin;
// xy points out to the sea for this stretch of beach, z = amplitude, w = wavelength.
float4 _LagoonSwells[8];
float4 _IslandFootprint;
float4 _ShoreMapping, _ShoreRegion;
float _TerrainDrivenShore;
float2 SandHistoryUV(float2 p) { return (p-_ShoreRegion.xy)*_ShoreRegion.zw+float2(.5,.25); }
float2 AuthoredShoreXZ(float2 worldXZ)
{
    return (worldXZ-_BeachOrigin.xy-_ShoreMapping.xy)*_ShoreMapping.zw;
}
float _Runup;
CBUFFER_START(UnityPerMaterial)
    float4 _Absorption, _ScatterColor;
    float4 _DiveDaylightColor;
    float _DiveVisibilityScale;
    float _ClarityDistanceScale;
    float _Roughness, _DetailStrength, _Refraction, _FoamStrength, _FoamWidth, _Caustics;
    float _CausticPatternFrequency;
    float _ReflectionSaturation, _SunStrength;
    float _DetailFadeStart, _DetailFadeEnd, _FarRippleStrength;
    float _BroadWaveStrength, _BroadWaveScale, _FarSkyVariation;
CBUFFER_END

int _ContactCount;
float4 _ContactBounds;
float4 _ContactPackets[32];
float _ContactRadii[32];
float4 _ContactHeadings[32]; // xy wake direction, z bob speed (zero for impacts), w bob envelope
float _GWTime, _WaveScale, _SeaLevel, _HasReflection;
struct Attributes { float4 positionOS:POSITION; };
struct Varyings { float4 positionCS:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1; float2 rest:TEXCOORD2; float fog:TEXCOORD3; float3 coast:TEXCOORD4; float2 incoming:TEXCOORD5; };
float Hash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
float Noise(float2 p)
{
    float2 i=floor(p),f=frac(p); f=f*f*(3-2*f);
    return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),lerp(Hash(i+float2(0,1)),Hash(i+1),f.x),f.y);
}
float2 BeachUV(float2 worldXZ) { return (worldXZ-_BeachOrigin.xy+float2(64,32))/128; }
// Low standing undulations offshore. Their nodes stay local as the surface breathes.
float QuietHeight(float2 p, float time)
{
    return 0.018*sin(0.19*p.x+0.041*p.y)*cos(0.147*p.y-0.06*p.x)*sin(0.72*time+0.4*cos(0.13*p.y))
        +0.011*cos(0.12*p.x-0.24*p.y)*sin(0.163*p.x+0.09*p.y)*cos(0.94*time);
}
// Match GoodWaterContacts.Arrival. Only the water reached from this contact can respond.
float ContactArrival(float distance, float sourceRadius, float speed, float age)
{
    float localAge = age - max(0, distance-sourceRadius)/speed;
    return smoothstep(0, .18, localAge);
}
TEXTURE2D(_WadingHeight); SAMPLER(sampler_WadingHeight);
float4 _WadingGrid; // first texel edge in world XZ, inverse span, cell spacing
float4 WadingWave(float2 p, bool forEmission)
{
    float2 uv=(p-_WadingGrid.xy)*_WadingGrid.z;
    if (_WadingGrid.z==0 || any(uv<=0) || any(uv>=1)) return 0;
    // Cubic B-spline reconstruction of packed height, slopes and light, using four bilinear taps.
    float texel=_WadingGrid.w*_WadingGrid.z;
    float2 cell=uv/texel-.5, base=floor(cell), f=cell-base, u=1-f;
    float2 w0=u*u*u/6, w3=f*f*f/6;
    float2 w1=(4-6*f*f+3*f*f*f)/6;
    float2 g=w0+w1;
    float2 lo=(base-.5+w1/g)*texel;
    float2 hi=(base+1.5+w3/(1-g))*texel;
    float4 a=lerp(SAMPLE_TEXTURE2D_LOD(_WadingHeight,sampler_WadingHeight,float2(hi.x,lo.y),0),
                  SAMPLE_TEXTURE2D_LOD(_WadingHeight,sampler_WadingHeight,lo,0),g.x);
    float4 b=lerp(SAMPLE_TEXTURE2D_LOD(_WadingHeight,sampler_WadingHeight,hi,0),
                  SAMPLE_TEXTURE2D_LOD(_WadingHeight,sampler_WadingHeight,float2(lo.x,hi.y),0),g.x);
    float4 wading=lerp(b,a,g.y);
    if (!forEmission) wading.w=3*max(0,wading.x);
    return wading;
}
// x = elevation, yz = gradient, w = local freshly churned water.
float4 ContactWave(float2 p, bool forEmission, float persistence, out float2 surfaceSlope)
{
    float4 wading=WadingWave(p,forEmission);
    surfaceSlope=wading.yz;
    // Player fluorescence, including the lit flanks, is carried in w. Preserve the
    // full slope above for shading the free wave after its fluorescence has faded.
    if (forEmission) wading.yz=0;
    if (_ContactCount==0 || any(p<_ContactBounds.xy) || any(p>_ContactBounds.zw)) return wading;
    float4 result=0;
    float2 litSlope=0;
    [loop] for(int j=0;j<_ContactCount;j++)
    {
        float4 packet=_ContactPackets[j];
        float age=packet.z, radius=_ContactRadii[j];
        float2 delta=p-packet.xy;
        // Match BobWidth/BobFront in GoodWaterContacts. A resting hull radiates
        // from the waterline, with a short envelope already evaluated per packet.
        float bobSpeed=_ContactHeadings[j].z;
        bool bob=bobSpeed>0;
        float width=bob ? .17+.09*radius+.055*age : .34+radius*.42+age*.12;
        float front=bob ? radius*.88+age*bobSpeed : radius*.65+age*1.7;
        float limit=front+3*width;
        float2 heading=_ContactHeadings[j].xy;
        float along=dot(delta,heading), rear=min(0,along);
        float distSq=max(0,dot(delta,delta)-.44*rear*rear);
        if(distSq>limit*limit) continue;
        float dist=sqrt(distSq), u=(dist-front)/width;
        if(abs(u)>3) continue;
        packet.w*=bob ? _ContactHeadings[j].w : ContactArrival(dist,radius*.65,2.05,age);
        if (packet.w<=0) continue;
        // Positive u faces open water. The crest has zero derivative at the join.
        float radial=1-saturate(dot(heading,heading));
        float compression=lerp(1,u>0 ? 1.42 : .82,radial);
        float taper=1-smoothstep(2,3,abs(u));
        u*=compression;
        float s,c; sincos(3.2*u,s,c);
        // Moving contacts spread to the sides and trail behind the body.
        // A vertical entry has no heading and produces a single radial disturbance.
        float angle=along/max(.001,length(delta));
        packet.w*=lerp(1,1-smoothstep(.30,.82,abs(angle+.37)),dot(heading,heading));
        // Radial impacts displace both the crest and the following trough.
        // Match GoodWaterContacts.Height for floating objects. Keep directional wakes broad.
        float decay=lerp(.95,.72,radial);
        float spread=lerp(1,.60,radial);
        float envelope=packet.w*exp(-spread*u*u-age*decay)*saturate((3.4-age)*3);
        float broad=.28*packet.w*exp(-.48*u*u-age*.95)*saturate((3.4-age)*3);
        result.x+=lerp(broad,.88*envelope*c,radial)*taper;
        float2 slope=compression*envelope*(-2*spread*u*c-3.2*s)*taper*(delta-.44*rear*heading)/(max(.001,dist)*width);
        result.yz+=slope;
        // Let broad sections lose light independently without changing the actual water motion.
        float fade=1;
        if (forEmission)
        {
            float end=bob ? lerp(.92,1.75,persistence) : lerp(1.85,3.4,persistence);
            fade=1-smoothstep(end-(bob ? .72 : 1.32),end,age);
            litSlope+=slope*fade;
        }
        // Overlapping footsteps add ripples, but a crest can only carry one layer of froth.
        float froth=packet.w*(bob ? 2.15 : 4.6)*exp(-1.5*u*u-1.35*age)*smoothstep(0.35,0.94,c);
        result.w=max(result.w,froth*fade);
    }
    result.yz*=0.58/(1+0.55*length(result.yz));
    surfaceSlope+=result.yz;
    if (forEmission) result.yz=litSlope*(.58/(1+.55*length(litSlope)));
    result.xyz+=wading.xyz;
    result.w=max(result.w,wading.w);
    return result;
}
float4 ContactWave(float2 p)
{
    float2 surfaceSlope;
    return ContactWave(p,false,0,surfaceSlope);
}
#include "GoodWaterFoamFilm.hlsl"
#include "GoodWaterCutouts.hlsl"

// A standing ripple on the intersection of the hull and the water plane.
// Measure falloff horizontally so a shallow glass roof cannot spread it offshore.
float3 StructureSwell(float3 p)
{
    const float width = 1.5;
    float nearest = width;
    float2 outward = 0;
    [loop] for (int i=0; i<_GWCutCount; i++)
    {
        float4 lo = CutData(i,0);
        if (lo.y > p.y) break;
        float3 hi = CutData(i,1).xyz;
        if (p.y < lo.y || p.y > hi.y || any(p.xz < lo.xz-width) || any(p.xz > hi.xz+width)) continue;
        float gap = 0;
        float2 direction = 0;
        [loop] for (int k=0; k<(int)lo.w; k++)
        {
            float4 plane = CutData(i,k+2);
            float inverseLength = rsqrt(max(dot(plane.xz,plane.xz),1e-12));
            float d = dot(plane,float4(p,1))*inverseLength;
            if (d > gap) { gap = d; direction = plane.xz*inverseLength; }
            if (gap >= nearest) break;
        }
        if (gap < nearest) { nearest = gap; outward = direction; }
        if (nearest == 0) break;
    }
    if (nearest >= width) return 0;
    float u = nearest/width;
    float envelope = 1-smoothstep(0,1,u);
    float2 axis = float2(.52,.82);
    float s,c;
    sincos(dot(p.xz,axis)+.48*sin(.91*_GWTime),s,c);
    float amplitude = .18*_WaveScale*cos(1.14*_GWTime);
    float2 slope = c*axis*envelope - s*outward*(6*u*(1-u)/width);
    return amplitude*float3(s*envelope,slope);
}

// GoodWaterSurface.LimitCrest uses the same profile for buoyancy.
float _CrestLimit;
float SafeWaterY(float y)
{
    float excess=max(0,y-_SeaLevel-(_CrestLimit-.2));
    return _CrestLimit>0 ? y-excess*excess/(.2+excess) : y;
}

Varyings WaterSurfaceAt(float3 p)
{
    Varyings o = (Varyings)0;
    float2 rest=p.xz;
    float3 lap=StructureSwell(float3(rest.x,_SeaLevel,rest.y));
    p.y+=lap.x;
    if (_TerrainDrivenShore > .5)
    {
        float2 local=rest-_BeachOrigin.xy;
        float h=SAMPLE_TEXTURE2D_LOD(_BeachHeight,sampler_BeachHeight,(AuthoredShoreXZ(rest)+float2(64,32))/128,0).r;
        float coast=smoothstep(-4,-.6,h)*(1-smoothstep(.6,2,h));
        float phase=h*2.3+.052*local.x+.023*local.y-1.48*_GWTime+.65*sin(.071*local.y);
        float crest=sin(phase);
        float height=_WaveScale*lerp(QuietHeight(rest,_GWTime),(.22+_Runup*.48)*crest+.065*sin(2*phase-.6),coast);
        p.y+=height+ContactWave(rest).x;
        o.normal=normalize(float3(-.052,0,-.023)*coast*_WaveScale*(.22+_Runup*.48)*cos(phase)+float3(-lap.y,1,-lap.z));
        o.coast=float3(coast,height,coast*(.5+.5*crest));
        o.incoming=float2(0,0);
        p.y=SafeWaterY(p.y); o.world=p; o.rest=rest; o.positionCS=TransformWorldToHClip(p); o.fog=ComputeFogFactor(o.positionCS.z);
        return o;
    }
    float2 q=(AuthoredShoreXZ(rest)-_IslandFootprint.xy)*float2(1,_IslandFootprint.z);
    float shore=length(q)-_IslandFootprint.w;
    float coast=smoothstep(-9,-2,shore)*(1-smoothstep(19,53,shore));
    float wash=coast*(1-smoothstep(-1,5,shore));
    float scale=_WaveScale*coast*lerp(0.38,1,smoothstep(-1,5,shore));
    float2 slope=0;
    float elevation=0;
    float lead=0, totalWeight=0;
    float2 incoming=0;
    [loop] for(int i=0;i<8;i++)
    {
        float4 wave=_LagoonSwells[i];
        float2 outward=wave.xy, tangent=float2(-outward.y,outward.x);
        float along=dot(q,outward), across=dot(q,tangent);
        float lane=across-6*sin(i*2.31)-4*sin(_GWTime*0.16+i*1.73);
        float packet=smoothstep(9,23,along)*(1-smoothstep(3.5,19,abs(lane)));
        if (packet==0) continue;
        float k=TWO_PI/wave.w;
        float omega=sqrt(9.81*k);
        float skew=0.30*sin(i*1.79+0.8);
        float bend=0.19*across+i*1.47;
        float phase=-k*(along+skew*across+1.6*sin(bend))-omega*_GWTime+i*2.19;
        float2 gradient=-(outward+tangent*(skew+0.304*cos(bend)))*float2(1,_IslandFootprint.z);
        float group=.5+.5*cos(.46*k*along+.22*omega*_GWTime+i*2.8+.10*across);
        packet*=.23+.77*group*group;
        float s,c; sincos(phase,s,c);
        float amplitude=wave.z*scale*packet;
        p.xz+=0.52*amplitude*c*gradient;
        elevation+=amplitude*s;
        slope+=amplitude*k*c*gradient*_ShoreMapping.zw;
        lead+=packet*(0.5+0.5*s);
        totalWeight+=packet;
        incoming+=gradient*amplitude;
    }
    lead/=max(0.35,totalWeight);
    wash*=saturate(totalWeight);
    p.y+=elevation+_Runup*wash*(1.3*lead*lead-0.3);
    p.y+=_WaveScale*(1-coast)*QuietHeight(rest,_GWTime)+ContactWave(p.xz).x;
    o.normal=normalize(float3(-slope.x-lap.y,1,-slope.y-lap.z));
    o.coast=float3(coast,elevation,lead*saturate(totalWeight));
    o.incoming=incoming/max(length(incoming),0.001);
    p.y=SafeWaterY(p.y); o.world=p; o.rest=rest;
    o.positionCS=TransformWorldToHClip(p);
    o.fog=ComputeFogFactor(o.positionCS.z);
    return o;
}

Varyings WaterVertex(Attributes input)
{
    return WaterSurfaceAt(TransformObjectToWorld(input.positionOS.xyz));
}

// Bilinear slopes have a discontinuity in curvature at every texel edge, which
// becomes a square in focused light. Four bilinear taps reconstruct a cubic B-spline.
float2 SmoothWaveSlope(float2 uv, float mip)
{
    float2 size=max(1,_Spectrum_TexelSize.zw*exp2(-mip));
    float2 texel=uv*size-.5, base=floor(texel), f=texel-base, u=1-f;
    float2 w0=u*u*u/6, w3=f*f*f/6;
    float2 w1=(4-6*f*f+3*f*f*f)/6;
    float2 g=w0+w1;
    float2 lo=(base-.5+w1/g)/size;
    float2 hi=(base+1.5+w3/(1-g))/size;
    float2 a=lerp(SAMPLE_TEXTURE2D_LOD(_Spectrum,sampler_Spectrum,float2(hi.x,lo.y),mip).rg,
                  SAMPLE_TEXTURE2D_LOD(_Spectrum,sampler_Spectrum,lo,mip).rg,g.x);
    float2 b=lerp(SAMPLE_TEXTURE2D_LOD(_Spectrum,sampler_Spectrum,hi,mip).rg,
                  SAMPLE_TEXTURE2D_LOD(_Spectrum,sampler_Spectrum,float2(lo.x,hi.y),mip).rg,g.x);
    return lerp(b,a,g.y);
}

// Short travelling waves riding the swell. Both the visible surface and transmitted
// sunlight use these slopes. Steeper packets form on the approaching face of the breaker.
float2 ShoalRippleSlope(Varyings w, float depth, float frequency)
{
    float2 p=w.rest + .38*w.incoming*w.coast.y;
    float2 uv=SandHistoryUV(p)-.5;
    float region=1-smoothstep(.40,.50,max(abs(uv.x),abs(uv.y)));
    bool ultra=_PearlTideUltraQuality>.5;
    if (ultra) region=1;
    if (region<=0 || depth<=.02 || depth>=(ultra?20:6)) return 0;
    // Scale the oscillations after the world-space coverage lookup.
    p*=frequency;
    float t=_GWTime*frequency;
    // Each band samples many wave directions and wavelengths. Ripples travel
    // through broad, slowly drifting packets with different crest spacing.
    float2 packetUV=p*.14 - t*float2(.027,.016);
    float packet=FoamNoise(packetUV);
    float crossing=FoamNoise(packetUV*1.42 + float2(11.3,-3.7));
    float2 bend=float2(packet-.5,crossing-.5);
    float2 longUV=(p + 1.55*bend - t*float2(.78,.29))/30.7;
    float2 longSlope=SmoothWaveSlope(longUV,1);
    float2x2 rotation=float2x2(.47,-.883,.883,.47);
    float2 shortUV=(mul(rotation,p) - 1.12*bend.yx - t*float2(.53,-.26))/18.3 + .317;
    float2 shortSlope=mul(SmoothWaveSlope(shortUV,1),rotation);
    float2 slope=longSlope*lerp(.72,2.45,smoothstep(.23,.76,packet))
                +shortSlope*lerp(.36,1.65,smoothstep(.34,.79,crossing));
    float load=saturate(.45*w.coast.z+1.35*w.coast.y);
    return slope
         *region*lerp(.72,1.45,load)*_WaveScale*_DetailStrength/.41
         *smoothstep(.02,.22,depth)*(1-smoothstep(ultra?8:3,ultra?20:6,depth));
}

float2 ShoalRippleSlope(Varyings w, float depth)
{
    return ShoalRippleSlope(w,depth,1);
}

// Return coverage and lighting variation for both the live wash and its print on the sand.
float2 LagoonFoam(Varyings i,float depth)
{
    float2 beach=i.world.xz-_BeachOrigin.xy;
    float cluster=FoamNoise(beach*0.27+float2(0.032,-0.017)*_GWTime);
    float patch=FoamNoise(beach*0.74);
    float grain=FoamNoise(beach*4.5+patch);
    float strength=saturate(_WaveScale*4)*i.coast.x;
    float loading=smoothstep(0.10,0.72,i.coast.z+0.20*(patch-0.5));
    float2 marks=SwashMarks(beach,depth,_FoamWidth,loading,1);
    float wash=0.72*marks.x*loading*(0.3+0.7*cluster)*(1-smoothstep(0.65*_FoamWidth,1.55*_FoamWidth,depth));
    float cap=0.58*smoothstep(0.23,0.42,i.coast.y)*smoothstep(0.48,0.72,cluster)
        *smoothstep(0.38,0.72,0.60*patch+0.40*grain);
    return float2(strength*max(wash,cap),lerp(marks.y,grain,smoothstep(0.2,0.65,depth)));
}
