Shader "PearlTide/Resort/Stylized Timber"
{
    Properties
    {
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        _DeckSeams("Flat deck seams", Range(0,1)) = 0
        _Smoothness("Smoothness", Range(0,1)) = 0.24
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

// 主光源阴影
#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN

// 额外光源（关键）
#pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS

// 额外光源阴影
#pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION

// 软阴影
#pragma multi_compile_fragment _ _SHADOWS_SOFT

// Forward+（如果项目使用）
#pragma multi_compile _ _FORWARD_PLUS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "RoomLight.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Smoothness;
                half _DeckSeams;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 plank : TEXCOORD1;
                float3 boardUV : TEXCOORD2;
                half3 normalWS : TEXCOORD3;
                half fog : TEXCOORD4;
                float2 deckXZ : TEXCOORD5;
            };

            Varyings Vert(float4 positionOS : POSITION, float3 normalOS : NORMAL, float2 plank : TEXCOORD3, float3 boardUV : TEXCOORD0, float4 trim : COLOR)
            {
                Varyings o = (Varyings)0;
                o.positionWS = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(normalOS);
                o.plank = plank;
                o.boardUV = boardUV;
                if(trim.a<0) o.boardUV=float3(trim.xy,-trim.z);
                o.deckXZ = positionOS.xz * float2(length(TransformObjectToWorldDir(float3(1,0,0), false)),
                    length(TransformObjectToWorldDir(float3(0,0,1), false)));
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float TimberHash(float2 p)
            {
                float3 h = frac(p.xyx * float3(.1031,.1030,.0973));
                h += dot(h, h.yzx + 33.33);
                return frac((h.x + h.y) * h.z);
            }

            float TimberGrain(float2 metres, float seed, float acrossPixel)
            {
                float along = metres.x + seed;
                float crossGrain = metres.y + .006*sin(along*3.1) + .009*sin(along*1.7 + metres.y*9);
                float bands = crossGrain*132 + seed;
                float fine = sin(bands*2.71 + .8*sin(bands*.67));
                float broad=sin(crossGrain*32+seed+1.4*sin(along*1.6+seed));
                return .047*broad*saturate(1-acrossPixel*8)
                    + .045*sin(bands)*saturate(1-acrossPixel*40)
                    + .023*fine*saturate(1-acrossPixel*100);
            }

            half4 LitTimber(Varyings i, half3 albedo);

            half4 Frag(Varyings i) : SV_Target
            {
                // Use the deck's lighting under the canopy. Keep the slat spacing
                // in slope metres so adjacent roof facets meet on the same row.
                if(i.boardUV.z<-.5)
                {
                    float2 uv=i.boardUV.xy;
                    float role=-i.boardUV.z;
                    float row=uv.y/.155;
                    float pixel=max(fwidth(uv.y),.0001);
                    float joint=abs(frac(row+.5)-.5)*.155;
                    float groove=(1-smoothstep(.001,.004+pixel,joint))*saturate(.012/pixel);
                    float grain=TimberGrain(uv,5,pixel);
                    float3 honey=float3(.48,.274,.133);
                    float3 teak=float3(.235,.096,.042);
                    float3 tint=role<1.5 ? honey*(.92+.16*TimberHash(float2(floor(row),11)))*(1-.44*groove)
                        : teak*(role<2.5?1.22:role<3.5?1:.74);
                    if(role<1.5)
                        tint*=lerp(.62,1,smoothstep(.18,.44,uv.y));
                    if(role>3.5)
                    {
                        // Recessed shadow line and a slim eased lower arris.
                        float bevel=smoothstep(.91,.99,uv.y);
                        tint*=.76+.38*uv.y+.40*bevel-.25*(1-smoothstep(.012,.047,abs(uv.y-.72)));
                    }
                    return LitTimber(i,tint*(1+grain));
                }
                float edge = min(i.plank.x, 1.0 - i.plank.x);
                float aa = max(.001, fwidth(i.plank.x));
                half seam = i.plank.y * (1-smoothstep(.006,.023+aa,edge)) * .58 * saturate(.025/aa);
                float timber = 1;
                float2 footprint = max(fwidth(i.deckXZ), .0001);
                float boardPixel = fwidth(i.boardUV.y);
                if (_DeckSeams > .5 && normalize(i.normalWS).y > .8)
                {
                    float rowPhase = i.deckXZ.x / .245;
                    float row = floor(rowPhase);
                    float along = i.deckXZ.y + 3.2*TimberHash(float2(row,13));
                    float bay = floor(along / 2.8);
                    float joint = (bay + .12 + .76*TimberHash(float2(row,bay))) * 2.8;
                    float piece = bay + step(joint,along);
                    float seed = TimberHash(float2(row,piece));
                    float fromSide = min(frac(rowPhase), 1-frac(rowPhase)) * .245;
                    float fromEnd = abs(along-joint);
                    float2 distanceToSeam = float2(fromSide,fromEnd);
                    float2 seamMask = (1-smoothstep(.001,.004 + footprint*.5,distanceToSeam))
                        * saturate(.008/footprint);
                    seam = .50*max(seamMask.x,seamMask.y);
                    timber += (seed-.5)*.28 + TimberGrain(float2(along,i.deckXZ.x),seed*90,footprint.x);
                }
                else if (i.boardUV.z >= 1)
                {
                    timber += TimberGrain(i.boardUV.xy,i.boardUV.z,boardPixel);
                }
                return LitTimber(i,_BaseColor.rgb * timber * (1.0h - seam));
            }

            half4 LitTimber(Varyings i, half3 albedo)
            {
                InputData input = (InputData)0;
                input.positionWS = i.positionWS;
                input.normalWS = normalize(i.normalWS);
                input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    input.shadowCoord = ComputeScreenPos(TransformWorldToHClip(i.positionWS));
                #else
                    input.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                #endif
                input.bakedGI = SampleSH(input.normalWS);
                input.bakedGI = RoomIndirect(input.positionWS,input.normalWS,input.bakedGI);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                input.shadowMask = half4(1,1,1,1);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.smoothness = min(.32h,_Smoothness*.82h);
                surface.occlusion = 1;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    // Reuse the renderer's contact mask. Weight only indirect light,
                    // so a sunlit board still reads as a single plane.
                    half contact = GetScreenSpaceAmbientOcclusion(input.normalizedScreenSpaceUV).indirectAmbientOcclusion;
                    surface.occlusion = contact * lerp(1,contact,saturate(input.normalWS.y)*.75h);
                #endif
                surface.alpha = 1;
                half4 color = UniversalFragmentPBR(input, surface);
                color.rgb = MixFog(color.rgb, i.fog);
                return color;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
