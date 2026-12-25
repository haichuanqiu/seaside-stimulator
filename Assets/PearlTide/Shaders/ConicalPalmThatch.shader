Shader "PearlTide/Resort/Conical Palm Thatch"
{
    Properties
    {
        _Straw ("Sunlit straw", Color) = (0.89, 0.65, 0.36, 1)
        _Seam ("Thatch overlap", Color) = (0.47, 0.29, 0.13, 1)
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
            float4 _PearlTideDaylight;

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
            };

            Varyings Vert(float4 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings output;
                output.positionOS = positionOS.xyz;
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
                // Object-space grain follows the slope and stays fixed as the roof rotates.
                float2 radial = input.positionOS.xz;
                float angle = atan2(radial.y, radial.x + 0.000001) / TWO_PI + 0.5;
                float slope = saturate(1.0 - input.positionOS.y / 3.0);
                float bundle = floor(angle * 144.0);
                float variation = Hash(fmod(bundle, 144.0));
                float fiber = angle * 864.0;
                float grain = cos(TWO_PI * (fiber + 0.12 * sin(slope * 32.0 + variation * 8.0)));
                float grainWeight = 1.0 - smoothstep(0.2, 0.8, fwidth(fiber));
                float uneven = (variation - 0.5) * 0.035;
                float overlap = 1.0 - smoothstep(0.006, 0.027, abs(slope - 0.42 + uneven));
                float eave = smoothstep(0.94, 1.0, slope + uneven);
                half3 albedo = _Straw.rgb * (0.91 + 0.18 * variation + 0.05 * grain * grainWeight);
                albedo = lerp(albedo, _Seam.rgb, saturate(0.48 * overlap + 0.30 * eave));

                half3 normal = normalize(input.normalWS);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #endif
                Light sun = GetMainLight(shadowCoord);
                half diffuse = saturate(dot(normal, sun.direction));
                half floorLight=lerp(1.0,_PearlTideDaylight.x,saturate(_PearlTideDaylight.y));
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
