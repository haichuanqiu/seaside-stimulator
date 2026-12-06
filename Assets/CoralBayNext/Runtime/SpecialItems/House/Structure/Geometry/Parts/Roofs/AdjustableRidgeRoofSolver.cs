using System.Collections.Generic;
using Clipper2Lib;
using UnityEngine;

namespace CoralBayNext.Presentation.BuildingGeometry
{
    internal static partial class BuildingPartSolver
    {
        static BuildingPartResult AdjustableRidge(BuildingPart part,CoreOccupancyData core,bool clip,float previewWallThickness=0f)
        {
            if(part.WallOutline!=null)return PolygonRidge(part,core,clip,clip?core.WallThickness:previewWallThickness);
            var surfaces=new List<PlanarSurface>();float x=part.Width*.5f,z=part.Length*.5f;
            float nearZ=-z+Mathf.Min(part.RidgeBackInset,part.Length);
            float farZ=z-Mathf.Min(part.RidgeFrontInset,part.Length);
            if(nearZ>farZ)nearZ=farZ=(nearZ+farZ)*.5f;
            Vector3 World(float px,float py,float pz)=>part.Center+part.AxisX*px+part.AxisY*py+part.AxisZ*pz;
            var a=World(-x,0,-z);var b=World(x,0,-z);var c=World(x,0,z);var d=World(-x,0,z);
            var near=World(0,part.RidgeHeight,nearZ);var far=World(0,part.RidgeHeight,farZ);
            void Face(Vector3 p,Vector3 q,Vector3 r)
            {
                var normal=Vector3.Cross(q-p,r-p);if(normal.sqrMagnitude<1e-10f)return;
                normal.Normalize();if(normal.y<0)normal=-normal;
                var patch=GeometryMath.Patch(new[]{p,q,r},normal,"roof:"+part.Id,"Adjustable roof "+part.Id,part.FloorIndex+1,SurfaceKind.Roof);
                var paths=clip?Clipper.Difference(patch.Region.CopyPaths(),core.Query.GetOuterPlaneSection(patch.Plane).CopyPaths(),FillRule.NonZero):patch.Region.CopyPaths();
                AddRoofSurface(surfaces,new PlanarSurface(patch.Plane,new PolygonSet2D(paths),patch.MaterialId,patch.GroupId,patch.FloorIndex,patch.Kind),core,clip);
            }
            Face(a,near,far);Face(a,far,d);Face(b,c,far);Face(b,far,near);
            // An inset ridge has an end roof slope. Once it reaches the eave,
            // the gable wall below closes that end instead of a roof triangle.
            if(nearZ>-z+.00001f)Face(a,b,near);
            if(farZ<z-.00001f)Face(d,far,c);
            float thickness=clip?core.WallThickness:previewWallThickness;
            float wallX=Mathf.Min(x,part.WallWidth*.5f+thickness),wallZ=part.WallLength*.5f+thickness;
            foreach(int side in new[]{-1,1})
            {
                float edge=side*wallZ;
                float t=side<0?(nearZ<=-z+.00001f?1:Mathf.Clamp01((edge+z)/(nearZ+z))):(farZ>=z-.00001f?1:Mathf.Clamp01((z-edge)/(z-farZ)));
                float height=part.RidgeHeight*t;if(height<.00001f)continue;
                float peakHalf=x*(1-t);float topHalf=Mathf.Min(wallX,peakHalf);
                float edgeHeight=part.RidgeHeight*Mathf.Clamp01(1-wallX/Mathf.Max(x,.0001f));
                edgeHeight=Mathf.Min(height,edgeHeight);
                var points=new[]{World(-wallX,0,edge),World(wallX,0,edge),World(wallX,edgeHeight,edge),World(topHalf,height,edge),World(-topHalf,height,edge),World(-wallX,edgeHeight,edge)};
                var normal=part.AxisZ*side;
                var patch=GeometryMath.Patch(points,normal,"wall:"+part.Id,"Adjustable gable "+part.Id+"/"+side,part.FloorIndex+1,SurfaceKind.Roof);
                var sample=new PlaneData(patch.Plane.Origin+Vector3.up*.0001f,patch.Plane.AxisU,patch.Plane.AxisV,patch.Plane.Normal);
                var region=new PolygonSet2D(clip?Clipper.Difference(patch.Region.CopyPaths(),core.Query.GetOuterPlaneSection(sample).CopyPaths(),FillRule.NonZero):patch.Region.CopyPaths());
                surfaces.Add(new PlanarSurface(patch.Plane,region,patch.MaterialId,patch.GroupId,patch.FloorIndex,patch.Kind));
                surfaces.Add(new PlanarSurface(new PlaneData(patch.Plane.Origin,patch.Plane.AxisU,patch.Plane.AxisV,-normal),region,patch.MaterialId,patch.GroupId,patch.FloorIndex,patch.Kind));
            }
            SealRoof(surfaces,core,clip,"Adjustable roof "+part.Id,"fascia:"+part.Id);
            return new BuildingPartResult(part.Id,surfaces,part.FloorIndex+1);
        }
    }
}


