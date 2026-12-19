Shader "Postmark/Surf lagoon"
{
    Properties
    {
        [NoScaleOffset] _Whitewater("Air and foam",2D)="gray" {}
        [NoScaleOffset] _BreakSections("Wave cross sections",2D)="black" {}
        _Absorption("RGB absorption per metre", Vector) = (0.48,0.105,0.115,0)
        _ClarityDistanceScale("Water clarity (distance multiplier)", Range(1,8)) = 3.5
        _ScatterColor("Deep water scattering", Color) = (0.12,0.40,0.53,1)
        [Header(Underwater View)]
        _DiveDaylightColor("Sunlit lagoon scattering", Color) = (0.19,0.57,0.83,1)
        _DiveVisibilityScale("Underwater visibility multiplier", Range(1,5)) = 2.4
        [Header(Surface)]
        _Roughness("Surface roughness", Range(0.02,0.5)) = 0.26
        _DetailStrength("Wind ripple strength", Range(0,2)) = 0.41
        _Refraction("Refraction distortion", Range(0,0.1)) = 0.018
        _FoamStrength("Shore foam", Range(0,1)) = 0.85
        _FoamWidth("Shore foam depth", Range(0.05,2)) = 0.32
        _Caustics("Shallow caustic intensity", Range(0,2)) = 1.25
        [HideInInspector] _CausticPatternFrequency("Seabed pattern frequency multiplier", Float) = 1
        _ReflectionSaturation("Sky reflection saturation", Range(0,1)) = 0.55
        _SunStrength("Sun glint strength", Range(0,2)) = 0.8
        [Header(Distant Ocean)]
        _DetailFadeStart("Fine ripple fade start (metres)", Float) = 35
        _DetailFadeEnd("Fine ripple fade end (metres)", Float) = 220
        _FarRippleStrength("Distant fine ripple remainder", Range(0,0.2)) = 0.025
        _BroadWaveStrength("Broad irregular wave slope", Range(0,0.05)) = 0.014
        _BroadWaveScale("Broad wave scale", Range(0.002,0.03)) = 0.009
        _FarSkyVariation("Broad reflection variation", Range(0,0.3)) = 0.09
        [NoScaleOffset] _Spectrum("Filtered wave slope spectrum", 2D) = "black" {}
        [HideInInspector] _PlanarReflection("Reflection", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "AboveWater"
            Tags { "LightMode"="UniversalForward" }
            // Transmission is composited explicitly: reflection never leaks the seabed through alpha.
            Blend One Zero
            ZWrite On
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Assets/scenePreview/new water/Shaders/GoodWaterWaves.hlsl"
            #include "Assets/scenePreview/new water/Shaders/GoodWaterFoamFilm.hlsl"
            TEXTURE2D(_SandElevation); SAMPLER(sampler_SandElevation);
            TEXTURE2D(_WaterPanorama); SAMPLER(sampler_WaterPanorama);
            float4x4 _WaterMirrorVP;
            float4 _WaterSkyTint, _WaterSkyRotation;
            float _HasWaterPanorama;
            float2 _ReflectionStyle;
            TEXTURECUBE(_DayNightSky); SAMPLER(sampler_DayNightSky);
            float _HasDayNightSky;
            float4 _CoralBayDaylight, _CoralBaySunDirection;
            float _HasSandElevation;
            #include "Assets/scenePreview/new water/Shaders/GoodWaterInteraction.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            float3 OceanNoiseGrad(float2 p)
            {
                float2 cell=floor(p), f=frac(p);
                // Quintic interpolation keeps slope and curvature continuous between cells.
                float2 u=f*f*f*(f*(f*6-15)+10);
                float2 du=30*f*f*(f-1)*(f-1);
                // Hash all four lattice corners using integer arithmetic, including negative cells.
                uint2 lattice=asuint((int2)cell);
                uint origin=lattice.x*1597334677u+lattice.y*3812015801u;
                uint4 h=origin+uint4(0u,1597334677u,3812015801u,1114383182u);
                h^=h>>16;
                h*=2246822519u;
                h^=h>>13;
                float4 corner=(h>>8)*(1.0/16777216.0);
                float a=corner.x,b=corner.y,c=corner.z,d=corner.w;
                float value=lerp(lerp(a,b,u.x),lerp(c,d,u.x),u.y);
                float2 gradient=float2(lerp(b-a,d-c,u.y)*du.x,lerp(c-a,d-b,u.x)*du.y);
                float2 px=ddx(p),py=ddy(p);
                float filter=exp(-2*(dot(px,px)+dot(py,py)));
                return float3(lerp(0.5,value,filter),gradient*filter);
            }
            float FarBlend(float distanceToCamera)
            {
                return smoothstep(_DetailFadeStart,max(_DetailFadeStart+1,_DetailFadeEnd),distanceToCamera);
            }
            float3 BroadOcean(float2 p)
            {
                float2 q=p*_BroadWaveScale-float2(0.007,0.002)*_GWTime;
                float2x2 r=float2x2(0.8,-0.6,0.6,0.8);
                float3 a=OceanNoiseGrad(q);
                float3 b=OceanNoiseGrad(mul(r,q)*0.47+float2(17.3,9.2)+float2(0.002,-0.004)*_GWTime);
                // No short looping tile in the far field: 100?C250m irregular, overlapping patches.
                return float3(a.x*0.65+b.x*0.35,(a.yz*0.65+mul(b.yz,r)*0.35)*_BroadWaveStrength);
            }
            #include "SurfBreak.hlsl"
            float3 WorldAt(float2 uv, float depth)
            {
                #if !UNITY_REVERSED_Z
                depth=lerp(UNITY_NEAR_CLIP_VALUE,1,depth);
                #endif
                return ComputeWorldSpacePosition(uv,depth,UNITY_MATRIX_I_VP);
            }
            // Cross-fading independent slope fields lets patches grow and relax locally.
            // Sample in world space and filter each scale by the actual pixel footprint.
            float3 LakeRipples(float2 p)
            {
                float2x2 rot=float2x2(0.6,-0.8,0.8,0.6);
                float t=_GWTime*1.22;
                float2 warp=float2(sin(dot(p,float2(.043,.029))+t*.31),
                                   cos(dot(p,float2(-.025,.052))-t*.27));
                float2 q=p*.24+warp*.53;
                float3 fine=OceanNoiseGrad(q+float2(.046,-.038)*t);
                float2 broadUV=p*.067+float2(.37*warp.y,-.29*warp.x);
                float3 broad=OceanNoiseGrad(mul(rot,broadUV)+float2(-4.6,18.9)+float2(-.033,.025)*t);
                return float3(broad.x-.5,fine.yz*.035+mul(broad.yz,rot)*.027);
            }
            #include "Assets/CoralBayNext/Shaders/IslandWind.hlsl"
            float3 RippleNormal(float2 p, float coast, out float variance, out float lakeSheen, out float broadTone)
            {
                float distanceToCamera=length(float3(p.x-_WorldSpaceCameraPos.x,_SeaLevel-_WorldSpaceCameraPos.y,p.y-_WorldSpaceCameraPos.z));
                float farBlend=FarBlend(distanceToCamera);
                float2 slope=0;
                variance=0;
                // Three differently rotated/scaled/advected bands. RG = mean slope, B = second moment.
                // The texture's float mip pyramid averages both; unresolved ripples broaden the BRDF.
                float2x2 rotation=float2x2(0.8,-0.6,0.6,0.8);
                float2x2 rotation2=float2x2(0.3846,0.9231,-0.9231,0.3846);
                float2 localDrift=float2(sin(_GWTime*0.17),cos(_GWTime*0.13));
                float2 u0=p/32+localDrift*0.013;
                float2 u1=mul(rotation,p)/19.73+localDrift.yx*0.019+0.371;
                float2 u2=mul(rotation2,p)/7.91+localDrift*0.026+0.713;
                if (_CoralBayUltraQuality>.5)
                {
                    float4 wind=CoralWind(float2(.92,.392));
                    float2 drift=wind.xy*_GWTime*wind.w;
                    u1-=mul(rotation,drift)*.009;
                    u2-=mul(rotation2,drift)*.014;
                    // Short crests bend together in wind packets. Fade their slope before it aliases.
                    float along=dot(p,wind.xy), across=dot(p,float2(-wind.y,wind.x));
                    float phase=along*9.6+1.3*sin(across*1.4+along*.62)-_GWTime*wind.w*3.2;
                    float packet=.5+.5*sin(along*.84+across*.36-_GWTime*wind.w*.54);
                    float amplitude=.045*_DetailStrength*wind.z*_WaveScale*(.3+.7*packet);
                    float resolved=1-smoothstep(.65,2.8,fwidth(phase));
                    slope+=wind.xy*amplitude*resolved*cos(phase);
                    variance+=.5*amplitude*amplitude*(1-resolved*resolved);
                }
                float3 s0=SAMPLE_TEXTURE2D(_Spectrum,sampler_Spectrum,u0).rgb;
                float3 s1=SAMPLE_TEXTURE2D(_Spectrum,sampler_Spectrum,u1).rgb;
                float3 s2=SAMPLE_TEXTURE2D(_Spectrum,sampler_Spectrum,u2).rgb;
                float v0=lerp(1,min(_FarRippleStrength,.075),farBlend)*(1-smoothstep(250,900,distanceToCamera));
                float v1=1-smoothstep(_DetailFadeStart*0.7,_DetailFadeEnd*0.65,distanceToCamera);
                float v2=1-smoothstep(_DetailFadeStart*0.35,_DetailFadeEnd*0.35,distanceToCamera);
                float rippleStrength=_DetailStrength*lerp(0.25,.78,coast);
                slope+=(s0.xy*v0+mul(s1.xy,rotation)*(0.62*v1)+mul(s2.xy,rotation2)*(0.26*v2))*rippleStrength;
                // Removed detail becomes unresolved roughness; fading never creates a mirror ring.
                variance+=(max(0,s0.z-dot(s0.xy,s0.xy)*v0*v0)+max(0,s1.z-dot(s1.xy,s1.xy)*v1*v1)*0.3844+max(0,s2.z-dot(s2.xy,s2.xy)*v2*v2)*0.0676)*rippleStrength*rippleStrength;
                float3 broad=BroadOcean(p);
                broadTone=broad.x;
                slope+=broad.yz*lerp(0.12,1,farBlend);
                float offshore=1-saturate(coast);
                float3 lake=LakeRipples(p);
                slope+=offshore*lake.yz;
                lakeSheen=offshore*lake.x;
                return normalize(float3(-slope.x,1,-slope.y));
            }
            float3 LagoonSky(float3 ray,float roughness)
            {
                float3 sky;
                if(_HasWaterPanorama>0.5)
                {
                    float2 cs=_WaterSkyRotation.xy;
                    float2 xz=float2(dot(ray.xz,cs),dot(ray.xz,float2(-cs.y,cs.x)));
                    float2 uv=float2(0.5-atan2(xz.y,xz.x)/TWO_PI,0.5+asin(clamp(ray.y,-1,1))/PI);
                    // Explicit gradients keep the panorama's longitude seam from blurring.
                    float2 dx=ddx(uv),dy=ddy(uv);
                    dx.x-=round(dx.x); dy.x-=round(dy.x);
                    sky=SAMPLE_TEXTURE2D_GRAD(_WaterPanorama,sampler_WaterPanorama,uv,dx,dy).rgb
                        *_WaterSkyTint.rgb;
                }
                else if (_HasDayNightSky > 0.5)
                    sky=SAMPLE_TEXTURECUBE_LOD(_DayNightSky,sampler_DayNightSky,ray,roughness*5).rgb;
                else
                {
                    // Before Play the island clock has not captured its sky cube.
                    // A missing probe otherwise leaves a black strip wherever the
                    // distorted reflection ray leaves the planar render target.
                    sky=GlossyEnvironmentReflection(ray,roughness,1);
                    float3 horizon=lerp(float3(.42,.68,.85),float3(.097,.43,.87),saturate(ray.y*2));
                    float3 daylight=lerp(float3(.007,.126,.162),horizon,smoothstep(-.16,.014,ray.y));
                    sky=lerp(daylight,sky,smoothstep(.001,.045,dot(sky,float3(.21,.72,.07))));
                }
                return sky;
            }
            float3 LagoonReflection(float3 world,float3 view,float3 ray,float roughness)
            {
                float3 sky=LagoonSky(ray,roughness);
                if(_HasReflection<0.5) return sky;
                float3 plane=float3(world.x,_SeaLevel,world.z);
                float3 flatRay=reflect(-view,float3(0,1,0));
                float reach=clamp(distance(world,_WorldSpaceCameraPos)*0.15,0.6,12);
                float4 clip=mul(_WaterMirrorVP,float4(plane+(ray-flatRay)*reach,1));
                float2 uv=0.5+0.5*clip.xy/max(0.001,clip.w);
                float2 edge=min(uv,1-uv);
                float inside=smoothstep(0,0.022,min(edge.x,edge.y))*step(0.001,clip.w);
                // Filter the wave-distorted footprint, including thin reflected posts at grazing angles.
                float footprintScale = 1 + roughness * roughness;
                float4 planar=SAMPLE_TEXTURE2D_GRAD(_PlanarReflection,sampler_PlanarReflection,saturate(uv),
                    ddx(uv)*footprintScale,ddy(uv)*footprintScale);
                // The panorama is infinitely distant. Only objects in the mirror target
                // contribute parallax or occlude the directional sky lookup.
                float3 background=sky*(1-planar.a);
                float3 composite=max(_HasWaterPanorama,_HasDayNightSky)>.5
                    ? planar.rgb+background : max(planar.rgb,background);
                return lerp(sky,composite,inside);
            }
            float SunGlitter(float2 world,float3 n,float3 view,float3 light,float slopeVariance)
            {
                float2 az=light.xz;
                az=dot(az,az)>0.0001 ? normalize(az) : float2(0,1);
                float2 crossSun=float2(-az.y,az.x);
                float2 q=float2(dot(world,crossSun)*0.72,dot(world,az)*2.9);
                float3 r=OceanNoiseGrad(q+float2(0.15,-0.44)*_GWTime);
                float3 s=OceanNoiseGrad(q*1.83+float2(-0.23,0.31)*_GWTime+9.7);
                float2 facet=crossSun*(0.043*r.y+0.021*s.y)+az*(0.115*r.z+0.048*s.z);
                float3 h=SafeNormalize(view+light);
                float3 tilted=normalize(n+float3(facet.x,0,facet.y));
                float3 axis=normalize(float3(crossSun.x,0,crossSun.y)-tilted*dot(tilted.xz,crossSun));
                float2 error=float2(dot(h,axis),dot(h,cross(tilted,axis)));
                float2 width=float2(0.018,0.029)*lerp(0.7,1.6,_Roughness);
                float2 footprint=0.25*(ddx(error)*ddx(error)+ddy(error)*ddy(error));
                float2 variance=width*width+min(footprint,0.01)+min(slopeVariance,0.012)*0.18;
                float energy=width.x*width.y*rsqrt(variance.x*variance.y);
                float lobe=exp2(-1.443*dot(error*error,rcp(variance)));
                float incidence=saturate(dot(tilted,light));
                return 2.0*energy*lobe*sqrt(incidence)*smoothstep(-0.015,0.08,light.y);
            }
            #include "Assets/scenePreview/new water/Shaders/GoodWaterFocusedSun.hlsl"
            #include "Assets/scenePreview/new water/Shaders/GoodWaterDiveOptics.hlsl"
            #include "Assets/scenePreview/new water/Shaders/GoodWaterCutouts.hlsl"
            float _ScatterSamples;
            // A short screen-space trace gives the underside a reflection of nearby
            // submerged objects. Off-screen rays see the same water as the horizon.
            float3 DiveReflection(float3 origin, float3 ray, float3 waterLight)
            {
                float3 start = origin + ray * .05;
                float3 result = waterLight;
                [loop] for (int stepIndex=1; stepIndex<=6; stepIndex++)
                {
                    float reach = .55 * stepIndex * stepIndex;
                    float3 probe = start + ray * reach;
                    float4 screen = ComputeScreenPos(TransformWorldToHClip(probe));
                    float2 uv = screen.xy / max(.001,screen.w);
                    if (screen.w <= _ProjectionParams.y || any(uv <= 0) || any(uv >= 1)) break;
                    float2 depthUV = ClampAndScaleUVForBilinear(UnityStereoTransformScreenSpaceTex(uv),_CameraDepthTexture_TexelSize.xy);
                    float raw = SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture,sampler_PointClamp,depthUV,0).r;
                    if (raw == UNITY_RAW_FAR_CLIP_VALUE) continue;
                    float3 hit = WorldAt(uv,raw);
                    if (hit.y >= origin.y || dot(hit-start,ray) < 0) continue;
                    float error = length(cross(hit-start,ray));
                    float weight = (1-smoothstep(.15,.25+.06*reach,error)) * saturate(20*min(min(uv.x,1-uv.x),min(uv.y,1-uv.y)));
                    if (weight > .01)
                    {
                        float2 colorUV = ClampAndScaleUVForBilinear(UnityStereoTransformScreenSpaceTex(uv),_CameraOpaqueTexture_TexelSize.xy);
                        float3 scene = SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture,sampler_CameraOpaqueTexture,colorUV,0).rgb;
                        result = lerp(waterLight,DiveTransmit(scene,waterLight,length(hit-start)),weight);
                        break;
                    }
                }
                return result;
            }
            half4 WaterUnderside(Varyings i, float2 uv, float3 view)
            {
                float variance, sheen, tone;
                float3 ripple = RippleNormal(i.rest, i.coast.x, variance, sheen, tone);
                float2 shoreUV = (AuthoredShoreXZ(i.world.xz) + float2(64,32)) / 128;
                float shelfDepth = i.world.y - _SeaLevel - SAMPLE_TEXTURE2D_LOD(_BeachHeight,sampler_BeachHeight,shoreUV,0).r;
                float2 chop = ShoalRippleSlope(i, shelfDepth);
                float3 n = -normalize(i.normal + float3(ripple.x, 0, ripple.z) + float3(-chop.x,0,-chop.y));
                float3 ray = -view;
                float cosine = saturate(dot(n, view));
                float sin2Air = 1.333 * 1.333 * (1 - cosine * cosine);
                float3 airRay = refract(ray, n, 1.333);
                float3 sky = LagoonSky(normalize(airRay + float3(0,.001,0)), .06);
                // Include visible architecture in the window. A depth hit must lie in air.
                float2 shifted = uv + mul((float3x3)UNITY_MATRIX_V, n - float3(0,-1,0)).xy * _Refraction;
                float2 sampleUV = saturate(shifted);
                float raw = SampleSceneDepth(sampleUV);
                float3 above = WorldAt(sampleUV, raw);
                if (raw != UNITY_RAW_FAR_CLIP_VALUE && above.y > i.world.y + .03)
                    sky = SampleSceneColor(sampleUV);
                else if (raw == UNITY_RAW_FAR_CLIP_VALUE && max(_HasWaterPanorama,_HasDayNightSky) < .5)
                    sky = SampleSceneColor(sampleUV);
                Light sun = GetMainLight();
                float3 bounce = reflect(ray,n);
                float transmission = (1 - smoothstep(.92, 1, sin2Air)) * .98;
                float3 reflected = DiveWaterLight(bounce, 1, sun, 0);
                if (transmission < .95)
                    reflected = DiveReflection(i.world, bounce, reflected);
                float3 exitLight = lerp(reflected, sky, transmission);
                float path = distance(i.world, _WorldSpaceCameraPos);
                float3 waterEntry = _WorldSpaceCameraPos;
                if (_GWCutCount > 0) path = WaterPathFromEye(waterEntry, ray, path);
                float3 waterLight = DiveWaterLight(ray, max(0, _DiveCameraLevel - waterEntry.y), sun, Luminance(sun.color));
                float3 shafts = DiveLightShafts(waterEntry,ray,path,sun);
                return half4(DiveTransmit(exitLight, waterLight*(1+shafts), path), 1);
            }

            half4 Frag(SurfVaryings surf):SV_Target
            {
                Varyings i=surf.water;
                const float contactBand = 0.34;
                float gap = WaterCutEdgeDistance(i.world, contactBand);
                if (gap <= 0) discard;
                float cutFoam = 0;
                if (gap < contactBand)
                {
                    float2 p = i.world.xz + _GWTime * float2(.075, -.046);
                    float swell = QuietHeight(i.rest, _GWTime) - QuietHeight(i.rest, _GWTime - .75);
                    float load = saturate(_WaveScale * (smoothstep(-.006, .01, swell) * (1-i.coast.x) + i.coast.z));
                    float2 warp = float2(FoamNoise(p*1.8), FoamNoise(p*1.6+12));
                    float patch = FoamNoise(p*1.15 + warp);
                    float eddy = FoamNoise(p*6 + 2.4*warp);
                    float reach = (.06 + .28*load) * (.45 + .55*patch);
                    float band = 1-smoothstep(0, reach, gap);
                    // Detached curls with clear water between them, even at the wall.
                    float lace = 1-smoothstep(.035,.17,abs(eddy-.54));
                    cutFoam = band * smoothstep(.44,.72,patch) * (.10+.90*lace) * (.22+.66*load);
                }
                float2 uv=GetNormalizedScreenSpaceUV(i.positionCS);
                float3 view=GetWorldSpaceNormalizeViewDir(i.world);
                if (_WorldSpaceCameraPos.y < _SeaLevel && dot(view, i.normal) < 0 && surf.wave.x < .01)
                {
                    half4 underside = WaterUnderside(i, uv, view);
                    Light light = GetMainLight();
                    half3 foamLight = max(SampleSH(float3(0,1,0)), 0) + light.color * saturate(light.direction.y);
                    underside.rgb = lerp(underside.rgb, half3(.56,.78,.8) * foamLight, saturate(cutFoam * _FoamStrength * .65));
                    return underside;
                }
                float raw=SampleSceneDepth(uv);
                float3 bottom=WorldAt(uv,raw);
                float shallowOptics = smoothstep(0.01, 0.22, max(0, i.world.y - bottom.y));
                float waterEye=-TransformWorldToView(i.world).z;
                float depthEye=-TransformWorldToView(bottom).z;
                float thickness=max(0,depthEye-waterEye);
                float slopeVariance,lakeSheen,broadTone;
                float3 ripple=RippleNormal(i.rest,i.coast.x,slopeVariance,lakeSheen,broadTone);
                float4 disturbance=ContactWave(i.world.xz);
                float3 interaction=ObjectInteraction(i,disturbance.w);
                float3 macro=normalize(i.normal);
                // Let the newly raised whitewater lobes catch the light
                // without changing the folded barrel's authored normals.
                float3 rollerNormal=SafeNormalize(cross(ddy(i.world),ddx(i.world)));
                if(dot(rollerNormal,macro)<0)rollerNormal=-rollerNormal;
                macro=normalize(lerp(macro,rollerNormal,max(.61*surf.whitewater.x,.78*surf.whitewater.z)));
                float shelfDepth=max(0,i.world.y-_SeaLevel-SAMPLE_TEXTURE2D_LOD(_BeachHeight,sampler_BeachHeight,(AuthoredShoreXZ(i.world.xz)+float2(64,32))/128,0).r);
                float foamDepth=shelfDepth;
                float2 beachUV=SandHistoryUV(i.world.xz);
                if (_HasSandElevation>0 && all(beachUV>0) && all(beachUV<1))
                {
                    float ground=SAMPLE_TEXTURE2D_LOD(_SandElevation,sampler_SandElevation,beachUV,0).r;
                    if (ground<50000) foamDepth=max(0,i.world.y-ground);
                }
                float3 detail=float3(ripple.x/max(0.1,ripple.y)-disturbance.y,0,ripple.z/max(0.1,ripple.y)-disturbance.z);
                detail.xz -= interaction.yz + ShoalRippleSlope(i,foamDepth)*(1-smoothstep(24,65,distance(i.world,_WorldSpaceCameraPos)));
                float3 n=normalize(macro+detail-dot(detail,macro)*macro);
                n=BarrelNormal(surf,macro,n);
                // Wind chop on the deep shelf only. Filter the smallest
                // creases away before they become sub-pixel at the horizon.
                float rangeToEye=distance(i.world,_WorldSpaceCameraPos);
                float offshore=max(smoothstep(1.3,5.5,shelfDepth),1-smoothstep(-47,-29,i.rest.y));
                float chopWeight=.27*offshore*(1-smoothstep(21,79,rangeToEye));
                chopWeight*=1-.81*surf.wave.x*(1-smoothstep(6,12,abs(surf.front.x)));
                float2 windUV=float2(.062*i.rest.x+.04*i.rest.y,.13*i.rest.y-.024*i.rest.x);
                float2 chop=Lace(windUV+float2(.18,.33)*_SurfDrift).rg-.5;
                float2 crossChop=Lace(2.32*windUV.yx+.32*chop+float2(-.47,.28)*_SurfDrift).gr-.5;
                float2 windSlope=float2(.69,1.04)*(chop+.29*crossChop);
                n=normalize(n+float3(windSlope.x,0,windSlope.y)*chopWeight);
                if (dot(n,view)<0) n=-n;
                n=normalize(lerp(float3(0,1,0),n,saturate(thickness*2)));
                // Ease distortion to zero where the water touches opaque geometry.
                // A level surface has no ripple distortion, even with a pitched camera.
                float blend=smoothstep(0,0.12,thickness);
                if (_FoamRelief>0 && _HasSandElevation>0 && all(beachUV>0) && all(beachUV<1))
                    blend*=smoothstep(0,.065,foamDepth);
                float2 offset=mul((float3x3)UNITY_MATRIX_V,n-float3(0,1,0)).xy
                    *_Refraction*saturate(thickness*.3)*blend/max(1,waterEye*.015);
                float2 refractUV=saturate(uv+offset);
                float candidateRaw=SampleSceneDepth(refractUV);
                float3 candidate=WorldAt(refractUV,candidateRaw);
                // Reject a displaced lookup that crosses a silhouette (e.g. deck to seabed).
                float candidateEye=-TransformWorldToView(candidate).z;
                float tolerance=.12+.18*thickness;
                if (candidateEye<=waterEye || candidate.y>i.world.y+.025 || abs(candidateEye-depthEye)>tolerance)
                    refractUV=uv;
                else
                {
                    bottom=candidate;
                    raw=candidateRaw;
                }
                // Measure the actual world-space path. Eye-Z divided by a reversed camera axis
                // previously exaggerated absorption, hiding the seabed even in shallow water.
                float travel=min(200,distance(bottom,i.world));
                // A distant coral or seabed sample is still a real receiver. Substitute the
                // shore estimate only for clear depth or geometry above the waterline.
                float skyDepth=raw==UNITY_RAW_FAR_CLIP_VALUE ? 1.0 : 0.0;
                float missedFloor=i.coast.x*max(skyDepth,
                    smoothstep(0.03,0.35,bottom.y-i.world.y));
                float3 through=refract(-view,n,0.75);
                travel=lerp(travel,shelfDepth/max(0.24,-through.y),missedFloor);
                shallowOptics=lerp(shallowOptics,smoothstep(0.015,0.24,shelfDepth),missedFloor);
                float bottomDepth=max(0,i.world.y-bottom.y);
                float3 extinction=_Absorption.rgb/max(1.0,_ClarityDistanceScale);
                float3 transmission=exp(-extinction*travel*float3(1.17,1,1.08));
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                float daylight=saturate(sun.direction.y*3+0.15);
                // The main directional light becomes the moon at night. Use solar time for caustics and foam.
                if (_HasDayNightSky > 0.5) daylight = _CoralBayDaylight.x;
                float ambientScale = lerp(1, lerp(0.15,1,daylight), _HasDayNightSky);
                float scatterLight=1;
                // Integrate shadow visibility along the visible water column. Samples near
                // the surface carry more weight as transmission falls along the view ray.
                if (_ScatterSamples>0 && daylight>.01 && travel>.04 && i.coast.x>.01)
                {
                    int count=(int)_ScatterSamples;
                    float path=min(travel,8);
                    float3 pathDir=missedFloor>.5 ? through : (bottom-i.world)/max(.001,distance(bottom,i.world));
                    float weightSum=0, litSum=0;
                    [loop] for (int s=0;s<count;s++)
                    {
                        float d=(s+.5)*path/count;
                        float weight=exp(-extinction.g*d);
                        litSum+=weight*MainLightRealtimeShadow(TransformWorldToShadowCoord(i.world+pathDir*d));
                        weightSum+=weight;
                    }
                    scatterLight=lerp(1,litSum/max(.001,weightSum),saturate(i.coast.x));
                }
                float3 scatter=lerp(_ScatterColor.rgb,float3(.003,.227,.371),.41)*(0.22*ambientScale+sun.color*daylight*.8*scatterLight);
                scatter += NightWaterAmbient();
                float3 sceneBehindWater=SampleSceneColor(refractUV);
                float3 seabed=sceneBehindWater;
                seabed=lerp(seabed,float3(0.53,0.52,0.39)*(0.24*ambientScale+0.76*daylight),missedFloor);
                seabed *= max(.25,1 + SeabedCaustics(bottom,bottomDepth,missedFloor,sun));
                float3 transmitted=seabed*transmission+scatter*(1-transmission)*(1+0.065*lakeSheen*daylight);
                float lipLight=daylight*sun.shadowAttenuation;
                float nv=saturate(dot(n,view));
                float fresnel=0.02037+0.97963*pow(1-nv,5);
                float reflectionWeight=fresnel*shallowOptics;
                if (_ReflectionStyle.x>0)
                {
                    // Soften the contour over a narrow Fresnel band; filter subpixel ripples too.
                    float halfWidth=max(lerp(.045,.015,_ReflectionStyle.x), .5*fwidth(reflectionWeight));
                    reflectionWeight=lerp(smoothstep(_ReflectionStyle.y-halfWidth,_ReflectionStyle.y+halfWidth,reflectionWeight),reflectionWeight,surf.wave.x);
                }
                float3 reflectedDir=reflect(-view,n);
                // At grazing angles the unresolved facets mix sky with the
                // blue of adjacent waves, rather than mirroring whole clouds.
                float openSea=offshore*smoothstep(18,64,rangeToEye);
                reflectionWeight*=1-.28*chopWeight;
                slopeVariance+=.016*chopWeight*(.75+abs(chop.y));
                float3 normalDx=ddx(n),normalDy=ddy(n);
                float pixelVariance=0.25*(dot(normalDx,normalDx)+dot(normalDy,normalDy));
                float alphaSquared=max(0.0001,pow(_Roughness,4)+slopeVariance*0.5+min(0.04,pixelVariance));
                float filteredRoughness=pow(alphaSquared,0.25);
                float3 reflection=LagoonReflection(i.world,view,reflectedDir,filteredRoughness);
                reflection=lerp(dot(reflection,float3(0.2126,0.7152,0.0722)).xxx,reflection,_ReflectionSaturation);
                float distantBlend=FarBlend(distance(_WorldSpaceCameraPos,i.world));
                reflection*=1+(broadTone-0.5)*_FarSkyVariation*distantBlend;
                float haze=smoothstep(135,560,distance(i.world,_WorldSpaceCameraPos));
                float3 seaSky=float3(.022,.184,.322)*(.92+.27*broadTone+.15*chop.x)*ambientScale;
                reflection=lerp(reflection,seaSky,openSea*.76);
                reflection=lerp(reflection,float3(.27,.628,.856),.46*haze);
                float3 halfVector=SafeNormalize(view+sun.direction);
                float nh=saturate(dot(n,halfVector)),nl=saturate(dot(n,sun.direction));
                float a2=alphaSquared;
                float denom=nh*nh*(a2-1)+1;
                float distribution=a2/(PI*denom*denom+0.000001);
                float geometry=0.5/max(0.01,nl*sqrt(nv*nv*(1-a2)+a2)+nv*sqrt(nl*nl*(1-a2)+a2));
                float fh=0.02037+0.97963*pow(1-saturate(dot(view,halfVector)),5);
                float specularEnergy=distribution*geometry*fh*nl*_SunStrength;
                float glints=SunGlitter(i.rest,n,view,sun.direction,slopeVariance)*_SunStrength;
                float3 specular=(0.055*specularEnergy/(1+specularEnergy)+glints)*sun.color*sun.shadowAttenuation;
                float2 foam=0;
                if (_FoamRelief>0) foam.x=CloudWash(i.world.xz-_BeachOrigin.xy,foamDepth,_FoamWidth,i.coast,_WaveScale);
                else foam=LagoonFoam(i,foamDepth);
                float contact=max(interaction.x,cutFoam);
                float coverage=saturate(_FoamStrength*max(BeachFoam(surf.whitewater,foamDepth,foam.x),contact));
                // Broad, separated sky reflections match the island lagoons.
                float band=smoothstep(.19,.26,reflectionWeight);
                float gloss=lerp(reflectionWeight,band*.72,.36*(1-openSea));
                float3 color=lerp(transmitted,reflection,gloss)+specular*shallowOptics*.63;
                float deep=smoothstep(3,12,travel)*smoothstep(.2,.8,offshore);
                float3 blue=lerp(float3(.003,.146,.31),float3(.019,.395,.53),saturate(broadTone+.79*chop.x));
                float shelf=smoothstep(.7,4.5,travel)*shallowOptics;
                color=lerp(color,blue*ambientScale,.22*shelf+deep*(.18+.21*openSea));
                [branch] if (surf.wave.x+surf.wave.z > .001) color=BreakingWater(surf,color,n,view,sun.direction,specular,reflection);
                float lightSide=saturate(foam.y+0.16*dot(macro,sun.direction));
                float3 foamColor=lerp(float3(0.36,0.59,0.64),float3(1.18,1.21,1.16),lightSide);
                float3 foamLight=0.25*ambientScale+sun.color*0.82*lipLight;
                // Match the diffuse lighting of foam deposited on the adjacent sand
                // as the main light changes from sunlight to moonlight.
                float nightWeight=saturate(_CoralBayDaylight.y)*(1-saturate(_CoralBayDaylight.x));
                float3 nightFoamLight=max(SampleSH(macro),0)
                    +sun.color*saturate(dot(macro,sun.direction))*sun.shadowAttenuation;
                foamLight=lerp(foamLight,nightFoamLight,nightWeight);
                if (_FoamRelief>0 || surf.whitewater.y>0)
                {
                    // Keep holes anchored across the water/sand boundary.
                    float film=SandcastleFoam(i.world.xz-_ShoreRegion.xy,coverage);
                    float detailWeight=_FoamRelief>0 ? 1 : smoothstep(0,.12,surf.whitewater.y);
                    coverage=lerp(coverage,film,detailWeight);
                    foamColor=lerp(foamColor,SandcastleFoamColor,detailWeight);
                    foamLight=max(foamLight,float3(.75,.9,.95)*daylight*detailWeight);
                    // Match the warmer diffuse print left on exposed sand.
                    float thin=surf.whitewater.z*(1-smoothstep(.12,1.1,foamDepth));
                    foamLight=lerp(foamLight,min(foamLight,float3(.84,.77,.68)),thin*daylight);
                }
                foamLight=max(foamLight,float3(.72,.81,.86)*daylight*smoothstep(.08,.55,contact));
                if (_FoamRelief<=0)
                {
                    color=lerp(color,foamColor*foamLight,coverage);
                }
                color=MixFog(color,i.fog);
                color=lerp(sceneBehindWater,color,blend);
                if (_FoamRelief>0)
                    color=lerp(color,MixFog(foamColor*foamLight,i.fog),coverage);
                return half4(color,1);
            }
            ENDHLSL
        }
        UsePass "GoodWater/Physical Lagoon/WATERCOLUMN"
        // Preserve GoodWater's strand buffers and local window, sampling the
        // same displaced water and incoming whitewater as the visible pass.
        Pass
        {
            Name "ShoreHistory"
            Tags { "LightMode"="GoodWaterShoreHistory" }
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShoreVertex
            #pragma fragment UpdateHistory
            #include "Assets/scenePreview/new water/Shaders/GoodWaterWaves.hlsl"
            #include "SurfBreak.hlsl"
            TEXTURE2D(_PreviousShore); SAMPLER(sampler_PreviousShore);
            TEXTURE2D(_IslandShore); SAMPLER(sampler_IslandShore);
            float4 _HistoryWindow, _OldWindow;
            TEXTURE2D(_SandElevation); SAMPLER(sampler_SandElevation);
            float _DryStep;

            SurfVaryings ShoreVertex(Attributes input)
            {
                SurfVaryings surf = Vert(input);
                Varyings o = surf.water;
                float2 uv = _HistoryWindow.z>0 ? (o.world.xz-_HistoryWindow.xy)*_HistoryWindow.z : SandHistoryUV(o.world.xz);
                float2 clipXY = uv * 2 - 1;
                #if UNITY_UV_STARTS_AT_TOP
                    clipXY.y = -clipXY.y;
                #endif
                o.positionCS = float4(clipXY, 0.5, 1);
                surf.water=o;
                return surf;
            }

            float4 UpdateHistory(SurfVaryings surf) : SV_Target
            {
                Varyings i=surf.water;
                float2 uv = SandHistoryUV(i.world.xz);
                float2 previousUV=uv;
                bool seed=false;
                if (_HistoryWindow.z>0)
                {
                    previousUV=(i.world.xz-_OldWindow.xy)*_OldWindow.z;
                    seed=_OldWindow.z<=0 || any(previousUV<=0) || any(previousUV>=1);
                }
                float4 old = seed ? SAMPLE_TEXTURE2D_LOD(_IslandShore,sampler_IslandShore,uv,0)
                    : SAMPLE_TEXTURE2D_LOD(_PreviousShore,sampler_PreviousShore,previousUV,0);
                if (_HistoryWindow.z>0) uv=(i.world.xz-_HistoryWindow.xy)*_HistoryWindow.z;
                float ground = SAMPLE_TEXTURE2D_LOD(_SandElevation, sampler_SandElevation, uv, 0).r;
                float depth = i.world.y - ground;
                if (depth <= 0)
                    return float4(old.r,max(0,old.g-(seed ? 0 : _DryStep)),0,old.a);

                // Deposit only the foam that crossed this texel. Keep its footprint as the
                // water thins; deeper water clears the print when the next bore covers it.
                float2 foam=0;
                if (_FoamRelief>0)
                    foam.x=CloudWash(i.world.xz-_BeachOrigin.xy,depth,_FoamWidth,i.coast,_WaveScale);
                else foam=LagoonFoam(i,depth);
                foam.x=BeachFoam(surf.whitewater,depth,foam.x);
                float pickup=1-smoothstep(0.12,0.50,depth);
                float deposited=foam.x*pickup;
                float retained=old.r*old.g*(1-smoothstep(0.07,0.40,depth));
                return float4(max(deposited,retained),1,depth,deposited>=retained ? foam.y : old.a);
            }
            ENDHLSL
        }
        UsePass "GoodWater/Physical Lagoon/OBJECTWATERHEIGHT"
        UsePass "GoodWater/Physical Lagoon/OBJECTCROSSINGS"
        UsePass "GoodWater/Physical Lagoon/OBJECTDISTANCEX"
        UsePass "GoodWater/Physical Lagoon/OBJECTDISTANCEZ"
        UsePass "GoodWater/Physical Lagoon/SUNLIGHTSURFACE"
        UsePass "GoodWater/Physical Lagoon/FOCUSSUNLIGHT"
    }
}
