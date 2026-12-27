using UnityEngine;

namespace PearlTide.Model.Buildings
{
    public static class HouseFootprint
    {
        public static readonly Vector2[] Rectangle = {new(-.5f,-.5f),new(.5f,-.5f),new(.5f,.5f),new(-.5f,.5f)};
        const float Epsilon = .00001f;

        static float Cross(Vector2 a,Vector2 b) => a.x*b.y-a.y*b.x;

        static bool OnEdge(Vector2 a,Vector2 b,Vector2 p) =>
            Mathf.Abs(Cross(b-a,p-a))<=Epsilon && Vector2.Dot(p-a,p-b)<=Epsilon;

        static bool Intersects(Vector2 a,Vector2 b,Vector2 c,Vector2 d) =>
            OnEdge(a,b,c) || OnEdge(a,b,d) || OnEdge(c,d,a) || OnEdge(c,d,b) ||
            Cross(b-a,c-a)*Cross(b-a,d-a)<0 && Cross(d-c,a-c)*Cross(d-c,b-c)<0;

        // Extra handles on straight sides of the original rectangle don't add posts.
        public static Vector2[] RoofOutline(Vector2[] points)
        {
            if(points==null)return null;
            for(int i=0;i<points.Length;i++)
            {
                var a=points[i];var b=points[(i+1)%points.Length];
                if(!(Mathf.Approximately(a.x,b.x) && Mathf.Approximately(Mathf.Abs(a.x),.5f)) &&
                   !(Mathf.Approximately(a.y,b.y) && Mathf.Approximately(Mathf.Abs(a.y),.5f)))return points;
            }
            return null;
        }

        // The area centroid is stable when an extra vertex is inserted on a straight edge.
        public static Vector2 RoofCenter(Vector2[] points)
        {
            if(points==null)return Vector2.zero;
            double area=0, momentX=0, momentZ=0;
            for(int i=0;i<points.Length;i++)
            {
                var a=points[i];
                var b=points[(i+1)%points.Length];
                double cross=(double)a.x*b.y-(double)b.x*a.y;
                area+=cross;
                momentX+=(a.x+b.x)*cross;
                momentZ+=(a.y+b.y)*cross;
            }
            var center=new Vector2((float)(momentX/(3*area)),(float)(momentZ/(3*area)));

            // A concave room can have its centroid in the cutout. Pick an interior span
            // on the same horizontal slice in that case.
            bool inside=false, onBoundary=false, atVertexLevel=false;
            float above=float.PositiveInfinity;
            for(int i=0;i<points.Length;i++)
            {
                var a=points[i];
                var b=points[(i+1)%points.Length];
                onBoundary|=OnEdge(a,b,center);
                if((a.y>center.y)!=(b.y>center.y) && center.x<a.x+(center.y-a.y)*(b.x-a.x)/(b.y-a.y))inside=!inside;
                if(a.y==center.y)atVertexLevel=true;
                if(a.y>center.y)above=Mathf.Min(above,a.y);
            }
            if(inside && !onBoundary)return center;
            float slice=atVertexLevel && float.IsFinite(above) ? (center.y+above)*.5f : center.y;
            var crossings=new System.Collections.Generic.List<float>();
            for(int i=0;i<points.Length;i++)
            {
                var a=points[i];
                var b=points[(i+1)%points.Length];
                if((a.y>slice)!=(b.y>slice))crossings.Add(a.x+(slice-a.y)*(b.x-a.x)/(b.y-a.y));
            }
            crossings.Sort();
            float bestWidth=0;
            float interiorX=center.x;
            for(int i=0;i+1<crossings.Count;i+=2)
            {
                float left=crossings[i], right=crossings[i+1];

                if(right-left>bestWidth){bestWidth=right-left;interiorX=(left+right)*.5f;}
            }
            return new Vector2(interiorX,slice);
        }

        public static bool Valid(Vector2[] points)
        {
            if(points==null || points.Length<3)return false;
            float twiceArea=0;
            for(int i=0;i<points.Length;i++)
            {
                int next=(i+1)%points.Length;
                var a=points[i];var b=points[next];var c=points[(next+1)%points.Length];
                if(!float.IsFinite(a.x) || !float.IsFinite(a.y) || (b-a).sqrMagnitude<.0001f)return false;
                if(Mathf.Abs(Cross(b-a,c-b))<Epsilon && Vector2.Dot(b-a,c-b)<0)return false;
                twiceArea+=Cross(a,b);
                for(int j=i+1;j<points.Length;j++)
                    if(j!=next && (j+1)%points.Length!=i && Intersects(a,b,points[j],points[(j+1)%points.Length]))return false;
            }
            return twiceArea>.001f;
        }
    }
}
