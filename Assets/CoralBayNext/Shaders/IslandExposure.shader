Shader "Hidden/CoralBay/IslandExposure"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        float4 _BayMeter;
        TEXTURE3D(_BayRoomLight);
        SAMPLER(sampler_BayRoomLight);
        float4 _BayRoomOrigin, _BayRoomScale;
        float Shelter(float3 world)
        {
            float3 uv=((world-_BayRoomOrigin.xyz)/max(.001,_BayRoomOrigin.w)+.5)*_BayRoomScale.xyz;
            if(_BayRoomScale.w<.5 || any(uv<=0) || any(uv>=1))return 0;
            float sky=SAMPLE_TEXTURE3D_LOD(_BayRoomLight,sampler_BayRoomLight,uv,0).a;
            return smoothstep(.515,.70,sky);
        }
        TEXTURE2D(_BayPreviousEV);
        TEXTURE2D(_BayCurrentEV);
        float Luma(float3 c){return dot(c,float3(.2126,.7152,.0722));}
        ENDHLSL
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Meter
            float Meter(Varyings i):SV_Target
            {
                // A single pixel integrates 81 samples. Limit glints and deep black outliers.
                float total=0,weight=0;
                [loop] for(int k=0;k<81;k++)
                {
                    float2 p=float2(k%9,k/9)-4;
                    float2 uv=float2(.5,.49)+p*float2(.094,.102);
                    float3 c=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv,0).rgb;
                    float w=exp2(-dot(p,p)*.175);
                    total+=w*log2(clamp(Luma(c),.009,.68));
                    weight+=w;
                }
                float target=clamp((log2(.115)-total/weight)*.58,-_BayMeter.y,_BayMeter.x);
                // The bright horizon often fills the center of an open pavilion.
                float shelter=Shelter(_WorldSpaceCameraPos);
                // A third-person camera can trail its subject across the eaves.
                float3 forward=-UNITY_MATRIX_V[2].xyz;
                float ahead=Shelter(_WorldSpaceCameraPos+forward*2.4);
                shelter=max(shelter,ahead*.86);
                target=max(target,shelter*_BayMeter.x*1.88-_BayMeter.y*(1-shelter));
                float old=_BayMeter.w>.5?0:LOAD_TEXTURE2D(_BayPreviousEV,uint2(0,0)).r;
                float delta=target-old;
                // Faster constriction when turning back to the sun.
                return old+delta*(1-exp2(-_BayMeter.z*(delta<0?5.2:1.65)))*smoothstep(.015,.09,abs(delta));
            }
            ENDHLSL
        }
        Pass
        {
            Name "Expose"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Expose
            #pragma multi_compile _ PEARL_WEB_LITE

            #if defined(PEARL_WEB_LITE)
            // Recover mid-contrast detail before the final upscale in the existing exposure pass.
            // Keep each channel inside the neighbourhood range to avoid halos along silhouettes.
            half3 RecoverDetail(float2 uv, half3 center)
            {
                float2 d = _BlitTexture_TexelSize.xy;
                half3 l = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv-float2(d.x,0),0).rgb;
                half3 r = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv+float2(d.x,0),0).rgb;
                half3 t = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv+float2(0,d.y),0).rgb;
                half3 b = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv-float2(0,d.y),0).rgb;
                half3 lo = min(center,min(min(l,r),min(t,b)));
                half3 hi = max(center,max(max(l,r),max(t,b)));
                half rangeY = Luma(hi-lo);
                half weight = 0.65h * smoothstep(0.003h,0.018h,rangeY) * (1.0h-smoothstep(0.22h,0.65h,rangeY));
                return clamp(center + weight*(center-(l+r+t+b)*0.25h),lo,hi);
            }
            #endif
            half4 Expose(Varyings i):SV_Target
            {
                half4 c=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,i.texcoord,0);
                #if defined(PEARL_WEB_LITE)
                c.rgb=RecoverDetail(i.texcoord,c.rgb);
                #endif
                float ev=LOAD_TEXTURE2D(_BayCurrentEV,uint2(0,0)).r;
                // Ease the gain out of bright water and sky without flattening shadows.
                float gain=exp2(ev);
                float l=max(0,Luma(c.rgb));
                float shoulder=1+max(0,gain-1)*l*(3.2+12*l);
                // Keep the toe narrow so shaded wood responds to exposure without lifting black.
                float darkWeight=lerp(1,.45+.55*smoothstep(.0005,.012,l),saturate(ev));
                c.rgb*=1+darkWeight*(gain-1)/shoulder;
                return c;
            }
            ENDHLSL
        }
    }
}
