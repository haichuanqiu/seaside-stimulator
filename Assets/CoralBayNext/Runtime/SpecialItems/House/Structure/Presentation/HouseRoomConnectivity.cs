using System.Linq;
using System.Collections.Generic;
using Clipper2Lib;
using UnityEngine;
using CoralBayNext.Presentation.BuildingGeometry;
using CoralBayNext.Model.Buildings;
using GeometryOpening=CoralBayNext.Presentation.BuildingGeometry.Opening;

namespace CoralBayNext.Presentation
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
        readonly BuildingGeometryPipeline pipeline=new BuildingGeometryPipeline();
        readonly MeshBuilder meshBuilder=new MeshBuilder();
        readonly RoofPreviewQueue roofPreviews=new RoofPreviewQueue();
        readonly SurfaceMaterialPipeline surfaceMaterials=new SurfaceMaterialPipeline();
        readonly Dictionary<string,string> partGenerators=new Dictionary<string,string>();
        readonly Dictionary<string,BuildingPart> previewParts=new Dictionary<string,BuildingPart>();
        readonly Dictionary<string,BuildingPartResult> previewResults=new Dictionary<string,BuildingPartResult>();
        sealed class RoofGeometry
        {
            public BuildingPartResult Source;
            public Mesh Mesh;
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
        int visibleLevel=-1;
        bool hideExterior;
        public bool OwnsGeneratedObject(GameObject value)=>(assembler!=null&&assembler.Owns(value))||(previewAssembler!=null&&previewAssembler.Owns(value));
        public bool IsGeneratedWall(GameObject value)=>assembler!=null&&assembler.IsWall(value);
        public void SetInteractiveCone(string nodeId,bool active)
        {
            if(!active&&interactiveConeId!=null&&previewParts.TryGetValue(interactiveConeId,out var original))
                previewAssembler?.SetConePreviewHeight(interactiveConeId,original.Center,1f);
            interactiveConeId=active?nodeId+"/roof":null;
        }
        bool previewUpperFloor;
        internal static bool IsExteriorCutawayFloor(int floor, int level, bool hideWalls)
            => hideWalls && level >= 0 && floor == level;

        public void SetWallVisibility(int level,bool hideWalls,bool previewUpper=false)
        {visibleLevel=level;hideExterior=hideWalls;previewUpperFloor=previewUpper;assembler?.SetVisibility(editingStructure,level,hideWalls,previewUpperFloor);}
        public void SetStructureEditing(bool editing)
        {
            if(!editing)SetInteractiveCone(null,false);
            editingStructure=editing;
            fixtureCore=null;
            Collect();SetPreviews(editing);
            if(!editing)previewAssembler?.SetVisibility(true,-1,false);
            if(!editing)RefreshNow();
            assembler?.SetVisibility(editingStructure,visibleLevel,hideExterior,previewUpperFloor);
        }
        CoreOccupancyData fixtureCore;
        public void RefreshFixtureOccupancy()=>Rebuild(true);
        public void RefreshNow()=>Rebuild();
        void LateUpdate()
        {
            Rebuild();
            SyncRoomWaterAndDecks();
            DrawSelectedRoof();
        }

        readonly Dictionary<HouseBlockView, WalkDryVolume> roomAir = new();
        readonly List<RuntimeCutSurface> roomDecks = new();
        static readonly List<Vector2> airRectangle = new() { new(-.5f,-.5f), new(.5f,-.5f), new(.5f,.5f), new(-.5f,.5f) };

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
                    air.Footprint = new DryFootprint(airRectangle);
                    roomAir[room] = air;
                }
                air.transform.localPosition = Vector3.up * room.wallBase;
                air.transform.localRotation = Quaternion.identity;
                air.transform.localScale = new Vector3(room.width, room.wallHeight, room.depth);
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
                    var matrix = deck.transform.worldToLocalMatrix * room.transform.localToWorldMatrix;
                    float halfX = room.width * .5f, halfZ = room.depth * .5f;
                    float bottom = room.wallBase, top = bottom + room.wallHeight;
                    float minY = float.PositiveInfinity, maxY = float.NegativeInfinity;
                    var points = new List<Vector2>(4);
                    foreach (var corner in new[] { new Vector2(-halfX,-halfZ), new Vector2(halfX,-halfZ), new Vector2(halfX,halfZ), new Vector2(-halfX,halfZ) })
                    {
                        var low = matrix.MultiplyPoint3x4(new Vector3(corner.x,bottom,corner.y));
                        var high = matrix.MultiplyPoint3x4(new Vector3(corner.x,top,corner.y));
                        minY = Mathf.Min(minY, low.y, high.y); maxY = Mathf.Max(maxY, low.y, high.y);
                        points.Add(new Vector2(low.x,low.z));
                    }
                    if (maxY <= bounds.min.y || minY >= bounds.max.y)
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
            var matrix = transform.worldToLocalMatrix;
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
                    if (surface.Kind == SurfaceKind.Roof && !surface.Region.IsEmpty) surfaces.Add(surface);
                if (surfaces.Count == 0) continue;
                var mesh = PlanarSurfaceMeshBuilder.Build(surfaces, matrix, "Roof geometry " + part.PartId);
                if (cached != null) MeshBuilder.Release(cached.Mesh);
                roofGeometry[part.PartId] = new RoofGeometry { Source = part, Mesh = mesh };
                removedRoofs.Remove(part.PartId);
            }
            foreach (var id in removedRoofs)
            {
                MeshBuilder.Release(roofGeometry[id].Mesh);
                roofGeometry.Remove(id);
            }
            roofGeometryMatrix = matrix;
        }

        void ReleaseRoofGeometry()
        {
            foreach (var roof in roofGeometry.Values) MeshBuilder.Release(roof.Mesh);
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

        BuildingInstance CaptureInstance(HouseBlockView room)
        {
            var node=room.GetComponentInParent<NodeView>();
            string id=node&&!string.IsNullOrEmpty(node.Id)?node.Id:room.GetInstanceID().ToString();
            var instance=new BuildingInstance{Id=id,LocalToWorld=room.transform.localToWorldMatrix};
            if(!room.openPavilion)instance.CoreVolumes=new[]{new CoreVolumeParameters{FloorIndex=room.floorIndex,Center=Vector3.up*(room.wallBase+room.wallHeight*.5f),Size=new Vector3(room.width,room.wallHeight,room.depth)}};
            if(room.DefinitionId=="house-block-ridge"||room.DefinitionId=="house-block-cone"||room.DefinitionId=="house-block-balcony")
            {
                var kind=room.DefinitionId=="house-block-cone"?BuildingPartKind.ConeRoof:room.DefinitionId=="house-block-balcony"?BuildingPartKind.Balcony:BuildingPartKind.AdjustableRidgeRoof;
                var option=room.SelectedRoofMaterial;
                instance.Parts=new[]{new BuildingPartParameters{Id="roof",Kind=kind,FloorIndex=room.floorIndex,Center=Vector3.up*(room.wallBase+room.wallHeight),Length=kind==BuildingPartKind.Balcony?room.BalconyExtension:room.depth+room.sideEave*2,Width=room.width+room.sideEave*2,RidgeHeight=room.roofHeight*(kind==BuildingPartKind.ConeRoof?room.ConeHeightMultiplier:1f),WallLength=room.depth,WallWidth=room.width,RidgeFrontInset=room.RidgeFrontInset,RidgeBackInset=room.RidgeBackInset}};
                if(room.DefinitionId=="house-block-cone"&&!coneThatchMaterial)
                    coneThatchMaterial=Resources.Load<Material>("Materials/ConeThatchRoof");
                var selected=option!=null?option.material:null;
                if(option!=null&&!string.IsNullOrEmpty(option.generatorId))partGenerators[id+"/roof"]=option.generatorId;
                partMaterials["roof:"+id+"/roof"]=selected?selected:kind==BuildingPartKind.Balcony?room.timberMaterial:room.DefinitionId=="house-block-cone"&&coneThatchMaterial?coneThatchMaterial:room.roofMaterial;

                if(room.Definition)
                    foreach(var slot in room.Definition.surfaceSlots)
                    {
                        if(slot==null || string.IsNullOrEmpty(slot.id) || slot.id==HouseBlockNode.RoofSlot)continue;
                        var finish=slot.Resolve(room.MaterialState?.MaterialId(slot.id));
                        if(finish!=null && finish.material)partMaterials[slot.id+":"+id+"/roof"]=finish.material;
                    }
            }
            if(!floorMaterials.ContainsKey(room.floorIndex))floorMaterials.Add(room.floorIndex,room);
            return instance;
        }

        readonly List<MeshFilter> loadingRoofs=new();

        internal void ShowLoadingBlock(HouseBlockView room)
        {
            room.ShowCoreSurfaces(this,true);
            var instance=CaptureInstance(room);
            if(instance.Parts.Length==0)return;
            var matrix=room.transform.worldToLocalMatrix;
            foreach(var part in InstanceResolver.Resolve(new[]{instance}).Parts)
            {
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
            var matrix=transform.worldToLocalMatrix;
            var generators=new Dictionary<string,string>(partGenerators);
            var geometry=await System.Threading.Tasks.Task.Run(()=>
            {
                var structure=pipeline.Update(instances,cuts,thickness,floorCuts);
                return (structure,decorated:surfaceMaterials.Apply(structure,generators,pipeline.Resolved.Parts,pipeline.Core));
            },token);
            token.ThrowIfCancellationRequested();
            CacheRoofGeometry(geometry.structure.Parts);
            var meshes=await meshBuilder.BuildInitialAsync(geometry.decorated,matrix,token);
            assembler=new MeshAssembler(transform);
            await assembler.ApplyInitialAsync(meshes,MaterialFor,ObjectFor,token);
            ReleaseLoadingRoofs();
            SetPreviews(false);
            assembler.SetVisibility(false,visibleLevel,hideExterior,previewUpperFloor);
        }

        // During a whole-house move, the assembled local geometry travels with the root.
        bool movingRoot, pendingRigidRebuild;
        internal bool RigidMovePreview
        {
            get => movingRoot;
            set { movingRoot = value; pendingRigidRebuild = true; }
        }
        void Rebuild(bool fixtureCheck=false)
        {
            if (RigidMovePreview) return;
            pendingRigidRebuild = false;
            var instances=CaptureInstances(editingStructure);
            if(editingStructure)
            {
                if(fixtureCheck)
                {
                    fixtureCore=CoreSolver.Solve(InstanceResolver.Resolve(instances).CoreVolumes,Mathf.Max(.001f,wallThickness));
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
                        if(current.Count==1&&current[0].SameExceptHeight(previous)&&previous.RidgeHeight>.0001f)
                        {
                            previewAssembler.SetConePreviewHeight(interactiveConeId,current[0].Center,current[0].RidgeHeight/previous.RidgeHeight);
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
            CacheRoofGeometry(geometry.Parts);
            var meshes=meshBuilder.Build(surfaceMaterials.Apply(geometry,partGenerators,pipeline.Resolved.Parts,pipeline.Core),transform.worldToLocalMatrix);
            if(assembler==null)assembler=new MeshAssembler(transform);
            assembler.Apply(meshes,MaterialFor,ObjectFor);
            if(loadingRoofs.Count!=0)ReleaseLoadingRoofs();
            assembler.SetVisibility(false,visibleLevel,hideExterior,previewUpperFloor);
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
                    floorCuts.Add(new GeometryOpening{Id=source.GetInstanceID().ToString(),LocalToWorld=box.transform.localToWorldMatrix,Center=box.center,Size=box.size});
                    continue;
                }
                if(Mathf.Abs(Vector3.Dot(box.transform.forward,Vector3.up))>.5f)continue;
                cuts.Add(new GeometryOpening{Id=source.GetInstanceID().ToString(),LocalToWorld=box.transform.localToWorldMatrix,Center=box.center,Size=box.size});
            }
        }
        void BuildRoofPreviews(List<BuildingInstance> instances)
        {
            var resolved=InstanceResolver.Resolve(instances);
            var results=new List<BuildingPartResult>();var alive=new HashSet<string>();
            BuildingPart scaledPart=null,originalPart=null;
            float thickness=Mathf.Max(.001f,wallThickness);
            foreach(var part in resolved.Parts)
            {
                alive.Add(part.Id);
                if(part.Id==interactiveConeId&&part.Kind==BuildingPartKind.ConeRoof&&previewThickness==thickness&&previewParts.TryGetValue(part.Id,out var original)&&part.SameExceptHeight(original)&&original.RidgeHeight>.0001f&&previewResults.TryGetValue(part.Id,out var cached))
                {scaledPart=part;originalPart=original;results.Add(cached);continue;}
                if(previewThickness!=thickness||!previewParts.TryGetValue(part.Id,out var previous)||!part.SameParameters(previous))
                {previewParts[part.Id]=part;previewResults[part.Id]=BuildingPartSolver.Preview(part,thickness);}
                results.Add(previewResults[part.Id]);
            }
            var removed=new List<string>();foreach(var id in previewParts.Keys)if(!alive.Contains(id))removed.Add(id);
            foreach(var id in removed){previewParts.Remove(id);previewResults.Remove(id);}
            previewThickness=thickness;
            CacheRoofGeometry(results);
            if(previewAssembler==null)previewAssembler=new MeshAssembler(transform,false);
            var meshes=roofPreviews.Update(results,previewParts,partGenerators,transform.worldToLocalMatrix);
            previewAssembler.UpdatePreviewRoofs(meshes.Parts);
            previewAssembler.Apply(meshes,MaterialFor,ObjectFor);
            if(scaledPart!=null)previewAssembler.SetConePreviewHeight(scaledPart.Id,scaledPart.Center,scaledPart.RidgeHeight/originalPart.RidgeHeight);
            previewAssembler.SetVisibility(false,-1,false);
            previewAssembler.DisableColliders();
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
        void SetPreviews(bool visible)
        {
            foreach(var room in rooms)room.ShowCoreSurfaces(this,visible);
        }
        // Placement uses the cached final boundaries, never the overlap between raw block boxes.
        internal bool SupportsWallArea(RuntimeCutSurface surface,Vector3 localMin,Vector3 localMax)
        {
            if (movingRoot || pendingRigidRebuild) return true;
            var core=editingStructure?fixtureCore:pipeline.Core;
            if(core==null)return true;
            var part=surface.GetComponent<HouseVisualPart>();if(!part||part.kind!=HouseVisualPartKind.Wall)return true;
            var matrix=surface.transform.localToWorldMatrix;
            var box=surface.GetComponent<BoxCollider>();
            var localCenter=(localMin+localMax)*.5f;localCenter[(int)surface.axis]=box.center[(int)surface.axis];
            var center=matrix.MultiplyPoint3x4(localCenter);
            var tangent=matrix.MultiplyVector(surface.axis==CutAxis.X?Vector3.forward:Vector3.right).normalized;
            var normal=Vector3.Cross(Vector3.up,tangent);
            float length=matrix.MultiplyVector(surface.axis==CutAxis.X?Vector3.forward*(localMax.z-localMin.z):Vector3.right*(localMax.x-localMin.x)).magnitude;
            foreach(var floor in core.Floors)
            {
                if(floor.FloorIndex!=part.floorIndex)continue;
                // Doors may deliberately extend below the floor, but not above the storey.
                float bottom=matrix.MultiplyPoint3x4(localMin).y,top=matrix.MultiplyPoint3x4(localMax).y;
                if(top>floor.TopY+.02f||top<floor.BottomY||bottom>floor.TopY)continue;
                foreach(var loop in floor.InnerBoundaries)for(int i=0;i<loop.Vertices.Count;i++)
                {
                    var a=loop.Vertices[i];var b=loop.Vertices[(i+1)%loop.Vertices.Count];
                    var start=new Vector3(a.x,center.y,a.y);var end=new Vector3(b.x,center.y,b.y);var d=end-start;
                    if(d.sqrMagnitude<.000001f||Mathf.Abs(Vector3.Dot(d.normalized,tangent))<.999f)continue;
                    if(Mathf.Abs(Vector3.Dot(center-start,normal))>core.WallThickness+.02f)continue;
                    float t=Vector3.Dot(center-start,d.normalized);
                    if(t-length*.5f>=-.01f&&t+length*.5f<=d.magnitude+.01f)return true;
                }
            }
            return false;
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
                if(score<distance&&SupportsWallArea(surface,local,local)){distance=score;best=part;}
            }
            return best;
        }
        void OnDestroy(){ReleaseLoadingRoofs();assembler?.Dispose();meshBuilder.Dispose();previewAssembler?.Dispose();roofPreviews.Dispose();ReleaseRoofGeometry();}
    }
}
