Shader "PearlTide/Lagoon Algae Glow"
{
    Properties
    {
        [NoScaleOffset] _DensityMap("Underwater meadow density (R8)", 2D) = "white" {}
        [HideInInspector] _FieldMapping("Field center XZ and inverse size", Vector) = (0,0,0,0)
        [Toggle(_ANEMONE_MEADOW)] _AnemoneMeadow ("Pink companion algae", Float) = 0
        [HideInInspector] _PaintedMeadow("Use painted seabed field",Float)=0
    }
    SubShader
    {
        // Include submerged light in the opaque colour copy used by water refraction.
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+499" "RenderType"="Transparent" }
        Pass
        {
            Name "LeafGlow"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            Blend One One, Zero One
            ZWrite Off
            HLSLPROGRAM
            #pragma shader_feature_local _ANEMONE_MEADOW
            #pragma vertex GlowVertex
            #pragma fragment GlowFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/PearlTide/Shaders/ReefDensity.hlsl"
            #include "LagoonMeadow.hlsl"
            float4 _PearlTideDaylight;
            float _PaintedMeadow, _Plankton;
            float4 _ReefWake[4];

            float2 MotePressure(float3 d, float2 flow)
            {
                float weight = 1-smoothstep(.02,2.56,dot(d,d));
                // Part sideways instead of snapping backwards at the centreline.
                float2 side = d.xz - flow*(.94*dot(d.xz,flow));
                return weight*(side*rsqrt(.19+dot(side,side)) + .65*flow);
            }

            float2 MoteWake(float3 p, float softness)
            {
                float2 force = 0;
                [loop] for(int i=0;i<(int)_ReefCount;i++)
                {
                    float3 d = p-_ReefBody[i].xyz;
                    float3 travel = _ReefBody[i].xyz-_ReefTail[i].xyz;
                    float3 trail = _ReefTail[i].xyz-_ReefWake[i].xyz;
                    [branch] if(any(abs(d)>1.6+abs(travel)+abs(trail))) continue;
                    float2 flow = travel.xz*rsqrt(.12+dot(travel.xz,travel.xz));
                    float2 oldFlow = trail.xz*rsqrt(.12+dot(trail.xz,trail.xz));
                    float2 front = MotePressure(d+travel*(.10+.16*softness),flow);
                    float2 drag = MotePressure(d+travel,lerp(flow,oldFlow,.6));
                    float2 release = MotePressure(d+travel+trail,oldFlow);
                    // A small opposite lobe after passage. It cancels at rest.
                    force += lerp(front,drag,.35+.37*softness)
                           + (.10+.12*softness)*(drag-release);
                }
                return force*rsqrt(1+.68*dot(force,force));
            }

            // Suspended particles respond to displaced water, not a static
            // exclusion sphere. Both drag and lift decay when the swimmer stops.
            float3 PlanktonWake(float3 p, float seed)
            {
                float3 offset = 0;
                [loop] for(int i=0;i<(int)_ReefCount;i++)
                {
                    float3 body = _ReefBody[i].xyz;
                    float3 tail = _ReefTail[i].xyz;
                    float3 wake = _ReefWake[i].xyz;
                    float3 velocity = lerp(body-tail,tail-wake,.48+.33*seed);
                    float3 flow = velocity*rsqrt(.09+dot(velocity,velocity));
                    float3 d = p-lerp(body,tail,.38+.43*seed);
                    float3 behind = p-wake;
                    float front = 1-smoothstep(.02,3.61,dot(d,d));
                    float aft = 1-smoothstep(.04,4.41,dot(behind,behind));
                    float3 side = d-flow*dot(d,flow);
                    float3 lift = side*rsqrt(.20+dot(side,side))*dot(flow,flow);
                    offset += front*(.32*lift+.24*flow)
                            + aft*(.29*flow+.19*cross(flow,behind)*(2*seed-1));
                }
                return offset*rsqrt(1+dot(offset,offset));
            }

            struct Input { float3 center : POSITION; float2 uv : TEXCOORD0; };

            struct GlowVaryings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half strength : TEXCOORD1;
            };

            GlowVaryings GlowVertex(Input v)
            {
                GlowVaryings o;
                float3 centerWS = TransformObjectToWorld(v.center);
                float seed = MeadowHash(centerWS.xz);
                float phase = seed*6.283 + _Time.y*(.52+.23*seed);
                float density = _Plankton>.5 ? .68 : ReefDensity(centerWS.xz);
                float radius = .045;
                if (_Plankton>.5)
                {
                    // Quadrature keeps the mote moving through each turning
                    // point. A slower cross-current shifts the orbit itself.
                    float t = _Time.y;
                    float arc = .63*phase + .23*sin(.34*t+seed*11);
                    float current = dot(centerWS.xz,float2(.31,.19))+.16*t;
                    centerWS.xz += float2(.43*sin(arc),.38*cos(arc))
                                  + .19*float2(cos(current),sin(current));
                    centerWS.y += .26*sin(phase*.47+seed*9)+.085*sin(current+arc);
                    centerWS += PlanktonWake(centerWS,seed);
                    radius = .022 + .013*seed;
                }
                else if (_PaintedMeadow>.5)
                {
                    float tether = .226+.082*seed;
                    float softness = MeadowHash(centerWS.zx+17.3);
                    // A travelling swell rocks the entire patch, with smaller
                    // eddies per tether. Lean makes the buoyant tip dip too.
                    float2 along = float2(.8,.6), across = float2(-.6,.8);
                    float ripple = dot(centerWS.xz,across)*.83 + _Time.y*.57;
                    float swell = dot(centerWS.xz,along)*1.17 - _Time.y*1.08
                                + .49*sin(ripple) + .36*(softness-.5);
                    float2 tilt = along*(.20+(.32+.12*softness)*sin(swell))
                                + across*(.18*cos(swell)+.13*sin(ripple))
                                + .10*float2(sin(phase),cos(phase));
                    float2 wake = MoteWake(centerWS+float3(0,tether,0),softness);
                    tilt += (1.25+.55*softness)*wake;
                    centerWS += normalize(float3(tilt.x,1,tilt.y))*tether;
                }
                else
                {
                    radius *= LagoonLeafOccupancy(centerWS.xz,density);
                    centerWS += float3(.09*sin(phase),.09,.07*cos(phase));
                }
                float3 centerVS = TransformWorldToView(centerWS);
                o.uv = v.uv*2-1;
                float dist = -centerVS.z;
                float softRadius = max(.0001,max(radius,dist*.002));
                // Extend the quad for the halo without enlarging the original point.
                float extent = _Plankton>.5 ? 1.0 : 2.6;
                float quadRadius = softRadius * extent;
                #if defined(SHADER_API_MOBILE)
                // Limit the full halo, not just its core, even near the camera.
                float clipW = lerp(max(0,dist),1.0,unity_OrthoParams.w);
                quadRadius = min(quadRadius, .018 * clipW / max(.001,abs(UNITY_MATRIX_P._m11)));
                #endif
                centerVS.xy += o.uv*quadRadius;
                o.uv *= extent;
                o.position = mul(UNITY_MATRIX_P,float4(centerVS,1));
                o.strength = density*.8*smoothstep(.25,1.2,dist)*(1-smoothstep(19,38,dist))*radius/softRadius;
                if (_Plankton <= .5)
                {
                    // Use the fixed root seed so swimming past a mote never resets its pulse.
                    float cycle = _Time.y * lerp(.78,1.16,frac(seed*17.31)) + seed*6.2831853;
                    o.strength *= .84 + .16*sin(cycle);
                }
                return o;
            }

            half4 GlowFragment(GlowVaryings i) : SV_Target
            {
                half r2 = dot(i.uv,i.uv);
                half falloff = saturate(1 - r2);
                half glow = .9h * falloff * falloff;
                if (_Plankton <= .5)
                {
                    half halo = saturate(1 - r2 / (2.6h * 2.6h));
                    half day = _PearlTideDaylight.y > .5 ? saturate(_PearlTideDaylight.x) : 0;
                    // Keep a legible centre in sunlight, with most of the bloom at night.
                    glow = lerp(1.65h,.89h,day) * falloff * falloff
                         + lerp(.18h,.045h,day) * halo * halo * halo;
                }
                half3 tint = _Plankton>.5 ? half3(.48,.9,1) : half3(1.0,.69,.13);
                #if defined(_ANEMONE_MEADOW)
                tint = half3(1,.52,.8);
                #endif
                return half4(tint * glow * i.strength,0);
            }
            ENDHLSL
        }
    }
}
