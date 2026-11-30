using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CoralBayNext.Model.Buildings
{
    // Each side owns its first corner and borrows the following side's first corner as its end.
    // Coordinates are in the original deck box's local XZ plane. Handles are relative to the knot.
    public sealed class PlatformOutline
    {
        public struct Knot
        {
            public Vector2 point, incoming, outgoing;
        }
        public readonly List<Knot>[] sides = {new(),new(),new(),new()};
        public const int Samples = 20;
        public static PlatformOutline Rectangle()
        {
            var shape = new PlatformOutline();
            var corners = new[] {new Vector2(-.5f,-.5f),new Vector2(.5f,-.5f),new Vector2(.5f,.5f),new Vector2(-.5f,.5f)};
            for (int i=0;i<4;i++)
                shape.sides[i].Add(new Knot { point=corners[i], incoming=(corners[(i+3)%4]-corners[i])/3,
                    outgoing=(corners[(i+1)%4]-corners[i])/3 });
            return shape;
        }
        public static bool SameShape(PlatformOutline a, PlatformOutline b)
        {
            if (ReferenceEquals(a,b)) return true;
            if (a==null || b==null) return false;
            for (int side=0; side<a.sides.Length; side++)
            {
                var left=a.sides[side];
                var right=b.sides[side];
                if (left.Count!=right.Count) return false;
                for (int i=0; i<left.Count; i++)
                    if (!left[i].point.Equals(right[i].point) || !left[i].incoming.Equals(right[i].incoming) ||
                        !left[i].outgoing.Equals(right[i].outgoing)) return false;
            }
            return true;
        }
        public PlatformOutline Copy()
        {
            var copy=new PlatformOutline();
            for(int i=0;i<4;i++) copy.sides[i].AddRange(sides[i]);
            return copy;
        }
        public Knot At(int side,int index) => index==sides[side].Count ? sides[(side+1)%4][0] : sides[side][index];
        public Vector2 Evaluate(int side,int span,float t)
        {
            var a=At(side,span); var b=At(side,span+1);
            float u=1-t;
            return u*u*u*a.point+3*u*u*t*(a.point+a.outgoing)+3*u*t*t*(b.point+b.incoming)+t*t*t*b.point;
        }
        public int Split(int side,int span,float t)
        {
            var a=At(side,span); var b=At(side,span+1);
            var p=Vector2.Lerp(a.point,a.point+a.outgoing,t);
            var q=Vector2.Lerp(a.point+a.outgoing,b.point+b.incoming,t);
            var r=Vector2.Lerp(b.point+b.incoming,b.point,t);
            var left=Vector2.Lerp(p,q,t); var right=Vector2.Lerp(q,r,t);
            var middle=Vector2.Lerp(left,right,t);
            a.outgoing=p-a.point; b.incoming=r-b.point;
            sides[side][span]=a;
            if(span+1==sides[side].Count) sides[(side+1)%4][0]=b;
            else sides[side][span+1]=b;
            sides[side].Insert(span+1,new Knot { point=middle,incoming=left-middle,outgoing=right-middle });
            return span+1;
        }
        public bool TryRemove(int side,int index,Vector2 size)
        {
            if(side<0 || side>=4 || index<0 || index>=sides[side].Count || sides.Sum(s=>s.Count)<=4) return false;
            var candidate=Copy();
            candidate.sides[side].RemoveAt(index);
            var affected=new HashSet<int>{side};
            if(index==0) affected.Add((side+3)%4);
            // Keep four named sides. When a corner disappears, move the boundary to the
            // preceding surviving knot, borrowing across sides until each has a start.
            int empty=side;
            while(candidate.sides[empty].Count==0)
            {
                int previous=(empty+3)%4;
                var source=candidate.sides[previous];
                candidate.sides[empty].Add(source[source.Count-1]);
                source.RemoveAt(source.Count-1);
                affected.Add(previous);
                empty=previous;
            }
            foreach(int s in affected) candidate.FitSide(s,size);
            if(!candidate.Valid()) return false;
            foreach(int s in Enumerable.Range(0,4)){sides[s].Clear();sides[s].AddRange(candidate.sides[s]);}
            return true;
        }

        public void Move(int side,int index,Vector2 point,Vector2 deckSize)
        {
            var knot=sides[side][index];
            knot.point=point;
            sides[side][index]=knot;
            FitSide(side,deckSize);
            if(index==0) FitSide((side+3)%4,deckSize);
        }

        // Fit in deck metres so non-uniform platform dimensions still produce round arcs.
        void FitSide(int side,Vector2 size)
        {
            int spans=sides[side].Count;
            var tangents=new Vector2[spans+1];
            Vector2 Position(int i)=>Vector2.Scale(At(side,i).point,size);
            Vector2 Direction(int i,int j)=>(Position(j)-Position(i)).normalized;
            for(int i=1;i<spans;i++)
            {
                var chord=Direction(i-1,i+1);
                var incoming=Direction(i-1,i);
                var outgoing=Direction(i,i+1);
                // Inscribed-angle theorem: rotate the incoming chord through the angle
                // between the outer chord and the outgoing chord to get the circle tangent.
                float cos=Vector2.Dot(chord,outgoing);
                float sin=chord.x*outgoing.y-chord.y*outgoing.x;
                tangents[i]=new Vector2(incoming.x*cos-incoming.y*sin,incoming.x*sin+incoming.y*cos);
            }
            var first=Direction(0,1);
            var last=Direction(spans-1,spans);
            tangents[0]=spans==1 ? first : 2*Vector2.Dot(first,tangents[1])*first-tangents[1];
            tangents[spans]=spans==1 ? last : 2*Vector2.Dot(last,tangents[spans-1])*last-tangents[spans-1];
            for(int i=0;i<spans;i++)
            {
                var a=At(side,i); var b=At(side,i+1);
                var chord=Position(i+1)-Position(i);
                float length=chord.magnitude;
                var direction=chord.normalized;
                Vector2 Handle(Vector2 tangent)
                {
                    // Cubic circular-arc handle length, bounded for nearly folded-back knots.
                    float factor=2f/(3f*Mathf.Max(.5f,1+Vector2.Dot(direction,tangent)));
                    return new Vector2(tangent.x/size.x,tangent.y/size.y)*(length*factor);
                }
                a.outgoing=Handle(tangents[i]);
                b.incoming=-Handle(tangents[i+1]);
                sides[side][i]=a;
                if(i+1==spans) sides[(side+1)%4][0]=b;
                else sides[side][i+1]=b;
            }
        }

        public List<Vector2> Sample()
        {
            var points=new List<Vector2>();
            for(int side=0;side<4;side++)
                for(int span=0;span<sides[side].Count;span++)
                    for(int i=0;i<Samples;i++) points.Add(Evaluate(side,span,i/(float)Samples));
            return points;
        }
        public bool Valid()
        {
            if(sides.Any(side=>side.Count==0 || side.Count>=24)) return false;
            foreach(var side in sides)
                foreach(var knot in side)
                    if(!(knot.point.sqrMagnitude < 10000 && knot.incoming.sqrMagnitude < 10000 && knot.outgoing.sqrMagnitude < 10000)) return false;
            var p=Sample();
            float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
            float area=0;
            for(int i=0;i<p.Count;i++)
            {
                var a=p[i]; var b=p[(i+1)%p.Count];
                if((a-b).sqrMagnitude<1e-12f) return false;
                area+=Cross(a,b);
                for(int j=i+2;j<p.Count;j++)
                {
                    if(i==0 && j==p.Count-1) continue;
                    var c=p[j];var d=p[(j+1)%p.Count];
                    if(Mathf.Max(a.x,b.x)<Mathf.Min(c.x,d.x) || Mathf.Max(c.x,d.x)<Mathf.Min(a.x,b.x) ||
                       Mathf.Max(a.y,b.y)<Mathf.Min(c.y,d.y) || Mathf.Max(c.y,d.y)<Mathf.Min(a.y,b.y)) continue;
                    if(Cross(b-a,c-a)*Cross(b-a,d-a)<=0 && Cross(d-c,a-c)*Cross(d-c,b-c)<=0) return false;
                }
            }
            return area>1e-6f;
        }
        internal JArray Encode() => new JArray(sides.Select(side=>new JArray(side.Select(k=>
            new JArray(k.point.x,k.point.y,k.incoming.x,k.incoming.y,k.outgoing.x,k.outgoing.y)))));
        internal static PlatformOutline Decode(JToken token)
        {
            if(token is not JArray rows || rows.Count!=4) throw new FormatException("Invalid platform perimeter.");
            var result=new PlatformOutline();
            for(int i=0;i<4;i++)
            {
                if(rows[i] is not JArray knots || knots.Count==0 || knots.Count>=24) throw new FormatException("Invalid platform side.");
                foreach(var entry in knots)
                {
                    if(entry is not JArray k || k.Count!=6) throw new FormatException("Invalid platform knot.");
                    result.sides[i].Add(new Knot { point=new Vector2((float)k[0],(float)k[1]),incoming=new Vector2((float)k[2],(float)k[3]),outgoing=new Vector2((float)k[4],(float)k[5]) });
                }
            }
            return result;
        }
    }
}
