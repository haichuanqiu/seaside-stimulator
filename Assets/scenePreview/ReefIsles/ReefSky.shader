Shader "Seaside/Reef Isles/Coastal sky"
{
    Properties
    {
        _SunDirection("Direction to the sun", Vector)=(1,.1,0,0)
        _Exposure("Exposure", Float)=1
        _Storm("Squall cover", Range(0,1))=0
        _Rose("Rose coast", Range(0,1))=1
        _CloudVolume("Cumulus volume",3D)=""{}
        _CloudSheets("Cloud banks",2D)="gray"{}
        _CloudSheetAmount("Cloud layers",Float)=1
        _CloudSpeed("Wind",Float)=12
        _CloudCoverage("Coverage",Float)=.48
        _CloudLifeSeconds("Cloud cycle",Float)=120
        _CloudWind("Wind direction",Vector)=(.65,.76,0,0)
        _IslandCloudClock("Island time",Vector)=(0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Assets/CoralBayNext/Shaders/IslandCumulus.cginc"
            float4 _SunDirection;float _Storm,_Rose,_Exposure;
            struct V { float4 pos:SV_POSITION;float3 dir:TEXCOORD0; };
            V vert(float4 p:POSITION){V o;o.pos=UnityObjectToClipPos(p);o.dir=p.xyz;return o;}
            float4 frag(V i):SV_Target
            {
                float3 v=normalize(i.dir),s=normalize(_SunDirection.xyz);
                float day=smoothstep(-.16,.13,s.y), altitude=saturate(v.y);
                float dusk=(1-smoothstep(.08,.48,abs(s.y)))*day*_Rose;
                float morning=smoothstep(-.25,.25,s.x);
                float3 horizon=lerp(float3(.43,.13,.60),float3(1,.48,.62),morning);
                float3 upper=lerp(float3(.19,.075,.40),float3(.64,.28,.49),morning);
                float3 clear=lerp(float3(.43,.75,.83),float3(.06,.34,.64),pow(altitude,.55));
                float3 sky=lerp(float3(.009,.019,.059),lerp(clear,lerp(horizon,upper,altitude),dusk),day);
                sky+=float3(1,.65,.38)*smoothstep(.9996,.99994,dot(v,s))*day;
                float3 clouds=RenderIslandClouds(sky,v,s,-s);
                clouds=lerp(clouds,clouds*lerp(float3(.82,.48,1.13),float3(1.25,.69,.82),morning),dusk*.80);
                float grey=dot(clouds,float3(.25,.62,.13));
                clouds=lerp(clouds,(.06+.48*grey)*float3(.43,.54,.65),_Storm);
                return float4(clouds*_Exposure,1);
            }
            ENDCG
        }
    }
}