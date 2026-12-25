using System.Collections.Generic;
using System.Linq;
using PearlClipperLib;
using UnityEngine;

namespace PearlTide.Presentation.BuildingGeometry
{
    internal static partial class BuildingPartSolver
    {
        internal const float FrameCeilingFraction=.6f;

        // Same box indexing as GeometryMath.Section. At a triangular crown the top
        // pairs coincide; the section hull naturally reduces them to a ridge.
        internal static Vector3[] FrameCorners(BuildingPart part,float margin=0)
        {
            var corners=new Vector3[8];
            for(int i=0;i<8;i++)
            {
                bool top=(i&2)!=0;
                float halfWidth=(top?part.WallWidth:part.Width)*.5f+margin;
                corners[i]=part.Center+part.AxisX*((i&1)==0?-halfWidth:halfWidth)
                    +part.AxisZ*((i&4)==0?-.5f*part.Length-margin:.5f*part.Length+margin)
                    +part.AxisY*(top?part.RidgeHeight:0);
            }
            return corners;
        }

        internal static BuildingPartResult FrameRoom(BuildingPart part,CoreOccupancyData core,float thickness,
            IReadOnlyList<Opening> openings,IReadOnlyList<Opening> floorCuts)
        {
            var surfaces=new List<PlanarSurface>();
            var corners=FrameCorners(part);
            var basePath=new Path64();
            foreach(int i in new[]{0,1,5,4})basePath.Add(GeometryMath.Point(new Vector2(corners[i].x,corners[i].z)));
            float top=part.Center.y+FloorCeilingSolver.FloorTopOffset;
            var floorRegion=GeometryMath.Region(basePath);
            if(core!=null)
            {
                var shared=new Paths64();
                foreach(var band in core.Floors)
                    if(band.FloorIndex==part.FloorIndex && Mathf.Abs(band.BottomY-part.Center.y)<.001f)
                        shared.AddRange(band.InnerRegion.CopyPaths());
                foreach(var frame in core.Frames)
                {
                    if(frame.FloorIndex!=part.FloorIndex || string.CompareOrdinal(frame.Id,part.Id)>=0)continue;
                    // These coordinates are in world XZ, like the core floor contours.
                    var plane=new PlaneData(Vector3.up*part.Center.y,Vector3.right,Vector3.forward,Vector3.up);
                    var footprint=GeometryMath.Section(plane,FrameCorners(frame),true);
                    if(footprint.Count>=3)shared.Add(footprint);
                }
                if(shared.Count>0)floorRegion=new PolygonSet2D(Clipper.Difference(floorRegion.CopyPaths(),shared,FillRule.NonZero));
            }
            var stairCuts=floorCuts??System.Array.Empty<Opening>();
            float soffit=top-.12f;
            string floorGroup="Frame floor "+part.Id, floorMaterial="floor:"+part.Id;
            var soffitPlane=new PlaneData(Vector3.up*soffit,Vector3.right,Vector3.forward,Vector3.up);
            var lowerAir=core?.Interiors.StoreySection(soffitPlane,part.FloorIndex-1,side:-1);
            if(lowerAir!=null && lowerAir.Count>0)
            {
                // The walking face stops at the inner wall. Its underside must reach the
                // surrounding shell, where the wall planes meet it at a different height.
                var floorPlan=floorRegion.CopyPaths();
                var reach=Clipper.InflatePaths(floorPlan,(thickness+.005f)*GeometryMath.Scale,
                    JoinType.Miter,EndType.Polygon);
                var contact=Clipper.InflatePaths(Clipper.Union(lowerAir,FillRule.NonZero),
                    .002f*GeometryMath.Scale,JoinType.Miter,EndType.Polygon);
                var shoulder=Clipper.Intersect(reach,contact,FillRule.NonZero);
                shoulder.AddRange(floorPlan);
                var underside=new PolygonSet2D(Clipper.Union(shoulder,FillRule.NonZero));
                FloorCeilingSolver.Slab(floorRegion,part.Center.y,top,floorMaterial,floorGroup,part.FloorIndex,
                    SurfaceKind.Floor,surfaces,stairCuts,emitBottom:false);
                FloorCeilingSolver.Slab(underside,soffit,part.Center.y,floorMaterial,floorGroup,part.FloorIndex,
                    SurfaceKind.Floor,surfaces,stairCuts,emitTop:false,ceilingUnderside:"ceilingBelow:"+part.Id);
                var lip=Clipper.Difference(underside.CopyPaths(),floorPlan,FillRule.NonZero);
                if(lip.Count>0)
                {
                    var cap=new List<PlanarSurface>();
                    FloorCeilingSolver.Slab(new PolygonSet2D(lip),soffit,part.Center.y,floorMaterial,floorGroup,
                        part.FloorIndex,SurfaceKind.Floor,cap,stairCuts,emitBottom:false);
                    surfaces.AddRange(cap.Where(face=>face.Plane.Normal.y>.99f));
                }
            }
            else
                FloorCeilingSolver.Slab(floorRegion,soffit,top,floorMaterial,floorGroup,
                    part.FloorIndex,SurfaceKind.Floor,surfaces,stairCuts);

            if(part.Ceiling==CeilingSurface.FlatFrame)
            {
                var plan=new Path64();
                foreach(int i in new[]{0,1,5,4})
                {
                    var p=Vector3.Lerp(corners[i],corners[i+2],FrameCeilingFraction);
                    plan.Add(GeometryMath.Point(new Vector2(p.x,p.z)));
                }
                float y=part.Center.y+part.RidgeHeight*FrameCeilingFraction;
                var footprint=GeometryMath.Region(plan);
                int first=surfaces.Count;
                FloorCeilingSolver.Slab(footprint,y,y+.12f,"ceiling:"+part.Id,"Frame ceiling "+part.Id,
                    part.FloorIndex+1,SurfaceKind.Ceiling,surfaces,floorCuts??System.Array.Empty<Opening>());
                if(core!=null)core.Interiors.TrimSlab(surfaces,first,part.OwnerId,part.FloorIndex);
            }

            void Face(Vector3[] points,Vector3 normal,string group,SurfaceKind kind,string slot="wall")
            {
                var patch=GeometryMath.Patch(points,normal,slot+":"+part.Id,group+" "+part.Id,part.FloorIndex,kind);
                var region=patch.Region.CopyPaths();
                if(core!=null)
                {
                    bool lining=kind==SurfaceKind.InteriorWall;
                    var sample=new PlaneData(patch.Plane.Origin+normal*(lining ? -.0001f : .0001f),patch.Plane.AxisU,patch.Plane.AxisV,normal);
                    var cut=lining ? core.Interiors.Section(sample,part.OwnerId,part.FloorIndex) : core.Query.ForeignSection(sample,part.Id,part.FloorIndex);
                    if(!lining)cut.AddRange(core.Interiors.RoofSection(sample,null,part.OwnerId,part.FloorIndex));
                    region=Clipper.Difference(region,cut,FillRule.NonZero);
                }
                if(openings!=null)
                    foreach(var opening in openings)
                    {
                        var size=opening.Size;
                        size.z+=2*thickness/Mathf.Max(.001f,opening.LocalToWorld.MultiplyVector(Vector3.forward).magnitude);
                        var cut=GeometryMath.Section(patch.Plane,opening.Corners(size),true);
                        if(cut.Count>=3)region=Clipper.Difference(region,new Paths64{cut},FillRule.NonZero);
                    }
                if(core!=null && part.FloorIndex>0 && kind==SurfaceKind.ExteriorWall && region.Count>0)
                {
                    int level=part.FloorIndex-1;
                    var adjacentAir=core.Interiors.StoreySection(patch.Plane,level,side:1);
                    var inside=Clipper.Intersect(region,adjacentAir,FillRule.NonZero);
                    if(inside.Count>0)
                    {
                        region=Clipper.Difference(region,inside,FillRule.NonZero);
                        var lowerFrame=core.Frames.FirstOrDefault(frame=>frame.OwnerId==part.OwnerId && frame.FloorIndex==level);
                        string material="interiorWall:"+(lowerFrame?.Id ?? part.OwnerId);
                        var lining=new PlanarSurface(patch.Plane,new PolygonSet2D(inside),material,
                            "Frame storey return "+part.Id,level,SurfaceKind.InteriorWall);
                        surfaces.AddRange(CoreFinishRegions.AssignInteriorReturns(new[]{lining},core));
                    }
                }
                if(region.Count>0)surfaces.Add(new PlanarSurface(patch.Plane,new PolygonSet2D(region),patch.MaterialId,patch.GroupId,part.FloorIndex,kind));
            }
            void Panel(int first,int second,int third,int fourth,Vector3 outward)
            {
                var points=part.WallWidth<.00001f && (corners[third]-corners[fourth]).sqrMagnitude<1e-10f ?
                    new[]{corners[first],corners[second],corners[third]} : new[]{corners[first],corners[second],corners[third],corners[fourth]};
                var normal=Vector3.Cross(points[1]-points[0],points[2]-points[0]).normalized;
                if(Vector3.Dot(normal,outward)<0)normal=-normal;
                bool gable=Mathf.Abs(Vector3.Dot(normal,part.AxisZ))>.999f;
                Face(points,-normal,"Frame interior",SurfaceKind.InteriorWall,"interiorWall");
                var outer=new Vector3[points.Length];
                for(int i=0;i<points.Length;i++)outer[i]=points[i]+normal*thickness;
                Face(outer,normal,"Frame exterior",SurfaceKind.ExteriorWall);
                if(!gable)return;
                for(int i=0;i<points.Length;i++)
                {
                    int j=(i+1)%points.Length;
                    var edge=points[j]-points[i];
                    if(Mathf.Abs(edge.y)<.00001f)continue;
                    var outEdge=Vector3.Cross(edge,normal).normalized;
                    if(Vector3.Dot(outEdge,(points[i]+points[j])*.5f-(part.Center+part.AxisY*part.RidgeHeight*.4f))<0)outEdge=-outEdge;
                    Face(new[]{points[i],points[j],outer[j],outer[i]},outEdge,"Gable edge",SurfaceKind.ExteriorWall);
                }
                if(openings==null)return;
                // Cut a real jamb through the gable thickness, including triangular ends.
                var slab=new Vector3[8];
                for(int i=0;i<4;i++)
                {
                    int k=i<2 ? i : 5-i;
                    slab[k]=points[Mathf.Min(i,points.Length-1)];slab[k+4]=slab[k]+normal*thickness;
                }
                foreach(var opening in openings)
                {
                    var box=opening.Corners(opening.Size);
                    var middle=(box[0]+box[7])*.5f;
                    foreach(var indices in new[]{new[]{0,4,6,2},new[]{1,3,7,5},new[]{0,1,5,4},new[]{2,6,7,3}})
                    {
                        if(!opening.DrawJamb(indices))continue;
                        var a=box[indices[0]];var b=box[indices[1]];var c=box[indices[2]];
                        var n=Vector3.Cross(b-a,c-a).normalized;
                        if(n==Vector3.zero)continue;
                        if(Vector3.Dot(n,middle-a)<0)n=-n;
                        var patch=GeometryMath.Patch(new[]{a,b,c,box[indices[3]]},n,"wall:"+part.Id,"Frame jamb "+part.Id,part.FloorIndex,SurfaceKind.OpeningReveal);
                        var section=GeometryMath.Section(patch.Plane,slab,true);
                        var reveal=Clipper.Intersect(patch.Region.CopyPaths(),new Paths64{section},FillRule.NonZero);
                        if(core!=null)reveal=Clipper.Difference(reveal,core.Query.ForeignSection(patch.Plane,part.Id,part.FloorIndex),FillRule.NonZero);
                        if(reveal.Count>0)surfaces.Add(new PlanarSurface(patch.Plane,new PolygonSet2D(reveal),patch.MaterialId,patch.GroupId,part.FloorIndex,patch.Kind));
                    }
                }
            }
            Panel(0,1,3,2,-part.AxisZ);
            Panel(5,4,6,7,part.AxisZ);
            Panel(4,0,2,6,-part.AxisX);
            Panel(1,5,7,3,part.AxisX);
            return new BuildingPartResult(part.Id,surfaces,part.FloorIndex);
        }
    }
}
