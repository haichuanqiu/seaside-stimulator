Shader "CoralBayNext/Living reef formation"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float4 _CoralBayDaylight;
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        #include "IslandWind.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
        struct ReefDepthPosition
        {
            float4 position : SV_POSITION;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        float4 _CoralIslandWaves;
        struct Attributes
        {
            float3 position : POSITION;
            float3 normal : NORMAL;
            half4 tint : COLOR;
            float2 surface : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        float3 ReefPosition(Attributes v)
        {
            float3 p = TransformObjectToWorld(v.position);
            float2 direction = CoralWind(float2(.92,.392)).xy;
            float2 waves = _CoralIslandWaves.w > .5 ? _CoralIslandWaves.xy : float2(1,1);
            float phase = dot(p.xz,direction)*.82 - _Time.y*1.45*waves.y;
            p.xz += direction*(sin(phase)+.27*sin(phase*1.65))*.068*waves.x*v.tint.a*v.tint.a;
            return p;
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            struct Varyings
            {
                UNITY_VERTEX_INPUT_INSTANCE_ID
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 local : TEXCOORD1;
                half3 normal : TEXCOORD2;
                half3 tint : COLOR;
                float2 surface : TEXCOORD3;
                half fog : TEXCOORD4;
            };
            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.world=ReefPosition(v); o.position=TransformWorldToHClip(o.world);
                o.local=v.position; o.normal=TransformObjectToWorldNormal(v.normal);
                o.surface=v.surface; o.tint=v.tint.rgb; o.fog=ComputeFogFactor(o.position.z);
                return o;
            }
            float Hash(float3 p)
            {
                p=frac(p*.1031); p+=dot(p,p.yxz+33.33); return frac((p.x+p.y)*p.z);
            }
            float Grain(float3 p)
            {
                float3 cell=floor(p), t=frac(p); t=t*t*(3-2*t);
                return lerp(lerp(lerp(Hash(cell),Hash(cell+float3(1,0,0)),t.x),
                                 lerp(Hash(cell+float3(0,1,0)),Hash(cell+float3(1,1,0)),t.x),t.y),
                            lerp(lerp(Hash(cell+float3(0,0,1)),Hash(cell+float3(1,0,1)),t.x),
                                 lerp(Hash(cell+float3(0,1,1)),Hash(cell+1),t.x),t.y),t.z);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                #if defined(LOD_FADE_CROSSFADE)
                    LODFadeCrossFade(i.position);
                #endif
                float growth=Grain(i.local*5.8);
                float detailFade=saturate(1-length(fwidth(i.local))*9);
                // The mesh bank stores the artist's sRGB palette as raw Color32 vertices.
                half3 albedo=i.tint;
                #ifndef UNITY_COLORSPACE_GAMMA
                    albedo=SRGBToLinear(albedo);
                #endif
                if(i.surface.x<.5)
                {
                    // Umber cavities, irregular encrusting algae and pale limestone high points.
                    float cover=smoothstep(.38,.71,growth+.10*normalize(i.normal).y);
                    albedo*=lerp(half3(.53,.45,.42),half3(1.02,.94,.83),growth);
                    albedo=lerp(albedo,albedo*half3(1.27,.79,.96),cover);
                    albedo*=1-.30*detailFade*smoothstep(.63,.83,Grain(i.local*30));
                }
                else if(i.surface.x<1.5)
                {
                    float ridges=sin(i.surface.y*67+growth*12);
                    float pores=Grain(i.local*40);
                    albedo*=1+detailFade*(.039*ridges-.19*smoothstep(.61,.78,pores))+.20*(growth-.5);
                }
                else if(i.surface.x<2.5)
                {
                    float grooves=sin(i.local.y*83+growth*21+i.local.x*24);
                    albedo*=1-.31*detailFade*smoothstep(.02,.82,grooves);
                }
                half3 normal=normalize(i.normal);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                half direct=saturate(dot(normal,sun.direction)*.68+.32);
                half night = saturate(_CoralBayDaylight.y * _CoralBayDaylight.w);
                half3 ambient=max(.13 * lerp(1,.18,night),SampleSH(normal));
                // Diffuse sand bounce brings out the pigmented undersides of shelves and branches.
                if (i.surface.x >= .5)
                    ambient += half3(.24,.16,.105) * saturate(sun.direction.y*3) *
                        lerp(.45,1,saturate(.5-.5*normal.y)) * (1-night);
                return half4(MixFog(albedo*(ambient+sun.color*(.14+.82*direct)*sun.shadowAttenuation),i.fog),1);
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
            ReefNormalVaryings DepthNormal(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                ReefNormalVaryings o = ReefNormalVertex(ReefPosition(v),v.normal);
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
            #pragma vertex Depth
            #pragma fragment FragDepth
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            ReefDepthPosition Depth(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                ReefDepthPosition o;
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.position = TransformWorldToHClip(ReefPosition(v));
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
