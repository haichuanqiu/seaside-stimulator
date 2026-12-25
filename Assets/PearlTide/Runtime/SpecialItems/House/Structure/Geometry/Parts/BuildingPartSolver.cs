using System.Collections.Generic;
using PearlClipperLib;
using UnityEngine;

namespace PearlTide.Presentation.BuildingGeometry
{
    internal static partial class BuildingPartSolver
    {
        public static BuildingPartResult Solve(BuildingPart part,CoreOccupancyData core)
        {
            switch(part.Kind)
            {
                case BuildingPartKind.TaperedRoom:return FrameRoom(part,core,core.WallThickness,null,null);
                case BuildingPartKind.ConeRoof:return Cone(part,core,true);
                case BuildingPartKind.Balcony:return Balcony(part,core,true,core.WallThickness);
                case BuildingPartKind.GableCover:
                case BuildingPartKind.AdjustableRidgeRoof:return AdjustableRidge(part,core,true);
                default:throw new System.NotSupportedException("No solver for building part: "+part.Kind);
            }
        }
        public static List<BuildingPartResult> SolveAll(IReadOnlyList<BuildingPart> parts,CoreOccupancyData core)
        {var result=new List<BuildingPartResult>();foreach(var part in parts)result.Add(Solve(part,core));return result;}
        public static BuildingPartResult Preview(BuildingPart part,float wallThickness)
        {
            return part.Kind switch
            {
                BuildingPartKind.ConeRoof=>Cone(part,null,false,wallThickness),
                BuildingPartKind.Balcony=>Balcony(part,null,false,wallThickness),
                BuildingPartKind.TaperedRoom=>FrameRoom(part,null,wallThickness,null,null),
                BuildingPartKind.AdjustableRidgeRoof or BuildingPartKind.GableCover=>AdjustableRidge(part,null,false,wallThickness),
                _=>throw new System.NotSupportedException("No solver for building part: "+part.Kind)
            };
        }
        internal const float RoofDepth=.022f;

        internal static IReadOnlyList<PlanarSurface> UncutSlopes(BuildingPart part,float thickness) =>
            (part.Kind==BuildingPartKind.ConeRoof ? Cone(part,null,false,thickness,true) :
                AdjustableRidge(part,null,false,thickness,true)).Surfaces;

        // Defer thickness until all adjoining roof patches have been collected.
        static void AddRoofSurface(List<PlanarSurface> output,PlanarSurface top,CoreOccupancyData core,bool clip)
        {
            output.Add(top);
        }
        static RoofFootprint SealRoof(List<PlanarSurface> output,CoreOccupancyData core,bool clip,string group,BuildingPart part=null)
        {
            var authored=new Paths64();
            var visible=new Paths64();
            var tops=new List<PlanarSurface>();
            var originals=new List<PlanarSurface>();
            for(int i=0;i<output.Count;i++)
            {
                var face=output[i];
                if(face.GroupId!=group)continue;
                originals.Add(face);
                if(part!=null)
                {
                    var full=face.Region.CopyPaths();
                    authored.AddRange(VaultedCeiling.Plan(face.Plane,full));
                    if(clip)
                    {
                        var paths=Clipper.Difference(full,core.RoofSection(face.Plane,part),FillRule.NonZero);
                        face=new PlanarSurface(face.Plane,new PolygonSet2D(paths),face.MaterialId,face.GroupId,face.FloorIndex,face.Kind);
                        output[i]=face;
                        visible.AddRange(VaultedCeiling.Plan(face.Plane,paths));
                    }
                }
                tops.Add(face);
            }
            var roof=part==null ? null : new RoofFootprint(authored,clip ? visible : authored);
            var vault=part?.Ceiling==CeilingSurface.Vault ? new VaultedCeiling(part,core) : null;
            var offset=Vector3.down*(part==null ? .12f : RoofDepth);
            for(int index=0;index<tops.Count;index++)
            {
                var top=tops[index];
                var bottomPlane=new PlaneData(top.Plane.Origin+offset,top.Plane.AxisU,top.Plane.AxisV,-top.Plane.Normal);
                var bottom=clip?Clipper.Difference(originals[index].Region.CopyPaths(),core.RoofSection(bottomPlane,part),FillRule.NonZero):top.Region.CopyPaths();
                if(vault!=null)bottom=vault.Line(originals[index],bottomPlane,bottom,output);
                output.Add(new PlanarSurface(bottomPlane,new PolygonSet2D(bottom),top.MaterialId,top.GroupId,top.FloorIndex,top.Kind));
                foreach(var path in top.Region.CopyPaths())for(int i=0;i<path.Count;i++)
                {
                    var p=top.Plane.Unproject(GeometryMath.Vector(path[i]));var q=top.Plane.Unproject(GeometryMath.Vector(path[(i+1)%path.Count]));
                    var delta=q-p;float length=delta.magnitude;if(length<.0001f)continue;var axis=delta/length;
                    var covered=new List<Vector2>();
                    foreach(var other in tops)
                    {
                        if(ReferenceEquals(other,top))continue;
                        foreach(var loop in other.Region.CopyPaths())for(int j=0;j<loop.Count;j++)
                        {
                            var a=other.Plane.Unproject(GeometryMath.Vector(loop[j]));var b=other.Plane.Unproject(GeometryMath.Vector(loop[(j+1)%loop.Count]));
                            if(Vector3.Cross(a-p,axis).sqrMagnitude>1e-8f||Vector3.Cross(b-p,axis).sqrMagnitude>1e-8f)continue;
                            float start=Mathf.Max(0,Mathf.Min(Vector3.Dot(a-p,axis),Vector3.Dot(b-p,axis)));
                            float end=Mathf.Min(length,Mathf.Max(Vector3.Dot(a-p,axis),Vector3.Dot(b-p,axis)));
                            if(end-start>.0001f)covered.Add(new Vector2(start,end));
                        }
                    }
                    covered.Sort((a,b)=>a.x.CompareTo(b.x));float cursor=0;
                    void Edge(float start,float end)
                    {
                        if(end-start<.0001f)return;var a=p+axis*start;var b=p+axis*end;
                        // A Boolean intersection is not an eave. Adding a rim here leaves an isolated strip below the cut.
                        if(roof!=null && roof.Removed.Count>0 && !roof.OnEave((a+b)*.5f))return;
                        // Clipper contours wind around the top face.  The offset points
                        // down into the slab, so its cross product faces inward; flip
                        // it to make the connecting face visible from outside (holes
                        // use the opposite winding and therefore face their opening).
                        var normal=Vector3.Cross(offset,b-a).normalized;
                        var edge=GeometryMath.Patch(new[]{a,b,b+offset,a+offset},normal,top.MaterialId,top.GroupId,top.FloorIndex,top.Kind);
                        var region=clip?Clipper.Difference(edge.Region.CopyPaths(),core.RoofSection(edge.Plane,part),FillRule.NonZero):edge.Region.CopyPaths();
                        output.Add(new PlanarSurface(edge.Plane,new PolygonSet2D(region),edge.MaterialId,edge.GroupId,edge.FloorIndex,edge.Kind));
                    }
                    foreach(var interval in covered){if(interval.x>cursor)Edge(cursor,interval.x);cursor=Mathf.Max(cursor,interval.y);}
                    Edge(cursor,length);
                }
            }
            vault?.Finish(output,!clip,roof.Authored);
            if(part!=null && part.SupportHeight>0)PavilionFrame(output,part,clip ? core : null);
            return roof;
        }

        // Work in house metres after resolving the block stretch. Posts reach the
        // storey datum, while the plates keep their section as the canopy moves.
        static void PavilionFrame(List<PlanarSurface> output,BuildingPart part,CoreOccupancyData core)
        {
            const float post=.21f, beam=.19f, depth=.24f;
            const float top=-RoofDepth-.11f;
            var corners=HousePlanGeometry.Walls(part);
            Vector3 At(Vector2 point,float h)=>HousePlanGeometry.World(part,point,h);
            var up=part.AxisY;
            for(int i=0;i<corners.Length;i++)
            {
                var a=corners[i];
                var b=corners[(i+1)%corners.Length];
                var dir=(b-a).normalized;
                var previous=(a-corners[(i+corners.Length-1)%corners.Length]).normalized;
                if(Vector2.Dot(dir,previous)<.9999f)
                    Post(a);

                // Cantilever the tie beams to the dragged eaves, leaving posts fixed.
                if(part.WallOutline==null)
                {
                    float x=(part.Width-part.WallWidth)*.5f,z=(part.Length-part.WallLength)*.5f;
                    float Extension(Vector2 d)=>d.x<-.5f ? x+part.LeftExtension : d.x>.5f ? x+part.RightExtension :
                        d.y<0 ? z+part.BackExtension : z+part.FrontExtension;
                    a-=dir*Extension(-dir);
                    b+=dir*Extension(dir);
                }
                float y=top-depth*.5f;
                // Offset the longitudinal pair vertically at the lap.
                if(Mathf.Abs(dir.y)>.5f)y+=.012f;
                Member(At(a,y),At(b,y),up,depth,beam);
            }

            if(part.WallOutline==null && part.RidgeHeight>0)
            {
                float z=part.WallLength*.5f;
                void OuterBay(float sign,float span)
                {
                    if(span<1.15f)return;
                    float x=sign*(part.WallWidth*.5f+span-.36f);
                    Member(At(new Vector2(x,-z),top-depth*.5f+.012f),At(new Vector2(x,z),top-depth*.5f+.012f),up,depth,beam);
                    foreach(float end in new[]{-z,z})
                    {
                        var point=new Vector2(x,end);
                        Post(point);
                    }
                }
                float overhang=(part.Width-part.WallWidth)*.5f;
                OuterBay(-1,overhang+part.LeftExtension);
                OuterBay(1,overhang+part.RightExtension);
            }

            // Posts belong to the occupied storey, beams to the overhead cutaway.
            void Post(Vector2 point) => Member(At(point,-part.SupportHeight),At(point,top-depth),
                part.AxisX,post,post,SurfaceKind.PavilionPost);

            void Member(Vector3 a,Vector3 b,Vector3 across,float width,float height,SurfaceKind kind=SurfaceKind.Roof)
            {
                if((b-a).sqrMagnitude<1e-6f)return;
                var axis=(b-a).normalized;
                var u=across*(width*.5f);
                var v=Vector3.Cross(axis,across)*(height*.5f);
                var center=(a+b)*.5f;
                var half=(b-a)*.5f;
                void Face(Vector3 offset,Vector3 s,Vector3 t)
                {
                    var p=center+offset;
                    var face=GeometryMath.Patch(new[]{p-s-t,p+s-t,p+s+t,p-s+t},offset.normalized,
                        "timber:"+part.Id,(kind==SurfaceKind.PavilionPost ? "Pavilion posts " : "Pavilion frame ")+part.Id,
                        kind==SurfaceKind.PavilionPost ? part.FloorIndex : part.FloorIndex+1,kind);
                    var region=face.Region;
                    if(core!=null)
                        region=new PolygonSet2D(Clipper.Difference(region.CopyPaths(),core.RoofSection(face.Plane,part),FillRule.NonZero));
                    if(region.IsEmpty)return;
                    var lateral=Vector3.Cross(face.Plane.Normal,axis);
                    Color Grain(Vector3 point)=>new Color(Vector3.Dot(point-a,axis),Vector3.Dot(point-a,lateral),3,-1);
                    output.Add(new PlanarSurface(face.Plane,region,face.MaterialId,face.GroupId,face.FloorIndex,face.Kind,Grain));
                }
                Face(u,v,half);Face(-u,half,v);
                Face(v,half,u);Face(-v,u,half);
                Face(half,u,v);Face(-half,v,u);
            }
        }
    }
}

