using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PearlTide.Presentation.BuildingGeometry
{
    internal sealed class BuildingMeshEntry
    {
        public string Id,MaterialId;
        public int FloorIndex;
        public SurfaceKind Kind;
        public Mesh Mesh;
        public IReadOnlyList<PlanarSurface> Faces;
        internal PlanarSurfaceMeshBuilder.Buffers Lining;
        internal Matrix4x4 Local=Matrix4x4.identity;
        Mesh siding;
        int sidingPattern=-1;

        CoreOccupancyData sidingCore;
        internal object FinishOwner;
        string frameKey;
        string Key(int pattern)=>Id+"#"+pattern+frameKey;
        void StoreWall(int pattern,Mesh mesh,bool speculative=false)
        {
            if(FinishOwner==null){MeshBuilder.Release(mesh);return;}
            FinishPreviewCache.Store(FinishOwner,Key(pattern),mesh,FinishPreviewCache.Size(mesh),()=>MeshBuilder.Release(mesh),speculative);
        }
        internal void DetachWall()
        {
            revision++;
            if(siding)StoreWall(sidingPattern,siding);
            siding=null;sidingPattern=-1;
        }
        internal async System.Threading.Tasks.Task Warm(int pattern,Func<bool> valid)
        {
            if(Kind!=SurfaceKind.ExteriorWall || Faces==null || sidingPattern==pattern || FinishOwner==null ||
                FinishPreviewCache.Has(FinishOwner,Key(pattern)))return;
            var owner=FinishOwner;
            var core=sidingCore;
            await WallCladding.Generate(()=>valid() && Mesh && FinishOwner==owner && sidingPattern!=pattern,
                ()=>WallCladding.Build(Faces,pattern,core),Id+" cladding",mesh=>StoreWall(pattern,mesh,true));
        }
        int revision;
        public Mesh DisplayMesh(Material finish,CoreOccupancyData core,MeshFilter filter,CeilingTimber.Layout layout)
        {
            int pattern=Faces!=null && (Kind==SurfaceKind.ExteriorWall || Kind==SurfaceKind.InteriorWall)
                ? WallCladding.Pattern(finish) : -1;
            if(Faces!=null && Kind==SurfaceKind.Ceiling && finish && finish.HasProperty("_Joinery"))
                pattern=10+Mathf.RoundToInt(finish.GetFloat("_Joinery"));
            if(Kind!=SurfaceKind.ExteriorWall)core=null;
            var key=pattern>=10?layout.Key:null;
            if(pattern!=sidingPattern || sidingCore!=core || key!=frameKey)
            {
                int request=++revision;
                if(siding && sidingCore==core)StoreWall(sidingPattern,siding);
                else if(siding)MeshBuilder.Release(siding);
                sidingCore=core;
                frameKey=key;
                siding=pattern>=0 && FinishOwner!=null?FinishPreviewCache.Take<Mesh>(FinishOwner,Key(pattern)):null;
                sidingPattern=pattern;
                if(pattern>=0 && !siding)WallCladding.Schedule(()=>request==revision && filter && Mesh,
                    ()=>pattern>=10?layout.Build(Id,Faces,Lining,Local):WallCladding.Build(Faces,pattern,core),Id+" finish",
                    ready=>{siding=ready;if(filter.sharedMesh==Mesh)filter.sharedMesh=ready;});
            }
            return siding ? siding : Mesh;
        }

        public void ReleaseMeshes()
        {
            revision++;
            MeshBuilder.Release(siding);
            MeshBuilder.Release(Mesh);
        }
    }
    internal sealed class BuildingMeshResult
    {
        public readonly IReadOnlyList<BuildingMeshEntry> Entries;
        public readonly IReadOnlyList<BuildingPartResult> Parts;
        public BuildingMeshResult(List<BuildingMeshEntry> entries,IReadOnlyList<BuildingPartResult> parts){Entries=entries.AsReadOnly();Parts=parts;}
    }
    internal static class PlanarSurfaceMeshBuilder
    {
        public static Mesh Build(IReadOnlyList<PlanarSurface> surfaces,Matrix4x4 worldToLocal,string name)
            => Prepare(surfaces,worldToLocal).Upload(name);

        internal sealed class Buffers
        {
            internal readonly List<Vector3> vertices=new(), normals=new();
            internal readonly List<Vector2> uv=new();
            internal readonly List<int> indices=new();
            internal readonly List<Color> colors=new();
            internal bool hasBladeData;

            internal Mesh Upload(string name)
            {
                var mesh=new Mesh{name=name,indexFormat=IndexFormat.UInt32};
                mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetColors(colors);mesh.SetTriangles(indices,0);
                if(hasBladeData){var bounds=mesh.bounds;bounds.Expand(.30f);mesh.bounds=bounds;}
                return mesh;
            }
        }

        internal static Buffers Prepare(IReadOnlyList<PlanarSurface> surfaces,Matrix4x4 worldToLocal)
        {
            var data=new Buffers();
            var vertices=data.vertices;var normals=data.normals;var uv=data.uv;var indices=data.indices;
            var normalMatrix=worldToLocal.inverse.transpose;
            var colors=data.colors;
            foreach(var surface in surfaces)
            {
                data.hasBladeData|=surface.VertexColor!=null;
                var normal=normalMatrix.MultiplyVector(surface.Plane.Normal).normalized;
                foreach(var triangle in GeometryMath.Triangulate(surface.Region))
                {
                    if(triangle.Count!=3)continue;
                    int first=vertices.Count;
                    foreach(var point in triangle)
                    {
                        var p=GeometryMath.Vector(point);
                        var world=surface.Plane.Unproject(p);
                        vertices.Add(worldToLocal.MultiplyPoint3x4(world));
                        colors.Add(surface.VertexColor!=null?surface.VertexColor(world):new Color(.5f,1f,0f,1f));
                        normals.Add(normal);uv.Add(p);
                    }
                    bool forward=Vector3.Dot(Vector3.Cross(vertices[first+1]-vertices[first],vertices[first+2]-vertices[first]),normal)>=0;
                    indices.Add(first);indices.Add(first+(forward?1:2));indices.Add(first+(forward?2:1));
                }
            }
            return data;
        }
    }
    // Find shared segments after triangulation: contour triangulation can drop collinear
    // vertices or introduce new ones. Both render meshes must use the final subdivision.
    internal static class RoofWallSeams
    {
        const float Tolerance=.00005f;
        sealed class Edge
        {
            public PlanarSurfaceMeshBuilder.Buffers buffer;
            public int triangle,side;
            public Vector3 a,b;
            public readonly List<Vector3> points=new();
        }

        internal static bool Participates(List<PlanarSurface> group)
        {
            var face=group[0];
            if(face.Kind==SurfaceKind.InteriorWall)return true;
            return face.Kind==SurfaceKind.Ceiling && group.Exists(s=>Mathf.Abs(s.Plane.Normal.y)>.001f && Mathf.Abs(s.Plane.Normal.y)<.99999f);
        }

        internal static Dictionary<string,PlanarSurfaceMeshBuilder.Buffers> Prepare(Dictionary<string,List<PlanarSurface>> groups,Matrix4x4 matrix)
        {
            var buffers=new Dictionary<string,PlanarSurfaceMeshBuilder.Buffers>();
            var walls=new List<Edge>();var slopes=new List<Edge>();
            foreach(var pair in groups)
            {
                if(!Participates(pair.Value))continue;
                var data=PlanarSurfaceMeshBuilder.Prepare(pair.Value,matrix);
                buffers.Add(pair.Key,data);
                // Cancel shared triangle edges inside a group. Positions, not indices,
                // identify them because the mesh builder duplicates shading vertices.
                var edges=new Dictionary<(Vector3,Vector3),Edge>();
                for(int t=0;t<data.indices.Count;t+=3)
                    for(int side=0;side<3;side++)
                    {
                        var a=data.vertices[data.indices[t+side]];
                        var b=data.vertices[data.indices[t+(side+1)%3]];
                        if(edges.Remove((b,a)))continue;
                        edges[(a,b)]=new Edge{buffer=data,triangle=t,side=side,a=a,b=b};
                    }
                (pair.Value[0].Kind==SurfaceKind.InteriorWall?walls:slopes).AddRange(edges.Values);
            }
            var canonical=new List<Vector3>();
            Vector3 Shared(Vector3 p)
            {
                foreach(var q in canonical)if((p-q).sqrMagnitude<=Tolerance*Tolerance)return q;
                canonical.Add(p);return p;
            }
            foreach(var slope in slopes)
            {
                var delta=slope.b-slope.a;
                float length=delta.magnitude;
                if(length<=Tolerance)continue;
                var axis=delta/length;
                foreach(var wall in walls)
                {
                    if(Vector3.Cross(wall.a-slope.a,axis).sqrMagnitude>Tolerance*Tolerance ||
                       Vector3.Cross(wall.b-slope.a,axis).sqrMagnitude>Tolerance*Tolerance)continue;
                    float u=Vector3.Dot(wall.a-slope.a,axis),v=Vector3.Dot(wall.b-slope.a,axis);
                    float lo=Mathf.Max(0,Mathf.Min(u,v)),hi=Mathf.Min(length,Mathf.Max(u,v));
                    if(hi-lo<=Tolerance)continue;
                    foreach(float d in new[]{lo,hi})
                    {
                        var p=Shared(d<=Tolerance?slope.a:length-d<=Tolerance?slope.b:slope.a+axis*d);
                        slope.points.Add(p);wall.points.Add(p);
                    }
                }
            }
            walls.AddRange(slopes);
            foreach(var data in buffers.Values)Stitch(data,walls);
            return buffers;
        }

        static void Stitch(PlanarSurfaceMeshBuilder.Buffers data,List<Edge> edges)
        {
            var endpoints=new Dictionary<Vector3,Vector3>();
            var splits=new Dictionary<int,List<Vector3>>();
            foreach(var e in edges)
            {
                if(e.buffer!=data || e.points.Count==0)continue;
                var axis=(e.b-e.a).normalized;
                e.points.Sort((a,b)=>Vector3.Dot(a-b,axis).CompareTo(0f));
                foreach(var p in e.points)
                {
                    if((p-e.a).sqrMagnitude<=Tolerance*Tolerance){endpoints[e.a]=p;continue;}
                    if((p-e.b).sqrMagnitude<=Tolerance*Tolerance){endpoints[e.b]=p;continue;}
                    if(!splits.TryGetValue(e.triangle+e.side,out var list))splits.Add(e.triangle+e.side,list=new List<Vector3>());
                    if(list.Count==0 || !list[list.Count-1].Equals(p))list.Add(p);
                }
            }
            for(int i=0;i<data.vertices.Count;i++)
                if(endpoints.TryGetValue(data.vertices[i],out var p))data.vertices[i]=p;
            if(splits.Count==0)return;
            var original=data.indices.ToArray();data.indices.Clear();
            for(int t=0;t<original.Length;t+=3)
            {
                if(!splits.ContainsKey(t)&&!splits.ContainsKey(t+1)&&!splits.ContainsKey(t+2))
                {data.indices.Add(original[t]);data.indices.Add(original[t+1]);data.indices.Add(original[t+2]);continue;}
                var ring=new List<int>();
                for(int j=0;j<3;j++)
                {
                    int a=original[t+j],b=original[t+(j+1)%3];ring.Add(a);
                    if(!splits.TryGetValue(t+j,out var points))continue;
                    var edge=data.vertices[b]-data.vertices[a];
                    foreach(var point in points)
                    {
                        float f=Vector3.Dot(point-data.vertices[a],edge)/edge.sqrMagnitude;
                        ring.Add(data.vertices.Count);data.vertices.Add(point);data.normals.Add(data.normals[a]);
                        data.uv.Add(Vector2.Lerp(data.uv[a],data.uv[b],f));data.colors.Add(Color.Lerp(data.colors[a],data.colors[b],f));
                    }
                }
                int x=original[t],y=original[t+1],z=original[t+2],center=data.vertices.Count;
                data.vertices.Add((data.vertices[x]+data.vertices[y]+data.vertices[z])/3);
                data.normals.Add(data.normals[x]);data.uv.Add((data.uv[x]+data.uv[y]+data.uv[z])/3);
                data.colors.Add((data.colors[x]+data.colors[y]+data.colors[z])/3);
                for(int j=0;j<ring.Count;j++){data.indices.Add(center);data.indices.Add(ring[j]);data.indices.Add(ring[(j+1)%ring.Count]);}
            }
        }
    }
    // Owns Unity meshes, separately from all polygon caches and the scene assembler.
    internal sealed class MeshBuilder : IDisposable
    {
        sealed class Cached { public List<PlanarSurface> Surfaces; public BuildingMeshEntry Entry; public Matrix4x4 Matrix; }
        readonly Dictionary<string,Cached> cache=new Dictionary<string,Cached>();
        readonly Dictionary<BuildingPartResult,List<PlanarSurface>> segmentCache=new Dictionary<BuildingPartResult,List<PlanarSurface>>();
        BuildingGeometryResult previous;
        BuildingMeshResult previousMeshes;
        internal BuildingMeshResult Current=>previousMeshes;
        Matrix4x4 previousMatrix;
        public BuildingMeshResult Build(BuildingGeometryResult geometry,Matrix4x4 worldToLocal)
        {
            // The solvers preserve reference identity for immutable, unchanged surfaces and parts.
            if(previous!=null && previousMatrix.Equals(worldToLocal)
                && ReferenceEquals(previous.Walls,geometry.Walls)
                && ReferenceEquals(previous.FloorCeiling,geometry.FloorCeiling)
                && previous.Parts.Count==geometry.Parts.Count)
            {
                bool same=true;
                for(int i=0;i<geometry.Parts.Count;i++)
                    if(!ReferenceEquals(previous.Parts[i],geometry.Parts[i])){same=false;break;}
                if(same)return previousMeshes;
            }
            previous=null;
            var groups=GroupSurfaces(geometry,segmentCache);
            var stitched=RoofWallSeams.Prepare(groups,worldToLocal);
            var result=new List<BuildingMeshEntry>();
            foreach(var pair in groups)
            {
                bool rebuild=!cache.TryGetValue(pair.Key,out var cached)||!cached.Matrix.Equals(worldToLocal)||cached.Surfaces.Count!=pair.Value.Count;
                if(!rebuild)for(int i=0;i<pair.Value.Count;i++)if(!ReferenceEquals(cached.Surfaces[i],pair.Value[i])){rebuild=true;break;}
                if(rebuild || stitched.ContainsKey(pair.Key))
                {
                    var first=pair.Value[0];
                    var mesh=stitched.TryGetValue(pair.Key,out var data)?data.Upload(pair.Key):PlanarSurfaceMeshBuilder.Build(pair.Value,worldToLocal,pair.Key);
                    if(cached!=null)cached.Entry.ReleaseMeshes();
                    cached=new Cached{Surfaces=pair.Value,Matrix=worldToLocal,Entry=new BuildingMeshEntry{Id=pair.Key,FloorIndex=first.FloorIndex,MaterialId=first.MaterialId,Kind=first.Kind,Mesh=mesh,Faces=pair.Value}};
                    if(first.Kind==SurfaceKind.Ceiling){cached.Entry.Lining=data;cached.Entry.Local=worldToLocal;}
                    cache[pair.Key]=cached;
                }
                result.Add(cached.Entry);
            }
            var removed=new List<string>();foreach(var key in cache.Keys)if(!groups.ContainsKey(key))removed.Add(key);
            foreach(var key in removed){cache[key].Entry.ReleaseMeshes();cache.Remove(key);}
            var oldParts=new List<BuildingPartResult>();
            foreach(var part in segmentCache.Keys)
            {bool alive=false;foreach(var current in geometry.Parts)if(ReferenceEquals(current,part)){alive=true;break;}if(!alive)oldParts.Add(part);}
            foreach(var part in oldParts)segmentCache.Remove(part);
            previousMeshes=new BuildingMeshResult(result,geometry.Parts);
            previous=geometry;
            previousMatrix=worldToLocal;
            return previousMeshes;
        }
        static Dictionary<string,List<PlanarSurface>> GroupSurfaces(BuildingGeometryResult geometry,
            Dictionary<BuildingPartResult,List<PlanarSurface>> segmentCache)
        {
            var groups=new Dictionary<string,List<PlanarSurface>>();
            void Add(IReadOnlyList<PlanarSurface> surfaces)
            {foreach(var surface in surfaces){if(!groups.TryGetValue(surface.GroupId,out var group))groups.Add(surface.GroupId,group=new List<PlanarSurface>());group.Add(surface);}}
            Add(geometry.Walls.ExteriorWalls);Add(geometry.Walls.InteriorWalls);Add(geometry.Walls.OpeningReveals);
            Add(geometry.FloorCeiling.Floors);Add(geometry.FloorCeiling.Ceilings);
            foreach(var part in geometry.Parts)
            {
                Add(part.Surfaces);
                if(!segmentCache.TryGetValue(part,out var segments))
                {segments=SegmentSurfaces(part);segmentCache.Add(part,segments);}
                Add(segments);
            }
            return groups;
        }

        public async Awaitable<BuildingMeshResult> BuildInitialAsync(BuildingGeometryResult geometry,Matrix4x4 matrix,
            System.Threading.CancellationToken token)
        {
            var segments=new Dictionary<BuildingPartResult,List<PlanarSurface>>();
            var prepared=await PearlTide.Simulation.PlayerWork.Run(()=>
            {
                var batches=new List<(string id,List<PlanarSurface> surfaces,PlanarSurfaceMeshBuilder.Buffers buffers)>();
                var groups=GroupSurfaces(geometry,segments);
                var stitched=RoofWallSeams.Prepare(groups,matrix);
                foreach(var pair in groups)
                {
                    token.ThrowIfCancellationRequested();
                    batches.Add((pair.Key,pair.Value,stitched.TryGetValue(pair.Key,out var data)?data:PlanarSurfaceMeshBuilder.Prepare(pair.Value,matrix)));
                }
                return batches;
            },token);
            token.ThrowIfCancellationRequested();
            foreach(var pair in segments)segmentCache.Add(pair.Key,pair.Value);
            var entries=new List<BuildingMeshEntry>(prepared.Count);
            double deadline=Time.realtimeSinceStartupAsDouble+.002;
            foreach(var batch in prepared)
            {
                var first=batch.surfaces[0];
                var entry=new BuildingMeshEntry{Id=batch.id,FloorIndex=first.FloorIndex,MaterialId=first.MaterialId,
                    Kind=first.Kind,Mesh=batch.buffers.Upload(batch.id),Faces=batch.surfaces};
                if(first.Kind==SurfaceKind.Ceiling){entry.Lining=batch.buffers;entry.Local=matrix;}
                cache.Add(batch.id,new Cached{Surfaces=batch.surfaces,Entry=entry,Matrix=matrix});
                entries.Add(entry);
                if(Time.realtimeSinceStartupAsDouble<deadline)continue;
                await Awaitable.NextFrameAsync(token);
                deadline=Time.realtimeSinceStartupAsDouble+.002;
            }
            previous=geometry;
            previousMatrix=matrix;
            return previousMeshes=new BuildingMeshResult(entries,geometry.Parts);
        }

        internal static List<PlanarSurface> SegmentSurfaces(BuildingPartResult part)
        {
            var result=new List<PlanarSurface>();
            for(int index=0;index<part.Segments.Count;index++)
            {
                var segment=part.Segments[index];var delta=segment.End-segment.Start;
                if(delta.sqrMagnitude<.00000001f||segment.Radius<=0)continue;
                var axis=delta.normalized;var u=Vector3.Cross(axis,Mathf.Abs(axis.y)<.9f?Vector3.up:Vector3.right).normalized;
                var v=Vector3.Cross(axis,u);var a=new Vector3[8];var b=new Vector3[8];
                string group="Part segment "+part.PartId+"/"+index;
                for(int i=0;i<8;i++){float angle=i*Mathf.PI*.25f;var offset=(u*Mathf.Cos(angle)+v*Mathf.Sin(angle))*segment.Radius;a[i]=segment.Start+offset;b[i]=segment.End+offset;}
                for(int i=0;i<8;i++)
                {int next=(i+1)%8;var normal=((a[i]+a[next])*.5f-segment.Start).normalized;result.Add(GeometryMath.Patch(new[]{a[i],a[next],b[next],b[i]},normal,segment.MaterialId,group,part.FloorIndex));}
                result.Add(GeometryMath.Patch(a,-axis,segment.MaterialId,group,part.FloorIndex));
                result.Add(GeometryMath.Patch(b,axis,segment.MaterialId,group,part.FloorIndex));
            }
            return result;
        }
        public void Dispose(){previous=null;previousMeshes=null;foreach(var value in cache.Values)value.Entry.ReleaseMeshes();cache.Clear();segmentCache.Clear();}
        internal static void Release(UnityEngine.Object value){if(!value)return;if(Application.isPlaying)UnityEngine.Object.Destroy(value);else UnityEngine.Object.DestroyImmediate(value);}
    }
    internal sealed class MeshAssembler : IDisposable
    {
        internal CoreOccupancyData CladdingCore;
        internal object FinishOwner;
        readonly Transform root;
        readonly bool buildColliders;
        readonly Dictionary<string,GameObject> objects=new Dictionary<string,GameObject>();
        readonly Dictionary<string,SurfaceKind> kinds=new Dictionary<string,SurfaceKind>();
        readonly Dictionary<string,Material> originalMaterials=new Dictionary<string,Material>();
        Material upperFloorPreview;
        Material wallShadowMaterial;
        readonly Dictionary<string,MeshRenderer> wallCasters=new();
        sealed class ObjectEntry { public GeneratedObject Source; public GameObject Instance; public int Floor; }
        readonly Dictionary<string,ObjectEntry> attachments=new Dictionary<string,ObjectEntry>();
        public MeshAssembler(Transform root,bool buildColliders=true){this.root=root;this.buildColliders=buildColliders;}
        public void Apply(BuildingMeshResult result,Func<string,int,Material> material,Func<string,GameObject> prefab=null)
        {
            foreach(var _ in ApplyGroups(result,material,prefab,false)) { }
        }
        public async Awaitable ApplyInitialAsync(BuildingMeshResult result,Func<string,int,Material> material,
            Func<string,GameObject> prefab,System.Threading.CancellationToken token)
        {
            foreach(var _ in ApplyGroups(result,material,prefab,true))
                await Awaitable.NextFrameAsync(token);
        }
        IEnumerable<int> ApplyGroups(BuildingMeshResult result,Func<string,int,Material> material,Func<string,GameObject> prefab,bool incremental)
        {
            if (buildColliders && !wallShadowMaterial)
            {
                var shader = Resources.Load<Shader>("PearlTide/WallShadowCoverage");
                if (shader && shader.isSupported) wallShadowMaterial = new Material(shader);
            }
            if (wallShadowMaterial && root.TryGetComponent<HouseRoomConnectivity>(out var house))
                // Leave room for the soft shadow filter at grazing angles. Keep both
                // shadow faces on their own side of the wall centre, even on thin walls.
                wallShadowMaterial.SetFloat("_WallInset", Mathf.Min(.035f, house.wallThickness * .4f));
            double deadline=incremental?Time.realtimeSinceStartupAsDouble+.002:0;
            var alive=new HashSet<string>();
            // Neighbouring roof batches can share a valley even with different finishes.
            // Snapshot styles on the main thread. Solve each floor once on the mesh workers.
            var frames=new Dictionary<int,CeilingTimber.Layout>();
            foreach(var entry in result.Entries)
            {
                if(entry.Kind!=SurfaceKind.Ceiling)continue;
                var finish=material(entry.MaterialId,entry.FloorIndex);
                originalMaterials[entry.Id]=finish;
                if(!finish || !finish.HasProperty("_Joinery"))continue;
                if(!frames.TryGetValue(entry.FloorIndex,out var layout))
                    frames.Add(entry.FloorIndex,layout=new CeilingTimber.Layout());
                layout.Add(entry.Id,entry.Faces,Mathf.RoundToInt(finish.GetFloat("_Joinery")));
            }
            foreach(var entry in result.Entries)
            {
                alive.Add(entry.Id);
                if(!objects.TryGetValue(entry.Id,out var go)||!go)
                {
                    go=new GameObject(entry.Id);go.transform.SetParent(root,false);
                    go.AddComponent<MeshFilter>();go.AddComponent<MeshRenderer>();
                    var surface = go.AddComponent<MeshCollider>();
                    if (buildColliders && entry.Kind != SurfaceKind.RoofDecoration)
                        MountableSurface.RegisterGenerated(surface);
                    go.AddComponent<HouseVisualPart>();objects[entry.Id]=go;
                }
                var filter=go.GetComponent<MeshFilter>();var collider=go.GetComponent<MeshCollider>();
                if(entry.Kind!=SurfaceKind.Ceiling)originalMaterials[entry.Id]=material(entry.MaterialId,entry.FloorIndex);
                entry.FinishOwner=FinishOwner;
                frames.TryGetValue(entry.FloorIndex,out var frame);
                var display=entry.DisplayMesh(originalMaterials[entry.Id],CladdingCore,filter,frame);
                if(filter.sharedMesh!=display)
                {
                    go.transform.localPosition=Vector3.zero;go.transform.localRotation=Quaternion.identity;go.transform.localScale=Vector3.one;
                    filter.sharedMesh=display;
                    collider.sharedMesh=buildColliders && entry.Kind!=SurfaceKind.RoofDecoration && entry.Mesh.vertexCount>0 ? entry.Mesh : null;
                }
                if (wallShadowMaterial && (entry.Kind == SurfaceKind.InteriorWall || entry.Kind == SurfaceKind.ExteriorWall))
                {
                    if (!wallCasters.TryGetValue(entry.Id, out var caster))
                    {
                        var shadow = new GameObject("Wall shadow");
                        shadow.transform.SetParent(go.transform, false);
                        shadow.layer = go.layer;
                        shadow.AddComponent<MeshFilter>();
                        caster = shadow.AddComponent<MeshRenderer>();
                        caster.sharedMaterial = wallShadowMaterial;
                        caster.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                        wallCasters.Add(entry.Id, caster);
                    }
                    caster.GetComponent<MeshFilter>().sharedMesh = entry.Mesh;
                    caster.enabled = !incremental && go.GetComponent<MeshRenderer>().enabled;
                }
                var visual=go.GetComponent<HouseVisualPart>();visual.floorIndex=entry.FloorIndex;
                kinds[entry.Id]=entry.Kind;
                visual.kind=entry.Kind switch
                {
                    SurfaceKind.Floor => HouseVisualPartKind.Floor,
                    SurfaceKind.Ceiling => HouseVisualPartKind.Ceiling,
                    SurfaceKind.Roof or SurfaceKind.RoofDecoration => HouseVisualPartKind.Roof,
                    _ => HouseVisualPartKind.Support
                };
                if(incremental)
                {
                    // The core volumes remain visible until the whole house can be revealed.
                    go.GetComponent<MeshRenderer>().enabled=false;
                    collider.enabled=false;
                    if(Time.realtimeSinceStartupAsDouble>=deadline)
                    {
                        yield return 0;
                        deadline=Time.realtimeSinceStartupAsDouble+.002;
                    }
                }
            }
            var removed=new List<string>();foreach(var key in objects.Keys)if(!alive.Contains(key))removed.Add(key);
            foreach(var key in removed){objects[key].SetActive(false);MeshBuilder.Release(objects[key]);objects.Remove(key);kinds.Remove(key);originalMaterials.Remove(key);wallCasters.Remove(key);}
            var attached=new HashSet<string>();
            foreach(var part in result.Parts)foreach(var source in part.Objects)
            {
                string id=part.PartId+"/"+source.Id;
                if(!attached.Add(id))throw new InvalidOperationException("Duplicate generated object: "+id);
                if(!attachments.TryGetValue(id,out var entry)||!entry.Instance||entry.Source.DefinitionId!=source.DefinitionId)
                {
                    var template=prefab?.Invoke(source.DefinitionId);
                    if(!template)throw new InvalidOperationException("Generated object definition is missing: "+source.DefinitionId);
                    if(entry!=null&&entry.Instance){entry.Instance.SetActive(false);MeshBuilder.Release(entry.Instance);}
                    entry=new ObjectEntry{Instance=UnityEngine.Object.Instantiate(template,root)};attachments[id]=entry;
                }
                var matrix=source.LocalToWorld;
                var x=matrix.MultiplyVector(Vector3.right);var y=matrix.MultiplyVector(Vector3.up);var z=matrix.MultiplyVector(Vector3.forward);
                entry.Instance.transform.localPosition=matrix.MultiplyPoint3x4(Vector3.zero);
                entry.Instance.transform.localRotation=Quaternion.LookRotation(z,y);
                entry.Instance.transform.localScale=new Vector3(x.magnitude*(matrix.determinant<0?-1:1),y.magnitude,z.magnitude);
                entry.Source=source;entry.Floor=part.FloorIndex;
            }
            removed.Clear();foreach(var key in attachments.Keys)if(!attached.Contains(key))removed.Add(key);
            foreach(var key in removed){var go=attachments[key].Instance;if(go){go.SetActive(false);MeshBuilder.Release(go);}attachments.Remove(key);}
        }
        internal int CeilingPreview=-1;
        public void SetVisibility(bool editing,int level,bool hideExterior,bool previewUpperFloor=false)
        {
            foreach(var pair in objects)
            {
                var go=pair.Value;if(!go)continue;
                var kind = kinds[pair.Key];
                int partLevel = go.GetComponent<HouseVisualPart>().floorIndex;
                bool visible=!editing&&(level<0||partLevel<=level);
                if (kind == SurfaceKind.ExteriorWall &&
                    HouseRoomConnectivity.IsExteriorCutawayFloor(partLevel, level, hideExterior))
                    visible = false;
                bool overhead = level >= 0 && kind == SurfaceKind.Ceiling && partLevel >= level;
                if (overhead) visible = false;
                bool lookingUp=!editing && level>=0 && CeilingPreview==level;
                if(lookingUp && partLevel==level+1 && (kind==SurfaceKind.Ceiling || kind==SurfaceKind.InteriorWall))
                    visible=true;
                // Exterior cutaway keeps collision. Hidden upper storeys must not intercept picking.
                bool ghost=!lookingUp&&previewUpperFloor&&!editing&&level>=0&&
                    (partLevel==level+1 && kind==SurfaceKind.Floor || overhead && partLevel<=level+1);
                if(ghost&&!upperFloorPreview)
                {
                    var shader=Resources.Load<Shader>("PearlTide/UpperFloorPreview");
                    if(shader)upperFloorPreview=new Material(shader);
                }
                var renderer=go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial=ghost&&upperFloorPreview?upperFloorPreview:originalMaterials[pair.Key];
                renderer.enabled=visible||(ghost&&upperFloorPreview);
                if (go.TryGetComponent<MountableSurface>(out var mount)) mount.enabled = visible;
                bool hasWallCaster = wallCasters.TryGetValue(pair.Key, out var caster);
                if (hasWallCaster) caster.enabled = visible;
                if (hasWallCaster || ghost || kind == SurfaceKind.RoofDecoration)
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                else if (kind == SurfaceKind.InteriorWall || kind == SurfaceKind.ExteriorWall)
                    renderer.shadowCastingMode = ShadowCastingMode.TwoSided;
                else
                    renderer.shadowCastingMode = ShadowCastingMode.On;
                go.GetComponent<MeshCollider>().enabled=buildColliders&&kind != SurfaceKind.RoofDecoration&&!editing&&(level<0||partLevel<=level)&&go.GetComponent<MeshFilter>().sharedMesh.vertexCount>0;
            }
            foreach(var attachment in attachments.Values)if(attachment.Instance)attachment.Instance.SetActive(!editing&&(level<0||attachment.Floor<=level));
        }
        public bool Owns(GameObject go)
        {foreach(var entry in objects.Values)if(entry==go)return true;foreach(var entry in attachments.Values)if(entry.Instance&&(go==entry.Instance||go.transform.IsChildOf(entry.Instance.transform)))return true;return false;}
        public bool IsWall(GameObject go)
        {
            foreach(var entry in objects)
                if(entry.Value==go)
                    return kinds[entry.Key]==SurfaceKind.InteriorWall||kinds[entry.Key]==SurfaceKind.ExteriorWall||kinds[entry.Key]==SurfaceKind.OpeningReveal;
            return false;
        }
        public void DisableColliders()
        {
            foreach(var go in objects.Values)if(go)go.GetComponent<MeshCollider>().enabled=false;
        }
        readonly Dictionary<string, BuildingPartResult> roofSources = new Dictionary<string, BuildingPartResult>();
        readonly Dictionary<string, HashSet<string>> roofGroups = new Dictionary<string, HashSet<string>>();

        readonly HashSet<string> currentRoofIds = new HashSet<string>();
        readonly List<string> expiredRoofIds = new List<string>();

        public void UpdatePreviewRoofs(IReadOnlyList<BuildingPartResult> parts)
        {
            currentRoofIds.Clear();
            foreach (var part in parts)
            {
                currentRoofIds.Add(part.PartId);
                TrackPreviewRoof(part);
            }
            expiredRoofIds.Clear();
            foreach (var id in roofGroups.Keys)
                if (!currentRoofIds.Contains(id)) expiredRoofIds.Add(id);
            foreach (var id in expiredRoofIds)
            {
                roofGroups.Remove(id);
                roofSources.Remove(id);
            }
        }

        void TrackPreviewRoof(BuildingPartResult part)
        {
            if (roofSources.TryGetValue(part.PartId, out var previous) && ReferenceEquals(previous, part)) return;
            roofSources[part.PartId] = part;
            if (!roofGroups.TryGetValue(part.PartId, out var groups))
                roofGroups[part.PartId] = groups = new HashSet<string>();
            groups.Clear();
            foreach (var surface in part.Surfaces)
                if (surface.IsRoofAssembly || surface.Kind == SurfaceKind.RoofDecoration) groups.Add(surface.GroupId);
        }

        public Matrix4x4 RoofPreviewMatrix(string partId)
        {
            var matrix = root.localToWorldMatrix;
            if (!roofGroups.TryGetValue(partId, out var groups)) return matrix;
            foreach (var group in groups)
                if (objects.TryGetValue(group, out var roof) && roof)
                {
                    return roof.transform.localToWorldMatrix;
                }
            return matrix;
        }
        public void SetConePreviewScale(string partId,Vector3 pivot,float height,float radius)
        {
            // Pivot and mesh vertices are both in house space.
            if (!roofGroups.TryGetValue(partId, out var groups)) return;
            foreach(var name in groups)
            {
                if(!objects.TryGetValue(name,out var go)||!go)continue;
                go.transform.localScale=new Vector3(radius,height,radius);
                go.transform.localPosition=pivot-Vector3.Scale(pivot,go.transform.localScale);
            }
        }
        public void Dispose()
        {foreach(var go in objects.Values)if(go){go.SetActive(false);MeshBuilder.Release(go);}objects.Clear();kinds.Clear();originalMaterials.Clear();wallCasters.Clear();if(wallShadowMaterial)MeshBuilder.Release(wallShadowMaterial);if(upperFloorPreview)MeshBuilder.Release(upperFloorPreview);foreach(var entry in attachments.Values)if(entry.Instance){entry.Instance.SetActive(false);MeshBuilder.Release(entry.Instance);}attachments.Clear();}
    }
}
