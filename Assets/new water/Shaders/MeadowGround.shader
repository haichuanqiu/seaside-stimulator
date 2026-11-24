Shader "GoodWater/Meadow Ground"
{
    Properties
    {
        [NoScaleOffset] _FiberMap("Undercoat strokes",2D)="gray"{}
        [HideInInspector] _BrushMap("Brush strokes",2D)="black"{}
        _GrowthMaskScale("Meadow concentration", Range(0,1)) = 1
        [HideInInspector] _BrushFill("Additional meadow",Float)=0
        [NoScaleOffset] _PaintGroups("Painted colour and detail groups",2D)="gray"{}
        [NoScaleOffset] _DensityMap("Meadow paint (alpha)",2D)="white"{}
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
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "MeadowPainting.hlsl"
            TEXTURE2D(_FiberMap); SAMPLER(sampler_FiberMap);
            TEXTURE2D(_DensityMap); SAMPLER(sampler_DensityMap);
            CBUFFER_START(UnityPerMaterial)
            half4 _RootColor,_TipColor;
            float _BrushFill, _GrowthMaskScale;
            CBUFFER_END
            struct V {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; half3 normal:TEXCOORD2; half fog:TEXCOORD3; float level:TEXCOORD4;};
            V Vert(float3 pos:POSITION,float3 normal:NORMAL,float2 shell:TEXCOORD3)
            {
                V o; o.world=TransformObjectToWorld(pos); o.level=shell.x;
                o.world.y+=shell.x*lerp(.055,.14,MeadowLushness(o.world.xz));
                o.pos=TransformWorldToHClip(o.world);
                o.uv=pos.xz+.5; o.normal=TransformObjectToWorldNormal(normal); o.fog=ComputeFogFactor(o.pos.z); return o;
            }
            half4 Frag(V i):SV_Target
            {
                float3 paint=SAMPLE_TEXTURE2D(_PaintGroups,sampler_PaintGroups,i.uv).rgb;
                float mask=SAMPLE_TEXTURE2D(_DensityMap,sampler_DensityMap,MeadowMaskUV(i.uv,paint)).a;
                mask=MeadowBrushMask(mask,i.uv,_BrushFill)*_GrowthMaskScale;
                float cover=smoothstep(.005,.34,mask);
                float2 p=i.world.xz;
                float flow=MeadowFlow(p);
                // Warp a tile of fine strokes into broad locks. Higher shells sample
                // progressively nearer the tip of each lock.
                float2 brush=float2(p.x+.55*p.y,p.y-.55*p.x)*.66;
                brush.y+=.23*sin(p.x*.81+p.y*.37)+.13*flow;
                brush-=i.level*float2(.0035*sin(_Time.y*1.1+p.x),.003*flow);
                float fiber=SAMPLE_TEXTURE2D(_FiberMap,sampler_FiberMap,brush).r;
                half alpha=cover;
                if (i.level>0)
                {
                    float depth=i.level/max(.08,sqrt(mask));
                    float cut=.14+.72*depth;
                    float aa=max(.045,fwidth(fiber));
                    alpha*=smoothstep(cut-aa,cut+aa,fiber)*smoothstep(.19,.65,mask)*.65;
                }
                clip(alpha-.005);
                float brushMark=smoothstep(.54,.80,fiber)*smoothstep(.42,.61,paint.b);
                half3 tint=MeadowPigment(_RootColor.rgb,_TipColor.rgb,paint,.21+.62*i.level,brushMark,mask,p,.5);
                return half4(MixFog(tint*MeadowLight(i.world),i.fog),alpha);
            }
            ENDHLSL
        }
    }
}
