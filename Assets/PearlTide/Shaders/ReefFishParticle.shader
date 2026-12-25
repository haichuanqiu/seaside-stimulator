Shader "PearlTide/Reef fish particles"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        ZWrite On
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        struct Input
        {
            float3 pos:POSITION;
            float3 normal:NORMAL;
            float4 right:TANGENT;
            half4 color:COLOR;
            float4 uv:TEXCOORD0;
            float size:TEXCOORD1;
        };
        float3 FishWorld(Input v)
        {
            float phase = v.color.a;
            float wave = sin(_Time.y*(7+4*phase)+phase*6.283);
            return TransformObjectToWorld(v.pos + v.right.xyz*(v.uv.z*v.size*wave));
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float4 _PearlTideDaylight;
            struct Output { float4 pos:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; float2 uv:TEXCOORD2; half3 tint:COLOR; half fog:TEXCOORD3; };
            Output Vert(Input v)
            {
                Output o;
                o.world=FishWorld(v);
                o.pos=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(v.normal);
                o.tint=v.color.rgb;
                o.uv=v.uv.xy;
                o.fog=ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                float2 uv=i.uv;
                half3 body=i.tint;
                if (uv.y >= 0)
                {
                    float belly=1-smoothstep(.06,.53,uv.y);
                    body=lerp(body,half3(.91,.94,.83),belly*.58);
                    float bars=smoothstep(.68,.96,cos(uv.x*46+uv.y*1.8));
                    body*=1-.36*bars*smoothstep(.34,.85,uv.y)*(1-smoothstep(.69,.79,uv.x));
                    float eye=length((uv-float2(.815,.61))*float2(2.15,1));
                    float aa=max(.008,fwidth(eye));
                    body=lerp(body,half3(.96,.85,.54),1-smoothstep(.084-aa,.084+aa,eye));
                    body=lerp(body,half3(.025,.035,.055),1-smoothstep(.056-aa,.056+aa,eye));
                }
                else body=lerp(body,half3(.95,.79,.42),.28)*.84;
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                half3 normal=normalize(i.normal);
                half light=saturate(dot(normal,sun.direction)*.62+.38);
                half night = saturate(_PearlTideDaylight.y * _PearlTideDaylight.w);
                half3 lit=max(half3(.19,.21,.22)*lerp(1,.12,night),SampleSH(normal))+sun.color*(.18+.72*light)*sun.shadowAttenuation;
                return half4(MixFog(body*lit,i.fog),1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex DepthNormal
            #pragma fragment ReefNormalFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ReefDepthNormals.hlsl"
            ReefNormalVaryings DepthNormal(Input v)
            {
                return ReefNormalVertex(FishWorld(v),v.normal);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 Vert(Input v):SV_POSITION { return TransformWorldToHClip(FishWorld(v)); }
            half4 Frag():SV_Target { return 0; }
            ENDHLSL
        }
    }
}
