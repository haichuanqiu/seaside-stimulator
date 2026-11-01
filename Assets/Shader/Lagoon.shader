Shader "Seaside/Lagoon" {
 Properties { _BaseColor("Lagoon",Color)=(.05,.58,.59,1) }
 SubShader { Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
 Pass { HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct A {float4 positionOS:POSITION;};struct V {float4 positionCS:SV_POSITION;float3 world:TEXCOORD0;};
 float4 _BaseColor; float4 _SeasideDistanceFog;
 V vert(A a){V o;o.world=TransformObjectToWorld(a.positionOS.xyz);o.world.y+=sin(o.world.x*.7+_Time.y)*.025+sin(o.world.z*.9+_Time.y*.8)*.02;o.positionCS=TransformWorldToHClip(o.world);return o;}
 half4 frag(V i):SV_Target {float2 p=i.world.xz;float d=length((p-float2(0,25))/float2(1.4,1));float f=saturate((d-15)/52);float3 c=lerp(float3(.23,.79,.7),float3(.015,.29,.39),f);float a=sin(p.x*3+sin(p.y*2)+_Time.y*.65);float b=sin(p.y*3.2+sin(p.x*2.1)-_Time.y*.4);float caustic=pow(saturate(1-abs(a+b)*3),12);c+=caustic*.1*(1-f);float sparkle=pow(saturate(sin(p.x*7+_Time.y)*sin(p.y*8-_Time.y*.7)),42);c+=sparkle*.22;float mist=saturate((distance(_WorldSpaceCameraPos,i.world)-_SeasideDistanceFog.x)/max(1,_SeasideDistanceFog.y-_SeasideDistanceFog.x));c=lerp(c,unity_FogColor.rgb,mist);return half4(c,1);}
 ENDHLSL }
 }
}
