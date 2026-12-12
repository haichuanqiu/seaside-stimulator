Shader "CoralBayNext/Reef Coral"
{
    Properties
    {
        [Toggle(_REEF_DENSITY_MAP)] _UseReefDensityMap("Use underwater meadow density", Float) = 0
        [NoScaleOffset] _DensityMap("Underwater meadow density (alpha)", 2D) = "white" {}
        [HideInInspector] _FieldMapping("Field center XZ and inverse size", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float4 _CoralBayDaylight;
        #include "IslandWind.hlsl"
        #include "ReefDensity.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
        struct ReefDepthPosition
        {
            float4 position : SV_POSITION;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        float4 _CoralIslandWaves; // XY: wave height and speed; W: island settings bound.

        struct CoralVertex
        {
            float3 position : POSITION;
            float3 normal : NORMAL;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        float ColonySeed(float2 origin)
        {
            float3 p = frac(float3(origin.xyx) * .1031);
            p += dot(p, p.yzx + 33.33);
            return frac((p.x + p.y) * p.z);
        }

        float3 SwayPosition(float3 localPosition, float3 origin, float seed)
        {
            float4 flow = CoralWind(float2(.92, .392));
            float2 waves = _CoralIslandWaves.w > .5 ? _CoralIslandWaves.xy : float2(1, 1);
            float3 world = TransformObjectToWorld(localPosition);
            float height = max(0, world.y - origin.y);
            float phase = dot(origin.xz, flow.xy) * .32 - _Time.y * 1.35 * waves.y;
            float sway = sin(phase + height * 1.4) + .25 * sin(phase * 1.53 + seed * 4);
            world.xz += flow.xy * (.088 * height * saturate(height) * waves.x * sway);
            return world;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_vertex _REEF_DENSITY_MAP
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog

            struct Varyings
            {
                UNITY_VERTEX_INPUT_INSTANCE_ID
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half3 color : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings Vert(CoralVertex input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings o;
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                float seed = ColonySeed(origin.xz);
                o.world = SwayPosition(input.position, origin, seed);
                half3 tint = seed < .22 ? half3(.94,.16,.30) : seed < .47 ? half3(1,.34,.085) :
                    seed < .70 ? half3(.58,.20,.79) : seed < .88 ? half3(.91,.59,.16) : half3(.23,.66,.45);
                o.color = lerp(tint * .68, lerp(tint, half3(1,.83,.71), .23), smoothstep(0,.52,input.position.y));
                #if defined(_REEF_DENSITY_MAP)
                o.color *= lerp(.75h,1.13h,ReefDensity(TransformObjectToWorld(input.position).xz));
                #endif
                o.normal = TransformObjectToWorldNormal(input.normal);
                o.position = TransformWorldToHClip(o.world);
                o.fog = ComputeFogFactor(o.position.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                #if defined(LOD_FADE_CROSSFADE)
                    LODFadeCrossFade(i.position);
                #endif
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half3 normal = normalize(i.normal);
                half diffuse = saturate(dot(normal, sun.direction) * .65 + .35);
                half night = saturate(_CoralBayDaylight.y * _CoralBayDaylight.w);
                half3 ambient = max(.10 * lerp(1,.18,night), SampleSH(normal));
                return half4(MixFog(i.color * (ambient + sun.color * (.15 + .78 * diffuse) * sun.shadowAttenuation), i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode"="DepthNormalsOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex DepthNormal
            #pragma fragment ReefNormalFragment
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "ReefDepthNormals.hlsl"
            ReefNormalVaryings DepthNormal(CoralVertex v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 origin = TransformObjectToWorld(float3(0,0,0));
                ReefNormalVaryings o = ReefNormalVertex(SwayPosition(v.position,origin,ColonySeed(origin.xz)),v.normal);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                return o;
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            Cull Off
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex VertDepth
            #pragma fragment FragDepth
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            ReefDepthPosition VertDepth(CoralVertex input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                ReefDepthPosition o;
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                o.position = TransformWorldToHClip(SwayPosition(input.position, origin, ColonySeed(origin.xz)));
                return o;
            }
            half4 FragDepth(ReefDepthPosition i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                #if defined(LOD_FADE_CROSSFADE)
                    LODFadeCrossFade(i.position);
                #endif
                return 0;
            }
            ENDHLSL
        }
    }
}
