using System.Linq;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation.BuildingGeometry
{
    // XZ coordinates in metres in the block's horizontal frame. Every generated edge
    // keeps the station of its source wall, including a newly inserted collinear corner.
    internal static class HousePlanGeometry
    {
        public static Vector2[] Walls(BuildingPart part)
        {
            if(part.WallOutline==null)return Scale(HouseFootprint.Rectangle,part.WallWidth,part.WallLength);
            return part.WallOutline.Select(p=>{
                var v=new Vector3(p.x,part.Center.y,p.y)-part.Center;
                return new Vector2(Vector3.Dot(v,part.AxisX),Vector3.Dot(v,part.AxisZ));
            }).ToArray();
        }

        public static Vector2[] Scale(Vector2[] points,float width,float depth) =>
            points.Select(p=>new Vector2(p.x*width,p.y*depth)).ToArray();

        public static Vector3 World(BuildingPart part,Vector2 p,float height=0) =>
            part.Center+part.AxisX*p.x+part.AxisZ*p.y+part.AxisY*height;

        // Balcony eaves and side extensions are measured in the same frame as the wall outline.
        internal static Vector2[] BalconyOutline(Vector2[] walls, float thickness, float front, float back,
            float left, float right) => Expand(walls, thickness, front, back, left:left, right:right);

        public static Vector2[] Expand(Vector2[] points,float padding,float front=0,float back=0,float? paddingX=null,float left=0,float right=0)
        {
            var shifts=new Vector2[points.Length];
            float xPad=paddingX ?? padding;
            float Offset(Vector2 n)=>Mathf.Sqrt(n.x*n.x*xPad*xPad+n.y*n.y*padding*padding)+Mathf.Max(n.y,0)*front+Mathf.Max(-n.y,0)*back+Mathf.Max(n.x,0)*right+Mathf.Max(-n.x,0)*left;
            for(int i=0;i<points.Length;i++)
            {
                var a=(points[i]-points[(i+points.Length-1)%points.Length]).normalized;
                var b=(points[(i+1)%points.Length]-points[i]).normalized;
                var n=new Vector2(a.y,-a.x);var m=new Vector2(b.y,-b.x);
                var shift=n*Offset(n);
                float divisor=Vector2.Dot(a,m);
                if(Mathf.Abs(divisor)>1e-6f)shift+=a*((Offset(m)-Vector2.Dot(shift,m))/divisor);
                shifts[i]=Vector2.ClampMagnitude(shift,4f*(Mathf.Max(padding,xPad)+Mathf.Abs(front)+Mathf.Abs(back)+Mathf.Abs(left)+Mathf.Abs(right)));
            }
            var ring=new Vector2[points.Length];
            for(float factor=1;factor>.0001f;factor*=.5f)
            {
                for(int i=0;i<points.Length;i++)ring[i]=points[i]+factor*shifts[i];
                bool reversed=false;
                for(int i=0;i<points.Length;i++)
                {
                    int j=(i+1)%points.Length;
                    if(Vector2.Dot(ring[j]-ring[i],points[j]-points[i])<=0){reversed=true;break;}
                }
                if(!reversed && HouseFootprint.Valid(ring))return ring;
            }
            return points;
        }

        public static void BoundsOf(Vector2[] ring,out Vector2 min,out Vector2 max)
        {
            min=max=ring[0];
            foreach(var p in ring){min=Vector2.Min(min,p);max=Vector2.Max(max,p);}
        }

        // Section through the roof centre. Concave plans can contain several disjoint spans.
        public static Vector2 CenterSpan(Vector2[] ring)
        {
            float near=float.NegativeInfinity,far=float.PositiveInfinity;
            for(int i=0;i<ring.Length;i++)
            {
                var a=ring[i];var b=ring[(i+1)%ring.Length];
                if((a.x>0)==(b.x>0))continue;
                float z=a.y-a.x*(b.y-a.y)/(b.x-a.x);
                if(z<0)near=Mathf.Max(near,z);
                if(z>0)far=Mathf.Min(far,z);
            }
            BoundsOf(ring,out var min,out var max);
            return new Vector2(float.IsFinite(near)?near:min.y,float.IsFinite(far)?far:max.y);
        }

        public static Vector2[] RidgeEaves(Vector2[] walls,float padX,float padZ,float backInset,float frontInset,float left=0,float right=0,float front=0,float back=0)
        {
            var ring=Expand(walls,padZ,front,back,padX,left,right);
            if(frontInset>=0 && backInset>=0)return ring;
            var span=CenterSpan(ring);
            var outline=new System.Collections.Generic.List<Vector2>(ring.Length+2);
            float Tip(float z) => Mathf.Abs(z-span.y)<.0001f ? -Mathf.Min(0,frontInset) :
                Mathf.Abs(z-span.x)<.0001f ? Mathf.Min(0,backInset) : 0;
            for(int i=0;i<ring.Length;i++)
            {
                var a=ring[i];var b=ring[(i+1)%ring.Length];
                outline.Add(Mathf.Abs(a.x)<.00001f ? a+Vector2.up*Tip(a.y) : a);
                if(a.x*b.x>=0 || Mathf.Min(Mathf.Abs(a.x),Mathf.Abs(b.x))<.00001f)continue;
                float z=Mathf.Lerp(a.y,b.y,-a.x/(b.x-a.x));
                float shift=Tip(z);
                if(shift!=0)outline.Add(new Vector2(0,z+shift));
            }
            return outline.ToArray();
        }

        public static Vector2 RidgeEnds(Vector2[] ring,float backInset,float frontInset)
        {
            var span=CenterSpan(ring);
            float length=span.y-span.x;
            span.x+=Mathf.Clamp(backInset,0,length);
            span.y-=Mathf.Clamp(frontInset,0,length);
            if(span.x>span.y)span.x=span.y=(span.x+span.y)*.5f;
            return span;
        }
    }
}
