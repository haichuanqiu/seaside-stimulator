Shader "PearlResort/Algae Rosettes"
{
    Properties
    {
        _Mask ("Rosette mask", 2D) = "white" {}
        _Cutoff ("Alpha cutoff", Range(0,1)) = 0.48
        _Sweep ("Sweep", Range(0,1)) = 0
        _Selected ("Selected", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Mask); SAMPLER(sampler_Mask);
            CBUFFER_START(UnityPerMaterial)
                float _Cutoff, _Sweep, _Selected;
            CBUFFER_END
            half3 ShadeMeadow(float3 world, float4 positionCS, half3 albedo)
{
    InputData input = (InputData)0;
    input.positionWS = world;
    input.normalWS = half3(0,1,0);
    input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(world);
    input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
    input.bakedGI = SampleSH(input.normalWS);
    input.shadowMask = half4(1,1,1,1);
    #if defined(_MAIN_LIGHT_SHADOWS_SCREEN) && !defined(_SURFACE_TYPE_TRANSPARENT)
        input.shadowCoord = ComputeScreenPos(TransformWorldToHClip(world));
    #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
        input.shadowCoord = TransformWorldToShadowCoord(world);
    #endif

    SurfaceData surface = (SurfaceData)0;
    surface.albedo = albedo;
    surface.alpha = 1;
    surface.occlusion = 1;
    surface.normalTS = half3(0,0,1);
    surface.smoothness = .15h;
    return UniversalFragmentPBR(input, surface).rgb;
}
            // Adapted from Moonhook Lagoon short algae. Each card is fixed to a surface sample.
            struct Input { float3 center:POSITION; float2 uv:TEXCOORD0; float2 offset:TEXCOORD1; float2 phase:TEXCOORD2; };
            struct Output { float4 position:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; float fog:TEXCOORD1; float3 world:TEXCOORD2; };
            Output Vert(Input v)
            {
                Output o;
                float seed=v.phase.x;
                float lift=saturate((_Sweep-v.phase.y*.66)*3.0);
                o.world=TransformObjectToWorld(v.center);
                float3 view=TransformWorldToView(o.world);
                float sway=sin(_Time.y*1.75+seed*6.28);
                float pulse=sin(_Sweep*18.85)*sin(_Sweep*3.14159);
                float2 off=v.offset;
                off.x+=off.y*(.12*sway+.72*pulse);
                view.xy+=off*(1-smoothstep(.08,1,lift))*(1+.12*_Selected);
                view.xy+=float2(.035*pulse,0)+lift*float2(.18*(seed-.5)+.055*sway,.09+.24*seed);
                o.position=mul(UNITY_MATRIX_P,float4(view,1));
                o.uv=v.uv;
                half3 green=lerp(half3(.065,.245,.135),half3(.29,.47,.115),seed);
                o.color=half4(lerp(green,half3(.60,.86,.49),saturate(.28*_Selected+lift)),1);
                o.fog=ComputeFogFactor(o.position.z);
                return o;
            }
        ENDHLSL
        Cull Off
        ZWrite On
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM

            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            half4 Frag(Output i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_Mask,sampler_Mask,i.uv).r - _Cutoff);
                half3 tint=i.color.rgb;
                tint = ShadeMeadow(i.world,i.position,tint);
                return half4(MixFog(tint,i.fog),1);
            }

            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM

            #pragma vertex Vert
            #pragma fragment Depth
            half Depth(Output i):SV_Target { clip(SAMPLE_TEXTURE2D(_Mask,sampler_Mask,i.uv).r - _Cutoff); return i.position.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM

            #pragma vertex Vert
            #pragma fragment DepthNormals
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 DepthNormals(Output i):SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_Mask,sampler_Mask,i.uv).r - _Cutoff);
                float3 n = normalize(UNITY_MATRIX_V[2].xyz);
                #if defined(_GBUFFER_NORMALS_OCT)
                    return half4(PackFloat2To888(PackNormalOctQuadEncode(n)*.5+.5),0);
                #else
                    return half4(n,0);
                #endif
            }
            ENDHLSL
        }
    }
}
