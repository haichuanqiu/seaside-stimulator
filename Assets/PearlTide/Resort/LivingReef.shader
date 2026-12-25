Shader "PearlResort/LivingReef"
{
 Properties { [NoScaleOffset] _Maze("Meander relief",2D)="gray" {}
 _Pigment("Pigment",Color)=(1,.5,.25,1) _Kind("Form",Float)=0 _Focused("Focus",Float)=0 _Ready("Harvest",Float)=0 }
 SubShader
 {
 Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
 Cull Off
 ZWrite On
 ZTest LEqual
 HLSLINCLUDE
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _Pigment;
 float4 _Colony0, _Colony1, _Colony2, _Colony3;
 float _Pigments;
 float _Kind;

 float _Focused;
 float _Ready;
 CBUFFER_END
 TEXTURE2D(_Maze); SAMPLER(sampler_Maze);
 struct V {float2 maze:TEXCOORD5;float4 p:SV_POSITION;float3 w:TEXCOORD0;float3 n:TEXCOORD1;float3 local:TEXCOORD2;float fog:TEXCOORD3;float4 growth:TEXCOORD4;};
 V vert(float3 p:POSITION,float3 n:NORMAL,float4 color:COLOR,float2 maze:TEXCOORD0)
 {
    V o;o.maze=maze;o.growth=color;o.local=p;o.w=TransformObjectToWorld(p);
    o.p=TransformWorldToHClip(o.w);o.n=TransformObjectToWorldNormal(n);
    o.fog=ComputeFogFactor(o.p.z);return o;
 }
 ENDHLSL
 Pass
 {
 Name "Forward"
 Tags{"LightMode"="UniversalForwardOnly"}
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fog
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
 #pragma multi_compile_fragment _ _SHADOWS_SOFT
 #pragma multi_compile _ _ADDITIONAL_LIGHTS
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 float hash(float3 p){p=frac(p*.1031);p+=dot(p,p.yzx+33.33);return frac((p.x+p.y)*p.z);}
 float grain(float3 p){
    float3 i=floor(p),f=frac(p);f=f*f*(3-2*f);
    float3 x=float3(1,0,0),y=x.zxy,z=x.yzx;
    return lerp(lerp(lerp(hash(i),hash(i+x),f.x),lerp(hash(i+y),hash(i+x+y),f.x),f.y),
    lerp(lerp(hash(i+z),hash(i+x+z),f.x),lerp(hash(i+y+z),hash(i+1),f.x),f.y),f.z);
 }
 half4 frag(V i):SV_Target
 {
    float3 p=i.local;
    float3 n=normalize(i.n);
    float detail=1-smoothstep(.016,.05,length(fwidth(p)));
    float fleck=lerp(.45,grain(p*51),detail);
    float cloud=grain(p*9+fleck*.3);
    float pores=smoothstep(.68,.96,fleck);
    float caustic=pow(saturate(1-abs(grain(i.w*1.6+_Time.y*.12)-.52)*5),3);
    float up=saturate(n.y*.48+.5);
    bool adult=_Kind>=10;
    float kind=adult?_Kind-10:_Kind;
    float3 hue=_Pigment.rgb;
    float3 tissue=hue.r>hue.b ? (hue.g>hue.b+.12 ? float3(.89,.47,.14) : float3(.87,.244,.196))
                                : (hue.g>hue.b ? float3(.084,.515,.35) : float3(.48,.29,.564));
    if(adult)
    {
        // Site is constant on each triangle. Neither height nor noise
        // can move a pixel from one inherited colour to another.
        float site=max(0,round(i.growth.w*255)-240);
        float slot=fmod(site,max(1,_Pigments));
        float3 body=slot<.5?_Colony0.rgb:slot<1.5?_Colony1.rgb:slot<2.5?_Colony2.rgb:_Colony3.rgb;
        float wave=.65*grain(p*3.5)+.35*cloud;
        float exposure=saturate(.52*i.growth.b+.29*i.growth.y+.19*up+.24*(wave-.5));
        // A common tawny undertone links neighbouring colonies, while
        // exposed tissue keeps the individual pigment of this growth form.
        float warm=step(body.b,body.r);
        float secondary=step(.5,slot)*step(1.5,_Pigments);
        float3 tan=float3(.395,.242,.134);
        float3 root=lerp(float3(.093,.063,.091),body,.23);
        body=lerp(body,tan,(.09+.19*secondary)*(1.18-.64*wave));
        float3 newGrowth=body*float3(1.14,1.09,1.06)+lerp(float3(.041,.091,.084),float3(.104,.056,.052),warm);
        tissue=lerp(root,newGrowth,smoothstep(.03,.91,exposure));
        tissue=lerp(tissue,tan,.115*frac(.618*site+.27));
        tissue*=.81+.39*wave;
        float young=smoothstep(.70,.975,exposure)*.26+.17*smoothstep(.16,.8,i.growth.x);
        tissue=lerp(tissue,lerp(float3(.54,.74,.62),float3(.93,.641,.38),warm),young);
    }
    else if(_Kind!=6)
    {
        float warmth=saturate(.22+.44*i.growth.y+.31*i.growth.x+.42*(cloud-.5));
        float3 shadow=hue.r>hue.b?float3(.22,.043,.11):float3(.065,.066,.19);
        float3 tip=hue.g>hue.r?float3(.61,.82,.35):(hue.b>hue.r?float3(.43,.67,.92):float3(.98,.62,.24));
        tissue=lerp(lerp(shadow,tissue,smoothstep(.15,.64,warmth)),tip,smoothstep(.65,1,warmth));
    }
    float3 base=hue;
    if(_Kind!=6)
    {
        float grainScale=kind==1||kind==3||kind==6||kind==7||kind==14?89:64;
        float3 cells=p*grainScale+.32*cloud+.18*float3(sin(p.z*61),sin(p.x*53),sin(p.y*41));
        float d=length(frac(cells+float3(fleck*.59,cloud*1.9,fleck))-.5);
        float polyps=(smoothstep(.14,.28,d)-smoothstep(.31,.48,d))*detail;
        float strata=.5+.5*sin(105*length(p.xz)+cloud*8);
        float flesh=adult?i.growth.b:.5;
        float sunward=saturate(.46*up+.38*smoothstep(.0,.8,adult?flesh:p.y)+.16*flesh);
        float3 umber=float3(.19,.116,.09);
        base=lerp(umber,tissue,.49+.43*sunward+.08*cloud);
        float edge=kind==2?.18*i.growth.x:smoothstep(adult?.105:.24,.92,i.growth.x);
        float3 milk=lerp(float3(.99,.86,.7),float3(.82,.93,.88),smoothstep(-.16,.16,tissue.b-tissue.r));
        base=lerp(base,milk,edge*(adult?.43+.19*cloud:.30+.19*cloud));
        base*=.65+.39*cloud+.24*fleck-.18*pores+.21*polyps;
        if(kind==3||kind==6||kind==7||kind==14)base*=.92+.14*strata;
        base*=pow(max(.15,i.growth.y),1.13)*(.79+.21*sunward);
        if(kind==2&&!adult)base*=.54+.61*i.growth.x;
        if(adult&&i.growth.w<.9)
        {
            // Crustose algae, bare skeleton and sparse ochre encrusters.
            float patchiness=grain(p*5.8+.42*cloud);
            float3 stone=lerp(float3(.12,.092,.083),float3(.52,.436,.33),smoothstep(.26,.8,cloud));
            float3 crust=lerp(float3(.196,.076,.099),float3(.49,.232,.245),fleck);
            stone=lerp(stone,crust,smoothstep(.47,.61,patchiness+.29*(cloud-.5)));
            stone*=.68+.64*fleck-.29*pores;
            float3 fringe=lerp(float3(.225,.207,.13),float3(.54,.327,.152),patchiness);
            fringe=lerp(fringe,tissue,.23)*(.68+.44*fleck+.25*polyps);
            fringe=lerp(fringe,float3(.89,.78,.54),smoothstep(.44,.72,i.growth.w)*.65);
            base=lerp(stone,fringe,smoothstep(.085,.29,i.growth.w))*(.55+.45*up)*i.growth.y;
        }
        float mazeHeight=0;
        if(adult&&kind==2&&i.growth.w>.9)
        {
            float valley=SAMPLE_TEXTURE2D(_Maze,sampler_Maze,i.maze).r;
            mazeHeight=1-smoothstep(.16,.81,valley);
            base=lerp(base*.62,base*1.26+float3(.081,.056,.022),mazeHeight);
        }
        // Bump relief from the same pore field. Fade it before it aliases.
        float3 dx=ddx(i.w),dy=ddy(i.w);
        float3 a=cross(dy,n),b=cross(n,dx);
        float det=dot(dx,a);
        float h=.0017*mazeHeight+.0021*(fleck-.6*pores+.37*polyps);
        n=normalize(n-(a*ddx(h)+b*ddy(h))*sign(det)/max(1e-8,abs(det)));
    }
    else base*=.56+.48*cloud+.26*fleck-.42*pores;
    InputData lighting=(InputData)0;
    lighting.positionWS=i.w;
    lighting.normalWS=n;
    lighting.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.w);
    lighting.shadowCoord=TransformWorldToShadowCoord(i.w);
    #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
        lighting.shadowCoord=ComputeScreenPos(TransformWorldToHClip(i.w));
    #endif
    // Diffuse skylight and sand bounce track the scene light, including dusk.
    Light sun=GetMainLight(lighting.shadowCoord);
    float wrap=saturate(.53+.47*dot(n,sun.direction));
    float bounce=lerp(.22,.62,wrap)*lerp(.56,1,sun.shadowAttenuation);
    lighting.bakedGI=SampleSH(n)+sun.color*float3(1.04,.86,.72)*bounce;
    lighting.shadowMask=half4(1,1,1,1);
    lighting.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.p);
    SurfaceData coral=(SurfaceData)0;
    coral.albedo=base*(1+.14*caustic);
    coral.alpha=1;
    coral.occlusion=1-.24*pores;
    coral.smoothness=.16;
    coral.normalTS=half3(0,0,1);
    float rim=1-saturate(abs(dot(n,lighting.viewDirectionWS)));
    float gleam=pow(saturate(.5+.5*sin(11*p.y-3.6*_Time.y+cloud)),10);
    coral.emission=_Focused*float3(1,.79,.32)*(.16+.88*rim*rim)
        +_Ready*float3(.94,.85,.44)*gleam*(.008+.045*rim*rim);
    float3 col=UniversalFragmentPBR(lighting,coral).rgb;
    return half4(MixFog(col,i.fog),1);
 }
 ENDHLSL
 }
 Pass
 {
 Name "ShadowCaster"
 Tags{"LightMode"="ShadowCaster"}
 ColorMask 0
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment shadowFrag
 half4 shadowFrag(V i):SV_Target {return 0;}
 ENDHLSL
 }
 Pass
 {
 Name "DepthOnly"
 Tags{"LightMode"="DepthOnly"}
 ColorMask R
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment depthFrag
 float depthFrag(V i):SV_Target { return i.p.z; }
 ENDHLSL
 }
 Pass
 {
 Name "DepthNormalsOnly"
 Tags{"LightMode"="DepthNormalsOnly"}
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment normalFrag
 #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
 half4 normalFrag(V i):SV_Target
 {
    float3 n=normalize(i.n);
    #if defined(_GBUFFER_NORMALS_OCT)
        return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n)*.5+.5)),0);
    #else
        return half4(n,0);
    #endif
 }
 ENDHLSL
 }
 }
}
