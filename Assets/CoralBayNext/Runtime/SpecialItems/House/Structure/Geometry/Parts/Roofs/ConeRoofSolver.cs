using System.Collections.Generic;
using System.Linq;
using Clipper2Lib;
using UnityEngine;

namespace CoralBayNext.Presentation.BuildingGeometry
{
    internal static partial class BuildingPartSolver
    {
        static BuildingPartResult Cone(BuildingPart part,CoreOccupancyData core,bool clip,float previewWallThickness=0f)
        {
            var surfaces=new List<PlanarSurface>();
            var peak=part.Center+part.AxisY*part.RidgeHeight;
            float thickness=clip?core.WallThickness:previewWallThickness;
            var eaves=BaseConeEaves(part,thickness);
            if(part.ConeRadiusScale!=1f)
                for(int i=0;i<eaves.Length;i++)eaves[i]=part.Center+(eaves[i]-part.Center)*part.ConeRadiusScale;
            var apexXZ=new Vector2(peak.x,peak.z);
            bool radial=true;
            for(int i=0;i<eaves.Length;i++)
            {
                var a=eaves[i];var b=eaves[(i+1)%eaves.Length];
                if((b.x-a.x)*(peak.z-a.z)-(b.z-a.z)*(peak.x-a.x)<=0){radial=false;break;}
            }
            if(radial)
            {
                for(int i=0;i<eaves.Length;i++)Face(eaves[i],peak,eaves[(i+1)%eaves.Length]);
            }
            else
            {
                // A single triangle fan would bridge re-entrant walls (e.g. a U-shaped room).
                // Constrain the roof to the eaves and join the slopes along shared interior edges.
                var outline=new Path64(eaves.Select(v=>GeometryMath.Point(new Vector2(v.x,v.z))));
                var center=GeometryMath.Point(apexXZ);
                foreach(var triangle in GeometryMath.Triangulate(GeometryMath.Region(outline)))
                {
                    var a=GeometryMath.Vector(triangle[0]);var b=GeometryMath.Vector(triangle[1]);var c=GeometryMath.Vector(triangle[2]);
                    if(Clipper.PointInPolygon(center,triangle)==PointInPolygonResult.IsOutside)Slope(a,b,c);
                    else {Slope(a,b,apexXZ);Slope(b,c,apexXZ);Slope(c,a,apexXZ);}
                }
            }
            SealRoof(surfaces,core,clip,"Cone roof "+part.Id);
            return new BuildingPartResult(part.Id,surfaces,part.FloorIndex+1,radialEaves:radial ? eaves : null);

            Vector3 Lift(Vector2 p)
            {
                var point=new Vector3(p.x,part.Center.y,p.y);
                if((p-apexXZ).sqrMagnitude<1e-10f)return peak;
                float nearest=float.PositiveInfinity;
                for(int i=0;i<eaves.Length;i++)
                {
                    var a=eaves[i];var edge=eaves[(i+1)%eaves.Length]-a;
                    float t=Mathf.Clamp01(Vector3.Dot(point-a,edge)/edge.sqrMagnitude);
                    nearest=Mathf.Min(nearest,(point-a-edge*t).sqrMagnitude);
                }
                if(nearest<1e-9f)return point;
                float d=Mathf.Sqrt(nearest);
                return point+Vector3.up*(part.RidgeHeight*d/(d+Vector2.Distance(p,apexXZ)));
            }

            void Slope(Vector2 a,Vector2 b,Vector2 c)
            {
                if(Mathf.Abs((b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x))<1e-7f)return;
                var inner=Lift((a+b+c)/3f);
                void Side(Vector2 u,Vector2 v)
                {
                    var mid=Lift((u+v)*.5f);
                    Face(Lift(u),inner,mid);
                    Face(mid,inner,Lift(v));
                }
                Side(a,b);Side(b,c);Side(c,a);
            }

            void Face(Vector3 p,Vector3 summit,Vector3 q)
            {
                var normal=Vector3.Cross(summit-p,q-p).normalized;
                if(normal.y<0)normal=-normal;
                var patch=GeometryMath.Patch(new[]{p,summit,q},normal,"roof:"+part.Id,"Cone roof "+part.Id,part.FloorIndex+1,SurfaceKind.Roof);
                var region=clip?Clipper.Difference(patch.Region.CopyPaths(),core.Query.GetOuterPlaneSection(patch.Plane).CopyPaths(),FillRule.NonZero):patch.Region.CopyPaths();
                AddRoofSurface(surfaces,new PlanarSurface(patch.Plane,new PolygonSet2D(region),patch.MaterialId,patch.GroupId,patch.FloorIndex,patch.Kind),core,clip);
            }
        }

        internal static Vector3[] BaseConeEaves(BuildingPart part,float wallThickness)
        {
            const float overhang=.35f;
            if(part.WallOutline!=null)
            {
                var plan=HousePlanGeometry.Expand(HousePlanGeometry.Walls(part),wallThickness+overhang);
                return plan.Select(p=>HousePlanGeometry.World(part,p)).ToArray();
            }
            // The polygon's inscribed circle must cover the outer-wall corners,
            // including a small overhang; a 12-gon is narrower between vertices.

            float halfWidth=part.WallWidth*.5f+wallThickness+overhang;
            float halfLength=part.WallLength*.5f+wallThickness+overhang;
            float coverRadius=Mathf.Sqrt(halfWidth*halfWidth+halfLength*halfLength)/Mathf.Cos(Mathf.PI/12f);
            float radius=Mathf.Max(Mathf.Max(part.Width,part.Length)*.6f,coverRadius);
            var ring=new Vector3[12];
            for(int i=0;i<ring.Length;i++)
            {
                float angle=2*Mathf.PI*i/ring.Length;
                ring[i]=part.Center+radius*(part.AxisX*Mathf.Cos(angle)+part.AxisZ*Mathf.Sin(angle));
            }
            return ring;
        }
    }
}








