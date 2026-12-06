using System;
using System.Collections.Generic;
using Clipper2Lib;
using UnityEngine;

namespace CoralBayNext.Presentation.BuildingGeometry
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
        public static CoreOccupancyData Solve(IReadOnlyList<CoreVolume> volumes,float wallThickness)
        {
            var groups=new SortedDictionary<int,List<CoreVolume>>();
            foreach(var volume in volumes)
            {if(!groups.TryGetValue(volume.FloorIndex,out var group))groups.Add(volume.FloorIndex,group=new List<CoreVolume>());group.Add(volume);}
            var floors=new List<FloorOccupancyData>();
            foreach(var pair in groups)
            {
                var first=pair.Value[0];var paths=new Paths64();
                foreach(var volume in pair.Value)
                {
                    // Authoring operations propagate height and elevation to the whole storey.
                    // This invariant prevents silently manufacturing extra floors from invalid data.
                    if(Mathf.Abs(volume.BottomY-first.BottomY)>.001f||Mathf.Abs(volume.TopY-first.TopY)>.001f)
                        throw new InvalidOperationException("All core volumes on a floor must share bottom and top elevations.");
                    paths.AddRange(volume.Footprint.CopyPaths());
                }
                var inner=Clipper.Union(paths,FillRule.NonZero);
                var outer=Clipper.InflatePaths(inner,wallThickness*GeometryMath.Scale,JoinType.Miter,EndType.Polygon);
                floors.Add(new FloorOccupancyData(pair.Key,first.BottomY,first.TopY,inner,outer));
            }
            return new CoreOccupancyData(volumes,floors,wallThickness);
        }
    }
}
