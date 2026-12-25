Shader "PearlTide/GoodWater/Island Meadow"
{
    Properties
    {
        [HideInInspector][NoScaleOffset] _MeadowSurfaceY("Local surface height",2D)="black"{}
        [HideInInspector] _FieldMapping("Field centre XZ and inverse size",Vector)=(0,0,1,1)
        [HideInInspector] _DryGroundFade("Dry ground start and end",Vector)=(0,0,0,0)
        [HideInInspector] _FlagstoneMask("Stone path exclusion",2D)="black"{}
        [HideInInspector] _FlagstoneMaskMapping("Stone path mask mapping",Vector)=(0,0,0,0)
        [HideInInspector] _BrushMap("Brush strokes",2D)="black"{}
        [Toggle(_MEADOW_AERIAL)] _AerialMeadow("Broad distant colours",Float)=0
        _GrowthMaskScale("Meadow concentration", Range(0,1)) = 1
        [HideInInspector] _BrushFill("Additional meadow",Float)=0
        [NoScaleOffset] _PaintGroups("Painted colour and detail groups",2D)="gray"{}
        [NoScaleOffset] _MeadowPerlin("Meadow colour noise (R8)", 2D) = "gray" {}
        [NoScaleOffset] _DensityMap("Meadow density (R8)", 2D) = "white" {}
        _Density("Clump density", Range(0, 2)) = 1
        _MinGrowthMask("Minimum grass mask", Range(0,.49)) = .42
        _MinTuftHeight("Minimum tuft crown height (world units)", Range(0,.5)) = .18
        [HideInInspector] _CompanionTufts("Interleaved tuft planting",Float)=0
        _Height("Blade height multiplier", Range(.25, 2)) = 1
        _RootColor("Blade base", Color) = (.28,.39,.18,1)
        _BeachColor("Exposed sand beneath turf", Color) = (.89,.82,.71,1)
        _FullCoverMask("Full turf coverage at mask", Range(0,1)) = 0
        _TipColor("Sunlit blade tips", Color) = (.68,.73,.32,1)
        _Wind("Breeze strength", Range(0,.30)) = .19
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+20" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma shader_feature_local _ _MEADOW_AERIAL
            #pragma vertex Vert
            #pragma shader_feature_local _ MEADOW_SURFACE_FIT MEADOW_FIELD_TILE
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "MeadowPainting.hlsl"
            #include "Assets/PearlTide/Shaders/IslandWind.hlsl"
            TEXTURE2D(_DensityMap); SAMPLER(sampler_DensityMap);
            TEXTURE2D(_MeadowSurfaceY); SAMPLER(sampler_MeadowSurfaceY);
            CBUFFER_START(UnityPerMaterial)
            half4 _RootColor, _TipColor, _BeachColor;
            float _FullCoverMask;
            float _CompanionTufts;
            float _Density, _Height, _Wind, _MinGrowthMask, _MinTuftHeight;
            float _BrushFill, _GrowthMaskScale;
            float4 _FieldMapping;
            float4 _DryGroundFade;
            CBUFFER_END
            float _PearlTideUltraQuality;
            float4 _ShorePaths[48], _ShoreRegions[8];
            float _ShoreCount;

            void BrushGrass(float3 site, float rise, float seed, inout float3 world)
            {
                [branch] if (rise<=0 || _ShoreCount<.5) return;
                float2 push=0;
                float pressure=0;
                float width=lerp(.56,.68,seed);
                // Blend overlapping footprints. The leading samples part the grass,
                // older ones carry it forward briefly as the stems spring back.
                [loop] for(int k=0;k<(int)_ShoreCount;k++)
                {
                    float2 delta=site.xz-_ShoreRegions[k].xy;
                    [branch] if(dot(delta,delta)>=_ShoreRegions[k].z) continue;
                    [unroll] for (int j=0;j<5;j++)
                    {
                        float4 a=_ShorePaths[k*6+j], b=_ShorePaths[k*6+j+1];
                        float2 motion=a.xz-b.xz;
                        float speed2=dot(motion,motion);
                        float u=saturate(dot(a.xz-site.xz,motion)/(speed2+.0001));
                        float4 foot=lerp(a,b,u);
                        float2 away=site.xz-foot.xz;
                        float d2=dot(away,away);
                        float weight=(1-smoothstep(.01,width*width,d2))*
                            (1-smoothstep(.15,.65,abs(site.y-foot.y)))*foot.w;
                        float age=(j+u)*.2;
                        weight*=1-smoothstep(0,1,age);
                        float2 travel=motion*rsqrt(speed2+.035);
                        push+=weight*(away*rsqrt(d2+.025)+travel*(.38+.65*age));
                        pressure+=weight;
                    }
                }
                float bend=pressure/(pressure+.70);
                world.xz+=rise*.95*push*rsqrt(dot(push,push)+.55);
                world.y-=rise*.68*bend;
            }
            struct Attributes { uint id:SV_VertexID; float4 vertex:POSITION; float4 tuft:TEXCOORD0; float4 blade:TEXCOORD1; };
            struct Varyings { float4 pos:SV_POSITION; float3 world:TEXCOORD0; half3 tint:TEXCOORD1; half fog:TEXCOORD2; float2 contact:TEXCOORD3; half3 groundTint:TEXCOORD4; half2 fan:TEXCOORD5; nointerpolation uint shapeKey:TEXCOORD6; nointerpolation uint leafCount:TEXCOORD7; };
            uint LeafHash(uint value)
            {
                value ^= value >> 16;
                value *= 0x7feb352du;
                return value ^ (value >> 15);
            }
            uint LeafCount(uint shapeKey,float densityGrowth)
            {
                uint roll=shapeKey & 15u;
                float edgeRoll=(((shapeKey>>4)&255u)+.5)/256.0;
                if (edgeRoll<1-densityGrowth)
                    return roll<9u ? 1u : 2u;
                return 3u+(roll>=6u)+(roll>=12u)+(roll>=15u);
            }
            // Coherent displacement preserves neighbouring root spacing within each group.
            float GatherMeadowTufts(float2 world, out float2 offset)
            {
                const float spacing=1.18;
                float2 p=world/spacing;
                float2 cell=floor(p);
                float group=0;
                offset=0;
                [unroll] for(int z=0;z<=1;z++)
                [unroll] for(int x=0;x<=1;x++)
                {
                    float2 id=cell+float2(x,z);
                    float2 shift=float2(MeadowCorner(id),MeadowCorner(id+37.2))-.5;
                    float2 toward=id+shift*.56-p;
                    float radius=lerp(.49,.71,MeadowCorner(id-18.6));
                    float influence=1-smoothstep(.08,radius,length(toward));
                    group=max(group,influence);
                    offset+=toward*(spacing*.24*influence);
                }
                return group;
            }
            Texture2D<float4> _PearlIslandRoots, _PearlTileRoots;
            Varyings Vert(Attributes v)
            {
                // Template vertices carry (tuft index, local rise, -65536 - table).
                // Painted additions still supply ordinary object-space coordinates.
                if(v.vertex.z < -65536.5)
                {
                    uint address=(uint)v.vertex.x*2u;
                    int3 at=int3(address&255u,address>>8u,0);
                    int3 next=at+int3(1,0,0);
                    bool tile=v.vertex.z < -65537.5;
                    v.blade=float4(0,v.vertex.y,0,1);
                    v.tuft=tile?_PearlTileRoots.Load(next):_PearlIslandRoots.Load(next);
                    v.vertex=tile?_PearlTileRoots.Load(at):_PearlIslandRoots.Load(at);
                }
                Varyings o;
                float3 root = TransformObjectToWorld(v.vertex.xyz);
                // Stable per-ribbon rank. Neither camera motion nor tier changes reseed a blade.
                uint leaf=v.id/7u;
                uint lodKey=LeafHash(leaf ^ asuint(v.tuft.w) ^ asuint(root.z) ^ (uint(_CompanionTufts)*2654435761u));
                float rank=(lodKey & 65535u)/65536.0;
                float viewSpan=MeadowViewSpan(root);
                float metres=unity_OrthoParams.w>.5 ? viewSpan : distance(root,_WorldSpaceCameraPos);
                float emergence=1;
                if (_CompanionTufts>1.5 && _PearlTideUltraQuality<.5)
                {
                    float end=lerp(23,39,rank);
                    emergence=1-smoothstep(end-9,end,metres);
                }
                // Keep the broad silhouette longer than the extra infill. Fade the
                // final survivors too, including in orthographic build mode.
                float endSpan=lerp(66,100,rank);
                emergence=min(emergence,1-smoothstep(endSpan-13,endSpan,viewSpan));
                if (emergence<=0)
                {
                    o=(Varyings)0;
                    o.pos=float4(2,2,2,1);
                    return o;
                }
                float2 offset;
                float group=GatherMeadowTufts(root.xz,offset);
                if (_CompanionTufts>.5)
                {
                    float angle=6.283185*frac(v.tuft.w+.381966*_CompanionTufts);
                    offset+=float2(cos(angle),sin(angle))*lerp(.10,.16,v.tuft.z);
                    v.tuft.w=frac(v.tuft.w+.381966*_CompanionTufts);
                }
#if defined(MEADOW_FIELD_TILE) || defined(MEADOW_SURFACE_FIT)
                root.xz+=offset;
#endif
#if defined(MEADOW_FIELD_TILE)
                v.tuft.xy=(root.xz-_FieldMapping.xy)*_FieldMapping.zw+.5;
#elif defined(MEADOW_SURFACE_FIT)
                v.tuft.xy+=TransformWorldToObjectDir(float3(offset.x,0,offset.y),false).xz;
#endif
                float3 paint=SAMPLE_TEXTURE2D_LOD(_PaintGroups,sampler_PaintGroups,v.tuft.xy,0).rgb;
                float mask=SAMPLE_TEXTURE2D_LOD(_DensityMap,sampler_DensityMap,MeadowMaskUV(v.tuft.xy,paint),0).r;
                float pigmentMask=MeadowBrushMask(mask,v.tuft.xy,_BrushFill,root.xz);
                mask=pigmentMask*_GrowthMaskScale;
                uint ribbonKey=LeafHash(leaf ^ asuint(v.tuft.w) ^ asuint(root.x));
                const float fullDensityMask=.50;
                float interior=smoothstep(.36,fullDensityMask,mask);
                if (interior<1 && mask>_MinGrowthMask)
                {
                    // Ribbons sharing a tuft become separate planting sites at the margin.
                    float angle=(ribbonKey & 65535u)*(6.283185/65536.0);
                    float radius=.19*sqrt((ribbonKey>>16)/65535.0)*(1-interior);
                    float2 spread=float2(cos(angle),sin(angle))*radius;
                    root.xz+=spread;
#if defined(MEADOW_FIELD_TILE)
                    v.tuft.xy+=spread*_FieldMapping.zw;
#else
                    v.tuft.xy+=TransformWorldToObjectDir(float3(spread.x,0,spread.y),false).xz;
#endif
                    paint=SAMPLE_TEXTURE2D_LOD(_PaintGroups,sampler_PaintGroups,v.tuft.xy,0).rgb;
                    mask=SAMPLE_TEXTURE2D_LOD(_DensityMap,sampler_DensityMap,MeadowMaskUV(v.tuft.xy,paint),0).r;
                    pigmentMask=MeadowBrushMask(mask,v.tuft.xy,_BrushFill,root.xz);
                    mask=pigmentMask*_GrowthMaskScale;
                    interior=smoothstep(.36,fullDensityMask,mask);
                }
                float turfCover=MeadowTurfCover(pigmentMask,_GrowthMaskScale,_FullCoverMask,0,root);
                // Leave a tinted turf margin around even the sparsest tufts.
                float densityGrowth=smoothstep(_MinGrowthMask,fullDensityMask,mask);
                float lushness=MeadowLushness(root.xz);
                float coverage=sqrt(densityGrowth)*_Density*lerp(lerp(.4,.88,interior),1.08,lushness);
                coverage*=lerp(.44,1.10,group);
                coverage*=lerp(1.08,1.0,interior);
#if defined(MEADOW_FIELD_TILE)
                coverage=saturate(coverage);
                if (_DryGroundFade.y>_DryGroundFade.x)
                {
                    float groundY=SAMPLE_TEXTURE2D_LOD(_MeadowSurfaceY,sampler_MeadowSurfaceY,v.tuft.xy,0).r;
                    coverage*=smoothstep(_DryGroundFade.x,_DryGroundFade.y,groundY);
                }
#endif
                float ribbonRoll=(LeafHash(ribbonKey)&65535u)/65536.0;
                float placementRoll=interior<1 ? ribbonRoll : v.tuft.z;
                if (mask<=_MinGrowthMask || coverage<=placementRoll)
                {
                    o=(Varyings)0;
                    o.pos=float4(2,2,2,1);
                    return o;
                }
                // Each baked ribbon has three pairs of vertices and one crown vertex.
                o.shapeKey=ribbonKey;
                o.leafCount=LeafCount(o.shapeKey,interior);
                float seed=frac(leaf*.618034);
                float angle=MeadowFlow(root.xz)+6.283185*frac(seed+v.tuft.w);
                float2 axis=float2(cos(angle),sin(angle));
                // Rotate the upright ribbon with the view, including in overhead build mode.
                float2 side=UNITY_MATRIX_V[0].xz;
                side*=rsqrt(max(dot(side,side),1e-8));
                float2 face=float2(-side.y,side.x);
                // Traverse the baked triangle strip across the ribbon. Its bottom
                // contour now has four vertices to follow a curved footprint.
                uint rowVertex=v.id%7u;
                float edge=rowVertex==0u ? -1 : rowVertex<=2u ? -.83 : rowVertex<=4u ? 0 : 1;
                float t=(rowVertex>=2u && (rowVertex&1u)==0u) ? 1 : 0;
                float3 blade=v.blade.xyz;
                blade.y=t*(v.blade.y/max(v.blade.w,.001));
                float lengthScale=lerp(.22,2.04,smoothstep(.08,1,mask))*_Height;
                lengthScale*=lerp(.73,1.29,lushness)*lerp(.74,1.27,v.tuft.w);
                // Build around a vertical centreline. Width and root spread stay
                // independent of bend so short grass keeps an upright silhouette.
                o.fan=half2(edge,t);

                float countWidth=o.leafCount<3u ? o.leafCount/3.0 : 1+.16*(float(o.leafCount)-3);
                float halfWidth=.152*countWidth*lerp(.84,1.16,seed)*lerp(.58,1,sqrt(smoothstep(.11,.78,mask)));
                float2 baseOffset=axis*lerp(.012,.067,frac(seed*13.37+v.tuft.w));
                float phase=6.283185*frac(v.tuft.z+seed*.71);
                float4 islandWind=CoralWind(float2(.92,.392));
                float2 windDirection=islandWind.xy;
                float windTime=_Time.y*islandWind.w;
                float alongWind=dot(root.xz,windDirection);
                float front=alongWind*.73-windTime*1.48+.6*sin(root.z*.42);
                float gust=.49+.31*sin(front)+.10*sin(alongWind*.31-windTime*.83);
                float2 crosswind=float2(-windDirection.y,windDirection.x);
                float sway=.12*cos(front)+.035*sin(windTime*2.1+phase);
                blade.y=max(blade.y*lengthScale,t*_MinTuftHeight)*emergence;
                o.contact=float2(t,blade.y);
#if defined(MEADOW_FIELD_TILE) || defined(MEADOW_SURFACE_FIT)
                o.contact.y-=.012; // The fitted ribbon starts below the turf.
#endif
                float rise=max(0,blade.y);
                // Bound the envelope once so peaks of the moving wave stay rounded.
                float strength=max(0,_Wind*islandWind.z);
                float amplitude=.10*strength/(.035+strength);
                float2 wind=amplitude*(windDirection*gust+crosswind*sway);
                // Sweep a vertical sheet along a shallow horizontal arc.
                float arc=lerp(.55,.85,seed);
                float radius=halfWidth*emergence/sin(arc);
                blade.xz=baseOffset+radius*(side*sin(edge*arc)+face*(1-cos(edge*arc)))
                    +rise*t*wind;
                o.world=root+blade;
#if defined(MEADOW_FIELD_TILE)
                float2 groundUV=(o.world.xz-_FieldMapping.xy)*_FieldMapping.zw+.5;
                float rootLift=_DryGroundFade.y>_DryGroundFade.x ? .019 : -.012;
                o.world.y=SAMPLE_TEXTURE2D_LOD(_MeadowSurfaceY,sampler_MeadowSurfaceY,groundUV,0).r+rootLift+blade.y;
#elif defined(MEADOW_SURFACE_FIT)
                // Sample at the displaced ribbon, including its spread across the slope.
                float3 foot=TransformWorldToObject(float3(o.world.x,root.y,o.world.z));
                foot.y=SAMPLE_TEXTURE2D_LOD(_MeadowSurfaceY,sampler_MeadowSurfaceY,foot.xz/1.2+.5,0).r;
                o.world.y=TransformObjectToWorld(foot).y-.012+blade.y;
#endif
                BrushGrass(float3(root.x+baseOffset.x,o.world.y-blade.y,root.z+baseOffset.y),rise,seed,o.world);
                o.pos = TransformWorldToHClip(o.world);
                float2 palette=MeadowPalette(root.xz);
                float patchHue=palette.x;
                float tuftHue=lerp(patchHue,frac(v.tuft.w*17.37),.10);
#if !defined(_MEADOW_AERIAL)
                pigmentMask=mask;
#endif
                o.tint=MeadowCrownPigment(_RootColor.rgb,_TipColor.rgb,t,pigmentMask,root,tuftHue,palette,lengthScale);
                half3 turf=MeadowCrownPigment(_RootColor.rgb,_TipColor.rgb,.88,pigmentMask,root,patchHue,palette,lengthScale);
                o.groundTint=lerp(_BeachColor.rgb,turf,turfCover);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float h=i.fan.y;
                uint count=i.leafCount;
                float across=saturate(i.fan.x*.5+.5)*count;
                uint slot=min((uint)across,count-1u);
                uint traits=LeafHash(i.shapeKey+slot*0x9e3779b9u);
                float peak=.80+.17*((traits & 255u)/255.0);
                bool narrow=((traits>>8)&7u)==0u;
                bool curved=((traits>>11)&7u)==0u;
                float upper=saturate((h-.42)/.58);
                float turn=curved ? (((traits>>14)&1u) ? .32 : -.32)*upper*upper : 0;
                float leafX=2*(across-slot-.5)-turn;
                float profile=abs(leafX);
                float taper=profile*profile;
                taper=narrow ? lerp(profile,taper,.45) : taper*profile;
                // Recover the crown height from the interpolated, pre-wind blade rise.
                float localRise=i.contact.y;
#if defined(MEADOW_FIELD_TILE) || defined(MEADOW_SURFACE_FIT)
                localRise+=.012;
#endif
                float crownHeight=localRise/max(h,.001);
                float roundness=smoothstep(.24,.46,crownHeight);
                // Broaden the shoulders while preserving the split between neighbours.
                float shoulder=profile*profile*profile;
                taper=lerp(taper,shoulder*shoulder,roundness);
                float outline=peak-(peak-.30)*taper;
                uint tipStyle=(traits>>16)&7u;
                bool needle=(traits>>24)<26u;
                if (needle)
                {
                    float width=lerp(1.0,1.0/3.0,smoothstep(.16,.36,h));
                    float needleProfile=profile/width;
                    outline=peak-(peak-.30)*max(needleProfile*needleProfile,needleProfile*.70);
                }
                else if (tipStyle<4u)
                {
                    // Cut across the broad shoulder; the outer edges still taper.
                    float cutDepth=lerp(.06,.13,((traits>>20)&15u)/15.0);
                    float slope=tipStyle<2u ? 0 : (tipStyle==2u ? -.09 : .09);
                    outline=min(outline,peak-cutDepth+slope*leafX);
                }
                clip(outline-h);
                half3 light=MeadowLight(i.world);
                float contactY=i.contact.y;
#if defined(MEADOW_SURFACE_FIT)
                // The Postmark turf is baked 2 mm above the fitted beach triangles.
                // Sample at the pixel, including where a tilted blade crosses a terrain facet.
                float3 foot=TransformWorldToObject(i.world);
                foot.y=SAMPLE_TEXTURE2D_LOD(_MeadowSurfaceY,sampler_MeadowSurfaceY,foot.xz/1.2+.5,0).r;
                contactY=i.world.y-TransformObjectToWorld(foot).y-.002;
#endif
                float2 dt=float2(ddx(i.contact.x),ddy(i.contact.x));
                float2 dh=float2(ddx(i.contact.y),ddy(i.contact.y));
                float rise=dot(dt,dh)/max(dot(dt,dt),1e-12);
                float tipHeight=max(1e-5,contactY+rise*(1-i.contact.x));
                float leafWeight=smoothstep(0,.70*tipHeight,contactY);
                half3 pigment=lerp(i.groundTint,i.tint,leafWeight);
                return half4(MixFog(pigment*light,i.fog),1);
            }
            ENDHLSL
        }
    }
}
