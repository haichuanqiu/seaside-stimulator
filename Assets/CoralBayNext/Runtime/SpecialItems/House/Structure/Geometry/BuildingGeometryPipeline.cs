using System.Collections.Generic;
using System.Linq;

namespace CoralBayNext.Presentation.BuildingGeometry
{
    // A pipeline belongs to one building. Cached input snapshots are never shared with callers.
    internal sealed class BuildingGeometryPipeline
    {
        IReadOnlyList<BuildingInstance> previousInstances;
        IReadOnlyList<Opening> previousOpenings;
        IReadOnlyList<Opening> previousFloorOpenings;
        ResolvedBuildingData resolved;
        CoreOccupancyData core;
        WallGeometryResult walls;
        FloorCeilingResult floorCeiling;
        readonly Dictionary<string,PartCache> parts=new Dictionary<string,PartCache>();
        sealed class PartCache { public BuildingPart Input; public BuildingPartResult Result; }
        public CoreOccupancyData Core=>core;
        public ResolvedBuildingData Resolved=>resolved;
        public BuildingGeometryResult Update(IReadOnlyList<BuildingInstance> instances,IReadOnlyList<Opening> openings,float thickness,IReadOnlyList<Opening> floorOpenings=null)
        {
            floorOpenings= floorOpenings ?? System.Array.Empty<Opening>();
            if(resolved==null||!SameInstances(previousInstances,instances))
            {resolved=InstanceResolver.Resolve(instances);previousInstances=Snapshot(instances);}
            bool coreChanged=core==null||core.WallThickness!=thickness||!SameVolumes(core.SourceVolumes,resolved.CoreVolumes);
            if(coreChanged)
            {
                core=CoreSolver.Solve(resolved.CoreVolumes,thickness);
            }
            if(coreChanged||!SameOpenings(previousFloorOpenings,floorOpenings))
            {floorCeiling=CoreFinishRegions.Assign(FloorCeilingSolver.Solve(core,floorOpenings),core);previousFloorOpenings=Snapshot(floorOpenings);}
            if(coreChanged||walls==null||!SameOpenings(previousOpenings,openings))
            {walls=CoreFinishRegions.Assign(WallSolver.Solve(core,openings),core);previousOpenings=Snapshot(openings);}
            var output=new List<BuildingPartResult>();var alive=new HashSet<string>();
            foreach(var part in resolved.Parts)
            {
                alive.Add(part.Id);
                if(!parts.TryGetValue(part.Id,out var cached))parts.Add(part.Id,cached=new PartCache());
                if(coreChanged||!part.SameParameters(cached.Input))
                {cached.Input=part;cached.Result=BuildingPartSolver.Solve(part,core);}
                output.Add(cached.Result);
            }
            var removed=new List<string>();foreach(var id in parts.Keys)if(!alive.Contains(id))removed.Add(id);foreach(var id in removed)parts.Remove(id);
            return new BuildingGeometryResult(walls,floorCeiling,output);
        }
        static IReadOnlyList<BuildingInstance> Snapshot(IReadOnlyList<BuildingInstance> inputs)
        {
            var copy=new List<BuildingInstance>();
            foreach(var input in inputs)
            {
                var instance=new BuildingInstance{Id=input.Id,LocalToWorld=input.LocalToWorld,CoreVolumes=new CoreVolumeParameters[input.CoreVolumes.Length],Parts=new BuildingPartParameters[input.Parts.Length]};
                for(int i=0;i<instance.CoreVolumes.Length;i++)
                {var p=input.CoreVolumes[i];instance.CoreVolumes[i]=new CoreVolumeParameters{FloorIndex=p.FloorIndex,Center=p.Center,Size=p.Size,Footprint=(UnityEngine.Vector2[])p.Footprint?.Clone()};}
                for(int i=0;i<instance.Parts.Length;i++)
                {var p=input.Parts[i];instance.Parts[i]=new BuildingPartParameters{Id=p.Id,Kind=p.Kind,Footprint=(UnityEngine.Vector2[])p.Footprint?.Clone(),FloorIndex=p.FloorIndex,Center=p.Center,Length=p.Length,Width=p.Width,RidgeHeight=p.RidgeHeight,ConeRadiusScale=p.ConeRadiusScale,WallLength=p.WallLength,WallWidth=p.WallWidth,RidgeFrontInset=p.RidgeFrontInset,RidgeBackInset=p.RidgeBackInset};}
                copy.Add(instance);
            }
            return copy.AsReadOnly();
        }
        static IReadOnlyList<Opening> Snapshot(IReadOnlyList<Opening> inputs)
        {
            var copy=new List<Opening>();foreach(var p in inputs)copy.Add(new Opening{Id=p.Id,LocalToWorld=p.LocalToWorld,Center=p.Center,Size=p.Size});return copy.AsReadOnly();
        }
        static bool SameVolumes(IReadOnlyList<CoreVolume> a,IReadOnlyList<CoreVolume> b)
        {
            if(a.Count!=b.Count)return false;
            for(int i=0;i<a.Count;i++)if(a[i].OwnerId!=b[i].OwnerId||a[i].FloorIndex!=b[i].FloorIndex||a[i].BottomY!=b[i].BottomY||a[i].TopY!=b[i].TopY||!a[i].Footprint.SameAs(b[i].Footprint))return false;
            return true;
        }
        static bool SameOpenings(IReadOnlyList<Opening> a,IReadOnlyList<Opening> b)
        {
            if(a==null||a.Count!=b.Count)return false;
            for(int i=0;i<a.Count;i++)if(a[i].Id!=b[i].Id||!a[i].LocalToWorld.Equals(b[i].LocalToWorld)||!a[i].Center.Equals(b[i].Center)||!a[i].Size.Equals(b[i].Size))return false;
            return true;
        }
        static bool SameInstances(IReadOnlyList<BuildingInstance> a,IReadOnlyList<BuildingInstance> b)
        {
            if(a==null||a.Count!=b.Count)return false;
            for(int i=0;i<a.Count;i++)
            {
                var x=a[i];var y=b[i];
                if(x.Id!=y.Id||!x.LocalToWorld.Equals(y.LocalToWorld)||x.CoreVolumes.Length!=y.CoreVolumes.Length||x.Parts.Length!=y.Parts.Length)return false;
                for(int j=0;j<x.CoreVolumes.Length;j++)
                {var u=x.CoreVolumes[j];var v=y.CoreVolumes[j];if(u.FloorIndex!=v.FloorIndex||!u.Center.Equals(v.Center)||!u.Size.Equals(v.Size)||!(u.Footprint==v.Footprint || u.Footprint!=null && v.Footprint!=null && u.Footprint.SequenceEqual(v.Footprint)))return false;}
                for(int j=0;j<x.Parts.Length;j++)
                {var u=x.Parts[j];var v=y.Parts[j];if(u.Id!=v.Id||u.Kind!=v.Kind||u.FloorIndex!=v.FloorIndex||!u.Center.Equals(v.Center)||u.Length!=v.Length||u.Width!=v.Width||u.RidgeHeight!=v.RidgeHeight||u.ConeRadiusScale!=v.ConeRadiusScale||u.WallLength!=v.WallLength||u.WallWidth!=v.WallWidth||u.RidgeFrontInset!=v.RidgeFrontInset||u.RidgeBackInset!=v.RidgeBackInset||!(u.Footprint==v.Footprint || u.Footprint!=null && v.Footprint!=null && u.Footprint.SequenceEqual(v.Footprint)))return false;}
            }
            return true;
        }
    }
}

