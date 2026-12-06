using System.Collections.Generic;
using System.Linq;
using Clipper2Lib;
using UnityEngine;

namespace CoralBayNext.Presentation.BuildingGeometry
{
    internal static partial class BuildingPartSolver
    {
        static BuildingPartResult PolygonRidge(BuildingPart part,CoreOccupancyData core,bool clip,float thickness)
        {
            var walls=HousePlanGeometry.Walls(part);
            var rim=HousePlanGeometry.RidgeEaves(walls,(part.Width-part.WallWidth)*.5f,(part.Length-part.WallLength)*.5f,
                part.RidgeBackInset,part.RidgeFrontInset);
            var wallEdges=HousePlanGeometry.Expand(walls,thickness);
            var outline=new Paths64{new Path64(rim.Select(GeometryMath.Point))};
            var ends=HousePlanGeometry.RidgeEnds(rim,part.RidgeBackInset,part.RidgeFrontInset);
            HousePlanGeometry.BoundsOf(rim,out var min,out var max);
            var result=new List<PlanarSurface>();
            string group="Adjustable roof "+part.Id;
            // Each face is the region where its slope is the lowest. Their intersection
            // with the plan handles disconnected slopes and leaves courtyards open.
            var slopes=new List<Vector3>{
                new(-1/min.x,0,1),new(-1/max.x,0,1)
            };
            if(ends.x-min.y>.0001f)slopes.Add(new Vector3(0,1/(ends.x-min.y),-min.y/(ends.x-min.y)));
            if(max.y-ends.y>.0001f)slopes.Add(new Vector3(0,-1/(max.y-ends.y),max.y/(max.y-ends.y)));
            float Value(Vector3 f,Vector2 p)=>f.x*p.x+f.y*p.y+f.z;
            float Height(Vector2 p)=>Mathf.Clamp01(slopes.Min(f=>Value(f,p)))*part.RidgeHeight;
            Vector3 World(Vector2 p,float height)=>HousePlanGeometry.World(part,p,height);
            foreach(var slope in slopes)
            {
                var cell=new List<Vector2>{min,new(max.x,min.y),max,new(min.x,max.y)};
                foreach(var other in slopes)
                {
                    if(slope==other || cell.Count==0)continue;
                    var cut=new List<Vector2>();
                    var a=cell[cell.Count-1];float da=Value(slope-other,a);
                    foreach(var b in cell)
                    {
                        float db=Value(slope-other,b);
                        if((da<0)!=(db<0))cut.Add(Vector2.Lerp(a,b,da/(da-db)));
                        if(db<=0)cut.Add(b);
                        a=b;da=db;
                    }
                    cell=cut;
                }
                if(cell.Count<3)continue;
                var paths=Clipper.Intersect(outline,new Paths64{new Path64(cell.Select(GeometryMath.Point))},FillRule.NonZero);
                if(paths.Count==0)continue;
                var u=(part.AxisX+part.AxisY*(slope.x*part.RidgeHeight)).normalized;
                var v=part.AxisZ+part.AxisY*(slope.y*part.RidgeHeight);
                var normal=Vector3.Cross(v,u).normalized;
                var plane=new PlaneData(World(Vector2.zero,slope.z*part.RidgeHeight),u,Vector3.Cross(normal,u),normal);
                foreach(var path in paths)
                {
                    for(int i=0;i<path.Count;i++)
                    {
                        var p=GeometryMath.Vector(path[i]);
                        path[i]=GeometryMath.Point(plane.Project(World(p,Value(slope,p)*part.RidgeHeight)));
                    }
                    path.Reverse();
                }
                if(clip)paths=Clipper.Difference(paths,core.Query.GetOuterPlaneSection(plane).CopyPaths(),FillRule.NonZero);
                result.Add(new PlanarSurface(plane,new PolygonSet2D(paths),"roof:"+part.Id,group,part.FloorIndex+1,SurfaceKind.Roof));
            }

            // Close the space above each actual wall up to the lower envelope of the roof faces.
            for(int i=0;i<wallEdges.Length;i++)
            {
                var a=wallEdges[i];var b=wallEdges[(i+1)%wallEdges.Length];
                var stops=new SortedSet<float>{0,1};
                for(int j=0;j<slopes.Count;j++)for(int k=0;k<j;k++)
                {
                    var d=slopes[j]-slopes[k];float start=Value(d,a),end=Value(d,b);
                    if(start*end<0)stops.Add(start/(start-end));
                }
                var vertices=new List<Vector3>{World(a,0),World(b,0)};
                foreach(float t in stops.Reverse())
                {
                    var p=Vector2.Lerp(a,b,t);
                    vertices.Add(World(p,Height(p)));
                }
                if(vertices.All(v=>v.y<=part.Center.y+.00001f))continue;
                var outward=Vector3.Cross(Vector3.up,vertices[1]-vertices[0]).normalized;
                var face=GeometryMath.Patch(vertices,outward,"wall:"+part.Id,"Adjustable gable "+part.Id+"/"+i,part.FloorIndex+1,SurfaceKind.Roof);
                var region=clip?new PolygonSet2D(Clipper.Difference(face.Region.CopyPaths(),core.Query.GetOuterPlaneSection(face.Plane).CopyPaths(),FillRule.NonZero)):face.Region;
                foreach(var n in new[]{outward,-outward})
                    result.Add(new PlanarSurface(new PlaneData(face.Plane.Origin,face.Plane.AxisU,face.Plane.AxisV,n),region,face.MaterialId,face.GroupId,face.FloorIndex,face.Kind));
            }
            SealRoof(result,core,clip,group,"fascia:"+part.Id);
            return new BuildingPartResult(part.Id,result,part.FloorIndex+1);
        }
    }
}
