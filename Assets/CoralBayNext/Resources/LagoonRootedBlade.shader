Shader "CoralBayNext/Lagoon Rooted Blade"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite On
        ZTest LEqual
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float3 rootOS : TEXCOORD1;
                float4 frame : TEXCOORD2;
                float4 curve : TEXCOORD3;
                float3 crossOffset : TEXCOORD4;
                float2 stalkShape : TEXCOORD5;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 color : COLOR;
                half fog : TEXCOORD0;
                float3 world : TEXCOORD1;
            };

            float StalkBend(float u, float tide, float lag, float secondary)
            {
                return smoothstep(0, .65, u) *
                    (.66 * sin(tide - lag*u) + .14 * sin(secondary - 1.3*lag*u));
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.positionOS.xyz);
                float h = v.uv.y;
                float3 root = TransformObjectToWorld(v.rootOS);
                float tide = _Time.y * .94 - dot(root.xz, float2(.38, .15));
                float secondary = _Time.y * .61 - dot(root.xz, float2(.21,.17));
                float lag = 3.3 + .52 * v.frame.w;
                float phase = tide - h * lag;

                float t = v.uv.x;
                if (t > 0 && v.frame.z > 0)
                {
                    float3 axis = float3(v.frame.x, 0, v.frame.y);
                    float responseVariation = saturate((v.curve.w - .88) / .24);
                    float bladePhase = phase + 1.05 * sin(v.curve.z);
                    float flexRate = lerp(.56,1.38,responseVariation);
                    float flexAmount = lerp(.48,1.30,.5+.5*cos(v.curve.z*2.35));
                    float independentPhase = .99*_Time.y*flexRate
                        - dot(root.xz,float2(.38,.15)) + v.curve.z;
                    float bladeLag = (2.0 + 1.1 * v.frame.z) * lerp(.72,1.32,responseVariation);
                    float attachmentBend = StalkBend(h,tide,lag,secondary);
                    float3 flowDirection = normalize(float3(.9,0,.35));
                    float3 transverse = cross(float3(0,1,0), axis);
                    float crossFlow = dot(flowDirection, transverse);
                    // Integrate rotated rest tangents. A reversal can reach the
                    // inner blade while the outer blade is still following through.
                    float3 displacement = 0;
                    const int samples = 10;
                    float3 offset = v.crossOffset;
                    for (int j = 0; j <= samples; j++)
                    {
                        float u = t * min(j + .5, (float)samples) / samples;
                        float slope = v.curve.x * 3.141593 * cos(3.141593*u) + v.curve.y;
                        float delay = bladeLag * u;
                        // A damped response trails the swell more toward the free end.
                        float drag = lerp(.15,1.08,u);
                        float trailing = bladePhase - delay - atan(drag);
                        float followThrough = StalkBend(h, tide - delay, lag,
                            secondary - .65*delay) - attachmentBend;
                        float response = smoothstep(0,.53,u);
                        float localWave = independentPhase - delay - atan(drag);
                        float bend = response * flexAmount * (.36*followThrough
                            + (.29*sin(trailing) + .63*sin(localWave))*rsqrt(1+drag*drag));
                        float restAngle = atan(slope);
                        float angle = clamp(restAngle*(1-response) + bend, -1.12, 1.12) - restAngle;
                        float yaw = response * crossFlow * (.63*sin(trailing+.7)
                            + .22*sin(secondary - delay*.6));
                        float s, c;
                        sincos(angle, s, c);
                        float3 turnedAxis = axis*cos(yaw) + transverse*sin(yaw);
                        if (j == samples)
                        {
                            float along = dot(offset, axis);
                            float sideways = dot(offset, transverse);
                            float3 turnedSide = transverse*cos(yaw) - axis*sin(yaw);
                            float3 turnedUp = float3(0,c,0) - turnedAxis*s;
                            float3 turnedTangent = turnedAxis*c + float3(0,s,0);
                            float roll = .38*flexAmount*t*t*sin(localWave-.55);
                            float sr, cr;
                            sincos(roll,sr,cr);
                            world += turnedTangent*along
                                + turnedSide*(sideways*cr - offset.y*sr)
                                + turnedUp*(offset.y*cr + sideways*sr) - offset;
                            break;
                        }
                        displacement += turnedAxis*(c - s*slope) - axis;
                        displacement.y += s + (c-1)*slope;
                    }
                    displacement *= v.frame.z * t / samples;
                    world += displacement;
                }
                // Integrate the rotated rest tangent, then rotate the attached
                // leaf about that exact station of the curved stalk.
                float3 flow = float3(.9,0,.35);
                float3 forward = normalize(flow);
                float height = v.frame.w;
                float2 shape = v.stalkShape;
                float3 pivot = root + float3(0, height*h-.035, 0)
                    + flow * (height*h*(shape.x+.11*sin(4*h+shape.y)));
                float2 shift = 0;
                const int stalkSamples = 8;
                for (int k = 0; k < stalkSamples; k++)
                {
                    float u = (k+.5)*h/stalkSamples;
                    float p = 4*u + shape.y;
                    float dx = length(flow)*(shape.x+.11*sin(p)+.44*u*cos(p));
                    float sn, cs;
                    sincos(.75 * StalkBend(u,tide,lag,secondary),sn,cs);
                    shift += float2(dx*(cs-1)+sn, cs-1-dx*sn);
                }
                shift *= height*h/stalkSamples;
                float sn, cs;
                sincos(.75 * StalkBend(h,tide,lag,secondary),sn,cs);
                float3 arm = world-pivot;
                float along = dot(arm,forward);
                world += forward * (shift.x + along*(cs-1) + arm.y*sn);
                world.y += shift.y + arm.y*(cs-1) - along*sn;
                o.world = world;
                o.positionCS = TransformWorldToHClip(world);
                o.color = v.color.rgb;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

        ENDHLSL
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Assets/CoralBayNext/Shaders/ReefMeadowLighting.hlsl"
            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(cross(ddy(i.world), ddx(i.world)));
                half throughLight = abs(dot(n, normalize(float3(.4,.85,-.3))));
                half3 blade = i.color * lerp(.54, 1.12, throughLight);
                return half4(MixFog(ShadeMeadow(i.world,i.positionCS,blade), i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            float Depth(Varyings i) : SV_Target { return i.positionCS.z; }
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
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            half4 Normals(Varyings i) : SV_Target
            {
                float3 n = normalize(cross(ddy(i.world), ddx(i.world)));
                n = dot(n, GetWorldSpaceViewDir(i.world)) < 0 ? -n : n;
                #if defined(_GBUFFER_NORMALS_OCT)
                    return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n)*.5+.5)), 0);
                #else
                    return half4(n, 0);
                #endif
            }
            ENDHLSL
        }
    }
}
