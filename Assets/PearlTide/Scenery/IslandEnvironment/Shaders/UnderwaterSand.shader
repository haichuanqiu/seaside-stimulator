Shader "PearlTide/Seaside/Underwater Sand Caustics" {
 Properties {
  _BaseColor("Sand Color",Color)=(.8,.7,.45,1)
  _WaterLevel("Water Level",Float)=-.05
  _CausticStrength("Caustic Strength",Float)=1.3
  _CausticScale("Caustic Scale",Float)=1.4
  _CausticFadeDepth("Sea Caustics Fade-Out Depth (m)",Range(0.5,50))=8
  [HideInInspector] _SeaCaustics("Sea Caustics",Float)=1
 }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Geometry+10"}
 Pass {
 Tags {"LightMode"="UniversalForward"}
 Blend One One
 ZWrite Off
 ZTest LEqual
 Offset -1,-1
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
 #pragma multi_compile_fragment _ _SHADOWS_SOFT
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _BaseColor;float _WaterLevel,_CausticStrength,_CausticScale;
 float _CausticFadeDepth,_SeaCaustics;
 CBUFFER_END
 struct A{float4 positionOS:POSITION;float3 normalOS:NORMAL;};struct V{float4 positionCS:SV_POSITION;float3 world:TEXCOORD0;float3 normal:TEXCOORD1;};
 V vert(A a){V o;o.world=TransformObjectToWorld(a.positionOS.xyz);o.normal=TransformObjectToWorldNormal(a.normalOS);o.positionCS=TransformWorldToHClip(o.world);return o;}
 float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
 float cells(float2 p,float t){float2 c=floor(p),f=frac(p);float d1=8,d2=8;for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++){float2 g=float2(x,y);float2 s=float2(hash(c+g),hash(c+g+19));s=.5+.37*sin(s*6.283+t);float d=length(g+s-f);if(d<d1){d2=d1;d1=d;}else d2=min(d2,d);}return 1-smoothstep(.015,.11,d2-d1);}
 half4 frag(V i):SV_Target {
  float3 n=normalize(i.normal);
  Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
  float depth=max(0,_WaterLevel-i.world.y);
  float fadeDepth=max(_CausticFadeDepth,0.01);
  float depthFade=1-smoothstep(fadeDepth*0.6,fadeDepth,depth)*_SeaCaustics;
  float t=_Time.y*.55;
  float2 p=(i.world.xz+sun.direction.xz*depth/max(.3,abs(sun.direction.y)))*_CausticScale;
  p+=float2(sin(p.y*1.7+t),cos(p.x*1.3-t))*.14;
  float caustic=min(cells(p,t),cells(p*1.13+7,-t*.78));
  float mask=smoothstep(0,.18,depth)*exp(-depth*.17)*depthFade*saturate(n.y)*saturate(sun.direction.y)*sun.shadowAttenuation;
  return half4(_BaseColor.rgb*sun.color*caustic*mask*_CausticStrength,0);
 }
 ENDHLSL
 }
 }
}
