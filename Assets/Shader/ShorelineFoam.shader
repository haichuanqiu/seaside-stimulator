Shader "Seaside/Shoreline Foam" {
 Properties {
  _FoamColor("Foam Color",Color)=(.94,1,.98,.9)
  _NoiseScale("Noise Scale",Range(.05,3))=.42
  _FlowSpeed("Flow Speed",Range(0,3))=.42
 }
 SubShader {
  Tags { "RenderType"="Transparent" "Queue"="Transparent+20" "RenderPipeline"="UniversalPipeline" }
  Pass {
   Name "ShorelineFoam"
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
   struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; };
   struct Varyings { float4 positionCS:SV_POSITION; float3 world:TEXCOORD0; float2 uv:TEXCOORD1; };
   CBUFFER_START(UnityPerMaterial)
   half4 _FoamColor;float _NoiseScale,_FlowSpeed;
   CBUFFER_END
   float Hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
   float Noise(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),lerp(Hash(i+float2(0,1)),Hash(i+1),f.x),f.y);}
   float WaveCycle(float2 uv,float t){float a=uv.x*6.2831853;return frac(uv.y*3+t*.24+.10*sin(a*7+t*.47)+.065*sin(a*19-t*.63)+.035*sin(a*31+t*.8));}
   Varyings vert(Attributes input){Varyings o;o.world=TransformObjectToWorld(input.positionOS.xyz);
    float t=_Time.y*_FlowSpeed;float along=input.uv.x*6.2831853;
    float cycle=WaveCycle(input.uv,t);
    float width=.12+.025*sin(along*11+t*.3);
    float ridge=exp(-pow((cycle-.3)/width,2));
    float fade=smoothstep(.12,.36,input.uv.y)*(1-smoothstep(.85,1,input.uv.y));
    float height=.17+.065*sin(along*9+t*.7)+.045*sin(along*23-t*.9);
    o.world.y+=ridge*height*fade;
    o.positionCS=TransformWorldToHClip(o.world);o.uv=input.uv;return o;}
   half4 frag(Varyings i):SV_Target {
    float2 p=i.world.xz*_NoiseScale;float t=_Time.y*_FlowSpeed;float broad=Noise(p+float2(t,-t*.37));float detail=Noise(p*3.1-float2(t*.8,t*.45));
    // Travelling fronts wash toward shore; their trailing lace breaks apart as it fades.
    float crossShore=i.uv.y;
    // UV.y increases offshore. Positive time drives three repeating fronts inward.
    float cycle=WaveCycle(i.uv,t);
    float crest=exp(-pow((cycle-.3)/.085,2));
    float trailing=smoothstep(.26,.36,cycle)*(1-smoothstep(.48,.85,cycle));
    float2 drift=i.world.xz+float2(t*.14,-t*.09);
    float cloud=Noise(drift*2.8+float2(detail,broad));
    float grains=Noise(drift*19.7);
    float fine=Noise(drift*43.1);
    // Filled, eroding coverage, rather than cell boundaries or connected lines.
    float density=cloud*.48+grains*.34+fine*.18;
    float threshold=lerp(.64,.34,crest);
    float aa=max(.035,fwidth(density)*1.5);
    float lace=smoothstep(threshold-aa,threshold+aa,density);
    float boundary=smoothstep(.12,.36,crossShore)*(1-smoothstep(.88,1,crossShore));
    float shoreStrength=lerp(.38,1,1-crossShore);
    float porous=smoothstep(.26,.66,detail*.65+broad*.35);
    float alpha=saturate(crest*lace*.78+trailing*lace*.46*porous)*boundary*shoreStrength*_FoamColor.a;
    float2 screenUV=GetNormalizedScreenSpaceUV(i.positionCS);
    float rawDepth=SampleSceneDepth(screenUV);
    #if !UNITY_REVERSED_Z
    rawDepth=lerp(UNITY_NEAR_CLIP_VALUE,1,rawDepth);
    #endif
    float3 ground=ComputeWorldSpacePosition(screenUV,rawDepth,UNITY_MATRIX_I_VP);
    // Fade before opaque beach geometry can slice the raised surf into a line.
    alpha*=smoothstep(.08,.55,i.world.y-ground.y);
    float3 n=normalize(cross(ddy(i.world),ddx(i.world)));n*=n.y<0?-1:1;
    float3 viewDir=SafeNormalize(_WorldSpaceCameraPos-i.world);
    float grazing=pow(1-saturate(abs(dot(n,viewDir))),2);
    alpha*=lerp(.4,1,grazing);
    float lighting=.75+.25*saturate(dot(n,normalize(float3(.4,1,.3))));
    return half4(_FoamColor.rgb*lighting*lerp(1.0,_CoralBayDaylight.x,saturate(_CoralBayDaylight.y)),alpha);
   }
   ENDHLSL
  }
 }
}
