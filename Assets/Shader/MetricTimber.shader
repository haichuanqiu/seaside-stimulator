Shader "Resort/Stylized Timber"
{
    Properties
    {
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        _DeckSeams("Flat deck seams", Range(0,1)) = 0
        _Smoothness("Smoothness", Range(0,1)) = 0.24
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

// 主光源阴影
#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN

// 额外光源（关键）
#pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS

// 额外光源阴影
#pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS

// 软阴影
#pragma multi_compile_fragment _ _SHADOWS_SOFT

// Forward+（如果项目使用）
#pragma multi_compile _ _FORWARD_PLUS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Smoothness;
                half _DeckSeams;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 plank : TEXCOORD1;
                half3 normalOS : TEXCOORD2;
                half3 normalWS : TEXCOORD3;
                half fog : TEXCOORD4;
                float deckX : TEXCOORD5;
            };

            Varyings Vert(float4 positionOS : POSITION, float3 normalOS : NORMAL, float2 plank : TEXCOORD3)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(normalOS);
                o.plank = plank;
                o.deckX = positionOS.x * length(TransformObjectToWorldDir(float3(1,0,0), false));
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float deckPhase = frac(i.deckX / 0.45);
                float edge = lerp(min(i.plank.x, 1.0 - i.plank.x),
                    min(deckPhase, 1.0 - deckPhase), _DeckSeams);
                float aa = max(0.001, _DeckSeams > 0.5 ? fwidth(i.deckX / 0.45) : fwidth(i.plank.x));
                half core = 1.0 - smoothstep(0.006, 0.006 + aa, edge);
                half contact = 1.0 - smoothstep(0.008, 0.027, edge);
                half mask = max(i.plank.y, _DeckSeams * step(0.8, normalize(i.normalWS).y));
                half seam = mask * (0.44h * core + 0.17h * contact) * saturate(0.025 / aa);
                InputData input = (InputData)0;
                input.positionWS = i.positionWS;
                input.normalWS = normalize(i.normalWS);
                input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    input.shadowCoord = ComputeScreenPos(TransformWorldToHClip(i.positionWS));
                #else
                    input.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                #endif
                input.bakedGI = SampleSH(input.normalWS);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                input.shadowMask = half4(1,1,1,1);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = _BaseColor.rgb * (1.0h - seam);
                surface.smoothness = _Smoothness;
                surface.occlusion = 1;
                surface.alpha = 1;
                half4 color = UniversalFragmentPBR(input, surface);
                color.rgb = MixFog(color.rgb, i.fog);
                return color;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
