Shader "PearlTide/Coral Bay/Laminated Floor Glass"
{
    Properties
    {
        _PaneColor ("Glass tint", Color) = (0.73, 0.89, 0.86, 1)
        _PaneOpacity ("Face tint strength", Range(0, 1)) = 0.018
        _EdgeColor ("Laminated edge tint", Color) = (0.12, 0.36, 0.32, 1)
        _EdgeOpacity ("Edge tint strength", Range(0, 1)) = 0.36
        _EdgeWidth ("Edge width (metres)", Range(0.001, 0.05)) = 0.013
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+40" "RenderType"="Transparent" }
        Pass
        {
            Name "FloorGlass"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _PaneColor;
                half4 _EdgeColor;
                half _PaneOpacity, _EdgeOpacity;
                float _EdgeWidth;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 paneXZ : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                o.paneXZ = positionOS.xz;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // The pane uses a unit cube. Measure its distance to each edge in metres.
                float2 paneSize = float2(length(TransformObjectToWorldDir(float3(1, 0, 0), false)),
                                        length(TransformObjectToWorldDir(float3(0, 0, 1), false)));
                float2 inset = max(0.5 - abs(i.paneXZ), 0) * paneSize;
                float edge = 1 - smoothstep(0, _EdgeWidth, min(inset.x, inset.y));
                return half4(lerp(_PaneColor.rgb, _EdgeColor.rgb, edge),
                             lerp(_PaneOpacity, _EdgeOpacity, edge));
            }
            ENDHLSL
        }
    }
}
