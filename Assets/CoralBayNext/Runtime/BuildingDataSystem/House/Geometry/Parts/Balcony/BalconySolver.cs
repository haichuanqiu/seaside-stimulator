using System.Collections.Generic;
using Clipper2Lib;
using UnityEngine;

namespace CoralBayNext.Presentation.BuildingGeometry
{
    internal static partial class BuildingPartSolver
    {
        static BuildingPartResult Balcony(BuildingPart part,CoreOccupancyData core,bool clip,float wallThickness)
        {
            var surfaces=new List<PlanarSurface>();var segments=new List<GeneratedSegment>();var posts=new List<Vector3>();
            float half=part.WallWidth*.5f+wallThickness,near=-part.WallLength*.5f-wallThickness,far=part.WallLength*.5f+wallThickness+Mathf.Max(0,part.Length);
            // The upper storey's floor top is 0.1 m above the supporting storey's top.
            Vector3 World(float x,float z)=>part.Center+Vector3.up*.1f+part.AxisX*x+part.AxisZ*z;
            var a=World(-half,near);var b=World(-half,far);var c=World(half,far);var d=World(half,near);
            var patch=GeometryMath.Patch(new[]{a,b,c,d},Vector3.up,"roof:"+part.Id,"Balcony "+part.Id,part.FloorIndex+1,SurfaceKind.Roof);
            var region=clip?Clipper.Difference(patch.Region.CopyPaths(),core.Query.GetOuterPlaneSection(patch.Plane).CopyPaths(),FillRule.NonZero):patch.Region.CopyPaths();
            AddRoofSurface(surfaces,new PlanarSurface(patch.Plane,new PolygonSet2D(region),patch.MaterialId,patch.GroupId,patch.FloorIndex,patch.Kind),core,clip);
            foreach(var edge in new[]{new[]{a,b},new[]{b,c},new[]{c,d},new[]{d,a}})
            {
                IReadOnlyList<ClippedSegment> pieces=clip?core.Query.ClipSegment(edge[0]+Vector3.up*.05f,edge[1]+Vector3.up*.05f):new[]{new ClippedSegment(edge[0],edge[1])};
                foreach(var piece in pieces)
                {
                    var sampleOffset=clip?Vector3.up*.05f:Vector3.zero;
                    var start=piece.Start-sampleOffset;var end=piece.End-sampleOffset;var delta=end-start;float originalLength=delta.magnitude;if(originalLength<.001f)continue;
                    var direction=delta/originalLength;
                    if(piece.StartTouchesCore)start+=direction*.15f;
                    if(piece.EndTouchesCore)end-=direction*.15f;
                    float length=Vector3.Dot(end-start,direction);if(length<.001f)continue;
                    string material="roof:"+part.Id;
                    segments.Add(new GeneratedSegment(start+Vector3.up, end+Vector3.up,.045f,material));
                    segments.Add(new GeneratedSegment(start+Vector3.up*.5f,end+Vector3.up*.5f,.025f,material));
                    int count=Mathf.Max(1,Mathf.CeilToInt(length/1.5f));
                    for(int i=0;i<=count;i++)
                    {
                        var p=Vector3.Lerp(start,end,(float)i/count);bool duplicate=false;
                        foreach(var previous in posts)if((previous-p).sqrMagnitude<.000001f){duplicate=true;break;}
                        if(!duplicate){posts.Add(p);segments.Add(new GeneratedSegment(p,p+Vector3.up,.055f,material));}
                    }
                }
            }
            SealRoof(surfaces,core,clip,"Balcony "+part.Id);
            return new BuildingPartResult(part.Id,surfaces,part.FloorIndex+1,segments);
        }
    }
}


