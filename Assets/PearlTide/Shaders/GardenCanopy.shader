Shader "PearlTide/Garden Canopy"
{
    Properties
    {
        _MainTex ("Sprigs", 2D) = "white" {}
        _BarkMasks ("Bark (R: ridges, G: leaf scars, B: patches)", 2D) = "gray" {}
        _Breeze ("Breeze", Range(0,.2)) = .055
        _Transmission ("Leaf transmission", Range(0,1)) = .72
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" "SelectionOutline"="Off" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "IslandWind.hlsl"
        #pragma multi_compile_local_vertex _ _PEARL_GARDEN_FOLD
        #ifdef _PEARL_GARDEN_FOLD
        #include "GardenFold.hlsl"
        #endif
        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);
        TEXTURE2D(_BarkMasks);
        SAMPLER(sampler_BarkMasks);
        CBUFFER_START(UnityPerMaterial)
            float _Breeze;
            float _Transmission;
        CBUFFER_END
        float3 _LightDirection, _LightPosition;
        float4 _PearlTideDaylight;
        struct Attributes
        {
            #ifdef _PEARL_GARDEN_FOLD
            float4 foldPoint : TEXCOORD4;
            float4 foldNormal : TEXCOORD5;
            float4 foldTint : TEXCOORD6;
            float4 foldBounds : TEXCOORD7;
            #endif
            float3 position : POSITION;
            float3 normal : NORMAL;
            half4 color : COLOR;
            float3 uv : TEXCOORD0;
            float4 form : TEXCOORD2;
            float3 brushSite : TEXCOORD3;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Varyings
        {
            float4 clipPos : SV_POSITION;
            float3 world : TEXCOORD0;
            float3 uv : TEXCOORD1;
            half3 normal : TEXCOORD2;
            half3 pigment : TEXCOORD3;
            half openness : TEXCOORD4;
            UNITY_VERTEX_OUTPUT_STEREO
        };
        // Same contact history as LagoonMeadow, published once by IslandWalkPlayer.
        float4 _ShorePaths[48], _ShoreRegions[8];
        float _ShoreCount;
        void BrushFoliage(inout float3 world,float height)
        {
            [branch] if (height<=0 || _ShoreCount<.5) return;
            float2 force=0;
            float pressure=0;
            [loop] for(int k=0;k<(int)_ShoreCount;k++)
            {
                float2 delta=world.xz-_ShoreRegions[k].xy;
                [branch] if(dot(delta,delta)>=_ShoreRegions[k].z) continue;
                [unroll] for(int j=0;j<4;j++)
                {
                    float4 a=_ShorePaths[k*6+j], b=_ShorePaths[k*6+j+1];
                    float2 motion=a.xz-b.xz;
                    float speed2=dot(motion,motion);
                    float u=saturate(dot(a.xz-world.xz,motion)/(speed2+.0001));
                    float4 foot=lerp(a,b,u);
                    float2 away=world.xz-foot.xz;
                    float d2=dot(away,away);
                    float dy=world.y-foot.y;
                    float w=(1-smoothstep(.03,.53,d2))*foot.w*(1-smoothstep(0,4,j+u));
                    w*=smoothstep(-.18,.08,dy)*(1-smoothstep(1.18,1.79,dy));
                    force+=w*(away*rsqrt(.045+d2)+.54*motion*rsqrt(speed2+.035));
                    pressure+=w;
                }
            }
            float flex=smoothstep(.02,.62,height);
            world.xz+=.16*flex*force*rsqrt(dot(force,force)+1);
            world.y-=.065*flex*pressure/(pressure+1);
        }
        Varyings Vert(Attributes v)
        {
            UNITY_SETUP_INSTANCE_ID(v);
            Varyings o=(Varyings)0;
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            #ifdef _PEARL_GARDEN_FOLD
            float detail=GardenFold(v.foldBounds);
            UNITY_BRANCH if(detail>0)
            {
                v.position=lerp(v.position,v.foldPoint.xyz,detail);
                v.normal=lerp(v.normal,v.foldNormal.xyz,detail);
                v.uv.xy=lerp(v.uv.xy,float2(v.foldPoint.w,v.foldNormal.w),detail);
                v.color=lerp(v.color,v.foldTint,detail);
            }
            #endif
            // All passes use the same curved surface, including the shadow caster.
            float tip=saturate(v.uv.y*4-max(0,v.uv.z-1));
            float arch=4*tip*(1-tip);
            if(v.form.w>.5)
            {
                float s=v.uv.x*8-3; // local width coordinate of atlas tile 5
                float r=length(v.form.xyz);
                float3 radial=v.form.xyz/max(r,1e-5);
                float3 side=cross(v.normal,radial);
                float q=1-tip;
                float width=.052+.46*(1-q*q);
                float lift=.56*(1-q*q*q)-.13*tip*tip;
                float curl=.31*s+.23*s*s;
                float roll=width*curl*(1-.4*tip);
                v.position+=r*(side*(s*(width-.46)+.19*arch)+v.normal*(lift+roll));
                // Surface normal from the longitudinal and transverse slopes.
                float dzds=(.31+.46*s)*(1-.4*tip);
                float dydt=s*.92*q+.76*(1-2*tip);
                float dzdt=1.68*q*q-.26*tip+curl*(.92*q*(1-.4*tip)-.4*width);
                v.normal=normalize(v.normal-side*dzds-radial*(dzdt-dydt*dzds));
            }
            else
            {
                v.position+=v.form.xyz*arch;
            }
            o.world=TransformObjectToWorld(v.position);
            float4 wind=CoralWind(float2(.94,.34));
            float phase=dot(o.world.xz,wind.xy)*.74;
            float t=_Time.y*wind.w;
            float gust=.52+.35*sin(t*1.58-phase)+.13*sin(t*2.77-phase*.7);
            float bend=smoothstep(0,1.4,v.position.y);

            // Keep the hibiscus throat attached to the solid column (atlas tile 4).
            float flutter=(v.uv.z==2 && v.uv.x<.25) ? 0 : saturate(v.uv.z);
            float sway=gust*bend+.24*flutter*tip*sin(t*3.85-phase*2+v.position.y);
            o.world.xz+=wind.xy*(_Breeze*wind.z*sway);
            // Sample the wake once per shared card position. Wind and curvature
            // stay independent of contact, so the entire spray translates rigidly.
            [branch] if(v.form.w<0)
            {
                float3 site=TransformObjectToWorld(v.brushSite);
                float3 moved=site;
                BrushFoliage(moved,v.brushSite.y);
                o.world+=moved-site;
            }
            o.clipPos=TransformWorldToHClip(o.world);
            o.uv=float3(v.uv.xy,min(1,v.uv.z));
            o.normal=TransformObjectToWorldNormal(v.normal);
            o.pigment=v.color.rgb;
            o.openness=v.color.a;
            return o;
        }
        half3 Sprig(Varyings i)
        {
            if(i.uv.z<=0) return half3(1,1,1);
            half4 tex=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv.xy);

            clip(tex.a-.4h);
            return tex.rgb;
        }
        half4 Forward(Varyings i):SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            half3 color=Sprig(i)*i.pigment;
            half3 n=normalize(i.normal);
            #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                float4 sc=ComputeScreenPos(TransformWorldToHClip(i.world));
            #else
                float4 sc=TransformWorldToShadowCoord(i.world);
            #endif
            Light sun=GetMainLight(sc);
            half leaf=saturate(i.uv.z);
            bool wood=i.uv.z<0;
            if(wood)
            {
                half3 masks=SAMPLE_TEXTURE2D(_BarkMasks,sampler_BarkMasks,i.uv.xy).rgb;
                half grain=i.uv.z< -1.5 ? masks.r : masks.g;
                half patchTone=masks.b;
                color*=lerp(half3(.88,.84,.80),half3(1.07,1.08,1.09),patchTone)
                      *(.54h+.92h*grain);
            }
            half3 skyNormal=normalize(lerp(n,half3(0,1,0),.65h*leaf));
            half day=lerp(1,_PearlTideDaylight.x,saturate(_PearlTideDaylight.y));
            half3 sky=max(SampleSH(skyNormal),half3(.27,.30,.29)*day);
            half nl=dot(n,sun.direction);
            half diffuse=lerp(saturate(nl),.22h+.56h*saturate(.4h+.6h*nl)+.1h*saturate(-nl),leaf);
            if(wood) diffuse=.68h*saturate((nl+.25h)*.8h);
            half3 lit=color*(sky+diffuse*sun.color*sun.shadowAttenuation);
            // The shadow map treats all cutouts as opaque. Approximate diffuse light
            // scattered through several layers separately from the directly lit surface.
            half3 view=GetWorldSpaceNormalizeViewDir(i.world);
            half towardSun=saturate(-dot(view,sun.direction));
            half forwardScatter=lerp(.36h,1.0h,Pow4(towardSun));
            half back=smoothstep(-.25h,.85h,-nl);
            half underside=smoothstep(-.15h,.8h,-n.y);
            half daylight=day*saturate(sun.direction.y*2.5h);
            half3 incident=sun.color*daylight*sun.distanceAttenuation;
            half openness=lerp(.22h,.95h,i.openness);
            half through=lerp(openness,1.0h,sun.shadowAttenuation);
            half3 transmission=lerp(color,color.g*half3(.79h,1.0h,.20h),.36h*towardSun);
            lit+=transmission*incident*(_Transmission*leaf*through*
                (.65h*underside+back*forwardScatter));
            // Sand and grass bounce light onto the wood as well as the lower leaves.
            lit+=color*incident*(1-sun.shadowAttenuation)*lerp(.095h,.19h*underside,leaf);
            return half4(MixFog(lit,ComputeFogFactor(TransformWorldToHClip(i.world).z)),1);
        }
        Varyings Shadow(Attributes v)
        {
            Varyings o=Vert(v);
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 l=normalize(_LightPosition-o.world);
            #else
                float3 l=_LightDirection;
            #endif
            float3 n=dot(o.normal,l)<0?-o.normal:o.normal;
            o.clipPos=ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.world,n,l)));
            return o;
        }
        half4 Depth(Varyings i):SV_Target { Sprig(i); return 0; }
        half4 Normals(Varyings i):SV_Target
        {
            Sprig(i);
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
            Name "GardenForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Forward
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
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
            #pragma multi_compile_instancing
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
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Normals
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
    }
}
