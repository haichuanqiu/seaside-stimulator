
Shader "PearlTide/ThatchRoof"
{
    Properties
    {
        _BaseColor ("Straw Shadow", Color) = (0.38, 0.22, 0.075, 1)
        _TipColor ("Sunlit Straw", Color) = (0.88, 0.66, 0.30, 1)

        _GrassCount ("Grass Per Triangle", Range(0, 24)) = 0
        _GrassHeight ("Grass Height", Range(0.01, 0.5)) = 0.16
        _GrassWidth ("Grass Width", Range(0.002, 0.1)) = 0.018
        _GrassRandom ("Grass Randomness", Range(0, 1)) = 0.5
        _GrassSlope ("Grass Down Slope", Range(0, 1)) = 0.65

        _BladeColorVariation ("Blade Color Variation", Range(0, 0.5)) = 0.12
        _RootDarkening ("Root Darkening", Range(0, 0.6)) = 0.22
        _WindStrength ("Wind Strength", Range(0, 0.15)) = 0.035
        _WindSpeed ("Wind Speed", Range(0, 4)) = 1.2
        _WindDirection ("Wind Direction (World X Z)", Vector) = (1, 0, 0.35, 0)
        _FiberDensity ("Surface Fiber Density", Range(5, 120)) = 42
        _LayerLength ("Thatch Layer Length", Range(0.1, 2)) = 0.55
        _FiberVariation ("Fiber Variation", Range(0, 1)) = 0.38
        _Roughness ("Roughness", Range(0, 1)) = 0.8
    }

    HLSLINCLUDE

    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "RoomLight.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
    #include "IslandWind.hlsl"

    CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor;
        half4 _TipColor;
        float _BladeColorVariation;
        float _RootDarkening;
        float _WindStrength;
        float _WindSpeed;
        float4 _WindDirection;

        float _GrassCount;
        float _GrassHeight;
        float _GrassWidth;
        float _GrassRandom;
        float _GrassSlope;

        float _FiberDensity;
        float _LayerLength;
        float _FiberVariation;
        float _Roughness;
    CBUFFER_END

    float3 _LightDirection;
    float3 _LightPosition;

    struct Attributes
    {
        float4 positionOS : POSITION;
        float3 normalOS : NORMAL;
        float4 color : COLOR;
    };

    struct Varyings
    {
        float4 positionCS : SV_POSITION;
        float3 positionWS : TEXCOORD0;
        float3 normalWS : TEXCOORD1;
        float fogFactor : TEXCOORD2;
        float bladeHeight : TEXCOORD3;
        float isBlade : TEXCOORD4;
        float bladeRandom : TEXCOORD5;
    };

    Varyings vert(Attributes v)
    {
        Varyings o;

        // One world-space wind field travels downwind across the whole roof.
        // Randomness only changes response slightly, never the main gust phase.
        float tip = saturate(v.color.g);
        float freeTip = smoothstep(0.45, 1.0, tip);
        float weight = freeTip * freeTip * saturate(v.color.b);
        float4 wind = CoralWind(_WindDirection.xz);
        float time = _Time.y * _WindSpeed * wind.w;
        float3 directionWS = float3(wind.x, 0, wind.y);
        directionWS = dot(directionWS, directionWS) > 1e-6
            ? normalize(directionWS) : float3(1, 0, 0);
        float3 restWS = TransformObjectToWorld(v.positionOS.xyz);
        float alongWind = dot(restWS, directionWS);
        float gustPhase = time * 1.5 - alongWind * 0.45;
        float gust = 0.55 + 0.25 * sin(gustPhase)
                          + 0.12 * sin(gustPhase * 1.73 + 0.8);
        float flutter = 0.035 * sin(time * 11.0 - alongWind * 2.0
                                   + v.color.r * 6.283185) * freeTip;
        float response = lerp(0.85, 1.0, v.color.r);
        float strength = clamp(_WindStrength * wind.z, 0.0, 0.15) * weight
                       * response * saturate(gust + flutter);
        // Normalize in object space to retain the existing .15-unit bounds limit.
        float3 directionOS = normalize(mul((float3x3)GetWorldToObjectMatrix(), directionWS));
        float3 offset = directionOS * strength;
        VertexPositionInputs p =
            GetVertexPositionInputs(v.positionOS.xyz + offset);

        o.positionCS = p.positionCS;
        o.positionWS = p.positionWS;

        o.normalWS =
            TransformObjectToWorldNormal(v.normalOS);

        o.fogFactor =
            ComputeFogFactor(p.positionCS.z);

        o.bladeHeight = v.color.g;
        o.isBlade = v.color.b;
        o.bladeRandom = v.color.r;

        return o;
    }

    Varyings MakeVertex(
        Varyings source,
        float3 pos,
        float3 normal,
        float height,
        float blade
    )
    {
        Varyings o = source;

        o.positionWS = pos;
        o.normalWS = normal;
        o.bladeHeight = height;
        o.isBlade = blade;

        #if defined(THATCH_SHADOW_PASS)

            float3 lightDir;

            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                lightDir = normalize(_LightPosition - pos);
            #else
                lightDir = _LightDirection;
            #endif

            float3 biased =
                ApplyShadowBias(pos, normal, lightDir);

            o.positionCS =
                TransformWorldToHClip(biased);

            #if UNITY_REVERSED_Z
                o.positionCS.z = min(
                    o.positionCS.z,
                    o.positionCS.w * UNITY_NEAR_CLIP_VALUE
                );
            #else
                o.positionCS.z = max(
                    o.positionCS.z,
                    o.positionCS.w * UNITY_NEAR_CLIP_VALUE
                );
            #endif

        #else

            o.positionCS =
                TransformWorldToHClip(pos);

        #endif

        o.fogFactor =
            ComputeFogFactor(o.positionCS.z);

        return o;
    }

    // Geometry comes from ConeRoofSolver; preserve its per-blade data.
    #if !defined(SHADER_API_GLES3)
    [maxvertexcount(3)]
    void grass(triangle Varyings input[3], inout TriangleStream<Varyings> stream)
    {
        float3 face = cross(input[1].positionWS - input[0].positionWS,
                            input[2].positionWS - input[0].positionWS);
        float3 bentNormal = face * rsqrt(max(dot(face, face), 1e-12));
        if (dot(bentNormal, input[0].normalWS) < 0) bentNormal = -bentNormal;
        [unroll]
        for (int v = 0; v < 3; v++)
            stream.Append(MakeVertex(input[v], input[v].positionWS,
                input[v].isBlade > 0.5 && dot(face, face) > 1e-12 ? bentNormal : input[v].normalWS,
                input[v].bladeHeight, input[v].isBlade));
        stream.RestartStrip();
    }
    #endif
    // WebGL 2: blades are already triangles. Use the interpolated normal for shadow bias.
    Varyings WebShadowVertex(Attributes v)
    {
        Varyings o = vert(v);
        return MakeVertex(o, o.positionWS, o.normalWS, o.bladeHeight, o.isBlade);
    }
    half4 frag(Varyings i) : SV_Target
    {
        float3 n = normalize(i.normalWS);
        #if defined(SHADER_API_GLES3)
            float3 face = cross(ddx(i.positionWS), ddy(i.positionWS));
            if (i.isBlade > .5 && dot(face,face) > 1e-12)
                n = normalize(face) * (dot(face,n) < 0 ? -1 : 1);
        #endif
        // R is constant per ribbon; G runs from root to tip; B marks blades.
        float blade = saturate(i.isBlade);
        float variation = (i.bladeRandom * 2.0 - 1.0) * _BladeColorVariation * blade;
        half3 albedo = lerp(_BaseColor.rgb, _TipColor.rgb, 0.82) * (1.0 + variation);
        float rootShade = 1.0 - smoothstep(0.0, 0.45, saturate(i.bladeHeight));
        albedo *= 1.0 - _RootDarkening * rootShade * blade;
        Light sun = GetMainLight(
            TransformWorldToShadowCoord(i.positionWS)
        );

        half diffuse =
            saturate(dot(n, sun.direction));

        diffuse = diffuse * 0.72 + 0.28;

        half3 ambient = RoomIndirect(i.positionWS,n,SampleSH(n));

        half3 lighting =
            ambient +
            sun.color *
            diffuse *
            sun.distanceAttenuation *
            sun.shadowAttenuation;

        half3 color = albedo * lighting;

        color = MixFog(
            color,
            i.fogFactor
        );

        return half4(color, 1.0);
    }

    half4 DepthFrag(Varyings i) : SV_Target
    {
        return 0;
    }

    half4 NormalFrag(Varyings i) : SV_Target
    {
        float3 n = normalize(i.normalWS);
        #if defined(SHADER_API_GLES3)
            float3 face = cross(ddx(i.positionWS), ddy(i.positionWS));
            if (i.isBlade > .5 && dot(face,face) > 1e-12)
                n = normalize(face) * (dot(face,n) < 0 ? -1 : 1);
        #endif
        return half4(n * 0.5 + 0.5, 0);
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

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite On
            ZTest LEqual
            Blend One Zero

            HLSLPROGRAM

            #pragma exclude_renderers gles3
            #pragma target 4.0
            #pragma require geometry

            #pragma vertex vert
            #pragma geometry grass

            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            Cull Off
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM

            #pragma exclude_renderers gles3
            #pragma target 4.0
            #pragma require geometry

            #pragma vertex vert
            #pragma geometry grass

            #pragma fragment DepthFrag

            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormalsOnly" }

            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM

            #pragma exclude_renderers gles3
            #pragma target 4.0
            #pragma require geometry

            #pragma vertex vert
            #pragma geometry grass

            #pragma fragment NormalFrag

            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            Cull Off
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM

            #define THATCH_SHADOW_PASS 1

            #pragma exclude_renderers gles3
            #pragma target 4.0
            #pragma require geometry

            #pragma vertex vert
            #pragma geometry grass

            #pragma fragment DepthFrag

            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            ENDHLSL
        }
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite On
            ZTest LEqual
            Blend One Zero

            HLSLPROGRAM

            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            Cull Off
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM

            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment DepthFrag

            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormalsOnly" }

            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM

            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment NormalFrag

            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            Cull Off
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM

            #define THATCH_SHADOW_PASS 1

            #pragma target 3.5
            #pragma vertex WebShadowVertex
            #pragma fragment DepthFrag

            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            ENDHLSL
        }
    }

    FallBack Off
}

