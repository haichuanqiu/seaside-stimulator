using System.Linq;
using PearlClipperLib;
using PearlTide.Model.Buildings;
using PearlTide.Presentation.BuildingGeometry;
using UnityEngine;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    internal sealed class HouseOutlinePreset
    {
        internal static readonly HouseOutlinePreset[] Shapes = Enumerable.Range(0,CurveTemplates.ClosedCount)
            .Select(i=>new HouseOutlinePreset(NameFor(i),CurveTemplates.Polygon(i))).ToArray();

        static string NameFor(int index)
        {
            if(index==0)return "圆形";
            if(index==3)return "圆角矩形";
            int number=index<=2?index:index-1;
            return GameText.Get("HouseOutlinePresetIcon.HouseOutlinePreset"+(number==1?"":"."+number));
        }

        internal readonly string Name;
        readonly Vector2[] unitPoints;
        internal readonly Vector2[] IconTriangles;

        HouseOutlinePreset(string name,Vector2[] points)
        {
            Name=name;
            BoundsOf(points,out var min,out var max);
            unitPoints=points.Select(p=>new Vector2((p.x-min.x)/(max.x-min.x),(p.y-min.y)/(max.y-min.y))).ToArray();
            var path=new Path64(unitPoints.Select(GeometryMath.Point));
            IconTriangles=GeometryMath.Triangulate(GeometryMath.Region(path)).SelectMany(t=>t.Select(GeometryMath.Vector)).ToArray();
        }

        static void BoundsOf(Vector2[] points,out Vector2 min,out Vector2 max)
        {
            min=max=points[0];
            foreach(var p in points){min=Vector2.Min(min,p);max=Vector2.Max(max,p);}
        }

        internal Vector2[] Fit(Vector2[] footprint)
        {
            BoundsOf(footprint,out var min,out var max);
            return unitPoints.Select(p=>min+Vector2.Scale(p,max-min)).ToArray();
        }

        internal bool Matches(Vector2[] footprint,Vector2[] fitted)
        {
            if(footprint.Length!=fitted.Length)return false;
            int first=System.Array.FindIndex(footprint,p=>(p-fitted[0]).sqrMagnitude<1e-10f);
            if(first<0)return false;
            for(int i=1;i<fitted.Length;i++)
                if((footprint[(first+i)%footprint.Length]-fitted[i]).sqrMagnitude>=1e-10f)return false;
            return true;
        }
    }

    internal sealed class HouseOutlinePresetIcon : MaskableGraphic
    {
        internal HouseOutlinePreset Shape;
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if(Shape==null)return;
            var rect=GetPixelAdjustedRect();
            var points=Shape.IconTriangles;
            for(int i=0;i<points.Length;i++)
            {
                mesh.AddVert(rect.min+Vector2.Scale(points[i],rect.size),color,Vector2.zero);
                if(i%3==2)mesh.AddTriangle(i-2,i-1,i);
            }
        }
    }
}
