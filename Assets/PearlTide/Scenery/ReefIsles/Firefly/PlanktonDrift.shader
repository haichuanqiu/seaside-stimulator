Shader "PearlTide/Firefly Cove/Drifting plankton"
{
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Geometry+499"}
        Pass
        {
            Blend SrcAlpha One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "FireflyPlankton.hlsl"
            struct A { float3 p:POSITION;half4 color:COLOR;float2 uv:TEXCOORD0; };
            struct V { float4 p:SV_POSITION;half4 color:COLOR;float2 uv:TEXCOORD0; };
            V vert(A v){V o;o.p=TransformObjectToHClip(v.p);o.color=v.color;o.uv=v.uv;return o;}
            half4 frag(V i):SV_Target {float r=dot(i.uv-.5,i.uv-.5);
                #if defined(SHADER_API_MOBILE)
                // Suppress billboards wider than 2.5% of the viewport height.
                float texelSpan = max(length(ddx(i.uv)),length(ddy(i.uv)));
                i.color.a *= smoothstep(20.0,40.0,texelSpan*_ScreenParams.y);
                #endif
                float halo=exp(-21*r)*(1-smoothstep(.15,.25,r));
                return half4(i.color.rgb*(.35+1.7*exp(-54*r)),halo*i.color.a*FireflyDarkness());}
            ENDHLSL
        }
    }
}
