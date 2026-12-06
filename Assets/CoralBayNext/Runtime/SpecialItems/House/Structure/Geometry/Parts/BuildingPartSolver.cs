using System.Collections.Generic;
using Clipper2Lib;
using UnityEngine;

namespace CoralBayNext.Presentation.BuildingGeometry
{
    internal static partial class BuildingPartSolver
    {
        public static BuildingPartResult Solve(BuildingPart part,CoreOccupancyData core)
        {
            switch(part.Kind)
            {
                case BuildingPartKind.ConeRoof:return Cone(part,core,true);
                case BuildingPartKind.Balcony:return Balcony(part,core,true,core.WallThickness);
                case BuildingPartKind.AdjustableRidgeRoof:return AdjustableRidge(part,core,true);
                default:throw new System.NotSupportedException("No solver for building part: "+part.Kind);
            }
        }
        public static List<BuildingPartResult> SolveAll(IReadOnlyList<BuildingPart> parts,CoreOccupancyData core)
        {var result=new List<BuildingPartResult>();foreach(var part in parts)result.Add(Solve(part,core));return result;}
        public static BuildingPartResult Preview(BuildingPart part,float wallThickness)
        { return part.Kind==BuildingPartKind.ConeRoof?Cone(part,null,false,wallThickness):part.Kind==BuildingPartKind.Balcony?Balcony(part,null,false,wallThickness):part.Kind==BuildingPartKind.AdjustableRidgeRoof?AdjustableRidge(part,null,false,wallThickness):throw new System.NotSupportedException("No solver for building part: "+part.Kind); }
        // Defer thickness until all adjoining roof patches have been collected.
        static void AddRoofSurface(List<PlanarSurface> output,PlanarSurface top,CoreOccupancyData core,bool clip)
        {
            output.Add(top);
        }
        static void SealRoof(List<PlanarSurface> output,CoreOccupancyData core,bool clip,string group,string edgeMaterial=null)
        {
            const float thickness=.12f;
            var tops=new List<PlanarSurface>();foreach(var surface in output)if(surface.GroupId==group)tops.Add(surface);
            var offset=Vector3.down*thickness;
            foreach(var top in tops)
            {
                var bottomPlane=new PlaneData(top.Plane.Origin+offset,top.Plane.AxisU,top.Plane.AxisV,-top.Plane.Normal);
                var bottom=clip?Clipper.Difference(top.Region.CopyPaths(),core.Query.GetOuterPlaneSection(bottomPlane).CopyPaths(),FillRule.NonZero):top.Region.CopyPaths();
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
                        // Clipper contours wind around the top face.  The offset points
                        // down into the slab, so its cross product faces inward; flip
                        // it to make the connecting face visible from outside (holes
                        // use the opposite winding and therefore face their opening).
                        var normal=Vector3.Cross(offset,b-a).normalized;
                        var edge=GeometryMath.Patch(new[]{a,b,b+offset,a+offset},normal,edgeMaterial ?? top.MaterialId,edgeMaterial ?? top.GroupId,top.FloorIndex,top.Kind);
                        var region=clip?Clipper.Difference(edge.Region.CopyPaths(),core.Query.GetOuterPlaneSection(edge.Plane).CopyPaths(),FillRule.NonZero):edge.Region.CopyPaths();
                        output.Add(new PlanarSurface(edge.Plane,new PolygonSet2D(region),edge.MaterialId,edge.GroupId,edge.FloorIndex,edge.Kind));
                    }
                    foreach(var interval in covered){if(interval.x>cursor)Edge(cursor,interval.x);cursor=Mathf.Max(cursor,interval.y);}
                    Edge(cursor,length);
                }
            }
        }
    }
}

