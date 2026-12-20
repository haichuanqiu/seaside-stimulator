Shader "CoralBayNext/Lagoon Algae Ground"
{
    Properties
    {
        [NoScaleOffset] _MeadowPerlin("Meadow colour noise (R8)", 2D) = "gray" {}
        [NoScaleOffset] _DensityMap("Underwater meadow density (R8)", 2D) = "white" {}
        [HideInInspector] _FieldMapping("Field center XZ and inverse size", Vector) = (0,0,0,0)
        [Toggle(_PINK_SUBSTRATE)] _PinkSubstrate ("Pink substrate", Float) = 0
        [NoScaleOffset] _RootDistance ("Local green algae edge distance", 2D) = "white" {}
        [HideInInspector] _PinkDensityMap("Pink algae and anemones (R8)", 2D) = "black" {}
        [HideInInspector] _PaintedMeadow("Use painted seabed field",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma shader_feature_local _PINK_SUBSTRATE
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Assets/CoralBayNext/Shaders/ReefMeadowLighting.hlsl"
            #include "LagoonMeadow.hlsl"
            #include "Assets/CoralBayNext/Shaders/ReefDensity.hlsl"
            TEXTURE2D(_RootDistance); SAMPLER(sampler_RootDistance);
            TEXTURE2D(_PinkDensityMap);
            SAMPLER(sampler_PinkDensityMap);
            float _PaintedMeadow;

            float SubstrateCoverage(float signedEdge, float2 worldXZ)
            {
                float footprint = max(fwidth(worldXZ.x),fwidth(worldXZ.y));
                float breakup = .17*(MeadowNoise(worldXZ*7)-.5)*(1-smoothstep(.045,.16,footprint))
                              + .08*(MeadowNoise(worldXZ*19)-.5)*(1-smoothstep(.016,.064,footprint));
                float edge = signedEdge - breakup;
                float feather = max(.055, fwidth(edge));
                return 1 - smoothstep(-feather, feather, edge);
            }
            struct Input { float3 position : POSITION; half4 color : COLOR; half3 normal : NORMAL; };
            struct Output { float4 position : SV_POSITION; float2 localXZ : TEXCOORD1; float3 world : TEXCOORD2; float fog : TEXCOORD0; half3 normal : TEXCOORD3; half4 tint : COLOR; };
            Output Vert(Input v)
            {
                Output o;
                o.position = TransformObjectToHClip(v.position + float3(0,.012,0));
                o.tint = v.color;
                o.localXZ = v.position.xz;
                o.world = TransformObjectToWorld(v.position);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.fog = ComputeFogFactor(o.position.z);
                return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                float2 worldXZ=i.world.xz;
                if (_PaintedMeadow>.5)
                {
                    float2 uv = (worldXZ - _FieldMapping.xy) * _FieldMapping.zw + .5;
                    if (any(uv < 0) || any(uv > 1)) return 0;
                    float limit = ReefDensityLimit(worldXZ);
                    float greenPaint = min(limit,SAMPLE_TEXTURE2D_LOD(_DensityMap, sampler_DensityMap, uv, 0).r);
                    float pinkPaint = min(limit,SAMPLE_TEXTURE2D_LOD(_PinkDensityMap, sampler_PinkDensityMap, uv, 0).r);
                    float green = GreenSubstrate(greenPaint);
                    float pink = PinkSubstrate(pinkPaint);
                    float coverage = max(green, pink);
                    float mixPink = smoothstep(-.08, .08, pinkPaint - greenPaint);
                    float detail = 1-smoothstep(14,68,length(i.world-_WorldSpaceCameraPos));
                    float growth = AnemoneGrowth(pinkPaint);
                    half3 tint = ShelfTint(worldXZ,detail,mixPink,growth);
                    return half4(MixFog(ShadeMeadow(i.world,i.position,tint), i.fog), coverage);
                }
                #if defined(_PINK_SUBSTRATE)
                float coverage = ReefDensity(worldXZ);
                return half4(MixFog(ShadeMeadow(i.world,i.position,CompanionAlgaeLit(worldXZ,i.tint.r)),i.fog),smoothstep(0,.58,i.tint.a) * coverage);
                #else
                // Preserve the local contour at close range and filter it in screen space.
                float2 uv = i.localXZ / float2(16,12) + .5;
                float distance = SAMPLE_TEXTURE2D(_RootDistance,sampler_RootDistance,uv).r;
                float coverage = SubstrateCoverage(distance-.305, worldXZ);
                return half4(MixFog(ShadeMeadow(i.world,i.position,MeadowBase(worldXZ)),i.fog),coverage * .78);
                #endif
            }
            ENDHLSL
        }
    }
}
