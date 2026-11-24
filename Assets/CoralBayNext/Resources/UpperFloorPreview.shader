Shader "CoralBayNext/UpperFloorPreview"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Pass
        {
            Cull Back
            ZWrite On
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 Vert(float4 position : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(position.xyz);
            }
            half4 Frag(float4 pixel : SV_POSITION) : SV_Target
            {
                // A quarter-coverage screen door lets the lower floor show through.
                // Overlapping storeys share the same mask and resolve by scene depth.
                uint2 cell = (uint2)pixel.xy & 1u;
                clip(0.5 - (float)(cell.x + cell.y));
                return half4(0.30, 0.82, 0.86, 1);
            }
            ENDHLSL
        }
    }
}
