using System.Collections.Generic;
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
            // The polygon's inscribed circle must cover the outer-wall corners,
            // including a small overhang; a 12-gon is narrower between vertices.
            float wallThickness=clip?core.WallThickness:previewWallThickness;
            const float overhang=.35f;
            float halfWidth=part.WallWidth*.5f+wallThickness+overhang;
            float halfLength=part.WallLength*.5f+wallThickness+overhang;
            float coverRadius=Mathf.Sqrt(halfWidth*halfWidth+halfLength*halfLength)/Mathf.Cos(Mathf.PI/12f);
            float radius=Mathf.Max(Mathf.Max(part.Width,part.Length)*.6f,coverRadius);
            for(int i=0;i<12;i++)
            {
                float a=2*Mathf.PI*i/12,b=2*Mathf.PI*(i+1)/12;
                var p=part.Center+radius*(part.AxisX*Mathf.Cos(a)+part.AxisZ*Mathf.Sin(a));
                var q=part.Center+radius*(part.AxisX*Mathf.Cos(b)+part.AxisZ*Mathf.Sin(b));
                var normal=Vector3.Cross(peak-p,q-p).normalized;if(normal.y<0)normal=-normal;
                var patch=GeometryMath.Patch(new[]{p,peak,q},normal,"roof:"+part.Id,"Cone roof "+part.Id,part.FloorIndex+1,SurfaceKind.Roof);
                var region=clip?Clipper.Difference(patch.Region.CopyPaths(),core.Query.GetOuterPlaneSection(patch.Plane).CopyPaths(),FillRule.NonZero):patch.Region.CopyPaths();
                AddRoofSurface(surfaces,new PlanarSurface(patch.Plane,new PolygonSet2D(region),patch.MaterialId,patch.GroupId,patch.FloorIndex,patch.Kind),core,clip);
            }
            SealRoof(surfaces,core,clip,"Cone roof "+part.Id);
            return new BuildingPartResult(part.Id,surfaces,part.FloorIndex+1);
        }
    }
}








