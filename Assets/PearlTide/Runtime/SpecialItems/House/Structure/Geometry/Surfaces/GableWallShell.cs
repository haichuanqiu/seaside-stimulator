using System.Collections.Generic;
using PearlClipperLib;
using UnityEngine;

namespace PearlTide.Presentation.BuildingGeometry
{
    internal sealed class GableWallShell
    {
        readonly BuildingPart roof;
        readonly IReadOnlyList<PlanarSurface> slopes;
        readonly List<Vector3[]> prisms=new();
        readonly Paths64 inner,outer;

        public GableWallShell(BuildingPart roof,float thickness,IReadOnlyList<PlanarSurface> faces)
        {
            this.roof=roof;
            slopes=faces;
            var ring=new Path64();
            foreach(var corner in HousePlanGeometry.Walls(roof))
            {
                var p=HousePlanGeometry.World(roof,corner);
                ring.Add(GeometryMath.Point(new Vector2(p.x,p.z)));
            }
            if(!Clipper.IsPositive(ring))ring.Reverse();
            inner=new Paths64{ring};
            outer=Clipper.InflatePaths(inner,thickness*GeometryMath.Scale,JoinType.Miter,EndType.Polygon);
            var shell=Clipper.Difference(outer,inner,FillRule.NonZero);
            foreach(var face in faces)
            {
                if(face.Region.IsEmpty || face.Plane.Normal.y<=GeometryMath.Epsilon)continue;
                var plan=VaultedCeiling.Plan(face.Plane,face.Region.CopyPaths());
                var area=Clipper.Intersect(plan,shell,FillRule.NonZero);
                foreach(var triangle in GeometryMath.Triangulate(new PolygonSet2D(area)))
                {
                    var prism=GeometryMath.Prism(triangle,roof.Center.y,roof.Center.y);
                    for(int i=0;i<3;i++)prism[i+3]=VaultedCeiling.Lift(face.Plane,GeometryMath.Vector(triangle[i]));
                    prisms.Add(prism);
                }
            }
        }

        // Coordinates on a vertical wall, in metres. The intersection of the roof
        // half-planes gives the same ridge and hip silhouette as the rendered roof.
        public static List<Vector2> Profile(BuildingPart roof,IReadOnlyList<PlanarSurface> slopes,PlaneData wall,float width,float clearance=0,Vector3 outerOffset=default)
        {
            float height=roof.Center.y+roof.RidgeHeight-wall.Origin.y;
            var polygon=new List<Vector2>{Vector2.zero,new(width,0),new(width,height),new(0,height)};
            foreach(var face in slopes)
            {
                if(face.Region.IsEmpty || face.Plane.Normal.y<=GeometryMath.Epsilon)continue;
                var slope=face.Plane;
                float inset=Mathf.Max(clearance*slope.Normal.y,Vector3.Dot(outerOffset,slope.Normal));
                if(polygon.Count==0)break;
                float Distance(Vector2 p)=>Vector3.Dot(wall.Unproject(p)-slope.Origin,slope.Normal)+inset;
                var next=new List<Vector2>();
                var a=polygon[polygon.Count-1];float da=Distance(a);
                foreach(var b in polygon)
                {
                    float db=Distance(b);
                    if((da<0)!=(db<0))next.Add(Vector2.Lerp(a,b,da/(da-db)));
                    if(db<=0)next.Add(b);
                    a=b;da=db;
                }
                polygon=next;
            }
            return polygon;
        }

        public void Emit(CoreOccupancyData core,List<Vector3[]> cutters,IReadOnlyList<Opening> openings,List<PlanarSurface> exterior,
            List<PlanarSurface> interior,List<PlanarSurface> reveals)
        {
            void Walls(Paths64 loops,bool inside)
            {
                foreach(var loop in loops)
                for(int i=0;i<loop.Count;i++)
                {
                    var a=GeometryMath.Vector(loop[i]);var b=GeometryMath.Vector(loop[(i+1)%loop.Count]);
                    var delta=new Vector3(b.x-a.x,0,b.y-a.y);
                    if(delta.sqrMagnitude<1e-10f)continue;
                    var outward=Vector3.Cross(Vector3.up,delta).normalized;
                    var normal=inside ? -outward : outward;
                    var plane=new PlaneData(new Vector3(a.x,roof.Center.y,a.y),delta,Vector3.up,normal);
                    Paths64 profiles;
                    if(roof.Kind==BuildingPartKind.ConeRoof)
                    {
                        // Each triangle contributes only over its own span. Extending
                        // all slope planes across a re-entrant plan clips the wall away.
                        var sections=new Paths64();
                        var slice=new PlaneData(plane.Origin-outward*.0001f,plane.AxisU,plane.AxisV,normal);
                        foreach(var prism in prisms)
                        {
                            var path=GeometryMath.Section(slice,prism);
                            if(path.Count>=3)sections.Add(path);
                        }
                        if(sections.Count==0)continue;
                        var span=new Path64{GeometryMath.Point(Vector2.zero),GeometryMath.Point(new Vector2(delta.magnitude,0)),
                            GeometryMath.Point(new Vector2(delta.magnitude,roof.RidgeHeight)),GeometryMath.Point(new Vector2(0,roof.RidgeHeight))};
                        profiles=Clipper.Intersect(sections,new Paths64{span},FillRule.NonZero);
                    }
                    else
                    {
                        var profile=new Path64();
                        float clearance=inside ? FloorCeilingSolver.CeilingInset : 0f;
                        foreach(var uv in Profile(roof,slopes,plane,delta.magnitude,clearance))profile.Add(GeometryMath.Point(uv));
                        if(profile.Count<3 || System.Math.Abs(Clipper.Area(profile))<1)continue;
                        profiles=new Paths64{profile};
                    }
                    var sample=new PlaneData(plane.Origin+outward*.0001f,plane.AxisU,plane.AxisV,normal);
                    var cuts=inside ? core.Interiors.Section(plane,roof.OwnerId,roof.FloorIndex,side:-1) : core.RoofSection(sample,roof);
                    var openingsOnWall=WallSolver.Cuts(plane,cutters);
                    cuts.AddRange(openingsOnWall);
                    var region=Clipper.Difference(profiles,cuts,FillRule.NonZero);
                    if(region.Count>0)(inside?interior:exterior).Add(new PlanarSurface(plane,new PolygonSet2D(region),
                        (inside?"interiorWall:":"wall:")+roof.OwnerId,(inside?"Gable interior ":"Gable exterior ")+roof.Id,roof.FloorIndex,
                        inside?SurfaceKind.InteriorWall:SurfaceKind.ExteriorWall,openingCuts:inside?null:new PolygonSet2D(openingsOnWall)));
                }
            }
            Walls(outer,false);
            // Conical vaults already have an interior return in VaultedCeiling.Finish.
            if(roof.Ceiling==CeilingSurface.Vault && roof.Kind!=BuildingPartKind.ConeRoof)Walls(inner,true);
            for(int index=0;index<cutters.Count;index++)
            {
                var box=cutters[index];
                if(System.Array.TrueForAll(box,p=>p.y<roof.Center.y))continue;
                foreach(var side in WallSolver.OpeningSides)
                {
                    if(!openings[index].DrawJamb(side))continue;
                    var a=box[side[0]];var b=box[side[1]];var c=box[side[2]];
                    var normal=Vector3.Cross(b-a,c-a).normalized;
                    if(normal==Vector3.zero)continue;
                    if(Vector3.Dot(normal,(box[0]+box[7])*.5f-a)<0)normal=-normal;
                    var face=GeometryMath.Patch(new[]{a,b,c,box[side[3]]},normal,"wall:"+roof.OwnerId,
                        "Gable reveals "+roof.Id,roof.FloorIndex,SurfaceKind.OpeningReveal);
                    var sample=new PlaneData(a-normal*.0001f,face.Plane.AxisU,face.Plane.AxisV,normal);
                    var section=new Paths64();
                    foreach(var prism in prisms)
                    {
                        var path=GeometryMath.Section(sample,prism);
                        if(path.Count>=3)section.Add(path);
                    }
                    var paths=Clipper.Intersect(face.Region.CopyPaths(),section,FillRule.NonZero);
                    if(paths.Count==0)continue;
                    var cuts=core.RoofSection(sample,roof);
                    cuts.AddRange(WallSolver.Cuts(face.Plane,cutters,index));
                    paths=Clipper.Difference(paths,cuts,FillRule.NonZero);
                    if(paths.Count>0)reveals.Add(new PlanarSurface(face.Plane,new PolygonSet2D(paths),face.MaterialId,face.GroupId,face.FloorIndex,face.Kind));
                }
            }
        }
    }
}
