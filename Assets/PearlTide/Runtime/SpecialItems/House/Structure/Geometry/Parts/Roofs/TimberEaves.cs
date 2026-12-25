using System.Collections.Generic;
using PearlClipperLib;
using UnityEngine;

namespace PearlTide.Presentation.BuildingGeometry
{
    internal static class TimberEaves
    {
        const float RimDepth=.158f;
        // Map the thin plank edge and the beam below it as one continuous timber face.
        static Color EdgeColor(PlaneData plane,Vector3 p,float start,float depth)
        {
            var grain=Vector3.Cross(plane.Normal,Vector3.up).normalized;
            float drop=Mathf.Abs(plane.Project(p).y)/Mathf.Max(.001f,Mathf.Abs(plane.AxisV.y));
            return new Color(Vector3.Dot(p,grain),(start+drop)/(BuildingPartSolver.RoofDepth+depth),4,-1);
        }
        // Cut the exposed timber to the actual soffit, including hips and neighbouring rooms.
        internal static BuildingPartResult Build(BuildingPartResult source,BuildingPartResult skin,BuildingPart part,CoreOccupancyData core)
        {
            var output=new List<PlanarSurface>(skin.Surfaces);
            var slopes=new List<(PlaneData plane,Paths64 paths)>();
            string wood="timber:"+part.Id;
            var wall=new Path64();
            foreach(var uv in HousePlanGeometry.Walls(part))
            {
                var v=HousePlanGeometry.World(part,uv);
                wall.Add(GeometryMath.Point(new Vector2(v.x,v.z)));
            }
            var room=Clipper.InflatePaths(new Paths64{wall},(core?.WallThickness??.1f)*GeometryMath.Scale,JoinType.Miter,EndType.Polygon);
            for(int i=0;i<skin.Surfaces.Count;i++)
            {
                var face=skin.Surfaces[i];
                var plane=face.Plane;
                if(face.Kind!=SurfaceKind.Roof || plane.Normal.y>.001f || face.Region.IsEmpty)continue;
                if(face.MaterialId!="roof:"+part.Id)continue;
                // Store along-grain, upslope metres and trim type for MetricTimber.
                bool flat=plane.Normal.y<-.999999f;
                var grain=flat ? part.AxisZ : Vector3.Cross(plane.Normal,Vector3.up).normalized;
                float slope=Mathf.Max(.001f,Vector3.Cross(grain,plane.Normal).y);
                Color Lining(Vector3 p)=>plane.Normal.y>=-.001f ? EdgeColor(plane,p,0,RimDepth) :
                    new Color(Vector3.Dot(p-part.Center,grain),flat ? Vector3.Dot(p-part.Center,part.AxisX) : (p.y-part.Center.y+BuildingPartSolver.RoofDepth)/slope,1,-1);
                output[i]=new PlanarSurface(plane,face.Region,wood,"Timber eaves "+part.Id,face.FloorIndex,face.Kind,Lining);
                if(plane.Normal.y>=-.001f)continue;
                // A single pitch can contain several triangles with unrelated local axes.
                // Union in plan before cutting the perimeter and spacing the rafters.
                int index=slopes.FindIndex(s=>(s.plane.Normal-plane.Normal).sqrMagnitude<1e-8f &&
                    Mathf.Abs(Vector3.Dot(s.plane.Origin-plane.Origin,plane.Normal))<.0001f);
                if(index<0){index=slopes.Count;slopes.Add((plane,new Paths64()));}
                slopes[index].paths.AddRange(VaultedCeiling.Plan(plane,face.Region.CopyPaths()));
            }
            foreach(var (plane,paths) in slopes)
            {
                var plan=Clipper.Union(paths,FillRule.NonZero);
                // Reprojection can leave hairline cracks along triangulation edges.
                Paths64 Offset(Paths64 p,double d)=>Clipper.InflatePaths(p,d*GeometryMath.Scale,JoinType.Miter,EndType.Polygon);
                if(plan.Count>1)plan=Offset(Offset(plan,.0001),-.0001);
                var outside=part.SupportHeight>0 ? plan : Clipper.Difference(plan,room,FillRule.NonZero);
                var exposed=VaultedCeiling.OnSlope(plane,outside);
                float slope=Vector3.Cross(plane.Normal,Vector3.up).magnitude;
                if(exposed.Count==0)continue;
                var along=slope<.0001f ? part.AxisX : Vector3.ProjectOnPlane(Vector3.down,plane.Normal).normalized;
                if(along==Vector3.zero)continue;
                var axis=Vector3.Cross(plane.Normal,along);
                var u=plane.Project(plane.Origin+axis);
                var v=plane.Project(plane.Origin+along);
                float lo=float.MaxValue,hi=float.MinValue,reach=0;
                foreach(var path in exposed)foreach(var pt in path)
                {
                    var p=GeometryMath.Vector(pt);
                    float x=Vector2.Dot(p,u);
                    lo=Mathf.Min(lo,x);hi=Mathf.Max(hi,x);
                    reach=Mathf.Max(reach,Mathf.Abs(Vector2.Dot(p,v)));
                }
                int count=Mathf.Clamp(Mathf.RoundToInt((hi-lo)/(part.SupportHeight>0 ? .58f : .84f)),1,64);
                var ribs=new Paths64();
                var end=v*(reach+.01f);
                var apex=plane.Project(part.Center+part.AxisY*(part.RidgeHeight-BuildingPartSolver.RoofDepth));
                float rise=part.RidgeHeight/Mathf.Max(.001f,slope);
                bool radial=source.RadialEaves!=null && rise>.4f;
                Vector2 Station(float x,float h)=>apex+u*((x-Vector2.Dot(apex,u))*(1-h/rise))+v*(rise-h);
                // Radial faces already have a full rafter at each fold.
                // Leave a whole bay at both ends so those members don't double up.
                int bays=radial?Mathf.Max(2,count):count;
                for(int j=radial?1:0;j<bays;j++)
                {
                    float x=Mathf.Lerp(lo,hi,(radial?j:j+.5f)/bays);
                    var a=radial?Station(x,0):u*x-end;
                    var b=radial?Station(x,rise*.98f):u*x+end;
                    var half=u*.065f;
                    ribs.Add(new Path64{GeometryMath.Point(a-half),GeometryMath.Point(a+half),GeometryMath.Point(b+half),GeometryMath.Point(b-half)});
                }
                // The ring follows wall plates, rake edges and both sides of every hip.
                // Half-widths meet on the fold. All short jack rafters end inside this ring.
                var field=Offset(exposed,radial?-.085:-.115);
                Extrude(Clipper.Difference(exposed,field,FillRule.NonZero),RimDepth);
                var members=Clipper.Intersect(field,ribs,FillRule.NonZero);
                members.RemoveAll(path=>System.Math.Abs(Clipper.Area(path))<.015*GeometryMath.Scale*GeometryMath.Scale);
                Extrude(members,.12f);
                void Extrude(Paths64 cut,float depth)
                {
                    if(cut.Count==0)return;
                    var drop=Vector3.down*depth;
                    var bottom=new PlaneData(plane.Origin+drop,plane.AxisU,plane.AxisV,plane.Normal);
                    string group="Rafters "+part.Id;
                    Color Beam(Vector3 p)=>new Color(Vector3.Dot(p,along),Vector3.Dot(p,axis),3,-1);
                    output.Add(new PlanarSurface(bottom,new PolygonSet2D(cut),wood,group,source.FloorIndex,SurfaceKind.RoofDecoration,Beam));
                    foreach(var loop in cut)for(int j=0;j<loop.Count;j++)
                    {
                        var a=plane.Unproject(GeometryMath.Vector(loop[j]));
                        var b=plane.Unproject(GeometryMath.Vector(loop[(j+1)%loop.Count]));
                        var normal=Vector3.Cross(Vector3.up,b-a);
                        if(normal.sqrMagnitude<1e-8f)continue;
                        if(Vector3.Cross(plane.AxisU,plane.AxisV).y>0)normal=-normal;
                        var side=GeometryMath.Patch(new[]{a,b,b+drop,a+drop},normal.normalized,wood,group,source.FloorIndex,SurfaceKind.RoofDecoration);
                        Color Edge(Vector3 p)=>EdgeColor(side.Plane,p,BuildingPartSolver.RoofDepth,depth);
                        output.Add(new PlanarSurface(side.Plane,side.Region,wood,group,source.FloorIndex,side.Kind,Edge));
                    }
                }
            }
            source.Roof?.TrimFinish(output,skin.Surfaces.Count);
            return new BuildingPartResult(source.PartId,output,skin.FloorIndex,new List<GeneratedSegment>(skin.Segments),
                new List<GeneratedObject>(skin.Objects),source.RadialEaves,source.Roof);
        }
    }
}
