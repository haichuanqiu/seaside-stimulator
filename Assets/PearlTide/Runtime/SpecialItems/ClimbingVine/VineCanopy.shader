Shader "PearlTide/Bougainvillea"
{
    Properties
    {
        [HideInInspector] _VineMorph ("Petal detail", Float) = 0
        [HideInInspector] _VineDistanceFade ("Distant canopy", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "SelectionOutline"="Off" }
        Cull Off
        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Assets/PearlTide/Shaders/IslandWind.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float _VineMorph;
            float _VineDistanceFade;
            float _StrokeActive;
        CBUFFER_END
        TEXTURE2D(_VinePose);
        float4 _PearlTideDaylight;
        float3 _LightDirection, _LightPosition;
        struct Attributes
        {
            float3 position : POSITION;
            float3 normal : NORMAL;
            half4 pigment : COLOR;
            float4 blade : TEXCOORD0;
            float4 collapse : TEXCOORD1;
            half4 endNormal : TEXCOORD2;
            half4 endColor : TEXCOORD3;
        };
        struct Varyings
        {
            float4 pos : SV_POSITION;
            half3 normal : TEXCOORD0;
            float3 world : TEXCOORD1;
            half4 color : COLOR;
            float fog : TEXCOORD2;
            half3 blade : TEXCOORD3;
            half2 facet : TEXCOORD4;
        };

        // Merge before wind so coincident points stay coincident in every
        // pass. Shading, flutter and veins follow the surviving rib as well.
        void FoldPetal(inout Attributes v)
        {
            if(v.blade.w!=2 || v.collapse.w==0)return;
            uint axis=(uint)abs(v.collapse.w);
            float target=frac(abs(v.collapse.w));
            float weight=target==0?0:saturate(_VineMorph-(v.collapse.w<0?0:1));
            v.position=lerp(v.position,v.collapse.xyz,weight);
            // Folding rounded shoulders into a diamond loses projected area.
            // Widen only the surviving margins, never the root or tip.
            uint span=(uint)abs(v.blade.x);
            v.blade.x=sign(v.blade.x);
            float3 lateral=(float3(span&127u,(span>>7)&127u,(span>>14)&127u)-63)*.002;
            uint initialLevel=span>>21;
            float correction=.066*saturate(_VineMorph)*(initialLevel==0u)+
                             .225*saturate(_VineMorph-1)*(initialLevel<2u);
            v.position+=lateral*(v.blade.x*correction);
            float t=lerp(v.blade.y,target,weight);
            // Approximate the derivative of the arched midrib at the
            // morphed position, so even the coarsest flower catches light.
            float3 dir=(float3(axis&127u,(axis>>7)&127u,(axis>>14)&127u)-63)/63;
            float slope=lerp(.48,.66,axis>>21)*(1-2*t)-.258*t*t;
            v.normal=normalize(v.normal-dir*(.95*slope));
            v.blade.y=t;
            v.blade.z*=.68+.32*t;
            v.pigment.rgb=lerp(half3(.49h,.024h,.237h),v.pigment.rgb,smoothstep(0,.46,t));
            v.pigment.rgb=lerp(v.pigment.rgb,half3(1,.778h,.75h),.20h*smoothstep(.57,1,t));
        }
        void FoldFloret(inout Attributes v)
        {
            if(v.blade.w!=3)return;
            if(v.collapse.w==-1)
                v.position=lerp(v.position,v.collapse.xyz,saturate(_VineMorph));
            float t=saturate(_VineMorph-1);
            if(v.collapse.w==-2)
            {
                v.position=lerp(v.position,v.collapse.xyz,t);
                v.blade.z=lerp(v.blade.z,0,t);
            }
            else
            {
                // Retire the tiny ivory points with the petal ribs. Waiting
                // for the whole canopy to merge leaves isolated white sparks.
                v.position=lerp(v.position,v.collapse.xyz,t);
                v.blade.y=lerp(v.blade.y,1,t);
                v.pigment=lerp(v.pigment,v.endColor,t);
                v.normal=lerp(v.normal,v.endNormal.xyz*2-1,t);
            }
        }
        // All passes use the same deformed positions. The woody scaffold
        // stays rigid. Each blade carries its own safe travel in metres.
        float3 Breeze(inout Attributes v)
        {
            uint slot=(uint)v.blade.w>>2;
            v.blade.w-=4*slot;
            if(_VineDistanceFade<1)
            {
                FoldPetal(v);
                FoldFloret(v);
            }
            // All surviving vertices reach the exact same triangle before
            // the index switch. Apply the brush pose and wind only afterwards.
            UNITY_BRANCH if(_VineDistanceFade>0 && v.endNormal.a>0)
            {
                float f=_VineDistanceFade;
                v.position=lerp(v.position,v.collapse.xyz,f);
                float3 n=lerp(v.normal,v.endNormal.xyz*2-1,f);
                v.normal=dot(n,n)>.0001?normalize(n):v.normal;
                v.pigment=lerp(v.pigment,v.endColor,f);
                v.blade.xy=lerp(v.blade.xy,float2(.55,.64),f);
                v.blade.z*=1-f;
            }
            UNITY_BRANCH if(_StrokeActive>0 && slot!=0)
            {
                float4 pose=LOAD_TEXTURE2D(_VinePose,uint2(slot&63u,slot>>6));
                v.position=v.position*pose.w+pose.xyz;
                v.blade.z*=saturate(pose.w);
            }
            float3 p=TransformObjectToWorld(v.position);
            float4 wind=CoralWind(float2(.94,.34));
            float t=_Time.y*wind.w;
            float wave=dot(p.xz,wind.xy)*.73+p.y*.43;
            float gust=.62*sin(1.48*t-wave)+.19*sin(2.32*t-wave*1.65);
            float flutter=sin(4.4*t+dot(p,float3(7.3,5.8,-6.1)));
            float scale=length(TransformObjectToWorldDir(float3(0,1,0),false));
            float amp=v.blade.z*min(1.0,max(0,wind.z))*scale;
            p.xz+=wind.xy*(gust+.13*flutter)*amp;
            p.y+=amp*(.14*gust+.18*flutter);
            return p;
        }
        Varyings Vert(Attributes v)
        {
            Varyings o;
            // Negative blade.y is reserved for the ribbed Monstera mesh and
            // the closed, waxy corolla of Mucuna. Their veins are modelled.
            bool modelled=v.blade.y<-.5;
            if(modelled)v.blade.y=-1-v.blade.y;
            o.world=Breeze(v);
            o.pos=TransformWorldToHClip(o.world);
            o.normal=TransformObjectToWorldNormal(v.normal);
            o.color=v.pigment;
            #ifndef UNITY_COLORSPACE_GAMMA
                o.color.rgb=SRGBToLinear(o.color.rgb);
            #endif
            o.blade=v.blade.xyw;
            if(modelled)o.blade.x+=4.h;
            uint uv=(uint)max(0,round(v.endNormal.a*255)-1);
            o.facet=half2(uv&15u,uv>>4)*(1.h/12.h);
            o.fog=ComputeFogFactor(o.pos.z);
            return o;
        }
        half4 Frag(Varyings i):SV_Target
        {
            // Normals face out from the spray on both sides of a paper-thin
            // bract, keeping the volume continuous when orbiting the plant.
            half3 n=normalize(i.normal);
            half3 view=GetWorldSpaceNormalizeViewDir(i.world);
            #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                float4 coord=ComputeScreenPos(TransformWorldToHClip(i.world));
            #else
                float4 coord=TransformWorldToShadowCoord(i.world);
            #endif
            Light sun=GetMainLight(coord);
            half day=lerp(1.h,_PearlTideDaylight.x,saturate(_PearlTideDaylight.y));
            half kind=i.blade.z;
            half leaf=1.h-saturate(abs(kind-1.h));
            half flower=1.h-saturate(abs(kind-2.h));
            half paper=flower+leaf;
            half modelled=step(2.h,i.blade.x);
            i.blade.x-=modelled*4.h;
            half tip=saturate(i.blade.y);
            half x=abs(i.blade.x);
            // The central vein carries the tube. Side veins curve out from it
            // and fade with screen footprint instead of becoming a stripe.
            half vein=0, ribLight=0, distant=0;
            UNITY_BRANCH if(_VineDistanceFade<1)
            {
                half dx=max(.001h,fwidth(i.blade.x));
                half ridge=1.h-smoothstep(.008h,.029h+dx,x);
                half t=tip-x*(.145h+.26h*tip-.074h*x)+i.blade.x*(.036h+.064h*tip);
                half rib=t*(4.75h+1.25h*t);
                half fade=(1.h-_VineDistanceFade)*(1.h-smoothstep(.12h,.42h,fwidth(rib)));
                half branch=abs(frac(rib)-.5h);
                half sideVein=1.h-smoothstep(.014h,.05h+fwidth(rib)*.5h,branch);
                vein=fade*saturate(ridge+.57h*sideVein*(1.h-.61h*x))*smoothstep(.04h,.22h,tip)*(1.h-tip*tip);
                ribLight=fade*(branch-.25h)*.25h;
            }
            vein*=1.h-modelled;
            ribLight*=1.h-modelled;
            half3 pigment=i.color.rgb*lerp(1.h,lerp(.69h,1.14h,tip),paper);
            // Preserve the three bracts inside the merged triangle. The
            // interpolated coordinates agree before and after reindexing.
            UNITY_BRANCH if(_VineDistanceFade>0)
            {
                half third=1.h-i.facet.x-i.facet.y;
                half peak=max(third,max(i.facet.x,i.facet.y));
                half valley=min(third,min(i.facet.x,i.facet.y));
                half radius=peak-valley;
                // The steepest barycentric gradient measures the narrowest
                // screen dimension, including a leaf seen edge-on. Replace
                // unresolved variation by its area mean at four pixels.
                half footprint=max(fwidth(third),max(fwidth(i.facet.x),fwidth(i.facet.y)));
                half fine=1.h-smoothstep(.08h,.25h,footprint);
                distant=(1.h-fine)*_VineDistanceFade*paper;
                half centre=(1.h-smoothstep(.025h,.16h,radius))*
                            (1.h-smoothstep(.035h,.12h,footprint));
                peak=lerp(11.h/18.h,peak,fine);
                third=lerp(1.h/3.h,third,fine);
                half3 rose=pigment*(.405h+.93h*peak)+half3(.031h,.008h,.017h)*peak;
                // A single face loses the pale rims and aligns its normals.
                // Carry their tint through the fold without amplifying red.
                rose*=lerp(half3(1.08h,1.53h,1.25h),half3(.90h,1.05h,1.h),_VineDistanceFade);
                rose=lerp(rose,half3(.94h,.76h,.48h),centre);
                pigment=lerp(pigment,rose,_VineDistanceFade*flower);
                pigment*=1.h+leaf*_VineDistanceFade*(third*.47h-.26h);
            }
            half under=step(dot(n,view),0.h)*paper;
            half3 facing=n*(1.h-2.h*under);
            half nl=dot(facing,sun.direction);
            half lit=sun.shadowAttenuation;
            half exposure=lerp(1.h,i.color.a,flower);
            half3 sky=max(SampleSH(n),half3(.23h,.245h,.31h)*day)*(.70h+.26h*n.y);
            half diffuse=saturate((nl+.3h)*.8h);
            half3 direct=sun.color*(.08h+.92h*diffuse)*lit;
            // Ivory mouths catch a little diffuse light through their rims.
            half mouth=saturate(kind-2.h)*tip;
            half3 color=pigment*(sky+direct+mouth*sun.color*lit*.18h)*exposure;
            color*=1.h+under*leaf*.14h;
            color+=vein*(leaf*half3(.10h,.135h,.026h)+flower*half3(.13h,.019h,.065h))*(sky+direct);
            // Only incident light on the far side of this sheet passes through.
            // The papery bracts transmit more than the thicker waxy foliage.
            half opposition=saturate(-dot(view,sun.direction));
            half back=saturate(-nl);
            half transmission=back*(.64h+.64h*opposition*opposition)*lit*exposure;
            half thin=(.30h+.48h*tip+.22h*x)*(1.h-.85h*vein);
            // A broad waxy highlight follows the folded surface, without
            // drawing bougainvillea's vein pattern across the keel.
            UNITY_BRANCH if(modelled>0)
            {
                half h=saturate(dot(facing,SafeNormalize(view+sun.direction)));
                half glint=h*h;
                glint*=glint;
                glint*=glint;
                glint*=glint;
                color+=sun.color*(lit*glint*saturate(nl)*(.059h+.065h*leaf)*
                    (1.h-_VineDistanceFade)*(1.h-.65h*under));
                color+=pigment*sky*(.26h+.12h*flower);
                thin*=.49h;
            }
            half3 transmitted=flower*(pigment*half3(1.12h,.82h,1.12h)+half3(.24h,.023h,.069h))
                             +leaf*(pigment*half3(.58h,.87h,.31h)+half3(.067h,.075h,.008h));
            // The folded paper between adjacent ribs is not uniformly thin.
            color+=sun.color*transmitted*transmission*thin*(1.h+flower*ribLight);
            half rim=1.h-saturate(abs(dot(n,view)));
            color+=sun.color*lit*lerp(rim*rim,.16h,distant)*thin*(flower*half3(.064h,.009h,.027h)+leaf*half3(.021h,.034h,.011h));
            return half4(MixFog(color,i.fog),1);
        }
        float4 Shadow(Attributes v):SV_POSITION
        {
            float3 world=Breeze(v);
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 dir=normalize(_LightPosition-world);
            #else
                float3 dir=_LightDirection;
            #endif
            float3 n=TransformObjectToWorldNormal(v.normal);
            return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world,dot(n,dir)<0?-n:n,dir)));
        }
        half4 Depth():SV_Target { return 0; }
        half4 Normals(Varyings i):SV_Target
        {
            half3 n=normalize(i.normal);
            #if defined(_GBUFFER_NORMALS_OCT)
                return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n)*.5+.5)),0);
            #else
                return half4(n,0);
            #endif
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Shadow
            #pragma fragment Depth
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Normals
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
    }
}
