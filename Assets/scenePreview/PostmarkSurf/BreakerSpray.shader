Shader "Postmark/Breaker spray"
{
    Properties
    {
        [NoScaleOffset] _BreakSections("Wave cross sections",2D)="black" {}
        _SeaLevel("Mean sea level",Float)=-.3
        _DropDensity("Detached lip droplets",Range(0,2))=1
        _ImpactDrops("Impact splash droplets",Range(0,2))=1
        _LipFollow("Old foam minimum lip follow",Range(0,1))=.25
        _RollerDensity("Impact sheets",Range(0,2))=1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+24" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            // The traced surface writes its true hit depth, not the proxy box.
            ZWrite On
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SprayVert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/scenePreview/new water/Shaders/GoodWaterWaves.hlsl"
            #include "SurfBreak.hlsl"
            float _DropDensity, _RollerDensity, _ImpactDrops, _LipFollow;
            struct Output
            {
                float4 clip : SV_POSITION;
                float4 uv : TEXCOORD0;
                float4 tint : TEXCOORD1;
                // xyz holds the hull position or sheet layer. w selects the
                // primitive. Keep SV_POSITION plus varyings within 16 slots.
                float4 state : TEXCOORD2;
                nointerpolation float4 curl1 : TEXCOORD3;
                nointerpolation float4 ball1 : TEXCOORD4;
                nointerpolation float4 ball2 : TEXCOORD5;
                nointerpolation float4 ball3 : TEXCOORD6;
                nointerpolation float4 curl2 : TEXCOORD7;
                nointerpolation float4 curl3 : TEXCOORD8;
                nointerpolation float4 bud1 : TEXCOORD9;
                nointerpolation float4 bud2 : TEXCOORD10;
                nointerpolation float4 bud3 : TEXCOORD11;
                nointerpolation float4 bead0 : TEXCOORD13;
                nointerpolation float4 bead2 : TEXCOORD14;
            };
            #include "ImpactCurtain.hlsl"
            #include "CrestVolume.hlsl"

            // Sample the same lip station just before release, staying on the
            // same 45 m wave across a clock wrap. The jet leaves this moving
            // frame along the local shoreward normal of the crest.
            float3 LipReleaseVelocity(float x,float q,float crest,float2 section,
                                      float time,float drift,float jet)
            {
                const float interval=.08;
                float prior=CrestZ(x,time-interval);
                prior+=45*round((crest-prior)/45);
                float2 coords; float weight;
                float2 previous=SectionAt(x,prior+q,time-interval,drift-interval,coords,weight).xy;
                float2 motion=(section-previous+float2(crest-prior,0))/interval;
                float2 heading=normalize(float2(CrestZ(x-.5,time)-CrestZ(x+.5,time),1));
                return float3(heading.x*jet,clamp(motion.y,-4,0),motion.x+heading.y*jet);
            }

            void ImpactDrops(float3 source,float2 corner,float4 seed,inout Output o)
            {
                // Follow the continuous peel. Directions stay in
                // world space even if the viewer moves around the breaker.
                float x=.44*round(source.x/.44);
                float refTime=ImpactTime(x);
                float period=45.0/3.65;
                float now=_RideClock-period*round((_RideClock-refTime)/period);
                [branch] if(now<refTime-.43 || now>refTime+.68)return;
                float launch=FoamHit(x,refTime,now)+.008+.092*source.z*source.z;
                float dt=now-launch;
                float span=.28+.29*seed.y;
                [branch] if(dt<=0 || dt>=span)return;
                float u=dt/span;
                float sn,cs;
                sincos(lerp(-.48,2.39,seed.z),sn,cs);
                float2 front; float w;
                float3 p=ContactSurface(x+.5*sn,SplashCenterZ(x,launch,_SurfDrift-dt)+.5*cs,
                                        launch,_SurfDrift-dt,front,w);
                float gate=smoothstep(.78,.98,w)*smoothstep(2.5,3.8,front.y)
                          *(1-smoothstep(5.64,6.55,front.y));
                float speed=lerp(2.1,6.8,seed.w);
                p.y+=.085;
                float3 v=float3(sn*speed,8.75*span,3.65+cs*speed);
                p+=v*dt;
                p.y-=8.75*dt*dt;
                v.y-=17.5*dt;

                float eye=distance(p,_WorldSpaceCameraPos);
                float fade=smoothstep(0,.095,u)*(1-smoothstep(.67,1,u));
                float alpha=gate*fade*_ImpactDrops*_RollerDensity
                           *smoothstep(.45,1.6,eye)*(1-smoothstep(35,68,eye));
                [branch] if(alpha<.01)return;
                // Camera-facing quad, elongated along projected velocity.
                float3 center=TransformWorldToView(p);
                float2 axis=mul((float3x3)UNITY_MATRIX_V,v).xy;
                float len=length(axis);
                float2 dir=len>.001 ? axis/max(.001,len) : float2(0,1);
                float sizeSeed=seed.x/.48;
                float r=(.032+.073*sizeSeed*sizeSeed)*(.63+.37*fade);
                center.xy+=r*(float2(dir.y,-dir.x)*corner.x+dir*corner.y*(1+.14*len));
                o.clip=mul(UNITY_MATRIX_P,float4(center,1));
                o.uv=float4(corner,seed.yw);
                o.tint.a=saturate(alpha);
            }

            Output SprayVert(float3 source:POSITION,float2 corner:TEXCOORD0,float4 seed:TEXCOORD1)
            {
                Output o=(Output)0;
                o.clip=float4(0,0,-2,1);
                [branch] if(source.y>=10 && source.y<=13){CurtainVertex(source,corner.x,seed,o);return o;}
                [branch] if(source.y==8){CrestHull(source,corner,seed,o);return o;}
                [branch] if(source.y!=5)return o;

                // Share the existing quad pool with the detached lip drops.
                [branch] if(seed.x<.81)
                {
                    [branch] if(_ImpactDrops>0 && _RollerDensity>0)
                        ImpactDrops(source,corner,seed,o);
                    return o;
                }
                float life=.31+.26*seed.x;
                float a=frac(_SurfDrift/life+source.z);
                float dt=a*life;
                float time=_RideClock-dt;
                float drift=_SurfDrift-dt;
                float x=source.x;
                float crest=CrestZ(x,time);
                crest+=45*round((BreakZ(x,time*(TWO_PI*3.65/45))+1-crest)/45);
                float q=LipUndersideQ(x,drift,seed.zw);
                float2 front;float w;
                float4 s=SectionAt(x,crest+q,time,drift,front,w);
                float gate=smoothstep(-3.35,-.9,front.y)*(1-smoothstep(2.36,3.78,front.y+3.65*dt));
                gate*=smoothstep(.66,.96,w)*smoothstep(.52,.77,seed.x)*_DropDensity;
                [branch] if(gate<.005)return o;
                float3 p=float3(x,_SeaLevel+s.y,crest+q+s.x);
                float3 v=LipReleaseVelocity(x,q,crest,s.xy,time,drift,1.84+1.25*seed.z);
                v.xy+=float2(.98*(seed.w-.5),-.24-1.06*seed.y);
                v.x*=.76;
                v.z=lerp(3.65,v.z,.60);
                p+=v*dt;
                p.y-=4.905*dt*dt;
                v.y-=9.81*dt;
                float eye=distance(p,_WorldSpaceCameraPos);
                float opacity=gate*smoothstep(.05,.28,a)*(1-smoothstep(.54,1,a));
                opacity*=smoothstep(_SeaLevel+.32,_SeaLevel+1.16,p.y)*smoothstep(.62,2.85,eye)*(1-smoothstep(28,60,eye));
                [branch] if(opacity<.015)return o;
                float3 center=TransformWorldToView(p);
                float2 axis=mul((float3x3)UNITY_MATRIX_V,v).xy;
                float2 dir=axis*rsqrt(.00001+dot(axis,axis));
                float radius=.017+.039*seed.w*seed.w;
                center.xy+=radius*(float2(dir.y,-dir.x)*corner.x+dir*corner.y*1.37);
                o.clip=mul(UNITY_MATRIX_P,float4(center,1));
                o.uv=float4(corner,seed.yw);
                o.tint.a=saturate(opacity);
                return o;
            }

            half4 Frag(Output i,out float depth:SV_Depth):SV_Target
            {
                depth=i.clip.z;
                [branch] if(i.state.w>1.5)return CrestVolume(i,depth);
                [branch] if(i.state.w<-1.5)return CurtainColor(i);
                float2 d=i.uv.xy;
                float opacity=smoothstep(.08,.31,1-dot(d,d))*i.tint.a;
                clip(opacity-.045);
                half3 drop=lerp(half3(.25,.79,.95),half3(1,1.05,1.04),smoothstep(-.15,.06,d.y));
                return half4(opacity*drop,opacity);
            }
            ENDHLSL
        }
    }
}
