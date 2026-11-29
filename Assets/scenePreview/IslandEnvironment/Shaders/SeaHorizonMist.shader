Shader "Seaside/Sea Horizon Mist"
{
    Properties
    {
        _MistColor("Mist Color", Color) = (0.61, 0.86, 0.92, 0.55)
        _StartDistance("Start Distance", Float) = 110
        _FullDistance("Full Distance", Float) = 550
        _SkyFade("Fade Above Horizon", Range(0.005, 0.2)) = 0.045
        _MistClumping("Mist Clumping", Range(0, 1)) = 0.78
        _MistSpeed("Mist Speed", Range(0, 2)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+50" "RenderType" = "Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Front

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _CoralBayDaylight;

            CBUFFER_START(UnityPerMaterial)
                half4 _MistColor;
                float _StartDistance;
                float _FullDistance;
                float _SkyFade;
                float _MistClumping;
                float _MistSpeed;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                VertexPositionInputs position = GetVertexPositionInputs(positionOS);
                Varyings output;
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                return output;
            }

            float MistHash(float2 cell)
            {
                return frac(sin(dot(cell, float2(127.1, 311.7))) * 43758.5453);
            }

            float MistNoise(float2 uv)
            {
                float2 cell = floor(uv);
                float2 blend = smoothstep(0.0, 1.0, frac(uv));
                float lower = lerp(MistHash(cell), MistHash(cell + float2(1, 0)), blend.x);
                float upper = lerp(MistHash(cell + float2(0, 1)), MistHash(cell + 1.0), blend.x);
                return lerp(lower, upper, blend.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 cameraPosition = GetCameraPositionWS();
                float3 ray = normalize(input.positionWS - cameraPosition);
                float seaLevel = TransformObjectToWorld(float3(0, 0, 0)).y;
                float cameraHeight = cameraPosition.y - seaLevel;
                float seaDistance = max(cameraHeight, 0.01) / max(-ray.y, 0.00001);
                float distanceFade = smoothstep(_StartDistance, _FullDistance, seaDistance);
                float skyFade = 1.0 - smoothstep(0.0, _SkyFade, ray.y);
                float underwaterFade = smoothstep(-0.4, 0.1, cameraHeight);
                float time = _Time.y * _MistSpeed;
                float2 heading = ray.xz * rsqrt(max(dot(ray.xz, ray.xz), 0.0001));
                float angle = time * 0.008;
                float2 drift = float2(
                    heading.x * cos(angle) - heading.y * sin(angle),
                    heading.x * sin(angle) + heading.y * cos(angle));
                float puffShape = MistNoise(drift * 6.0 + float2(0, ray.y * 12.0));
                float lifeCycle = MistNoise(drift * 3.0 + float2(13.7, time * 0.035));
                float puffs = smoothstep(0.38, 0.72, puffShape)
                    * smoothstep(0.24, 0.7, lifeCycle);
                float night = saturate(_CoralBayDaylight.w) * saturate(_CoralBayDaylight.y);
                // Bright, patchy daytime sea haze otherwise looks luminous against a dark sky.
                float density = lerp(lerp(1.0, puffs, _MistClumping), 0.55, night);
                float3 dayColor = _MistColor.rgb * lerp(1.0, _CoralBayDaylight.x, saturate(_CoralBayDaylight.y));
                float3 mistColor = lerp(dayColor, float3(0.025, 0.055, 0.10), night);
                float opacity = _MistColor.a * distanceFade * skyFade * underwaterFade * density * lerp(1.0, 0.35, night);
                return half4(mistColor, opacity);
            }
            ENDHLSL
        }
    }
}
