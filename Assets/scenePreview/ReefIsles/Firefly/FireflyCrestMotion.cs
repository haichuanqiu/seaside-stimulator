using UnityEngine;
using static UnityEngine.Mathf;

namespace Seaside.ReefIsles
{
    // Track the zero contour of lipDistance in FireflyWater.CrestProfile. Differentiating
    // the signed distance avoids interpreting a change of colour or brightness as motion.
    internal sealed class FireflyCrestMotion
    {
        const float Tau = 2 * PI;
        const float PhaseRate = 1.48f;
        static readonly int WidthId = Shader.PropertyToID("_CrestWidth");
        static readonly int ScallopId = Shader.PropertyToID("_CrestScallop");
        static readonly int SpacingId = Shader.PropertyToID("_CrestArcSpacing");
        static readonly int TravelId = Shader.PropertyToID("_Travel");
        readonly GoodWater.GoodWaterSurface water;
        readonly Material tide;

        public FireflyCrestMotion(GoodWater.GoodWaterSurface water, Material tide)
        {
            this.water = water;
            this.tide = tide;
        }

        public Vector2 Velocity(Vector2 beach, Vector4 mapping, float time, float rate)
        {
            var uv = new Vector2(((beach.x-mapping.x)*mapping.z+64)/128, ((beach.y-mapping.y)*mapping.w+32)/128);
            if (uv.x<=0 || uv.x>=1 || uv.y<=0 || uv.y>=1) return Vector2.zero;

            var terrain = water.shoreElevations;
            float bed = terrain.GetPixelBilinear(uv.x,uv.y).r;
            float clock = WaveClock(beach,bed,time);
            float wave = Floor(clock);
            float cycle = clock-wave;

            // The passing swell has a finite window; old light deposited on the sand has no flow.
            Vector2 bank = beach*.24f + wave*new Vector2(2.71f,-1.83f);
            float peak = .53f+.085f*(Noise(bank*.62f)-.5f)-.06f;
            float end = .8f+.5f*Lerp(.14f,.32f,Noise(bank*1.37f+13.6f*Vector2.one));
            float window = Ramp(peak-.13f,peak-.07f,cycle)*(1-Ramp(Lerp(peak,end,.8f),end,cycle));
            if (window<=0) return Vector2.zero;
            // Offshore swimmers can be at the waterline several metres above the seabed.
            // Only the shallow shelf carries the moving luminous band in FireflyWater.
            Vector3 origin = water.transform.parent ? water.transform.parent.position : Vector3.zero;
            float depth = water.WaveOffset(new Vector3(origin.x+beach.x,water.MeanSeaLevel,origin.z+beach.y))-bed;
            float shelf = Ramp(0,.035f,depth)*(1-Ramp(1.1f,3.1f,depth));
            if (shelf<=0) return Vector2.zero;

            var shape = new Shape {
                width=tide.GetFloat(WidthId), scallop=tide.GetFloat(ScallopId),
                spacing=Max(.1f,tide.GetFloat(SpacingId)), wave=wave, mapping=mapping, terrain=terrain
            };
            var centre = shape.At(beach);
            float distance = shape.Distance(centre,time,out float width);
            float across = distance/Max(.001f,width); // positive behind the lip
            float coverage = shelf*window*Ramp(-3.3f,-1.8f,across);
            if (coverage<=0) return Vector2.zero;

            // The crest is a moving contour. Water behind it continues shoreward over
            // the material's travel distance for this passage, even after the contour has left.
            float passageSeconds = (end-peak)*Tau/PhaseRate;
            float rushSpeed = Min(PhaseRate/centre.slope,tide.GetFloat(TravelId)/passageSeconds);
            Vector2 rush = centre.inland*rushSpeed;
            float rimWeight = 1-Ramp(0,3.3f,across);
            if (rimWeight<=0) return rate*coverage*rush;

            // Keep the packet ID fixed across all taps, including either side of a phase wrap.
            const float dx=.06f, dt=.0125f;
            float change = (shape.Distance(centre,time+dt,out _) - shape.Distance(centre,time-dt,out _))/(2*dt);
            float x = shape.Distance(shape.At(beach+Vector2.right*dx),time,out _)
                    - shape.Distance(shape.At(beach-Vector2.right*dx),time,out _);
            float z = shape.Distance(shape.At(beach+Vector2.up*dx),time,out _)
                    - shape.Distance(shape.At(beach-Vector2.up*dx),time,out _);
            Vector2 gradient = new Vector2(x,z)/(2*dx);
            // D_t + velocity . grad(D) = 0. Use the shoreward flow where the contour normal is ill-defined.
            float g2 = gradient.sqrMagnitude;
            Vector2 lip = -change*gradient/Max(.0001f,g2);
            return rate*coverage*Vector2.Lerp(rush,lip,rimWeight*Ramp(0,.01f,g2));
        }

        struct Point
        {
            public Vector2 inland;
            public float clockAtZero, slope, lobe, alongA, alongB, axisMix;
        }

        struct Shape
        {
            public float width, scallop, spacing, wave;
            public Vector4 mapping;
            public Texture2D terrain;

            public Point At(Vector2 beach)
            {
                float u=((beach.x-mapping.x)*mapping.z+64)/128, v=((beach.y-mapping.y)*mapping.w+32)/128;
                float bed=terrain.GetPixelBilinear(u,v).r;
                float hx=terrain.GetPixelBilinear(u+mapping.z/128,v).r;
                float hz=terrain.GetPixelBilinear(u,v+mapping.w/128).r;
                Vector2 grad=2.3f*new Vector2(hx-bed,hz-bed)+new Vector2(.052f,.023f+.65f*.071f*Cos(.071f*beach.y));
                float slope=Max(.001f,grad.magnitude);
                Vector2 inland=grad/slope, tangent=new Vector2(-inland.y,inland.x);
                float sector=tangent.sqrMagnitude>.001f ? Atan2(tangent.y,tangent.x)*1.2732395f : 0;
                float angle=Floor(sector)*.78539816f;
                Vector2 axis=new Vector2(Cos(angle),Sin(angle));
                Vector2 next=.70710678f*new Vector2(axis.x-axis.y,axis.x+axis.y);
                Vector2 seed=beach+wave*new Vector2(2.71f,-1.83f);
                return new Point {
                    clockAtZero=WaveClock(beach,bed,0), slope=slope, inland=inland,
                    lobe=.5f*(Noise(seed*.48f)+Noise(seed*.48f-.48f*inland)),
                    alongA=Vector2.Dot(seed,axis), alongB=Vector2.Dot(seed,next), axisMix=Ramp(0,1,Frac(sector))
                };
            }

            public float Distance(Point p, float time, out float rimWidth)
            {
                float clock=time-wave*(Tau/PhaseRate);
                Vector3 arc=Vector3.Lerp(Arc(p.alongA,spacing,clock,time),Arc(p.alongB,spacing,clock,time),p.axisMix);
                float age=p.clockAtZero+time*(PhaseRate/Tau)-wave-.47f;
                float behind=age*Tau/p.slope+(.16f*(p.lobe-.5f)-.42f)*scallop;
                float w=width*Lerp(.68f,1.24f,arc.x);
                float advance=arc.y*Min(1.6f*w+.42f*scallop,.35f/p.slope);
                float d=behind+1.35f*arc.x*scallop+advance;
                rimWidth=Lerp(w*(.42f-.10f*arc.z),w+.55f*Max(0,advance),Ramp(-w,.35f*w,d));
                return d;
            }
        }

        static Vector3 Arc(float along, float spacing, float clock, float time)
        {
            float p=along/spacing;
            p-=.22f*clock+.14f*Sin(.78f*clock+1.35f*p);
            float cell=Floor(p);
            if (p<cell+.36f*Hash(cell,7.3f)) cell--;
            float left=cell+.36f*Hash(cell,7.3f), right=cell+1+.36f*Hash(cell+1,7.3f);
            float t=(p-left)/(right-left), lean=Hash(cell,19.6f)-.5f, size=Hash(cell,3.9f);
            t+=1.2f*lean*t*(1-t);
            float arch=.5f-.5f*Cos(Tau*t), turn=Frac(time*Lerp(.54f,.78f,size)+lean+.29f*t);
            float lift=arch*Ramp(0,.24f,turn)*(1-Ramp(.63f,.99f,turn));
            return new Vector3(arch*Lerp(.38f,1,size),lift*Lerp(-.48f,1.30f,Ramp(.08f,.74f,turn)),lift);
        }

        static float WaveClock(Vector2 p, float bed, float t) =>
            .78f-(2.3f*bed+.052f*p.x+.023f*p.y+.65f*Sin(.071f*p.y)-PhaseRate*t)/Tau;
        static float Frac(float x) => x-Floor(x);
        static float Ramp(float a,float b,float x) => SmoothStep(0,1,InverseLerp(a,b,x));

        static float Hash(float x,float y)
        {
            float a=Frac(x*.1031f), b=Frac(y*.11369f), c=Frac(x*.13787f);
            float d=a*(b+33.33f)+b*(c+33.33f)+c*(a+33.33f);
            return Frac(((a+d)+(b+d))*(c+d));
        }

        static float Noise(Vector2 p)
        {
            float x=Floor(p.x), y=Floor(p.y), fx=p.x-x, fy=p.y-y;
            fx=fx*fx*fx*(fx*(6*fx-15)+10);
            fy=fy*fy*fy*(fy*(6*fy-15)+10);
            return Lerp(Lerp(Hash(x,y),Hash(x+1,y),fx),Lerp(Hash(x,y+1),Hash(x+1,y+1),fx),fy);
        }
    }
}
