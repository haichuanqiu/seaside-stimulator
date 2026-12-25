#ifndef FIREFLY_PLANKTON_INCLUDED
#define FIREFLY_PLANKTON_INCLUDED

float4 _PearlTideSunDirection;
float FireflyDarkness() { return 1.0 - smoothstep(-.10, .10, _PearlTideSunDirection.y); }
// Night emission of undisturbed foam, shared by the wash and its deposit.
static const float3 FireflyFoamGlow = float3(.006,.068,.14);

float FireflyHash(float2 p)
{
    float3 h = frac(p.xyx * float3(.1031, .11369, .13787));
    h += dot(h, h.yzx + 33.33);
    return frac((h.x + h.y) * h.z);
}

float FireflyNoise(float2 p)
{
    float2 cell = floor(p), f = frac(p);
    f = f*f*f*(f*(6*f-15)+10);
    return lerp(lerp(FireflyHash(cell), FireflyHash(cell + float2(1,0)), f.x),
                lerp(FireflyHash(cell + float2(0,1)), FireflyHash(cell + 1), f.x), f.y);
}

// Rotated gradient of a quintic-interpolated scalar potential, in cell space.
float2 FireflyCurl(float2 p)
{
    float2 cell = floor(p), f = frac(p);
    float2 u = f*f*f*(f*(f*6-15)+10);
    float2 du = 30*f*f*(f-1)*(f-1);
    float a = FireflyHash(cell), b = FireflyHash(cell+float2(1,0));
    float c = FireflyHash(cell+float2(0,1)), d = FireflyHash(cell+1);
    float2 grad = du*float2(lerp(b-a,d-c,u.y),lerp(c-a,d-b,u.x));
    return float2(grad.y,-grad.x);
}

float2 FireflyCurrent(float2 p, float t, float2 inland, float phase)
{
    float2 current = .85*FireflyCurl(.32*p+float2(.036,-.051)*t)
                   + .37*FireflyCurl(.85*p+float2(-.071,.038)*t+4.2);
    // A drifting, finite-lived eddy stays inside each 9 m cell. Its velocity
    // reaches zero at the rim and before the next eddy takes its place.
    float2 grid = p/9;
    float2 cell = floor(grid);
    float life = t*.105+FireflyHash(cell+6.4);
    float2 seed = cell+floor(life)*float2(2.3,-3.1);
    float2 centre = .32+.36*float2(FireflyHash(seed),FireflyHash(seed+7.2));
    centre += (frac(life)-.5)*.13*inland;
    float2 radius = (frac(grid)-centre)*9;
    float rim = saturate(1-dot(radius,radius)/5.0);
    float spin = (FireflyHash(seed-4.7)<.5 ? -1 : 1)*sin(3.141593*frac(life));
    current += float2(-radius.y,radius.x)*rim*rim*spin*1.9;
    return current + inland*(.36+1.10*sin(phase));
}

float FireflyWavePhase(float floorY, float2 beach, float t)
{
    return floorY*2.3+dot(beach,float2(.052,.023))+.65*sin(.071*beach.y)-1.48*t;
}

// Water and wet sand sample the same grain positions at the shoreline.
float FireflyColony(float2 p)
{
    float2 axes = float2(dot(p,float2(.87,.49)),dot(p,float2(-.49,.87)));
    float bank = FireflyNoise(axes*float2(.065,.155));
    float eddy = FireflyNoise(axes*float2(.22,.36) + 4.7*bank);
    return smoothstep(.22,.78,.70*bank + .30*eddy);
}

// Both the moving water and the grains it leaves on the sand sample these banks.
float FireflyPigment(float2 worldXZ, float time)
{
    float2 p = worldXZ + float2(.045,-.029)*time;
    float bank = FireflyNoise(p*.095 + float2(17.3,-8.1));
    float flecks = FireflyNoise(p*.32 + float2(-5.4,9.2));
    return .78*bank + .22*flecks;
}

float3 FireflyTint(float3 emission, float pigment)
{
    float aqua = .68*(1-smoothstep(.19,.49,pigment));
    float violet = .72*smoothstep(.56,.86,pigment);
    // The accent pigments have unit luminance, so a hue change cannot flash brighter.
    const float3 luma = float3(.2126,.7152,.0722);
    const float3 seaGlass = float3(.055,.82,.73);
    const float3 lilac = float3(.50,.24,1.0);
    float power = dot(emission,luma);
    return emission*(1-aqua-violet) + power*(aqua*seaGlass/dot(seaGlass,luma) + violet*lilac/dot(lilac,luma));
}

// Convert a horizontal offset to a circular footprint in the current view.
// Use the narrower projected diameter so distant grains never grow into streaks.
float2x2 FireflyDiscMetric(float2 p, out float pixel)
{
    float2 dx = ddx(p), dy = ddy(p);
    float a = dot(dx,dx), b = dot(dx,dy), c = dot(dy,dy);
    pixel = sqrt(.5*(a+c+sqrt((a-c)*(a-c)+4*b*b)));
    float det = dx.x*dy.y-dx.y*dy.x;
    return float2x2(dy.y,-dy.x,-dx.y,dx.x)*(pixel/max(abs(det),1e-8));
}

float FireflyScatter(float2 q, float2 axis, float2x2 metric, float pixel, float clock, bool stranded, float wave, float excitation, bool moving)
{
    float2 cell = floor(q);
    float2 centre = lerp(.12,.88,float2(FireflyHash(cell+18.2),FireflyHash(cell-6.3)));
    float2 seed = cell + wave*float2(3.17,-5.41);
    float delay = FireflyHash(seed+51.7);
    float duration = FireflyHash(seed-14.9);
    if (moving)
    {
        // Each mote turns about its own centre with a stable handedness and speed.
        float angle = 6.2831853*(delay+clock*(duration-.5)*2.8);
        float s,c;
        sincos(angle,s,c);
        float2 orbit = .5+.35*float2(c,s);
        centre = lerp(centre,orbit,.72*sin(3.141593*clock));
    }
    float2 offset = frac(q)-centre;
    float2 worldOffset = axis*offset.x + float2(-axis.y,axis.x)*offset.y;
    float distanceToCentre = length(mul(metric,worldOffset));
    float peakRadius = 1.45*lerp(.024,.083,FireflyHash(cell+24.1));
    float gain = .15 + 2.25*pow(FireflyHash(cell-37.4),7);
    float occupied = step(.52,FireflyHash(cell+12.7));
    // Water gets a new response on the next swell, while dry grains keep
    // their timing until the stored afterglow has expired.
    float activity;
    if (stranded)
    {
        float age = 1-clock;
        float fadeStart = lerp(.04,.33,delay);
        float fadeLength = lerp(.23,.66,duration);
        activity = 1-smoothstep(fadeStart,fadeStart+fadeLength,age);
    }
    else
    {
        float onset = lerp(.17,.43,FireflyHash(cell+8.6));
        float fadeStart = lerp(.51,.70,delay);
        float fadeLength = lerp(.07,.27,duration);
        activity = smoothstep(onset,onset+.08,clock)*(1-smoothstep(fadeStart,fadeStart+fadeLength,clock));
    }
    // Lit area follows the pulse. Fade subpixel halos by their covered area.
    float radius = peakRadius*sqrt(saturate(activity*excitation));
    float aa = max(.009,.5*pixel);
    float coverage = saturate(radius/aa);
    float halo = 1-smoothstep(.55*radius-aa,radius+aa,distanceToCentre);
    return halo*coverage*coverage*gain*occupied*(1-smoothstep(.15,.58,pixel))*activity;
}

float FireflyMotes(float2 p, float2x2 metric, float span, float clock, bool stranded, float wave, float excitation, bool moving = false)
{
    // Independent, rotated populations can overlap or leave empty patches.
    float2 a = float2(dot(p,float2(.92,.392)),dot(p,float2(-.392,.92)));
    float2 b = float2(dot(p,float2(.38,.925)),dot(p,float2(-.925,.38)));
    return FireflyScatter(2.32*a,float2(.92,.392),metric,span*2.32,clock,stranded,wave,excitation,moving)
         + FireflyScatter(2.86*b+11.24,float2(.38,.925),metric,span*2.86,clock,stranded,wave,excitation,moving);
}
#endif
