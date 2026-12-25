using System.Collections.Generic;
using PearlClipperLib;
using UnityEngine;

namespace PearlTide.Presentation.BuildingGeometry
{
    internal static class WallSolver
    {
        internal static readonly int[][] OpeningSides={new[]{0,4,6,2},new[]{1,3,7,5},new[]{0,1,5,4},new[]{2,6,7,3}};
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
                cutters.Add(opening.Corners(size));
            }
            for(int band=0;band<core.Floors.Count;band++)
            {
                var floor=core.Floors[band];
                Faces(floor,floor.OuterBoundaries,false,cutters,exterior,core);
                Faces(floor,floor.InnerBoundaries,true,cutters,interior,core);
                var shell=Clipper.Difference(floor.OuterRegion.CopyPaths(),floor.InnerRegion.CopyPaths(),FillRule.NonZero);
                foreach(bool top in new[]{false,true})
                {
                    var plane=new PlaneData(Vector3.up*(top?floor.TopY:floor.BottomY),Vector3.right,Vector3.forward,top?Vector3.up:Vector3.down);
                    var region=Clipper.Difference(shell,Cuts(plane,cutters),FillRule.NonZero);
                    int neighbor=top ? band+1 : band-1;
                    if(neighbor>=0 && neighbor<core.Floors.Count && core.Floors[neighbor].FloorIndex==floor.FloorIndex)
                    {
                        var other=core.Floors[neighbor];
                        region=Clipper.Difference(region,Clipper.Difference(other.OuterRegion.CopyPaths(),other.InnerRegion.CopyPaths(),FillRule.NonZero),FillRule.NonZero);
                    }
                    if(core.Frames.Count>0)region=Clipper.Difference(region,core.Query.FrameSection(plane,minFloor:floor.FloorIndex),FillRule.NonZero);
                    region=TrimOverlaps(region,plane,floor,core);
                    exterior.Add(new PlanarSurface(plane,new PolygonSet2D(region),"wall:"+floor.FloorIndex,"Exterior walls "+floor.FloorIndex,floor.FloorIndex,SurfaceKind.ExteriorWall));
                }
                // Opening side planes intersect the complete wall shell, including corners and holes.
                if(band>0 && core.Floors[band-1].FloorIndex==floor.FloorIndex)continue;
                for(int index=0;index<cutters.Count;index++)
                {
                    var c=cutters[index];
                    var center=(c[0]+c[7])*.5f;
                    foreach(var side in OpeningSides)
                    {
                        if(!openings[index].DrawJamb(side))continue;
                        var points=new[]{c[side[0]],c[side[1]],c[side[2]],c[side[3]]};
                        var normal=Vector3.Cross(points[1]-points[0],points[2]-points[0]).normalized;
                        if(normal==Vector3.zero)continue;
                        if(Vector3.Dot(center-points[0],normal)<0)normal=-normal;
                        var patch=GeometryMath.Patch(points,normal,"wall:"+floor.FloorIndex,"Opening reveals "+floor.FloorIndex,floor.FloorIndex,SurfaceKind.OpeningReveal);
                        // Sample on the solid side, so an opening reaching a storey edge
                        // doesn't manufacture a sill/lintel where there is no wall.
                        var samplePlane=new PlaneData(patch.Plane.Origin-normal*.0001f,patch.Plane.AxisU,patch.Plane.AxisV,normal);
                        var region=Clipper.Intersect(patch.Region.CopyPaths(),core.Query.GetWallPlaneSection(samplePlane,floor.FloorIndex).CopyPaths(),FillRule.NonZero);
                        region=Clipper.Difference(region,Cuts(patch.Plane,cutters,index),FillRule.NonZero);
                        if(core.Frames.Count>0)region=Clipper.Difference(region,core.Query.FrameSection(patch.Plane,minFloor:floor.FloorIndex),FillRule.NonZero);
                        region=TrimOverlaps(region,samplePlane,floor,core);
                        if(region.Count>0)reveals.Add(new PlanarSurface(patch.Plane,new PolygonSet2D(region),patch.MaterialId,patch.GroupId,patch.FloorIndex,patch.Kind));
                    }
                }
            }
            // An upper storey's outer face can bound a lower vaulted room.
            for(int i=exterior.Count-1;i>=0;i--)
            {
                var face=exterior[i];
                var plane=face.Plane;
                var sample=new PlaneData(plane.Origin+plane.Normal*.0002f,plane.AxisU,plane.AxisV,plane.Normal);
                var lowerAir=core.Interiors.StoreySection(sample,face.FloorIndex-1);
                if(lowerAir.Count==0)continue;
                var paths=face.Region.CopyPaths();
                var lining=Clipper.Intersect(paths,lowerAir,FillRule.NonZero);
                if(lining.Count==0)continue;
                var outside=Clipper.Difference(paths,lowerAir,FillRule.NonZero);
                exterior[i]=new PlanarSurface(plane,new PolygonSet2D(outside),face.MaterialId,face.GroupId,face.FloorIndex,face.Kind,openingCuts:face.OpeningCuts);
                int lower=face.FloorIndex-1;
                interior.Add(new PlanarSurface(plane,new PolygonSet2D(lining),"interiorWall:"+lower,"Storey return "+lower,lower,SurfaceKind.InteriorWall));
            }
            core.Interiors.AddCeilingReturns(interior,cutters);
            var walls=CoreFinishRegions.Assign(new WallGeometryResult(exterior,interior,reveals),core);
            if(core.Interiors.Gables.Count==0)return walls;
            exterior=new List<PlanarSurface>(walls.ExteriorWalls);
            interior=new List<PlanarSurface>(walls.InteriorWalls);
            reveals=new List<PlanarSurface>(walls.OpeningReveals);
            int firstExterior=exterior.Count,firstInterior=interior.Count;
            foreach(var gable in core.Interiors.Gables)gable.Emit(core,cutters,openings,exterior,interior,reveals);
            RemoveWallCoverage(exterior,walls,firstExterior);
            RemoveWallCoverage(interior,walls,firstInterior);
            return new WallGeometryResult(exterior,interior,reveals);
        }
        // The wall already owns its finish on this side (including portions facing
        // another room). Slab rims and gables only close the remaining exposed area.
        internal static void RemoveWallCoverage(List<PlanarSurface> faces,WallGeometryResult walls,int first=0)
        {
            for(int i=faces.Count-1;i>=first;i--)
            {
                var face=faces[i];
                var plane=face.Plane;
                if(Mathf.Abs(plane.Normal.y)>.00001f || face.Region.IsEmpty)continue;
                var subject=face.Region.CopyPaths();
                var bounds=Clipper.GetBounds(subject);
                var cuts=new Paths64();
                void Collect(IReadOnlyList<PlanarSurface> surfaces)
                {
                    foreach(var wall in surfaces)
                    {
                        var other=wall.Plane;
                        if(wall.Region.IsEmpty || Vector3.Dot(plane.Normal,other.Normal)<.999999f ||
                            Mathf.Abs(Vector3.Dot(plane.Normal,other.Origin-plane.Origin))>.00005f)continue;
                        var projected=new Paths64();
                        bool coplanar=true;
                        foreach(var loop in wall.Region.CopyPaths())
                        {
                            var path=new Path64(loop.Count);
                            foreach(var uv in loop)
                            {
                                var world=other.Unproject(GeometryMath.Vector(uv));
                                if(Mathf.Abs(Vector3.Dot(plane.Normal,world-plane.Origin))>.00005f){coplanar=false;break;}
                                path.Add(GeometryMath.Point(plane.Project(world)));
                            }
                            if(!coplanar)break;
                            if(Clipper.IsPositive(path)!=Clipper.IsPositive(loop))path.Reverse();
                            projected.Add(path);
                        }
                        if(coplanar && bounds.Intersects(Clipper.GetBounds(projected)))cuts.AddRange(projected);
                    }
                }
                Collect(walls.ExteriorWalls);
                Collect(walls.InteriorWalls);
                if(cuts.Count==0)continue;
                var remaining=Clipper.Difference(subject,cuts,FillRule.NonZero);
                if(remaining.Count==0)faces.RemoveAt(i);
                else faces[i]=new PlanarSurface(plane,new PolygonSet2D(remaining),face.MaterialId,face.GroupId,face.FloorIndex,face.Kind,face.VertexColor,face.OpeningCuts);
            }
        }
        internal static Paths64 Cuts(PlaneData plane,List<Vector3[]> cutters,int exclude=-1)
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
        static Paths64 TrimOverlaps(Paths64 region,PlaneData plane,FloorOccupancyData floor,CoreOccupancyData core)
        {
            var cuts=core.Interiors.VaultSection(plane,floor.FloorIndex);
            cuts.AddRange(core.Query.GetOuterPlaneSection(plane,floor.FloorIndex+1).CopyPaths());
            return cuts.Count==0 ? region : Clipper.Difference(region,cuts,FillRule.NonZero);
        }

        static void Faces(FloorOccupancyData floor,IReadOnlyList<BoundaryLoop> loops,bool inside,List<Vector3[]> cutters,List<PlanarSurface> result,CoreOccupancyData core)
        {
            foreach(var loop in loops)for(int i=0;i<loop.Vertices.Count;i++)
            {
                var a=loop.Vertices[i];var b=loop.Vertices[(i+1)%loop.Vertices.Count];
                var origin=new Vector3(a.x,floor.BottomY,a.y);var delta=new Vector3(b.x-a.x,0,b.y-a.y);
                if(delta.sqrMagnitude<.00000001f)continue;
                var normal=Vector3.Cross(Vector3.up,delta).normalized*(inside?-1:1);
                var plane=new PlaneData(origin,delta,Vector3.up,normal);
                float start = 0f, end = delta.magnitude;
                if (inside)
                {
                    float overlap = Mathf.Min(.005f, core.WallThickness * .1f);
                    var previous = loop.Vertices[(i + loop.Vertices.Count - 1) % loop.Vertices.Count];
                    var next = loop.Vertices[(i + 2) % loop.Vertices.Count];
                    var perpendicular = Vector2.Perpendicular((b - a).normalized);
                    // Extend at turns only; overlapping straight runs would be coplanar.
                    if (Mathf.Abs(Vector2.Dot((a - previous).normalized, perpendicular)) > .0001f)
                        start -= overlap;
                    if (Mathf.Abs(Vector2.Dot((next - b).normalized, perpendicular)) > .0001f)
                        end += overlap;
                }
                var openings=Cuts(plane,cutters);
                var region=Clipper.Difference(new Paths64{GeometryMath.Rectangle(start,end,0,floor.TopY-floor.BottomY)},openings,FillRule.NonZero);
                if(inside)
                {
                    // The wall band ends at the structural plate. Where a low pitch
                    // crosses below it, stop the finish at the actual room boundary.
                    // Only the top strip can be displaced. Keep the original turn
                    // overlaps below it, even at a join between rotated rooms.
                    var sample=new PlaneData(origin+normal*.0002f,delta,Vector3.up,normal);
                    var air=core.Interiors.StoreySection(sample,floor.FloorIndex,side:1);
                    float lower=floor.TopY-floor.BottomY-FloorCeilingSolver.CeilingInset;
                    if(lower>0)air.Add(GeometryMath.Rectangle(start,end,0,lower));
                    region=Clipper.Intersect(region,air,FillRule.NonZero);
                }
                if(core.Frames.Count>0)
                {
                    var sample=new PlaneData(origin+normal*(inside ? -.0001f : .0001f),delta,Vector3.up,normal);
                    var cut=inside ? core.Interiors.Section(sample,null,floor.FloorIndex,framesOnly:true) : core.Query.FrameSection(sample,minFloor:floor.FloorIndex);
                    region=Clipper.Difference(region,cut,FillRule.NonZero);
                }
                // Query just outside the room so its own vault retains its perimeter.
                var outside=new PlaneData(origin+normal*(inside ? -.0002f : .0002f),delta,Vector3.up,normal);
                region=TrimOverlaps(region,outside,floor,core);
                result.Add(new PlanarSurface(plane,new PolygonSet2D(region),"wall:"+floor.FloorIndex,(inside?"Interior walls ":"Exterior walls ")+floor.FloorIndex,floor.FloorIndex,inside?SurfaceKind.InteriorWall:SurfaceKind.ExteriorWall,
                    openingCuts:inside?null:new PolygonSet2D(openings)));
            }
        }
    }
}


