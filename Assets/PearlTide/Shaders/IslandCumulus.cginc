#ifndef ISLAND_CUMULUS_INCLUDED
#define ISLAND_CUMULUS_INCLUDED
#include "IslandWind.hlsl"

sampler3D _CloudVolume;
sampler2D _CloudSheets;
float _CloudSheetAmount;
float _CloudCoverage, _CloudSpeed, _CloudLifeSeconds;
float4 _CloudWind;
float4 _IslandCloudClock, _IslandPreviewCloudClock;

// Distances are in kilometres. A gently curved cloud deck remains finite at the horizon.
float CloudDeckDistance(float elevation, float height)
{
    return 2.0 * height / (elevation + sqrt(elevation*elevation + 0.0036*height));
}

float3 CloudUVW(float3 p)
{
    return float3(p.x/20.0 + 0.5, p.y/5.6, p.z/20.0 + 0.5);
}

// Sample in the moving bank's frame. The moisture front crosses neighbouring
// shoulders at different times, so thin lobes clear before the dense core.
float4 SampleCloudShape(float3 p, float phase, float2 wind)
{
    float front = dot(p.xz,float2(.33,-.49)) + .90*sin(dot(p.xz,float2(.51,.24)) - .37*phase);
    float life = smoothstep(-.94,.22,cos(phase + front));
    float updraft = sin(1.31*phase + dot(p.xz,float2(.72,.38)));
    float aboveBase = max(0,p.y-.53);
    float crown = smoothstep(.25,3.0,aboveBase);
    p.xz -= wind * crown * (.29*updraft + .18*(1-life));
    p.y -= aboveBase * ((life-1)*.43 + .093*updraft*life);
    float boundary = tex3Dlod(_CloudVolume,float4(CloudUVW(p),0)).r - (0.5 - 0.32*(_CloudCoverage-0.5));
    boundary -= .88*(1-life)*(1-life);
    return float4(p,boundary);
}

// Lay the translucent high filaments behind the thicker middle deck. The low cumulus then occludes both.
float3 LayeredCloudSky(float3 sky, float3 view, float2 windOffset, float3 sun, float day, float warm)
{
    float highRange = CloudDeckDistance(view.y,8.4);
    float midRange = CloudDeckDistance(view.y,5.7);
    float2 highUV = (view.xz*highRange - windOffset*1.68)/100.8 + 0.5;
    float2 midUV = (view.xz*midRange - windOffset*1.16)/119.0 + 0.5;
    float high = tex2D(_CloudSheets,highUV).g;
    float mid = tex2D(_CloudSheets,midUV).r;
    // Fine texture stays in the cloud's coordinate system. Let it tear holes in the veil
    // and break up the underside of the bank without fragmenting its overall silhouette.
    float highGrain = tex3Dlod(_CloudVolume,float4(highUV.x*11,0.32,highUV.y*19,0)).g;
    float midGrain = tex3Dlod(_CloudVolume,float4(midUV.x*18,0.67,midUV.y*19,0)).g;
    high *= saturate(0.64 + 1.95*(highGrain-0.37));
    mid *= 0.72 + 0.62*midGrain;
    float reach = _CloudSheetAmount * smoothstep(0,0.5,_CloudCoverage);
    float path = rsqrt(0.20 + view.y*view.y);
    float highAlpha = (1-exp(-high*reach*path*0.64)) * (1-0.76*smoothstep(26,78,highRange));
    float midAlpha = (1-exp(-mid*reach*path*2.2)) * (1-0.73*smoothstep(22,62,midRange));
    float dusk = warm * smoothstep(-0.15,0.02,sun.y);
    float3 pearl = lerp(float3(.96,1.01,1.06),float3(1.10,.67,.48),dusk);
    float3 veil = lerp(float3(.062,.085,.132),pearl,smoothstep(-0.16,0.12,sun.y));
    float3 behind = lerp(sky,veil,highAlpha);
    // Denser parts of a sheet show their blue-grey underside at shallow viewing angles.
    float sunward = tex2D(_CloudSheets,midUV + sun.xz*(0.46/119.0)).r;
    float shade = saturate(0.53*sunward + 0.26*mid + 0.22*(midGrain-0.5))
                * (0.88-0.26*view.y);
    float3 bank = lerp(float3(.037,.053,.085),lerp(pearl,float3(.34,.44,.56),shade),day);
    return lerp(behind,bank,midAlpha);
}

// G contains repeating billows. Fold the clamped height coordinate continuously;
// jumping from the last slice to the first cuts parallel planes through the volume.
float BillowNoise(float3 p)
{
    float3 uv = CloudUVW(p);
    uv.y = 1 - abs(2 * frac(uv.y * .5) - 1);
    return tex3Dlod(_CloudVolume,float4(uv,0)).g;
}

float AccentWeight(float3 p)
{
    // A slowly varying mask groups detail into patches fixed to the drifting cloud.
    float mask = BillowNoise(p*.78 + float3(3.1,1.7,-2.3));
    float crown = smoothstep(1.0,3.5,p.y);
    return smoothstep(.45,.65,mask + .095*crown) * lerp(.72,1.0,crown);
}

float CloudAccent(float3 p, float travel)
{
    float3 q = float3(.8*p.x + .6*p.z, p.y, -.6*p.x + .8*p.z);
    float billow = BillowNoise(q*3.7 + float3(.9, .7 + travel*.05, -1.8));
    return (billow-.5) * .42;
}

float CloudDensity(float field)
{
    // The soft transition is important: grazing paths through the mixing layer transmit direct sunlight.
    return smoothstep(0.005,0.28,field);
}

float SunwardDepth(float3 p, float3 stepDir, float nearDensity, float phase, float2 wind)
{
    // Midpoints of progressively longer segments, in km. Include the far side of a broad cloud.
    return .16*nearDensity
         + .29*CloudDensity(SampleCloudShape(p+stepDir*.305,phase,wind).w)
         + .52*CloudDensity(SampleCloudShape(p+stepDir*.71,phase,wind).w)
         + .92*CloudDensity(SampleCloudShape(p+stepDir*1.43,phase,wind).w)
         + 1.50*CloudDensity(SampleCloudShape(p+stepDir*2.64,phase,wind).w)
         + 2.00*CloudDensity(SampleCloudShape(p+stepDir*4.39,phase,wind).w);
}

float3 RenderIslandClouds(float3 sky, float3 view, float3 sun, float3 moon)
{
    if (view.y <= 0 || _CloudCoverage <= 0) return sky;
    float nearT = CloudDeckDistance(view.y,0.45);
    float farT = min(40.0,CloudDeckDistance(view.y,5.6));
    float4 islandWind = CoralWind(_CloudWind.xy / max(length(_CloudWind.xy),0.001));
    float2 wind = islandWind.xy;
    float4 clock = _IslandCloudClock.y > 0 ? _IslandCloudClock : _IslandPreviewCloudClock;
    float seconds = clock.y > 0 ? clock.x : _Time.y;
    float travel = seconds * _CloudSpeed * islandWind.w * islandWind.z * 0.001;
    float phase = _CloudLifeSeconds > 0 ? seconds * (6.2831853/max(1,_CloudLifeSeconds)) : 0;
    float2 offset = wind * travel;
    float day = smoothstep(-0.14,0.16,sun.y);
    float directSun = smoothstep(-0.115,0.09,sun.y);
    float warm = 1-smoothstep(0.02,0.42,sun.y);
    sky = LayeredCloudSky(sky,view,offset,sun,day,warm);
    float3 sunTint = lerp(float3(1.20,1.19,1.14),float3(1.38,0.64,0.31),warm);
    float3 baseLight = lerp(float3(0.009,0.017,0.036),float3(0.23,0.30,0.39),day);
    float3 lightDir = sun.y > -0.08 ? sun : moon;
    float alignment = saturate(dot(view,lightDir));
    float forward = .57*pow(alignment,14) + 2.55*pow(alignment,92);
    // Spread the banks towards the horizon, leaving open sky above the player's beach.
    float3 lightStep = lightDir * float3(0.76,1,0.76);
    float3 lighting = sunTint*directSun + float3(0.075,0.108,0.17)*(1-day)*saturate(moon.y*3);
    float3 scattered = 0;
    float transmission = 1;

    float t = nearT;
    [loop] for (int i=0; i<210 && t<farT; i++)
    {
        float3 p = view*t;
        p.y += 0.0009*t*t;
        p.xz = (p.xz - offset)*0.76;
        float4 shape = SampleCloudShape(p,phase,wind);
        float field = shape.w;
        float stride = clamp((-field-0.09)*0.85,0.047,0.36);
        t += stride;
        if (field <= -0.22) continue;
        float accentWeight = AccentWeight(shape.xyz);
        float accent = accentWeight * CloudAccent(shape.xyz,travel);
        float density = CloudDensity(field + accent);
        if (density <= 0) continue;
        float3 sunPoint=p+lightStep*0.08;
        // The broad field carries the shadows. The local relief only nudges direct light.
        float4 sunShape = SampleCloudShape(sunPoint,phase,wind);
        float facingSample = sunShape.w;
        float relief = accent - accentWeight*CloudAccent(sunShape.xyz,travel);
        float facing = saturate(.42 + 6.8*(field-facingSample) + 4.0*relief);
        float tau = 3.25*SunwardDepth(p,lightStep,CloudDensity(facingSample),phase,wind);
        float direct = exp(-tau);
        float indirect = exp(-0.36*tau);
        float altitude = smoothstep(.55,3.8,p.y);
        // Broad sky illumination still enters the shaded face from above. Occlusion from the
        // overhanging crown keeps the recesses cooler than the exposed shoulders.
        float overhead = .38*CloudDensity(SampleCloudShape(p+float3(0,.32,0),phase,wind).w)
                       + .75*CloudDensity(SampleCloudShape(p+float3(0,.97,0),phase,wind).w);
        float openSky = exp(-1.55*overhead);
        float3 cloud = baseLight*(.61 + .34*altitude + .24*indirect + .52*openSky)
                     + lighting*(direct*(.19+.51*facing+.97*forward)
                             + indirect*(.19+.15*alignment)
                             + .24*alignment*exp(-.15*tau)*(.35+.65*openSky));
        float haze = 0.52*smoothstep(8,41,t);
        cloud = lerp(cloud, min(sky,1.0), haze);
        float opacity = 1-exp(-density*stride*3.25);
        scattered += transmission*opacity*cloud;
        transmission *= 1-opacity;
        if (transmission < 0.015) break;
    }
    // Roll off just the integrated cloud highlights, keeping detail in a sunward face
    // while allowing the bright disc to shine through openings in the cloud.
    float peak = max(scattered.r,max(scattered.g,scattered.b));
    float excess = max(0,peak-.83);
    scattered *= (peak-excess+excess/(1+2.8*excess))/max(peak,1e-5);
    return lerp(sky, scattered+transmission*sky, smoothstep(0,0.018,view.y));
}
#endif
