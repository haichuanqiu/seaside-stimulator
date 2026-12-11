using System.Collections.Generic;
using System.Linq;
using Clipper2Lib;
using UnityEngine;

namespace CoralBayNext.Presentation.BuildingGeometry
{
    internal static partial class BuildingPartSolver
    {
        static BuildingPartResult PolygonRidge(BuildingPart part,CoreOccupancyData core,bool clip,float thickness,bool slopesOnly=false)
        {
            var walls=HousePlanGeometry.Walls(part);
            var rim=HousePlanGeometry.RidgeEaves(walls,(part.Width-part.WallWidth)*.5f,(part.Length-part.WallLength)*.5f,
                part.RidgeBackInset,part.RidgeFrontInset,part.LeftExtension,part.RightExtension,part.FrontExtension,part.BackExtension);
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
                result.Add(new PlanarSurface(plane,new PolygonSet2D(paths),"roof:"+part.Id,group,part.FloorIndex+1,SurfaceKind.Roof));
            }

            if(slopesOnly)return new BuildingPartResult(part.Id,result,part.FloorIndex+1);
            var roof=SealRoof(result,core,clip,group,"fascia:"+part.Id,part);
            return new BuildingPartResult(part.Id,result,part.FloorIndex+1,roof:roof);
        }
    }
}
