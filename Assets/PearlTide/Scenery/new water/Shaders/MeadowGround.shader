Shader "PearlTide/GoodWater/Meadow Ground"
{
    Properties
    {
        [NoScaleOffset] _FiberMap("Undercoat strokes",2D)="gray"{}
        [HideInInspector] _FlagstoneMask("Stone path exclusion",2D)="black"{}
        [HideInInspector] _FlagstoneMaskMapping("Stone path mask mapping",Vector)=(0,0,0,0)
        [HideInInspector] _BrushMap("Brush strokes",2D)="black"{}
        [Toggle(_MEADOW_AERIAL)] _AerialMeadow("Broad distant colours",Float)=0
        _LocalGround("Distant local patch fade",Range(0,1))=0
        _FullCoverMask("Full ground cover at mask (0 = automatic)", Range(0,1))=0
        _GrowthMaskScale("Meadow concentration", Range(0,1)) = 1
        [HideInInspector] _BrushFill("Additional meadow",Float)=0
        [NoScaleOffset] _PaintGroups("Painted colour and detail groups",2D)="gray"{}
        [NoScaleOffset] _MeadowPerlin("Meadow colour noise (R8)", 2D) = "gray" {}
        [NoScaleOffset] _DensityMap("Meadow density (R8)",2D)="white"{}
        [HideInInspector][NoScaleOffset] _MeadowSurfaceY("Meadow surface height",2D)="black"{}
        [HideInInspector] _FitGroundToHeight("Fit turf to the island surface",Float)=0
        [HideInInspector] _DryGroundFade("Dry ground start and end",Vector)=(0,0,0,0)
        _RootColor("Cool meadow",Color)=(.32,.54,.31,1)
        _TipColor("Warm meadow",Color)=(.68,.78,.39,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            HLSLPROGRAM
            #pragma shader_feature_local _ _MEADOW_AERIAL
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "MeadowPainting.hlsl"
            #include "Assets/PearlTide/Shaders/IslandWind.hlsl"
            TEXTURE2D(_FiberMap); SAMPLER(sampler_FiberMap);
            TEXTURE2D(_DensityMap); SAMPLER(sampler_DensityMap);
            TEXTURE2D(_MeadowSurfaceY); SAMPLER(sampler_MeadowSurfaceY);
            CBUFFER_START(UnityPerMaterial)
            half4 _RootColor,_TipColor;
            float _BrushFill, _GrowthMaskScale, _LocalGround, _FullCoverMask;
            float _FitGroundToHeight;
            float4 _DryGroundFade;
            CBUFFER_END
            struct V {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; half3 normal:TEXCOORD2; half fog:TEXCOORD3; float level:TEXCOORD4; float groundY:TEXCOORD5;};
            V Vert(float3 pos:POSITION,float3 normal:NORMAL,float2 shell:TEXCOORD3)
            {
                V o; o.world=TransformObjectToWorld(pos); o.level=shell.x;
                o.uv=pos.xz+.5;
                o.groundY=o.world.y;
                if (_FitGroundToHeight>.5)
                {
                    o.groundY=SAMPLE_TEXTURE2D_LOD(_MeadowSurfaceY,sampler_MeadowSurfaceY,o.uv,0).r;
                    o.world.y=max(o.world.y,o.groundY)+.016;
                }
                o.world.y+=shell.x*lerp(.055,.14,MeadowLushness(o.world.xz));
                o.pos=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(normal); o.fog=ComputeFogFactor(o.pos.z); return o;
            }
            half4 Frag(V i):SV_Target
            {
                float3 paint=SAMPLE_TEXTURE2D(_PaintGroups,sampler_PaintGroups,i.uv).rgb;
                float mask=SAMPLE_TEXTURE2D(_DensityMap,sampler_DensityMap,MeadowMaskUV(i.uv,paint)).r;
                float pigmentMask=MeadowBrushMask(mask,i.uv,_BrushFill,i.world.xz);
                mask=pigmentMask*_GrowthMaskScale;
                float2 p=i.world.xz;
                float flow=MeadowFlow(p);
                // Warp a tile of fine strokes into broad locks. Higher shells sample
                // progressively nearer the tip of each lock.
                float2 brush=float2(p.x+.55*p.y,p.y-.55*p.x)*.66;
                brush.y+=.23*sin(p.x*.81+p.y*.37)+.13*flow;
                float4 wind=CoralWind(float2(1,0));
                float sway=.0035*sin(_Time.y*wind.w*1.1+dot(p,wind.xy));
                brush-=i.level*(wind.xy*sway*wind.z+float2(0,.003*flow));
                float fiber=SAMPLE_TEXTURE2D(_FiberMap,sampler_FiberMap,brush).r;
                half alpha=MeadowTurfCover(pigmentMask,_GrowthMaskScale,_FullCoverMask,_LocalGround,i.world);
                if (_DryGroundFade.y>_DryGroundFade.x)
                    alpha*=smoothstep(_DryGroundFade.x,_DryGroundFade.y,i.groundY);
                if (i.level>0)
                {
                    float depth=i.level/max(.08,sqrt(mask));
                    float cut=.14+.72*depth;
                    float aa=max(.045,fwidth(fiber));
                    alpha*=smoothstep(cut-aa,cut+aa,fiber)*smoothstep(.19,.65,mask)*.65;
                }
                clip(alpha-.005);
                float brushMark=smoothstep(.54,.80,fiber)*smoothstep(.42,.61,paint.b);
#if !defined(_MEADOW_AERIAL)
                pigmentMask=mask;
#endif
                float2 palette=MeadowPalette(p);
                float patchHue=palette.x;
                half3 tint=MeadowPigment(_RootColor.rgb,_TipColor.rgb,.21+.62*i.level,brushMark,pigmentMask,i.world,patchHue,palette);
                // Use the local mean blade height and visible crown, including shoreline pigment.
                float lengthScale=lerp(.22,2.04,smoothstep(.08,1,pigmentMask))*lerp(.73,1.29,MeadowLushness(p))*1.04;
                half3 tip=MeadowCrownPigment(_RootColor.rgb,_TipColor.rgb,.88,pigmentMask,i.world,patchHue,palette,lengthScale);
                tint=lerp(tint,tip,.98*smoothstep(.12,.24,pigmentMask));
                return half4(MixFog(tint*MeadowLight(i.world),i.fog),alpha);
            }
            ENDHLSL
        }
    }
}
