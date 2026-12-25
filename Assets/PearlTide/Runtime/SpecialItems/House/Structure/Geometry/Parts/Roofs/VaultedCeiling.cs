using System;
using System.Collections.Generic;
using PearlClipperLib;
using UnityEngine;

namespace PearlTide.Presentation.BuildingGeometry
{
    // Share the weather skin's actual Boolean cut with the other layers of this roof.
    internal sealed class RoofFootprint
    {
        public readonly Paths64 Authored,Removed;
        readonly Rect64 cutBounds;
        Paths64 cutTriangles;
        public RoofFootprint(Paths64 authored,Paths64 visible)
        {
            Authored=Clipper.Union(authored,FillRule.NonZero);
            Removed=ReferenceEquals(authored,visible) ? new Paths64() :
                Clipper.Difference(Authored,Clipper.Union(visible,FillRule.NonZero),FillRule.NonZero);
            cutBounds=Clipper.GetBounds(Removed);
        }

        public bool OnEave(Vector3 point)
        {
            var xz=new Vector2(point.x,point.z);
            foreach(var loop in Authored)
            for(int i=0;i<loop.Count;i++)
            {
                var a=GeometryMath.Vector(loop[i]);
                var edge=GeometryMath.Vector(loop[(i+1)%loop.Count])-a;
                if(edge.sqrMagnitude<1e-12f)continue;
                var nearest=a+edge*Mathf.Clamp01(Vector2.Dot(xz-a,edge)/edge.sqrMagnitude);
                if((nearest-xz).sqrMagnitude<1e-8f)return true;
            }
            return false;
        }

        // Raised tiles and ridge caps can cross a cut even when their support face is trimmed.
        public void TrimFinish(List<PlanarSurface> faces,int first)
        {
            if(Removed.Count==0)return;
            for(int i=faces.Count-1;i>=first;i--)
            {
                var face=faces[i];
                var paths=face.Region.CopyPaths();
                if(paths.Count==0)continue;
                var bounds=new Bounds();
                bool started=false;
                foreach(var loop in paths)
                foreach(var uv in loop)
                {
                    var p=face.Plane.Unproject(GeometryMath.Vector(uv));
                    if(started)bounds.Encapsulate(p);
                    else { bounds=new Bounds(p,Vector3.zero);started=true; }
                }
                if(!started || bounds.max.x*GeometryMath.Scale<cutBounds.left || bounds.min.x*GeometryMath.Scale>cutBounds.right ||
                    bounds.max.z*GeometryMath.Scale<cutBounds.top || bounds.min.z*GeometryMath.Scale>cutBounds.bottom)continue;
                Paths64 cut;
                if(Mathf.Abs(face.Plane.Normal.y)>.01f)cut=VaultedCeiling.OnSlope(face.Plane,Removed);
                else
                {
                    // A vertical trim has zero plan area. Intersect it with the vertical cut volume.
                    cutTriangles??=GeometryMath.Triangulate(new PolygonSet2D(Removed));
                    cut=new Paths64();
                    foreach(var triangle in cutTriangles)
                    {
                        var prism=GeometryMath.Prism(triangle,bounds.min.y-.001f,bounds.max.y+.001f);
                        var section=GeometryMath.Section(face.Plane,prism);
                        if(section.Count>=3)cut.Add(section);
                    }
                }
                var kept=Clipper.Difference(paths,cut,FillRule.NonZero);
                if(kept.Count==0)faces.RemoveAt(i);
                else faces[i]=new PlanarSurface(face.Plane,new PolygonSet2D(kept),face.MaterialId,face.GroupId,
                    face.FloorIndex,face.Kind,face.VertexColor);
            }
        }
    }

    // Work in horizontal plan so the lining ends at the inside of the walls,
    // independently of roof overhang, rotation, cone radius or a concave footprint.
    internal sealed class VaultedCeiling
    {
        readonly BuildingPart part;
        readonly CoreOccupancyData core;
        readonly Paths64 room;
        readonly List<(PlaneData plane,Paths64 plan)> facets=new();
        public VaultedCeiling(BuildingPart part,CoreOccupancyData core)
        {
            this.part=part;
            this.core=core;
            var ring=new Path64();
            foreach(var uv in HousePlanGeometry.Walls(part))
            {
                var p=HousePlanGeometry.World(part,uv);
                ring.Add(GeometryMath.Point(new Vector2(p.x,p.z)));
            }
            if(!Clipper.IsPositive(ring))ring.Reverse();
            room=new Paths64{ring};
        }

        static Paths64 Map(Paths64 paths,Func<Vector2,Vector2> map)
        {
            var result=new Paths64();
            foreach(var path in paths)
            {
                var transformed=new Path64(path.Count);
                foreach(var p in path)transformed.Add(GeometryMath.Point(map(GeometryMath.Vector(p))));
                if(Clipper.Area(transformed)==0)continue;
                if(Clipper.IsPositive(transformed)!=Clipper.IsPositive(path))transformed.Reverse();
                result.Add(transformed);
            }
            return result;
        }
        internal static Paths64 Plan(PlaneData plane,Paths64 paths)=>Map(paths,uv=>
        {
            var p=plane.Unproject(uv);
            return new Vector2(p.x,p.z);
        });
        internal static Vector3 Lift(PlaneData plane,Vector2 p)
        {
            var n=plane.Normal;var o=plane.Origin;
            return new Vector3(p.x,o.y-((p.x-o.x)*n.x+(p.y-o.z)*n.z)/n.y,p.y);
        }

        internal static Paths64 OnSlope(PlaneData plane,Paths64 plan)=>Map(plan,p=>plane.Project(Lift(plane,p)));

        // The eaves keep their original soffit. Recompute every interior cut on
        // the lower plane, including the returns and intersections with other rooms.
        public Paths64 Line(PlanarSurface top,PlaneData outerSoffit,Paths64 exposed,List<PlanarSurface> output)
        {
            var soffit=FloorCeilingSolver.LiningPlane(top.Plane);
            var inner=top.Region.CopyPaths();
            // A neighbour can cover the top of a gable while leaving the lower
            // part of the wall exposed. Clip the return independently of the slope.
            var full=Clipper.Intersect(Plan(soffit,inner),room,FillRule.NonZero);
            if(full.Count>0)facets.Add((soffit,full));
            if(core!=null)
            {
                var cuts=core.Interiors.Section(soffit,part.OwnerId,part.FloorIndex,side:-1);
                cuts.AddRange(core.Interiors.LowerRoomSection(soffit,part.FloorIndex));
                cuts.AddRange(core.Query.GetOuterPlaneSection(soffit,part.FloorIndex+1).CopyPaths());
                // The lining bounds room air. An overlapping weather skin alone cannot open it.
                inner=Clipper.Difference(inner,cuts,FillRule.NonZero);
            }
            var plan=Clipper.Intersect(Plan(soffit,inner),room,FillRule.NonZero);
            var eaves=Clipper.Difference(exposed,OnSlope(outerSoffit,room),FillRule.NonZero);
            if(plan.Count==0)return eaves;
            var lining=OnSlope(soffit,plan);
            output.Add(new PlanarSurface(soffit,new PolygonSet2D(lining),"ceiling:"+part.Id,"Vaulted ceiling "+part.Id,
                top.FloorIndex,SurfaceKind.Ceiling));
            return eaves;
        }

        public void Finish(List<PlanarSurface> output,bool preview,Paths64 authored)
        {
            var perimeter=Clipper.Intersect(room,authored,FillRule.NonZero);
            // Keep the flat perimeter when an adjustable canopy covers only part of the room.
            // In the finished building the ordinary slab solver already supplies that area.
            float bottom=part.Center.y-FloorCeilingSolver.CeilingInset;
            if(preview)
            {
                var rest=Clipper.Difference(room,perimeter,FillRule.NonZero);
                if(rest.Count>0)FloorCeilingSolver.Slab(new PolygonSet2D(rest),bottom,bottom+.12f,"ceiling:"+part.Id,
                    "Ceiling perimeter "+part.Id,part.FloorIndex+1,SurfaceKind.Ceiling,output,Array.Empty<Opening>());
            }
            // Only the perimeter of the union needs a return. Internal triangle
            // edges and hips meet their neighbours directly.
            foreach(var (plane,plan) in facets)
            foreach(var loop in plan)
            for(int i=0;i<loop.Count;i++)
            {
                var a=GeometryMath.Vector(loop[i]);var b=GeometryMath.Vector(loop[(i+1)%loop.Count]);
                var delta=b-a;
                if(delta.sqrMagnitude<1e-8f)continue;
                var left=Vector2.Perpendicular(delta).normalized;
                var sample=(a+b)*.5f-left*.0003f;
                if(Inside(sample,perimeter))continue;
                var p=Lift(plane,a);var q=Lift(plane,b);
                // At a wall only its projection above the wall top needs closing.
                bool canopyEdge=Inside(sample,room);
                if(!canopyEdge && part.Kind==BuildingPartKind.AdjustableRidgeRoof)continue;
                float baseY=canopyEdge?bottom:part.Center.y;
                if(Mathf.Max(p.y,q.y)<=baseY+.0001f)continue;
                if(p.y<baseY)p=Vector3.Lerp(p,q,(baseY-p.y)/(q.y-p.y));
                if(q.y<baseY)q=Vector3.Lerp(q,p,(baseY-q.y)/(p.y-q.y));
                var normal=new Vector3(left.x,0,left.y);
                var face=GeometryMath.Patch(new[]{p,q,new Vector3(q.x,baseY,q.z),new Vector3(p.x,baseY,p.z)},normal,
                    "interiorWall:"+part.Id,"Vault perimeter "+part.Id,part.FloorIndex+1,SurfaceKind.InteriorWall);
                var region=core==null ? face.Region : new PolygonSet2D(Clipper.Difference(face.Region.CopyPaths(),
                    core.Interiors.Section(new PlaneData(face.Plane.Origin-normal*.0001f,face.Plane.AxisU,face.Plane.AxisV,normal),part.OwnerId,part.FloorIndex),FillRule.NonZero));
                if(!region.IsEmpty)output.Add(new PlanarSurface(face.Plane,region,face.MaterialId,face.GroupId,face.FloorIndex,face.Kind));
            }
        }
        static bool Inside(Vector2 point,Paths64 region)
        {
            var p=GeometryMath.Point(point);
            int winding=0;
            foreach(var path in region)
                if(Clipper.PointInPolygon(p,path)!=PointInPolygonResult.IsOutside)winding+=Clipper.IsPositive(path)?1:-1;
            return winding!=0;
        }
    }
}
