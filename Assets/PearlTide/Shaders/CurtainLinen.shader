Shader "PearlTide/Coral Bay/Matte Curtain Linen"
{
    Properties
    {
        _BaseColor ("Linen", Color) = (0.86,0.81,0.71,1)
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _ZWrite ("Depth write", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Linen"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "RoomLight.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half shade : TEXCOORD3;
                half fog : TEXCOORD4;
                half indirectResponse : TEXCOORD5;
            };
            Varyings Vert(float3 positionOS : POSITION, float3 normalOS : NORMAL, float2 uv : TEXCOORD0, half4 fold : COLOR)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(normalOS);
                // Baked per cloth face: R is the hemisphere visible between folds,
                // G is relief from trough to ridge. Shape only the ambient contribution.
                half exposure = lerp(fold.r * fold.r, fold.g, 0.62h);
                o.indirectResponse = lerp(0.40h, 1.65h, exposure) * (1.0h + 0.16h * normalOS.x);
                o.uv = uv;
                // Interpolate shadow over each fold instead of resolving both cloth skins per pixel.
                o.shade = MainLightRealtimeShadow(TransformWorldToShadowCoord(o.positionWS));
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalWS);
                Light sun = GetMainLight();
                half3 light = RoomIndirect(i.positionWS,n,SampleSH(n) * i.indirectResponse) + sun.color * sun.distanceAttenuation * i.shade * saturate((dot(n,sun.direction) + 0.25h) / 1.25h);
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                LIGHT_LOOP_BEGIN(GetAdditionalLightsCount())
                    Light lamp = GetAdditionalLight(lightIndex, i.positionWS);
                    light += lamp.color * lamp.distanceAttenuation * saturate(dot(n,lamp.direction));
                LIGHT_LOOP_END
                // A broad turned hem at each end, with a narrow seam above the bottom fold.
                float aa = max(fwidth(i.uv.y), .0005);
                float hem = max(1 - smoothstep(.038-aa,.038+aa,i.uv.y), smoothstep(.965-aa,.965+aa,i.uv.y));
                float seam = 1 - smoothstep(.001, .001+aa, abs(i.uv.y-.963));
                float edgeAA = max(fwidth(i.uv.x), .0005);
                float leadingHem = smoothstep(.972-edgeAA, .972+edgeAA, i.uv.x);
                half3 color = _BaseColor.rgb * light * (1-.075*hem-.06*seam-.08*leadingHem);
                return half4(MixFog(color, i.fog), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
