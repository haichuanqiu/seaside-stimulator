using System;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    // Flight mouths and the landing surface are derived from the same local sections.
    internal sealed class StairLandingLayout
    {
        internal readonly struct Section
        {
            public readonly Vector3 center, right;
            public Section(Vector3 center, Vector3 right) { this.center = center; this.right = right; }
            public Vector3 Edge(int side) => center + side * right;
        }

        sealed class Flight
        {
            public Vector3 a, b, c, d;
            public float startWidth, endWidth, width, entryAllowance, exitAllowance;
            public Vector3 startRight, endRight;
            public bool straight;
            // Sample by plan distance so adjacent risers have equal height, even on a cubic.
            readonly float[] distances = new float[33];
            public float Length => distances[^1];
            Vector3 Point(float t) => BezierPath.EvaluateCubic(a,b,c,d,t);
            public void Measure()
            {
                var previous = a;
                for (int i = 1; i < distances.Length; i++)
                {
                    var point = Point(i / (float)(distances.Length-1));
                    distances[i] = distances[i-1] + Flat(point-previous).magnitude;
                    previous = point;
                }
            }
            public Section At(float fraction)
            {
                if (straight) return new Section(Vector3.Lerp(a,d,fraction),Vector3.Lerp(startRight,endRight,fraction));
                float distance = fraction * Length;
                int i = Array.BinarySearch(distances,distance);
                i = Mathf.Clamp(i < 0 ? ~i : i,1,distances.Length-1);
                float t = (i-1 + Mathf.InverseLerp(distances[i-1],distances[i],distance)) / (distances.Length-1);
                if (fraction <= 0f) t = 0f;
                if (fraction >= 1f) t = 1f;
                var center = Point(t);
                center.y = Mathf.Lerp(a.y,d.y,fraction);
                var direction = Flat((1-t)*(1-t)*(b-a) + 2*t*(1-t)*(c-b) + t*t*(d-c));
                if (direction.sqrMagnitude < 1e-10f) direction = Flat(d-a);
                float halfWidth = Mathf.Max(Mathf.Lerp(startWidth,endWidth,fraction),
                    Mathf.Min(width, startWidth + distance, endWidth + Length-distance));
                var right = Vector3.Cross(Vector3.up,direction).normalized * halfWidth;
                if (fraction <= 0f) right = startRight;
                if (fraction >= 1f) right = endRight;
                return new Section(center,right);
            }
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x,0,v.z);
        readonly Flight[] flights;
        sealed class Landing
        {
            public Section entry, exit, front, back;
            public bool returning;
            public int turn;
            public float allowance;
            public Vector3? mirroredCorner;

            public Vector3 Edge(bool arriving,float t,int side)
            {
                var mouth = arriving ? entry.Edge(side) : exit.Edge(side);
                if (side==-turn && mirroredCorner.HasValue)
                    return Vector3.Lerp(mouth,mirroredCorner.Value,t);

                var other = arriving ? exit.Edge(side) : entry.Edge(side);
                var mid = (mouth+other)*.5f;
                if (!returning || side == turn) return Vector3.Lerp(mouth,mid,t);
                var depth = back.center-front.center;
                float length = depth.magnitude;
                float distance = t*(length+Vector3.Distance(mouth,mid));
                return distance <= length ? Vector3.Lerp(mouth,mouth+depth,distance/length)
                    : Vector3.MoveTowards(mouth+depth,mid+depth,distance-length);
            }
        }
        readonly Landing[] landings;
        static Vector3 Right(Vector3 forward) => Vector3.Cross(Vector3.up,forward);

        public StairLandingLayout(Vector3[] controls, int[] turns, float width)
        {
            int count = turns.Length;
            landings = new Landing[count];
            flights = new Flight[count-1];
            float half = width * .5f;
            for (int i=1;i<count-1;i++)
            {
                if (turns[i]==0) continue;
                var knot=controls[3*i];
                var before=Flat(knot-controls[3*i-3]);
                var after=Flat(controls[3*i+3]-knot);
                if (before.sqrMagnitude<1e-8f || after.sqrMagnitude<1e-8f) continue;
                landings[i]=MakeLanding(knot,before,after,turns[i],width,turns[i-1]!=0,turns[i+1]!=0);
            }
            for (int i=0;i<flights.Length;i++)
            {
                int k=3*i;
                var start=landings[i];
                var end=landings[i+1];
                var a=start?.exit.center ?? controls[k];
                var d=end?.entry.center ?? controls[k+3];
                bool straight=(start!=null || i==0) && (end!=null || i+1==count-1);
                var first=Flat(controls[k+1]-controls[k]);
                var last=Flat(controls[k+3]-controls[k+2]);
                var chord=Flat(d-a);
                float ratio=Mathf.Min(1f,chord.magnitude/Mathf.Max(.0001f,Flat(controls[k+3]-controls[k]).magnitude));
                var axis=chord.normalized;
                var f=new Flight { a=a,d=d,b=straight ? Vector3.Lerp(a,d,1f/3f) : a+first*ratio,
                    c=straight ? Vector3.Lerp(a,d,2f/3f) : d-last*ratio,straight=straight,width=half,
                    startRight=start?.exit.right ?? Right(straight || first==Vector3.zero ? axis : first.normalized)*half,
                    endRight=end?.entry.right ?? Right(straight || last==Vector3.zero ? axis : last.normalized)*half,
                    entryAllowance=start?.allowance ?? 0f,exitAllowance=end?.allowance ?? 0f };
                f.startWidth=f.startRight.magnitude;
                f.endWidth=f.endRight.magnitude;
                f.Measure();
                flights[i]=f;
            }
        }

        static Landing MakeLanding(Vector3 knot,Vector3 before,Vector3 after,int turn,float width,bool previousLanding,bool nextLanding)
        {
            float half=width*.5f;
            var u=before.normalized;
            var v=after.normalized;
            float room=Mathf.Min(before.magnitude*(previousLanding ? .45f : .9f),
                                 after.magnitude*(nextLanding ? .45f : .9f));
            var pad=new Landing();

            float dot=Mathf.Clamp(Vector3.Dot(u,v),-1f,1f);
            // Beyond 120 degrees, two lanes on the same face give room to turn back.
            if (dot < BezierStairNode.ReturnTurnDot)
            {
                var axis=(before-after).normalized;
                var side=Right(axis);
                float lateral=Vector3.Dot(before+after,side);
                pad.turn=Mathf.Abs(lateral)>.0001f ? (lateral>0 ? 1 : -1) : turn;
                float h=BezierStairNode.ReturnHalfWidth(width,before,after,axis);
                float separation=Mathf.Max(2*h,Mathf.Abs(lateral));
                var front=knot-axis*h;
                var lane=side*(pad.turn*separation*.5f);
                pad.entry=new Section(front-lane,side*h);
                pad.exit=new Section(front+lane,-side*h);
                pad.front=new Section(front,side*(separation*.5f+h));
                pad.back=new Section(knot+axis*h,pad.front.right);
                pad.returning=true;
                pad.allowance=h+separation*.5f;
            }
            else
            {
                float tangentHalf=Mathf.Sqrt((1f-dot)/(1f+dot));
                // Treat a numerically rotated quarter turn as a single shared inner corner.
                bool sharedInner=dot<=1e-6f;
                // On a shallow bend the landing can be shorter than it is wide. Leave run
                // for treads on both sides, including a span shared by two nearby landings.
                float depth = sharedInner ? room : Mathf.Min(room,
                    before.magnitude*(previousLanding ? .25f : .5f),after.magnitude*(nextLanding ? .25f : .5f));
                float h = tangentHalf > 0 ? Mathf.Min(half,depth/tangentHalf) : half;
                pad.allowance = sharedInner ? h*tangentHalf : Mathf.Min(half,depth);
                pad.entry=new Section(knot-u*pad.allowance,Right(u)*h);
                pad.exit=new Section(knot+v*pad.allowance,Right(v)*h);

                float cross=Vector3.Dot(v,Right(u));
                pad.turn=Mathf.Abs(cross)>1e-6f ? (cross>0f ? 1 : -1) : turn;
                pad.front=pad.entry;
                pad.back=pad.exit;
                if (sharedInner)
                {
                    // For a quarter turn or wider, reflect the shared inner corner across
                    // the line between the two outer lips. Shallower turns simply join the lips.
                    var outerEntry=pad.entry.Edge(-pad.turn);
                    var outerExit=pad.exit.Edge(-pad.turn);
                    var axis=(outerExit-outerEntry).normalized;
                    var across=pad.entry.Edge(pad.turn)-outerEntry;
                    var corner=outerEntry+2f*Vector3.Dot(across,axis)*axis-across;
                    pad.mirroredCorner=corner;
                    pad.back=new Section((outerExit+corner)*.5f,(outerExit-corner)*(.5f*pad.turn));
                }
            }
            return pad;
        }

        public Vector3 FlightPoint(int span,float t) => flights[span].At(t).center;
        internal float FlightLength(int span) => flights[span].Length;

        public Vector3 EdgePoint(int span, float t, int side)
        {
            var f=flights[span];
            float distance=t*(f.entryAllowance+f.Length+f.exitAllowance);
            if (distance<f.entryAllowance) return landings[span].Edge(false,1f-distance/f.entryAllowance,side);
            distance-=f.entryAllowance;
            if (distance<=f.Length || f.exitAllowance==0f)
                return f.At(Mathf.Clamp01(distance/Mathf.Max(.00001f,f.Length))).Edge(side);
            return landings[span+1].Edge(true,Mathf.Clamp01((distance-f.Length)/f.exitAllowance),side);
        }
        public void Build(float scale, float maxRise, bool indoor, Action<Section,Section,bool,int> visit)
        {
            for (int i = 0; i < flights.Length; i++)
            {
                var f = flights[i];
                float rise = Mathf.Abs(f.d.y-f.a.y)*scale;
                bool curved = f.Length - Flat(f.d-f.a).magnitude > .01f;
                int steps = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(indoor || curved ? f.Length/.3f : 0f,rise/maxRise)),1,256);
                var start = f.At(0);
                for (int j = 1; j <= steps; j++)
                {
                    var end = f.At(j/(float)steps);
                    if (Flat(end.center-start.center).sqrMagnitude > 1e-10f)
                        visit(start,end,i == flights.Length-1 && j == steps,i);
                    start = end;
                }
                var pad=landings[i+1];
                if (pad == null) continue;
                visit(pad.front,pad.back,false,-1);
            }
        }
    }
}
