Shader "Postmark/Spindrift"
{
    Properties { [NoScaleOffset] _Whitewater("Air and foam",2D)="gray" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+31" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Whitewater); SAMPLER(sampler_Whitewater);
            struct V { float4 pos:SV_POSITION; half4 seed:COLOR; float4 uv:TEXCOORD0; };
            V vert(float3 p:POSITION,half4 color:COLOR,float4 uv:TEXCOORD0)
            {
                V o;
                o.pos=TransformObjectToHClip(p);
                o.seed=color;
                o.seed.a=(uv.x>1.5 ? 1 : color.a)*smoothstep(.56,2.4,o.pos.w);
                o.uv=uv;
                return o;
            }

            // Match the wave's turquoise impact sheets and the two bands of
            // light on the foam. Use the project foam tile only to bend edges.
            static const half3 sky=half3(.34,.86,1);
            static const half3 foam=half3(.96,1.04,1.06);
            float peak(float x,float width)
            {
                float d=saturate(1-abs(x)/width);
                return d*d*(3-2*d);
            }
            half4 Sheet(V i)
            {
                float u=i.uv.x-2, t=i.uv.y, age=i.uv.z, seed=i.uv.w;
                float side=(2*u-1)*(seed<.5 ? -1 : 1);
                float phase=frac(seed*7.32);
                float2 tile=SAMPLE_TEXTURE2D(_Whitewater,sampler_Whitewater,
                    float2(side*.17+seed,t*.12+.43*seed-.04*age)).rg-.5;
                float s=side+.067*tile.x+(.11+.14*phase)*t*(1-t)*4-.14*t;
                float crown=.52-.32*s*s+.08*tile.y
                    +(.27+.16*phase)*peak(s+.51,.30)
                    +.46*peak(s-.05,.40)
                    +(.24+.18*(1-phase))*peak(s-.58,.32);
                float drain=smoothstep(.4,.98,age);
                float base=drain*(1.13+.21*tile.y+.15*sin(11*s+seed*16))+.04*side*side;
                float border=min(crown-t,min(t-base,.94-abs(side)-.12*t));
                // A pair of small windows stretches into the receding sheet.
                float2 hole=float2(s+.23-.19*t,t-.29-.1*phase);
                float2 slit=float2(s-.34+.09*t,t-.285);
                float cut=min(length(hole*float2(1.7,.78))-.052-.12*drain,
                              length(slit*float2(2.2,.85))-.04-.09*drain);
                float edge=min(border,cut);
                float aa=clamp(.62*fwidth(edge),.002,.055);
                float opacity=smoothstep(-aa,aa,edge)*i.seed.a;
                clip(opacity-.01);
                float lit=t+.15*s+.11*tile.x;
                half3 body=lerp(half3(.045,.55,.81),sky,smoothstep(.14,.19,lit));
                float rim=min(min(crown-t,.94-abs(side)-.12*t),min(cut+.035,t-base+.043));
                float white=1-smoothstep(.062-aa,.076+aa,rim+.035*tile.y);
                white=max(white,smoothstep(.61,.64,lit+.095*sin(10*s+seed*9)));
                return half4(lerp(body,foam,white),opacity);
            }

            half4 frag(V i):SV_Target
            {
                if(i.uv.x>1.5)return Sheet(i);
                // The particle renderer stretches the drop along its velocity.
                float2 d=i.uv.xy*2-1;
                d.x*=1.08+.32*d.y;
                float edge=1-dot(d,d);
                float aa=clamp(.58*fwidth(edge),.025,.38);
                float opacity=smoothstep(-aa,aa,edge)*i.seed.a;
                clip(opacity-.02);
                float white=smoothstep(-.35,-.14,d.y+.24*d.x+.15*i.seed.r);
                return half4(lerp(half3(.24,.76,.95),foam,white),opacity);
            }
            ENDHLSL
        }
    }
}
