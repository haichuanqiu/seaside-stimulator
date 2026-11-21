using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace CoralBayNext.Presentation.BuildingGeometry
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

        static List<Group> Prepare(Roof roof, BuildingPart input)
        {
            var part = roof.Generator?.Generate(roof.Source,input,null) ?? roof.Source;
            roof.Decorated = part;
            return part.Surfaces.Concat(MeshBuilder.SegmentSurfaces(part)).GroupBy(s => s.GroupId)
                .Select(g => new Group { Surface=g.First(), Buffers=PlanarSurfaceMeshBuilder.Prepare(g.ToList(),roof.Matrix) }).ToList();
        }

        static bool Matches(Roof roof, BuildingPartResult source, ISurfaceMaterialGenerator generator, Matrix4x4 matrix)
            => roof != null && ReferenceEquals(roof.Source,source) && roof.Generator == generator && roof.Matrix.Equals(matrix);

        public BuildingMeshResult Update(IReadOnlyList<BuildingPartResult> sources, IReadOnlyDictionary<string,BuildingPart> inputs,
            Dictionary<string,string> generators, Matrix4x4 matrix)
        {
            var alive = new HashSet<string>();
            var entries = new List<BuildingMeshEntry>();
            var parts = new List<BuildingPartResult>();
            Complete = true;
            bool pendingWanted = false;
            double deadline = Time.realtimeSinceStartupAsDouble + .0015;
            int remainingUploads = 6;
            for (int i=0; i<sources.Count; i++)
            {
                var source = sources[i];
                string id = source.PartId;
                alive.Add(id);
                generators.TryGetValue(id,out var generatorId);
                var generator = materials.Resolve(generatorId);
                ready.TryGetValue(id,out var current);
                if (!Matches(current,source,generator,matrix))
                {
                    if (pending == null)
                    {
                        var request = new Roof { Source=source, Generator=generator, Matrix=matrix };
                        var input = inputs[id];
                        pending = request;
                        work = Task.Run(() => Prepare(request,input));
                        uploaded = 0;
                    }
                    if (Matches(pending,source,generator,matrix))
                    {
                        pendingWanted = true;
                        if (work.IsFaulted)
                        {
                            Debug.LogException(work.Exception.GetBaseException());
                            pending.Decorated=source;
                            current?.Release();
                            ready[id]=current=pending;
                            pending=null;
                            work=null;
                            pendingWanted=false;
                        }
                        else if (work.IsCompleted)
                        {
                            var groups = work.GetAwaiter().GetResult();
                            while (uploaded < groups.Count && remainingUploads > 0)
                            {
                                var group = groups[uploaded++];
                                var s = group.Surface;
                                pending.Entries.Add(new BuildingMeshEntry { Id=s.GroupId, MaterialId=s.MaterialId,
                                    Kind=s.Kind, FloorIndex=s.FloorIndex, Mesh=group.Buffers.Upload(s.GroupId) });
                                remainingUploads--;
                                if (Time.realtimeSinceStartupAsDouble >= deadline) break;
                            }
                            if (uploaded == groups.Count)
                            {
                                current?.Release();
                                ready[id] = current = pending;
                                pending = null;
                                work = null;
                                pendingWanted = false;
                            }
                            else if (current == null)
                            {
                                // Publish new groups incrementally, including their scene objects.
                                entries.AddRange(pending.Entries);
                                parts.Add(pending.Decorated);
                            }
                        }
                    }
                    Complete &= Matches(current,source,generator,matrix);
                }
                if (current == null) continue;
                parts.Add(current.Decorated);
                entries.AddRange(current.Entries);
            }
            if (pending != null && !pendingWanted && work.IsCompleted) DiscardPending();
            foreach (var id in ready.Keys.Where(id => !alive.Contains(id)).ToArray())
            {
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
            foreach (var roof in ready.Values) roof.Release();
            ready.Clear();
        }
    }
}
