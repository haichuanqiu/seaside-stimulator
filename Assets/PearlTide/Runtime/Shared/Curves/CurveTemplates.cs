using UnityEngine;
using PearlTide.Model.Buildings;

namespace PearlTide.Presentation
{
    internal static class CurveTemplates
    {
        // Retain the original bounds, side IDs and the two ends of open furniture paths.
        internal static PlatformOutline Create(PlatformOutline old,int form,Vector2? frameSize=null)
        {
            var size=frameSize??Vector2.one;
            if(old.IsOpen)
            {
                var a=old.sides[0][0].point;var b=old.sides[0][^1].point;
                if((a-b).sqrMagnitude<.36f){a=Vector2.left;b=Vector2.right;}
                var path=PlatformOutline.OpenPath();path.sides[0].Clear();
                var delta=b-a;var side=new Vector2(-delta.y,delta.x);
                Vector2[] points=form==0?new[]{a,b}:form==1?
                    new[]{a,a+side*.55f,b+side*.55f,b}:new[]{a,(a+b)*.5f+side*.46f,b};
                for(int i=0;i<points.Length;i++)
                {
                    path.sides[0].Add(new PlatformOutline.Knot{point=points[i],
                        corner=form!=2 || i==0 || i==points.Length-1});
                }
                path.Refit(size);
                return path;
            }
            var low=old.sides[old.OccupiedSide(0,1)][0].point;var high=low;
            foreach(var list in old.sides)foreach(var k in list){low=Vector2.Min(low,k.point);high=Vector2.Max(high,k.point);}
            var span=high-low;
            var result=old.Copy();
            foreach(var list in result.sides)list.Clear();
            var outline=UnitPoints(form,span*size);
            int sides=Mathf.Min(result.sides.Length,outline.Length);
            for(int i=0;i<outline.Length;i++)
            {
                // Preserve the host's side count (three for windows, four for decks).
                int side=i*sides/outline.Length;
                int first=(side*outline.Length+sides-1)/sides;
                int last=((side+1)*outline.Length+sides-1)/sides;
                var p=outline[i];
                result.sides[side].Add(new PlatformOutline.Knot{point=low+Vector2.Scale(span,p),
                    station=(double)(i-first)/(last-first),corner=form!=0 && (form!=3 || i%3!=2)});
            }
            result.Refit(size);
            return result;
        }

        internal const int ClosedCount=8;
        static Vector2[] UnitPoints(int form,Vector2 extent=default)
        {
            switch(form)
            {
                case 0:
                    const float h=.35355339f;
                    return new Vector2[]{new(0,.5f),new(.5f-h,.5f-h),new(.5f,0),new(.5f+h,.5f-h),
                        new(1,.5f),new(.5f+h,.5f+h),new(.5f,1),new(.5f-h,.5f+h)};
                case 1:return new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
                case 2:return new[]{Vector2.zero,Vector2.right,new Vector2(.5f,1)};
                case 3:
                    // Each quarter turn has two straight knots and one editable arc midpoint.
                    float radius=.2f*Mathf.Min(extent.x,extent.y);
                    float x=radius/Mathf.Max(.0001f,extent.x),y=radius/Mathf.Max(.0001f,extent.y);
                    float u=x*(1-Mathf.Sqrt(.5f)),v=y*(1-Mathf.Sqrt(.5f));
                    return new Vector2[]{new(x,0),new(1-x,0),new(1-u,v),
                        new(1,y),new(1,1-y),new(1-u,1-v),
                        new(1-x,1),new(x,1),new(u,1-v),
                        new(0,1-y),new(0,y),new(u,v)};
                case 7:return new Vector2[]{new(0,0),new(1,0),new(1,.42f),new(.42f,.42f),new(.42f,1),new(0,1)};
            }
            int count=form switch{4=>5,5=>6,6=>8,_=>throw new System.ArgumentOutOfRangeException(nameof(form))};
            var points=new Vector2[count];
            var min=Vector2.one;var max=-min;
            for(int i=0;i<count;i++)
            {
                float angle=((form==4?90:form==5?0:22.5f)+i*360f/count)*Mathf.Deg2Rad;
                points[i]=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                min=Vector2.Min(min,points[i]);max=Vector2.Max(max,points[i]);
            }
            for(int i=0;i<count;i++)points[i]=(points[i]-min)/(max-min);
            return points;
        }

        // Rooms use straight walls. Sample only the curved spans for their polygon.
        internal static Vector2[] Polygon(int form)
        {
            if(form!=0 && form!=3)return UnitPoints(form);
            var curve=Create(PlatformOutline.Rectangle(),form);
            var outline=new System.Collections.Generic.List<Vector2>();
            for(int side=0;side<curve.sides.Length;side++)
                for(int i=0;i<curve.sides[side].Count;i++)
                {
                    int samples=curve.At(side,i).straightToNext?1:2;
                    for(int k=0;k<samples;k++)outline.Add(curve.Evaluate(side,i,k/(float)samples));
                }
            return outline.ToArray();
        }
    }
}
