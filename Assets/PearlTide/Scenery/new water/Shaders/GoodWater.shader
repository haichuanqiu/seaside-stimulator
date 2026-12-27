Shader "PearlTide/GoodWater/Physical Lagoon"
{
    Properties
    {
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
            #pragma multi_compile _ PEARL_WEB_LITE
            #pragma target 3.5
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "GoodWaterWaves.hlsl"
            #include "GoodWaterFoamFilm.hlsl"
            TEXTURE2D(_SandElevation); SAMPLER(sampler_SandElevation);
            TEXTURE2D(_WaterPanorama); SAMPLER(sampler_WaterPanorama);
            float4x4 _WaterMirrorVP;
            float4 _WaterSkyTint, _WaterSkyRotation;
            float _HasWaterPanorama;
            float2 _ReflectionStyle;
            TEXTURECUBE(_DayNightSky); SAMPLER(sampler_DayNightSky);
            float _HasDayNightSky;
            float4 _PearlTideDaylight, _PearlTideSunDirection;
            float _HasSandElevation;
            #include "GoodWaterInteraction.hlsl"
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
            Varyings Vert(Attributes input) { return WaterVertex(input); }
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
            #include "Assets/PearlTide/Shaders/IslandWind.hlsl"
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
                if (_PearlTideUltraQuality>.5)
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
                float v0=lerp(1,_FarRippleStrength,farBlend)*(1-smoothstep(250,900,distanceToCamera));
                float v1=1-smoothstep(_DetailFadeStart*0.7,_DetailFadeEnd*0.65,distanceToCamera);
                float v2=1-smoothstep(_DetailFadeStart*0.35,_DetailFadeEnd*0.35,distanceToCamera);
                float rippleStrength=_DetailStrength*lerp(0.36,1,coast);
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
                else sky=GlossyEnvironmentReflection(ray,roughness,1);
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
                float3 composite=planar.rgb+sky*(1-planar.a)*max(_HasWaterPanorama,_HasDayNightSky);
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
            #include "GoodWaterFocusedSun.hlsl"
            #include "GoodWaterDiveOptics.hlsl"
            #include "GoodWaterCutouts.hlsl"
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

            half4 Frag(Varyings i):SV_Target
            {
                #if defined(PEARL_WEB_LITE)
                // One depth lookup and one opaque-color lookup. Keep boat/room cutouts,
                // depth tint, moving normals, sky reflection and a soft edge at shore.
                clip(WaterCutEdgeDistance(i.world, .1) - .0001);
                float2 pixel = GetNormalizedScreenSpaceUV(i.positionCS);
                float3 eyeDir = GetWorldSpaceNormalizeViewDir(i.world);
                float2 drift = float2(sin(_GWTime * .17), cos(_GWTime * .13)) * .013;
                float2 waves = SAMPLE_TEXTURE2D(_Spectrum,sampler_Spectrum,i.rest / 32 + drift).xy;
                float3 normal = normalize(i.normal - float3(waves.x,0,waves.y)*_DetailStrength);
                float facing = dot(normal,eyeDir);
                float3 bounce = reflect(-eyeDir,normal);
                float3 skyColor = LagoonSky(facing < 0 ? -eyeDir : bounce, .29);
                if (dot(i.normal,eyeDir) < 0) return half4(lerp(_ScatterColor.rgb, skyColor, .62),1);
                float rawDepth = SampleSceneDepth(pixel);
                float metres = min(60, distance(i.world,WorldAt(pixel,rawDepth)));
                float shore = smoothstep(0,.16,metres);
                float3 transmittance = exp(-_Absorption.rgb * metres / max(1,_ClarityDistanceScale));
                Light direct = GetMainLight(TransformWorldToShadowCoord(i.world));
                float3 light = max(.035, SampleSH(float3(0,1,0))) +
                    direct.color * direct.shadowAttenuation * saturate(direct.direction.y);
                float3 tint = _ScatterColor.rgb * light + NightWaterAmbient();
                float3 throughColor = lerp(tint, SampleSceneColor(pixel), transmittance);
                float weight = .035 + .94 * pow(1-saturate(facing),5);
                float3 waterColor = lerp(throughColor,skyColor,weight*shore);
                float crest = saturate((.27 + waves.x*.64 - metres) * 5) * shore;
                waterColor = lerp(waterColor, light*.86, crest * saturate(_FoamStrength));
                return half4(MixFog(waterColor,i.fog),1);
                #else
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
                if (dot(view, i.normal) < 0)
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
                // Clear depth looks past the terrain edge into open water. Only use
                // local sand under a shore obstruction, never behind the last dune.
                float skyDepth=raw==UNITY_RAW_FAR_CLIP_VALUE ? 1.0 : 0.0;
                float missedFloor=i.coast.x*(1-skyDepth)*smoothstep(0.03,0.35,bottom.y-i.world.y);
                float3 through=refract(-view,n,0.75);
                travel=lerp(travel,shelfDepth/max(0.24,-through.y),missedFloor);
                shallowOptics=max(skyDepth,lerp(shallowOptics,smoothstep(0.015,0.24,shelfDepth),missedFloor));
                float bottomDepth=max(0,i.world.y-bottom.y);
                float3 extinction=_Absorption.rgb/max(1.0,_ClarityDistanceScale);
                // Ease distant receivers into the same scattering limit as open water.
                float opticalDepth=travel*min(extinction.g,extinction.b);
                float3 transmission=exp(-extinction*travel)*(1-skyDepth)*(1-smoothstep(1.5,3.5,opticalDepth));
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                float daylight=saturate(sun.direction.y*3+0.15);
                // The main directional light becomes the moon at night. Use solar time for caustics and foam.
                if (_HasDayNightSky > 0.5) daylight = _PearlTideDaylight.x;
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
                float3 scatter=_ScatterColor.rgb*(0.22*ambientScale+sun.color*daylight*.8*scatterLight);
                scatter += NightWaterAmbient();
                float3 sceneBehindWater=SampleSceneColor(refractUV);
                float3 seabed=sceneBehindWater;
                seabed=lerp(seabed,float3(0.53,0.52,0.39)*(0.24*ambientScale+0.76*daylight),missedFloor);
                seabed *= max(.25,1 + SeabedCaustics(bottom,bottomDepth,max(skyDepth,missedFloor),sun));
                float3 transmitted=seabed*transmission+scatter*(1-transmission)*(1+0.065*lakeSheen*daylight);
                float lipLight=daylight*sun.shadowAttenuation;
                float nv=saturate(dot(n,view));
                float fresnel=0.02037+0.97963*pow(1-nv,5);
                float reflectionWeight=fresnel*shallowOptics;
                if (_ReflectionStyle.x>0)
                {
                    // Soften the contour over a narrow Fresnel band; filter subpixel ripples too.
                    float halfWidth=max(lerp(.045,.015,_ReflectionStyle.x), .5*fwidth(reflectionWeight));
                    reflectionWeight=smoothstep(_ReflectionStyle.y-halfWidth,_ReflectionStyle.y+halfWidth,reflectionWeight);
                }
                float3 reflectedDir=reflect(-view,n);
                float3 normalDx=ddx(n),normalDy=ddy(n);
                float pixelVariance=0.25*(dot(normalDx,normalDx)+dot(normalDy,normalDy));
                float alphaSquared=max(0.0001,pow(_Roughness,4)+slopeVariance*0.5+min(0.04,pixelVariance));
                float filteredRoughness=pow(alphaSquared,0.25);
                float3 reflection=LagoonReflection(i.world,view,reflectedDir,filteredRoughness);
                reflection=lerp(dot(reflection,float3(0.2126,0.7152,0.0722)).xxx,reflection,_ReflectionSaturation);
                float distantBlend=FarBlend(distance(_WorldSpaceCameraPos,i.world));
                reflection*=1+(broadTone-0.5)*_FarSkyVariation*distantBlend;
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
                float coverage=saturate(_FoamStrength*max(foam.x,contact));
                float3 color=lerp(transmitted,reflection,reflectionWeight)+specular*shallowOptics;
                float lightSide=saturate(foam.y+0.16*dot(macro,sun.direction));
                float3 foamColor=lerp(float3(0.36,0.59,0.64),float3(1.18,1.21,1.16),lightSide);
                float3 foamLight=0.25*ambientScale+sun.color*0.82*lipLight;
                // Match the diffuse lighting of foam deposited on the adjacent sand
                // as the main light changes from sunlight to moonlight.
                float nightWeight=saturate(_PearlTideDaylight.y)*(1-saturate(_PearlTideDaylight.x));
                float3 nightFoamLight=max(SampleSH(macro),0)
                    +sun.color*saturate(dot(macro,sun.direction))*sun.shadowAttenuation;
                foamLight=lerp(foamLight,nightFoamLight,nightWeight);
                if (_FoamRelief>0)
                {
                    coverage=SandcastleFoam(i.world.xz-_BeachOrigin.xy,coverage);
                    foamColor=SandcastleFoamColor;
                }
                foamLight=max(foamLight,float3(.72,.81,.86)*daylight*smoothstep(.08,.55,contact));
                if (_FoamRelief<=0) color=lerp(color,foamColor*foamLight,coverage);
                color=MixFog(color,i.fog);
                color=lerp(sceneBehindWater,color,blend);
                if (_FoamRelief>0)
                    color=lerp(color,MixFog(foamColor*foamLight,i.fog),coverage);
                return half4(color,1);
                #endif
            }
            ENDHLSL
        }
        Pass
        {
            Name "WaterColumn"
            Tags { "LightMode"="GoodWaterDive" }
            Cull Off ZTest Always ZWrite Off
            Blend One SrcAlpha, Zero One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DiveVertex
            #pragma fragment DiveFragment
            #pragma multi_compile _ PEARL_WEB_LITE
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "GoodWaterWaves.hlsl"
            #include "GoodWaterInteraction.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "GoodWaterFocusedSun.hlsl"
            float4 _PearlTideDaylight, _PearlTideSunDirection;
            #include "GoodWaterDiveOptics.hlsl"
            #include "GoodWaterCutouts.hlsl"

            float4 DiveVertex(uint vertex : SV_VertexID) : SV_POSITION
            {
                return GetFullScreenTriangleVertexPosition(vertex);
            }

            // Sub-metre contact shading where coral shelves, rocks and sand meet.
            float ReefContactLight(float2 uv, float3 receiver, float3 normal, float viewDepth)
            {
                float2 radiusUV = .35 * float2(UNITY_MATRIX_P._m00, abs(UNITY_MATRIX_P._m11)) / max(.4,viewDepth);
                float occlusion = 0;
                [unroll] for(int j=0;j<12;j++)
                {
                    float s,c;
                    sincos(j*2.399963,s,c);
                    float2 sampleUV = uv + float2(c,s)*radiusUV*sqrt((j+.5)/12);
                    if(any(sampleUV<=0) || any(sampleUV>=1)) continue;
                    float z = SampleSceneDepth(sampleUV);
                    if(z==UNITY_RAW_FAR_CLIP_VALUE) continue;
                    #if !UNITY_REVERSED_Z
                    z = lerp(UNITY_NEAR_CLIP_VALUE,1,z);
                    #endif
                    float3 delta = ComputeWorldSpacePosition(sampleUV,z,UNITY_MATRIX_I_VP)-receiver;
                    float dist = length(delta);
                    occlusion += saturate((dot(normal,delta)-.012)/max(.015,dist))*(1-smoothstep(.25,1.0,dist));
                }
                return 1-.85*occlusion/12;
            }

            half4 DiveFragment(float4 position : SV_POSITION) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(position);
                float raw = SampleSceneDepth(uv);
                float depth = raw;
                #if !UNITY_REVERSED_Z
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
                #endif
                float3 receiver = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                float3 contactNormal = 0;
                if (_PearlTideUltraQuality>.5)
                    contactNormal = SafeNormalize(cross(ddy(receiver),ddx(receiver)));
                float3 eye = _WorldSpaceCameraPos;
                float3 ray = normalize(receiver - eye);
                float immersion = _DiveCameraLevel - eye.y;
                float nearDistance = _ProjectionParams.y / max(.01, -mul((float3x3)UNITY_MATRIX_V,ray).z);
                float wet = smoothstep(-.018,.018,immersion - ray.y * nearDistance);
                float distanceInWater = distance(receiver,eye);
                clip(wet - .001);
                if (ray.y > .0001) distanceInWater = min(distanceInWater, max(0,immersion) / ray.y);
                if (_GWCutCount > 0)
                {
                    distanceInWater = WaterPathFromEye(eye,ray,distanceInWater);
                    clip(distanceInWater-.001);
                }
                Light sun = GetMainLight();
                float3 waterLight = DiveWaterLight(ray, max(0, _DiveCameraLevel - eye.y), sun, Luminance(sun.color));
                float3 scene = SampleSceneColor(uv);
                float3 lighting = 1;
                if (raw != UNITY_RAW_FAR_CLIP_VALUE && receiver.y < _SeaLevel && !WaterCutContains(receiver))
                {
                    float below = _SeaLevel - receiver.y;
                    float daylight = DiveDaylight(sun);
                    float3 incident = exp(-float3(.065,.028,.017) * below / _DiveVisibilityScale);
                    lighting = .35 + (.65 + .20 * daylight) * incident;
                    if (_PearlTideUltraQuality>.5 && distanceInWater<35)
                    {
                        if(dot(contactNormal,ray)>0) contactNormal=-contactNormal;
                        float contact=ReefContactLight(uv,receiver,contactNormal,-TransformWorldToView(receiver).z);
                        lighting*=lerp(contact,1,smoothstep(24,35,distanceInWater));
                    }
                    // Compress bright moonlit receivers while retaining the silhouettes of darker reef objects.
                    float night = saturate(_PearlTideDaylight.y * _PearlTideDaylight.w);
                    float peak = max(scene.r,max(scene.g,scene.b));
                    lighting *= lerp(1,rcp(1 + 1.8 * peak),night);
                    #if !defined(PEARL_WEB_LITE)
                    if (distanceInWater < 40)
                    {
                        lighting *= max(.25, 1 + SeabedCaustics(receiver, below, 0, sun));
                        float3 directSun = sun.direction;
                        float fallback = 1 - _HasFocusedSun * (1-smoothstep(2.2,5.8,below));
                        if (_PearlTideUltraQuality<.5 && daylight>.02 && below<19 && fallback>.01)
                        {
                            float shade = MainLightRealtimeShadow(TransformWorldToShadowCoord(receiver));
                            float dapple = DiveDapple(receiver,below,distanceInWater,directSun);
                            lighting *= 1 + dapple * float3(.78,.64,.41) * daylight * shade
                                * smoothstep(.02,.38,directSun.y) * fallback * _Caustics;
                        }
                    }
                    #endif
                }
                float3 transmission = DiveTransmit(1,0,distanceInWater);
                float3 shafts = DiveLightShafts(eye,ray,distanceInWater,sun);
                float3 retained = lerp(1,transmission * lighting * (1+.32*shafts),wet);
                // Preserve fine silhouettes in the full-resolution target even when the
                // pipeline downsamples its opaque texture for refraction.
                float detail = saturate(min(retained.r,min(retained.g,retained.b)));
                return half4(waterLight * (1-transmission) * (1+shafts) * wet + scene * (retained-detail),detail);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShoreHistory"
            Tags { "LightMode"="GoodWaterShoreHistory" }
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShoreVertex
            #pragma fragment UpdateHistory
            #include "GoodWaterWaves.hlsl"
            TEXTURE2D(_PreviousShore); SAMPLER(sampler_PreviousShore);
            TEXTURE2D(_IslandShore); SAMPLER(sampler_IslandShore);
            float4 _HistoryWindow, _OldWindow;
            TEXTURE2D(_SandElevation); SAMPLER(sampler_SandElevation);
            float _DryStep;

            Varyings ShoreVertex(Attributes input)
            {
                Varyings o = WaterVertex(input);
                float2 uv = _HistoryWindow.z>0 ? (o.world.xz-_HistoryWindow.xy)*_HistoryWindow.z : SandHistoryUV(o.world.xz);
                float2 clipXY = uv * 2 - 1;
                #if UNITY_UV_STARTS_AT_TOP
                    clipXY.y = -clipXY.y;
                #endif
                o.positionCS = float4(clipXY, 0.5, 1);
                return o;
            }

            float4 UpdateHistory(Varyings i) : SV_Target
            {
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
                if (_HistoryWindow.z>0 && _FoamRelief>0)
                    foam.x=CloudWash(i.world.xz-_BeachOrigin.xy,depth,_FoamWidth,i.coast,_WaveScale);
                else foam=LagoonFoam(i,depth);
                float pickup=1-smoothstep(0.12,0.50,depth);
                float deposited=foam.x*pickup;
                float retained=old.r*old.g*(1-smoothstep(0.07,0.40,depth));
                return float4(max(deposited,retained),1,depth,deposited>=retained ? foam.y : old.a);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ObjectWaterHeight"
            Tags { "LightMode"="GoodWaterObjectHeight" }
            Cull Off ZTest Always ZWrite Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex WaterHeightVertex
            #pragma fragment WaterHeightFragment
            #include "GoodWaterWaves.hlsl"
            float4 _ObjectRegion;
            Varyings WaterHeightVertex(Attributes input)
            {
                Varyings o=WaterVertex(input);
                float2 clip=(o.world.xz-_ObjectRegion.xy)*(2*_ObjectRegion.z);
                #if UNITY_UV_STARTS_AT_TOP
                clip.y=-clip.y;
                #endif
                o.positionCS=float4(clip,0.5,1);
                return o;
            }
            float WaterHeightFragment(Varyings i):SV_Target { return i.world.y; }
            ENDHLSL
        }
        Pass
        {
            Name "ObjectCrossings"
            Tags { "LightMode"="GoodWaterObjectCrossings" }
            Cull Off ZTest Always ZWrite Off Blend One One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SolidVertex
            #pragma fragment Crossings
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_ObjectWaveHeight); SAMPLER(sampler_ObjectWaveHeight);
            float4 _ObjectRegion;
            struct SolidVertexData { float4 clip:SV_POSITION; float3 data:TEXCOORD0; };
            SolidVertexData SolidVertex(float4 v:POSITION)
            {
                SolidVertexData o;
                float3 world=TransformObjectToWorld(v.xyz);
                float2 uv=(world.xz-_ObjectRegion.xy)*_ObjectRegion.z+0.5;
                float2 clip=uv*2-1;
                #if UNITY_UV_STARTS_AT_TOP
                clip.y=-clip.y;
                #endif
                o.clip=float4(clip,0.5,1);
                o.data=float3(uv,world.y);
                return o;
            }
            float2 Crossings(SolidVertexData i,FRONT_FACE_TYPE facing:FRONT_FACE_SEMANTIC):SV_Target
            {
                float wave=SAMPLE_TEXTURE2D_LOD(_ObjectWaveHeight,sampler_ObjectWaveHeight,i.data.xy,0).r;
                float orientation=IS_FRONT_VFACE(facing,1,-1)*GetOddNegativeScale();
                return orientation*(i.data.z>wave ? float2(1,0) : float2(0,1));
            }
            ENDHLSL
        }
        Pass
        {
            Name "ObjectDistanceX"
            Tags { "LightMode"="GoodWaterObjectDistanceX" }
            Cull Off ZTest Always ZWrite Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Fullscreen
            #pragma fragment DistanceX
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Crossings);
            float4 Fullscreen(uint id:SV_VertexID):SV_POSITION { return GetFullScreenTriangleVertexPosition(id); }
            float DistanceX(float4 clip:SV_POSITION):SV_Target
            {
                int2 pos=int2(clip.xy);
                float best=144;
                [unroll] for(int x=-7;x<=7;x++)
                {
                    float2 crossings=abs(LOAD_TEXTURE2D(_Crossings,pos+int2(x,0)).rg);
                    if(min(crossings.x,crossings.y)>0.5) best=min(best,float(x*x));
                }
                return best;
            }
            ENDHLSL
        }
        Pass
        {
            Name "ObjectDistanceZ"
            Tags { "LightMode"="GoodWaterObjectDistanceZ" }
            Cull Off ZTest Always ZWrite Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Fullscreen
            #pragma fragment DistanceZ
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_HorizontalDistance);
            float4 _ObjectRegion;
            float4 Fullscreen(uint id:SV_VertexID):SV_POSITION { return GetFullScreenTriangleVertexPosition(id); }
            float DistanceZ(float4 clip:SV_POSITION):SV_Target
            {
                int2 pos=int2(clip.xy);
                float best=144;
                [unroll] for(int z=-7;z<=7;z++)
                {
                    float dx=LOAD_TEXTURE2D(_HorizontalDistance,pos+int2(0,z)).r;
                    best=min(best,dx+z*z);
                }
                return max(0,sqrt(best)-0.5)*_ObjectRegion.w;
            }
            ENDHLSL
        }
        Pass
        {
            Name "SunlightSurface"
            Tags { "LightMode"="GoodWaterSunlightSurface" }
            Cull Off ZTest Always ZWrite Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SourceVertex
            #pragma fragment SourceOptics
            #include "GoodWaterWaves.hlsl"
            float4 _BeamRegion;
            TEXTURE2D(_SandElevation); SAMPLER(sampler_SandElevation);
            #include "GoodWaterInteraction.hlsl"
            Varyings SourceVertex(Attributes v)
            {
                Varyings w=WaterVertex(v);
                float2 xy=2*(w.world.xz-_BeamRegion.xy)*_BeamRegion.z-1;
                #if UNITY_UV_STARTS_AT_TOP
                    xy.y=-xy.y;
                #endif
                w.positionCS=float4(xy,.5,1);
                return w;
            }
            float4 SourceOptics(Varyings w):SV_Target
            {
                float ground=SAMPLE_TEXTURE2D_LOD(_SandElevation,sampler_SandElevation,SandHistoryUV(w.world.xz),0).r;
                float depth=w.world.y-ground;
                if(depth<=0 || depth>7) return float4(0,0,w.world.y,0);
                float4 contact=ContactWave(w.world.xz);
                float2 drift=float2(sin(_GWTime*.17),cos(_GWTime*.13));
                float2 spectrum=SAMPLE_TEXTURE2D_LOD(_Spectrum,sampler_Spectrum,w.rest*(_CausticPatternFrequency/32)+drift*.013,1).rg;
                float3 interaction=ObjectInteraction(w,contact.w);
                float2 slopes=ShoalRippleSlope(w,depth,_CausticPatternFrequency) + contact.yz + interaction.yz + spectrum*_DetailStrength*lerp(.36,1,w.coast.x);
                float3 normal=normalize(w.normal+float3(-slopes.x,0,-slopes.y));
                float foam=0;
                if(depth<1.55*_FoamWidth || w.coast.y>.23) foam=LagoonFoam(w,depth).x;
                float cover=_FoamStrength*max(foam,interaction.x);
                return float4(normal.xz,w.world.y,lerp(1,.12,smoothstep(.035,.43,cover)));
            }
            ENDHLSL
        }
        Pass
        {
            Name "FocusSunlight"
            Tags { "LightMode"="GoodWaterFocusSunlight" }
            Cull Off ZTest Always ZWrite Off Blend One One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ProjectSunlight
            #pragma fragment FocusedFlux
            #include "GoodWaterWaves.hlsl"
            #include "GoodWaterSunProjection.hlsl"
            TEXTURE2D(_SandElevation); SAMPLER(sampler_SandElevation);
            TEXTURE2D(_SunlightSurface); SAMPLER(sampler_SunlightSurface);
            float4 _BeamRegion;
            float3 _FocusSunDir;
            struct Beam
            {
                float4 positionCS:SV_POSITION;
                float2 source:TEXCOORD0;
                float2 hit:TEXCOORD1;
                float clear:TEXCOORD2;
            };

            Beam ProjectSunlight(Attributes v)
            {
                float3 source=TransformObjectToWorld(v.positionOS.xyz);
                float2 uv=SandHistoryUV(source.xz);
                float2 entryUV=(source.xz-_BeamRegion.xy)*_BeamRegion.z;
                float4 optics=SAMPLE_TEXTURE2D_LOD(_SunlightSurface,sampler_SunlightSurface,entryUV,0);
                source.y=optics.z;
                float3 normal=float3(optics.x,sqrt(saturate(1-dot(optics.xy,optics.xy))),optics.y);
                float2 correction=FocusRayCorrection(_FocusSunDir,ShadowRaySlope(_FocusSunDir));
                float2 drift=correction+RefractedRaySlope(_FocusSunDir,normal);
                float ground=SAMPLE_TEXTURE2D_LOD(_SandElevation,sampler_SandElevation,uv,0).r;
                float3 hit=source;
                hit.xz+=drift*clamp(source.y-ground,0,6);
                ground=SAMPLE_TEXTURE2D_LOD(_SandElevation,sampler_SandElevation,SandHistoryUV(hit.xz),0).r;
                hit.xz=source.xz+drift*clamp(source.y-ground,0,6);
                float2 xy=2*(hit.xz-_BeamRegion.xy)*_BeamRegion.z-1;
                #if UNITY_UV_STARTS_AT_TOP
                    xy.y=-xy.y;
                #endif
                Beam o;
                o.positionCS=float4(xy,0.5,1);
                o.source=source.xz;
                o.hit=hit.xz;
                o.clear=optics.w;
                return o;
            }
            float FocusedFlux(Beam b):SV_Target
            {
                float2 dx=ddx(b.source), dy=ddy(b.source);
                float sourceArea=abs(dx.x*dy.y-dx.y*dy.x);
                dx=ddx(b.hit); dy=ddy(b.hit);
                float targetArea=abs(dx.x*dy.y-dx.y*dy.x);
                float gain=min(5.0,sourceArea/max(1e-6,targetArea));
                return gain*b.clear;
            }
            ENDHLSL
        }
    }
}
