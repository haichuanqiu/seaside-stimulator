Shader "Resort/Clear Window Glass"
{
    Properties
    {
        _FaceReflection ("Face-on reflection", Range(0, 1)) = 0.035
        _GrazingReflection ("Grazing reflection", Range(0, 1)) = 0.48
        _CoatingColor ("Exterior coating", Color) = (0.10, 0.44, 0.43, 1)
        [PerRendererData] _ExteriorCoating ("Exterior coating enabled", Float) = 0
        _Roughness ("Reflection roughness", Range(0, 1)) = 0.12
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+40" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _FaceReflection;
                half _GrazingReflection;
                half _Roughness;
                half4 _CoatingColor;
                half _ExteriorCoating;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
            };

            Varyings Vert(float4 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normal = normalize(input.normalWS);
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half grazing = 1.0h - saturate(dot(normal, view));
                half grazingSquared = grazing * grazing;
                half fresnel = grazingSquared * grazingSquared * grazing;
                half reflectance = lerp(_FaceReflection, _GrazingReflection, fresnel);
                half3 direction = reflect(-view, normal);
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                half3 environment = GlossyEnvironmentReflection(direction, input.positionWS,
                    _Roughness, 1.0h, screenUV);

                // Exterior wall frames point their local +Z out of the room.
                float3 outward = TransformObjectToWorldDir(float3(0, 0, 1));
                half exterior = _ExteriorCoating * smoothstep(0.0h, 0.15h, dot(outward, view));
                if (exterior > 0.0h)
                {
                    half3 behindGlass = SampleSceneColor(screenUV);
                    half brightness = Luminance(behindGlass);
                    half shade = 1.0h - smoothstep(0.055h, 0.36h, brightness);
                    half coating = exterior * shade;
                    reflectance = lerp(reflectance, lerp(0.55h, 0.69h, fresnel), coating);
                    half3 coatedReflection = _CoatingColor.rgb * (0.55h + 0.65h * saturate(environment));
                    environment = lerp(environment, coatedReflection, coating);
                }

                // The unreflected fraction transmits the scene already drawn behind the pane.
                return half4(environment * reflectance, reflectance);
            }
            ENDHLSL
        }
    }
}
