using System.Collections.Generic;
using Clipper2Lib;
using UnityEngine;

namespace CoralBayNext.Presentation.BuildingGeometry
{
    internal static class FloorCeilingSolver
    {
        internal const float FloorTopOffset=.1f;
        public static FloorCeilingResult Solve(CoreOccupancyData core,IReadOnlyList<Opening> openings)
        {
            var floors=new List<PlanarSurface>();var ceilings=new List<PlanarSurface>();
            foreach(var floor in core.Floors)
            {
                Slab(floor,floor.BottomY+FloorTopOffset-.12f,floor.BottomY+FloorTopOffset,"timber:"+floor.FloorIndex,"Floor "+floor.FloorIndex,floor.FloorIndex,SurfaceKind.Floor,floors,openings);
                Slab(floor,floor.TopY-.2f,floor.TopY-.2f+.12f,"wall:"+floor.FloorIndex,"Ceiling "+floor.FloorIndex,floor.FloorIndex+1,SurfaceKind.Ceiling,ceilings,openings);
            }
            return new FloorCeilingResult(floors,ceilings);
        }
        static void Slab(FloorOccupancyData floor,float bottom,float top,string material,string group,int level,SurfaceKind kind,List<PlanarSurface> result,IReadOnlyList<Opening> openings)
        {
            var upperPlane=new PlaneData(Vector3.up*top,Vector3.right,Vector3.forward,Vector3.up);
            var cuts=new Paths64();
            foreach(var opening in openings)
            {
                var corners=GeometryMath.BoxCorners(opening.LocalToWorld,opening.Center,opening.Size);
                float min=float.PositiveInfinity,max=float.NegativeInfinity;
                foreach(var corner in corners){min=Mathf.Min(min,corner.y);max=Mathf.Max(max,corner.y);}
                if(max<bottom||min>top)continue;
                var section=new PlaneData(Vector3.up*((min+max)*.5f),Vector3.right,Vector3.forward,Vector3.up);
                var path=GeometryMath.Section(section,corners,true);
                if(path.Count>=3)cuts.Add(path);
            }
            var paths=cuts.Count==0?floor.InnerRegion.CopyPaths():Clipper.Difference(floor.InnerRegion.CopyPaths(),cuts,FillRule.NonZero);
            var region=new PolygonSet2D(paths);
            result.Add(new PlanarSurface(upperPlane,region,material,group,level,kind));
            result.Add(new PlanarSurface(new PlaneData(Vector3.up*bottom,Vector3.right,Vector3.forward,Vector3.down),region,material,group,level,kind));
            foreach(var path in paths)
            {
                for(int i=0;i<path.Count;i++)
                {
                    var a=GeometryMath.Vector(path[i]);var b=GeometryMath.Vector(path[(i+1)%path.Count]);
                    var p=new Vector3(a.x,bottom,a.y);var q=new Vector3(b.x,bottom,b.y);
                    result.Add(GeometryMath.Patch(new[]{p,q,q+Vector3.up*(top-bottom),p+Vector3.up*(top-bottom)},Vector3.Cross(Vector3.up,q-p).normalized,material,group,level,kind));
                }
            }
        }
    }
}


