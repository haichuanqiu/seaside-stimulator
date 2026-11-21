using System.Collections.Generic;
using Clipper2Lib;
using UnityEngine;

namespace CoralBayNext.Presentation.BuildingGeometry
{
    internal static class WallSolver
    {
        public static WallGeometryResult Solve(CoreOccupancyData core,IReadOnlyList<Opening> openings)
        {
            var exterior=new List<PlanarSurface>();var interior=new List<PlanarSurface>();var reveals=new List<PlanarSurface>();
            // Extend only the cutting depth; the authored aperture width/height are unchanged.
            var cutters=new List<Vector3[]>();
            foreach(var opening in openings)
            {
                var size=opening.Size;
                float scale=opening.LocalToWorld.MultiplyVector(Vector3.forward).magnitude;
                size.z+=2*core.WallThickness/Mathf.Max(.0001f,scale);
                cutters.Add(GeometryMath.BoxCorners(opening.LocalToWorld,opening.Center,size));
            }
            foreach(var floor in core.Floors)
            {
                Faces(floor,floor.OuterBoundaries,false,cutters,exterior);
                Faces(floor,floor.InnerBoundaries,true,cutters,interior);
                var shell=Clipper.Difference(floor.OuterRegion.CopyPaths(),floor.InnerRegion.CopyPaths(),FillRule.NonZero);
                foreach(bool top in new[]{false,true})
                {
                    var plane=new PlaneData(Vector3.up*(top?floor.TopY:floor.BottomY),Vector3.right,Vector3.forward,top?Vector3.up:Vector3.down);
                    var region=Clipper.Difference(shell,Cuts(plane,cutters),FillRule.NonZero);
                    exterior.Add(new PlanarSurface(plane,new PolygonSet2D(region),"wall:"+floor.FloorIndex,"Exterior walls "+floor.FloorIndex,floor.FloorIndex,SurfaceKind.ExteriorWall));
                }
                // Opening side planes intersect the complete wall shell, including corners and holes.
                for(int index=0;index<cutters.Count;index++)
                {
                    var c=cutters[index];
                    var center=(c[0]+c[7])*.5f;
                    foreach(var side in new[]{new[]{0,4,6,2},new[]{1,3,7,5},new[]{0,1,5,4},new[]{2,6,7,3}})
                    {
                        var points=new[]{c[side[0]],c[side[1]],c[side[2]],c[side[3]]};
                        var normal=Vector3.Cross(points[1]-points[0],points[2]-points[0]).normalized;
                        if(Vector3.Dot(center-points[0],normal)<0)normal=-normal;
                        var patch=GeometryMath.Patch(points,normal,"wall:"+floor.FloorIndex,"Opening reveals "+floor.FloorIndex,floor.FloorIndex,SurfaceKind.OpeningReveal);
                        // Sample on the solid side, so an opening reaching a storey edge
                        // doesn't manufacture a sill/lintel where there is no wall.
                        var samplePlane=new PlaneData(patch.Plane.Origin-normal*.0001f,patch.Plane.AxisU,patch.Plane.AxisV,normal);
                        var region=Clipper.Intersect(patch.Region.CopyPaths(),core.Query.GetWallPlaneSection(samplePlane,floor.FloorIndex).CopyPaths(),FillRule.NonZero);
                        region=Clipper.Difference(region,Cuts(patch.Plane,cutters,index),FillRule.NonZero);
                        if(region.Count>0)reveals.Add(new PlanarSurface(patch.Plane,new PolygonSet2D(region),patch.MaterialId,patch.GroupId,patch.FloorIndex,patch.Kind));
                    }
                }
            }
            return new WallGeometryResult(exterior,interior,reveals);
        }
        static Paths64 Cuts(PlaneData plane,List<Vector3[]> cutters,int exclude=-1)
        {
            var paths=new Paths64();
            for(int i=0;i<cutters.Count;i++)
            {
                if(i==exclude)continue;
                var cut=GeometryMath.Section(plane,cutters[i],true);
                if(cut.Count>=3)paths.Add(cut);
            }
            return Clipper.Union(paths,FillRule.NonZero);
        }
        static void Faces(FloorOccupancyData floor,IReadOnlyList<BoundaryLoop> loops,bool inside,List<Vector3[]> cutters,List<PlanarSurface> result)
        {
            foreach(var loop in loops)for(int i=0;i<loop.Vertices.Count;i++)
            {
                var a=loop.Vertices[i];var b=loop.Vertices[(i+1)%loop.Vertices.Count];
                var origin=new Vector3(a.x,floor.BottomY,a.y);var delta=new Vector3(b.x-a.x,0,b.y-a.y);
                if(delta.sqrMagnitude<.00000001f)continue;
                var normal=Vector3.Cross(Vector3.up,delta).normalized*(inside?-1:1);
                var plane=new PlaneData(origin,delta,Vector3.up,normal);
                var region=Clipper.Difference(new Paths64{GeometryMath.Rectangle(0,delta.magnitude,0,floor.TopY-floor.BottomY)},Cuts(plane,cutters),FillRule.NonZero);
                result.Add(new PlanarSurface(plane,new PolygonSet2D(region),"wall:"+floor.FloorIndex,(inside?"Interior walls ":"Exterior walls ")+floor.FloorIndex,floor.FloorIndex,inside?SurfaceKind.InteriorWall:SurfaceKind.ExteriorWall));
            }
        }
    }
}


