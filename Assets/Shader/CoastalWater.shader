
Shader "Seaside/Coastal Water"
{
    Properties
    {
        [Header(Water Colors)]
        _ShallowColor("Shallow Color", Color) = (0.12, 0.65, 0.59, 1)
        _DeepColor("Deep Color", Color) = (0.02, 0.22, 0.32, 1)

        [Header(Depth Settings)]
        _FadeDepth("Transparency Depth", Range(0.1, 50)) = 8
        _ColorDepth("Color Absorption Depth", Range(0.1, 50)) = 10

        [Header(Transparency)]
        _MinAlpha("Shallow Alpha", Range(0, 1)) = 0.05
        _OpacityCurve("Opacity Curve", Range(0.2, 5)) = 1.5

        [Header(Shore Edge Fade)]
        _ShoreFadeDistance("Shore Fade Distance", Range(0.001, 2)) = 0.1
        _ShoreFadePower("Shore Fade Smoothness", Range(0.2, 5)) = 1.0

        [Header(Water Normal)]
        [Normal]
        _NormalMap("Water Normal", 2D) = "bump" {}
        _NormalStrength("Normal Strength", Range(0, 1)) = 0.24

        _RefractionStrength("Underwater Distortion", Range(0, 0.03)) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
        }

        Pass
        {
            Name "CoastalWater"
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha, SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);

            CBUFFER_START(UnityPerMaterial)

                float4 _ShallowColor;
                float4 _DeepColor;

                float _FadeDepth;
                float _ColorDepth;

                float _MinAlpha;
                float _OpacityCurve;

                float _ShoreFadeDistance;
                float _ShoreFadePower;

                float _NormalStrength;
                float _RefractionStrength;

            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;

                output.positionWS =
                    TransformObjectToWorld(input.positionOS.xyz);

                output.positionCS =
                    TransformWorldToHClip(output.positionWS);

                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float3 world = input.positionWS;

                // =====================================
                // 1. Sample Scene Depth
                // =====================================

                float2 uv =
                    GetNormalizedScreenSpaceUV(input.positionCS);

                float rawDepth =
                    SampleSceneDepth(uv);

                #if UNITY_REVERSED_Z
                    bool hasGeometry = rawDepth > 0.0001;
                #else
                    bool hasGeometry = rawDepth < 0.9999;
                #endif

                float depth;

                if (hasGeometry)
                {
                    #if !UNITY_REVERSED_Z
                        rawDepth = lerp(
                            UNITY_NEAR_CLIP_VALUE,
                            1.0,
                            rawDepth
                        );
                    #endif

                    float3 floorWorld =
                        ComputeWorldSpacePosition(
                            uv,
                            rawDepth,
                            UNITY_MATRIX_I_VP
                        );

                    depth = max(
                        0.0,
                        world.y - floorWorld.y
                    );
                }
                else
                {
                    depth = max(
                        _FadeDepth,
                        _ColorDepth
                    ) * 10.0;
                }

                // =====================================
                // 2. Original Depth Transparency
                // =====================================

                float fade =
                    1.0 - exp(
                        -depth / max(0.01, _FadeDepth)
                    );

                fade = pow(
                    saturate(fade),
                    _OpacityCurve
                );

                float alpha = lerp(
                    _MinAlpha,
                    1.0,
                    fade
                );

                // =====================================
                // 3. NEW: Shore Edge Transparency
                // =====================================

                // This is an additional fade layer.
                // It does not replace the original
                // transparency calculation.

                float shoreT = saturate(
                    depth / max(
                        0.001,
                        _ShoreFadeDistance
                    )
                );

                // Smoothstep polynomial:
                // 0 at shoreline, 1 after fade distance.
                float shoreFade =
                    shoreT * shoreT *
                    (3.0 - 2.0 * shoreT);

                shoreFade = pow(
                    shoreFade,
                    _ShoreFadePower
                );

                // Multiply with original opacity.
                // Deep water remains fully opaque
                // in the asymptotic limit.
                alpha *= shoreFade;

                // =====================================
                // 4. Water Color Absorption
                // =====================================

                float absorption =
                    1.0 - exp(
                        -depth / max(0.01, _ColorDepth)
                    );

                float3 water = lerp(
                    _ShallowColor.rgb,
                    _DeepColor.rgb,
                    saturate(absorption)
                );

                // =====================================
                // 5. Animated Normal Maps
                // =====================================

                float2 p = world.xz * 0.05;
                float t = _Time.y;

                float3 n1 = UnpackNormal(
                    SAMPLE_TEXTURE2D(
                        _NormalMap,
                        sampler_NormalMap,
                        p + float2(
                            t * 0.015,
                            t * 0.009
                        )
                    )
                );

                float3 n2 = UnpackNormal(
                    SAMPLE_TEXTURE2D(
                        _NormalMap,
                        sampler_NormalMap,
                        p * 1.37 +
                        float2(
                            -t * 0.012,
                            t * 0.017
                        )
                    )
                );

                float2 drift =
                    float2(
                        n1.x + n2.x,
                        n1.y + n2.y
                    );

                // =====================================
                // 6. Procedural Waves
                // =====================================

                float2 position = world.xz;

                float2 bend = sin(
                    float2(
                        dot(
                            position,
                            float2(0.07, 0.13)
                        ),
                        dot(
                            position,
                            float2(-0.11, 0.06)
                        )
                    ) +
                    t * float2(0.19, -0.14)
                );

                float2 phase =
                    position * 0.75 +
                    bend * 2.2 +
                    drift * 0.45;

                float2 angles = float2(
                    dot(
                        phase,
                        float2(0.5, 0.86)
                    ) - t * 1.6,

                    dot(
                        phase,
                        float2(-0.83, 0.56)
                    ) - t * 1.25
                );

                float2 waveVisibility =
                    1.0 - smoothstep(
                        0.22,
                        0.95,
                        fwidth(angles)
                    );

                float footprint = max(
                    length(ddx(position)),
                    length(ddy(position))
                );

                float detailVisibility =
                    1.0 - smoothstep(
                        0.8,
                        4.0,
                        footprint
                    );

                drift =
                    drift * detailVisibility +
                    cos(angles) *
                    waveVisibility * 0.15;

                float3 normalWS = normalize(
                    float3(
                        drift.x * _NormalStrength,
                        1.0,
                        drift.y * _NormalStrength
                    )
                );

                // =====================================
                // 7. Lighting and Reflections
                // =====================================

                float3 viewDir = SafeNormalize(
                    _WorldSpaceCameraPos - world
                );

                Light mainLight = GetMainLight();

                float fresnel = pow(
                    1.0 - saturate(
                        dot(normalWS, viewDir)
                    ),
                    5.0
                );

                float3 halfDir = SafeNormalize(
                    mainLight.direction + viewDir
                );

                float specular = pow(
                    saturate(
                        dot(normalWS, halfDir)
                    ),
                    180.0
                );

                float3 reflected = reflect(
                    -viewDir,
                    normalWS
                );

                float skyHeight = smoothstep(
                    0.0,
                    0.72,
                    saturate(reflected.y)
                );

                float3 sky = lerp(
                    float3(0.20, 0.49, 0.60),
                    float3(0.055, 0.29, 0.53),
                    skyHeight
                );

                float sunGlow = pow(
                    saturate(
                        dot(
                            reflected,
                            mainLight.direction
                        )
                    ),
                    12.0
                );

                water = lerp(
                    water,
                    sky,
                    saturate(
                        0.09 + fresnel * 0.38
                    )
                );

                water +=
                    mainLight.color *
                    (
                        sunGlow * 0.075 +
                        specular * 0.48
                    );

                // =====================================
                // 8. Final Output
                // =====================================

                alpha = saturate(alpha);
                float3 color = water * alpha;

                if (_RefractionStrength > 0 && hasGeometry && depth > 0 && alpha < 0.99)
                {
                    float3 slopeWS = float3(normalWS.x, 0, normalWS.z);
                    float2 offset = TransformWorldToViewDir(slopeWS, false).xy;
                    #if UNITY_UV_STARTS_AT_TOP
                        offset.y = -offset.y;
                    #endif
                    offset.x *= _ScaledScreenParams.y / _ScaledScreenParams.x;

                    float2 refractedUV = uv + offset * _RefractionStrength
                        * smoothstep(0.0, 0.45, depth);
                    if (all(refractedUV > 0) && all(refractedUV < 1))
                    {
                        float refractedDepth = SampleSceneDepth(refractedUV);
                        #if UNITY_REVERSED_Z
                            bool hasRefractedGeometry = refractedDepth > 0.0001;
                        #else
                            bool hasRefractedGeometry = refractedDepth < 0.9999;
                            refractedDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, refractedDepth);
                        #endif

                        if (hasRefractedGeometry)
                        {
                            float3 refractedWorld = ComputeWorldSpacePosition(
                                refractedUV, refractedDepth, UNITY_MATRIX_I_VP);
                            float submerged = smoothstep(0.0, 0.15, world.y - refractedWorld.y);
                            // Replace the undistorted opaque contribution while preserving water opacity.
                            color += (SampleSceneColor(refractedUV) - SampleSceneColor(uv))
                                * ((1.0 - alpha) * submerged);
                        }
                    }
                }

                return float4(color, alpha);
            }

            ENDHLSL
        }
    }

    FallBack Off
}
