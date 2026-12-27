Shader "PearlResort/LivingReef"
{
 Properties { [NoScaleOffset] _Maze("Meander relief",2D)="gray" {}
 [HideInInspector] _Colony0("Branch", Vector)=(1,.46,.21,1)
 [HideInInspector] _Colony1("Accent", Vector)=(1,.64,.3,1)
 [HideInInspector] _Colony2("Shade", Vector)=(.62,.22,.16,1)
 [HideInInspector] _Colony3("Fourth", Vector)=(.84,.44,.26,1)
 [HideInInspector] _Pigments("Pigment count", Float)=1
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
    // Broad colour bands follow the colony rather than world-space speckle.
    bool adult=_Kind>=10;
    float kind=adult?_Kind-10:_Kind;
    float3 body=_Pigment.rgb;
    float site=max(0,round(i.growth.w*255)-240);
    float slot=fmod(site,max(1,_Pigments));
    if(adult)body=slot<.5?_Colony0.rgb:slot<1.5?_Colony1.rgb:slot<2.5?_Colony2.rgb:_Colony3.rgb;
    float up=saturate(.5+.5*n.y);
    float life=saturate(.67*i.growth.b+.23*i.growth.y+.10*up);
    if(!adult)life=saturate(.62*i.growth.y+.2*i.growth.x+.18*up);
    float warm=smoothstep(-.15,.17,body.r-body.b);
    float3 root=lerp(float3(.035,.046,.285),float3(.32,.013,.135),warm);
    float3 coolTip=lerp(float3(.99,.29,.69),float3(.32,1,.72),smoothstep(.04,.48,body.g));
    float3 warmTip=lerp(float3(1,.42,.18),float3(1,.87,.23),saturate(2*body.g));
    float3 enamel=lerp(coolTip,warmTip,warm);
    float edge=smoothstep(.32,.94,i.growth.x);
    float tip=saturate(.60*smoothstep(.62,.97,life)+.66*edge);
    float3 base=lerp(root,body,smoothstep(.03,.72,life));
    base=lerp(base,enamel,tip);
    if(adult&&kind==2)
    {
        float ridge=1-smoothstep(.15,.80,SAMPLE_TEXTURE2D(_Maze,sampler_Maze,i.maze).r);
        base=lerp(lerp(root,body,.26),lerp(body,enamel,.58),ridge);
        tip=.56*ridge;
    }
    if(_Kind==6||(adult&&i.growth.w<.9))
    {
        float3 rock=lerp(float3(.029,.035,.13),float3(.116,.22,.35),up);
        base=lerp(rock,lerp(body,root,.35),smoothstep(.10,.63,i.growth.w)*.65);
        tip=0;
    }
    base*=.76+.24*saturate(i.growth.y);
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
    coral.albedo=base;
    coral.alpha=1;
    coral.occlusion=1;
    coral.smoothness=.16;
    coral.normalTS=half3(0,0,1);
    float rim=1-saturate(abs(dot(n,lighting.viewDirectionWS)));
    float gleam=pow(saturate(.5+.5*sin(11*p.y-3.6*_Time.y)),10);
    coral.emission=base*(.065+.18*tip+.17*rim*rim)+_Focused*float3(1,.79,.32)*(.16+.88*rim*rim)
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
