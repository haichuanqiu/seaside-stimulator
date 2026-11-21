using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CoralBayNext.Presentation.BuildingGeometry
{
    internal sealed class BuildingMeshEntry
    {
        public string Id,MaterialId;
        public int FloorIndex;
        public SurfaceKind Kind;
        public Mesh Mesh;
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
        {
            var vertices=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var indices=new List<int>();
            var normalMatrix=worldToLocal.inverse.transpose;
            var colors=new List<Color>();
            bool hasBladeData=false;
            foreach(var surface in surfaces)
            {
                hasBladeData|=surface.VertexColor!=null;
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
            var mesh=new Mesh{name=name,indexFormat=IndexFormat.UInt32};
            mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetColors(colors);mesh.SetTriangles(indices,0);mesh.RecalculateBounds();
            // Shader wind is in object space and capped at .15 units per axis.
            if(hasBladeData){var bounds=mesh.bounds;bounds.Expand(.30f);mesh.bounds=bounds;}
            return mesh;
        }
    }
    // Owns Unity meshes, separately from all polygon caches and the scene assembler.
    internal sealed class MeshBuilder : IDisposable
    {
        sealed class Cached { public List<PlanarSurface> Surfaces; public BuildingMeshEntry Entry; public Matrix4x4 Matrix; }
        readonly Dictionary<string,Cached> cache=new Dictionary<string,Cached>();
        readonly Dictionary<BuildingPartResult,List<PlanarSurface>> segmentCache=new Dictionary<BuildingPartResult,List<PlanarSurface>>();
        public BuildingMeshResult Build(BuildingGeometryResult geometry,Matrix4x4 worldToLocal)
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
            var result=new List<BuildingMeshEntry>();
            foreach(var pair in groups)
            {
                bool rebuild=!cache.TryGetValue(pair.Key,out var cached)||!cached.Matrix.Equals(worldToLocal)||cached.Surfaces.Count!=pair.Value.Count;
                if(!rebuild)for(int i=0;i<pair.Value.Count;i++)if(!ReferenceEquals(cached.Surfaces[i],pair.Value[i])){rebuild=true;break;}
                if(rebuild)
                {
                    var first=pair.Value[0];
                    var mesh=PlanarSurfaceMeshBuilder.Build(pair.Value,worldToLocal,pair.Key);
                    if(cached!=null)Release(cached.Entry.Mesh);
                    cached=new Cached{Surfaces=pair.Value,Matrix=worldToLocal,Entry=new BuildingMeshEntry{Id=pair.Key,FloorIndex=first.FloorIndex,MaterialId=first.MaterialId,Kind=first.Kind,Mesh=mesh}};
                    cache[pair.Key]=cached;
                }
                result.Add(cached.Entry);
            }
            var removed=new List<string>();foreach(var key in cache.Keys)if(!groups.ContainsKey(key))removed.Add(key);
            foreach(var key in removed){Release(cache[key].Entry.Mesh);cache.Remove(key);}
            var oldParts=new List<BuildingPartResult>();
            foreach(var part in segmentCache.Keys)
            {bool alive=false;foreach(var current in geometry.Parts)if(ReferenceEquals(current,part)){alive=true;break;}if(!alive)oldParts.Add(part);}
            foreach(var part in oldParts)segmentCache.Remove(part);
            return new BuildingMeshResult(result,geometry.Parts);
        }
        static List<PlanarSurface> SegmentSurfaces(BuildingPartResult part)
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
        public void Dispose(){foreach(var value in cache.Values)Release(value.Entry.Mesh);cache.Clear();segmentCache.Clear();}
        internal static void Release(UnityEngine.Object value){if(!value)return;if(Application.isPlaying)UnityEngine.Object.Destroy(value);else UnityEngine.Object.DestroyImmediate(value);}
    }
    internal sealed class MeshAssembler : IDisposable
    {
        readonly Transform root;
        readonly bool buildColliders;
        readonly Dictionary<string,GameObject> objects=new Dictionary<string,GameObject>();
        readonly Dictionary<string,SurfaceKind> kinds=new Dictionary<string,SurfaceKind>();
        readonly Dictionary<string,Material> originalMaterials=new Dictionary<string,Material>();
        Material upperFloorPreview;
        sealed class ObjectEntry { public GeneratedObject Source; public GameObject Instance; public int Floor; }
        readonly Dictionary<string,ObjectEntry> attachments=new Dictionary<string,ObjectEntry>();
        public MeshAssembler(Transform root,bool buildColliders=true){this.root=root;this.buildColliders=buildColliders;}
        public void Apply(BuildingMeshResult result,Func<string,int,Material> material,Func<string,GameObject> prefab=null)
        {
            var alive=new HashSet<string>();
            foreach(var entry in result.Entries)
            {
                alive.Add(entry.Id);
                if(!objects.TryGetValue(entry.Id,out var go)||!go)
                {
                    go=new GameObject(entry.Id);go.transform.SetParent(root,false);
                    go.AddComponent<MeshFilter>();go.AddComponent<MeshRenderer>();go.AddComponent<MeshCollider>();
                    go.AddComponent<HouseVisualPart>();objects[entry.Id]=go;
                }
                var filter=go.GetComponent<MeshFilter>();var collider=go.GetComponent<MeshCollider>();
                if(filter.sharedMesh!=entry.Mesh)
                {go.transform.localPosition=Vector3.zero;go.transform.localRotation=Quaternion.identity;go.transform.localScale=Vector3.one;filter.sharedMesh=entry.Mesh;collider.sharedMesh=null;if(buildColliders&&entry.Kind != SurfaceKind.RoofDecoration&&entry.Mesh.vertexCount>0)collider.sharedMesh=entry.Mesh;}
                originalMaterials[entry.Id]=material(entry.MaterialId,entry.FloorIndex);
                var visual=go.GetComponent<HouseVisualPart>();visual.floorIndex=entry.FloorIndex;
                kinds[entry.Id]=entry.Kind;
                visual.kind=entry.Kind switch
                {
                    SurfaceKind.Floor => HouseVisualPartKind.Floor,
                    SurfaceKind.Ceiling or SurfaceKind.Roof or SurfaceKind.RoofDecoration => HouseVisualPartKind.Roof,
                    _ => HouseVisualPartKind.Support
                };
            }
            var removed=new List<string>();foreach(var key in objects.Keys)if(!alive.Contains(key))removed.Add(key);
            foreach(var key in removed){objects[key].SetActive(false);MeshBuilder.Release(objects[key]);objects.Remove(key);kinds.Remove(key);originalMaterials.Remove(key);}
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
                var matrix=root.worldToLocalMatrix*source.LocalToWorld;
                var x=matrix.MultiplyVector(Vector3.right);var y=matrix.MultiplyVector(Vector3.up);var z=matrix.MultiplyVector(Vector3.forward);
                entry.Instance.transform.localPosition=matrix.MultiplyPoint3x4(Vector3.zero);
                entry.Instance.transform.localRotation=Quaternion.LookRotation(z,y);
                entry.Instance.transform.localScale=new Vector3(x.magnitude*(matrix.determinant<0?-1:1),y.magnitude,z.magnitude);
                entry.Source=source;entry.Floor=part.FloorIndex;
            }
            removed.Clear();foreach(var key in attachments.Keys)if(!attached.Contains(key))removed.Add(key);
            foreach(var key in removed){var go=attachments[key].Instance;if(go){go.SetActive(false);MeshBuilder.Release(go);}attachments.Remove(key);}
        }
        public void SetVisibility(bool editing,int level,bool hideExterior,bool previewUpperFloor=false)
        {
            foreach(var pair in objects)
            {
                var go=pair.Value;if(!go)continue;
                bool visible=!editing&&(level<0||go.GetComponent<HouseVisualPart>().floorIndex<=level);
                if (kinds[pair.Key] == SurfaceKind.ExteriorWall &&
                    HouseRoomConnectivity.IsExteriorCutawayFloor(go.GetComponent<HouseVisualPart>().floorIndex, level, hideExterior))
                    visible = false;
                // Exterior cutaway keeps collision. Hidden upper storeys must not intercept picking.
                bool ghost=previewUpperFloor&&!editing&&level>=0&&kinds[pair.Key]==SurfaceKind.Floor&&go.GetComponent<HouseVisualPart>().floorIndex==level+1;
                if(ghost&&!upperFloorPreview)
                {
                    var shader=Resources.Load<Shader>("UpperFloorPreview");
                    if(shader)upperFloorPreview=new Material(shader);
                }
                var renderer=go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial=ghost&&upperFloorPreview?upperFloorPreview:originalMaterials[pair.Key];
                renderer.enabled=visible||(ghost&&upperFloorPreview);
                renderer.shadowCastingMode=ghost||kinds[pair.Key] == SurfaceKind.RoofDecoration?ShadowCastingMode.Off:ShadowCastingMode.On;
                go.GetComponent<MeshCollider>().enabled=buildColliders&&kinds[pair.Key] != SurfaceKind.RoofDecoration&&!editing&&(level<0||go.GetComponent<HouseVisualPart>().floorIndex<=level)&&go.GetComponent<MeshFilter>().sharedMesh.vertexCount>0;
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
                if (surface.Kind is SurfaceKind.Roof or SurfaceKind.RoofDecoration) groups.Add(surface.GroupId);
        }

        public Matrix4x4 HideRoofForPreview(string partId)
        {
            var matrix = root.localToWorldMatrix;
            if (!roofGroups.TryGetValue(partId, out var groups)) return matrix;
            foreach (var group in groups)
                if (objects.TryGetValue(group, out var roof) && roof)
                {
                    roof.GetComponent<MeshRenderer>().enabled = false;
                    matrix = roof.transform.localToWorldMatrix;
                }
            return matrix;
        }
        public void SetConePreviewHeight(string partId,Vector3 pivotWorld,float scale)
        {
            var pivot=root.InverseTransformPoint(pivotWorld);
            if (!roofGroups.TryGetValue(partId, out var groups)) return;
            foreach(var name in groups)
            {
                if(!objects.TryGetValue(name,out var go)||!go)continue;
                go.transform.localScale=new Vector3(1,scale,1);
                go.transform.localPosition=new Vector3(0,pivot.y*(1-scale),0);
            }
        }
        public void Dispose()
        {foreach(var go in objects.Values)if(go){go.SetActive(false);MeshBuilder.Release(go);}objects.Clear();kinds.Clear();originalMaterials.Clear();if(upperFloorPreview)MeshBuilder.Release(upperFloorPreview);foreach(var entry in attachments.Values)if(entry.Instance){entry.Instance.SetActive(false);MeshBuilder.Release(entry.Instance);}attachments.Clear();}
    }
}
