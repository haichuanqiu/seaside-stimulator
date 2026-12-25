Shader "PearlTide/Seaside/Reef Isles/Coast foliage"
{
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
        Cull Off
        Pass
        {
            Tags {"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct A {float3 p:POSITION;float3 normal:NORMAL;float4 pigment:COLOR;};
            struct V {float4 pos:SV_POSITION;float3 n:TEXCOORD0;half3 pigment:COLOR;half fog:TEXCOORD1;};
            V vert(A a){V o;float3 p=TransformObjectToWorld(a.p);
                float leaf=saturate((a.pigment.g-a.pigment.r)*4);
                p.xz+=leaf*.042*sin(_Time.y*1.4+p.x*.68+p.z*.5)*float2(.9,.45);
                o.pos=TransformWorldToHClip(p);o.n=TransformObjectToWorldNormal(a.normal);
                o.pigment=a.pigment.rgb;o.fog=ComputeFogFactor(o.pos.z);return o;}
            half4 frag(V i):SV_Target{Light sun=GetMainLight();half3 clr=i.pigment;
                #ifndef UNITY_COLORSPACE_GAMMA
                    clr=SRGBToLinear(clr);
                #endif
                return half4(MixFog(clr*(max(.05,SampleSH(normalize(i.n)))+sun.color*(.26+.74*saturate(dot(normalize(i.n),sun.direction)))),i.fog),1);}
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}