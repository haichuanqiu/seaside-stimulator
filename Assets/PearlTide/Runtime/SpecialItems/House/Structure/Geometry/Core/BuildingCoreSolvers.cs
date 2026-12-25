using System;
using System.Collections.Generic;
using PearlClipperLib;
using UnityEngine;

namespace PearlTide.Presentation.BuildingGeometry
{
    internal static class InstanceResolver
    {
        public static ResolvedBuildingData Resolve(IReadOnlyList<BuildingInstance> instances)
        {
            var volumes=new List<CoreVolume>();var parts=new List<BuildingPart>();var ids=new HashSet<string>();
            foreach(var instance in instances)
            {
                var matrix=instance.LocalToWorld;
                if(Vector3.Dot(matrix.MultiplyVector(Vector3.up).normalized,Vector3.up)<.9999f)
                    throw new InvalidOperationException("Building instances must remain upright.");
                foreach(var core in instance.CoreVolumes)
                {
                    var corners=GeometryMath.BoxCorners(matrix,core.Center,core.Size);
                    var footprint=new Path64();
                    if(core.Footprint!=null)
                    {
                        foreach(var point in core.Footprint)
                        {
                            var world=matrix.MultiplyPoint3x4(core.Center+new Vector3(point.x*core.Size.x,0,point.y*core.Size.z));
                            footprint.Add(GeometryMath.Point(new Vector2(world.x,world.z)));
                        }
                    }
                    else foreach(int i in new[]{0,1,5,4})footprint.Add(GeometryMath.Point(new Vector2(corners[i].x,corners[i].z)));
                    if(Clipper.Area(footprint)<0)footprint.Reverse();
                    volumes.Add(new CoreVolume(core.FloorIndex,corners[0].y,corners[2].y,GeometryMath.Region(footprint),instance.Id,core.Footprint==null ? corners : null));
                }
                foreach(var part in instance.Parts)
                {
                    string id=instance.Id+"/"+part.Id;
                    if(!ids.Add(id))throw new InvalidOperationException("Duplicate building part id: "+id);
                    parts.Add(new BuildingPart(part,matrix,id));
                }
            }
            return new ResolvedBuildingData(volumes,parts);
        }
    }
    internal static class CoreSolver
    {
        public static CoreOccupancyData Solve(IReadOnlyList<CoreVolume> volumes,float wallThickness,IReadOnlyList<BuildingPart> frames=null,IReadOnlyList<BuildingPart> roofs=null)
        {
            var groups=new SortedDictionary<int,List<CoreVolume>>();
            foreach(var volume in volumes)
            {if(!groups.TryGetValue(volume.FloorIndex,out var group))groups.Add(volume.FloorIndex,group=new List<CoreVolume>());group.Add(volume);}
            var floors=new List<FloorOccupancyData>();
            foreach(var pair in groups)
            {
                float bottom=pair.Value[0].BottomY;
                var tops=new List<float>();
                foreach(var volume in pair.Value)
                {
                    if(Mathf.Abs(volume.BottomY-bottom)>.001f)
                        throw new InvalidOperationException("Core volumes on a floor must share a ground elevation.");
                    tops.Add(volume.TopY);
                }
                tops.Sort();
                foreach(float top in tops)
                {
                    if(top-bottom<=.001f)continue;
                    var paths=new Paths64();
                    foreach(var volume in pair.Value)
                        if(volume.TopY>=top-.001f)paths.AddRange(volume.Footprint.CopyPaths());
                    var inner=Clipper.Union(paths,FillRule.NonZero);
                    var outer=Clipper.InflatePaths(inner,wallThickness*GeometryMath.Scale,JoinType.Miter,EndType.Polygon);
                    floors.Add(new FloorOccupancyData(pair.Key,bottom,top,inner,outer));
                    bottom=top;
                }
            }
            return new CoreOccupancyData(volumes,floors,wallThickness,frames,roofs);
        }
    }
}
