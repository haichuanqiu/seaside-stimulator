Shader "Seaside/Water Contact Foam" {
 Properties { _Color("Foam",Color)=(.93,1,.98,.9) _Width("Contact Width",Float)=.45 }
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+15" "RenderType"="Transparent" }
 Pass {
 Blend SrcAlpha OneMinusSrcAlpha
 ZWrite Off
 ZTest LEqual
 Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
 float4 _CoralBayDaylight;
 struct A {float4 positionOS:POSITION;};
 struct V {float4 positionCS:SV_POSITION;float3 world:TEXCOORD0;};
 CBUFFER_START(UnityPerMaterial)
 half4 _Color;float _Width;
 CBUFFER_END
 float ShoreLift(float2 p){
  p-=float2(0,25);float a=atan2(p.y/20.66,p.x/26.86);if(a<0)a+=6.2831853;
  float irr=sin(a*3+.7)*.22+sin(a*7-1.1)*.12;
  float2 inner=float2(cos(a)*(21.72+irr),sin(a)*(15.82+irr*.7));
  float2 outer=float2(cos(a)*(32+irr),sin(a)*(25.5+irr*.7));
  float2 span=outer-inner;float r=dot(p-inner,span)/dot(span,span);if(r<=0||r>=1)return 0;
  float t=_Time.y*.44;float cycle=frac(r*3+t*.24+.10*sin(a*7+t*.47)+.065*sin(a*19-t*.63)+.035*sin(a*31+t*.8));
  float width=.12+.025*sin(a*11+t*.3);
  return exp(-pow((cycle-.3)/width,2))*(.17+.065*sin(a*9+t*.7)+.045*sin(a*23-t*.9))*smoothstep(.12,.36,r)*(1-smoothstep(.85,1,r));
 }
 V vert(A a){V o;o.world=TransformObjectToWorld(a.positionOS.xyz);o.world.y+=ShoreLift(o.world.xz)*.35;o.positionCS=TransformWorldToHClip(o.world);return o;}
 half4 frag(V i):SV_Target {
 float2 uv=GetNormalizedScreenSpaceUV(i.positionCS);
 float raw=SampleSceneDepth(uv);
 float sceneEye=LinearEyeDepth(raw,_ZBufferParams);
 float surfaceEye=-TransformWorldToView(i.world).z;
 float gap=sceneEye-surfaceEye;
 float noise=sin(i.world.x*13+_Time.y*2)*sin(i.world.z*11-_Time.y*1.7)*.5+.5;
 float edge=exp(-gap*gap/max(.001,_Width*_Width*.18));
 float ring=pow(saturate(.5+.5*sin(gap*38-_Time.y*3+noise*2)),3);
 float alpha=saturate(edge)*smoothstep(0,.025,gap)*(.12+.3*ring)*(.55+.45*noise)*_Color.a;
 float3 viewDir=SafeNormalize(_WorldSpaceCameraPos-i.world);
 float grazing=pow(1-saturate(abs(viewDir.y)),2);
 alpha*=lerp(.35,1,grazing);
 return half4(_Color.rgb*lerp(1.0,_CoralBayDaylight.x,saturate(_CoralBayDaylight.y)),alpha);
 }
 ENDHLSL
 }
 }
}
