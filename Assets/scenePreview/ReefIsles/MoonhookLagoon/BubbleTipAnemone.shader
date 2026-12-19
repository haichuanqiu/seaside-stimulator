Shader "CoralBayNext/Lagoon Bubble Tip Anemone"
{
    Properties
    {
        [NoScaleOffset] _DensityMap("Underwater meadow density (R8)", 2D) = "white" {}
        [HideInInspector] _FieldMapping("Field center XZ and inverse size", Vector) = (0,0,0,0)
        [HideInInspector] _PaintedMeadow("Use painted seabed field",Float)=0
    }
    SubShader
    {
        // Include the anemone in the color and depth copies used by water refraction.
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest+50" }
        HLSLINCLUDE
            #include "Assets/CoralBayNext/Shaders/ReefMeadowLighting.hlsl"
            #include "LagoonMeadow.hlsl"
            #include "Assets/CoralBayNext/Shaders/ReefDensity.hlsl"
            float _PaintedMeadow;
            #pragma multi_compile_local _ _PROCEDURAL_ANEMONE
            #pragma target 4.5 _PROCEDURAL_ANEMONE
            struct Attributes { float3 root:TEXCOORD1; float3 position:POSITION; float3 normal:NORMAL; float4 axis:TANGENT; float2 motion:TEXCOORD0; half4 color:COLOR; };
            struct Varyings { float4 position:SV_POSITION;  half3 normal:TEXCOORD0; float fog:TEXCOORD1; half3 view:TEXCOORD2; half height:TEXCOORD3; half3 variation:TEXCOORD4; half density:TEXCOORD5; float3 world:TEXCOORD6; };
            #if defined(_PROCEDURAL_ANEMONE)
            StructuredBuffer<float4> _AlgaeCells;
            uint _FirstCell, _StemsPerCell;
            float _FullStemCount;

            // Analytic curl needs identical shared corners. Keep the lattice
            // offset integral and prevent reassociation before the final frac.
            float CurrentCorner(int2 grid)
            {
                precise float3 q = frac(float3(grid.xyx)*float3(.1031,.1030,.0973));
                precise float3 r = q + dot(q,q.yzx + 33.33);
                precise float value = (r.x+r.y)*r.z;
                return frac(value);
            }

            float2 CurrentCurl(float2 p)
            {
                int2 cell = (int2)floor(p);
                float2 f = frac(p);
                float a = CurrentCorner(cell), b = CurrentCorner(cell+int2(1,0));
                float c = CurrentCorner(cell+int2(0,1)), d = CurrentCorner(cell+1);
                float2 w = f*f*f*(f*(6*f-15)+10);
                float2 dw = 30*f*f*(f-1)*(f-1);
                return float2(dw.y*lerp(c-a,d-b,w.x), -dw.x*lerp(b-a,d-c,w.y));
            }

            // Rotate each octave back to world space. Different advection speeds
            // let neighbouring clumps separate and regroup without a repeating front.
            float2 WaterCurrent(float2 root, float time, out float2 eddy)
            {
                const float2x2 R = float2x2(.8,-.6,.6,.8);
                const float2x2 S = float2x2(.6,.8,-.8,.6);
                float2 swell = CurrentCurl(root*.137 + time*float2(.096,-.067));
                float2 bank = mul(CurrentCurl(mul(R,root)*.387 + time*float2(-.143,.119)+23.7),R);
                eddy = mul(CurrentCurl(mul(S,root)*.93 + time*float2(.178,.206)-11.3),S);
                return .87*swell + .62*bank + .21*eddy;
            }

            float4 _ReefWake[4];

            int _ContactCount;
            float4 _ContactRegion;
            float4 _ContactRange; // lowest endpoint, largest capsule radius
            float4 _ContactStarts[2], _ContactAxes[2];

            // Keep the canopy under the torso without snapping between sides.
            float ContactScale(float3 p, float bed, float radius)
            {
                const float softness = .16;
                const float padding = .02;
                // Reject even inside a nearby tile if the lowest, widest possible
                // capsule cannot reach this ring. Includes the soft approach.
                float2 gap = max(0, abs(p.xz - _ContactRegion.xy) - _ContactRegion.zw);
                float reach = _ContactRange.y + radius + padding;
                [branch] if (dot(gap,gap) > 2*reach*(p.y - _ContactRange.x + reach + softness))
                    return 1;

                float limit = p.y + 1;
                [loop] for (int i = 0; i < _ContactCount; ++i)
                {
                    float4 a = _ContactStarts[i], d = _ContactAxes[i];
                    float r = a.w + radius + padding;
                    float2 q = p.xz - a.xz;
                    // Lower bound of a sphere: -sqrt(r²-x²) >= -r+x²/(2r).
                    // Minimise that quadratic along the capsule, including tilted limbs.
                    float t = saturate((dot(q,d.xz) - r*d.y)*d.w);
                    q -= t*d.xz;
                    // Limit compression to the local bed on slopes.
                    float centre = max(bed, a.y + t*d.y);
                    limit = min(limit, centre - r + dot(q,q)*(.5/r));
                }
                // Smooth minimum. Only the tightest contact matters at a joint.
                float blend = saturate(1 - abs(limit-p.y)/softness);
                float height = min(p.y,limit) - (.25*softness)*blend*blend;
                return saturate((height-bed)/max(.00001,p.y-bed));
            }

            float2 SwimmerPressure(float3 delta, float2 flow)
            {
                // Open sideways around a moving swimmer instead of reversing the
                // bend as soon as the swimmer crosses the root. At rest it is radial.
                float weight = 1-smoothstep(.05,2.25,dot(delta,delta));
                float2 side = delta.xz - flow * (.88*dot(delta.xz,flow));
                return weight*(side*rsqrt(.115+dot(side,side)) + .67*flow);
            }

            float2 LimitPressure(float2 pressure)
            {
                return pressure*rsqrt(1+.62*dot(pressure,pressure));
            }

            // Two bend targets, shared by all seven spans. The weak opposite
            // lobe follows the actual path, so there is no periodic bounce at rest.
            float4 StemPressure(float3 p, float variation)
            {
                float2 middle = 0, tip = 0;
                [loop] for (int i=0; i<(int)_ReefCount; i++)
                {
                    float3 body = _ReefBody[i].xyz, tail = _ReefTail[i].xyz;
                    float3 wake = _ReefWake[i].xyz;
                    float3 travel = body-tail, trail = tail-wake;
                    [branch] if (any(abs(p-body) > 1.5+abs(travel)+abs(trail))) continue;
                    float2 flow = travel.xz*rsqrt(.085+dot(travel.xz,travel.xz));
                    float2 oldFlow = trail.xz*rsqrt(.085+dot(trail.xz,trail.xz));
                    float2 front = SwimmerPressure(p-body+travel*(.10+.16*variation),flow);
                    float2 delayed = SwimmerPressure(p-tail,lerp(flow,oldFlow,.55));
                    float2 release = SwimmerPressure(p-wake,oldFlow);
                    float2 midPush = lerp(front,delayed,.24+.16*variation) + .07*(delayed-release);
                    float2 tipPush = lerp(front,delayed,.67+.17*variation) + .16*(delayed-release);
                    // The wake can trail the swimmer without pulling stems back
                    // towards the body. Soften the projection over the centreline.
                    float2 away = p.xz - body.xz;
                    away *= rsqrt(.025+dot(away,away));
                    middle += midPush - away*min(0,dot(away,midPush));
                    tip += tipPush - away*min(0,dot(away,tipPush));
                }
                return float4(LimitPressure(middle),LimitPressure(tip));
            }

            float3 StemTangent(float3 axis, float2 drift, float2 lag, float4 pressure, float h)
            {
                float2 lean = drift + lag*(h*h-.27);
                float2 push = lerp(pressure.xy,pressure.zw,h*h);
                float2 bend = lean * (h*(2-h)) + push * smoothstep(0,.86,h);
                return normalize(axis + float3(bend.x,0,bend.y));
            }

            Varyings Vert(uint vertex : SV_VertexID, uint instance : SV_InstanceID)
            {
                uint cell = 2u * (_FirstCell + instance/_StemsPerCell);
                float4 origin = _AlgaeCells[cell];
                float4 heights = _AlgaeCells[cell+1];
                uint stem = instance%_StemsPerCell;
                float2 key = origin.xy + float(stem)*float2(4.719,8.351);
                // A staggered lattice continues across cells. A cyclic shift changes
                // the LOD order per cell without changing the full set of sites.
                float n = max(1.0,_FullStemCount);
                float pitch = round(sqrt(n));
                float slot = fmod(float(stem) + floor(MeadowHash(origin.xy)*n),n);
                float phase = fmod(n,pitch)==0 ? .5*pitch : .5;
                float2 site = frac((slot*float2(1,pitch)+float2(.5,phase))/n);
                float2 jitter = float2(MeadowHash(key+13.1),MeadowHash(key+71.7))-.5;
                float2 f = clamp(site + jitter*(.23*rsqrt(n)),.01,.99);
                float2 xz = origin.xy + f*origin.z;
                float bed = f.x+f.y <= 1
                    ? heights.x + dot(f,heights.yz-heights.xx)
                    : heights.w + dot(1-f,heights.zy-heights.ww);
                float3 root = float3(xz.x,bed+.018,xz.y);
                // The draw count only decodes the cell. Rank uses the original population
                // so a neighbouring stem disappearing cannot resize this one.
                float rank = (float(stem)+.5)/max(1.0,_FullStemCount);
                float endDistance = 65.0-45.0*rank;
                float emergence = 1-smoothstep(endDistance*.75,endDistance,distance(root,_WorldSpaceCameraPos));
                Varyings o = (Varyings)0;
                // Collapsed triangles still need a valid homogeneous divisor.
                o.position.w = 1;
                if (emergence <= 0) return o;
                float growth = AnemoneGrowth(ReefDensity(xz));
                if (growth <= MeadowHash(key+17.35)) return o;
                float2 slope;
                float bank = PolypBank(xz,slope);
                float maturity = MeadowHash(key+4.35);
                float crown = smoothstep(.07,.98,bank);
                // Establish a low fringe before the canopy rises. Width is independent of paint.
                float canopy = smoothstep(.44,1.0,growth);
                float length = lerp(lerp(.235,.34,crown),lerp(.34,1.18,crown),canopy)*lerp(.74,1.14,maturity);
                float width = lerp(.053,.09,MeadowHash(key+8.6))*lerp(.72,1.1,maturity);
                uint ring = vertex/6u;
                uint side = vertex%6u;
                float2 eddy;
                float2 drift = WaterCurrent(xz,_Time.y,eddy);
                float angle = MeadowHash(key+5.19)*6.2831853;
                float3 outward = float3(cos(angle),0,sin(angle));
                float3 axis = normalize(float3(0,1,0)+outward*(.12+.25*(1-crown)));
                float variation = MeadowHash(key+.37);
                // Neighbours share most of their response time. The small flutter
                // and the unforced current still vary independently per stem.
                float4 pressure = StemPressure(root+float3(0,.62*length,0),lerp(bank,variation,.25));
                float contact = saturate(dot(pressure,pressure)*.78);
                pressure *= lerp(2.95,3.15,maturity);
                float flutter = sin(_Time.y*(1.08+.44*variation)+angle);
                drift = drift*(.84+.32*maturity) - .64*slope;
                float2 lag = .72*eddy + .42*float2(-drift.y,drift.x) + outward.xz*(.71*flutter+.66);
                drift *= 1-.50*contact;
                float3 joint = root, middle = root, tip = root;
                length *= emergence;
                width *= emergence;

                // Bend the tangent before integrating each fixed-length span.
                [unroll]
                for (uint k=0; k<7; k++)
                {
                    float3 span = StemTangent(axis,drift,lag,pressure,(k+.5)/7.0)*(length/7.0);
                    tip += span;
                    if (k<ring) joint = tip;
                    if (k==3) middle = tip;
                }

                float h = saturate(ring/7.0);
                float3 tangent = StemTangent(axis,drift,lag,pressure,h);
                [branch] if (_ContactCount > 0)
                {
                    // Constrain both the belly and tip, but compress the whole
                    // curve together. Independent ring clamps can fold it inside out.
                    float scale = min(ContactScale(middle, root.y, width*1.09),
                                      ContactScale(tip, root.y, width*1.15));
                    joint.y = root.y + (joint.y-root.y)*scale;
                    tangent = normalize(float3(tangent.x,tangent.y*max(.12,scale),tangent.z));
                }
                // Stagger adjacent cap rings by half a side. The end-on outline
                // is rounder without adding vertices to the shared topology.
                float capRing = max(0.0,float(ring)-7.0);
                float theta = (float(side)-.5*capRing)*1.04719755 + angle;
                // Shortest-arc rotation from the rest axis to the moving tangent.
                float3 turn = cross(axis,tangent);
                float3 rest = normalize(outward-axis*dot(axis,outward));
                float3 sideAxis = rest + cross(turn,rest) + cross(turn,cross(turn,rest))/(1+dot(axis,tangent));
                float3 radial = sideAxis*cos(theta)-cross(tangent,sideAxis)*sin(theta);
                float capAngle = capRing*.39269908;
                float capRise, capRadius;
                sincos(capAngle,capRise,capRadius);
                // Widen linearly along the stem. h stays at 1 across the rounded cap.
                float radius = width * (1.0 + .15 * h);
                o.normal = radial*capRadius + tangent*capRise;
                float3 p = joint + radius*o.normal;
                o.height = .93*h+.07*capRise;
                // Neighbours share a colour family. Individual tips vary subtly.
                float mood = MeadowNoise(xz*.16+float2(39.5,-18.7));
                // Reuse the continuous current field. Neighbouring stems catch
                // the same wash of light without pulsing in lockstep.
                float wash = smoothstep(-.55,.80,dot(eddy,float2(.58,-.42))+.34*(maturity-.5)+.24*bank);
                // Project the whole diameter at the root, including LOD shrink.
                // All rings use the same footprint even as the tip swings.
                float pixels = width * GetScaledScreenParams().y * abs(UNITY_MATRIX_P._m11)
                    / max(.001,abs(TransformWorldToHClip(root).w));
                o.variation = float3(saturate(.74*mood+.26*variation),wash,smoothstep(1.2,6.0,pixels));
                o.density = growth;
            #else
            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(v.position);
                float3 root = TransformObjectToWorld(v.root);
                o.density = ReefDensity(root.xz);
                o.variation = half3(frac(v.motion.y*.618),.5h,1);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.height = v.motion.x;
            #endif
                o.position = TransformWorldToHClip(p);
                o.world=p;
                o.fog = ComputeFogFactor(o.position.z);
                o.view = GetWorldSpaceNormalizeViewDir(p);

                return o;
            }

            half SurfaceFacing(Varyings i)
            {
                half3 n = normalize(i.normal);
                float3 view = normalize(i.view);
                half facing = saturate(dot(n,view));
                return facing;
            }

        ENDHLSL
        Cull Back
        ZWrite On
        Blend Off
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            half4 Depth(Varyings i):SV_Target { clip(i.density-.025h); return 0; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment DepthNormals
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 DepthNormals(Varyings i):SV_Target
            {
                clip(i.density-.025h);
                float3 n = normalize(i.normal);
                #if defined(_GBUFFER_NORMALS_OCT)
                    return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n)*.5+.5)),0);
                #else
                    return half4(n,0);
                #endif
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            half4 Frag(Varyings i):SV_Target
            {
                clip(i.density - .025h);
                half surfaceFacing = SurfaceFacing(i);
                half h = saturate(i.height);
                half warm = smoothstep(.26h,.74h,i.variation.x);
                half wash = i.variation.y;
                half3 n = normalize(i.normal);
                half tipBlend = smoothstep(.52h,.97h,h);
                // Approximate the light path through a translucent cylinder.
                // Fade the inner stripe before the dome so it never reads as
                // a separate white bead. Keep depth writes for water refraction.
                half core = surfaceFacing*surfaceFacing;
                half gold = (1-smoothstep(.20h,.68h,h))*(.18h+.82h*core);
                half3 skin = lerp(half3(.235,.105,.58),half3(.69,.135,.43),warm);
                half3 veil = lerp(half3(.37,.34,.94),half3(1.0,.34,.61),warm);
                half3 inner = lerp(half3(.86,.365,.89),half3(1.26,.52,.57),warm);
                half3 tint = lerp(skin,veil,.63h*tipBlend);
                tint = lerp(tint,inner,core*(.66h-.48h*tipBlend));
                tint = lerp(tint,half3(2.12,.96,.335),gold);
                half3 foot = lerp(half3(.47,.23,.46),half3(.73,.32,.40),warm);
                tint = lerp(foot,tint,smoothstep(.035h,.28h,h));

                // Backlit edges shift towards opal blue or peach as the
                // current turns each stem. Avoid sharp moving specular points.
                half3 sun = GetMainLight().direction;
                half wrap = saturate(.62h + .38h*dot(n,sun));
                half through = saturate(.5h-.5h*dot(normalize(i.view),sun));
                half rim = (1-surfaceFacing)*(1-surfaceFacing);
                half3 sheen = lerp(half3(.34,.56,.91),half3(.94,.51,.38),warm);
                tint *= .67h+.24h*wrap+.09h*h;
                tint += sheen * rim * (.26h+.32h*through) * smoothstep(.04h,.72h,h);
                half3 scatter = lerp(half3(.355,.305,.57),half3(.60,.315,.275),warm);
                tint += scatter * ((.18h*through+.58h*wash*wash)*tipBlend);
                #if defined(_PROCEDURAL_ANEMONE)
                {
                    // Keep the actual silhouette even where the cap shading is softened.
                    half inward = smoothstep(0.0h,.92h,surfaceFacing);
                    half shell = lerp(.025h,.16h,inward) * (1.0h-.45h*tipBlend);
                    half minimumLight = lerp(shell,.56h,smoothstep(.08h,.90h,gold) * inward);
                    half3 lighting = PaintedMeadowLight(i.world);
                    tint *= max(lighting, minimumLight);
                    // Below a few pixels the core and rim cannot be resolved.
                    // Keep the colony colour and a soft warm base instead of
                    // sampling individual bright stripes through moving gaps.
                    half3 bankTint = lerp(skin,veil,.55h) + scatter*(.18h+.18h*wash);
                    half base = 1-smoothstep(.08h,.82h,h);
                    bankTint = lerp(bankTint,half3(.96,.47,.53),.46h*base);
                    bankTint *= max(lighting,.087h+.067h*base);
                    tint = lerp(bankTint,tint,i.variation.z);
                }
                #endif
                return half4(MixFog(tint,i.fog), 1);
            }

            ENDHLSL
        }
    }
}
