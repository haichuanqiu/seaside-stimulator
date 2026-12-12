Shader "CoralBayNext/Lagoon Drifting Fronds"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        struct Input { float3 center:POSITION; float2 leaf:TEXCOORD0; float2 drift:TEXCOORD1; half4 color:COLOR; };
        struct Output { float4 pos:SV_POSITION; half3 tint:COLOR; float fog:TEXCOORD0; };
        Output Vert(Input v)
        {
            Output o;
            float3 p=TransformObjectToWorld(v.center);
            float t=_Time.y*.24*v.drift.y + v.drift.x;
            p += float3(.68*sin(t),.13*sin(1.3*t),.27*sin(t)+.19*cos(t));
            float yaw=v.drift.x + .62*sin(.8*t);
            float roll=.85*t+v.drift.x;
            float3 axis=float3(cos(yaw),.28*sin(t+v.leaf.x*5),sin(yaw));
            axis=normalize(axis);
            float3 side=normalize(cross(axis,float3(0,1,0)));
            float3 bladeWidth=side*cos(roll)+cross(side,axis)*sin(roll);
            o.pos=TransformWorldToHClip(p+axis*v.leaf.x+bladeWidth*v.leaf.y);
            o.tint=v.color.rgb*(.87+.13*abs(cos(roll)));
            o.fog=ComputeFogFactor(o.pos.z);
            return o;
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            half4 Frag(Output i):SV_Target { return half4(MixFog(i.tint,i.fog),1); }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            float Depth(Output i):SV_Target { return i.pos.z; }
            ENDHLSL
        }
    }
}
