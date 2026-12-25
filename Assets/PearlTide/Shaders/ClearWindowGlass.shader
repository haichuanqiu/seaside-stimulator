Shader "PearlTide/Resort/Clear Window Glass"
{
    Properties
    {
        _FaceReflection ("Face-on reflection", Range(0, 1)) = 0.035
        _GrazingReflection ("Grazing reflection", Range(0, 1)) = 0.48
        _CoatingColor ("Exterior coating", Color) = (0.10, 0.44, 0.43, 1)
        [PerRendererData] _ExteriorCoating ("Exterior coating enabled", Float) = 0
        _Roughness ("Reflection roughness", Range(0, 1)) = 0.12
        [Toggle(_DEPTH_BLUE)] _DepthBlue ("Submerged viewing glass", Float) = 0
        [Toggle] _FlatWindow ("Flat outward-facing window", Float) = 0
        _DepthBlueColor ("Distant water blue", Color) = (0.035,0.43,0.74,1)
        _DepthBlueStart ("Clear distance (m)", Float) = 4
        _DepthBlueEnd ("Full tint distance (m)", Float) = 30
        _DepthBlueStrength ("Maximum tint", Range(0,1)) = 1
        _InteriorOrigin ("Interior point (local)", Vector) = (0,0,0,1)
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
            #pragma shader_feature_local_fragment _DEPTH_BLUE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #if defined(_DEPTH_BLUE)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            float4 _PearlTideDaylight, _PearlTideSunDirection;
            #include "WaterLightShafts.hlsl"
            float4 _GWGlassView; // Dry camera flag and sea level.
            #endif

            CBUFFER_START(UnityPerMaterial)
                half _FaceReflection;
                half _GrazingReflection;
                half _Roughness;
                half4 _CoatingColor;
                half _ExteriorCoating;
                half4 _DepthBlueColor;
                float _DepthBlueStart, _DepthBlueEnd;
                half _DepthBlueStrength;
                half _FlatWindow;
                float4 _InteriorOrigin;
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
                #if defined(_DEPTH_BLUE)
                float3 radial = input.positionWS - TransformObjectToWorld(_InteriorOrigin.xyz);
                // Vaults use inward-facing curved normals; flat window cubes use +Z as exterior.
                bool interiorFace = _FlatWindow > .5 ? dot(outward, view) < 0 : dot(normal, radial) < 0;
                if (_GWGlassView.x > .5 && interiorFace && input.positionWS.y < _GWGlassView.y)
                {
                    float raw = SampleSceneDepth(screenUV);
                    float path = max(_DepthBlueEnd, _DepthBlueStart + .01);
                    if (raw != UNITY_RAW_FAR_CLIP_VALUE)
                    {
                        #if !UNITY_REVERSED_Z
                        raw = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
                        #endif
                        float3 hit = ComputeWorldSpacePosition(screenUV, raw, UNITY_MATRIX_I_VP);
                        path = max(0, dot(hit - input.positionWS, -view));
                    }
                    // Upward rays leave the water at the surface even when the sampled depth is sky.
                    if (view.y < -.0001)
                        path = min(path, (_GWGlassView.y - input.positionWS.y) / -view.y);
                    half tint = (1 - reflectance) * _DepthBlueStrength *
                        smoothstep(_DepthBlueStart, max(_DepthBlueEnd, _DepthBlueStart + .01), path);
                    float3 shafts = WaterLightShafts(input.positionWS, -view, path, GetMainLight(), _GWGlassView.y, _GWGlassView.z);
                    half3 waterColor = _DepthBlueColor.rgb * WaterAmbientStrength();
                    return half4(environment * reflectance + waterColor * tint * (1 + shafts), reflectance + tint);
                }
                #endif
                return half4(environment * reflectance, reflectance);
            }
            ENDHLSL
        }
    }
}
