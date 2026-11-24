Shader "GoodWater/Island Meadow"
{
    Properties
    {
        [HideInInspector][NoScaleOffset] _MeadowSurfaceY("Local surface height",2D)="black"{}
        [HideInInspector] _BrushMap("Brush strokes",2D)="black"{}
        _GrowthMaskScale("Meadow concentration", Range(0,1)) = 1
        [HideInInspector] _BrushFill("Additional meadow",Float)=0
        [NoScaleOffset] _PaintGroups("Painted colour and detail groups",2D)="gray"{}
        [NoScaleOffset] _DensityMap("Meadow paint (alpha)", 2D) = "white" {}
        _Density("Clump density", Range(0, 2)) = 1
        _Height("Blade height multiplier", Range(.25, 2)) = 1
        _RootColor("Blade base", Color) = (.28,.39,.18,1)
        _TipColor("Sunlit blade tips", Color) = (.68,.73,.32,1)
        _Wind("Breeze strength", Range(0,.30)) = .19
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma shader_feature_local_vertex _ MEADOW_SURFACE_FIT
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "MeadowPainting.hlsl"
            TEXTURE2D(_DensityMap); SAMPLER(sampler_DensityMap);
            TEXTURE2D(_MeadowSurfaceY); SAMPLER(sampler_MeadowSurfaceY);
            CBUFFER_START(UnityPerMaterial)
            half4 _RootColor, _TipColor;
            float _Density, _Height, _Wind;
            float _BrushFill, _GrowthMaskScale;
            CBUFFER_END
            struct Attributes { uint id:SV_VertexID; float4 vertex:POSITION; float4 tuft:TEXCOORD0; float4 blade:TEXCOORD1; };
            struct Varyings { float4 pos:SV_POSITION; float3 world:TEXCOORD0; half3 tint:TEXCOORD1; half fog:TEXCOORD2; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 root = TransformObjectToWorld(v.vertex.xyz);
                float3 paint=SAMPLE_TEXTURE2D_LOD(_PaintGroups,sampler_PaintGroups,v.tuft.xy,0).rgb;
                float mask=SAMPLE_TEXTURE2D_LOD(_DensityMap,sampler_DensityMap,MeadowMaskUV(v.tuft.xy,paint),0).a;
                mask=MeadowBrushMask(mask,v.tuft.xy,_BrushFill)*_GrowthMaskScale;
                // Leave a tinted turf margin around even the sparsest tufts.
                float growth=smoothstep(.11,.78,mask);
                float lushness=MeadowLushness(root.xz);
                float interior=smoothstep(.36,.80,mask);
                float coverage=sqrt(growth)*_Density*lerp(lerp(.4,.88,interior),1.08,lushness);
                float keep=saturate((coverage-v.tuft.z)*22);
                // Each baked ribbon has three pairs of vertices and one crown vertex.
                uint leaf=v.id/7u;
                float seed=frac(leaf*.618034);
                float angle=MeadowFlow(root.xz)+6.283185*frac(seed+v.tuft.w);
                float2 axis=float2(cos(angle),sin(angle));
                float2 side=float2(-axis.y,axis.x);
                float t=v.blade.w;
                float3 blade=v.blade.xyz;
                float lengthScale=lerp(.22,2.04,smoothstep(.08,1,mask))*_Height;
                lengthScale*=lerp(.73,1.29,lushness)*lerp(.74,1.27,v.tuft.w);
                // Build around a vertical centreline. Width and root spread stay
                // independent of bend so short grass keeps an upright silhouette.
                uint rowVertex=v.id%7u;
                float edge=rowVertex==6u ? 0 : ((rowVertex&1u)==0u ? -1 : 1);
                float widthProfile=t<.25 ? .78 : lerp(1,.40,smoothstep(.48,.94,t));
                float halfWidth=.033*lerp(.7,1.3,seed)*widthProfile*lerp(.55,1,sqrt(growth));
                float2 baseOffset=axis*lerp(.012,.067,frac(seed*13.37+v.tuft.w));
                float phase=6.283185*frac(v.tuft.z+seed*.71);
                float2 windDirection=float2(.92,.392);
                float alongWind=dot(root.xz,windDirection);
                float front=alongWind*.73-_Time.y*1.48+.6*sin(root.z*.42);
                float gust=.14+.86*smoothstep(-.8,.85,sin(front));
                gust*=.84+.16*sin(alongWind*.31-_Time.y*.52);
                float flutter=sin(_Time.y*(1.65+.78*seed)+phase);
                blade.y*=lengthScale;
                float rise=max(0,blade.y);
                float2 lean=axis*lerp(.012,.10,seed);
                float2 wind=(windDirection*gust+side*flutter*.09)*_Wind;
                blade.xz=baseOffset+side*edge*halfWidth+rise*(lean*(.45+1.25*t)+wind*t);
                o.world=root+blade*keep;
#if defined(MEADOW_SURFACE_FIT)
                // Sample at the displaced ribbon, including its spread across the slope.
                float3 foot=TransformWorldToObject(float3(o.world.x,root.y,o.world.z));
                foot.y=SAMPLE_TEXTURE2D_LOD(_MeadowSurfaceY,sampler_MeadowSurfaceY,foot.xz/1.2+.5,0).r;
                o.world.y=TransformObjectToWorld(foot).y-.012+blade.y*keep;
#endif
                o.pos = TransformWorldToHClip(o.world);
                float tuftHue=frac(v.tuft.w*17.37);
                o.tint = MeadowPigment(_RootColor.rgb,_TipColor.rgb,paint,t,smoothstep(.46,.76,seed)*t,mask,root.xz,tuftHue);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                half3 light=MeadowLight(i.world);
                return half4(MixFog(i.tint*light,i.fog),1);
            }
            ENDHLSL
        }
    }
}
