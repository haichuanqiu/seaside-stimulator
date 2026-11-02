Shader "Seaside/Coastal Water" {
 Properties {
 _ShallowColor("Shallow Color",Color)=(.12,.65,.59,1)
 _DeepColor("Deep Color",Color)=(.02,.22,.32,1)
 _FadeDepth("Transparency Depth (metres)",Float)=1.6
 _ColorDepth("Color Absorption Depth (metres)",Float)=3.125
 _NormalMap("Water Normal",2D)="bump" {}
 _NormalStrength("Normal Strength",Range(0,1))=.24
 }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
 Pass {
 Tags {"LightMode"="UniversalForward"}
 Blend SrcAlpha OneMinusSrcAlpha
 ZWrite Off
 Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
 TEXTURE2D(_NormalMap);SAMPLER(sampler_NormalMap);
 CBUFFER_START(UnityPerMaterial)
 float4 _ShallowColor,_DeepColor;float _FadeDepth,_NormalStrength,_ColorDepth;
 CBUFFER_END
 struct A {float4 positionOS:POSITION;};
 struct V {float4 positionCS:SV_POSITION;float3 world:TEXCOORD0;};
 V vert(A a){V o;o.world=TransformObjectToWorld(a.positionOS.xyz);o.positionCS=TransformWorldToHClip(o.world);return o;}
 half4 frag(V i):SV_Target {
 float2 uv=GetNormalizedScreenSpaceUV(i.positionCS);float raw=SampleSceneDepth(uv);
 #if !UNITY_REVERSED_Z
 raw=lerp(UNITY_NEAR_CLIP_VALUE,1,raw);
 #endif
 float3 floorWorld=ComputeWorldSpacePosition(uv,raw,UNITY_MATRIX_I_VP);
 float depth=max(0,i.world.y-floorWorld.y);
 // World-space vertical depth: zero at contact, smooth transparency offshore.
 float alpha=smoothstep(0,max(.01,_FadeDepth),depth)*.96;
 float2 p=i.world.xz*.05;float t=_Time.y;
 float3 n1=UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap,sampler_NormalMap,p+float2(t*.015,t*.009)));
 float3 n2=UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap,sampler_NormalMap,p*1.37+float2(-t*.012,t*.017)));
 float3 n=normalize(float3((n1.x+n2.x)*_NormalStrength,1,(n1.y+n2.y)*_NormalStrength));
 float3 view=SafeNormalize(_WorldSpaceCameraPos-i.world);Light light=GetMainLight();
 float fresnel=pow(1-saturate(dot(n,view)),5);
 float spec=pow(saturate(dot(n,SafeNormalize(light.direction+view))),180);
 float3 water=lerp(_ShallowColor.rgb,_DeepColor.rgb,1-exp(-depth/max(.01,_ColorDepth)));
 water=lerp(water,float3(.44,.65,.72),fresnel*.5)+light.color*spec*.8;
 return half4(water,alpha);
 }
 ENDHLSL
 }
 }
}
