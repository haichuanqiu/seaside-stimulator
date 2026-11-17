Shader "Coral Bay Next/Blended Island Sky"
{
    Properties
    {
        [NoScaleOffset] _SkyA ("First sky", Cube) = "grey" {}
        [NoScaleOffset] _SkyB ("Second sky", Cube) = "grey" {}
        [NoScaleOffset] _MorningTex ("Original morning sky", 2D) = "grey" {}
        _UseMorningA ("First sky is original", Float) = 0
        _UseMorningB ("Second sky is original", Float) = 0
        _Blend ("Blend", Range(0,1)) = 0
        _Exposure ("Exposure", Range(0,8)) = 1
        _Rotation ("Rotation", Range(0,360)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            samplerCUBE _SkyA, _SkyB;
            sampler2D _MorningTex;
            half4 _SkyA_HDR, _SkyB_HDR;
            half4 _MorningTex_HDR;
            float _UseMorningA, _UseMorningB;
            float _Blend, _Exposure, _Rotation;
            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 direction : TEXCOORD0; };
            v2f vert(appdata v)
            {
                v2f o;float angle=radians(_Rotation);float s,c;sincos(angle,s,c);
                float3 p=v.vertex.xyz;float3 rotated=float3(c*p.x-s*p.z,p.y,s*p.x+c*p.z);
                o.pos=UnityObjectToClipPos(float4(rotated,1));o.direction=p;return o;
            }
            half4 frag(v2f i) : SV_Target
            {
                half3 a=DecodeHDR(texCUBE(_SkyA,i.direction),_SkyA_HDR);
                half3 b=DecodeHDR(texCUBE(_SkyB,i.direction),_SkyB_HDR);
                float3 dir=normalize(i.direction);
                float2 uv=float2(.5,1)-float2(atan2(dir.z,dir.x),acos(clamp(dir.y,-1,1)))*float2(0.159154943,0.318309886);
                half3 morning=DecodeHDR(tex2D(_MorningTex,uv),_MorningTex_HDR);
                a=lerp(a,morning,saturate(_UseMorningA));b=lerp(b,morning,saturate(_UseMorningB));
                return half4(lerp(a,b,saturate(_Blend))*_Exposure,1);
            }
            ENDCG
        }
    }
    Fallback Off
}
