using System.Linq;
using System.Collections.Generic;
using PearlClipperLib;
using UnityEngine;
using PearlTide.Presentation.BuildingGeometry;
using PearlTide.Model.Buildings;
using GeometryOpening=PearlTide.Presentation.BuildingGeometry.Opening;

namespace PearlTide.Presentation
{
    // Scene adapter only: capture authoring parameters, run the pipeline, present its output.
    [DefaultExecutionOrder(200)]
    public sealed class HouseRoomConnectivity : MonoBehaviour
    {
        [Min(.001f)] public float wallThickness=BuildingPartSolver.DefaultWallThickness;
        public BuildingItemCatalog generatedObjectCatalog;
        static Material coneThatchMaterial;
        readonly List<HouseBlockView> rooms=new List<HouseBlockView>();
        readonly List<RuntimeNegativeSpace> openings=new List<RuntimeNegativeSpace>();
        internal CoreOccupancyData FinishedFixtureCore => editingStructure || movingRoot ? null : pipeline.Core;
        readonly BuildingGeometryPipeline pipeline=new BuildingGeometryPipeline();
        MeshBuilder meshBuilder=new MeshBuilder();
        readonly RoofPreviewQueue roofPreviews=new RoofPreviewQueue();
        internal async System.Threading.Tasks.Task WarmFinish(string activeSlot,System.Func<bool> valid)
        {
            while(valid() && editingStructure && !roofPreviews.Complete)await Awaitable.NextFrameAsync();
            if(!valid() || !editingStructure)return;
            var jobs=new List<(string slot,string choice,System.Func<System.Threading.Tasks.Task> run)>();
            foreach(var room in rooms)
            {
                if(!room || !room.Definition)continue;
                var node=room.GetComponentInParent<NodeView>();
                string id=(node&&!string.IsNullOrEmpty(node.Id)?node.Id:room.GetInstanceID().ToString())+"/roof";
                var walls=room.GetComponentsInChildren<RuntimeCutSurface>();
                foreach(var slot in room.Definition.MaterialSlots())
                foreach(var option in slot.Choices)
                {
                    if(slot.id==HouseBlockNode.WallSlot)
                    {
                        int pattern=WallCladding.Pattern(option.material);
                        if(pattern<0)continue;
                        jobs.Add((slot.id,option.id,async ()=>
                        {
                            foreach(var wall in walls)
                            {
                                if(!valid())return;
                                if(wall)await wall.WarmWall(pattern,valid);
                            }
                        }));
                    }
                    else if(slot.id==HouseBlockNode.RoofSlot && previewResults.TryGetValue(id,out var source)
                        && previewParts.TryGetValue(id,out var input))
                        jobs.Add((slot.id,option.id,()=>roofPreviews.Warm(source,input,option.generatorId,valid)));
                }
            }
            foreach(var job in jobs.OrderBy(j=>FinishPreviewCache.Rank(j.slot,j.choice)).ThenByDescending(j=>j.slot==activeSlot))
            {
                if(!valid() || !editingStructure)return;
                await job.run();
            }
        }
        SurfaceMaterialPipeline surfaceMaterials=new SurfaceMaterialPipeline();
        Dictionary<string,string> appliedGenerators=new();
        object finishOwner=new();
        BuildingGeometryResult structure;
        void SetStructure(BuildingGeometryResult value)
        {
            if(structure!=null && structure.Walls==value.Walls && structure.FloorCeiling==value.FloorCeiling &&
                structure.Parts.SequenceEqual(value.Parts))return;
            FinishPreviewCache.Clear(finishOwner);
            finishOwner=new object();
            structure=value;
        }
        sealed class PreparedHouse
        {
            public MeshBuilder Builder;
            public SurfaceMaterialPipeline Materials;
        }
        static string RoofKey(Dictionary<string,string> selection)=>"roof:"+string.Join(";",selection.OrderBy(p=>p.Key).Select(p=>p.Key+"="+p.Value));
        void SaveRoof(MeshBuilder builder,SurfaceMaterialPipeline materials,string key,bool speculative)
        {
            long size=0;
            foreach(var entry in builder.Current.Entries)
            {
                entry.DetachWall();
                size+=FinishPreviewCache.Size(entry.Mesh);
            }
            FinishPreviewCache.Store(finishOwner,key,new PreparedHouse{Builder=builder,Materials=materials},size,builder.Dispose,speculative);
        }
        internal async System.Threading.Tasks.Task WarmHouse(string activeSlot,System.Func<bool> valid)
        {
            while(valid() && roofRefresh!=null)await Awaitable.NextFrameAsync();
            if(!valid() || structure==null || meshBuilder.Current==null)return;
            var owner=finishOwner;
            bool Wanted()=>valid() && !editingStructure && owner==finishOwner && roofRefresh==null;
            var choices=rooms.Where(r=>r && r.Definition).SelectMany(r=>r.Definition.MaterialSlots()
                .Where(s=>s.id==HouseBlockNode.WallSlot || s.id==HouseBlockNode.RoofSlot)
                .SelectMany(s=>s.Choices.Select(c=>(slot:s.id,key:r.Definition.FinishDefaultKey(s.id),choice:c))))
                .GroupBy(x=>(x.key,x.choice.id)).Select(g=>g.First())
                .OrderByDescending(x=>x.key==activeSlot).ThenBy(x=>FinishPreviewCache.Rank(x.slot,x.choice.id)).ToArray();
            foreach(var item in choices)
            {
                if(!Wanted())return;
                if(item.slot==HouseBlockNode.WallSlot)
                {
                    int pattern=WallCladding.Pattern(item.choice.material);
                    if(pattern>=0)foreach(var entry in meshBuilder.Current.Entries)
                    {
                        if(!Wanted())return;
                        await entry.Warm(pattern,Wanted);
                    }
                    continue;
                }
                var selection=new Dictionary<string,string>(appliedGenerators);
                foreach(var room in rooms)
                {
                    if(!room || !room.Definition || room.Definition.FinishDefaultKey(item.slot)!=item.key)continue;
                    var option=room.Definition.MaterialSlots().FirstOrDefault(s=>s.id==item.slot)?.Choices.FirstOrDefault(c=>c.id==item.choice.id);
                    if(option==null)continue;
                    var node=room.GetComponentInParent<NodeView>();
                    var id=(node&&!string.IsNullOrEmpty(node.Id)?node.Id:room.GetInstanceID().ToString())+"/roof";
                    if(string.IsNullOrEmpty(option.generatorId))selection.Remove(id);else selection[id]=option.generatorId;
                }
                string key=RoofKey(selection);
                if(key==RoofKey(appliedGenerators) || FinishPreviewCache.Has(owner,key))continue;
                var next=new MeshBuilder();
                try
                {
                    var materials=new SurfaceMaterialPipeline();
                    var inputs=pipeline.Resolved.Parts.ToArray();
                    var core=pipeline.Core;
                    var source=structure;
                    var decorated=await PearlTide.Simulation.PlayerWork.Run(()=>materials.Apply(source,selection,inputs,core));
                    if(!Wanted())return;
                    await next.BuildInitialAsync(decorated,Matrix4x4.identity,destroyCancellationToken);
                    if(!Wanted())return;
                    SaveRoof(next,materials,key,true);
                    next=null;
                }
                finally {next?.Dispose();}
            }
        }
        System.Threading.CancellationTokenSource roofRefresh;
        readonly Dictionary<string,string> partGenerators=new Dictionary<string,string>();
        readonly Dictionary<string,BuildingPart> previewParts=new Dictionary<string,BuildingPart>();
        readonly Dictionary<string,BuildingPartResult> previewResults=new Dictionary<string,BuildingPartResult>();
        sealed class RoofGeometry
        {
            public BuildingPartResult Source;
            public Mesh Mesh;
            public List<BuildingMeshEntry> Shell;
            public void Release()
            {
                if(Shell!=null)foreach(var entry in Shell)if(entry.Mesh!=Mesh)MeshBuilder.Release(entry.Mesh);
                MeshBuilder.Release(Mesh);
            }
        }
        readonly Dictionary<string, RoofGeometry> roofGeometry = new Dictionary<string, RoofGeometry>();
        readonly List<string> removedRoofs = new List<string>();
        Matrix4x4 roofGeometryMatrix;
        readonly HashSet<string> selectedRoofIds = new HashSet<string>();
        Material selectedRoofMaterial;
        Camera selectedRoofCamera;
        float previewThickness=-1;
        string interactiveConeId;
        readonly Dictionary<int,HouseBlockView> floorMaterials=new Dictionary<int,HouseBlockView>();
        readonly Dictionary<string,Material> partMaterials=new Dictionary<string,Material>();
        MeshAssembler assembler;
        MeshAssembler previewAssembler;
        bool editingStructure;
        internal bool IsStructureEditing => editingStructure;
        int visibleLevel=-1;
        bool hideExterior;
        public bool OwnsGeneratedObject(GameObject value)=>(assembler!=null&&assembler.Owns(value))||(previewAssembler!=null&&previewAssembler.Owns(value));
        public bool IsGeneratedWall(GameObject value)=>assembler!=null&&assembler.IsWall(value);
        public void SetInteractiveCone(string nodeId,bool active)
        {
            if(!active&&interactiveConeId!=null&&previewParts.TryGetValue(interactiveConeId,out var original))
                previewAssembler?.SetConePreviewScale(interactiveConeId,original.Center,1f,1f);
            interactiveConeId=active?nodeId+"/roof":null;
        }
        bool previewUpperFloor;
        internal void PreviewCeiling(int level)
        {
            if(assembler==null)return;
            assembler.CeilingPreview=level;
            SetWallVisibility(visibleLevel,hideExterior,previewUpperFloor);
        }

        // Look up from inside a real underside triangle, including on sloping roofs.
        // A bounding-box centre can be in a stair opening or outside an L-shaped room.
        internal bool CeilingView(int level,out Vector3 eye,out float heading)
        {
            eye=default;heading=0;
            if(meshBuilder.Current==null || assembler==null)return false;
            float best=0;
            foreach(var entry in meshBuilder.Current.Entries)
            {
                if(entry.Kind!=SurfaceKind.Ceiling || entry.FloorIndex!=level+1 || !entry.Mesh)continue;
                var vertices=entry.Mesh.vertices;
                var normals=entry.Mesh.normals;
                var indices=entry.Mesh.triangles;
                for(int j=0;j<indices.Length;j+=3)
                {
                    int i=indices[j];
                    if(normals[i].y>-.15f)continue;
                    var a=vertices[i];var b=vertices[indices[j+1]];var c=vertices[indices[j+2]];
                    float area=Mathf.Abs(Vector3.Cross(b-a,c-a).y);
                    if(area<=best)continue;
                    var point=(a+b+c)/3;
                    float ground=point.y-3.1f;
                    foreach(var floor in pipeline.Core.Floors)
                        if(floor.FloorIndex==level && floor.BottomY<point.y-.4f)
                        {ground=floor.BottomY;break;}
                    var direction=Vector3.ProjectOnPlane(entry.Mesh.bounds.center-point,Vector3.up);
                    if(direction.sqrMagnitude<.01f)direction=Vector3.forward;
                    heading=transform.eulerAngles.y+Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg;
                    point.y=Mathf.Lerp(ground,point.y,.46f);
                    eye=transform.TransformPoint(point);
                    best=area;
                }
            }
            return best>0;
        }
        internal static bool IsExteriorCutawayFloor(int floor, int level, bool hideWalls)
            => hideWalls && level >= 0 && floor == level;

        public void SetWallVisibility(int level,bool hideWalls,bool previewUpper=false)
        {visibleLevel=level;hideExterior=hideWalls;previewUpperFloor=previewUpper;assembler?.SetVisibility(editingStructure,level,hideWalls,previewUpperFloor);}
        public void SetStructureEditing(bool editing)
        {
            if(editingStructure==editing)return;
            roofRefresh?.Cancel();
            if(!editing)SetInteractiveCone(null,false);
            editingStructure=editing;
            RoomLightField.InvalidateStructure();
            fixtureCore=null;
            Collect();
            var surfaces=GetComponentsInChildren<RuntimeCutSurface>(true);
            if(editing)
                foreach(var surface in surfaces)
                    if(surface && surface.GetComponentInParent<HouseRoomConnectivity>(true)==this)surface.SetStructurePreview(true);
            SetPreviews(editing);
            if(!editing)
                foreach(var surface in surfaces)
                    if(surface && surface.GetComponentInParent<HouseRoomConnectivity>(true)==this)surface.SetStructurePreview(false);
            if(!editing)previewAssembler?.SetVisibility(true,-1,false);
            if(!editing)BuildFinishedHouse();
            assembler?.SetVisibility(editingStructure,visibleLevel,hideExterior,previewUpperFloor);
        }
        CoreOccupancyData fixtureCore;
        public void RefreshFixtureOccupancy(){if(editingStructure)Rebuild(true);}
        public void RefreshNow(){if(assembler==null && !editingStructure)BuildFinishedHouse();}
        void BuildFinishedHouse()
        {
            openingsChanged=false;finishesChanged=false;
            Rebuild();
            SyncRoomWaterAndDecks();
        }
        bool openingsChanged;
        bool finishesChanged;
        internal void FinishBindingsChanged()=>finishesChanged=true;
        internal void OpeningsChanged()=>openingsChanged=true;
        internal BuildingGeometryResult LightGeometry => editingStructure ? null : structure;
        void OnEnable(){if(Application.isPlaying)RoomLightField.Register(this);}
        void OnDisable()=>RoomLightField.Remove(this);
        void LateUpdate()
        {
            if(Application.isPlaying)RoomLightField.Tick();
            if(editingStructure)Rebuild();
            else if(!movingRoot && (assembler==null || openingsChanged || finishesChanged))BuildFinishedHouse();
            DrawSelectedRoof();
        }

        readonly Dictionary<HouseBlockView, WalkDryVolume> roomAir = new();
        readonly List<RuntimeCutSurface> roomDecks = new();

        void SyncRoomWaterAndDecks()
        {
            Collect();
            var live = new HashSet<HouseBlockView>();
            foreach (var room in rooms)
            {
                if (!room || room.openPavilion || room.GetComponentInParent<HouseRoomConnectivity>(true) != this) continue;
                live.Add(room);
                if (!roomAir.TryGetValue(room, out var air) || !air)
                {
                    var go = new GameObject("Room dry volume");
                    go.transform.SetParent(room.transform, false);
                    air = go.AddComponent<WalkDryVolume>();
                    roomAir[room] = air;
                }
                air.Footprint = room.AirFootprint;
                if(room.Definition && room.Definition.IsFrame)
                {
                    // Extrude the triangular cross section along the roof ridge.
                    air.transform.localPosition=new Vector3(0,room.wallBase,room.depth*.5f);
                    air.transform.localRotation=Quaternion.Euler(-90,0,0);
                    air.transform.localScale=new Vector3(room.width,room.depth,room.InteriorHeight);
                    continue;
                }
                air.transform.localPosition = Vector3.up * room.wallBase;
                air.transform.localRotation = Quaternion.identity;
                air.transform.localScale = new Vector3(room.width, room.InteriorHeight, room.depth);
            }
            foreach (var room in roomAir.Keys.ToArray())
                if (!room || !live.Contains(room))
                {
                    if (roomAir[room]) Destroy(roomAir[room].gameObject);
                    roomAir.Remove(room);
                }
            roomDecks.Clear();
            GetComponentsInChildren(true, roomDecks);
            foreach (var deck in roomDecks)
            {
                if (!deck || !deck.acceptsFloorInsets || deck.axis != CutAxis.Y ||
                    deck.GetComponentInParent<HouseRoomConnectivity>(true) != this) continue;
                bool changed = false;
                foreach (var previous in deck.houseCuts.Keys.ToArray())
                    if (!previous || !live.Contains(previous)) changed |= deck.houseCuts.Remove(previous);
                var bounds = deck.OriginalBounds;
                foreach (var room in live)
                {
                    var matrix = ToHouse(deck.transform).inverse * ToHouse(room.transform);
                    float bottom = room.wallBase, top = bottom + room.InteriorHeight;
                    float minFloorY = float.PositiveInfinity, maxY = float.NegativeInfinity;
                    float floorOffset = ToHouse(deck.transform).inverse.MultiplyVector(Vector3.up * FloorCeilingSolver.FloorTopOffset).y;
                    var points = new List<Vector2>(4);
                    foreach (var corner in room.DeckCutBoundary(wallThickness))
                    {
                        var low = matrix.MultiplyPoint3x4(new Vector3(corner.x,bottom,corner.y));
                        var high = matrix.MultiplyPoint3x4(new Vector3(corner.x,top,corner.y));
                        minFloorY = Mathf.Min(minFloorY, low.y + floorOffset); maxY = Mathf.Max(maxY, low.y, high.y);
                        points.Add(new Vector2(low.x,low.z));
                    }
                    // A deck below the walkable floor does not enter the room, even if
                    // its slab overlaps the lower wall or the room's floor slab.
                    if (maxY <= bounds.min.y || minFloorY > bounds.max.y + Mathf.Abs(floorOffset)*.02f)
                    { changed |= deck.houseCuts.Remove(room); continue; }
                    var path = RuntimeCutSurface.Path(points);
                    if (Clipper.Area(path) < 0) path.Reverse();
                    if (!deck.houseCuts.TryGetValue(room,out var old) || !old.SequenceEqual(path))
                    { deck.houseCuts[room] = path; changed = true; }
                }
                if (changed) deck.Rebuild();
            }
        }

        internal void QueueSelectedRoof(string blockId, Material material, Camera camera)
        {
            selectedRoofIds.Add(blockId + "/roof");
            selectedRoofMaterial = material;
            selectedRoofCamera = camera;
        }

        void DrawSelectedRoof()
        {
            if (editingStructure && selectedRoofMaterial && selectedRoofCamera && previewAssembler != null)
            {
                foreach (var id in selectedRoofIds)
                {
                    if (!roofGeometry.TryGetValue(id, out var roof)) continue;
                    var matrix = previewAssembler.RoofPreviewMatrix(id);
                    Graphics.DrawMesh(roof.Mesh, matrix, selectedRoofMaterial,
                        gameObject.layer, selectedRoofCamera, 0, null, UnityEngine.Rendering.ShadowCastingMode.Off, false,
                        null, UnityEngine.Rendering.LightProbeUsage.Off);
                }
            }
            selectedRoofIds.Clear();
        }

        void CacheRoofGeometry(IReadOnlyList<BuildingPartResult> parts)
        {
            var matrix = Matrix4x4.identity;
            removedRoofs.Clear();
            removedRoofs.AddRange(roofGeometry.Keys);
            foreach (var part in parts)
            {
                if (roofGeometry.TryGetValue(part.PartId, out var cached) &&
                    ReferenceEquals(cached.Source, part) && roofGeometryMatrix.Equals(matrix))
                {
                    removedRoofs.Remove(part.PartId);
                    continue;
                }
                var surfaces = new List<PlanarSurface>();
                foreach (var surface in part.Surfaces)
                    if (surface.IsRoofAssembly && !surface.Region.IsEmpty) surfaces.Add(surface);
                if (surfaces.Count == 0) continue;
                var mesh = PlanarSurfaceMeshBuilder.Build(surfaces, matrix, "Roof geometry " + part.PartId);
                cached?.Release();
                roofGeometry[part.PartId] = new RoofGeometry { Source = part, Mesh = mesh };
                removedRoofs.Remove(part.PartId);
            }
            foreach (var id in removedRoofs)
            {
                roofGeometry[id].Release();
                roofGeometry.Remove(id);
            }
            roofGeometryMatrix = matrix;
        }

        void ReleaseRoofGeometry()
        {
            foreach (var roof in roofGeometry.Values) roof.Release();
            roofGeometry.Clear();
        }
        void Collect()
        {
            rooms.Clear();GetComponentsInChildren(true,rooms);openings.Clear();GetComponentsInChildren(true,openings);
            rooms.RemoveAll(room=>OwnsGeneratedObject(room.gameObject));openings.RemoveAll(opening=>OwnsGeneratedObject(opening.gameObject));
        }
        List<BuildingInstance> CaptureInstances(bool showCoreSurfaces)
        {
            Collect();
            SetPreviews(showCoreSurfaces);
            var instances=new List<BuildingInstance>();floorMaterials.Clear();partMaterials.Clear();partGenerators.Clear();
            foreach(var room in rooms)instances.Add(CaptureInstance(room));
            return instances;
        }

        // Compose descendant transforms without a round trip through world coordinates.
        internal Matrix4x4 ToHouse(Transform child)
        {
            var matrix=Matrix4x4.identity;
            for(var t=child;t!=transform;t=t.parent)
                matrix=Matrix4x4.TRS(t.localPosition,t.localRotation,t.localScale)*matrix;
            return matrix;
        }

        BuildingInstance CaptureInstance(HouseBlockView room)
        {
            var node=room.GetComponentInParent<NodeView>();
            string id=node&&!string.IsNullOrEmpty(node.Id)?node.Id:room.GetInstanceID().ToString();
            var instance=new BuildingInstance{Id=id,LocalToWorld=ToHouse(room.transform)};
            if(!room.openPavilion && !(room.Definition && room.Definition.IsFrame))instance.CoreVolumes=new[]{new CoreVolumeParameters{Footprint=room.Footprint,FloorIndex=room.floorIndex,Center=Vector3.up*(room.wallBase+room.wallHeight*.5f),Size=new Vector3(room.width,room.wallHeight,room.depth)}};
            partMaterials["wall:"+id]=room.Finish(HouseBlockNode.WallSlot,room.wallMaterial);
            partMaterials["interiorWall:"+id]=room.Finish(HouseBlockNode.InteriorWallSlot,partMaterials["wall:"+id]);
            partMaterials["interiorWall:"+id+"/roof"]=partMaterials["interiorWall:"+id];
            partMaterials["wall:"+id+"/roof"]=partMaterials["wall:"+id];
            partMaterials["floor:"+id]=room.Finish(HouseBlockNode.FloorSlot,room.timberMaterial);
            partMaterials["ceiling:"+id]=room.Finish(HouseBlockNode.CeilingSlot,room.wallMaterial);
            partMaterials["ceilingExterior:"+id]=room.flatRoof ? room.Finish(HouseBlockNode.RoofSlot,room.wallMaterial) : partMaterials["ceiling:"+id];
            partMaterials["ceiling:"+id+"/roof"]=partMaterials["ceiling:"+id];
            if(room.RoofShape!=BuildingPartKind.FlatRoof)
            {
                var kind=room.RoofShape;
                var option=room.SelectedRoofMaterial;
                partMaterials["timber:"+id+"/roof"]=room.timberMaterial;
                if(room.openPavilion)partMaterials["post:"+id+"/roof"]=room.Finish("post",room.timberMaterial);
                instance.Parts=room.Definition && room.Definition.IsFrame ? room.FrameParts(room.MaterialState) : new[]{room.RoofParameters()};
                if(kind==BuildingPartKind.ConeRoof&&!coneThatchMaterial)
                    coneThatchMaterial=Resources.Load<Material>("PearlTide/Materials/ConeThatchRoof");
                var selected=room.Finish(HouseBlockNode.RoofSlot,option?.material);
                if(option!=null&&!string.IsNullOrEmpty(option.generatorId))partGenerators[id+"/roof"]=option.generatorId;
                partMaterials["roof:"+id+"/roof"]=selected?selected:kind==BuildingPartKind.Balcony?room.timberMaterial:kind==BuildingPartKind.ConeRoof&&coneThatchMaterial?coneThatchMaterial:room.roofMaterial;

                if(room.Definition)
                    foreach(var slot in room.Definition.surfaceSlots)
                    {
                        if(slot==null || string.IsNullOrEmpty(slot.id) || slot.id==HouseBlockNode.RoofSlot)continue;
                        var finish=slot.Resolve(room.MaterialState?.MaterialId(slot.id));
                        if(finish!=null && finish.material)partMaterials[slot.id+":"+id+"/roof"]=room.Finish(slot.id,finish.material);
                    }
            }
            foreach(var part in instance.Parts)
            {
                if(part.Kind==BuildingPartKind.TaperedRoom)
                {
                    int section=part.FloorIndex-room.floorIndex;
                    partMaterials["interiorWall:"+id+"/"+part.Id]=room.Finish(HouseBlockNode.InteriorWallSlot,room.wallMaterial,section);
                    partMaterials["wall:"+id+"/"+part.Id]=partMaterials["wall:"+id];
                    partMaterials["ceiling:"+id+"/"+part.Id]=room.Finish(HouseBlockNode.CeilingSlot,room.wallMaterial,section);
                    partMaterials["floor:"+id+"/"+part.Id]=room.Finish(HouseBlockNode.FloorSlot,room.timberMaterial,section);
                    if(section>0)partMaterials["ceilingBelow:"+id+"/"+part.Id]=
                        room.Finish(HouseBlockNode.CeilingSlot,room.wallMaterial,section-1);
                    if(!floorMaterials.ContainsKey(part.FloorIndex))floorMaterials.Add(part.FloorIndex,room);
                }
                if(part.Kind==BuildingPartKind.GableCover && part.Id!="roof")
                {
                    partMaterials["roof:"+id+"/"+part.Id]=partMaterials["roof:"+id+"/roof"];
                    partMaterials["timber:"+id+"/"+part.Id]=room.timberMaterial;
                    if(partGenerators.TryGetValue(id+"/roof",out var generator))partGenerators[id+"/"+part.Id]=generator;
                }
            }
            if(!room.openPavilion && !floorMaterials.ContainsKey(room.floorIndex))floorMaterials.Add(room.floorIndex,room);
            return instance;
        }

        readonly List<MeshFilter> loadingRoofs=new();

        internal void ShowLoadingBlock(HouseBlockView room)
        {
            room.ShowCoreSurfaces(this,true);
            var instance=CaptureInstance(room);
            if(instance.Parts.Length==0)return;
            var matrix=instance.LocalToWorld.inverse;
            foreach(var part in InstanceResolver.Resolve(new[]{instance}).Parts)
            {
                if(part.Kind==BuildingPartKind.TaperedRoom)continue;
                var shell=BuildingPartSolver.Preview(part,Mathf.Max(.001f,wallThickness));
                foreach(var group in shell.Surfaces.GroupBy(surface=>surface.MaterialId))
                {
                    var go=new GameObject("Loading roof");
                    go.transform.SetParent(room.transform,false);
                    var filter=go.AddComponent<MeshFilter>();
                    loadingRoofs.Add(filter);
                    filter.sharedMesh=PlanarSurfaceMeshBuilder.Build(group.ToList(),matrix,part.Id);
                    go.AddComponent<MeshRenderer>().sharedMaterial=MaterialFor(group.Key,part.FloorIndex);
                }
            }
        }

        void ReleaseLoadingRoofs()
        {
            foreach(var filter in loadingRoofs)
            {
                if(!filter)continue;
                filter.gameObject.SetActive(false);
                MeshBuilder.Release(filter.sharedMesh);
                MeshBuilder.Release(filter.gameObject);
            }
            loadingRoofs.Clear();
        }

        internal async Awaitable BuildInitialViewAsync()
        {
            // The loader leaves this behaviour disabled until its first meshes are published.
            var token=destroyCancellationToken;
            var instances=CaptureInstances(true);
            CaptureOpenings(out var cuts,out var floorCuts);
            var thickness=Mathf.Max(.001f,wallThickness);
            var matrix=Matrix4x4.identity;
            var generators=new Dictionary<string,string>(partGenerators);
            appliedGenerators=generators;
            var geometry=await PearlTide.Simulation.PlayerWork.Run(()=>
            {
                var structure=pipeline.Update(instances,cuts,thickness,floorCuts);
                return (structure,decorated:surfaceMaterials.Apply(structure,generators,pipeline.Resolved.Parts,pipeline.Core));
            },token);
            token.ThrowIfCancellationRequested();
            CacheRoofGeometry(geometry.structure.Parts);
            SetStructure(geometry.structure);
            var meshes=await meshBuilder.BuildInitialAsync(geometry.decorated,matrix,token);
            assembler=new MeshAssembler(transform);
            assembler.FinishOwner=finishOwner;
            assembler.CladdingCore=pipeline.Core;
            await assembler.ApplyInitialAsync(meshes,MaterialFor,ObjectFor,token);
            ReleaseLoadingRoofs();
            SetPreviews(false);
            assembler.SetVisibility(false,visibleLevel,hideExterior,previewUpperFloor);
            SyncRoomWaterAndDecks();
        }

        // During a whole-house move, the assembled local geometry travels with the root.
        bool movingRoot;
        internal bool RigidMovePreview
        {
            get => movingRoot;
            set => movingRoot=value;
        }
        void Rebuild(bool fixtureCheck=false)
        {
            if (RigidMovePreview) return;
            var instances=CaptureInstances(editingStructure);
            if(editingStructure)
            {
                if(fixtureCheck)
                {
                    var resolved=InstanceResolver.Resolve(instances);
                    fixtureCore=CoreSolver.Solve(resolved.CoreVolumes,Mathf.Max(.001f,wallThickness),
                        resolved.Parts.Where(p=>p.Kind==BuildingPartKind.TaperedRoom).ToArray(),
                        resolved.Parts.Where(p=>p.IsRoomRoof).ToArray());
                    return;
                }
                // During a cone-height drag the existing preview can be stretched
                // around its eaves; avoid even regrouping the thousands of straw surfaces.
                if(interactiveConeId!=null&&roofPreviews.Complete&&previewAssembler!=null&&previewThickness==Mathf.Max(.001f,wallThickness)&&previewParts.TryGetValue(interactiveConeId,out var previous))
                {
                    foreach(var instance in instances)
                    {
                        if(instance.Id+"/roof"!=interactiveConeId)continue;
                        var current=InstanceResolver.Resolve(new[]{instance}).Parts;
                        if(current.Count==1&&current[0].Ceiling!=CeilingSurface.Vault&&current[0].SameExceptConeDimensions(previous)&&previous.RidgeHeight>.0001f)
                        {
                            previewAssembler.SetConePreviewScale(interactiveConeId,current[0].Center,current[0].RidgeHeight/previous.RidgeHeight,current[0].ConeRadiusScale/previous.ConeRadiusScale);
                            return;
                        }
                        break;
                    }
                }
                BuildRoofPreviews(instances);
                return;
            }
            CaptureOpenings(out var cuts,out var floorCuts);
            var geometry=pipeline.Update(instances,cuts,Mathf.Max(.001f,wallThickness),floorCuts);
            var lastOwner=finishOwner;
            SetStructure(geometry);
            CacheRoofGeometry(geometry.Parts);
            roofRefresh?.Cancel();
            bool changingRoof=assembler!=null && (appliedGenerators.Count!=partGenerators.Count ||
                partGenerators.Any(pair=>!appliedGenerators.TryGetValue(pair.Key,out var value)||value!=pair.Value));
            if(changingRoof && lastOwner==finishOwner)
            {
                var cached=FinishPreviewCache.Take<PreparedHouse>(finishOwner,RoofKey(partGenerators));
                if(cached!=null)
                {
                    if(roofRefresh==null)SaveRoof(meshBuilder,surfaceMaterials,RoofKey(appliedGenerators),false);
                    else meshBuilder.Dispose();
                    meshBuilder=cached.Builder;
                    surfaceMaterials=cached.Materials;
                    changingRoof=false;
                }
            }
            var meshes=meshBuilder.Build(changingRoof?geometry:surfaceMaterials.Apply(geometry,partGenerators,pipeline.Resolved.Parts,pipeline.Core),Matrix4x4.identity);
            if(!changingRoof)appliedGenerators=new Dictionary<string,string>(partGenerators);
            if(assembler==null)assembler=new MeshAssembler(transform);
            assembler.FinishOwner=finishOwner;
            assembler.CladdingCore=pipeline.Core;
            assembler.Apply(meshes,MaterialFor,ObjectFor);
            if(loadingRoofs.Count!=0)ReleaseLoadingRoofs();
            assembler.SetVisibility(false,visibleLevel,hideExterior,previewUpperFloor);
            if(changingRoof)RefreshRoofAsync(geometry);
        }
        async void RefreshRoofAsync(BuildingGeometryResult geometry)
        {
            var request=roofRefresh=new System.Threading.CancellationTokenSource();
            var token=request.Token;
            var next=new MeshBuilder();
            var finishes=new SurfaceMaterialPipeline();
            var selection=new Dictionary<string,string>(partGenerators);
            var inputs=pipeline.Resolved.Parts.ToArray();
            var core=pipeline.Core;
            try
            {
                await Awaitable.NextFrameAsync(token);
                var decorated=await PearlTide.Simulation.PlayerWork.Run(()=>finishes.Apply(geometry,selection,inputs,core),token);
                token.ThrowIfCancellationRequested();
                var result=await next.BuildInitialAsync(decorated,Matrix4x4.identity,token);
                token.ThrowIfCancellationRequested();
                if(!this || editingStructure || roofRefresh!=request)return;
                assembler.Apply(result,MaterialFor,ObjectFor);
                assembler.SetVisibility(false,visibleLevel,hideExterior,previewUpperFloor);
                meshBuilder.Dispose();
                meshBuilder=next;
                next=null;
                appliedGenerators=selection;
                surfaceMaterials=finishes;
            }
            catch(System.OperationCanceledException) when(token.IsCancellationRequested){}
            catch(System.Exception error){Debug.LogException(error);}
            finally
            {
                next?.Dispose();
                if(roofRefresh==request)roofRefresh=null;
                request.Dispose();
            }
        }
        void CaptureOpenings(out List<GeometryOpening> cuts,out List<GeometryOpening> floorCuts)
        {
            cuts=new List<GeometryOpening>();
            floorCuts=new List<GeometryOpening>();
            foreach(var source in openings)
            {
                if(!source||source.GetComponentInParent<HouseRoomConnectivity>(true)!=this||!source.volume||!source.isActiveAndEnabled||!source.gameObject.activeInHierarchy)continue;
                var box=source.volume;
                if(source.floorOpening)
                {
                    floorCuts.Add(new GeometryOpening{Profile=source.Profile,StairFloor=source.GetComponentInParent<BezierStairView>()?.FloorIndex,Id=source.GetInstanceID().ToString(),LocalToWorld=ToHouse(box.transform),Center=box.center,Size=box.size});
                    continue;
                }
                if(Mathf.Abs(Vector3.Dot(box.transform.forward,Vector3.up))>.5f)continue;
                if(source.TryGetComponent<BezierWindow>(out var window))
                {
                    var bands=window.Bands;
                    for(int j=0;j<bands.Length;j++)
                        cuts.Add(new GeometryOpening{Id=source.GetInstanceID()+"/"+j,WindowBand=bands[j],HasSill=j==0,HasLintel=j==bands.Length-1,
                            LocalToWorld=ToHouse(box.transform),Center=box.center,Size=box.size});
                    continue;
                }
                cuts.Add(new GeometryOpening{Id=source.GetInstanceID().ToString(),LocalToWorld=ToHouse(box.transform),Center=box.center,Size=box.size});
            }
        }
        IReadOnlyList<BuildingInstance> previewRooms;
        CoreOccupancyData pavilionCuts;
        void BuildRoofPreviews(List<BuildingInstance> instances)
        {
            var resolved=InstanceResolver.Resolve(instances);
            var results=new List<BuildingPartResult>();var alive=new HashSet<string>();
            BuildingPart scaledPart=null,originalPart=null;
            float thickness=Mathf.Max(.001f,wallThickness);
            bool cutsChanged=false;
            if(resolved.Parts.Any(p=>p.SupportHeight>0))
            {
                // Only enclosed neighbours can cut a canopy. Moving a pavilion
                // reuses this occupancy and never hollows out the neighbouring room.
                var enclosed=instances.Where(i=>!i.Parts.Any(p=>p.SupportHeight>0)).ToArray();
                if(previewThickness!=thickness || !BuildingGeometryPipeline.SameInstances(previewRooms,enclosed))
                {
                    previewRooms=BuildingGeometryPipeline.Snapshot(enclosed);
                    pavilionCuts=CoreSolver.Solve(resolved.CoreVolumes,thickness,
                        resolved.Parts.Where(p=>p.Kind==BuildingPartKind.TaperedRoom).ToArray(),
                        resolved.Parts.Where(p=>p.IsRoomRoof).ToArray());
                    cutsChanged=true;
                }
            }
            else {previewRooms=null;pavilionCuts=null;}
            foreach(var part in resolved.Parts)
            {
                if(part.Kind==BuildingPartKind.TaperedRoom)continue;
                alive.Add(part.Id);
                if(part.Ceiling!=CeilingSurface.Vault&&part.Id==interactiveConeId&&part.Kind==BuildingPartKind.ConeRoof&&previewThickness==thickness&&previewParts.TryGetValue(part.Id,out var original)&&part.SameExceptConeDimensions(original)&&original.RidgeHeight>.0001f&&previewResults.TryGetValue(part.Id,out var cached))
                {scaledPart=part;originalPart=original;results.Add(cached);continue;}
                if(previewThickness!=thickness||!previewParts.TryGetValue(part.Id,out var previous)||!part.SameParameters(previous)
                    || (part.SupportHeight>0 && cutsChanged))
                {
                    previewParts[part.Id]=part;
                    previewResults[part.Id]=part.SupportHeight>0 ? BuildingPartSolver.Solve(part,pavilionCuts) : BuildingPartSolver.Preview(part,thickness);
                }
                results.Add(previewResults[part.Id]);
            }
            var removed=new List<string>();foreach(var id in previewParts.Keys)if(!alive.Contains(id))removed.Add(id);
            foreach(var id in removed){previewParts.Remove(id);previewResults.Remove(id);}
            previewThickness=thickness;
            CacheRoofGeometry(results);
            for(int i=0;i<rooms.Count;i++)
                if(rooms[i].openPavilion)
                    rooms[i].SetPavilionPicker(previewResults[instances[i].Id+"/roof"],ToHouse(rooms[i].transform).inverse);
            if(previewAssembler==null)previewAssembler=new MeshAssembler(transform,false);
            var meshes=roofPreviews.Update(results,previewParts,partGenerators,Matrix4x4.identity,PreviewShell);
            previewAssembler.UpdatePreviewRoofs(meshes.Parts);
            previewAssembler.Apply(meshes,MaterialFor,ObjectFor);
            if(scaledPart!=null)previewAssembler.SetConePreviewScale(scaledPart.Id,scaledPart.Center,scaledPart.RidgeHeight/originalPart.RidgeHeight,scaledPart.ConeRadiusScale/originalPart.ConeRadiusScale);
            previewAssembler.SetVisibility(false,-1,false);
            previewAssembler.DisableColliders();
        }
        IReadOnlyList<BuildingMeshEntry> PreviewShell(BuildingPartResult source)
        {
            if(!roofGeometry.TryGetValue(source.PartId,out var roof))return System.Array.Empty<BuildingMeshEntry>();
            if(roof.Shell!=null)return roof.Shell;
            roof.Shell=new List<BuildingMeshEntry>();
            var groups=source.Surfaces.Where(s=>!s.Region.IsEmpty && (s.IsRoofAssembly || s.Kind==SurfaceKind.Ceiling || s.Kind==SurfaceKind.InteriorWall)).GroupBy(s=>s.GroupId).ToArray();
            foreach(var group in groups)
            {
                var surface=group.First();
                var mesh=groups.Length==1 ? roof.Mesh : PlanarSurfaceMeshBuilder.Build(group.ToList(),Matrix4x4.identity,group.Key);
                roof.Shell.Add(new BuildingMeshEntry{Id=group.Key,MaterialId=surface.MaterialId,
                    Kind=surface.Kind,FloorIndex=surface.FloorIndex,Mesh=mesh});
            }
            return roof.Shell;
        }

        Material MaterialFor(string id,int level)
        {
            if(partMaterials.TryGetValue(id,out var material))return material;
            int separator=id.IndexOf(':');
            if(separator>=0&&int.TryParse(id.Substring(separator+1),out var materialFloor))level=materialFloor;
            if(!floorMaterials.TryGetValue(level,out var room))floorMaterials.TryGetValue(level-1,out room);
            if(!room)return null;
            return id.StartsWith("timber:")&&room.timberMaterial?room.timberMaterial:room.wallMaterial;
        }
        GameObject ObjectFor(string id)
        {
            var definition=generatedObjectCatalog?generatedObjectCatalog.FindDefinition(id) as BuildingItemDefinition:null;
            return definition?definition.prefab:null;
        }
        readonly List<HouseVisualPart> previewWalls=new();
        internal IReadOnlyList<HouseVisualPart> PreviewWalls=>previewWalls;
        void SetPreviews(bool visible)
        {
            previewWalls.Clear();
            if(visible && rooms.Count>1)
            {
                GetComponentsInChildren(false,previewWalls);
                previewWalls.RemoveAll(p=>p.kind!=HouseVisualPartKind.Wall || !p.TryGetComponent<RuntimeCutSurface>(out _));
            }
            foreach(var room in rooms)room.ShowCoreSurfaces(this,visible);
        }
        // Placement uses the cached final boundaries, never the overlap between raw block boxes.
        internal bool SupportsWallArea(RuntimeCutSurface surface,Vector3 localMin,Vector3 localMax,bool outlineChecked=false,Vector3[] windowOffsets=null,Vector3 windowOrigin=default)
        {
            if (movingRoot) return true;
            var room=surface.GetComponentInParent<HouseBlockView>();
            bool frame=room && room.Definition && room.Definition.IsFrame;
            if(frame && surface.axis!=CutAxis.Z)return false;
            if(surface.HasWallOutline && !outlineChecked)
            {
                localMin.y=Mathf.Max(localMin.y,surface.OriginalBounds.min.y);
                var requested=(localMin+localMax)*.5f;var fitted=requested;
                if(!surface.FitWallOutline(localMin-requested,localMax-requested,ref fitted) ||
                    surface.transform.TransformVector(fitted-requested).sqrMagnitude>1e-7f)return false;
            }
            var core=editingStructure?fixtureCore:pipeline.Core;
            if(core==null)return true;
            var part=surface.GetComponent<HouseVisualPart>();if(!part||part.kind!=HouseVisualPartKind.Wall)return true;
            var matrix=ToHouse(surface.transform);
            var box=surface.GetComponent<BoxCollider>();
            float plate=room ? ToHouse(room.transform).MultiplyPoint3x4(Vector3.up*(room.wallBase+room.wallHeight)).y : float.PositiveInfinity;
            var origin=matrix.MultiplyPoint3x4(box.center);
            var outward=matrix.MultiplyVector(part.outwardNormal).normalized;
            var cache=surface.WallSupport;
            if(cache==null || cache.Core!=core || !cache.Matrix.Equals(matrix) || cache.Origin!=origin ||
                cache.Plate!=plate || cache.Level!=part.floorIndex || cache.Outward!=outward || cache.Frame!=frame ||
                cache.Shaped!=surface.HasWallOutline || cache.Axis!=surface.axis)
            {
                cache=new WallSupport(core,matrix,origin,outward,plate,frame,surface,part,room);
                surface.WallSupport=cache;
            }
            return windowOffsets==null ? cache.Fits(localMin,localMax) : cache.FitsContour(windowOrigin,windowOffsets);
        }

        // Occupancy is immutable between structural solves. Keep only boundaries on this wall's plane.
        internal sealed class WallSupport
        {
            internal readonly CoreOccupancyData Core;
            internal readonly Matrix4x4 Matrix;
            internal readonly Vector3 Origin,Outward;
            internal readonly float Plate;
            internal readonly int Level;
            internal readonly bool Frame,Shaped;
            internal readonly CutAxis Axis;
            readonly Vector3 tangent;
            readonly List<(float bottom,float top,List<Vector2> spans)> bands=new();
            readonly Paths64 buried=new();

            internal WallSupport(CoreOccupancyData core,Matrix4x4 matrix,Vector3 origin,Vector3 outward,float plate,
                bool frame,RuntimeCutSurface surface,HouseVisualPart part,HouseBlockView room)
            {
                Core=core;Matrix=matrix;Origin=origin;Outward=outward;Plate=plate;Level=part.floorIndex;
                Frame=frame;Shaped=surface.HasWallOutline;Axis=surface.axis;
                tangent=matrix.MultiplyVector(Axis==CutAxis.X?Vector3.forward:Vector3.right).normalized;
                var normal=Vector3.Cross(Vector3.up,tangent);
                if(frame || Shaped && room)
                {
                    var view=room.GetComponentInParent<NodeView>();
                    string id=view && !string.IsNullOrEmpty(view.Id)?view.Id:room.GetInstanceID().ToString();
                    float offset=core.WallThickness+.0001f;
                    if(frame)offset-=matrix.MultiplyVector(Vector3.forward).magnitude*.5f;
                    var plane=new PlaneData(origin+outward*offset,tangent,Vector3.up,outward);
                    buried.AddRange(core.Query.ForeignSection(plane,frame?id+"/section-"+(Level-room.floorIndex):null,Level));
                    buried.AddRange(core.Interiors.RoofSection(plane,null,id,Level));
                }
                foreach(var floor in core.Floors)
                {
                    if(floor.FloorIndex!=Level)continue;
                    var runs=new List<(float left,float right,float depth)>();
                    foreach(var loop in floor.InnerBoundaries)for(int i=0;i<loop.Vertices.Count;i++)
                    {
                        var a=loop.Vertices[i];var b=loop.Vertices[(i+1)%loop.Vertices.Count];
                        var start=new Vector3(a.x,origin.y,a.y)-origin;
                        var end=new Vector3(b.x,origin.y,b.y)-origin;
                        var d=end-start;
                        if(d.sqrMagnitude<.000001f || Mathf.Abs(Vector3.Dot(d.normalized,tangent))<.999f ||
                            Mathf.Abs(Vector3.Dot(start,normal))>core.WallThickness+.02f)continue;
                        float x=Vector3.Dot(start,tangent),y=Vector3.Dot(end,tangent);
                        runs.Add((Mathf.Min(x,y),Mathf.Max(x,y),Vector3.Dot(start,normal)));
                    }
                    // A straight run can still have vertices at snapped block boundaries.
                    // Treat touching spans as a single support for rectangular windows too.
                    runs.Sort((a,b)=>a.left.CompareTo(b.left));
                    for(int i=runs.Count-1;i>0;i--)
                    {
                        var left=runs[i-1];var right=runs[i];
                        if(right.left>left.right+.001f || Mathf.Abs(left.depth-right.depth)>.003f)continue;
                        runs[i-1]=(left.left,Mathf.Max(left.right,right.right),left.depth);
                        runs.RemoveAt(i);
                    }
                    var spans=runs.ConvertAll(run=>new Vector2(run.left,run.right));
                    bands.Add((floor.BottomY,floor.TopY,spans));
                }
            }
            Paths64 supportBelowPlate;
            internal bool FitsContour(Vector3 origin,Vector3[] offsets)
            {
                var path=new Path64();
                foreach(var offset in offsets)
                {
                    var p=Matrix.MultiplyPoint3x4(origin+offset)-Origin;
                    path.Add(GeometryMath.Point(new Vector2(Vector3.Dot(p,tangent),p.y)));
                }
                if(!Clipper.IsPositive(path))path.Reverse();
                var shape=new Paths64{path};
                if(Frame || Shaped)
                {
                    if(!Frame)
                    {
                        var bounds=Clipper.GetBounds(shape);
                        double plate=(Plate-Origin.y)*GeometryMath.Scale;
                        if(bounds.bottom>plate)
                        {
                            var upper=new Paths64{GeometryMath.Rectangle((float)(bounds.left/GeometryMath.Scale)-1,
                                (float)(bounds.right/GeometryMath.Scale)+1,Plate-Origin.y,(float)(bounds.bottom/GeometryMath.Scale)+1)};
                            var cap=Clipper.Intersect(shape,upper,FillRule.NonZero);
                            if(buried.Count>0 && Clipper.Intersect(cap,buried,FillRule.NonZero).Count>0)return false;
                            shape=Clipper.Difference(shape,upper,FillRule.NonZero);
                        }
                    }
                    else return buried.Count==0 || Clipper.Intersect(shape,buried,FillRule.NonZero).Count==0;
                }
                if(supportBelowPlate==null)
                {
                    var rectangles=new Paths64();
                    foreach(var band in bands)
                        foreach(var span in band.spans)
                            rectangles.Add(GeometryMath.Rectangle(span.x-.01f,span.y+.01f,
                                band.bottom-Origin.y-.02f,band.top-Origin.y+.02f));
                    supportBelowPlate=Clipper.Union(rectangles,FillRule.NonZero);
                }
                return Clipper.Difference(shape,supportBelowPlate,FillRule.NonZero).Count==0;
            }
            internal bool Fits(Vector3 min,Vector3 max)
            {
                var a=Matrix.MultiplyPoint3x4(min);var b=Matrix.MultiplyPoint3x4(max);
                float x=Vector3.Dot(a-Origin,tangent),y=Vector3.Dot(b-Origin,tangent);
                float left=Mathf.Min(x,y),right=Mathf.Max(x,y),bottom=a.y,top=b.y;
                if(Frame || Shaped && top>Plate+.0001f)
                {
                    float low=Frame?bottom:Mathf.Max(Plate+.0001f,bottom);
                    if(buried.Count>0)
                    {
                        var area=new Paths64{GeometryMath.Rectangle(left,right,low-Origin.y,top-Origin.y)};
                        if(Clipper.Intersect(area,buried,FillRule.NonZero).Count>0)return false;
                    }
                    if(Frame || bottom>=Plate-.0001f)return true;
                    top=Plate;
                }
                foreach(var band in bands)
                {
                    if(top<band.bottom-.02f || bottom>band.top+.0001f)continue;
                    bool supported=false;
                    foreach(var span in band.spans)
                        if(left>=span.x-.01f && right<=span.y+.01f){supported=true;break;}
                    if(!supported)return false;
                    if(top<=band.top+.02f)return true;
                }
                return false;
            }
        }
        internal HouseVisualPart FindPlacementWall(Vector3 point,Vector3 hitNormal)
        {
            HouseVisualPart best=null;float distance=float.PositiveInfinity;
            foreach(var room in rooms)foreach(var surface in room.GetComponentsInChildren<RuntimeCutSurface>(true))
            {
                var part=surface.GetComponent<HouseVisualPart>();if(!part||part.kind!=HouseVisualPartKind.Wall)continue;
                var box=surface.GetComponent<BoxCollider>();if(!box)continue;
                var normal=surface.transform.TransformDirection(part.outwardNormal).normalized;
                if(Mathf.Abs(Vector3.Dot(normal,hitNormal))<.9f)continue;
                var local=surface.transform.InverseTransformPoint(point);var low=box.center-box.size*.5f;var high=box.center+box.size*.5f;
                var near=new Vector3(Mathf.Clamp(local.x,low.x,high.x),Mathf.Clamp(local.y,low.y,high.y),Mathf.Clamp(local.z,low.z,high.z));
                float score=(surface.transform.TransformPoint(near)-point).sqrMagnitude;
                if(score<distance && score<=(wallThickness+.03f)*(wallThickness+.03f) && SupportsWallArea(surface,local,local)){distance=score;best=part;}
            }
            return best;
        }
        void OnDestroy(){FinishPreviewCache.Clear(finishOwner);roofRefresh?.Cancel();ReleaseLoadingRoofs();assembler?.Dispose();meshBuilder.Dispose();previewAssembler?.Dispose();roofPreviews.Dispose();ReleaseRoofGeometry();}
    }
}
