Shader "PearlTide/Firefly Cove/Luminous tide"
{
    Properties {
        [HDR] _Glow("Cobalt crest",Color)=(.004,.51,1.32,1)
        _ContactGlow("Water contact glow intensity",Range(0,6))=2.8
        _Travel("Shallow plankton travel (metres)", Range(0,8))=5.6
        _CrestWidth("Glow rim half-width (metres)", Range(.12,1.6))=.58
        _CrestScallop("Glow rim scallop (metres)", Range(0,2.5))=1.1
        _CrestArcSpacing("Crest arc spacing (metres)", Range(4,32))=16
        _TrailLength("Glow trail length (metres)", Range(0,7))=3.8
        _VioletDistance("Full violet distance behind crest (metres)", Range(.2,8))=3
        _JunctionStretch("Arc junction stretch", Range(1,3))=2
        [HideInInspector] _FoamWidth("Lagoon foam width", Float)=.32
        [HideInInspector] _FoamStrength("Lagoon foam strength", Float)=.85
        [HideInInspector] _FireflySurfHistory("Transported surf",2D)="black"{}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+50" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex WaterVertex
            #pragma fragment frag
            #include "Assets/PearlTide/Scenery/new water/Shaders/GoodWaterWaves.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "FireflyPlankton.hlsl"
            float4 _Glow;
            float2 _WadingOffset;
            int _WadingWakePointCount;
            float4 _WadingWakePath[17];
            float _Travel, _ContactGlow;
            float _CrestWidth, _CrestScallop, _CrestArcSpacing, _TrailLength, _VioletDistance;
            float _JunctionStretch;
            TEXTURE2D(_SandElevation); SAMPLER(sampler_SandElevation);
            TEXTURE2D(_FireflySurfHistory); SAMPLER(sampler_FireflySurfHistory);
            float _HasSandElevation;
            float2 WavePhaseGradient(float h, float hx, float hz, float2 beach)
            {
                // The height taps are one world metre apart. Differentiate the same phase as GoodWater.
                return 2.3*float2(hx-h,hz-h)+float2(.052,.023+.65*.071*cos(.071*beach.y));
            }

            // Vary the edge along its tangent. Islands of noise across the normal detach bright dots.
            float CrestArch(float along, float clock, out float t, out float lean, out float size)
            {
                float p = along/max(_CrestArcSpacing,.1);
                // Move the knots themselves. The slow variation lets neighbouring arches
                // overtake their old troughs at slightly different rates.
                p -= .22*clock + .14*sin(.78*clock+1.35*p);
                float cell = floor(p);
                const float knotJitter = .36;
                float knot = cell+knotJitter*FireflyHash(float2(cell,7.3));
                if (p<knot) cell -= 1;
                float left = cell+knotJitter*FireflyHash(float2(cell,7.3));
                float right = cell+1+knotJitter*FireflyHash(float2(cell+1,7.3));
                t = (p-left)/(right-left);
                lean = FireflyHash(float2(cell,19.6))-.5;
                t += 1.2*lean*t*(1-t);
                size = FireflyHash(float2(cell,3.9));
                return .5-.5*cos(6.2831853*t);
            }

            float4 CrestArc(float along, float clock, float passageClock, out float2 junctionCoords)
            {
                float t,lean,size;
                float arch = CrestArch(along,clock,t,lean,size);
                // The break peels across the arc. Bring the lip forward while it is visible,
                // then dissolve it before starting the next roll at the back.
                float turn = frac(_GWTime*lerp(.54,.78,size)+lean+.29*t);
                float lift = arch*smoothstep(0,.24,turn)*(1-smoothstep(.63,.99,turn));
                float travel = lerp(-.48,1.30,smoothstep(.08,.74,turn));
                float liveCap = arch*lerp(.38,1,size);
                float depositedArch = CrestArch(along,passageClock,t,lean,size);
                // Live arch height locates the blue lip. Deposited phase locates each side of a join.
                junctionCoords = float2(arch,t);
                return float4(liveCap,lift*travel,lift,depositedArch*lerp(.38,1,size));
            }

            // Rim and tail coverage, metres behind the live lip, and local full-violet distance.
            float4 CrestProfile(float2 beach, float2 inland, float phaseSlope, float age, float wave)
            {
                float behind = age*6.2831853/max(phaseSlope,.001);
                float2 seed = beach+wave*float2(2.71,-1.83);
                float2 bankUV = seed*.48;
                float lobe = .5*(FireflyNoise(bankUV)+FireflyNoise(bankUV-.48*inland));
                float2 tangent = float2(-inland.y,inland.x);
                // Blend fixed world axes so turning shorelines do not spin the pattern.
                float sector = dot(tangent,tangent)>.001 ? atan2(tangent.y,tangent.x)*1.2732395 : 0;
                float s,c;
                sincos(floor(sector)*.78539816,s,c);
                float2 axis = float2(c,s);
                float2 nextAxis = .70710678*float2(c-s,s+c);
                const float phaseRate = 1.48; // radians per wave-clock second in FireflyWavePhase
                float period = 6.2831853/phaseRate;
                float clock = _GWTime-wave*period;
                // At a fixed water position this is constant for the entire passing swell.
                float passageClock = clock-age*period;
                float2 coordsA, coordsB;
                float4 arcA = CrestArc(dot(seed,axis),clock,passageClock,coordsA);
                float4 arcB = CrestArc(dot(seed,nextAxis),clock,passageClock,coordsB);
                float blend = smoothstep(0,1,frac(sector));
                float4 arc = lerp(arcA,arcB,blend);
                float liveJunction = exp2(-8*lerp(coordsA.x,coordsB.x,blend));
                float cap = arc.x;
                behind += (.16*(lobe-.5)-.42)*_CrestScallop;
                float width = _CrestWidth*lerp(.68,1.24,cap);
                // Limit the lip excursion on slow-breaking sections. Leave its fixed wake below.
                float advance = arc.y*min(1.6*width+.42*_CrestScallop,.35/max(phaseSlope,.001));
                float lipDistance = behind+1.35*cap*_CrestScallop+advance;
                float frontWidth = width*(.42-.10*arc.z);
                float backWidth = width+.55*max(0,advance);
                float rimWidth = lerp(frontWidth,backWidth,smoothstep(-width,.35*width,lipDistance));
                float filtered = max(rimWidth,min(.5*fwidth(lipDistance),2*backWidth));
                float d = lipDistance/filtered;
                float rim = (rimWidth/filtered)*rcp(1+d*d)*(1-smoothstep(1.8,3.3,abs(d)));
                float2 strandUV = (seed+tangent*(lobe-.5)*.85)*1.24;
                float strands = .5*(FireflyNoise(strandUV)+FireflyNoise(strandUV-.85*inland));
                float depositedCap = arc.w;
                float wakeDistance = behind+1.35*depositedCap*_CrestScallop;
                float wakeWidth = _CrestWidth*lerp(.68,1.24,depositedCap);
                float reach = _TrailLength*lerp(.42,1,smoothstep(.22,.79,.4*depositedCap+.3*lobe+.3*strands));
                // On a flat shelf a fast crest can cross the whole trail in a few frames.
                // Let the deposited light finish fading at that water position.
                float fadeSeconds = max(reach*phaseSlope/phaseRate,min(.30,reach*.16));
                float secondsSinceRim = max(wakeDistance,0)*phaseSlope/phaseRate;
                float u = saturate(secondsSinceRim/max(.001,fadeSeconds));
                float fade = rcp(1+2*u*u)*(1-smoothstep(.62,1,u));
                // Blend the longer plume by coverage instead of cutting a long lifetime into the short wake.
                float extraSeconds = (_JunctionStretch-1)*max(_TrailLength*phaseSlope/phaseRate,min(.30,_TrailLength*.16));
                float tip = secondsSinceRim/max(.001,fadeSeconds+extraSeconds);
                float taper = 1-exp2(-2*tip*tip);
                float bend = .12*(2*FireflyNoise(seed*.095+7.3)-1)*taper;
                float2 lateral = sin(3.141593*(float2(coordsA.y,coordsB.y)-bend));
                float lateralSq = lerp(lateral.x*lateral.x,lateral.y*lateral.y,blend);
                float breadth = lerp(.58,.19,taper);
                float plume = exp2(-lateralSq/(breadth*breadth)-2.2*tip*tip)/(1+1.3*tip*tip);
                float extraWeight = 1-exp2(-3*extraSeconds/max(.001,fadeSeconds));
                float folds = lerp(1,smoothstep(.22,.78,strands),smoothstep(.05,.85,u));
                float coverage = fade*(.22+.78*folds);
                coverage += (1-coverage)*plume*extraWeight*lerp(.62,1,strands);
                float tail = smoothstep(0,wakeWidth,wakeDistance)*coverage*lerp(.70,1.22,depositedCap);
                return float4(rim*(lerp(.75,1.2,cap)+.26*arc.z),tail,max(0,lipDistance),_VioletDistance*(1+(_JunctionStretch-1)*liveJunction));
            }

            // Trace back through the rotating current for the lifetime of this swell.
            float2 WaveDisplacement(float2 beach, float2 direction, float phase, float cycle)
            {
                float seconds = 1.8*cycle;
                float uprush = smoothstep(.06,.76,cycle)-.16*smoothstep(.74,1,cycle);
                float2 advance = direction*(_Travel*uprush);
                float2 flow = FireflyCurrent(beach,_GWTime,direction,phase);
                float2 midpoint = beach-.5*(advance+seconds*flow);
                float2 midFlow = FireflyCurrent(midpoint,_GWTime-.5*seconds,direction,phase+.74*seconds);
                return advance+seconds*midFlow;
            }

            // Inverse rigid rotation about each bank keeps individual discs circular.
            float2x2 MoteRotation(float angle)
            {
                float s,c;
                sincos(angle,s,c);
                return float2x2(c,-s,s,c);
            }

            float2 MovingMotes(float2 p, float2x2 metric, float span)
            {
                const float spacing = 6;
                float2 grid = p/spacing;
                float2 baseCell = floor(grid);
                float2 blend = smoothstep(.22,.78,frac(grid));
                float2 light = 0;
                [loop] for (int j=0;j<4;j++)
                {
                    float2 corner = float2(j%2,j/2);
                    float2 weights = lerp(1-blend,blend,corner);
                    float weight = weights.x*weights.y;
                    if (weight<=0) continue;
                    float2 anchor = (baseCell+corner)*spacing;
                    float2 beach = anchor-_BeachOrigin.xy;
                    float2 uv = SandHistoryUV(anchor);
                    float h = SAMPLE_TEXTURE2D_LOD(_BeachHeight,sampler_BeachHeight,uv,0).r;
                    float hx = SAMPLE_TEXTURE2D_LOD(_BeachHeight,sampler_BeachHeight,uv+float2(_ShoreRegion.z,0),0).r;
                    float hz = SAMPLE_TEXTURE2D_LOD(_BeachHeight,sampler_BeachHeight,uv+float2(0,_ShoreRegion.w),0).r;
                    float2 gradient = WavePhaseGradient(h,hx,hz,beach);
                    float2 inland = gradient*rsqrt(max(dot(gradient,gradient),1e-6));
                    float phase = FireflyWavePhase(h,beach,_GWTime);
                    float clock = .78-phase/6.2831853;
                    float cycle = frac(clock), wave = floor(clock);
                    float2 seed = baseCell+corner+wave*float2(2.71,-4.19);
                    float speed = lerp(.71,1.24,FireflyHash(seed+3.7));
                    float2 travel = inland*_Travel-WaveDisplacement(beach,inland,phase,cycle)*speed;
                    float turn = (2*FireflyHash(seed-8.6)-1)*1.45*smoothstep(.08,.91,cycle);
                    float2x2 upperTurn = MoteRotation(turn), lowerTurn = MoteRotation(turn*.63);
                    float2 upper = anchor + mul(p-anchor+travel,upperTurn);
                    float2 lower = anchor + mul(p-anchor+travel*.60,lowerTurn) + float2(4.1,-2.9);
                    // Undo pigment rotation before measuring the footprint on the water.
                    float2x2 upperMetric = mul(metric,upperTurn);
                    float2x2 lowerMetric = mul(metric,lowerTurn);
                    light += weight*float2(FireflyMotes(upper,upperMetric,span,cycle,false,wave,1,true),
                                           FireflyMotes(lower,lowerMetric,span,cycle,false,wave,1,true));
                }
                return light;
            }
            float ShoreFoamDepth(Varyings i, float depth)
            {
                float2 uv = SandHistoryUV(i.world.xz);
                if (_HasSandElevation > 0 && all(uv > 0) && all(uv < 1))
                {
                    float ground = SAMPLE_TEXTURE2D_LOD(_SandElevation,sampler_SandElevation,uv,0).r;
                    if (ground < 50000) depth = max(0,i.world.y-ground);
                }
                return depth;
            }
            float WaveFoamCoverage(Varyings i, float depth)
            {
                if (_FoamRelief <= 0)
                {
                    float coverage = saturate(_FoamStrength*LagoonFoam(i,depth).x);
                    return coverage;
                }
                float2 beach = i.world.xz-_BeachOrigin.xy;
                float wash = CloudWash(beach,depth,_FoamWidth,i.coast,_WaveScale);
                float coverage = saturate(_FoamStrength*wash);
                return SandcastleFoam(beach,coverage);
            }
            float ContactPigment(float2 p)
            {
                float patches = FireflyNoise(p*1.7 + .46*FireflyCurl(p*.75+float2(.06,-.04)*_GWTime));
                return smoothstep(.23,.77,patches);
            }
            float3 VioletPigment()
            {
                return float3(.24*_Glow.b+.5*_Glow.r,.25*_Glow.g,1.12*_Glow.b);
            }
            float VioletMix(float metresBehind, float fullVioletDistance)
            {
                return smoothstep(.12*fullVioletDistance,fullVioletDistance,metresBehind);
            }
            float WakeDistanceBehind(float2 waterXZ)
            {
                float nearest=1e20, travelled=0, behind=0;
                [loop] for (int j=1;j<_WadingWakePointCount;j++)
                {
                    float2 start=_WadingWakePath[j-1].xy;
                    float2 segment=_WadingWakePath[j].xy-start;
                    float sq=dot(segment,segment);
                    if (sq<1e-6) continue;
                    float t=dot(waterXZ-start,segment)/sq;
                    float2 separation=waterXZ-start-saturate(t)*segment;
                    float gap=dot(separation,separation);
                    float lengthMetres=sqrt(sq);
                    if (gap<nearest)
                    {
                        nearest=gap;
                        behind=travelled+lengthMetres*(j==_WadingWakePointCount-1 ? max(0,t) : saturate(t));
                    }
                    travelled+=lengthMetres;
                }
                return behind;
            }
            // Resolve short-wave relief per pixel on the displaced water mesh.
            float3 SurfaceNormal(float3 macro, float2 contactSlope, float2 shoalSlope)
            {
                float3 perturbation=float3(shoalSlope.x-contactSlope.x,0,shoalSlope.y-contactSlope.y);
                return normalize(macro+perturbation-macro*dot(macro,perturbation));
            }

            // Measure a disc in metres along the local surface. Pixel footprint only
            // filters tiny discs, so a low camera naturally foreshortens visible ones.
            float2x2 SurfaceDiscMetric(float2 p, float3 n, out float span)
            {
                float2 g=n.xz/max(.2,abs(n.y));
                float k=rcp(1+sqrt(1+dot(g,g)));
                float2x2 metric=float2x2(1+k*g.x*g.x,k*g.x*g.y,k*g.x*g.y,1+k*g.y*g.y);
                span=max(length(mul(metric,ddx(p))),length(mul(metric,ddy(p))));
                return metric;
            }
            // Light leaving the surface loses transmission towards grazing angles.
            float SurfaceTransmission(float3 normalWS, float3 view)
            {
                float grazing=1-saturate(abs(dot(normalWS,view)));
                float grazing2=grazing*grazing;
                return 1-.55*grazing2*grazing2*grazing;
            }
            float3 ContactLight(Varyings i, float night, out float2 contactSlope)
            {
                contactSlope=0;
                if (night<=0 || _ContactGlow<=0 || (_ContactCount==0 && _WadingGrid.z==0)) return 0;
                float persistence=.5;
                if (_ContactCount>0 && all(i.world.xz>=_ContactBounds.xy) && all(i.world.xz<=_ContactBounds.zw))
                {
                    float2 flow=i.world.xz+float2(.08,-.045)*_GWTime;
                    persistence=smoothstep(.12,.88,FireflyNoise(flow*.57+.15*FireflyCurl(flow*.31)));
                }
                float4 ripple = ContactWave(i.world.xz,true,persistence,contactSlope);
                float froth = ripple.w;
                // A soft luminous crest and shaded trough keep the wave legible at grazing angles.
                float crest = max(0,ripple.x) * saturate(25*length(ripple.yz));
                float churn = froth + .31*length(ripple.yz) + 1.2*crest;
                float3 normalWS=SurfaceNormal(normalize(i.normal),contactSlope,0);
                if (churn<=0) return 0;
                // Wading makes small displacements. Let weak flanks glow blue as fresh froth flares cyan.
                // Broad moving patches change how long the weaker wave flanks stay visible.
                // Keep the crest continuous and leave the geometric wave speed untouched.
                float threshold = lerp(.035,.003,smoothstep(.14,.86,persistence));
                float response = churn/(lerp(.18,.088,persistence)+churn)*smoothstep(0,threshold,churn);
                float fresh = froth/(.11+froth);
                float2 patchUV=(i.world.xz-_WadingGrid.xy)*_WadingGrid.z;
                float2 margin=min(patchUV,1-patchUV);
                float weight=smoothstep(0,16*_WadingGrid.w*_WadingGrid.z+1e-6,min(margin.x,margin.y));
                // Crossfade the sampled patterns at the grid rim. Interpolating the
                // coordinates would stretch the pattern as the accumulated water offset grows.
                float pigment=0;
                if (weight<1) pigment+=(1-weight)*ContactPigment(i.world.xz);
                if (weight>0) pigment+=weight*ContactPigment(i.world.xz-_WadingOffset);
                float plankton = lerp(.52,1,FireflyColony(i.world.xz))*lerp(.62,1,pigment);
                float3 blue = _Glow.rgb*float3(.65,.70,1.18);
                float violet=0;
                if (weight>0 && _WadingWakePointCount>=2)
                {
                    violet=VioletMix(WakeDistanceBehind(i.world.xz-_WadingOffset),.55*_VioletDistance);
                    // An independent splash can overlap the player's grid.
                    if (_ContactCount>0)
                    {
                        float4 local=SAMPLE_TEXTURE2D_LOD(_WadingHeight,sampler_WadingHeight,patchUV,0);
                        violet*=saturate(local.w/max(.0001,churn));
                    }
                }
                float3 tail=VioletPigment();
                float3 light=lerp(lerp(blue,float3(.055,1.24,1.65),fresh),tail*lerp(1,1.3,fresh),violet);
                float3 view=GetWorldSpaceNormalizeViewDir(i.world);
                float facing=dot(normalWS,view);
                float face = dot(-ripple.yz,view.xz);
                float relief = lerp(1,clamp(.53 + 2.4*face,.12,1.08),
                    saturate(12*length(ripple.yz)));
                return light*relief*response*plankton*_ContactGlow*night*SurfaceTransmission(normalWS,view)*lerp(.55,1,smoothstep(-.12,.12,facing));
            }
            half4 frag(Varyings i):SV_Target
            {
                float night = FireflyDarkness();
                if (WaterCutEdgeDistance(i.world,.34)<=0) discard;
                float2 contactSlope;
                half4 contact = half4(ContactLight(i,night,contactSlope),0);
                float2 uv=(AuthoredShoreXZ(i.world.xz)+float2(64,32))/128;
                float2 beach = i.rest-_BeachOrigin.xy;
                if (any(uv < 0) || any(uv > 1)) return contact;
                float floorY=SAMPLE_TEXTURE2D_LOD(_BeachHeight,sampler_BeachHeight,uv,0).r;
                float depth = ShoreFoamDepth(i,max(0,i.world.y - _SeaLevel - floorY));
                float shelf = smoothstep(0,.035,depth)*(1-smoothstep(1.1,3.1,depth));
                float2 mapMargin=min(uv,1-uv);
                float depthConfidence=smoothstep(0,.025,min(mapMargin.x,mapMargin.y));
                contact *= lerp(1,smoothstep(.002,.05,depth),depthConfidence);
                if (shelf <= 0) return contact;
                float time = _GWTime;
                // Same phase as GoodWater's terrain-driven breaker. Travel increases
                // on the incoming bore, then holds while this packet disappears.
                float phase = FireflyWavePhase(floorY,beach,time);
                float waveClock = .78-phase/6.2831853;
                float cycle = frac(waveClock);
                float wave = floor(waveClock);
                float foam = WaveFoamCoverage(i,depth);
                float2 patchUV = beach*.24 + wave*float2(2.71,-1.83);
                float crestPeak = .53+.085*(FireflyNoise(patchUV*.62)-.5);
                float fadeStart = crestPeak+.055*FireflyNoise(patchUV);
                float fadeLength = lerp(.14,.32,FireflyNoise(patchUV*1.37+13.6));
                float crest = smoothstep(crestPeak-.06,crestPeak,cycle)*(1-smoothstep(fadeStart,fadeStart+fadeLength,cycle));
                float3 eye = GetCameraPositionWS();
                bool below = eye.y < i.world.y;
                float wake = SAMPLE_TEXTURE2D(_FireflySurfHistory,sampler_FireflySurfHistory,uv).g;
                float clearWater = 1-foam;
                float tail = smoothstep(.022,.58,wake)*lerp(.27,1,FireflyNoise(beach*1.06));
                // The stock material already draws the breaker and its landing.
                // A small scattering term shows only the transported foam behind it.
                float foamAlpha = below ? 0 : .36*tail*clearWater*shelf*(1-crest)*smoothstep(.04,.20,depth);
                Light sun = GetMainLight();
                half3 foamLight = max(SampleSH(i.normal),0)+sun.color*saturate(dot(i.normal,sun.direction));
                half4 residual = half4(SandcastleFoamColor*foamLight*foamAlpha,foamAlpha);
                if (night <= 0) return residual;
                float visibleFoam = below ? 0 : foam*shelf;
                residual.rgb += FireflyFoamGlow*night*(visibleFoam+foamAlpha);
                float tailEnd = .80+.5*fadeLength;
                // Neither moving glow term can contribute outside these phase bounds.
                // Keep foam, deposited light and swimmer contact in the result.
                float earliestPeak = crestPeak-.06-.015;
                if (cycle<=earliestPeak-.13 || cycle>=tailEnd) return residual+contact;
                float2 stepUV = _ShoreRegion.zw;
                float hx = SAMPLE_TEXTURE2D_LOD(_BeachHeight,sampler_BeachHeight,uv+float2(stepUV.x,0),0).r;
                float hz = SAMPLE_TEXTURE2D_LOD(_BeachHeight,sampler_BeachHeight,uv+float2(0,stepUV.y),0).r;
                float2 gradient = WavePhaseGradient(floorY,hx,hz,beach);
                float phaseSlope = max(length(gradient),.001);
                float2 inland = gradient/phaseSlope;
                float2 displacement = WaveDisplacement(beach,inland,phase,cycle);
                // Each incoming swell carries a different part of the pigment field.
                // Its origin changes only between waves, when the emission is zero.
                float2 sourceOffset = float2(FireflyHash(wave+float2(7,19)),FireflyHash(wave+float2(-11,4)))-.5;
                float2 sourceXZ = i.rest+smoothstep(.02,.28,depth)*(sourceOffset*16-displacement);
                float2 drifting = sourceXZ-_BeachOrigin.xy;
                float streak = FireflyNoise(drifting*1.06 + .85*FireflyNoise(drifting*.43));
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                float raw = SampleSceneDepth(screenUV);
                #if !UNITY_REVERSED_Z
                    raw = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
                #endif
                float3 hit = ComputeWorldSpacePosition(screenUV,raw,UNITY_MATRIX_I_VP);
                float visibleDepth = min(depth,max(0,i.world.y-(below ? eye.y : hit.y)));
                float patch = FireflyColony(sourceXZ);
                // When the water film runs out the top layer reaches its exact
                // wet-sand landing coordinates. It never slides seaward on retreat.
                float waterFilm = smoothstep(.016,.19,visibleDepth);

                float nearView = 1-smoothstep(20,65,distance(eye,i.world));
                float population = .25+.75*patch;
                // The travelling band and the foam at the waterline have distinct footprints.
                float pigment = FireflyPigment(sourceXZ,_Time.y);
                float3 light = 0;
                float span;
                float3 normalWS=SurfaceNormal(normalize(i.normal),contactSlope,ShoalRippleSlope(i,depth));
                float2x2 metric = SurfaceDiscMetric(i.rest,normalWS,span);
                if (nearView>0 && span<.58/2.32)
                {
                    float2 grains = 0;
                    if (waterFilm>0) grains = MovingMotes(i.rest,metric,span);
                    if (waterFilm<1)
                        grains.x = lerp(FireflyMotes(i.rest,metric,span,cycle,false,wave,1),grains.x,waterFilm);
                    light += nearView*population
                           * FireflyTint(float3(.22,.91,1.25)*grains.x + float3(.04,.30,.68)*grains.y,pigment);
                }
                float distant = lerp(1,.22,smoothstep(32,155,distance(eye,i.world)));
                float rim = (1-smoothstep(.28,.95,depth))*lerp(.48,1,patch);
                float3 foamLightEmission = FireflyTint(_Glow.rgb*float3(.45,.65,.68),pigment)*rim;
                if (!below) light = lerp(light,foamLightEmission,foam);
                float crestFlash = i.coast.x*saturate(_WaveScale*4)*lerp(.32,1,patch)*lerp(.60,1,streak)*max(waterFilm,foam);
                float3 flashColor = FireflyTint(_Glow.rgb*float3(.65,.91,1.18),pigment-.065);
                if (!below) light += flashColor*crestFlash*foam;
                // Local patches peak at slightly different points along the breaker.
                float peakPhase = crestPeak - .06 + .03*(streak-.5);

                float progress = saturate((cycle-peakPhase)/(tailEnd-peakPhase));
                // A rounded peak joins the inverse-square tail with zero slope.
                float x = progress*lerp(8.0,13.0,streak);
                float falloff = rcp(1.0+x*x)*(1.0-smoothstep(.8,1.0,progress));
                light *= smoothstep(peakPhase-.13,peakPhase,cycle)*falloff;
                // Use the original bank, peak timing and water coverage for the shaped emission.
                float4 profile = CrestProfile(beach,inland,phaseSlope,cycle-.47,wave);
                // Sample the light left at this position independently of the moving mote field.
                float2 depositXZ = i.rest + smoothstep(.02,.28,-floorY)*(sourceOffset*16-inland*_Travel*.65);
                float depositBank = FireflyColony(depositXZ);
                float depositPeak = crestPeak-.06;
                float window = smoothstep(depositPeak-.13,depositPeak-.07,cycle)*(1-smoothstep(lerp(depositPeak,tailEnd,.8),tailEnd,cycle));
                float strength = waterFilm*(.23*(.045+.955*depositBank)
                               + .8*i.coast.x*saturate(_WaveScale*4)*lerp(.32,1,depositBank));
                float3 rimColor = _Glow.rgb*float3(1.0,1.68,1.28);
                float3 blue = _Glow.rgb*float3(1.0,.85,1.35);
                float3 violet = VioletPigment();
                float violetMix = VioletMix(profile.z,profile.w);
                float3 blueLight = rimColor*profile.x+blue*profile.y;
                float3 violetLight = violet*(profile.x+profile.y);
                light += lerp(blueLight,violetLight,violetMix)*strength*window*(below ? 1 : clearWater);
                // The luminous lip has a shallow ridge; its violet wash has softer relief.
                // Convert screen derivatives of height (metres) to a gradient on the water surface.
                float relief=(.035*profile.x+.012*profile.y)*window*waterFilm*shelf;
                float3 dx=ddx(i.world), dy=ddy(i.world);
                float3 tx=cross(dy,normalWS), ty=cross(normalWS,dx);
                float det=dot(dx,tx);
                float3 slope=(tx*ddx(relief)+ty*ddy(relief))*det/(det*det+1e-14);
                normalWS=normalize(normalWS-slope*rsqrt(1+dot(slope,slope)));
                light *= SurfaceTransmission(normalWS,GetWorldSpaceNormalizeViewDir(i.world));
                float2 shoreMapMargin = min(uv,1.0-uv);
                light *= smoothstep(0,.025,min(shoreMapMargin.x,shoreMapMargin.y));
                if (below) light *= .37;
                return residual + half4(light*shelf*night*distant,0) + contact;
            }
            ENDHLSL
        }
    }
}
