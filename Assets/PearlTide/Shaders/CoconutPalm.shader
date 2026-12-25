Shader "PearlTide/Coconut Palm"
{
    Properties
    {
        _LeafTint ("Leaf tint", Color) = (1,1,1,1)
        _Breeze ("Breeze displacement", Range(0,.2)) = .075
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" "DisableBatching"="True" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "IslandWind.hlsl"
        #pragma multi_compile_local_vertex _ _PEARL_GARDEN_FOLD
        #ifdef _PEARL_GARDEN_FOLD
        #include "GardenFold.hlsl"
        #endif
        CBUFFER_START(UnityPerMaterial)
            half4 _LeafTint;
            float _Breeze;
        CBUFFER_END
        float4 _PearlTideDaylight;
        float3 _LightDirection, _LightPosition;
        struct Attributes
        {
            #ifdef _PEARL_GARDEN_FOLD
            float4 foldPoint : TEXCOORD4;
            float4 foldNormal : TEXCOORD5;
            float4 foldTint : TEXCOORD6;
            float4 foldBounds : TEXCOORD7;
            #endif
            float3 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 widthAxis : TANGENT;
            half4 color : COLOR;
            float4 blade : TEXCOORD0; // length parameter, signed edge, half-width, droop
            float3 span : TEXCOORD1;
            float2 flex : TEXCOORD2; // attachment along the frond and its phase
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 world : TEXCOORD0;
            half3 normal : TEXCOORD1;
            half4 pigment : TEXCOORD2;
            half fog : TEXCOORD3;
            UNITY_VERTEX_OUTPUT_STEREO
        };
        Varyings PalmVertex(Attributes v)
        {
            UNITY_SETUP_INSTANCE_ID(v);
            Varyings o=(Varyings)0;
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            #ifdef _PEARL_GARDEN_FOLD
            float detail=GardenFold(v.foldBounds);
            UNITY_BRANCH if(v.foldBounds.w<0 && detail>0)
            {
                v.positionOS=lerp(v.positionOS,v.foldPoint.xyz,detail);
                v.normalOS=lerp(v.normalOS,v.foldNormal.xyz,detail);
                v.blade.xy=lerp(v.blade.xy,float2(v.foldPoint.w,v.foldNormal.w),detail);
                v.color.rgb=lerp(v.color.rgb,v.foldTint.rgb,detail);
                v.flex.x=lerp(v.flex.x,v.foldTint.a,detail);
            }
            #endif
            float3 p=v.positionOS, normal=v.normalOS;
            float u=v.blade.x, edge=v.blade.y, width=v.blade.z, drop=v.blade.w;
            bool blade=width>0;
            if (blade)
            {
                float3 across=v.widthAxis.xyz;
                float breadth=(1-u)*(1+.45*u);
                float ridge=.48*lerp(.30,1,smoothstep(0,.31,u));
                float fold=width*ridge*breadth;
                p+=across*(edge*width*(breadth-.24));
                p.y+=fold*(1-abs(edge))-drop*u*u;
                float3 tangent=v.span-float3(0,2*drop*u,0);
                normal=normalize(cross(tangent,across-float3(0,ridge*edge,0)));
            }
            float t=v.flex.x;
            half bladeTone=blade ? (.81+.19*u+.055*(1-abs(edge))) : 1;
            half3 pigment=v.color.rgb*bladeTone;
            #ifdef _PEARL_GARDEN_FOLD
            // Join after opening the blades, before the shared wind offset.
            // Neighbours meet with identical phase, tip flex and lighting.
            UNITY_BRANCH if(v.foldBounds.w>0)
            {
                p=lerp(p,v.foldPoint.xyz,detail);
                normal=lerp(normal,v.foldNormal.xyz,detail);
                pigment=lerp(pigment,v.foldTint.rgb,detail);
                t=lerp(t,v.foldNormal.w,detail);
                u=lerp(u,v.foldPoint.w,detail);
            }
            #endif
            if (t>0)
            {
                float4 wind=CoralWind(float2(.94,.34));
                float3 windWS=float3(wind.x,0,wind.y);
                float3 direction=TransformWorldToObjectDir(windWS);
                float time=_Time.y*wind.w;
                float phase=dot(TransformObjectToWorld(float3(0,0,0)),windWS)*.49;
                float gust=.52+.35*sin(time*1.58-phase)+.13*sin(time*2.77-phase*.7+v.flex.y);
                float flutter=sin(time*3.85-phase+v.flex.y+t*5);
                float offset=_Breeze*wind.z*(gust*t*t+u*(.43*gust+.16*flutter));
                p+=direction*offset;
                p.y+=_Breeze*wind.z*.13*t*(t+u)*flutter;
            }
            o.world=TransformObjectToWorld(p);
            o.positionCS=TransformWorldToHClip(o.world);
            o.normal=TransformObjectToWorldNormal(normal);
            half leaf=(v.flex.y!=0 || t>0) ? 1 : 0;
            o.pigment=half4(pigment*lerp(half3(1,1,1),_LeafTint.rgb,leaf),leaf);
            o.fog=ComputeFogFactor(o.positionCS.z);
            return o;
        }
        half4 PalmColor(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            half3 n=normalize(i.normal)*IS_FRONT_VFACE(face,1,-1);
            #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                float4 sc=ComputeScreenPos(TransformWorldToHClip(i.world));
            #else
                float4 sc=TransformWorldToShadowCoord(i.world);
            #endif
            Light sun=GetMainLight(sc);
            half day=lerp(1,_PearlTideDaylight.x,saturate(_PearlTideDaylight.y));
            half3 sky=max(SampleSH(n),half3(.27,.30,.29)*day);
            half nl=dot(n,sun.direction);
            half diffuse=lerp(saturate(nl),.17+.57*saturate(nl)+.19*saturate(-nl),i.pigment.a);
            half3 light=sky+sun.color*diffuse*sun.shadowAttenuation;
            return half4(MixFog(i.pigment.rgb*light,i.fog),1);
        }
        float4 PalmShadow(Attributes v) : SV_POSITION
        {
            Varyings i=PalmVertex(v);
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 lightDir=normalize(_LightPosition-i.world);
            #else
                float3 lightDir=_LightDirection;
            #endif
            float3 normal=dot(i.normal,lightDir)<0 ? -i.normal : i.normal;
            return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(i.world,normal,lightDir)));
        }
        half4 Depth(Varyings i) : SV_Target { return 0; }
        half4 Normals(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
        {
            half3 n=normalize(i.normal)*IS_FRONT_VFACE(face,1,-1);
            #if defined(_GBUFFER_NORMALS_OCT)
                return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n)*.5+.5)),0);
            #else
                return half4(n,0);
            #endif
        }
        ENDHLSL
        Pass
        {
            Name "PalmForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex PalmVertex
            #pragma fragment PalmColor
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex PalmShadow
            #pragma fragment ShadowDepth
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            half4 ShadowDepth() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex PalmVertex
            #pragma fragment Depth
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex PalmVertex
            #pragma fragment Normals
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
    }
}
