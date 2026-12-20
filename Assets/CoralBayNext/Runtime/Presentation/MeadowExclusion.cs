using UnityEngine;

namespace CoralBayNext.Presentation
{
    // World-space R8 overlay shared by roads and reef colonies. Overlaps use max.
    internal readonly struct MeadowExclusion
    {
        readonly Vector2 origin, step;
        readonly int stride, height;
        readonly float feather;

        internal MeadowExclusion(Texture2D target, Vector2 origin, Vector2 step, float feather)
        {
            stride = target.width;
            height = target.height;
            this.origin = origin;
            this.step = step;
            this.feather = feather;
        }

        internal RectInt Pixels(Vector2 lo,Vector2 hi)
        {
            // Cover the grass root and bilinear texture footprint even along a narrow road.
            float pad = feather + step.magnitude;
            int x = Mathf.Clamp(Mathf.FloorToInt((lo.x-pad-origin.x)/step.x),0,stride);
            int y = Mathf.Clamp(Mathf.FloorToInt((lo.y-pad-origin.y)/step.y),0,height);
            int right = Mathf.Clamp(Mathf.CeilToInt((hi.x+pad-origin.x)/step.x),0,stride);
            int top = Mathf.Clamp(Mathf.CeilToInt((hi.y+pad-origin.y)/step.y),0,height);
            return new RectInt(x,y,right-x,top-y);
        }

        static float ToEdge(Vector2 p,Vector2 a,Vector2 b)
        {
            var line=b-a;
            float t=Mathf.Clamp01(Vector2.Dot(p-a,line)/Mathf.Max(.000001f,line.sqrMagnitude));
            return (p-a-line*t).sqrMagnitude;
        }

        static float Cross(Vector2 a,Vector2 b) => a.x*b.y-a.y*b.x;
        static bool Inside(Vector2 p,Vector2 a,Vector2 b,Vector2 c)
        {
            float x=Cross(b-a,p-a), y=Cross(c-b,p-b), z=Cross(a-c,p-c);
            return (x>=0 && y>=0 && z>=0) || (x<=0 && y<=0 && z<=0);
        }

        void Write(Unity.Collections.NativeArray<byte> pixels, int index, float distance)
        {
            float t=Mathf.Clamp01((distance-step.magnitude*.35f)/feather);
            MaxCoverage(pixels,index,(1-t)*(1-t));
        }

        static void MaxCoverage(Unity.Collections.NativeArray<byte> pixels,int index,float coverage)
        {
            byte value=(byte)Mathf.RoundToInt(255*coverage);
            if (value>pixels[index]) pixels[index]=value;
        }

        internal void StampCircle(Unity.Collections.NativeArray<byte> pixels, Vector2 center, float radius)
        {
            var extent=Vector2.one*radius;
            var rect=Pixels(center-extent,center+extent);
            for (int y=rect.yMin;y<rect.yMax;y++)
            for (int x=rect.xMin;x<rect.xMax;x++)
            {
                var p=origin+new Vector2((x+.5f)*step.x,(y+.5f)*step.y);
                // Feather inward too, so the low fringe replaces part of the bare core.
                float distance = Vector2.Distance(p,center);
                float core = Mathf.Max(0,radius - feather*.28f);
                float t = Mathf.InverseLerp(core,radius + feather*.72f,distance);
                MaxCoverage(pixels,y*stride+x,Mathf.SmoothStep(1,0,t));
            }
        }

        internal void Stamp(Unity.Collections.NativeArray<byte> pixels, RectInt dirty,
            Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {

            var rect=Pixels(Vector2.Min(Vector2.Min(a,b),Vector2.Min(c,d)),Vector2.Max(Vector2.Max(a,b),Vector2.Max(c,d)));
            var lo=Vector2Int.Max(rect.min,dirty.min); var hi=Vector2Int.Min(rect.max,dirty.max);
            for (int y=lo.y;y<hi.y;y++)
            for (int x=lo.x;x<hi.x;x++)
            {
                int index=y*stride+x;
                if (pixels[index]==255) continue;
                var p=origin+new Vector2((x+.5f)*step.x,(y+.5f)*step.y);
                if (Inside(p,a,b,c)||Inside(p,a,c,d)) {pixels[index]=255;continue;}
                float sq=Mathf.Min(Mathf.Min(ToEdge(p,a,b),ToEdge(p,b,c)),Mathf.Min(ToEdge(p,c,d),ToEdge(p,d,a)));
                Write(pixels,index,Mathf.Sqrt(sq));
            }
        }
    }
}
