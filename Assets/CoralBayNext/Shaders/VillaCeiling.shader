Shader "Coral Bay/Villa Ceiling"
{
    Properties
    {
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [Enum(Palm,0,Teak,1,Ash,2)] _Joinery("Cladding", Float) = 0
        _Smoothness("Smoothness", Range(0,1)) = .28
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Joinery, _Smoothness;
            CBUFFER_END
            struct Varyings
            {
                float4 clip:SV_POSITION;
                float3 world:TEXCOORD0;
                float3 normal:TEXCOORD1;
                float2 board:TEXCOORD2;
                half fog:TEXCOORD3;
                half4 timber:TEXCOORD4;
            };
            Varyings Vert(float4 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0,half4 color:COLOR)
            {
                Varyings o;
                o.world=TransformObjectToWorld(p.xyz);
                o.clip=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(n);
                o.board=uv;o.timber=color;
                o.fog=ComputeFogFactor(o.clip.z);
                return o;
            }
            float hash12(float2 p)
            {
                float3 v=frac(p.xyx*float3(.1031,.1030,.0973));
                v+=dot(v,v.yzx+33.33);
                return frac((v.x+v.y)*v.z);
            }
            half4 Frag(Varyings i):SV_Target
            {
                float2 uv=i.board;
                bool beam=i.timber.a<.5;
                float pitch=_Joinery==0?.84:(_Joinery==1?.32:.46);
                float courseY=uv.y/pitch;
                float pixel=max(.0001,fwidth(uv.y));
                float seed=frac(sin(floor(courseY)*37.63)*637.92);
                float along=uv.x+(beam?5:seed*12);
                float bands=(uv.y+.006*sin(along*3.1)+.009*sin(along*1.7+uv.y*9))*132;
                float grain=.056*sin(bands)*saturate(1-pixel*40)
                           +.027*sin(bands*2.71+.8*sin(bands*.67))*saturate(1-pixel*100);
                float edge=frac(courseY)*pitch;
                float joint=(1-smoothstep(.001,.004+pixel,min(edge,pitch-edge)))*saturate(.012/pixel);
                float lip=(1-smoothstep(.003,.011+pixel,edge))*saturate(.012/pixel);
                float tone=1+.55*grain+.105*(seed-.5)-.28*joint+.085*lip;
                half3 panelColor=_BaseColor.rgb;
                if(_Joinery==0)
                {
                    // Reed bundles run up the pitch, bound across the slope.
                    float strand=uv.x+.004*sin(uv.y*7+uv.x*13)+.002*sin(uv.y*19+uv.x*27);
                    float bundle=strand*6;
                    float reed=strand*82+.31*sin(strand*83);
                    float course=uv.y*2.15+.006*sin(uv.x*11)+.003*sin(uv.x*27);
                    float row=floor(course);
                    float fibre=hash12(float2(floor(reed),row));
                    float straw=hash12(float2(floor(bundle),row));
                    float binding=abs(frac(course+.5)-.5);
                    float thread=1-smoothstep(.003,.012+fwidth(course),binding);
                    float overlap=1-smoothstep(0,.095,frac(course));
                    float detail=saturate(1-fwidth(reed)*.93);
                    tone=1+.16*(straw-.5)+.065*sin(bundle*2.3+row)
                        +detail*(.39*(fibre-.5)-.12*cos(reed*6.283))
                        -.14*overlap-.16*thread;
                    panelColor=lerp(half3(.72,.49,.295),panelColor,.48);
                }
                half3 albedo=panelColor*tone;
                if(beam)
                {
                    half3 wood=_Joinery==2?half3(.76,.56,.36):half3(.375,.153,.059);
                    float underside=i.timber.g;
                    float bevel=1-smoothstep(.02,.15,abs(underside-.707));
                    float profile=.66+.24*smoothstep(.06,.87,i.timber.r)+.17*underside+.14*bevel;
                    if(_Joinery==0)
                    {
                        float key=hash12(floor(float2(i.timber.b*1000,7)));
                        float2 knot=float2(frac(uv.x*.58+key)-.5,uv.y-.088);
                        float radius=length(knot*float2(9,37));
                        float curl=exp(-radius*radius);
                        float rings=sin(uv.y*243+curl*7+sin(uv.x*4+key)*1.7);
                        grain+=saturate(1-pixel*65)*(.054*rings+.08*sin(radius*15)*curl-.32*curl);
                        wood=i.timber.b>.14?half3(.405,.155,.055):half3(.64,.294,.106);
                    }
                    albedo=wood*profile*(1+grain);
                }
                InputData input=(InputData)0;
                input.positionWS=i.world;
                input.normalWS=normalize(i.normal);
                input.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.world);
                input.shadowCoord=TransformWorldToShadowCoord(i.world);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    input.shadowCoord=ComputeScreenPos(TransformWorldToHClip(i.world));
                #endif
                input.bakedGI=SampleSH(input.normalWS);
                input.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.clip);
                input.shadowMask=half4(1,1,1,1);
                // The roof screens direct sun. Use diffuse daylight bounced from sand and
                // deck, retaining local lamps without grazing sun leaks along roof seams.
                Light sun=GetMainLight();
                half3 light=lerp(input.bakedGI,SampleSH(half3(0,-1,0)),.35);
                light+=half3(.16,.15,.135)*saturate(sun.color)*smoothstep(-.08,.52,sun.direction.y);
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData=input;
                    uint count=GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light lamp=GetAdditionalLight(lightIndex,i.world,input.shadowMask);
                        half diffuse=saturate(dot(input.normalWS,lamp.direction));
                        light+=lamp.color*lamp.distanceAttenuation*lamp.shadowAttenuation*diffuse;
                    LIGHT_LOOP_END
                #endif
                half4 color=half4(albedo*light,1);
                color.rgb=MixFog(color.rgb,i.fog);
                return color;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}


