using System.Collections.Generic;
using System.Linq;
using PearlClipperLib;

namespace PearlTide.Presentation.BuildingGeometry
{
    // A pipeline belongs to one building. Cached input snapshots are never shared with callers.
    internal sealed class BuildingGeometryPipeline
    {
        IReadOnlyList<BuildingInstance> previousInstances;
        IReadOnlyList<Opening> previousOpenings;
        IReadOnlyList<Opening> previousFloorOpenings;
        ResolvedBuildingData resolved;
        BuildingPart[] frames,roofs;
        CoreOccupancyData core;
        WallGeometryResult walls;
        FloorCeilingResult floorCeiling;
        readonly Dictionary<string,PartCache> parts=new Dictionary<string,PartCache>();
        sealed class PartCache { public BuildingPart Input; public BuildingPartResult Base,Result; }
        public CoreOccupancyData Core=>core;
        public ResolvedBuildingData Resolved=>resolved;
        public BuildingGeometryResult Update(IReadOnlyList<BuildingInstance> instances,IReadOnlyList<Opening> openings,float thickness,IReadOnlyList<Opening> floorOpenings=null)
        {
            floorOpenings= floorOpenings ?? System.Array.Empty<Opening>();
            bool interiorsChanged=false;
            bool layoutChanged=false;
            if(resolved==null||!SameInstances(previousInstances,instances))
            {
                layoutChanged=true;
                resolved=InstanceResolver.Resolve(instances);previousInstances=Snapshot(instances);
                frames=resolved.Parts.Where(p=>p.Kind==BuildingPartKind.TaperedRoom).ToArray();
                roofs=resolved.Parts.Where(p=>p.IsRoomRoof).ToArray();
                interiorsChanged=core==null || frames.Length!=core.Frames.Count || frames.Where((part,i)=>!part.SameParameters(core.Frames[i])).Any()
                    || roofs.Length!=core.Roofs.Count || roofs.Where((part,i)=>!part.SameParameters(core.Roofs[i])).Any();
            }
            bool openingsChanged=!SameOpenings(previousOpenings,openings);
            bool floorCutsChanged=!SameOpenings(previousFloorOpenings,floorOpenings);
            bool coreChanged=interiorsChanged||core==null||core.WallThickness!=thickness||!SameVolumes(core.SourceVolumes,resolved.CoreVolumes);
            if(coreChanged)
            {
                core=CoreSolver.Solve(resolved.CoreVolumes,thickness,frames,roofs);
            }
            if(coreChanged||walls==null||openingsChanged)
            {walls=WallSolver.Solve(core,openings);previousOpenings=Snapshot(openings);}
            var output=new List<BuildingPartResult>();var alive=new HashSet<string>();
            foreach(var part in resolved.Parts)
            {
                alive.Add(part.Id);
                if(!parts.TryGetValue(part.Id,out var cached))parts.Add(part.Id,cached=new PartCache());
                bool frame=part.Kind==BuildingPartKind.TaperedRoom;
                bool rebuild=coreChanged || !part.SameParameters(cached.Input) || frame && (openingsChanged || floorCutsChanged);
                if(rebuild)
                {
                    cached.Input=part;
                    cached.Base=frame ? BuildingPartSolver.FrameRoom(part,core,thickness,openings,floorOpenings) :
                        BuildingPartSolver.Solve(part,core);
                }
                if(rebuild || floorCutsChanged)
                    cached.Result=cached.Base.Roof==null ? cached.Base : CutStairHeadroom(cached.Base,part.FloorIndex,floorOpenings);
                output.Add(cached.Result);
            }
            var removed=new List<string>();foreach(var id in parts.Keys)if(!alive.Contains(id))removed.Add(id);foreach(var id in removed)parts.Remove(id);
            if(coreChanged||floorCutsChanged||layoutChanged||openingsChanged)
            {
                var ceilingCuts=new Dictionary<(string,int),Paths64>();
                foreach(var input in resolved.Parts)
                {
                    var roof=parts[input.Id].Result.Roof;
                    if(roof==null || input.Ceiling!=CeilingSurface.Vault)continue;
                    // A vault replaces the flat slab across its designed span, including clipped portions.
                    var cut=roof.Authored;
                    if(cut.Count==0)continue;
                    var key=(input.OwnerId,input.FloorIndex);
                    if(!ceilingCuts.TryGetValue(key,out var paths))ceilingCuts.Add(key,paths=new Paths64());
                    paths.AddRange(cut);
                }
                floorCeiling=CoreFinishRegions.Assign(FloorCeilingSolver.Solve(core,floorOpenings,ceilingCuts,walls),core);
                previousFloorOpenings=Snapshot(floorOpenings);
            }
            return new BuildingGeometryResult(walls,floorCeiling,output);
        }
        BuildingPartResult CutStairHeadroom(BuildingPartResult source,int floor,IReadOnlyList<Opening> openings)
        {
            var volumes=openings.Where(o=>o.StairFloor==floor)
                .Select(o=>GeometryMath.BoxCorners(o.LocalToWorld,o.Center,o.Size)).ToArray();
            if(volumes.Length==0)return source;
            // Stair clearance through a lower roof must lead into the receiving storey.
            var receivingPlan=new Paths64();
            foreach(var room in core.SourceVolumes)
                if(room.FloorIndex==floor+1)receivingPlan.AddRange(room.Footprint.CopyPaths());
            if(receivingPlan.Count==0)return source;
            var triangles=GeometryMath.Triangulate(new PolygonSet2D(Clipper.Union(receivingPlan,FillRule.NonZero)));
            float low=volumes.Min(v=>v.Min(p=>p.y))-.001f;
            float high=volumes.Max(v=>v.Max(p=>p.y))+.001f;
            var receivingPrisms=triangles.Select(t=>GeometryMath.Prism(t,low,high)).ToArray();
            var surfaces=new List<PlanarSurface>(source.Surfaces.Count);
            var removed=new Paths64(source.Roof.Removed);
            bool changed=false;
            foreach(var face in source.Surfaces)
            {
                var cuts=new Paths64();
                foreach(var volume in volumes)
                {
                    var section=GeometryMath.Section(face.Plane,volume,true);
                    if(section.Count>=3)cuts.Add(section);
                }
                if(cuts.Count==0){surfaces.Add(face);continue;}
                var receivingSection=new Paths64();
                foreach(var prism in receivingPrisms)
                {
                    var section=GeometryMath.Section(face.Plane,prism);
                    if(section.Count>=3)receivingSection.Add(section);
                }
                cuts=Clipper.Intersect(cuts,receivingSection,FillRule.NonZero);
                var original=face.Region.CopyPaths();
                var overlap=Clipper.Intersect(original,cuts,FillRule.NonZero);
                if(overlap.Count==0){surfaces.Add(face);continue;}
                changed=true;
                if(face.Kind==SurfaceKind.Roof && face.Plane.Normal.y>.01f)
                    removed.AddRange(VaultedCeiling.Plan(face.Plane,overlap));
                var kept=Clipper.Difference(original,cuts,FillRule.NonZero);
                if(kept.Count>0)surfaces.Add(new PlanarSurface(face.Plane,new PolygonSet2D(kept),face.MaterialId,
                    face.GroupId,face.FloorIndex,face.Kind,face.VertexColor));
            }
            if(!changed)return source;
            var visible=Clipper.Difference(source.Roof.Authored,removed,FillRule.NonZero);
            return new BuildingPartResult(source.PartId,surfaces,source.FloorIndex,source.Segments.ToList(),
                source.Objects.ToList(),source.RadialEaves,new RoofFootprint(source.Roof.Authored,visible));
        }

        internal static IReadOnlyList<BuildingInstance> Snapshot(IReadOnlyList<BuildingInstance> inputs)
        {
            var copy=new List<BuildingInstance>();
            foreach(var input in inputs)
            {
                var instance=new BuildingInstance{Id=input.Id,LocalToWorld=input.LocalToWorld,CoreVolumes=new CoreVolumeParameters[input.CoreVolumes.Length],Parts=new BuildingPartParameters[input.Parts.Length]};
                for(int i=0;i<instance.CoreVolumes.Length;i++)
                {var p=input.CoreVolumes[i];instance.CoreVolumes[i]=new CoreVolumeParameters{FloorIndex=p.FloorIndex,Center=p.Center,Size=p.Size,Footprint=(UnityEngine.Vector2[])p.Footprint?.Clone()};}
                for(int i=0;i<instance.Parts.Length;i++)
                {var p=input.Parts[i];instance.Parts[i]=new BuildingPartParameters{Id=p.Id,Kind=p.Kind,Ceiling=p.Ceiling,Footprint=(UnityEngine.Vector2[])p.Footprint?.Clone(),FloorIndex=p.FloorIndex,Center=p.Center,SupportHeight=p.SupportHeight,Length=p.Length,Width=p.Width,RidgeHeight=p.RidgeHeight,ConeRadiusScale=p.ConeRadiusScale,WallLength=p.WallLength,WallWidth=p.WallWidth,FrontExtension=p.FrontExtension,BackExtension=p.BackExtension,LeftExtension=p.LeftExtension,RightExtension=p.RightExtension,RidgeFrontInset=p.RidgeFrontInset,RidgeBackInset=p.RidgeBackInset};}
                copy.Add(instance);
            }
            return copy.AsReadOnly();
        }
        static IReadOnlyList<Opening> Snapshot(IReadOnlyList<Opening> inputs)
        {
            var copy=new List<Opening>();foreach(var p in inputs)copy.Add(new Opening{Id=p.Id,Profile=p.Profile,WindowBand=p.WindowBand,HasSill=p.HasSill,HasLintel=p.HasLintel,StairFloor=p.StairFloor,LocalToWorld=p.LocalToWorld,Center=p.Center,Size=p.Size});return copy.AsReadOnly();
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
            for(int i=0;i<a.Count;i++)if(a[i].Profile!=b[i].Profile||!(a[i].WindowBand==b[i].WindowBand || a[i].WindowBand!=null && b[i].WindowBand!=null && a[i].WindowBand.SequenceEqual(b[i].WindowBand))||a[i].HasSill!=b[i].HasSill||a[i].HasLintel!=b[i].HasLintel||a[i].Id!=b[i].Id||a[i].StairFloor!=b[i].StairFloor||!a[i].LocalToWorld.Equals(b[i].LocalToWorld)||!a[i].Center.Equals(b[i].Center)||!a[i].Size.Equals(b[i].Size))return false;
            return true;
        }
        internal static bool SameInstances(IReadOnlyList<BuildingInstance> a,IReadOnlyList<BuildingInstance> b)
        {
            if(a==null||a.Count!=b.Count)return false;
            for(int i=0;i<a.Count;i++)
            {
                var x=a[i];var y=b[i];
                if(x.Id!=y.Id||!x.LocalToWorld.Equals(y.LocalToWorld)||x.CoreVolumes.Length!=y.CoreVolumes.Length||x.Parts.Length!=y.Parts.Length)return false;
                for(int j=0;j<x.CoreVolumes.Length;j++)
                {var u=x.CoreVolumes[j];var v=y.CoreVolumes[j];if(u.FloorIndex!=v.FloorIndex||!u.Center.Equals(v.Center)||!u.Size.Equals(v.Size)||!(u.Footprint==v.Footprint || u.Footprint!=null && v.Footprint!=null && u.Footprint.SequenceEqual(v.Footprint)))return false;}
                for(int j=0;j<x.Parts.Length;j++)
                {var u=x.Parts[j];var v=y.Parts[j];if(u.Id!=v.Id||u.Kind!=v.Kind||u.Ceiling!=v.Ceiling||u.FloorIndex!=v.FloorIndex||!u.Center.Equals(v.Center)||u.SupportHeight!=v.SupportHeight||u.FrontExtension!=v.FrontExtension||u.BackExtension!=v.BackExtension||u.Length!=v.Length||u.Width!=v.Width||u.RidgeHeight!=v.RidgeHeight||u.ConeRadiusScale!=v.ConeRadiusScale||u.WallLength!=v.WallLength||u.WallWidth!=v.WallWidth||u.LeftExtension!=v.LeftExtension||u.RightExtension!=v.RightExtension||u.RidgeFrontInset!=v.RidgeFrontInset||u.RidgeBackInset!=v.RidgeBackInset||!(u.Footprint==v.Footprint || u.Footprint!=null && v.Footprint!=null && u.Footprint.SequenceEqual(v.Footprint)))return false;}
            }
            return true;
        }
    }
}

