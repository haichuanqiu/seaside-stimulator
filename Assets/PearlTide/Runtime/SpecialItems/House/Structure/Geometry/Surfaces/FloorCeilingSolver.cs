using System.Collections.Generic;
using PearlClipperLib;
using UnityEngine;

namespace PearlTide.Presentation.BuildingGeometry
{
    internal static class FloorCeilingSolver
    {
        internal const float FloorTopOffset=.1f;
        const float FloorDepth=.12f;
        // Vertical room head allowance, in world metres. Keep the plan fixed even
        // on steep pitches: offsetting along the normal would move hips and ridges.
        internal const float CeilingInset=.2f;
        internal static PlaneData LiningPlane(PlaneData roof) =>
            new PlaneData(roof.Origin-Vector3.up*CeilingInset,roof.AxisU,roof.AxisV,-roof.Normal);
        public static FloorCeilingResult Solve(CoreOccupancyData core,IReadOnlyList<Opening> openings,IReadOnlyDictionary<(string,int),Paths64> ceilingCuts=null,WallGeometryResult walls=null)
        {
            var floors=new List<PlanarSurface>();var ceilings=new List<PlanarSurface>();
            for(int i=0;i<core.Floors.Count;i++)
            {
                var floor=core.Floors[i];
                if(i==0 || core.Floors[i-1].FloorIndex!=floor.FloorIndex)
                {
                    int firstFloorFace=floors.Count;
                    float floorTop=floor.BottomY+FloorTopOffset;
                    string material="timber:"+floor.FloorIndex, group="Floor "+floor.FloorIndex;
                    // Below the wall base the slab spans the outer contour. At the base
                    // its shoulder meets the wall shell, and the walking surface spans the room.
                    bool upperStorey=i>0;
                    Slab(floor.InnerRegion,upperStorey?floor.BottomY:floorTop-FloorDepth,floorTop,
                        material,group,floor.FloorIndex,SurfaceKind.Floor,floors,openings,
                        stairReveals:upperStorey?ceilings:null,emitBottom:!upperStorey);
                    if(upperStorey)
                        Slab(floor.OuterRegion,floorTop-FloorDepth,floor.BottomY,material,group,
                            floor.FloorIndex,SurfaceKind.Floor,floors,openings,stairReveals:ceilings,emitTop:false);
                    if(i>0)
                        for(int face=floors.Count-1;face>firstFloorFace;face--)
                            FinishInteriorFace(floors,ceilings,face,core,floor.FloorIndex);
                }
                var ceiling=floor.InnerRegion;
                if(i+1<core.Floors.Count && core.Floors[i+1].FloorIndex==floor.FloorIndex)
                    ceiling=new PolygonSet2D(Clipper.Difference(ceiling.CopyPaths(),core.Floors[i+1].InnerRegion.CopyPaths(),FillRule.NonZero));
                if(ceilingCuts!=null && ceilingCuts.Count>0)
                {
                    var keepFlat=new Paths64();
                    foreach(var volume in core.SourceVolumes)
                    {
                        if(volume.FloorIndex!=floor.FloorIndex || Mathf.Abs(volume.TopY-floor.TopY)>.001f)continue;
                        var shape=volume.Footprint.CopyPaths();
                        if(volume.OwnerId!=null && ceilingCuts.TryGetValue((volume.OwnerId,volume.FloorIndex),out var opening))
                            shape=Clipper.Difference(shape,opening,FillRule.NonZero);
                        // Same-storey height changes are already resolved by the floor bands above.
                        // Resolve the slab against neighbouring room air on each face after extrusion.
                        var underside=new PlaneData(Vector3.up*(floor.TopY-CeilingInset+.0001f),Vector3.right,Vector3.forward,Vector3.down);
                        shape=Clipper.Difference(shape,core.Interiors.Section(underside,null,volume.FloorIndex+1),FillRule.NonZero);
                        keepFlat.AddRange(shape);
                    }
                    ceiling=new PolygonSet2D(Clipper.Intersect(ceiling.CopyPaths(),Clipper.Union(keepFlat,FillRule.NonZero),FillRule.NonZero));
                }
                if(ceiling.IsEmpty)continue;
                int first=ceilings.Count;
                float bottom=floor.TopY-CeilingInset;
                float ceilingTop=bottom+.12f;
                var slabPlan=ceiling.CopyPaths();
                Slab(new PolygonSet2D(slabPlan),bottom,ceilingTop,"wall:"+floor.FloorIndex,"Ceiling "+floor.FloorIndex,
                    floor.FloorIndex+1,SurfaceKind.Ceiling,ceilings,openings);
                core.Interiors.TrimSlab(ceilings,first,null,floor.FloorIndex,framesOnly:true,includeVaults:true);
                foreach(var upper in core.Floors)
                {
                    if(upper.FloorIndex!=floor.FloorIndex+1)continue;
                    float soffit=upper.BottomY+FloorTopOffset-FloorDepth;
                    if(soffit<ceilingTop-.0001f || soffit>floor.TopY+.001f)break;

                    // Continue the supported ceiling to the OUTSIDE of the upper wall.
                    // Offset the complete contact polygon so both edges share a miter at corners.
                    var outer=upper.OuterRegion.CopyPaths();
                    var contact=Clipper.Intersect(slabPlan,upper.InnerRegion.CopyPaths(),FillRule.NonZero);
                    if(contact.Count==0)break;
                    var reach=Clipper.InflatePaths(contact,core.WallThickness*GeometryMath.Scale,JoinType.Miter,EndType.Polygon);
                    var shoulder=Clipper.Intersect(reach,Clipper.Difference(outer,upper.InnerRegion.CopyPaths(),FillRule.NonZero),FillRule.NonZero);
                    var added=Clipper.Difference(shoulder,slabPlan,FillRule.NonZero);
                    var overlap=Clipper.Intersect(slabPlan,outer,FillRule.NonZero);
                    overlap.AddRange(shoulder);
                    overlap=Clipper.Union(overlap,FillRule.NonZero);
                    if(added.Count>0)
                        Slab(new PolygonSet2D(added),bottom,ceilingTop,"wall:"+floor.FloorIndex,"Ceiling "+floor.FloorIndex,
                            floor.FloorIndex+1,SurfaceKind.Ceiling,ceilings,openings,emitTop:false);
                    if(overlap.Count>0 && soffit>ceilingTop+.0001f)
                        Slab(new PolygonSet2D(overlap),ceilingTop,soffit,"wall:"+floor.FloorIndex,"Ceiling "+floor.FloorIndex,
                            floor.FloorIndex+1,SurfaceKind.Ceiling,ceilings,openings,sidesOnly:true);
                    break;
                }
            }
            if(walls!=null)
            {
                WallSolver.RemoveWallCoverage(floors,walls);
                WallSolver.RemoveWallCoverage(ceilings,walls);
            }
            return new FloorCeilingResult(floors,ceilings);
        }
        static void FinishInteriorFace(List<PlanarSurface> floors,List<PlanarSurface> ceilings,int index,CoreOccupancyData core,int level)
        {
            var underside=floors[index];
            var plane=underside.Plane;
            var sample=new PlaneData(plane.Origin+plane.Normal*.0001f,plane.AxisU,plane.AxisV,plane.Normal);
            var rooms=core.Interiors.StoreySection(sample,level-1);
            if(Mathf.Abs(plane.Normal.y)<.001f)
            {
                // A stair reveal runs through the whole floor thickness, including
                // the portion just above the lower room's occupancy volume.
                var below=new PlaneData(sample.Origin-Vector3.up*CeilingInset,plane.AxisU,plane.AxisV,plane.Normal);
                rooms.AddRange(core.Interiors.StoreySection(below,level-1));
                rooms=Clipper.Union(rooms,FillRule.NonZero);
            }
            var footprint=underside.Region.CopyPaths();
            var inside=Clipper.Intersect(footprint,rooms,FillRule.NonZero);
            if(inside.Count==0)return;
            var outside=Clipper.Difference(footprint,rooms,FillRule.NonZero);
            if(outside.Count==0)floors.RemoveAt(index);
            else floors[index]=new PlanarSurface(plane,new PolygonSet2D(outside),underside.MaterialId,underside.GroupId,level,SurfaceKind.Floor);
            ceilings.Add(new PlanarSurface(plane,new PolygonSet2D(inside),"wall:"+(level-1),"Ceiling "+(level-1),level,SurfaceKind.Ceiling));
        }

        internal static void Slab(PolygonSet2D footprint,float bottom,float top,string material,string group,int level,SurfaceKind kind,List<PlanarSurface> result,IReadOnlyList<Opening> openings,bool sidesOnly=false,List<PlanarSurface> stairReveals=null,bool emitTop=true,bool emitBottom=true,string ceilingUnderside=null)
        {
            var upperPlane=new PlaneData(Vector3.up*top,Vector3.right,Vector3.forward,Vector3.up);
            var cuts=new Paths64();
            foreach(var opening in openings)
            {
                if(opening.Profile!=null)
                {
                    var contour=new Path64();
                    foreach(var p in opening.Profile.At(opening.LocalToWorld,top))
                        contour.Add(GeometryMath.Point(new Vector2(p.x,p.z)));
                    if(contour.Count>=3)
                    {
                        if(!Clipper.IsPositive(contour))contour.Reverse();
                        cuts.Add(contour);
                    }
                    continue;
                }
                var corners=GeometryMath.BoxCorners(opening.LocalToWorld,opening.Center,opening.Size);
                float min=float.PositiveInfinity,max=float.NegativeInfinity;
                foreach(var corner in corners){min=Mathf.Min(min,corner.y);max=Mathf.Max(max,corner.y);}
                if(max<bottom||min>top)continue;
                var section=new PlaneData(Vector3.up*((min+max)*.5f),Vector3.right,Vector3.forward,Vector3.up);
                var path=GeometryMath.Section(section,corners,true);
                if(path.Count>=3)cuts.Add(path);
            }
            var original=footprint.CopyPaths();
            var paths=cuts.Count==0?original:Clipper.Difference(original,cuts,FillRule.NonZero);
            var region=new PolygonSet2D(paths);
            if(!sidesOnly)
            {
                if(emitTop)result.Add(new PlanarSurface(upperPlane,region,material,group,level,kind));
                if(emitBottom)
                    result.Add(new PlanarSurface(new PlaneData(Vector3.up*bottom,Vector3.right,Vector3.forward,Vector3.down),
                        region,ceilingUnderside ?? material,ceilingUnderside==null ? group : group+" underside",level,
                        ceilingUnderside==null ? kind : SurfaceKind.Ceiling));
            }
            foreach(var path in paths)
            {
                for(int i=0;i<path.Count;i++)
                {
                    var a=GeometryMath.Vector(path[i]);var b=GeometryMath.Vector(path[(i+1)%path.Count]);
                    var p=new Vector3(a.x,bottom,a.y);var q=new Vector3(b.x,bottom,b.y);
                    var normal=Vector3.Cross(Vector3.up,q-p).normalized;
                    var corners=new[]{p,q,q+Vector3.up*(top-bottom),p+Vector3.up*(top-bottom)};
                    // A face made by the subtraction bounds the stairwell all the way to the tread surface.
                    var test=GeometryMath.Point((a+b)*.5f+new Vector2(normal.x,normal.z)*.0002f);
                    if(stairReveals!=null && cuts.Count>0 && Inside(original,test))
                        stairReveals.Add(GeometryMath.Patch(corners,normal,"wall:"+(level-1),"Ceiling "+(level-1),level,SurfaceKind.Ceiling));
                    else
                        result.Add(GeometryMath.Patch(corners,normal,material,group,level,kind));
                }
            }
        }
        static bool Inside(Paths64 paths,Point64 point)
        {
            int winding=0;
            foreach(var path in paths)
                if(Clipper.PointInPolygon(point,path)==PointInPolygonResult.IsInside)
                    winding+=Clipper.IsPositive(path)?1:-1;
            return winding!=0;
        }
    }
}


