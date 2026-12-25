using System.Collections.Generic;
using PearlClipperLib;
using UnityEngine;

namespace PearlTide.Presentation.BuildingGeometry
{
    internal static partial class BuildingPartSolver
    {
        static BuildingPartResult AdjustableRidge(BuildingPart part,CoreOccupancyData core,bool clip,float previewWallThickness=0f,bool slopesOnly=false)
        {
            if(part.Kind!=BuildingPartKind.GableCover &&
                (part.SupportHeight>0 || part.FrontExtension!=0 || part.BackExtension!=0 || part.RidgeFrontInset<0 || part.RidgeBackInset<0 ||
                part.WallOutline!=null || part.LeftExtension!=0 || part.RightExtension!=0))
                return PolygonRidge(part,core,clip,clip?core.WallThickness:previewWallThickness,slopesOnly);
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
                surfaces.Add(patch);
            }
            Face(a,near,far);Face(a,far,d);Face(b,c,far);Face(b,far,near);
            // An inset ridge has an end roof slope. Once it reaches the eave,
            // the gable wall below closes that end instead of a roof triangle.
            if(nearZ>-z+.00001f)Face(a,b,near);
            if(farZ<z-.00001f)Face(d,far,c);
            if(slopesOnly)return new BuildingPartResult(part.Id,surfaces,part.FloorIndex+1);
            var roof=SealRoof(surfaces,core,clip,"Adjustable roof "+part.Id,part);
            return new BuildingPartResult(part.Id,surfaces,part.FloorIndex+1,roof:roof);
        }
    }
}


