Shader "Seaside/Storm Island/Sea funnel"
{
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent"}
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
            V vert(float3 p:POSITION,float2 uv:TEXCOORD0){V o;float h=saturate(p.y/64);
                p.xz+=float2(sin(h*4+_Time.y*.29),cos(h*5+_Time.y*.23))*h*4;
                o.pos=TransformObjectToHClip(p);o.uv=uv;return o;}
            half4 frag(V i):SV_Target {float t=_Time.y;float ang=6.28318*i.uv.x,h=i.uv.y;
                float wind=.5+.5*sin(ang*6+h*22+t*2.6+1.6*sin(ang*2-h*8+t*.9));
                float rim=smoothstep(0,.08,h)*(1-smoothstep(.78,1,h));
                return half4(lerp(half3(.08,.12,.16),half3(.40,.52,.56),wind),rim*(.12+.34*wind));}
            ENDHLSL
        }
    }
}