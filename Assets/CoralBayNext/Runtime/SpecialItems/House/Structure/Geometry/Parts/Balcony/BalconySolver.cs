using System.Collections.Generic;
using Clipper2Lib;
using UnityEngine;

namespace CoralBayNext.Presentation.BuildingGeometry
{
    internal static partial class BuildingPartSolver
    {
        internal const float DefaultWallThickness=.1f;
        internal static Vector3 BalconyCorner(Vector3 center,Vector3 right,Vector3 forward,float width,float depth,
            float extension,float thickness,int corner)
        {
            float x=width*.5f+thickness;
            float z=depth*.5f+thickness;
            return center+Vector3.up*.1f+right*(corner<2 ? -x : x)
                +forward*(corner==1 || corner==2 ? z+Mathf.Max(0,extension) : -z);
        }

        static BuildingPartResult Balcony(BuildingPart part,CoreOccupancyData core,bool clip,float wallThickness)
        {
            var surfaces=new List<PlanarSurface>();
            var corners=new Vector3[4];
            for(int i=0;i<corners.Length;i++)
                corners[i]=BalconyCorner(part.Center,part.AxisX,part.AxisZ,part.WallWidth,part.WallLength,part.Length,wallThickness,i);
            var patch=GeometryMath.Patch(corners,Vector3.up,"roof:"+part.Id,"Balcony "+part.Id,part.FloorIndex+1,SurfaceKind.Roof);
            var region=clip?Clipper.Difference(patch.Region.CopyPaths(),core.Query.GetOuterPlaneSection(patch.Plane).CopyPaths(),FillRule.NonZero):patch.Region.CopyPaths();
            AddRoofSurface(surfaces,new PlanarSurface(patch.Plane,new PolygonSet2D(region),patch.MaterialId,patch.GroupId,patch.FloorIndex,patch.Kind),core,clip);
            SealRoof(surfaces,core,clip,"Balcony "+part.Id);
            return new BuildingPartResult(part.Id,surfaces,part.FloorIndex+1);
        }
    }
}


