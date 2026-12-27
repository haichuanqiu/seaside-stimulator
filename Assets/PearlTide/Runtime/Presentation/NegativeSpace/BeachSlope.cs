using UnityEngine;

namespace PearlTide.Presentation
{
    // Grade the shoulder in metres. Keep the exact excavation under the slab or
    // inside the pool wall independent of how wide the exposed bank needs to be.
    internal sealed class BeachSlope
    {
        const float Blend=.36f, MaxRun=1.85f;
        readonly float lip;
        readonly Edge[] edges;
        readonly Vector2 min,max;

        readonly struct Edge
        {
            readonly Vector2 start,delta;
            readonly float inverseLengthSquared;
            public Edge(Vector2 a,Vector2 b)
            {
                start=a;
                delta=b-a;
                inverseLengthSquared=1f/Mathf.Max(1e-12f,delta.sqrMagnitude);
            }
            public bool CrossesRay(Vector2 p)
            {
                var q=p-start;
                return (q.y<0)!=(q.y<delta.y) && q.x<delta.x*(q.y/delta.y);
            }

            public Vector2 Offset(Vector2 point)
            {
                var p=point-start;
                return p-delta*Mathf.Clamp01(Vector2.Dot(p,delta)*inverseLengthSquared);
            }
        }

        static Vector2 XZ(Vector3 point)=>new(point.x,point.z);

        public BeachSlope(Matrix4x4 pose,DryFootprint footprint,float lip)
        {
            this.lip=lip;
            edges=new Edge[footprint.EdgeCount];
            var prev=XZ(pose.MultiplyPoint3x4(footprint.Corner(edges.Length-1)));
            min=max=prev;
            for(int i=0;i<edges.Length;i++)
            {
                var p=XZ(pose.MultiplyPoint3x4(footprint.Corner(i)));
                edges[i]=new Edge(prev,p);
                min=Vector2.Min(p,min);max=Vector2.Max(p,max);
                prev=p;
            }
        }

        // Conservative extent includes the small smooth union at a re-entrant corner.
        public const float Margin=MaxRun+Blend;
        bool Near(Vector2 p,float r)=>p.x>=min.x-r && p.y>=min.y-r && p.x<=max.x+r && p.y<=max.y+r;

        public bool NeedsSamples(Vector3 midpoint,float highest,float halfLength)
        {
            if(highest<=lip)return false;
            var p=XZ(midpoint);
            float radius=halfLength+Mathf.Min(MaxRun,.52f+1.4f*Mathf.Sqrt(highest-lip))+Blend*.25f;
            if(!Near(p,radius))return false;
            bool inside=false,close=false;
            foreach(var edge in edges)
            {
                float d=edge.Offset(p).sqrMagnitude;
                if(d<=halfLength*halfLength)return true;
                close|=d<=radius*radius;
                inside^=edge.CrossesRay(p);
            }
            // The hidden floor is planar, so only tessellate the exposed side.
            return close && !inside;
        }

        public bool TryGrade(Vector3 point,Vector3 normal,out float height,out Vector3 slopeNormal)
        {
            height=point.y;slopeNormal=normal;
            float depth=point.y-lip;
            var p=XZ(point);
            if(depth<=0 || !Near(p,Margin))return false;

            // Euclidean distance to a segment wraps a circular arc around its ends.
            // At inside corners two different closest points can compete. Blend
            // those distances, but never soften a shared endpoint twice.
            float best=Margin*Margin,second=best;
            Vector2 offset=default,other=default;
            bool inside=false;
            foreach(var edge in edges)
            {
                inside^=edge.CrossesRay(p);
                var v=edge.Offset(p);
                float d=v.sqrMagnitude;
                if(d<best)
                {
                    second=best;other=offset;
                    best=d;offset=v;
                }
                else if(d<second){second=d;other=v;}
            }
            if(inside)
            {
                // An edge split at the lip must not interpolate a reversed bank normal
                // from a hidden point on the other side of the wall.
                height=lip;
                slopeNormal=Vector3.up;
                return true;
            }
            float distance=Mathf.Sqrt(best);
            if(distance>=Margin)return false;
            var direction=offset.normalized;
            if(second<Margin*Margin)
            {
                float gap=Mathf.Sqrt(second)-distance;
                var next=other.normalized;
                float blend=Blend*Mathf.Clamp01(1-Vector2.Dot(direction,next));
                if(gap<blend)
                {
                    float k=1-gap/blend;
                    distance=Mathf.Max(0,distance-.25f*blend*k*k);
                    direction=Vector2.Lerp(direction,next,.5f*k);
                }
            }

            // A shallow scoop fades back quickly. A deeper cut gets a wider bank.
            // Vary the shoulder gently in world space, with no moving noise on drag.
            float wave=1+.065f*Mathf.Sin(p.x*2.3f+p.y*.94f)+.045f*Mathf.Sin(p.y*3.7f-p.x*.63f);
            float spread=1.22f*Mathf.Sqrt(depth)*wave;
            float run=Mathf.Min(MaxRun,.44f+spread);
            if(distance>=run)return false;
            float t=distance/run;
            float weight=t*t*(3-2*t);
            height=lip+depth*weight;

            // Differentiate the same profile for lighting. The derivative vanishes
            // at both ends so the crest rejoins the original sand without a seam.
            float derivative=6*t*(1-t);
            float inherited=weight-(run<MaxRun ? .5f*t*derivative*spread/run : 0);
            var uphill=new Vector3(direction.x,0,direction.y)*(depth*derivative/run);
            slopeNormal=(Vector3.Lerp(Vector3.up,normal/Mathf.Max(.01f,normal.y),inherited)-uphill).normalized;
            return true;
        }
    }
}
