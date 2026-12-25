Shader "PearlTide/Firefly Cove/Luminous strand"
{
    Properties
    {
        [HDR] _Glow("Wet sand emission",Color)=(.002,.23,.58,1)
        [HideInInspector] _MainTex("Previous afterglow",2D)="black"{}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+40" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend One One ZWrite Off Offset -1,-1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/PearlTide/Scenery/new water/Shaders/GoodWaterFoamFilm.hlsl"
            #include "FireflyPlankton.hlsl"
            float4 _Glow;
            TEXTURE2D(_FireflyAfterglow); SAMPLER(sampler_FireflyAfterglow);
            TEXTURE2D(_ShoreHistory); SAMPLER(sampler_ShoreHistory);
            TEXTURE2D(_LocalFoam); SAMPLER(sampler_LocalFoam);
            TEXTURE2D(_PriorIslandFoam);
            TEXTURE2D(_PriorDetailFoam);
            float4 _LocalFoamWindow, _PriorDetailWindow;
            float _IslandFoamBlend, _DetailFoamBlend;
            float4 _ShoreRegion;
            float _HasSandHistory, _StrandStrength, _SeaLevel;
            struct V {float4 pos:SV_POSITION;float3 world:TEXCOORD0;};
            V vert(float3 p:POSITION){V o;o.world=TransformObjectToWorld(p);o.pos=TransformWorldToHClip(o.world);return o;}
            half4 frag(V i):SV_Target
            {
                float night = FireflyDarkness();
                if (_HasSandHistory < .5 || night <= 0) return 0;
                float2 uv = (i.world.xz-_ShoreRegion.xy)*_ShoreRegion.zw+float2(.5,.25);
                if (any(uv<=0) || any(uv>=1)) return 0;
                float4 foam = SAMPLE_TEXTURE2D(_ShoreHistory,sampler_ShoreHistory,uv);
                if (_IslandFoamBlend < 1)
                    foam = lerp(SAMPLE_TEXTURE2D_LOD(_PriorIslandFoam,sampler_ShoreHistory,uv,0),foam,_IslandFoamBlend);
                float2 local = (i.world.xz-_LocalFoamWindow.xy)*_LocalFoamWindow.z;
                if (_LocalFoamWindow.z > 0 && all(local>0) && all(local<1))
                {
                    float border = min(min(local.x,local.y),min(1-local.x,1-local.y));
                    float4 detail = SAMPLE_TEXTURE2D_LOD(_LocalFoam,sampler_LocalFoam,local,0);
                    float2 prior = (i.world.xz-_PriorDetailWindow.xy)*_PriorDetailWindow.z;
                    if (_PriorDetailWindow.z > 0 && all(prior>0) && all(prior<1))
                        detail = lerp(SAMPLE_TEXTURE2D_LOD(_PriorDetailFoam,sampler_LocalFoam,prior,0),detail,_DetailFoamBlend);
                    foam = lerp(foam,detail,smoothstep(0,.10,border));
                }
                float remaining = SAMPLE_TEXTURE2D(_FireflyAfterglow,sampler_FireflyAfterglow,uv).r;
                float trace = smoothstep(.012,.26,foam.r)*(1-smoothstep(.02,.14,foam.b));
                float span;
                float2x2 metric = FireflyDiscMetric(i.world.xz,span);
                float3 glow = FireflyTint(_Glow.rgb,FireflyPigment(i.world.xz,_Time.y));
                float grains = FireflyMotes(i.world.xz,metric,span,remaining,true,0,trace);
                float colony = FireflyColony(i.world.xz);
                // Match the beach material's deposited foam silhouette as the wash drains.
                float2 sand = i.world.xz-_ShoreRegion.xy;
                float grain = FoamNoise(sand*8.2);
                float decay = smoothstep(0,.24+.76*grain,foam.g);
                if (_FoamRelief>0)
                {
                    float upperBeach = smoothstep(-.18,.24,i.world.y-_SeaLevel);
                    float age = (1-foam.g)*lerp(1.15,2.8,upperBeach);
                    decay = saturate(1-age*(.94+.12*grain));
                }
                float cover = saturate(_StrandStrength*1.18*foam.r*decay*(1-smoothstep(.07,.32,foam.b)));
                if (_FoamRelief>0) cover = SandcastleFoam(sand,cover);
                float3 grainLight = glow*2.1*grains*(.25+.75*colony)*trace;
                return half4((FireflyFoamGlow*cover+grainLight)*night,0);
            }
            ENDHLSL
        }
        Pass
        {
            Name "AgeAfterglow"
            Tags { "LightMode"="FireflyAfterglowHistory" }
            Cull Off ZWrite Off ZTest Always
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment age
            #include "UnityCG.cginc"
            #include "FireflyPlankton.hlsl"
            sampler2D _MainTex, _ShoreHistory, _LocalFoam, _BeachHeight;
            float4 _ShoreRegion, _LocalFoamWindow, _BeachOrigin;
            float _LifeStep, _FlowStep, _FlowTime, _BreakerScale;
            float4 age(v2f_img i):SV_Target
            {
                float4 foam = tex2D(_ShoreHistory,i.uv);
                float2 world = (i.uv-float2(.5,.25))/_ShoreRegion.zw + _ShoreRegion.xy;
                float2 local = (world-_LocalFoamWindow.xy)*_LocalFoamWindow.z;
                float2 border = min(local,1-local);
                float detail = smoothstep(0,.10,min(border.x,border.y));
                if (detail > 0) foam = lerp(foam,tex2D(_LocalFoam,local),detail);
                float remaining = max(0,tex2D(_MainTex,i.uv).r-_LifeStep);
                // Only a fresh wash deposits light. Dry foam cannot recharge it.
                float deposit = smoothstep(.002,.025,foam.b)*smoothstep(.02,.14,foam.r);
                float strand = max(remaining,deposit);
                // R stays on the sand; G carries the disturbed water across frames.
                if (foam.b<=.008 || foam.b>=3 || _BreakerScale<=0)
                    return float4(strand,0,0,0);
                float h = tex2Dlod(_BeachHeight,float4(i.uv,0,0)).r;
                float hx = tex2Dlod(_BeachHeight,float4(i.uv+float2(_ShoreRegion.z,0),0,0)).r;
                float hz = tex2Dlod(_BeachHeight,float4(i.uv+float2(0,_ShoreRegion.w),0,0)).r;
                float2 slope = float2(hx-h,hz-h);
                float2 inland = slope*rsqrt(max(dot(slope,slope),1e-6));
                float2 beach = world-_BeachOrigin.xy;
                float phase = FireflyWavePhase(h,beach,_FlowTime);
                float2 current = FireflyCurrent(beach,_FlowTime,inland,phase);
                float dt = min(_FlowStep,.15);
                float2 upstream = i.uv-current*dt*_ShoreRegion.zw;
                float density = tex2Dlod(_MainTex,float4(upstream,0,0)).g;
                density = max(0,density*exp2(-1.25*_FlowStep)-.075*_FlowStep);
                float2 tangent = float2(-inland.y,inland.x);
                float2 q = (beach-current*.45)*.68+.06*_FlowTime;
                float strands = .6*FireflyNoise(q)+.4*FireflyNoise(q+.85*tangent);
                float breaking = smoothstep(.85,.99,sin(phase))*saturate(_BreakerScale);
                float source = breaking*smoothstep(.37,.77,strands)*(1-smoothstep(1.1,2.8,foam.b));
                density = saturate(density+source*(1-exp(-4*dt)));
                return float4(strand,density,0,0);
            }
            ENDCG
        }
    }
}
