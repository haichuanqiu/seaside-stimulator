Shader "Resort/Weathered Roof Shingles"
{
    Properties
    {
        _Straw ("Weathered shingle", Color) = (0.49, 0.43, 0.42, 1)
        _Seam ("Shingle overlap", Color) = (0.26, 0.22, 0.23, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float4 _CoralBayDaylight;

            CBUFFER_START(UnityPerMaterial)
                half4 _Straw;
                half4 _Seam;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                float2 slopeUV : TEXCOORD3;
            };

            Varyings Vert(float4 positionOS : POSITION, float3 normalOS : NORMAL, float2 slopeUV : TEXCOORD0)
            {
                Varyings output;
                output.positionOS = positionOS.xyz;
                output.slopeUV = slopeUV;
                output.positionWS = TransformObjectToWorld(positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(normalOS);
                return output;
            }

            float Hash(float cell)
            {
                return frac(sin(cell * 127.1 + 17.3) * 4375.854);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // Each planar face has its own complete courses from ridge to ridge.
                float slope = saturate(input.slopeUV.y);
                float across = saturate(input.slopeUV.x / max(slope, 0.0001));
                float courses = slope * 28.0;
                float row = min(floor(courses), 27.0);
                float tiles = max(1.0, round((row + 1.0) * 10.0 / 28.0));
                float tile = across * tiles;
                float variation = Hash(min(floor(tile), tiles - 1.0) + row * 137.0);
                float courseEdge = min(frac(courses), 1.0 - frac(courses));
                float tileEdge = min(frac(tile), 1.0 - frac(tile));
                float courseAA = max(0.01, fwidth(courses));
                float tileAA = max(0.01, fwidth(across) * tiles);
                float overlap = (1.0 - smoothstep(0.018, 0.055 + courseAA, courseEdge)) * saturate(0.16 / courseAA);
                float joint = (1.0 - smoothstep(0.014, 0.045 + tileAA, tileEdge)) * saturate(0.14 / tileAA);
                half3 albedo = _Straw.rgb * (0.88 + 0.24 * variation);
                albedo = lerp(albedo, _Seam.rgb, max(0.63 * overlap, 0.32 * joint));
                if (input.slopeUV.y < 0.0)
                    albedo = lerp(_Straw.rgb, _Seam.rgb, 0.48);

                half3 normal = normalize(input.normalWS);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #endif
                Light sun = GetMainLight(shadowCoord);
                half diffuse = saturate(dot(normal, sun.direction));
                half floorLight=lerp(1.0,_CoralBayDaylight.x,saturate(_CoralBayDaylight.y));
                half3 lighting = max(SampleSH(normal), half3(0.30, 0.28, 0.25)*floorLight);
                lighting += sun.color * diffuse * sun.shadowAttenuation * 0.75;
                return half4(albedo * lighting, 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}

