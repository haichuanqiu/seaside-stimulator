Shader "Hidden/CoralBayNext/WallShadowCoverage"
{
    Properties { _WallInset ("Wall inset", Float) = 0.035 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            Cull Off
            ZWrite On
            ColorMask 0
            // Cancel URP ShadowUtils' slope-scaled depth offset. On grazing walls
            // that offset can move the stored depth beyond the indoor receiver.
            Offset -2.5, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _WallInset;
            CBUFFER_END
            float4 Vert(float3 positionOS : POSITION, float3 normalOS : NORMAL) : SV_POSITION
            {
                float3 world = TransformObjectToWorld(positionOS);
                world -= TransformObjectToWorldNormal(normalOS) * _WallInset;
                return ApplyShadowClamping(TransformWorldToHClip(world));
            }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
