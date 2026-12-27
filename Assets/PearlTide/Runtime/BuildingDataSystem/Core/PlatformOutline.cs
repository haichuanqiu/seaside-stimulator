using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace PearlTide.Model.Buildings
{
    // Each side owns its first corner and borrows the following side's first corner as its end.
    // Coordinates are in the original deck box's local XZ plane. Handles are relative to the knot.
    public sealed class PlatformOutline
    {
        public struct Knot
        {
            public Vector2 point, incoming, outgoing;
            public bool straightToNext,overflow;
            public bool corner;
            // Position in the original side's parameter space, retained when other knots are inserted.
            public double station;
        }
        public readonly List<Knot>[] sides;
        public PlatformOutline():this(4) {}
        PlatformOutline(int count){sides=Enumerable.Range(0,count).Select(_=>new List<Knot>()).ToArray();}
        public const int Samples = 20;
        // An open path owns both endpoints, so its final knot has no outgoing span.
        public bool IsOpen => sides.Length == 1;
        public int MinimumKnots => IsOpen ? 2 : 3;
        public int SpanCount(int side) => sides[side].Count - (IsOpen ? 1 : 0);
        public static PlatformOutline OpenPath()
        {
            var path = new PlatformOutline(1);
            path.sides[0].Add(new Knot { corner=true, point = Vector2.left * .72f });
            path.sides[0].Add(new Knot { corner=true, point = Vector2.right * .72f, station = 1 });
            path.Refit(Vector2.one);
            return path;
        }
        public static PlatformOutline Rectangle()
        {
            return Polygon(new[] {new Vector2(-.5f,-.5f),new Vector2(.5f,-.5f),new Vector2(.5f,.5f),new Vector2(-.5f,.5f)});
        }
        public static PlatformOutline Triangle()=>Polygon(new[]{new Vector2(-1.6f,-1),new Vector2(1.6f,-1),new Vector2(0,1)});
        static PlatformOutline Polygon(Vector2[] corners)
        {
            var shape=new PlatformOutline(corners.Length);
            for (int i=0;i<corners.Length;i++)
                shape.sides[i].Add(new Knot { point=corners[i],corner=true });
            shape.Refit(Vector2.one);
            return shape;
        }
        public static bool SameShape(PlatformOutline a, PlatformOutline b)
        {
            if (ReferenceEquals(a,b)) return true;
            if (a==null || b==null || a.sides.Length!=b.sides.Length) return false;
            for (int side=0; side<a.sides.Length; side++)
            {
                var left=a.sides[side];
                var right=b.sides[side];
                if (left.Count!=right.Count) return false;
                for (int i=0; i<left.Count; i++)
                    if (!left[i].point.Equals(right[i].point) || !left[i].incoming.Equals(right[i].incoming) ||
                        !left[i].outgoing.Equals(right[i].outgoing) || left[i].straightToNext!=right[i].straightToNext ||
                        left[i].overflow!=right[i].overflow || left[i].corner!=right[i].corner || left[i].station!=right[i].station) return false;
            }
            return true;
        }
        public PlatformOutline Copy()
        {
            var copy=new PlatformOutline(sides.Length);
            for(int i=0;i<sides.Length;i++) copy.sides[i].AddRange(sides[i]);
            return copy;
        }
        public int KnotCount=>sides.Sum(side=>side.Count);
        // Keep side identifiers stable for snap anchors. A removed side has no spans.
        public int OccupiedSide(int start,int step=1)
        {
            for(int i=0;i<sides.Length;i++)
            {
                int side=(start+i*step+sides.Length*2)%sides.Length;
                if(sides[side].Count>0)return side;
            }
            throw new InvalidOperationException("Empty outline.");
        }
        int NextSide(int side)=>OccupiedSide(side+1);
        int PreviousSide(int side)=>OccupiedSide(side-1,-1);
        public Knot At(int side,int index)=>index==sides[side].Count?sides[NextSide(side)][0]:sides[side][index];
        // Half-open span interval. Smooth knots are internal to one snap target.
        public Vector2Int SnapSpans(int side,int span)
        {
            var knots=sides[side];
            int start=span,end=span+1;
            while(start>0 && !knots[start].corner)start--;
            while(end<SpanCount(side) && !knots[end].corner)end++;
            return new Vector2Int(start,end);
        }
        double Station(int side,int index)=>index==sides[side].Count ? 1d : sides[side][index].station;

        public float RemapFrom(PlatformOutline original,int side,float t)
        {
            if(t<=0 || t>=1)return Mathf.Clamp01(t);
            int oldCount=original.sides[side].Count;
            float scaled=t*oldCount;
            int i=Math.Min((int)scaled,oldCount-1);
            double a=original.Station(side,i), b=original.Station(side,i+1);
            double value=a+(b-a)*(scaled-i);
            int count=sides[side].Count, span=0;
            while(span+1<count && Station(side,span+1)<value)span++;
            double start=Station(side,span),end=Station(side,span+1);
            return (float)((span+(value-start)/(end-start))/count);
        }
        public Vector2 Evaluate(int side,int span,float t)
        {
            var a=At(side,span); var b=At(side,span+1);
            if(a.straightToNext)return Vector2.Lerp(a.point,b.point,t);
            float u=1-t;
            return u*u*u*a.point+3*u*u*t*(a.point+a.outgoing)+3*u*t*t*(b.point+b.incoming)+t*t*t*b.point;
        }
        public int Split(int side,int span,float t,bool straight=false,Vector2? size=null)
        {
            var a=At(side,span);
            var inserted=new Knot { point=Evaluate(side,span,t),overflow=a.overflow,corner=straight,
                station=a.station+(Station(side,span+1)-a.station)*t };
            sides[side].Insert(span+1,inserted);
            Refit(size??Vector2.one);
            return span+1;
        }

        public void ToggleCorner(int side,int index,Vector2 size)
        {
            var knot=sides[side][index];
            knot.corner=!knot.corner;
            sides[side][index]=knot;
            Refit(size);
        }

        public bool TryRemove(int side,int index,Vector2 size)
        {
            if(side<0 || side>=sides.Length || index<0 || index>=sides[side].Count || KnotCount<=MinimumKnots) return false;
            var candidate=Copy();
            candidate.sides[side].RemoveAt(index);
            if(candidate.sides[side].Count>0)
            {
                var first=candidate.sides[side][0];
                first.station=0;
                candidate.sides[side][0]=first;

            }
            candidate.Refit(size);
            if(!candidate.Valid()) return false;
            foreach(int s in Enumerable.Range(0,sides.Length)){sides[s].Clear();sides[s].AddRange(candidate.sides[s]);}
            return true;
        }

        public void Move(int side,int index,Vector2 point,Vector2 deckSize)
        {
            var knot=sides[side][index];
            knot.point=point;
            sides[side][index]=knot;
            Refit(deckSize);
        }

        // Side boundaries identify snap anchors only. Fit the same neighbours across
        // them as within a side, including the closing span and any empty sides.
        public void Refit(Vector2 size)
        {
            size=Vector2.Max(new Vector2(.0001f,.0001f),size);
            int count=KnotCount;
            if(count<MinimumKnots)return;
            var knots=new Knot[count];
            int at=0;
            foreach(var list in sides) { list.CopyTo(knots,at);at+=list.Count; }
            int spans=IsOpen?count-1:count;
            Vector2 Position(int i)=>Vector2.Scale(knots[(i+count)%count].point,size);
            bool Corner(int i)=>knots[i%count].corner || IsOpen && (i==0 || i==count-1);
            var tangents=new Vector2[count];
            for(int i=0;i<count;i++)
            {
                if(IsOpen)knots[i].station=(double)i/spans;
                knots[i].incoming=knots[i].outgoing=Vector2.zero;
                knots[i].straightToNext=i<spans && Corner(i) && Corner(i+1);
                if(Corner(i))continue;
                var a=Position(i-1);var b=Position(i);var c=Position(i+1);
                var chord=(c-a).normalized;
                var incoming=(b-a).normalized;
                var outgoing=(c-b).normalized;
                // Inscribed angle gives the tangent of the circle through A, B, C.
                float cos=Vector2.Dot(chord,outgoing);
                float sin=chord.x*outgoing.y-chord.y*outgoing.x;
                tangents[i]=new Vector2(incoming.x*cos-incoming.y*sin,incoming.x*sin+incoming.y*cos);
            }
            for(int i=0;i<spans;i++)
            {
                int j=(i+1)%count;
                var chord=Position(j)-Position(i);
                var direction=chord.normalized;
                Vector2 Handle(Vector2 tangent)
                {
                    float factor=2f/(3f*Mathf.Max(.5f,1+Vector2.Dot(direction,tangent)));
                    return (tangent/size)*(chord.magnitude*factor);
                }
                Vector2 Reflect(Vector2 tangent)=>2*Vector2.Dot(direction,tangent)*direction-tangent;
                if(knots[i].straightToNext)
                {
                    knots[i].outgoing=(knots[j].point-knots[i].point)/3f;
                    knots[j].incoming=-knots[i].outgoing;
                }
                else
                {
                    knots[i].outgoing=Handle(Corner(i)?Reflect(tangents[j]):tangents[i]);
                    knots[j].incoming=-Handle(Corner(j)?Reflect(tangents[i]):tangents[j]);
                }
            }
            at=0;
            foreach(var list in sides)
                for(int i=0;i<list.Count;i++)list[i]=knots[at++];
        }

        public List<Vector2> Sample()
        {
            var points=new List<Vector2>();
            for(int side=0;side<sides.Length;side++)
                for(int span=0;span<SpanCount(side);span++)
                    for(int i=0;i<Samples;i++) points.Add(Evaluate(side,span,i/(float)Samples));
            if(IsOpen)points.Add(sides[0][^1].point);
            return points;
        }
        // A straight span contributes one edge to window rendering, clipping and validation.
        public List<Vector2> WindowPoints()
        {
            var points=new List<Vector2>();
            for(int side=0;side<sides.Length;side++)
                for(int span=0;span<sides[side].Count;span++)
                {
                    var a=At(side,span);var b=At(side,span+1);
                    points.Add(a.point);
                    var normal=Vector2.Perpendicular(b.point-a.point).normalized;
                    if(a.straightToNext || Mathf.Abs(Vector2.Dot(a.outgoing,normal))+Mathf.Abs(Vector2.Dot(b.incoming,normal))<.00001f)continue;
                    for(int i=1;i<Samples;i++)points.Add(Evaluate(side,span,i/(float)Samples));
                }
            return points;
        }
        public bool Valid()
        {
            if(KnotCount<MinimumKnots || sides.Any(side=>side.Count>=24)) return false;
            for(int s=0;s<sides.Length;s++)
                for(int i=0;i<sides[s].Count;i++)
                    if((i<SpanCount(s) && !(Station(s,i)<Station(s,i+1))) || (i==0 && Station(s,0)!=0))return false;
            foreach(var side in sides)
                foreach(var knot in side)
                    if(!(knot.point.sqrMagnitude < 10000 && knot.incoming.sqrMagnitude < 10000 && knot.outgoing.sqrMagnitude < 10000)) return false;
            if(IsOpen)
            {
                var knots=sides[0];
                for(int i=1;i<knots.Count;i++)
                    if(Vector2.Distance(knots[i-1].point,knots[i].point)<.12f)return false;
                if(knots[^1].station!=1 || (knots.Count==2 && Vector2.Distance(knots[0].point,knots[1].point)<.55f))return false;
            }
            var p=sides.Length==3?WindowPoints():Sample();
            float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
            float area=0;
            int edges=IsOpen?p.Count-1:p.Count;
            for(int i=0;i<edges;i++)
            {
                var a=p[i]; var b=p[(i+1)%p.Count];
                if((a-b).sqrMagnitude<1e-12f) return false;
                area+=Cross(a,b);
                for(int j=i+2;j<edges;j++)
                {
                    if(!IsOpen && i==0 && j==p.Count-1) continue;
                    var c=p[j];var d=p[(j+1)%p.Count];
                    if(Mathf.Max(a.x,b.x)<Mathf.Min(c.x,d.x) || Mathf.Max(c.x,d.x)<Mathf.Min(a.x,b.x) ||
                       Mathf.Max(a.y,b.y)<Mathf.Min(c.y,d.y) || Mathf.Max(c.y,d.y)<Mathf.Min(a.y,b.y)) continue;
                    if(Cross(b-a,c-a)*Cross(b-a,d-a)<=0 && Cross(d-c,a-c)*Cross(d-c,b-c)<=0) return false;
                }
            }
            return IsOpen || area>1e-6f;
        }
        internal JArray Encode() => new JArray(sides.Select(side=>new JArray(side.Select(k=>
            new JArray(k.point.x,k.point.y,k.incoming.x,k.incoming.y,k.outgoing.x,k.outgoing.y,k.straightToNext,k.corner,k.station,k.overflow)))));
        internal static PlatformOutline Decode(JToken token)
        {
            if(token is not JArray rows || (rows.Count!=4 && rows.Count!=3 && rows.Count!=1)) throw new FormatException("Invalid platform perimeter.");
            var result=new PlatformOutline(rows.Count);
            for(int i=0;i<rows.Count;i++)
            {
                if(rows[i] is not JArray knots || knots.Count>=24) throw new FormatException("Invalid platform side.");
                foreach(var entry in knots)
                {
                    if(entry is not JArray k || (k.Count!=6 && k.Count!=7 && k.Count!=9 && k.Count!=10)) throw new FormatException("Invalid platform knot.");
                    int index=result.sides[i].Count;
                    result.sides[i].Add(new Knot { point=new Vector2((float)k[0],(float)k[1]),incoming=new Vector2((float)k[2],(float)k[3]),outgoing=new Vector2((float)k[4],(float)k[5]),straightToNext=k.Count>=7 && (bool)k[6],
                        overflow=k.Count==10 && (bool)k[9],corner=k.Count>=9 ? (bool)k[7] : k.Count==7 && index>0 && (bool)k[6] && result.At(i,index-1).straightToNext,
                        station=k.Count>=9 ? (double)k[8] : index/(double)knots.Count });
                }
            }
            return result;
        }
    }
}
