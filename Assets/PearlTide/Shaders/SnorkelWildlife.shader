Shader "PearlTide/Snorkel wildlife"
{
    Properties
    {
        [IntRange] _Species ("Species index", Range(0,13)) = 0
        _BodyScale ("Model scale in metres", Float) = 1
        _SwimPhase ("Swim phase", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" "DisableBatching"="True" }
        Cull Off
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float _Species, _BodyScale, _SwimPhase;
        CBUFFER_END
        struct Attributes { float4 pos:POSITION; float3 normal:NORMAL; half4 color:COLOR; float2 part:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Varyings { float4 pos:SV_POSITION; float3 model:TEXCOORD0; half3 normal:TEXCOORD1; half4 color:COLOR; float2 part:TEXCOORD2; half fog:TEXCOORD3; };
        Varyings vert(Attributes v)
        {
            UNITY_SETUP_INSTANCE_ID(v);
            Varyings o;
            float3 p=v.pos.xyz/max(.001,_BodyScale);
            o.model=p;
            float t=_Time.y*(2.3+(_Species==13)*2.0)+_SwimPhase;
            float tail=saturate((.20-p.z)*1.7);
            if (_Species==0 || _Species==7 || _Species==3)
            {
                if(v.part.x==3) p.y+=sin(t-abs(p.x)*3.3)*pow(abs(p.x),1.7)*.45;
                p.x+=sin(t-p.z*3)*tail*tail*.045;
            }
            else if (_Species==10 || _Species==11)
            {
                if(v.part.x==4)
                {
                    float reach=saturate((length(p.xz-float2(0,.1))-.08)*3.5);
                    p.x+=.043*reach*sin(t+v.part.y+reach*2);
                    p.z+=.026*reach*cos(t+v.part.y);
                    p.y+=.035*reach*reach*(.5+.5*sin(t+v.part.y+reach*4));
                }
                if(v.part.x==6) p.y+=.018*sin(t*2.8+p.z*24);
            }
            else
            {
                p.x+=tail*tail*(.10+(_Species==13)*.10)*sin(t*2-tail*4);
                if(v.part.x==2) p.z+=.12*abs(p.x)*sin(t+p.x);
                if(v.part.x==5) p.x+=.014*sin(t+v.part.y)*saturate(p.y*3);
            }
            o.pos=TransformObjectToHClip(p*_BodyScale);
            o.normal=TransformObjectToWorldNormal(v.normal); o.color=v.color;o.part=v.part;
            o.fog=ComputeFogFactor(o.pos.z);return o;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma multi_compile_instancing
            #pragma fragment frag
            #pragma multi_compile_fog
            half4 frag(Varyings i):SV_Target
            {
                float3 p=i.model; half3 c=i.color.rgb;float t=_Time.y+_SwimPhase;
                float s=_Species;float part=i.part.x;float2 q;
                if(part<.5 || ((s==0 || s==7) && part==3))
                {
                    if(s==0 || s==8)
                    {
                        q=frac((p.xz+float2(.013*sin(p.z*55),0))*float2(24,22))-.5;
                        c=lerp(c,half3(.79,.85,.78),(1-smoothstep(.13,.22,length(q)))*smoothstep(-.025,.035,p.y));
                    }
                    if(s==1) c=lerp(c,half3(.10,.58,.84),smoothstep(.63,.81,cos((p.y+.030*sin(p.z*5))*94)));
                    if(s==2) { c=lerp(c,half3(.16,.18,.18),smoothstep(.14,.16,p.z)); if(abs(p.z-.26)<.019 || abs(p.z-.08)<.018)c=half3(.94,.91,.72); }
                    if(s==3) {float2 cell=p.xz*12;cell.x+=.5*fmod(floor(cell.y),2);float2 d=abs(frac(cell)-.5);c=lerp(c,half3(.64,.62,.36),smoothstep(.43,.49,max(d.x,d.y))*smoothstep(.025,.09,p.y));}
                    if(s==5 || s==6)c+=.042*cos((p.y+.025*sin(p.z*29))*138);
                    if(s==7)c=lerp(c,half3(.84,.84,.72),saturate(-p.y*23)*.8+(.35*smoothstep(.65,.96,sin(p.x*21+p.z*16)))*smoothstep(.0,.04,p.z));
                    if(s==10)c=lerp(c,half3(.40,.19,.12),(.45+.35*sin(t*.85))*smoothstep(-.32,.6,sin(p.z*28+p.x*16)*cos(p.x*23-p.y*18)));
                    if(s==11)c=lerp(c,half3(.25,.19,.14),smoothstep(.32,.60,cos(37*p.z+5*abs(p.x)+t*2))*smoothstep(-.035,.04,p.y));
                    if(s==12)c=lerp(c,half3(.93,.84,.69),smoothstep(.15,.55,cos(50*p.z+8*p.y+sin(22*p.y))));
                    if(s==13)
                    {
                        q=float2(p.z*4.8,p.y*4.5);q.y+=.36*cos(floor(q.x)*2.8);float d=length((frac(q+.5)-.5)*float2(1,1.15));
                        c=lerp(c,half3(.20,.12,.09),1-smoothstep(.41,.44,d));
                        c=lerp(c,half3(.98,.89,.70),1-smoothstep(.32,.36,d));
                    }
                }
                #ifndef UNITY_COLORSPACE_GAMMA
                    c=SRGBToLinear(c);
                #endif
                Light sun=GetMainLight();float nd=dot(normalize(i.normal),sun.direction);
                c*=.72+.28*saturate(nd);return half4(MixFog(c,i.fog),1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma multi_compile_instancing
            #pragma fragment WildlifeDepth
            float WildlifeDepth(Varyings i) : SV_Target { return i.pos.z; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma multi_compile_instancing
            #pragma fragment WildlifeNormals
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "ReefDepthNormals.hlsl"
            half4 WildlifeNormals(Varyings i) : SV_Target
            {
                ReefNormalVaryings output = (ReefNormalVaryings)0;
                output.position = i.pos;
                output.normal = i.normal;
                return ReefNormalFragment(output);
            }
            ENDHLSL
        }
    }
}