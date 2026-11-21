Shader "Hidden/CoralBayNext/SelectionOutline"
{
    Properties
    {
        _OutlineColor ("Outline Color", Color) = (0.25, 1, 0.83, 1)
        _OutlinePixels ("Outline Width", Float) = 2
        _Cull ("Cull", Float) = 1
        _SrcBlend ("Source Blend", Float) = 1
        _DstBlend ("Destination Blend", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-20" "RenderType" = "Transparent" }

        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull [_Cull]
            Blend [_SrcBlend] [_DstBlend]
            ZTest LEqual
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _OutlineColor;
                float _OutlinePixels;
            CBUFFER_END

            struct Attributes
            {
                float3 position : POSITION;
                float3 normal : NORMAL;
            };

            float4 Vert(Attributes input) : SV_POSITION
            {
                float3 world = TransformObjectToWorld(input.position);
                float4 clip = TransformWorldToHClip(world);
                float3 normal = TransformObjectToWorldNormal(input.normal);
                float4 projected = TransformWorldToHClip(world + normal);
                float2 offset = (projected.xy * clip.w - clip.xy * projected.w) * _ScaledScreenParams.xy;
                float lengthSquared = dot(offset, offset);
                if (lengthSquared > 1e-8)
                    clip.xy += offset * rsqrt(lengthSquared) * (2 * _OutlinePixels * clip.w / _ScaledScreenParams.xy);
                return clip;
            }

            half4 Frag() : SV_Target { return _OutlineColor; }
            ENDHLSL
        }
    }
}
