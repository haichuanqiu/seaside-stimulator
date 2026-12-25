Shader "PearlTide/Coral Bay/Island Siding"
{
    Properties
    {
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [Enum(Lap,0,Batten,1,Cedar,2,Scallop,3,CoralStone,4,Brick,5)] _Pattern("Cladding", Float) = 0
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
            #include "RoomLight.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Pattern, _Smoothness;
            CBUFFER_END
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                float2 metres : TEXCOORD1;
                half3 normal : TEXCOORD2;
                half3 course : TEXCOORD3;
                half fog : TEXCOORD4;
                float4 piece : TEXCOORD5;
                float2 board : TEXCOORD6;
            };
            Varyings Vert(float4 position : POSITION,float3 normal : NORMAL,float4 piece : COLOR,float2 board : TEXCOORD0)
            {
                Varyings o;
                o.piece=piece;
                o.board=board;
                o.world=TransformObjectToWorld(position.xyz);
                o.clip=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(normal);
                float3 up=TransformObjectToWorldDir(float3(0,1,0));
                o.course=abs(dot(up,o.normal))>.999 ? TransformObjectToWorldDir(float3(1,0,0)) : normalize(cross(up,o.normal));
                float3 p=o.world-TransformObjectToWorld(float3(0,0,0));
                o.metres=float2(dot(p,o.course),dot(p,cross(o.normal,o.course)));
                o.fog=ComputeFogFactor(o.clip.z);
                return o;
            }
            float Seed(float x,float y)
            {
                float3 h=frac(float3(x,y,x)*float3(.1031,.11369,.13787));
                h+=dot(h,h.yzx+19.19);
                return frac((h.x+h.y)*h.z);
            }
            float Edge(float d,float width,float pixel)
            {
                return 1-smoothstep(width-pixel*.5,width+pixel*.5,d);
            }
            // Neighbouring pieces share the same cut, even with uneven widths.
            float Cut(float k,float row,float jitter)
            {
                return k+jitter*(Seed(k,row)-.5);
            }
            float Piece(float x,float row,float jitter,out float2 sides)
            {
                float j=floor(x);
                if(x<Cut(j,row,jitter))j--;
                else if(x>=Cut(j+1,row,jitter))j++;
                sides=float2(x-Cut(j,row,jitter),Cut(j+1,row,jitter)-x);
                return Seed(j+7,row+21);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv=i.metres;
                float2 px=max(fwidth(uv),.0001);
                float tone=1;
                float2 slope=0;
                float warmth=0;
                float3 grout=0;
                float mortar=0;
                // Assembled walls carry actual projecting courses. Keep the analytic
                // pattern for the temporary block preview during footprint edits.
                if(i.piece.a<0)
                {
                    tone=i.piece.r;
                    float seed=i.piece.g;
                    if(i.piece.b>.5)
                    {
                        float t=i.board.y;
                        if(_Pattern==0 || _Pattern==2 || _Pattern==3)
                            tone*=1.04-.10*t-.23*smoothstep(.78,1,t)+.12*Edge(t,.035,.04+fwidth(t));
                        if(_Pattern==2 || _Pattern==1)
                        {
                            float grain=sin(i.board.x*106+seed*42+sin(uv.y*6+seed*9));
                            tone+=grain*(_Pattern==2?.042:.012)*saturate(1-px.x*32);
                        }
                        if(_Pattern>=4)
                            tone*=1-.10*Edge(min(t,1-t),.044,.05+fwidth(t));
                        if(_Pattern==2 || _Pattern>=4)warmth=seed-.5;
                    }
                }
                else if(_Pattern==0)
                {
                    float y=uv.y/.29;
                    float d=frac(y)*.29;
                    float shade=Seed(floor(y),19)-.5;
                    float lip=Edge(d,.019,px.y+.014);
                    float shadow=Edge(.29-d,.022,.058+px.y);
                    float joint=smoothstep(.29-px.y*.5,.29,d)-1+smoothstep(0,px.y*.5,d);
                    tone=1.065-.135*frac(y)+.079*shade-.48*shadow+.105*lip+.32*joint;
                    slope.y=-.11+.14*lip;
                }
                else if(_Pattern==1)
                {
                    float x=uv.x/.43;
                    float d=(frac(x+.5)-.5)*.43;
                    float strip=Edge(abs(d),.042,px.x);
                    float crease=Edge(abs(abs(d)-.044),.008,px.x);
                    float shade=Edge(abs(d-.014),.052,.034+px.x);
                    tone=1+.056*(Seed(floor(x),1)-.5)-.20*shade+.285*strip-.30*crease;
                    slope.x=sign(d)*.46*Edge(abs(abs(d)-.035),.007,px.x);
                }
                else if(_Pattern<4)
                {
                    bool roundTile=_Pattern==3;
                    float2 size=roundTile ? float2(.425,.285) : float2(.38,.405);
                    float2 grid=uv/size;
                    float row=floor(grid.y);
                    float2 sides;
                    // Test the hanging toe of the next course over this one.
                    float seed=Piece(grid.x+frac((row+1)*.5),row+1,roundTile?0:.54,sides);
                    float x=sides.x-sides.y;
                    float toe=roundTile ? .47*sqrt(saturate(1-x*x)) : .08+.19*seed;
                    float dist=1-frac(grid.y)-toe;
                    float aa=max(px.x,px.y);
                    float under=Edge(dist*size.y,.025,.055+aa);
                    if(dist<0)
                    {
                        row++;
                        under=0;
                    }
                    else
                    {
                        seed=Piece(grid.x+frac(row*.5),row,roundTile?0:.54,sides);
                        x=sides.x-sides.y;
                        toe=roundTile ? .47*sqrt(saturate(1-x*x)) : .08+.19*seed;
                    }
                    float bottom=(grid.y-row+toe)*size.y;
                    float joint=Edge(min(sides.x,sides.y)*size.x,.009,px.x);
                    float rim=Edge(bottom,.016,aa);
                    float grain=sin(uv.x*105+seed*42+sin(uv.y*7+seed*6))*saturate(1-px.x*32);
                    tone=1.02+(seed-.5)*(roundTile?.22:.54)-.41*under-.36*joint+.17*rim;
                    if(!roundTile){tone+=grain*.048;warmth=seed-.5;}
                    slope=float2(.11*x,-.09+.29*rim);
                }
                else
                {
                    bool stone=_Pattern==4;
                    float h=stone?.27:.235;
                    float y=uv.y/h;
                    float row=floor(y);
                    float2 courses=float2(frac(y),1-frac(y));
                    if(stone)
                    {
                        // Vary course heights across a whole wall, including above windows.
                        row=floor(y-.3);
                        float lo=Cut(row,12,.55);
                        float hi=Cut(row+1,12,.55);
                        if(y>=hi){row++;lo=hi;hi=Cut(row+1,12,.55);}
                        courses=float2(y-lo,hi-y);
                    }
                    float w=stone?lerp(.39,.85,Seed(row,8)):.535;
                    float2 sides;
                    float seed=Piece(uv.x/w+frac(row*.5),row,stone?.7:.08,sides);
                    if(stone && seed>.69 && courses.x+courses.y>1.06)
                    {
                        float cut=(courses.x+courses.y)*.51;
                        if(courses.x>cut){courses.x-=cut;seed=1-seed;}
                        else courses.y=cut-courses.x;
                    }
                    float2 delta=float2(min(sides.x,sides.y)*w,min(courses.x,courses.y)*h);
                    float2 corner=max(.04-delta,0);
                    float d=.04-length(corner);
                    float aa=max(px.x,px.y);
                    mortar=Edge(d,stone?.009:.012,aa+.004);
                    float bevel=Edge(d,.029,aa+.022);
                    float fleck=sin(uv.y*36+seed*9+sin(uv.x*5))*saturate(1-aa*14);
                    tone=1+(seed-.5)*(stone?.31:.38)+fleck*.038-.16*bevel;
                    warmth=seed-.5;
                    slope=corner*float2(sign(sides.x-sides.y),sign(courses.x-courses.y))*6;
                    grout=stone?_BaseColor.rgb*.72:lerp(_BaseColor.rgb,float3(.83,.73,.59),.38);
                }
                float visible=1-smoothstep(.045,.20,max(px.x,px.y));
                half3 n=normalize(i.normal);
                InputData input=(InputData)0;
                input.positionWS=i.world;
                input.normalWS=normalize(n+visible*(i.course*slope.x+cross(n,i.course)*slope.y));
                input.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.world);
                input.shadowCoord=TransformWorldToShadowCoord(i.world);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    input.shadowCoord=ComputeScreenPos(TransformWorldToHClip(i.world));
                #endif
                input.bakedGI=RoomIndirect(i.world,input.normalWS,SampleSH(input.normalWS));
                input.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.clip);
                input.shadowMask=half4(1,1,1,1);
                SurfaceData surface=(SurfaceData)0;
                half3 tint=_BaseColor.rgb;
                half3 face=tint*tone*(1+warmth*half3(.09,.015,-.14));
                surface.albedo=lerp(tint,lerp(face,grout,mortar),visible);
                surface.smoothness=_Smoothness;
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
