Shader "Seaside/Lagoon" {
 Properties {
  _ShallowColor("Shallow water",Color)=(.08,.72,.68,.78)
  _DeepColor("Deep water",Color)=(.008,.19,.29,.9)
  _FoamColor("Foam",Color)=(.82,.97,.94,1)
  _Refraction("Refraction",Range(0,.08))=.025
  _Smoothness("Smoothness",Range(0,1))=.88
 }
 SubShader {
  Tags { "RenderType"="Transparent" "Queue"="Transparent-20" "RenderPipeline"="UniversalPipeline" }
  Pass {
   Name "LagoonForward"
   Tags { "LightMode"="UniversalForward" }
   Blend SrcAlpha OneMinusSrcAlpha
   ZWrite Off
   Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_fog
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
   struct Attributes { float4 positionOS:POSITION; };
   struct Varyings { float4 positionCS:SV_POSITION; float3 world:TEXCOORD0; float3 normalWS:TEXCOORD1; float4 screenPos:TEXCOORD2; float fog:TEXCOORD3; };
   CBUFFER_START(UnityPerMaterial)
   half4 _ShallowColor,_DeepColor,_FoamColor;
   half _Refraction,_Smoothness;
   CBUFFER_END
   float4 _SeasideDistanceFog,_SeasideSwimmer,_SeasideYacht;
   float Wave(float2 p,float2 direction,float length,float amplitude,float speed,float time){float k=6.2831853/length;return sin(dot(p,normalize(direction))*k+time*speed)*amplitude;}
   float WaterHeight(float2 p,float time){return Wave(p,float2(1,.32),12,.14,1.05,time)+Wave(p,float2(-.28,1),7,.075,1.55,time)+Wave(p,float2(.72,-.69),3.4,.032,2.15,time);}
   float InteractionRipple(float2 p,float4 source,float time,float strength){float d=distance(p,source.xz);float active=step(-10000,source.y);return sin(d*9-time*7)*exp(-d*1.25)*strength*active;}
   float Surface(float2 p,float time){return WaterHeight(p,time)+InteractionRipple(p,_SeasideSwimmer,time,.055)+InteractionRipple(p,_SeasideYacht,time,.035*saturate(_SeasideYacht.w));}
   Varyings vert(Attributes input){Varyings o;float3 world=TransformObjectToWorld(input.positionOS.xyz);float time=_Time.y;world.y+=Surface(world.xz,time);float e=.16;float hx=Surface(world.xz+float2(e,0),time)-Surface(world.xz-float2(e,0),time);float hz=Surface(world.xz+float2(0,e),time)-Surface(world.xz-float2(0,e),time);o.normalWS=normalize(float3(-hx,2*e,-hz));o.world=world;o.positionCS=TransformWorldToHClip(world);o.screenPos=ComputeScreenPos(o.positionCS);o.fog=ComputeFogFactor(o.positionCS.z);return o;}
   half4 frag(Varyings i):SV_Target {
    float2 uv=i.screenPos.xy/i.screenPos.w;float3 viewDir=SafeNormalize(_WorldSpaceCameraPos-i.world);float3 n=normalize(i.normalWS);
    float sceneEye=LinearEyeDepth(SampleSceneDepth(uv),_ZBufferParams);float waterEye=LinearEyeDepth(i.positionCS.z/i.positionCS.w,_ZBufferParams);float thickness=max(0,sceneEye-waterEye);
    float2 refractUV=saturate(uv+n.xz*_Refraction*saturate(thickness*.35));half3 behind=SampleSceneColor(refractUV);half depthBlend=saturate(thickness*.12);half3 water=lerp(_ShallowColor.rgb,_DeepColor.rgb,depthBlend);
    half fresnel=pow(1-saturate(dot(n,viewDir)),4);Light light=GetMainLight();half spec=pow(saturate(dot(reflect(-light.direction,n),viewDir)),lerp(24,180,_Smoothness))*light.shadowAttenuation;
    float2 p=i.world.xz;half micro=saturate(sin(p.x*4.7+_Time.y*1.7)*sin(p.y*5.3-_Time.y*1.3));half crest=smoothstep(.12,.23,Surface(p,_Time.y)+micro*.025);half shore=1-smoothstep(.05,.75,thickness);half foam=saturate(max(shore,crest*.55));
    float swimmerDistance=distance(p,_SeasideSwimmer.xz);foam=max(foam,smoothstep(1.25,.2,swimmerDistance)*(.45+.35*sin(swimmerDistance*12-_Time.y*9)));float yachtDistance=distance(p,_SeasideYacht.xz);foam=max(foam,smoothstep(2.8,.25,yachtDistance)*_SeasideYacht.w*.35);
    half3 color=lerp(behind,water,saturate(.25+depthBlend*.62+fresnel*.22));color=lerp(color,_FoamColor.rgb,saturate(foam));color+=spec*.75+fresnel*.13;color=MixFog(color,i.fog);half alpha=saturate(lerp(_ShallowColor.a,_DeepColor.a,depthBlend)+fresnel*.08+foam*.12);return half4(color,alpha);
   }
   ENDHLSL
  }
 }
}
