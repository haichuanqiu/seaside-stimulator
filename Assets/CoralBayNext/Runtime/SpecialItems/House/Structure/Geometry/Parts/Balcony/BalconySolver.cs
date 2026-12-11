using System.Collections.Generic;
using System.Linq;
using Clipper2Lib;
using UnityEngine;

namespace CoralBayNext.Presentation.BuildingGeometry
{
    internal static partial class BuildingPartSolver
    {
        internal const float DefaultWallThickness=.1f;

        static BuildingPartResult Balcony(BuildingPart part,CoreOccupancyData core,bool clip,float wallThickness)
        {
            var surfaces=new List<PlanarSurface>();
            var deck=HousePlanGeometry.Expand(HousePlanGeometry.Walls(part),wallThickness,part.Length,part.RidgeBackInset,left:part.LeftExtension,right:part.RightExtension);
            var corners=deck.Select(p=>HousePlanGeometry.World(part,p,.1f)).ToArray();
            var patch=GeometryMath.Patch(corners,Vector3.up,"roof:"+part.Id,"Balcony "+part.Id,part.FloorIndex+1,SurfaceKind.Roof);
            var region=clip?Clipper.Difference(patch.Region.CopyPaths(),core.Query.GetOuterPlaneSection(patch.Plane,part.FloorIndex).CopyPaths(),FillRule.NonZero):patch.Region.CopyPaths();
            AddRoofSurface(surfaces,new PlanarSurface(patch.Plane,new PolygonSet2D(region),patch.MaterialId,patch.GroupId,patch.FloorIndex,patch.Kind),core,clip);
            SealRoof(surfaces,core,clip,"Balcony "+part.Id);
            return new BuildingPartResult(part.Id,surfaces,part.FloorIndex+1);
        }
    }
}


