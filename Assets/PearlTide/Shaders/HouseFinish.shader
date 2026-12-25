Shader "PearlTide/Coral Bay/House Finish"
{
    Properties
    {
        [MainColor] _BaseColor("Finish color", Color) = (1,1,1,1)
        [Enum(PearlTide.Presentation.HouseFinishPattern)] _Pattern("Finish pattern", Float) = 0
        _Smoothness("Smoothness", Range(0,1)) = 0.27
        _Metallic("Metallic", Range(0,1)) = 0
        [ToggleUI] _SplitGrain("Split timber grain", Float) = 0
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
            #pragma multi_compile _ _FORWARD_PLUS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "RoomLight.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Pattern, _Smoothness, _Metallic, _SplitGrain;
            CBUFFER_END
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                float2 metres : TEXCOORD1;
                half3 normal : TEXCOORD2;
                half3 course : TEXCOORD3;
                half fog : TEXCOORD4;
                float4 courseData : TEXCOORD5;
            };
            Varyings Vert(float4 position : POSITION, float3 normal : NORMAL, float4 tint : COLOR)
            {
                Varyings o;
                o.courseData = tint;
                o.world = TransformObjectToWorld(position.xyz);
                o.clip = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normal);
                float3 scale = float3(length(TransformObjectToWorldDir(float3(1,0,0),false)),
                                      length(TransformObjectToWorldDir(float3(0,1,0),false)),
                                      length(TransformObjectToWorldDir(float3(0,0,1),false)));
                float3 p = position.xyz * scale;
                float3 n = normalize(normal / max(scale,0.0001));
                float3 along = abs(n.y) > 0.999 ? float3(1,0,0) : normalize(cross(float3(0,1,0),n));
                o.metres = float2(dot(p,along),dot(p,cross(n,along)));
                o.course = TransformObjectToWorldDir(along / max(scale,0.0001));
                o.fog = ComputeFogFactor(o.clip.z);
                return o;
            }
            float Hash(float2 cell)
            {
                float3 h = frac(cell.xyx * float3(.1031,.11369,.13787));
                h += dot(h,h.yzx+19.19);
                return frac((h.x+h.y)*h.z);
            }
            // Pixel coverage of a narrow feature, including when it is smaller than a pixel.
            float Band(float distance,float halfWidth,float pixel)
            {
                float w=max(pixel,.0001);
                return saturate((min(distance+w*.5,halfWidth)-max(distance-w*.5,-halfWidth))/w);
            }
            // All distances are in metres. End joints and long edges use the same physical gap.
            float WoodEnd(float index, float row)
            {
                return index*2.75 + .68*(Hash(float2(index,row))-.5);
            }
            void Timber(float2 uv, float2 pixel, out float tone, out float2 slope, out float polish)
            {
                const float height=.32;
                float row=floor(uv.y/height);
                float x=uv.x+2.75*Hash(float2(row,9.4));
                float index=floor(x/2.75);
                float start=WoodEnd(index,row), end=WoodEnd(index+1,row);
                if(x<start){end=start;index-=1;start=WoodEnd(index,row);}
                else if(x>end){start=end;index+=1;end=WoodEnd(index+1,row);}
                float2 p=float2(x-start,uv.y-row*height);
                float2 extent=float2(end-start,height);
                float2 dist=min(p,extent-p);
                float2 aa=max(pixel*.55,.0004);
                float2 joint=1-smoothstep(max(0,.003-aa),.003+aa,dist);
                joint*=saturate(.006/aa);
                float2 bevel=(1-smoothstep(.003,.014+aa,dist))*(1-joint);
                float2 side=sign(p-extent*.5);
                float seed=Hash(float2(index+13.1,row+3.7));
                float cut=Hash(float2(row+4.8,index));
                // Long growth rings bend around an eccentric core, interrupted by short pores.
                float u=p.x/(end-start);
                float v=p.y/height;
                float centre=lerp(-.74,1.74,cut);
                float wave=.055*sin(p.x*2.4+seed*16)+.022*sin(p.x*5.3+cut*11);
                float2 ringUV=float2((u-seed)*lerp(.48,1.7,seed),(v-centre+wave)*1.7);
                float growth=length(ringUV);
                float phase=growth*4.8+.19*sin(growth*11.3+seed*8)+seed*9;
                float rings=cos(6.283185*phase);
                float resolved=saturate(1-pixel.y*67-pixel.x*5);
                float ribbon=.55+.45*sin(u*5+v*1.5+seed*12);
                float latewood=smoothstep(.4,.96,rings)*resolved*ribbon;
                float fibres=sin(p.y*308+wave*34+seed*47+sin(p.x*5+cut*17));
                float pores=smoothstep(.50,.96,fibres)*smoothstep(-.25,.72,sin(p.x*19+phase*3.1))
                            *saturate(1-pixel.y*108-pixel.x*7);
                float2 knotUV=float2((u-(.16+.68*seed))*extent.x/.105,(v-centre)*height/.029);
                float knotRadius=length(knotUV);
                float knot=(1-smoothstep(.13,.75,knotRadius))*(1-cut*.5);
                tone=.99+(seed-.5)*.31+(cut-.5)*.13+.034*sin(phase*2.1)
                    -.12*latewood-.059*pores-.26*knot;
                tone*=1-.50*max(joint.x,joint.y);
                tone+=bevel.y*side.y*.085-.035*bevel.x;
                slope=bevel*side*float2(.40,.55);
                slope.y+=.042*sin(6.283185*phase)*resolved;
                polish=.035*(seed-.5)+.035*latewood-.045*pores;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv=i.metres;
                float2 size=float2(3.25,.48);
                if (_Pattern==1) size=float2(1.42,.76);
                if (_Pattern==2) size=float2(.92,.40);
                if (_Pattern==3) size=float2(.80,.74);
                if (_Pattern==4) size=float2(.89,.74);
                if (_Pattern==5) size=float2(1.05,3.2);
                if (_Pattern==7) size=float2(1.8,.55);
                if (_Pattern==8) size=float2(.30,.30);
                float2 tile=uv/size;
                float row=floor(tile.y);
                bool courses=i.courseData.b>.20 && i.courseData.b<.55 && (_Pattern==3 || _Pattern==4);
                bool tileEnd=courses && i.courseData.b<.35;
                float seed=courses ? i.courseData.r*19.0 : row;
                if (_Pattern==0 || _Pattern==1 || _Pattern==2 || _Pattern==4)
                    tile.x+=courses ? frac(seed)*.87 : frac(row*.5)+.22*Hash(float2(row,4));
                // Soft joints with a wide face and a narrow lit bevel read at building distance.
                float2 fw=max(fwidth(uv)/size,.0001);
                float2 cell=frac(tile);
                float t=courses ? i.courseData.g : cell.y;
                float2 edge=.5-abs(cell-.5);
                float2 seam=(1-smoothstep(.008,.041+fw*.45,edge))*saturate(.29/fw);
                float piece=Hash(float2(floor(tile.x),seed))-.5;
                float mottle=sin(uv.x*2.1+.7*sin(uv.y*4))*sin(uv.y*3.2+sin(uv.x*2));
                half3 n=normalize(i.normal);
                float relief=0;
                float tone=1;
                float polish=0;
                if (_Pattern==0)
                {
                    float2 slope;
                    Timber(uv,fwidth(uv),tone,slope,polish);
                    n=normalize(n+i.course*slope.x+cross(n,i.course)*slope.y);
                }
                else if (_Pattern==1 || _Pattern==2)
                {
                    float bevel=1-smoothstep(.012,.12+fw.y,1-cell.y);
                    tone+=piece*(_Pattern==1?.19:.26)+mottle*.034-max(seam.x,seam.y)*.30+bevel*.10;
                }
                else if (_Pattern==3)
                {
                    float roll=6.28318*(cell.x-.15);
                    relief=.56*sin(roll)*saturate(1-fw.x);
                    tone+=.13*cos(roll)+.24*piece-.20*smoothstep(.70,1,t)+.08*(1-smoothstep(.02,.14,t));
                }
                else if (_Pattern==4)
                {
                    float chamfer=abs(cell.x-.5)*.10;
                    float edgeLight=1-smoothstep(chamfer,chamfer+.09,t);
                    tone+=piece*.32-seam.x*.28-.23*smoothstep(.71,1,t)+edgeLight*.10;
                    relief=.11*(cell.x-.5)+.07*piece;
                }
                else if (_Pattern==5)
                {
                    relief=.52*sin(6.28318*tile.x)*exp(-edge.x*19)*saturate(1-fw.x);
                    tone+=.19*exp(-edge.x*23)*saturate(1-fw.x)-.065*exp(-abs(cell.x-.09)*20);
                }
                else if (_Pattern==7)
                {
                    float strata=uv.y*34 + .75*sin(uv.x*2.7) + .30*sin(uv.x*6.8+uv.y);
                    tone+=.042*sin(strata)*saturate(1-fwidth(strata))+.025*mottle+.045*piece-.08*max(seam.x,seam.y);
                }
                else if (_Pattern==8)
                {
                    tone+=.11*piece+.035*mottle+.14*max(seam.x,seam.y);
                    polish-=.30*max(seam.x,seam.y);
                }
                else tone+=mottle*.032;
                if(_Pattern==4 && abs(i.courseData.b-.62)<.02)
                {
                    tone=.94+(i.courseData.r-.5)*.32+.035*mottle-.18*smoothstep(.60,1,i.courseData.g);
                    relief=(i.courseData.r-.5)*.10;
                    if(_SplitGrain>.5)
                    {
                        float fibres=uv.x*35+i.courseData.r*18+.65*sin(uv.y*2.4+i.courseData.r*5);
                        float ridge=sin(fibres)+.35*sin(fibres*2.15);
                        float resolved=saturate(1-fwidth(fibres)*.45);
                        tone+=.062*ridge*resolved;
                        relief+=.095*cos(fibres)*resolved;
                    }
                }
                float fired=0;
                bool formed=abs(i.courseData.b-.84)<.02;
                bool flatTile=_Pattern==2 && abs(i.courseData.b-.68)<.02;
                if ((_Pattern==3 && formed) || flatTile)
                {
                    // The profile and lap already catch the light. Keep firing variation at
                    // tile scale so adjacent pieces stay legible at construction-camera distance.
                    float run=i.courseData.g;
                    float kiln=flatTile ? i.courseData.r-.5 : Hash(float2(i.courseData.r*119,floor(run)))-.5;
                    float t=flatTile ? saturate(run) : frac(run);
                    float cloud=sin(uv.y*3.8+kiln*12+.55*sin(uv.x*4.1));
                    float px=fwidth(i.courseData.a), py=fwidth(run);
                    float toe=flatTile ? .042*(1-smoothstep(0,.12,t)) : 0;
                    float joint=Band(min(i.courseData.a,1-i.courseData.a),flatTile?.024+toe:.009,px);
                    float overlap=Band(t-.974,.026,py);
                    tone=1.015+kiln*(flatTile?.32:.19)+.022*cloud
                         -.08*smoothstep(.66,1,t)-.20*overlap-(flatTile?.32:.06)*joint;
                    relief=0;
                    float lip=Band(t-.035,.035,py);
                    n=normalize(n+cross(n,i.course)*(.12*lip-.07*overlap));
                    polish=-.04+.035*kiln;
                    fired=kiln+.18*cloud;
                }
                if(_Pattern==5 && formed)
                {
                    float panel=i.courseData.r-.5;
                    float broad=sin(uv.y*1.9+panel*8+.45*sin(uv.x*3.6));
                    relief=.017*broad;
                    float x=i.courseData.a;
                    float fold=Band(x-.952,.028,fwidth(x));
                    float pan=sin(saturate(x)*3.14159);
                    tone=1+.14*panel+.015*broad+.038*pan-.17*fold;
                    polish=.06*panel-.14*(1-pan);
                }
                if(tileEnd || ((_Pattern==2 || _Pattern==5) && abs(i.courseData.b-.25)<.02))
                { tone=.78+.08*i.courseData.r; relief=0; }
                if((_Pattern==2 || _Pattern==3 || _Pattern==4) && abs(i.courseData.b-.75)<.02)
                {
                    relief=0;
                    tone=.88+.17*i.courseData.g+.12*i.courseData.r;
                }
                InputData input=(InputData)0;
                input.positionWS=i.world;
                input.normalWS=normalize(n+i.course*relief);
                input.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.world);
                input.shadowCoord=TransformWorldToShadowCoord(i.world);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    input.shadowCoord=ComputeScreenPos(TransformWorldToHClip(i.world));
                #endif
                input.bakedGI=RoomIndirect(i.world,input.normalWS,SampleSH(input.normalWS));
                input.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.clip);
                input.shadowMask=half4(1,1,1,1);
                SurfaceData surface=(SurfaceData)0;
                surface.albedo=_BaseColor.rgb*tone;
                // Glazed white and neutral custom tints stay neutral.
                float chroma=max(_BaseColor.r,max(_BaseColor.g,_BaseColor.b))-min(_BaseColor.r,min(_BaseColor.g,_BaseColor.b));
                surface.albedo*=1+fired*saturate(chroma*3)*half3(.055,.11,-.09);
                surface.smoothness=saturate(_Smoothness+polish);
                surface.metallic=_Metallic;
                surface.occlusion=1;
                surface.alpha=1;
                half4 color=UniversalFragmentPBR(input,surface);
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
