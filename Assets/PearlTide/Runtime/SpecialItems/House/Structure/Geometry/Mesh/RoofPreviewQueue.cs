using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace PearlTide.Presentation.BuildingGeometry
{
    // One outstanding roof per house. Only managed geometry crosses the thread boundary.
    internal sealed class RoofPreviewQueue : IDisposable
    {
        sealed class Roof
        {
            public BuildingPartResult Source, Decorated;
            public ISurfaceMaterialGenerator Generator;
            public Matrix4x4 Matrix;
            public readonly List<BuildingMeshEntry> Entries = new();
            public void Release()
            {
                foreach (var entry in Entries) MeshBuilder.Release(entry.Mesh);
                Entries.Clear();
            }
        }

        sealed class Group
        {
            public PlanarSurface Surface;
            public PlanarSurfaceMeshBuilder.Buffers Buffers;
        }

        readonly Dictionary<string, Roof> ready = new();
        readonly SurfaceMaterialPipeline materials = new();
        Roof pending;
        Task<List<Group>> work;
        int uploaded;
        public bool Complete { get; private set; }

        static string Key(ISurfaceMaterialGenerator generator)=>generator?.Id??"plain";
        static void Store(Roof roof,bool speculative=false)
        {
            long size=roof.Entries.Sum(e=>FinishPreviewCache.Size(e.Mesh));
            FinishPreviewCache.Store(roof.Source,Key(roof.Generator),roof,size,roof.Release,speculative);
        }
        void Retire(Roof current,Roof next)
        {
            if(current==null)return;
            if(ReferenceEquals(current.Source,next.Source)&&current.Matrix==next.Matrix)Store(current);
            else {FinishPreviewCache.Clear(current.Source);current.Release();}
        }
        internal async Task Warm(BuildingPartResult source,BuildingPart input,string generatorId,Func<bool> valid)
        {
            var generator=materials.Resolve(generatorId);
            string id=source.PartId;
            bool Wanted()=>valid() && ready.TryGetValue(id,out var active) && ReferenceEquals(active.Source,source)
                && active.Generator!=generator && !Matches(pending,source,generator,Matrix4x4.identity)
                && !FinishPreviewCache.Has(source,Key(generator));
            if(!Wanted())return;
            var roof=new Roof{Source=source,Generator=generator,Matrix=Matrix4x4.identity};
            try
            {
                var groups=await PearlTide.Simulation.PlayerWork.Run(()=>Prepare(roof,input));
                foreach(var group in groups)
                {
                    await Awaitable.NextFrameAsync();
                    if(!Wanted())return;
                    var s=group.Surface;
                    roof.Entries.Add(new BuildingMeshEntry{Id=s.GroupId,MaterialId=s.MaterialId,
                        Kind=s.Kind,FloorIndex=s.FloorIndex,Mesh=group.Buffers.Upload(s.GroupId)});
                }
                if(!Wanted())return;
                Store(roof,true);
                roof=null;
            }
            finally {roof?.Release();}
        }

        static List<Group> Prepare(Roof roof, BuildingPart input)
        {
            var part = SurfaceMaterialPipeline.Decorate(roof.Source,input,null,roof.Generator);
            roof.Decorated = part;
            return part.Surfaces.Concat(MeshBuilder.SegmentSurfaces(part)).GroupBy(s => s.GroupId)
                .Select(g => new Group { Surface=g.First(), Buffers=PlanarSurfaceMeshBuilder.Prepare(g.ToList(),roof.Matrix) }).ToList();
        }

        static bool Matches(Roof roof, BuildingPartResult source, ISurfaceMaterialGenerator generator, Matrix4x4 matrix)
            => roof != null && ReferenceEquals(roof.Source,source) && roof.Generator == generator && roof.Matrix.Equals(matrix);

        public BuildingMeshResult Update(IReadOnlyList<BuildingPartResult> sources, IReadOnlyDictionary<string,BuildingPart> inputs,
            Dictionary<string,string> generators, Matrix4x4 matrix,Func<BuildingPartResult,IReadOnlyList<BuildingMeshEntry>> previewShell)
        {
            var alive = new HashSet<string>();
            var entries = new List<BuildingMeshEntry>();
            var parts = new List<BuildingPartResult>();
            Complete = true;
            bool pendingWanted = false;
            int remainingUploads = 1;
            for (int i=0; i<sources.Count; i++)
            {
                var source = sources[i];
                string id = source.PartId;
                alive.Add(id);
                generators.TryGetValue(id,out var generatorId);
                var generator = materials.Resolve(generatorId);
                ready.TryGetValue(id,out var current);
                if(!Matches(current,source,generator,matrix))
                {
                    var cached=FinishPreviewCache.Take<Roof>(source,Key(generator));
                    if(Matches(cached,source,generator,matrix))
                    {
                        Retire(current,cached);
                        ready[id]=current=cached;
                    }
                    else cached?.Release();
                }
                if (!Matches(current,source,generator,matrix))
                {
                    if (pending == null)
                    {
                        var request = new Roof { Source=source, Generator=generator, Matrix=matrix };
                        var input = inputs[id];
                        pending = request;
                        work = PearlTide.Simulation.PlayerWork.Run(() => Prepare(request,input));
                        uploaded = 0;
                    }
                    if (Matches(pending,source,generator,matrix))
                    {
                        pendingWanted = true;
                        if (work.IsFaulted)
                        {
                            Debug.LogException(work.Exception.GetBaseException());
                            pending.Decorated=source;
                            Retire(current,pending);
                            ready[id]=current=pending;
                            pending=null;
                            work=null;
                            pendingWanted=false;
                        }
                        else if (work.IsCompleted)
                        {
                            var groups = work.GetAwaiter().GetResult();
                            if (uploaded < groups.Count && remainingUploads > 0)
                            {
                                var group = groups[uploaded++];
                                var s = group.Surface;
                                pending.Entries.Add(new BuildingMeshEntry { Id=s.GroupId, MaterialId=s.MaterialId,
                                    Kind=s.Kind, FloorIndex=s.FloorIndex, Mesh=group.Buffers.Upload(s.GroupId) });
                                remainingUploads--;
                            }
                            if (uploaded == groups.Count)
                            {
                                Retire(current,pending);
                                ready[id] = current = pending;
                                pending = null;
                                work = null;
                                pendingWanted = false;
                            }

                        }
                    }
                    if(!Matches(current,source,generator,matrix))
                    {
                        Complete=false;
                        entries.AddRange(previewShell(source));
                        parts.Add(source);
                        continue;
                    }
                }
                if (current == null) continue;
                parts.Add(current.Decorated);
                entries.AddRange(current.Entries);
            }
            if (pending != null && !pendingWanted && work.IsCompleted) DiscardPending();
            foreach (var id in ready.Keys.Where(id => !alive.Contains(id)).ToArray())
            {
                FinishPreviewCache.Clear(ready[id].Source);
                ready[id].Release();
                ready.Remove(id);
            }
            return new BuildingMeshResult(entries,parts);
        }

        void DiscardPending()
        {
            pending?.Release();
            pending = null;
            work = null;
        }

        public void Dispose()
        {
            DiscardPending();
            foreach (var roof in ready.Values){FinishPreviewCache.Clear(roof.Source);roof.Release();}
            ready.Clear();
        }
    }
}
