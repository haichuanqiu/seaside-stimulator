Shader "CoralBayNext/Lagoon Algae"
{
    Properties
    {
        [NoScaleOffset] _DensityMap("Underwater meadow density (alpha)", 2D) = "white" {}
        [HideInInspector] _FieldMapping("Field center XZ and inverse size", Vector) = (0,0,0,0)
        [Toggle(_ANEMONE_MEADOW)] _AnemoneMeadow ("Pink companion algae", Float) = 0
        _Mask ("Rosette mask", 2D) = "white" {}
        _Cutoff ("Alpha cutoff", Range(0,1)) = 0.48
        [HideInInspector] _PaintedMeadow("Use painted seabed field",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        HLSLINCLUDE
            #include "Assets/CoralBayNext/Shaders/ReefMeadowLighting.hlsl"
            TEXTURE2D(_Mask); SAMPLER(sampler_Mask);
            CBUFFER_START(UnityPerMaterial)
                float _Cutoff;
            CBUFFER_END
            #include "LagoonMeadow.hlsl"
            #include "Assets/CoralBayNext/Shaders/ReefDensity.hlsl"
            #pragma multi_compile_local _ _PROCEDURAL_ALGAE
            #pragma target 4.5 _PROCEDURAL_ALGAE
            struct Input { float3 center : POSITION; float2 uv : TEXCOORD0; float2 offset : TEXCOORD1; half4 color : COLOR; };
            struct Output { float4 position : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; float fog : TEXCOORD1; float3 world : TEXCOORD2; };
            #if defined(_PROCEDURAL_ALGAE)
            StructuredBuffer<float4> _AlgaeCells;
            uint _FirstCell;
            float _LeafCount;
            // Stable prefix: priority never changes when the draw count changes.
            float LeafScale(float index, float dist)
            {
                float rank = (index+.5)/_LeafCount;
                float end = rank < .06 ? 65 : min(48,12*rsqrt(rank));
                return 1-smoothstep(end*.62,end,dist);
            }

            Output Vert(uint vertex : SV_VertexID, uint instance : SV_InstanceID)
            {
                uint cell = 2 * (_FirstCell + instance);
                float4 origin = _AlgaeCells[cell];
                float4 heights = _AlgaeCells[cell+1];
                float2 key = origin.xy + float(vertex/6u)*float2(13.17,7.61);
                float2 f = float2(MeadowHash(key), MeadowHash(key+37.12));
                float2 worldXZ = origin.xy + f*origin.z;
                // Match the two triangles used by the fitted substrate.
                float y = f.x+f.y <= 1
                    ? heights.x + dot(f,heights.yz-heights.xx)
                    : heights.w + dot(1-f,heights.zy-heights.ww);
                Output o;
                o.world = float3(worldXZ.x,y+.113,worldXZ.y);
                float4 field = SampleReefField(worldXZ);
                float randomSize = MeadowHash(worldXZ*17.3);
                #if defined(_ANEMONE_MEADOW)
                float density = field.g;
                #else
                float density = field.r;
                #endif
                float size = lerp(.139,.255,randomSize)*LeafScale(vertex/6u,distance(o.world,_WorldSpaceCameraPos));
                float growth = smoothstep(.26,.62,density);
                #if defined(_ANEMONE_MEADOW)
                size *= smoothstep(.40,.71,density);
                o.world.y -= .052*(1-growth);
                #endif
                float occupied = LagoonLeafOccupancy(worldXZ,min(.92,density*1.18)*growth);
                uint corner = vertex % 6u;
                Input v = (Input)0;
                v.uv = float2(corner==1u || corner==2u || corner==4u,
                              corner==2u || corner==4u || corner==5u);
                float angle = MeadowHash(worldXZ*9.83)*6.2831853;
                float sn, cs;
                sincos(angle,sn,cs);
                float2 local = (v.uv-.5)*size;
                v.offset = float2(cs*local.x-sn*local.y,sn*local.x+cs*local.y);

            #else
            Output Vert(Input v)
            {
                Output o;
                o.world = TransformObjectToWorld(v.center);
                float2 worldXZ = o.world.xz;
                float occupied = LagoonLeafOccupancy(worldXZ,ReefDensity(worldXZ));
            #endif
                float seed = MeadowHash(worldXZ*43.7);
                float3 centerVS = TransformWorldToView(o.world);
                #if !defined(_PROCEDURAL_ALGAE) && !defined(_ANEMONE_MEADOW)
                v.offset *= 3.4;
                #endif
                centerVS.xy += v.offset * occupied;
                o.position = mul(UNITY_MATRIX_P,float4(centerVS,1));
                o.uv = float2(seed < .5 ? 1-v.uv.x : v.uv.x, v.uv.y);
                #if defined(_ANEMONE_MEADOW)
                #if defined(_PROCEDURAL_ALGAE)
                float detail = 1-smoothstep(14,68,distance(o.world,_WorldSpaceCameraPos));
                float2 maskUV = (worldXZ-_FieldMapping.xy)*_FieldMapping.zw+.5;
                half3 baseTint = ShelfTint(worldXZ,detail,1,AnemoneGrowth(maskUV,field.b));
                // Pick up the sandy fringe as the underlay becomes translucent.
                // Otherwise tiny opaque cards read as dark specks on light sand.
                baseTint = lerp(half3(.485,.32,.395),baseTint,smoothstep(.40,.68,density));
                #else
                half3 baseTint = CompanionAlgaeBase(worldXZ);
                #endif
                #else
                half3 baseTint = ShelfTint(worldXZ,1-smoothstep(14,68,distance(o.world,_WorldSpaceCameraPos)),0,0);
                #endif
                o.color = half4(baseTint * lerp(.99,1.075,seed),1);
                o.fog = ComputeFogFactor(o.position.z);
                return o;
            }

        ENDHLSL
        Cull Off
        ZWrite On
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma shader_feature_local _ANEMONE_MEADOW
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            half4 Frag(Output i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_Mask,sampler_Mask,i.uv).r - _Cutoff);
                half3 tint=i.color.rgb;
                #if defined(_PROCEDURAL_ALGAE)
                {
                    half3 light = PaintedMeadowLight(i.world);
                    #if defined(_ANEMONE_MEADOW)
                        // Use each card's unlit colour so shadows never change its rank.
                        half pale = dot(tint, half3(.2126h,.7152h,.0722h));
                        light = max(light, .44h * smoothstep(.29h,.65h,pale));
                    #endif
                    tint *= light;
                }
                #endif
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
            #pragma shader_feature_local _ANEMONE_MEADOW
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
            #pragma shader_feature_local _ANEMONE_MEADOW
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
