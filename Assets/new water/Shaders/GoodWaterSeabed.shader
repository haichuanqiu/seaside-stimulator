
Shader "GoodWater/Sandy Seabed"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1,1,1,1)

        _VertexColorStrength("Vertex Color Strength", Range(0,1)) = 1
        _SandColor("Beach and seabed sand color", Color) = (0.83,0.81,0.74,1)
        _SeaLevel("Sea level", Float) = 0
        _BeachColor("Exposed beach sand color", Color) = (0.89,0.82,0.71,1)
        _WetSandTint("Wet sand multiplier (linear RGB)", Vector) = (0.66,0.59,0.56,1)
        _FilmReflection("Water film reflection", Range(0,1)) = 0.76
        [Normal][NoScaleOffset] _FootprintNormal("Footprint normal atlas (+X, +Z)", 2D) = "bump" {}
        _FootprintRegion("Footprint centre XZ, size XZ (metres)", Vector) = (0,0,0,0)
        _FootprintStrength("Footprint normal strength", Range(0,2)) = 1

        _Metallic("Metallic", Range(0,1)) = 0
        _Smoothness("Smoothness", Range(0,1)) = 0.15
        _Brightness("Brightness", Range(0.2,2)) = 1

        [ToggleOff(_RECEIVE_SHADOWS_OFF)]
        _ReceiveShadows("Receive Shadows", Float) = 1

        [ToggleOff(_SPECULARHIGHLIGHTS_OFF)]
        _SpecularHighlights("Specular Highlights", Float) = 1

        [ToggleOff(_ENVIRONMENTREFLECTIONS_OFF)]
        _EnvironmentReflections("Environment Reflections", Float) = 1
    }

    HLSLINCLUDE

    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    #include "GoodWaterFoamFilm.hlsl"

    TEXTURE2D(_ShoreHistory); SAMPLER(sampler_ShoreHistory);
    TEXTURE2D(_LocalFoam); SAMPLER(sampler_LocalFoam);
    TEXTURE2D(_PriorIslandFoam);
    TEXTURE2D(_PriorDetailFoam);
    float4 _LocalFoamWindow, _PriorDetailWindow;
    float _IslandFoamBlend, _DetailFoamBlend;
    TEXTURE2D(_SandMoisture); SAMPLER(sampler_SandMoisture);
    float4 _SandMoisture_TexelSize;
    TEXTURE2D(_StepNormals); SAMPLER(sampler_StepNormals);
    float _HasStepNormals, _FootprintTime, _FootprintLifetime;
    TEXTURE2D(_FootprintNormal); SAMPLER(sampler_FootprintNormal);
    TEXTURE2D(_WaterPanorama); SAMPLER(sampler_WaterPanorama);
    TEXTURECUBE(_DayNightSky); SAMPLER(sampler_DayNightSky);
    float _HasDayNightSky;
    float4 _WaterSkyTint, _WaterSkyRotation;
    float _HasWaterPanorama, _HasSandHistory;
    float4 _ShoreRegion;
    float _StrandStrength, _StrandWidth;
    TEXTURE2D(_BaseMap);
    SAMPLER(sampler_BaseMap);

    CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _BaseColor;
        half _VertexColorStrength;
        half4 _SandColor, _BeachColor;
        float _SeaLevel;
        float4 _FootprintRegion, _WetSandTint;
        half _FootprintStrength, _FilmReflection;
        half _Metallic;
        half _Smoothness;
        half _Brightness;
        half _ReceiveShadows;
        half _SpecularHighlights;
        half _EnvironmentReflections;
    CBUFFER_END

    float SandHash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7))) * 43758.5453); }
    // Four bilinear reads reconstruct a cubic B-spline over 4x4 history texels.
    // Only the display is filtered; wet stamps and drying keep their original history.
    float2 SandMoistureAt(float2 uv,float3 world)
    {
        float3 toEye=world-_WorldSpaceCameraPos;
        if (dot(toEye,toEye)>900)
            return SAMPLE_TEXTURE2D_LOD(_SandMoisture,sampler_SandMoisture,uv,0).rg;
        float2 pixel=uv*_SandMoisture_TexelSize.zw-.5;
        float2 base=floor(pixel), f=frac(pixel), u=1-f;
        float2 w0=u*u*u/6, w3=f*f*f/6, w1=(4-6*f*f+3*f*f*f)/6;
        float2 g=w0+w1;
        float2 lo=(base-.5+w1/g)*_SandMoisture_TexelSize.xy;
        float2 hi=(base+1.5+w3/(1-g))*_SandMoisture_TexelSize.xy;
        float2 a=lerp(SAMPLE_TEXTURE2D_LOD(_SandMoisture,sampler_SandMoisture,float2(hi.x,lo.y),0).rg,
                      SAMPLE_TEXTURE2D_LOD(_SandMoisture,sampler_SandMoisture,lo,0).rg,g.x);
        float2 b=lerp(SAMPLE_TEXTURE2D_LOD(_SandMoisture,sampler_SandMoisture,hi,0).rg,
                      SAMPLE_TEXTURE2D_LOD(_SandMoisture,sampler_SandMoisture,float2(lo.x,hi.y),0).rg,g.x);
        return lerp(b,a,g.y);
    }
    float SandNoise(float2 p)
    {
        float2 cell=floor(p),f=frac(p); f=f*f*(3-2*f);
        float n=lerp(lerp(SandHash(cell),SandHash(cell+float2(1,0)),f.x),
                     lerp(SandHash(cell+float2(0,1)),SandHash(cell+1),f.x),f.y);
        float footprint=max(length(ddx(p)),length(ddy(p)));
        return lerp(n,0.5,smoothstep(0.2,1,footprint));
    }

    float4 _WetStamp;
    struct StampPoint { float4 clip : SV_POSITION; float2 brush : TEXCOORD0; };
    StampPoint StampVert(uint id : SV_VertexID)
    {
        const float2 corners[6] = {float2(-1,-1),float2(1,-1),float2(1,1),
            float2(-1,-1),float2(1,1),float2(-1,1)};
        StampPoint o;
        o.brush = corners[id];
        float2 xy = 2*(_WetStamp.xy + o.brush*_WetStamp.z)-1;
        #if UNITY_UV_STARTS_AT_TOP
            xy.y = -xy.y;
        #endif
        o.clip = float4(xy,0.5,1);
        return o;
    }

    // Tangent X points along island X, bitangent towards +Z on the beach.
    half3 SandSurfaceNormal(half3 n, float2 worldXZ)
    {
        bool authored = all(_FootprintRegion.zw > 0);
        if (_FootprintStrength <= 0 || (!authored && _HasStepNormals < 0.5)) return n;
        half2 slope = 0;
        if (_HasStepNormals > 0.5)
        {
            float2 uv = (worldXZ - _ShoreRegion.xy + float2(64,32)) / 128;
            if (all(uv >= 0) && all(uv <= 1))
            {
                float2 pixel=uv*2048-.5;
                int2 cell=int2(floor(pixel));
                float2 blend=frac(pixel);
                // Fade each texel before filtering so empty or older neighbours
                // never change a new footprint's timestamp.
                [unroll] for (int y=0;y<2;y++)
                [unroll] for (int x=0;x<2;x++)
                {
                    float3 stamp=LOAD_TEXTURE2D(_StepNormals,clamp(cell+int2(x,y),0,2047)).rgb;
                    float life=1-smoothstep(0,_FootprintLifetime,max(0,_FootprintTime-stamp.b));
                    slope+=stamp.rg*life*(x ? blend.x : 1-blend.x)*(y ? blend.y : 1-blend.y);
                }
            }
        }
        if (authored)
        {
            float2 uv = (worldXZ - _FootprintRegion.xy) / _FootprintRegion.zw + 0.5;
            if (all(uv > 0) && all(uv < 1))
            {
                half3 detail = UnpackNormal(SAMPLE_TEXTURE2D(_FootprintNormal,sampler_FootprintNormal,uv));
                slope += detail.xy / max(0.05,detail.z);
            }
        }
        half3 tangent = SafeNormalize(half3(1,0,0) - n * n.x);
        slope *= _FootprintStrength;
        return normalize(n + tangent * slope.x + cross(tangent,n) * slope.y);
    }

    half3 FilmSky(float3 ray, float film)
    {
        half3 sky;
        if (_HasDayNightSky > 0.5)
        {
            sky = SAMPLE_TEXTURECUBE_LOD(_DayNightSky,sampler_DayNightSky,ray,lerp(3,1.5,film)).rgb;
        }
        else if (_HasWaterPanorama > 0.5)
        {
            float2 cs = _WaterSkyRotation.xy;
            float2 xz = float2(dot(ray.xz,cs), dot(ray.xz,float2(-cs.y,cs.x)));
            if (dot(xz,xz) < 1e-10) xz = float2(1,0);
            float2 uv = float2(0.5-atan2(xz.y,xz.x)/TWO_PI,0.5+asin(clamp(ray.y,-1,1))/PI);
            sky = SAMPLE_TEXTURE2D_LOD(_WaterPanorama,sampler_WaterPanorama,uv,lerp(5,3,film)).rgb * _WaterSkyTint.rgb;
        }
        else
        {
            sky = GlossyEnvironmentReflection(ray, lerp(0.38,0.18,film), 1);
        }
        return sky;
    }

    ENDHLSL

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        LOD 300

        // ============================================
        // Forward Lit
        // ============================================

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM

            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #pragma shader_feature_local_fragment _RECEIVE_SHADOWS_OFF
            #pragma shader_feature_local_fragment _SPECULARHIGHLIGHTS_OFF
            #pragma shader_feature_local_fragment _ENVIRONMENTREFLECTIONS_OFF

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS

            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP

            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK

            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 lightmapUV : TEXCOORD1;
                half4 color : COLOR;

                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 color : COLOR;
                half fogFactor : TEXCOORD3;
                half3 vertexLighting : TEXCOORD4;

                DECLARE_LIGHTMAP_OR_SH(
                    lightmapUV,
                    vertexSH,
                    5
                );

                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;

                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs positionInputs =
                    GetVertexPositionInputs(input.positionOS.xyz);

                VertexNormalInputs normalInputs =
                    GetVertexNormalInputs(input.normalOS);

                output.positionCS = positionInputs.positionCS;
                output.positionWS = positionInputs.positionWS;
                output.normalWS = NormalizeNormalPerVertex(normalInputs.normalWS);

                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.color = input.color;

                output.fogFactor =
                    ComputeFogFactor(positionInputs.positionCS.z);

                output.vertexLighting =
                    VertexLighting(positionInputs.positionWS, output.normalWS);

                OUTPUT_LIGHTMAP_UV(
                    input.lightmapUV,
                    unity_LightmapST,
                    output.lightmapUV
                );

                OUTPUT_SH(output.normalWS, output.vertexSH);

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // ------------------------------------
                // Base map + vertex color
                // ------------------------------------

                half4 texColor =
                    SAMPLE_TEXTURE2D(
                        _BaseMap,
                        sampler_BaseMap,
                        input.uv
                    );

                half3 baseColor =
                    texColor.rgb * _BaseColor.rgb;

                half3 albedo =
                    lerp(
                        baseColor,
                        input.color.rgb,
                        saturate(_VertexColorStrength)
                    );

                albedo *= _Brightness;
                // Keep the painted vertex variation while remapping the baked blue and pale colours to sand.
                float2 sandUV=input.positionWS.xz;
                float variation=0.95+0.1*SandNoise(sandUV*0.67);
                half3 sand=lerp(_SandColor.rgb, _BeachColor.rgb, smoothstep(-0.18,0.06,input.positionWS.y-_SeaLevel));
                float paintedTone = dot(input.color.rgb, half3(0.2126, 0.7152, 0.0722));
                float sandTone = lerp(0.84, 1.04, saturate(paintedTone));
                albedo = lerp(albedo, sand * variation * sandTone * _Brightness, _VertexColorStrength);

                // ------------------------------------
                // Surface data
                // ------------------------------------

                SurfaceData surfaceData = (SurfaceData)0;

                float2 shoreUV = (sandUV - _ShoreRegion.xy + float2(64,32)) / 128;
                float film = 0, foamCover = 0;
                half3 froth = 0;
                if (_HasSandHistory > 0 && all(shoreUV > 0) && all(shoreUV < 1))
                {
                    float4 strand = SAMPLE_TEXTURE2D(_ShoreHistory, sampler_ShoreHistory, shoreUV);
                    // Smooth the history before thresholding the foam silhouette.
                    if (_IslandFoamBlend < 1)
                        strand = lerp(SAMPLE_TEXTURE2D_LOD(_PriorIslandFoam,sampler_ShoreHistory,shoreUV,0),strand,_IslandFoamBlend);
                    if (_LocalFoamWindow.z>0)
                    {
                        float2 localUV=(sandUV-_LocalFoamWindow.xy)*_LocalFoamWindow.z;
                        float2 border=min(localUV,1-localUV);
                        float blend=smoothstep(0,.10,min(border.x,border.y));
                        if (blend>0)
                        {
                            float4 detail = SAMPLE_TEXTURE2D_LOD(_LocalFoam,sampler_LocalFoam,localUV,0);
                            float2 priorUV = (sandUV-_PriorDetailWindow.xy)*_PriorDetailWindow.z;
                            if (_PriorDetailWindow.z>0 && all(priorUV>0) && all(priorUV<1))
                                detail = lerp(SAMPLE_TEXTURE2D_LOD(_PriorDetailFoam,sampler_LocalFoam,priorUV,0),detail,_DetailFoamBlend);
                            strand = lerp(strand,detail,blend);
                        }
                    }
                    float2 moisture = SandMoistureAt(shoreUV,input.positionWS);
                    float exposed = 1 - smoothstep(0.02,0.25,strand.b);
                    albedo *= lerp(1, _WetSandTint.rgb, moisture.r * exposed);
                    film = moisture.g * exposed;
                    if (_StrandStrength > 0 && strand.g > 0 && strand.r > 0.02)
                    {
                        float grain=FoamNoise((sandUV-_ShoreRegion.xy)*8.2);
                        float decay=smoothstep(0,.24+.76*grain,strand.g);
                        if (_FoamRelief>0)
                        {
                            // The upper beach emerges first during backwash. Advance
                            // the dissolve there and start eroding on the first dry tick.
                            float upperBeach=smoothstep(-.18,.24,input.positionWS.y-_SeaLevel);
                            float age=(1-strand.g)*lerp(1.15,2.8,upperBeach);
                            decay=saturate(1-age*(.94+.12*grain));
                        }
                        float deposited=strand.r*decay*(1-smoothstep(0.07,0.32,strand.b));
                        if (_FoamRelief<=0) albedo *= 1-0.12*deposited;
                        froth=lerp(half3(0.36,0.59,0.64),half3(1.18,1.21,1.16),strand.a);
                        foamCover = saturate(_StrandStrength*1.18*deposited);
                    }
                }
                if (_FoamRelief>0)
                {
                    foamCover=SandcastleFoam(sandUV-_ShoreRegion.xy,foamCover);
                    froth=SandcastleFoamColor;
                }
                surfaceData.albedo = lerp(albedo,froth,foamCover);
                surfaceData.alpha = 1;
                surfaceData.metallic = saturate(_Metallic);
                surfaceData.specular = half3(0.04, 0.04, 0.04);
                surfaceData.smoothness = saturate(_Smoothness);
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.occlusion = 1;
                surfaceData.emission = half3(0, 0, 0);
                surfaceData.clearCoatMask = 0;
                surfaceData.clearCoatSmoothness = 0;

                // ------------------------------------
                // Input data
                // ------------------------------------

                InputData inputData = (InputData)0;

                inputData.positionWS = input.positionWS;

                inputData.normalWS =
                    NormalizeNormalPerPixel(input.normalWS);
                // Smooth the lighting of submerged sand facets; keep above-water relief.
                inputData.normalWS = normalize(lerp(inputData.normalWS,half3(0,1,0),
                    0.9*smoothstep(0,0.65,_SeaLevel-input.positionWS.y)));

                inputData.normalWS = SandSurfaceNormal(inputData.normalWS, sandUV);

                inputData.viewDirectionWS =
                    GetWorldSpaceNormalizeViewDir(input.positionWS);

                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    inputData.shadowCoord =
                        TransformWorldToShadowCoord(input.positionWS);
                #endif

                inputData.fogCoord = input.fogFactor;
                inputData.vertexLighting = input.vertexLighting;

                inputData.bakedGI =
                    SAMPLE_GI(
                        input.lightmapUV,
                        input.vertexSH,
                        inputData.normalWS
                    );

                inputData.normalizedScreenSpaceUV =
                    GetNormalizedScreenSpaceUV(
                        input.positionCS
                    );

                inputData.shadowMask =
                    SAMPLE_SHADOWMASK(
                        input.lightmapUV
                    );

                // ------------------------------------
                // URP PBR lighting
                // ------------------------------------

                half4 result =
                    UniversalFragmentPBR(
                        inputData,
                        surfaceData
                    );

                #if !defined(_ENVIRONMENTREFLECTIONS_OFF)
                if (film > 0.001 && _FilmReflection > 0)
                {
                    half3 n = inputData.normalWS;
                    float grazing = 1 - saturate(dot(n, inputData.viewDirectionWS));
                    float weight = film * (1-foamCover) * _FilmReflection * (0.02 + 0.98*pow(grazing,5));
                    float3 ray = reflect(-inputData.viewDirectionWS,n);
                    ray.y = abs(ray.y);
                    result.rgb = lerp(result.rgb,FilmSky(ray,film),weight);
                }
                #endif
                result.rgb =
                    MixFog(result.rgb, inputData.fogCoord);

                result.a = 1;

                return result;
            }

            ENDHLSL
        }

        // ============================================
        // Cache the real sand mesh in island coordinates, including the exposed beach slope.
        Pass
        {
            Name "SandElevation"
            Tags { "LightMode"="GoodWaterSandElevation" }
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex ElevationVert
            #pragma fragment ElevationFrag
            struct GroundPoint { float4 clip : SV_POSITION; float height : TEXCOORD0; };
            GroundPoint ElevationVert(float4 positionOS : POSITION)
            {
                GroundPoint o;
                float3 p = TransformObjectToWorld(positionOS.xyz);
                float2 uv = (p.xz - _ShoreRegion.xy + float2(64,32)) / 128;
                  if (_LocalFoamWindow.z>0) uv=(p.xz-_LocalFoamWindow.xy)*_LocalFoamWindow.z;
                float2 clipXY = uv*2-1;
                #if UNITY_UV_STARTS_AT_TOP
                    clipXY.y = -clipXY.y;
                #endif
                o.clip = float4(clipXY,0.5,1);
                o.height = p.y;
                return o;
            }
            float ElevationFrag(GroundPoint i) : SV_Target { return i.height; }
            ENDHLSL
        }
        // Persistent moisture and surface film. Both drain in real seconds after contact ends.
        Pass
        {
            Name "SandMoisture"
            Tags { "LightMode"="GoodWaterSandMoisture" }
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MoistureVert
            #pragma fragment MoistureFrag
            TEXTURE2D(_PreviousMoisture);
            float4 _MoistureStep;
            float4 MoistureVert(uint id : SV_VertexID) : SV_POSITION
            {
                return GetFullScreenTriangleVertexPosition(id);
            }
            float2 MoistureFrag(float4 pixel : SV_POSITION) : SV_Target
            {
                int2 texel = int2(pixel.xy);
                float depth = LOAD_TEXTURE2D(_ShoreHistory,texel).b;
                float2 old = LOAD_TEXTURE2D(_PreviousMoisture,texel).rg;
                float contact = smoothstep(0,0.022,depth);
                float2 drained = max(0,old - _MoistureStep.xy*(1-contact));
                return lerp(drained,1,contact*_MoistureStep.zw);
            }
            ENDHLSL
        }

        // Draw only the local brush bounds; adding moisture never erases a wetter pixel.
        Pass
        {
            Name "SandWetStamp"
            Tags { "LightMode"="GoodWaterSandWetStamp" }
            Cull Off ZWrite Off ZTest Always
            Blend One One
            BlendOp Max
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex StampVert
            #pragma fragment StampFrag
            float4 _StampAmount;
            float2 StampFrag(StampPoint i) : SV_Target
            {
                return _StampAmount.xy * (1-smoothstep(0.5,1,length(i.brush)));
            }
            ENDHLSL
        }
        Pass
        {
            Name "SandImprint"
            Tags { "LightMode"="GoodWaterSandImprint" }
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex StampVert
            #pragma fragment ImprintFrag
            float _StepDepthRatio;
            float4 ImprintFrag(StampPoint i) : SV_Target
            {
                float bowl = 1 - dot(i.brush,i.brush);
                clip(bowl);
                // h = -depth*(1-r*r)^2. The upward normal slopes towards the centre.
                float2 slope = clamp(-4*_StepDepthRatio*bowl*i.brush,-1,1);
                return float4(slope,_FootprintTime,1);
            }
            ENDHLSL
        }

        // Shadow Caster
        // ============================================

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM

            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            ShadowVaryings ShadowVert(ShadowAttributes input)
            {
                ShadowVaryings output = (ShadowVaryings)0;

                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 positionWS =
                    TransformObjectToWorld(input.positionOS.xyz);

                float3 normalWS =
                    TransformObjectToWorldNormal(input.normalOS);

                float3 lightDirectionWS = _LightDirection;

                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)

                    lightDirectionWS =
                        normalize(_LightPosition - positionWS);

                #endif

                float3 biasedPositionWS =
                    ApplyShadowBias(
                        positionWS,
                        normalWS,
                        lightDirectionWS
                    );

                output.positionCS =
                    TransformWorldToHClip(biasedPositionWS);

                #if UNITY_REVERSED_Z

                    output.positionCS.z =
                        min(
                            output.positionCS.z,
                            UNITY_NEAR_CLIP_VALUE
                        );

                #else

                    output.positionCS.z =
                        max(
                            output.positionCS.z,
                            UNITY_NEAR_CLIP_VALUE
                        );

                #endif

                return output;
            }

            half4 ShadowFrag(ShadowVaryings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return 0;
            }

            ENDHLSL
        }

        // ============================================
        // Depth Only
        // ============================================

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM

            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct DepthAttributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            DepthVaryings DepthVert(DepthAttributes input)
            {
                DepthVaryings output = (DepthVaryings)0;

                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                output.positionCS =
                    TransformObjectToHClip(input.positionOS.xyz);

                return output;
            }

            half4 DepthFrag(DepthVaryings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return 0;
            }

            ENDHLSL
        }

        // ============================================
        // Depth Normals
        // ============================================

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            ZTest LEqual
            Cull Back

            HLSLPROGRAM

            #pragma target 3.5
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #pragma multi_compile_instancing

            struct DNAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DNVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float2 worldXZ : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            DNVaryings DepthNormalsVert(DNAttributes input)
            {
                DNVaryings output = (DNVaryings)0;

                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                output.positionCS =
                    TransformObjectToHClip(input.positionOS.xyz);

                output.worldXZ = TransformObjectToWorld(input.positionOS.xyz).xz;
                output.normalWS =
                    TransformObjectToWorldNormal(input.normalOS);

                return output;
            }

            half4 DepthNormalsFrag(DNVaryings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float3 normalWS = SandSurfaceNormal(normalize(input.normalWS), input.worldXZ);

                return half4(normalWS * 0.5 + 0.5, 0);
            }

            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
