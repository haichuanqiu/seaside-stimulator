using PearlTide.Simulation;
using System.Threading.Tasks;
using UnityEngine.Events;
using UnityEngine.Rendering;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using PearlTide.Model;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
namespace PearlTide.Presentation
{
    public sealed class IslandBuildingEditor : MonoBehaviour, IWalkConstruction, IIslandItemWriter, IBrushWorkspace
    {
        void PrepareCommit(BuildingDocument candidate)
        {
            if (!LocalEdit.AppliesTo(Session)) CurveEdgesFeature.Prepare(candidate);
            Shoals.ValidateCount(candidate);
            Gardens.Validate(candidate);
        }

        GardenPlacement gardens;
        GardenPlacement Gardens=>gardens??=new GardenPlacement(this);
        ShoalPlacement shoals;
        internal ShoalPlacement Shoals=>shoals??=new ShoalPlacement(this);
        internal readonly LocalViewEdit LocalEdit = new();
        readonly BuildAlignmentController AlignmentFeature = new();
        BuildAreaContextController _areaContextFeature;
        internal BuildAreaContextController AreaContextFeature => _areaContextFeature ??= new BuildAreaContextController(this);
        EdgeRefit edgeRefit;
        public List<BoardwalkNode> RefitEdgeAttachments(BuildingDocument doc, ISet<string> hosts, ISet<string> socketDrivenDecks=null)
            => edgeRefit.Apply(doc, hosts, socketDrivenDecks);

        internal BuildCurveEdgesController CurveEdgesFeature { get; private set; }
        BuildGalleryController _galleryFeature;
        internal BuildGalleryController GalleryFeature => _galleryFeature ??= new BuildGalleryController(WorkshopFeature);
        BuildHandbookController _handbookFeature;
        internal BuildHandbookController HandbookFeature => _handbookFeature ??= new BuildHandbookController(this);
        BuildItemShapesController _itemShapesFeature;
        internal BuildItemShapesController ItemShapesFeature => _itemShapesFeature ??= new BuildItemShapesController(this);
        BuildLandingController _landingFeature;
        internal BuildLandingController LandingFeature => _landingFeature ??= new BuildLandingController(this);
        bool UsesRoomGrid(string parent) =>
            frame != null && !FreeHand && Session?.Document.Find(parent) is HouseFloorNode floor &&
            floor.parentId == roomScope && floor.index == roomLevel;
        BuildObjectToolsController _objectToolsFeature;
        internal BuildObjectToolsController ObjectToolsFeature => _objectToolsFeature ??= new BuildObjectToolsController(this);
        readonly BuildOutlineController OutlineFeature = new();
        BuildPlacementPreviewController _placementPreviewFeature;
        internal BuildPlacementPreviewController PlacementPreviewFeature => _placementPreviewFeature ??= new BuildPlacementPreviewController(this);
        BuildRotationController _rotationFeature;
        internal BuildRotationController RotationFeature => _rotationFeature ??= new BuildRotationController(this);
        BuildToolsController _toolsFeature;
        internal BuildToolsController ToolsFeature => _toolsFeature ??= new BuildToolsController(this);
        BuildViewsController _viewsFeature;
        internal BuildViewsController ViewsFeature => _viewsFeature ??= new BuildViewsController(this);
        readonly VineBrushControls brushControls = new();
        Camera IBrushWorkspace.Camera => sceneCamera;
        BuildingSession IBrushWorkspace.Session => Session;
        LocalViewEdit IBrushWorkspace.LocalEdit => LocalEdit;
        string IBrushWorkspace.Selection => SelectedId;
        string IBrushWorkspace.Page => objectPageId;
        bool IBrushWorkspace.Editing => editing;
        string IBrushWorkspace.Message { set => status.text = value; }
        bool IBrushWorkspace.HandleHistoryShortcut(Keyboard keyboard, bool editingControls) =>
            HandleHistoryShortcut(keyboard, editingControls);
        void IBrushWorkspace.Execute(Action edit) => WorkshopFeature.Dispatch(edit);
        void IBrushWorkspace.ShowBrush(bool active, float radius, int strength) =>
            brushControls.Present(portUI, active, radius, strength);
        void IBrushWorkspace.SetBrushMode(bool active)
        {
            objectRevision = -1;
            if (active) { objectDetails = detailed = false; return; }
            signature = -1;
            hintUntil = 0;
            status.text = "";
            Refresh();
        }

        BuildVinesController _vinesFeature;
        internal BuildVinesController VinesFeature => _vinesFeature ??= new BuildVinesController(this);
        BuildWalkPlacementController _walkPlacementFeature;
        internal BuildWalkPlacementController WalkPlacementFeature => _walkPlacementFeature ??= new BuildWalkPlacementController(
            (attachment, background, item) => Save(attachment, viewsSynchronized: true, background: background, singleItem: item));
        BuildWorkshopController _workshopFeature;
        internal BuildWorkshopController WorkshopFeature => _workshopFeature ??= new BuildWorkshopController(this);
        BuildHammockController _hammockFeature;
        internal BuildHammockController HammockFeature => _hammockFeature ??= new BuildHammockController(this);
        BuildHangingChairController _hangingChairFeature;
        internal BuildHangingChairController HangingChairFeature => _hangingChairFeature ??= new BuildHangingChairController(this);
        BuildRailingPlacementController _railingPlacementFeature;
        internal BuildRailingPlacementController RailingPlacementFeature => _railingPlacementFeature ??= new BuildRailingPlacementController(this);
        BuildPassageController _passageFeature;
        internal BuildPassageController PassageFeature => _passageFeature ??= new BuildPassageController(this);
        public BuildingItemCatalog catalog;
        [SerializeField] IslandBuildingStateManager islandState;
        BuildingWorldData standaloneData;
        public BuildingWorldData WorldData => islandState ? islandState.WorldData :
            standaloneData ??= new BuildingWorldData(new[] {catalog}.Concat(Handlers.Select(h => h.DefinitionCatalog)), () => globalEconomy?.Economy?.PendingLayoutWrites ?? System.Threading.Tasks.Task.CompletedTask);
        public GlobalEconomyManager globalEconomy;
        public ItemChoiceCard itemChoicePrefab;
        [SerializeField] ItemChoiceCard catalogCardPrefab;
        internal ItemChoiceCard CatalogCard=>catalogCardPrefab ? catalogCardPrefab : itemChoicePrefab;
        public IEnumerable<BuildingDefinition> Presets => DefinitionCatalogs.SelectMany(c=>c.items).Where(d=>d).Distinct();
        IEnumerable<BuildingItemCatalog> DefinitionCatalogs => WorldData.Catalogs;
        public BuildingDefinition FindDefinition(string id)=>WorldData.Find(id);
        public string DisplayName(BuildingNode node) => WorldData.DisplayName(node);

        internal System.Func<string,bool> Permit;

        internal bool AllowsFinish(string id) => Permit?.Invoke("finish."+id) ?? true;
        public bool Available(BuildingDefinition definition) => definition && definition.IsAvailable && (Permit?.Invoke(definition.id) ?? true) &&
            (definition is not GardenDefinition seed || TransientLayout || Gardens.Stock?.Capacity(seed.stock)>0) &&
            (definition is not ShoalDefinition fish || TransientLayout || Shoals.Stock?.SchoolCapacity(fish.species)>0);
        public IEnumerable<BuildingDefinition> ReplacementsFor(BuildingDefinition source)=>
            DefinitionCatalogs.FirstOrDefault(c=>c.items.Contains(source))?.ReplacementDefinitions(source).Where(Available)
                ?? Enumerable.Empty<BuildingDefinition>();
        public ScrollRect inventoryScroll;
        public BuildingPropertiesUI ordinaryProperties;
        public void DuplicateSelection()=>Run(Duplicate);
        public void DeleteSelection()=>Run(Delete);
        public Camera sceneCamera;
        public Button close,inventoryOptionTemplate,save,reload,duplicate,delete,group,ungroup,undo,redo;
        public GameObject panel,inventoryPanel,propertiesPanel,categoriesPanel,selectionActions,replacePanel,hierarchyPanel;
        public IslandUINavigation navigation;
        public Button replaceToggle,hierarchyToggle,replacementOptionTemplate,rowTemplate;
        public Transform hierarchyContent;
        public InputField x,y,z,yaw,scale,nameField;
        public Text status,selection;
        public Text constructionBudget;
        public Image selectionIcon; public SelectionTransformHandles transformHandles;
        internal bool ShowBuildClock => IsEditing && (string.IsNullOrEmpty(SelectedId) || Session?.Document.Find(SelectedId) is AreaLayerNode);
        internal BuildingSession Session{get;private set;}
        public bool IsPlacing => placing;
        public Button FurnitureTool => furnitureTool;
        public Button DoorsTool => buildingTool;
        public Button PathsTool => boardwalkTool;
        public string CurrentIslandId => currentIslandId;
        public bool IsEditing=>editing;
        internal bool FreeCameraDrag(Vector2 pixel)
        {
            // Leave tool strokes, control points and selected handles to the editor.
            if(placing || HasActivePreview || !sceneCamera)return false;
            // A tap still selects a structure. Only a touch starting on a real editing
            // handle (or an active drawing tool) owns a drag.
            if(Editors.IsEditing)return !Editors.CapturesDrag(pixel);
            if(ItemShapesFeature.CapturesDrag(pixel))return false;
            if(transformHandles && transformHandles.HitHandle(pixel))return false;
            var ray=sceneCamera.ScreenPointToRay(pixel);
            bool hit=TryPlacementHit(ray,out var surface,ignoreWater:true);
            return !(hit && surface.collider.GetComponentInParent<NodeView>()) &&
                   !ViewsFeature.PickBorderPlant(ray,hit?surface.distance:2000f);
        }
        public bool HasActivePreview=>dragging||transformHandlesDragging||RotationFeature.Active;
        public BuildingDefinition HeldItemDefinition=>!editing?null:placing?catalog.FindDefinition(placingId):SelectedItemDefinition;
        internal BuildingStore Store{get;private set;}
        public event Action<string,BuildingDocument> LayoutSaved;
        public event Action LayoutRestored;
        internal BuildingDocument SavedLayout => savedDocument;
        BuildingDocument savedDocument;
        string currentIslandId;
        internal readonly BuildBudget Budget = new();
        bool committingConstruction;
        string selectedId;
        int selectionState;
        public string SelectedId
        {
            get => selectedId;
            internal set
            {
                if(selectedId==value)return;
                selectedId=value;
                selectionState=Session?.StateId ?? -1;
            }
        }
        public BuildingItemDefinition SelectedItemDefinition => Session?.Document.Find(SelectedId) is ItemNode item ? catalog.Find(item.itemId) : null;
        public Transform SelectedObject=>SelectedId!=null&&objects.TryGetValue(SelectedId,out var value)?value.transform:null;
        internal static bool KeepsOrbitAnchor(BuildingNode node) =>
            node is BoardwalkNode { IsRailing:false } or BezierStairNode || ArrivalDockDefinition.IsDock(node);

        public bool TryGetOrbitPivot(out Vector3 pivot)
        {
            pivot = default;
            if (!editing || placing || SelectedId == null) return false;
            if (Session?.Document.Find(SelectedId) is HouseFloorNode floor && TryFloorBounds(floor,out var floorBounds))
            {
                pivot = floorBounds.center;
                return true;
            }
            // Keep the orbit anchor at the work site, even when a long path's end is selected.
            var node=Session?.Document.Find(SelectedId);
            if (KeepsOrbitAnchor(node)) return false;
            if (node is BoardwalkNode &&
                GetComponent<BoardwalkBuildingHandler>()?.boardwalkEditor is BoardwalkPathEditor path &&
                path.TryGetSelectedPointPivot(SelectedId,out pivot)) return true;
            if (Session?.Document.Find(SelectedId) is GroupNode)
            {
                pivot = Session.Document.Center(SelectedId);
                return true;
            }
            var selected = SelectedObject;
            if (!selected) return false;
            if (TryGetHouseCenter(out pivot)) return true;
            pivot = AlignmentFeature.TryFootprint(selected.gameObject, out var bounds) ? bounds.center : selected.position;
            return true;
        }
        public PathAnchorResolver Anchors{get;internal set;}
        internal bool TryFloorBounds(HouseFloorNode floor, out Bounds bounds)
        {
            bounds = default;
            if (floor.index < 0 || !TryGetNodeObject(floor.parentId,out var house)) return false;
            bool found = false;
            foreach (var part in house.GetComponentsInChildren<HouseVisualPart>(true))
            {
                if (part.OwningFloorIndex != floor.index || part.kind == HouseVisualPartKind.Roof ||
                    !part.TryGetComponent<Renderer>(out var renderer) || !renderer.enabled ||
                    !renderer.gameObject.activeInHierarchy || renderer.bounds.size.sqrMagnitude < .0001f) continue;
                if (found) bounds.Encapsulate(renderer.bounds);
                else { bounds = renderer.bounds; found = true; }
            }
            if (!found && TryGetNodeObject(floor.id,out var floorRoot))
                found = AlignmentFeature.TryFootprint(floorRoot,out bounds);
            return found;
        }
        [NonSerialized] SpecialBuildingHandler[] handlers;
        SpecialBuildingHandler[] Handlers => handlers ??= GetComponents<SpecialBuildingHandler>();
        BuildingEditorFactory<SpecialBuildingHandler> editorFactory;
        internal BuildingEditorFactory<SpecialBuildingHandler> Editors => editorFactory ??= CreateEditorFactory();

        BuildingEditorFactory<SpecialBuildingHandler> CreateEditorFactory()
        {
            var factory = new BuildingEditorFactory<SpecialBuildingHandler>(Handlers,new BuildingItemViewFactory());
            var prefabs = new Dictionary<string,SpecialBuildingHandler>();
            foreach (var definition in Presets)
            {
                var prefab = definition.editorFactoryPrefab;
                if (!prefab) continue;
                if (prefab.NodeKind != definition.NodeKind)
                    throw new InvalidOperationException("工厂和物品的节点类型不匹配："+definition.id);
                if (prefabs.TryGetValue(prefab.NodeKind,out var existing))
                {
                    if (existing != prefab) throw new InvalidOperationException("同一节点类型配置了不同的工厂："+definition.NodeKind);
                    continue;
                }
                prefabs.Add(prefab.NodeKind,prefab);
                factory.Register(prefab.NodeKind,prefab.ContainerKind,() =>
                {
                    var handler = Instantiate(prefab,transform,false);
                    handler.ValidateConfiguration();
                    handler.Bind();
                    return handler;
                });
            }
            return factory;
        }
        internal SpecialBuildingHandler HandlerFor(BuildingNode node) => Editors.For(node?.Type);
        internal SpecialBuildingHandler HandlerFor(string definitionId) => Editors.For(FindDefinition(definitionId)?.NodeKind);
        // Scene policies cover cross-item interactions. Only consult prefab handlers for
        // the actual target and its ancestry, regardless of how many factories were visited.
        internal IEnumerable<SpecialBuildingHandler> InteractionHandlers(BuildingNode context, BuildingDefinition target = null)
        {
            var sceneHandlers = Handlers;
            foreach (var handler in sceneHandlers) yield return handler;

            HashSet<SpecialBuildingHandler> yielded = null;
            var targetHandler = target ? HandlerFor(target.id) : null;
            if (targetHandler && Array.IndexOf(sceneHandlers, targetHandler) < 0)
            {
                yielded = new HashSet<SpecialBuildingHandler> { targetHandler };
                yield return targetHandler;
            }
            for (var node = context; node != null; node = Session.Document.Find(node.parentId))
            {
                var handler = HandlerFor(node);
                if (!handler || Array.IndexOf(sceneHandlers, handler) >= 0) continue;
                yielded ??= new HashSet<SpecialBuildingHandler>();
                if (yielded.Add(handler)) yield return handler;
            }
        }

        internal void ApplyPose(BuildingDocument document,BuildingNode node,WorldPose pose){
            var handler=HandlerFor(node);if(handler==null||!handler.ApplyPose(document,node,pose))document.SetWorld(node.id,pose);}
        internal string NodeDefinitionId(BuildingNode node)=>node?.AssetId ?? "";
        bool CanAddChildren(BuildingNode node)=>node is GroupNode||(HandlerFor(node)?.CanAddChildren(node)??false);
        bool IsContainer(BuildingNode node)=>node is GroupNode||(HandlerFor(node)?.IsContainer(node)??false);
        bool CanOpenInventory(BuildingNode node)=>HandlerFor(node)?.CanOpenInventory(node)??true;
        public void RefreshSelection()=>Refresh();
        string SelectableNodeId(string id)
        {
            var node=Session?.Document.Find(id);
            if(node==null)return null;
            var area = AreaNode.Selection(Session.Document,node,areaIndoors ? null : activeAreaId);
            if (area != node) return area.id;
            foreach(var handler in InteractionHandlers(node))
            {
                var redirected=handler.RedirectSelection(node,Session.Document);
                if(redirected!=node.id)return redirected;
            }
            return node.id;
        }
        public void SelectNode(string id)
        {
            var target = SelectableNodeId(id);
            if (target == null) return;
            if (HandbookOpen && Session.Document.Find(target) is BoardwalkNode { IsRailing:true })
            {
                placing = false;
                HandbookFeature.ReturnToSelection(target);
            }
            SelectedId = target;
            if (Session.Document.Find(target) is HouseFloorNode floor)
            {
                // Refreshing a handbook page or restoring selection must never move the camera.
                // Navigation still holds the previous floor until Refresh runs.
                if (IsEditing && !placing && !HandbookOpen && floor.index >= 0 &&
                    GetComponent<HouseBuildingHandler>()?.houseNavigation?.ActiveFloorId != target &&
                    TryFloorBounds(floor,out var bounds) && sceneCamera &&
                    sceneCamera.TryGetComponent<IslandOrbitCamera>(out var orbit))
                    orbit.FrameFloor(bounds);
                if (placing)
                {
                    placementHouseScope=null;
                    placementParent = target;
                    HandbookFeature.FollowFloor(target);
                }
                else if (HandbookOpen && HandbookFeature.Scope != target)
                {
                    var page = HandbookFeature.CurrentPage();
                    HandbookFeature.RememberBook();
                    HandbookFeature.StartBook(target);
                    HandbookFeature.ReadPage(page);
                    return;
                }
            }
            Refresh();
        }
        internal BuildingNode PickCurvePath(Ray ray, out RaycastHit hit)
        {
            hit = default;
            if (Session == null || !TryPlacementHit(ray,out hit,ignoreWater:true)) return null;
            var view = hit.collider.GetComponentInParent<NodeView>();
            var node = view ? Session.Document.Find(view.Id) : null;
            return HandlerFor(node) is CurvePathBuildingHandler ? node : null;
        }

        internal string PathAt(Vector2 pointer) => PickCurvePath(sceneCamera.ScreenPointToRay(pointer),out _)?.id;
        internal readonly Dictionary<string,GameObject> objects=new Dictionary<string,GameObject>();
        internal readonly HashSet<string> hiddenForConstruction=new HashSet<string>();
        internal Transform content;internal bool placing,editing,saveBlocked,dragging,dragMoved;Plane dragPlane;Vector3 dragStart,dragHit,dragPreview;internal string dragId;
        GameObject groupHandle;Material handleMaterial;
        internal float catalogHeading;
        float? repeatedHeading;
        internal BuildingLayoutCommands.PlacementCopy placementCopy;
        internal string placingId,placementParent="",placementHouseScope;
        internal string PlacementParent => placementParent;
        void Start()
        {
            if(globalEconomy)globalEconomy.Changed+=OnEconomyChanged;
            close.onClick.AddListener(()=>Run(FinishEditing));
            categorySidebar = categoriesPanel.GetComponent<BuildCategorySidebar>(); categorySidebar.Bind(ShowInventoryCategory);
            ToolsFeature.BindBuildTools();
            HandbookFeature.BindHandbook();
            replaceToggle.onClick.AddListener(()=>{var selected=Session?.Document.Find(SelectedId);if(InteractionHandlers(selected).Any(h=>h.HandleSelectionAction()))return;hierarchyPanel.SetActive(false);if(CanAddChildren(selected)){HandbookFeature.OpenScopedBook(selected);}else if(selected is ItemNode){ToolsFeature.ShowReplacementCatalog();}});
            BindHierarchy();
            replacementOptionTemplate.gameObject.SetActive(false);
            inventoryOptionTemplate.gameObject.SetActive(false);BuildInventoryMenu();foreach(var handler in Handlers)handler.Bind();
            save.onClick.AddListener(()=>Run(Save));reload.onClick.AddListener(()=>Run(ToolsFeature.RequestReload));ordinaryProperties.Bind(this);
            group.onClick.AddListener(()=>Run(Group));ungroup.onClick.AddListener(()=>Run(Ungroup));undo.onClick.AddListener(()=>Run(()=>Session.Undo()));redo.onClick.AddListener(()=>Run(()=>Session.Redo()));
        }
        public async Awaitable LoadIslandAsync(ArrivalIslandDefinition definition,Transform root,BuildingDocument loadedDocument, Action<float> progress = null)
        {
            var ids=new HashSet<string>();foreach(var handler in Handlers)if(string.IsNullOrWhiteSpace(handler.DefinitionId)||catalog.Contains(handler.DefinitionId)||!ids.Add(handler.DefinitionId))throw new InvalidOperationException("特殊物品定义缺失或 ID 重复。");
            if(string.IsNullOrEmpty(definition.islandId)||definition.islandId.Any(c=>!char.IsLetterOrDigit(c)&&c!='-'&&c!='_'))throw new InvalidOperationException("岛屿 ID 无效。");
            var allDefinitions=DefinitionCatalogs.ToArray();foreach(var list in allDefinitions)list.Validate();
            var definitionIds=new HashSet<string>();foreach(var entry in allDefinitions.SelectMany(list=>list.items))if(!definitionIds.Add(entry.id))throw new InvalidOperationException("Duplicate ID across item catalogs: "+entry.id);
            foreach(var definitionEntry in allDefinitions.SelectMany(list=>list.items).Where(d=>d&&!(d is BuildingItemDefinition)))
            {
                if (!Editors.Registered(definitionEntry.NodeKind) || (!definitionEntry.editorFactoryPrefab && !Editors.For(definitionEntry.NodeKind).SupportsDefinition(definitionEntry.id))) throw new InvalidOperationException("未注册物品编辑器："+definitionEntry.id);
            }
            foreach(var handler in Handlers)handler.ValidateConfiguration();CloseIsland();Store=WorldData.Layouts.Open(definition.islandId);
            if(loadedDocument==null)throw new InvalidOperationException(GameText.Get("IslandBuildingEditor.LoadIslandAsync.message"));saveBlocked=false;
            loadedDocument=loadedDocument.Copy();
            currentIslandId=definition.islandId;ResetSavedLayout(loadedDocument);var holder=new GameObject("Placed Buildings");holder.transform.SetParent(root,false);content=holder.transform;Session=new BuildingSession(loadedDocument,DefinitionExists);
            Session.PreparingCommit += PrepareCommit;
            Session.ValidatePlacement += Shoals.ValidateSite;
            var islandWorld = root.GetComponentInParent<ArrivalIslandWorld>();
            Session.ValidatePlacement += node =>
            {
                if (!ArrivalDockDefinition.IsDock(node)) return;
                var dock = (ItemNode)node;
                var pose = dock.transform;
                if (Session.Document.Find(node.id) is ItemNode old && ArrivalDockDefinition.IsDock(old) &&
                    old.transform.position.Equals(pose.position) && old.transform.yaw == pose.yaw &&
                    old.transform.scale == pose.scale && old.dimensions == dock.dimensions && old.parentId == dock.parentId)
                    return;
                if (dock.dimensions != Vector3.one || !Mathf.Approximately(pose.scale, 1f))
                    throw new InvalidOperationException(GameText.Get("IslandBuildingEditor.LoadIslandAsync.message2"));
                if (FindDefinition(dock.itemId) is not ArrivalDockDefinition asset)
                    throw new InvalidOperationException("缺少接驳码头定义。");
                if (!asset.CheckSite(islandWorld, pose.position, pose.yaw, out var error))
                    throw new InvalidOperationException(error);
            };
            Mounts = new BuildingMounts(content,IslandController.Instance?.world.EnvironmentTransform,objects);
            Layout = new BuildingLayoutCommands(Session, Editors, Available, CreateAnchorResolver, content, FindDefinition);
            edgeRefit = new EdgeRefit(Session, Layout, CreateAnchorResolver, FindDefinition, DefinitionForNode);
            CurveEdgesFeature = new BuildCurveEdgesController(Session, Layout, DefinitionForNode, edgeRefit.Apply);
            savedState=Session.StateId;pendingReloadRevision=-1;
            await ViewsFeature.SynchronizeViewsAsync(true, progress);
            ResidentAttractionMap.ForIsland(root).Refresh();
            userCommitFrame = -1;
            Session.Changed+=ViewsFeature.Sync;
        }
        internal BuildingLayoutCommands Layout { get; private set; }
        internal BuildingMounts Mounts { get; private set; }

        internal bool DefinitionExists(string id) => WorldData.DefinitionExists(id);
        public void PlaceAt(Vector3 position) => PlaceSelectedAt(position, CatalogYaw(placementParent));
        public void PlaceAt(Vector3 position,float placementYaw) => PlaceSelectedAt(position,placementYaw);

        internal float CatalogYaw(string parent) => (repeatedHeading ?? Session.Document.PlacementHeading(parent) ?? 0f) + catalogHeading;
        float InitialYaw(string parent, Transform actor, Vector3 point) => actor
            ? Session.Document.PlacementHeading(parent) ?? FacingPlayer(actor,point)
            : CatalogYaw(parent);

        internal bool PlaceSelectedAt(Vector3 position,float placementYaw,Vector3? dimensions=null)
        {
            if(!placing)return false;
            var definition=catalog.FindDefinition(placingId);
            position.y=Layout.PlacementHeight(definition,placementParent,position);
            SelectedId = dinnerPlacing && placingId=="restaurant-table" ? WorkshopFeature.SupperGroup(position,placementYaw) : Layout.Place(definition, placementParent ?? "", position, placementYaw, pendingHammockEnds, dimensions, placementCopy, workshopForm);
            if(editing && landingStrength>0) queuedLandings.Add(SelectedId);
            placing=false;
            if (HandbookOpen && Session.Document.Find(SelectedId) is BoardwalkNode { IsRailing:true })
                SelectNode(SelectedId);
            else Refresh();
            var placed=Session.Document.Find(SelectedId);
            if(QuickMode && !HandbookOpen && !KeepsOrbitAnchor(placed) &&
                (placed is BoardwalkNode || placed is ItemNode basin && basin.Has<PoolPart>() || WorkshopFeature.IsSupper(placed)))
                WorkshopFeature.FrameWork();
            return editing && (HandlerFor(definition.id)?.BeginPlacedItemEdit(definition) ?? false);
        }
        internal WorkshopForm workshopForm;
        public void BeginPlacement(string id) => BeginPlacement(id,null);
        internal void BeginPlacement(string id,WorkshopForm form) => BeginPlacement(id,null,form);

        void BeginPlacement(string id,BuildingLayoutCommands.PlacementCopy template,WorkshopForm form=WorkshopForm.Default)
        {
            dinnerPlacing=false;
            bool handbookOpen = HandbookOpen;
            if (!PrepareCatalogPlacement(id, out var parent))
            {
                if(placing)
                {
                    placing=false;
                    placementDrag=PlacementDrag.None;
                    ClearSuspension();
                    Refresh();
                }
                return;
            }
            placementParent=parent;
            placingId=id;
            placing=true;
            placementHouseScope=(Session.Document.Find(placementParent) as HouseNode)?.id;
            if (handbookOpen)
            {
                SelectedId = Session.Document.Find(HandbookFeature.Scope)?.id;
            }
            if (!HoldingRailing)
            {
                railingMode = RailingPlacement.Single;
            }
            HandbookFeature.RememberPlacement(id);
            if ((bool)repeatPlacement)
            {
                repeatPlacement.SetIsOnWithoutNotify(repeatByItem.TryGetValue(id, out var value) && value);
                ToolsFeature.PaintOption(repeatPlacement, GameText.Get("IslandBuildingEditor.BeginPlacement"));
            }
            ClearSuspension();
            catalogHeading = 0f;
            placementCopy = template;
            workshopForm=form;
            repeatedHeading = template?.Heading;
            placementDrag = PlacementDrag.None;
            if (handbookOpen && HoldingRailing)
            {
                HighlightBookItem(id);
            }
            else
            {
                ToolsFeature.CloseInventoryPanels();
            }
            status.text=string.Empty;
            Refresh();
        }
        bool PrepareCatalogPlacement(string id, out string parent)
        {
            var selected = Session.Document.Find(HandbookOpen ? HandbookFeature.Scope : SelectedId);
            parent = selected is HouseFloorNode ? selected.id : AreaContextFeature.ActiveAreaLayer()?.id ?? (CanAddChildren(selected) ? selected.id : "");
            var definition = catalog.FindDefinition(id);
            if (!Available(definition) || !definition.CanPlaceFromHandbook)
            {
                status.text = GameText.Get("IslandBuildingEditor.PrepareCatalogPlacement");
                return false;
            }
            if(definition is ShoalDefinition fish && Shoals.Restriction(fish) is string reason)
            {
                status.text=reason;
                return false;
            }
            foreach (var handler in InteractionHandlers(selected,definition))
                if (!handler.PreparePlacement(id, selected, ref parent)) return false;
            return true;
        }

        internal void PickUpGalleryItem(GalleryEntry entry)
        {
            if(!editing || !portUI || !portUI.gallery.activeInHierarchy || GalleryFeature.IsReplacing)return;
            WorkshopFeature.Dispatch(()=>
            {
                WorkshopFeature.Select(entry,false);
                if(placing)placementDrag=PlacementDrag.CatalogCard;
            });
        }

        internal void PickUpCatalogItem(BuildingDefinition definition)
        {
            if (editing && inventoryPanel.activeInHierarchy && (!Editors.IsEditing || HandbookOpen))
            {
                BeginPlacement(definition.id);
                if (placing)
                {
                    placementDrag = PlacementDrag.CatalogCard;
                    ToolsFeature.PresentToolBar(Session.Document.Find(SelectedId));
                }
            }
        }

        public void CloseIsland(){ShoalSwimmer.Editing(false);Budget.Invalidate();VinesFeature.Clear();AlignmentFeature.ResetDrag();LandingFeature.ClearLandings();AreaContextFeature.ClearAreaContext();PlacementPreviewFeature.ClearSelectedOffsetGuide();HandbookFeature.ResetBookNavigation();ItemShapesFeature.ResetItemShape();GetComponent<BoardwalkBuildingHandler>()?.boardwalkEditor?.ClearHouseEndpoints();negativeSpaces.Clear();Editors.Release();ordinaryProperties.Present(this);CancelDrag();ClearSelectionHandles();ClearGroupHandle();placing=false;editing=false;if(navigation&&navigation.isActiveAndEnabled)navigation.Show(IslandUINavigation.Section.Browse);if(Session!=null){Session.Changed-=ViewsFeature.Sync;Session.PreparingCommit-=PrepareCommit;Session.ValidatePlacement-=Shoals.ValidateSite;}Mounts=null;CurveEdgesFeature=null;edgeRefit=null;Layout=null;Session=null;Store=null;savedDocument=null;currentIslandId=null;Anchors=null;SelectedId=null;content=null;objects.Clear();borderPlants.Clear();anchorCells.Clear();anchorOwnership.Clear();hiddenForConstruction.Clear();}
        internal void ClearSelectionHandles()
        {
            RotationFeature.EndHeldTurn(false);
            Handles.Cancel();
            if(transformHandles){transformHandles.Cancel();transformHandles.Refresh(null,null);}
            if (transformHandlesDragging) RefreshFloorOpening(transformHandlesId);
            if(transformHandlesDragging && lastDragPreview!=null)
            {
                if(Session!=null)ShowSocketMove(lastDragPreview,true,dragPathViews);
                ReleaseDragGeometry();
            }
            transformHandlesDragging=false;transformHandlesId=null;transformHandlesSnapshot=null;transformHandlesChanged=false;
        }
        public void OpenInventory()
        {
            if (!editing) return;
            if (!inventoryPanel.activeSelf) HandbookFeature.ToggleHandbook();
        }
        internal void FinishEditing()
        {
            foreach (var handler in InteractionHandlers(Session.Document.Find(SelectedId))) handler.CloseEditor();
            CancelDrag();
            ClearSelectionHandles();
            Save();
            SetEditing(false);
            NotifyLayoutRestored();
        }
        void NotifyLayoutRestored()
        {
            ResidentAttractionMap.ForIsland(content.parent).Refresh();
            LayoutRestored?.Invoke();
        }
        public void BeginEditing()
        {
            SetEditing(true);
            if (editing && toolBar) toolBar.gameObject.SetActive(true);
        }
        void SetEditing(bool value){if(Session==null)return;if (value) { foreach (var handler in InteractionHandlers(Session.Document.Find(SelectedId))) handler.CloseEditor(); } else Editors.Release();CancelDrag();editing=value;ShoalSwimmer.Editing(value);Budget.Invalidate();placing=false;if(!value){reference=null;roomScope=null;frame=null;AreaContextFeature.ClearAreaContext();ClearSelectionHandles();ClearGroupHandle();SelectedId=null;}if(!propertiesPanel && ordinaryProperties)ordinaryProperties.Present(this);inventoryPanel.SetActive(false);propertiesPanel.SetActive(false);replacePanel.SetActive(false);hierarchyPanel.SetActive(false);navigation.Show(value?IslandUINavigation.Section.Build:IslandUINavigation.Section.Browse);ApplyConstructionVisibility();if(value && options)HandbookFeature.SetBuildOptions(false);else {Refresh();UpdateConstructionBudget();}}
        internal void Run(Action action){try{if(Session==null)throw new InvalidOperationException(GameText.Get("IslandBuildingEditor.Run.message"));action();Refresh();}catch(Exception e){Debug.LogException(e,this);status.text=e.Message;}}
        // Callers hand off a detached document. Session owns a different copy.
        void ResetSavedLayout(BuildingDocument source)
        {
            source.IndexCommitted();
            savedDocument = source;
        }

        // A temporary editing session can use the normal tools without committing
        // exhibits to the island economy, construction queue or disk.
        internal bool TransientLayout { get; set; }

        public void Save() => Save(null);

        internal void Save(IslandSaveAttachment attachment, bool viewsSynchronized = false,
            bool background = false, ItemNode singleItem = null)
        {
            if (TransientLayout)
            {
                if (!viewsSynchronized) RefreshNegativeSpaces();
                savedState = Session.StateId;
                return;
            }
            if (saveBlocked) throw new InvalidOperationException(GameText.Get("IslandBuildingEditor.Save.message"));
            if (!globalEconomy || globalEconomy.Economy == null || savedDocument == null)
                throw new InvalidOperationException(GameText.Get("IslandBuildingEditor.Save.message2"));
            if (!viewsSynchronized) RefreshNegativeSpaces();

            Shoals.ValidateCount(Session.Document);
            var snapshot = singleItem == null ? Session.Document.Copy() : Session.Document;
            bool insert = singleItem != null && snapshot.Find(singleItem.id) != null;
            if (singleItem == null) Mounts.RecordHammockPoints(snapshot, WalkPlacementFeature.PlacementIds, savedDocument);
            else if (insert) singleItem = Mounts.CaptureSupports(singleItem);

            committingConstruction = true;
            try
            {
                globalEconomy.Settlement.Commit(globalEconomy.Economy,currentIslandId, savedDocument, snapshot, Store,
                    DateTime.UtcNow, attachment, background, singleItem, insert);
                if (singleItem == null) ResetSavedLayout(snapshot);
                else savedDocument.ApplySavedItem((ItemNode)singleItem.Copy(), insert);
                Session.ClearHistory();
                savedState = Session.StateId;
                pendingReloadRevision = -1;
            }
            finally { committingConstruction = false; }

            if (editing) ToolsFeature.RefreshToolControls(Session.Document.Find(SelectedId));

            ShoalSwimmer.LayoutChanged();
            LayoutSaved?.Invoke(currentIslandId, savedDocument);

            if (WalkPlacementFeature.PlacementIds == null) ApplyConstructionVisibility();
            else FinalizeWalkPlacement();
            Budget.Invalidate();
            UpdateConstructionBudget();
            int pending = globalEconomy.Economy.PendingCount(currentIslandId);
            status.text = pending > 0 ? GameText.Get("IslandBuildingEditor.Save") + pending + GameText.Get("IslandBuildingEditor.Save.2") : GameText.Get("IslandBuildingEditor.Save.3");
        }

        public BuildingDefinition DefinitionForNode(BuildingNode node) => WorldData.DefinitionForNode(node);
        public double FacilityIncomePerMinute(BuildingDocument document,Func<string,bool> isPending=null) =>
            WorldData.FacilityIncomePerMinute(document,isPending);

        public void Reload(){if(TransientLayout)return;globalEconomy?.Economy?.FlushLayoutWrites();if(!File.Exists(Store.Path))throw new InvalidOperationException(GameText.Get("IslandBuildingEditor.Reload.message"));negativeSpaces.Clear();var document=Store.Load();ResetSavedLayout(document);Session.Load(document);NotifyLayoutRestored();savedState=Session.StateId;SelectedId=null;status.text=GameText.Get("IslandBuildingEditor.Reload.message2");}
        void OnDestroy(){if (railingEdgeMaterial) Destroy(railingEdgeMaterial);ClearSuspension();PlacementPreviewFeature.ClearPlacementPreview();OutlineFeature.Dispose();if(globalEconomy)globalEconomy.Changed-=OnEconomyChanged;}
        int lastVisibilityRevision = -1;
        void OnEconomyChanged(){var revision=globalEconomy.Economy.FinancialRevision;if(revision==lastVisibilityRevision)return;lastVisibilityRevision=revision;if(WalkPlacementFeature.PlacementIds != null && committingConstruction)return;ApplyConstructionVisibility();UpdateConstructionBudget();}
        internal bool FreeConstruction => globalEconomy && globalEconomy.Settlement?.FreeConstruction==true;
        internal void UpdateConstructionBudget()
        {
            if(!constructionBudget||!editing||Session==null||savedDocument==null||committingConstruction)return;
            var economy=globalEconomy?globalEconomy.Economy:null;
            if(economy==null){constructionBudget.text=GameText.Get("IslandBuildingEditor.UpdateConstructionBudget");constructionBudget.color=new Color(1,.42f,.38f);return;}
            if (FreeConstruction)
            {
                Caption(close,GameText.Get("IslandBuildingEditor.UpdateConstructionBudget.3"));
                constructionBudget.text="创造模式";
                return;
            }
            if (Budget.IsCurrent(Session, economy)) return;
            try
            {
                var preview = Budget.Quote(Session, savedDocument, currentIslandId, economy, globalEconomy.Settlement);
                Caption(close, preview.EditCost > 0 ? GameText.Format("IslandBuildingEditor.UpdateConstructionBudget.2", preview.EditCost) : GameText.Get("IslandBuildingEditor.UpdateConstructionBudget.3"));
                constructionBudget.text = optionsOpen
                    ? GameText.Format("IslandBuildingEditor.UpdateConstructionBudget.4", preview.Balance, preview.ProjectedBalance)
                    : GameText.Format("IslandBuildingEditor.UpdateConstructionBudget.5", (preview.EditCost < 0 ? GameText.Get("IslandBuildingEditor.UpdateConstructionBudget.6") : GameText.Get("ui.build")), System.Math.Abs(preview.EditCost));
                constructionBudget.color=preview.AllConstructed?new Color32(242,230,194,255):new Color32(255,155,126,255);
            }
            catch (Exception error)
            {
                constructionBudget.text = GameText.Get("IslandBuildingEditor.UpdateConstructionBudget.message");
                constructionBudget.color = new Color(1,.42f,.38f);
                Debug.LogError("建造费用预览失败：" + error.Message);
            }
        }
        void FinalizeWalkPlacement()
        {
            var economy = globalEconomy.Economy;
            var built = new CompletedLayout(Session.Document,key=>economy.IsPending(currentIslandId,key));
            // A previously queued item can finish in this transaction too.
            foreach (var id in hiddenForConstruction.ToArray())
                if (built.Includes(id) && objects.TryGetValue(id, out var completed))
                {
                    hiddenForConstruction.Remove(id);
                    completed.SetActive(true);
                    WalkPlacementFeature.PlacementIds.Add(id);
                }
            foreach (var id in WalkPlacementFeature.PlacementIds)
                if (!built.Includes(id))
                {
                    objects[id].SetActive(false);
                    hiddenForConstruction.Add(id);
                }
            foreach (var id in WalkPlacementFeature.PlacementIds) IndexAnchors(Session.Document.Require(id));
            negativeSpaces.RegisterPlaced(WalkPlacementFeature.PlacementIds.Select(id => objects[id]), content);
        }

        internal bool ApplyConstructionVisibility(bool refreshOpenings = true)
        {
            if(Session==null)return false;var economy=globalEconomy?globalEconomy.Economy:null;
            var built = economy != null && !editing ? new CompletedLayout(Session.Document,key=>economy.IsPending(currentIslandId,key)) : default;
            bool visibilityChanged = false;
            foreach(var node in Session.Document.nodes)if(objects.TryGetValue(node.id,out var root)&&root)
            {
                bool hide=!editing&&economy!=null&&!built.Includes(node);
                if(hide){if(root.activeSelf){root.SetActive(false);visibilityChanged=true;}hiddenForConstruction.Add(node.id);}
                else if(hiddenForConstruction.Remove(node.id)){root.SetActive(true);visibilityChanged=true;}
            }
            if (visibilityChanged && refreshOpenings) RefreshNegativeSpaces();
            return visibilityChanged;
        }
        internal readonly RuntimeNegativeSpaceSystem negativeSpaces=new RuntimeNegativeSpaceSystem();
        public void RefreshHouseOpenings(HouseView house)
        {
            if (content && house) negativeSpaces.SynchronizeHouse(house,content);
        }
        public void RefreshNegativeSpaces(){if(!content)return;Physics.SyncTransforms();negativeSpaces.Synchronize(objects.Values,content);}

        public bool TryGetNodeObject(string id,out GameObject root)=>objects.TryGetValue(id,out root)&&root;
        Transform FindSocket(string id,string anchorId)
        {
            if(!objects.TryGetValue(id,out var root)||!root)return null;
            var sockets=root.GetComponentsInChildren<IslandAnchorSocket>(true);IslandAnchorSocket found=null;
            foreach(var socket in sockets)if(socket.anchorId==anchorId){if(found)throw new InvalidOperationException("物品存在重复锚点："+anchorId);found=socket;}
            return found?found.transform:null;
        }
        // Each anchor occupies one four-metre cell. Most furniture has no anchors at all.
        internal readonly Dictionary<Vector2Int,List<(string owner, PathAnchorReference anchor, Vector3 point, Transform socket)>> anchorCells = new();
        internal readonly Dictionary<string,HashSet<Vector2Int>> anchorOwnership = new();
        static Vector2Int AnchorCell(Vector3 point) =>
            new Vector2Int(Mathf.FloorToInt(point.x / 4f),Mathf.FloorToInt(point.z / 4f));
        internal void ForgetAnchors(string id)
        {
            if (!anchorOwnership.Remove(id,out var cells)) return;
            foreach (var cell in cells)
            {
                anchorCells[cell].RemoveAll(entry => entry.owner == id);
                if (anchorCells[cell].Count == 0) anchorCells.Remove(cell);
            }
        }
        internal void IndexAnchors(BuildingNode node)
        {
            ForgetAnchors(node.id);
            if (!objects.TryGetValue(node.id,out var root)) return;
            void Add(PathAnchorReference reference,Vector3 point,Transform socket)
            {
                var cell = AnchorCell(point);
                if (!anchorCells.TryGetValue(cell,out var entries)) anchorCells[cell] = entries = new();
                entries.Add((node.id,reference,point,socket));
                if (!anchorOwnership.TryGetValue(node.id,out var cells)) anchorOwnership[node.id] = cells = new();
                cells.Add(cell);
            }
            if (node is BoardwalkNode path)
            {
                var points = Anchors.LocalPoints(path);
                for (int i=0;i<points.Count;i++)
                    Add(new PathAnchorReference {targetId=node.id,anchor="point",pointId=path.points[i].id},
                        root.transform.TransformPoint(points[i]),null);
            }
            foreach (var socket in root.GetComponentsInChildren<IslandAnchorSocket>(true))
                if (!string.IsNullOrWhiteSpace(socket.anchorId) && socket.GetComponentInParent<NodeView>()?.Id==node.id)
                    Add(new PathAnchorReference {targetId=node.id,anchor="socket",pointId=socket.anchorId},socket.transform.position,socket.transform);
        }
        internal bool SelectedEntrance(out PathAnchorReference reference, out Vector3 position)
        {
            reference = null;
            position = default;
            if (SelectedId == null || !anchorOwnership.TryGetValue(SelectedId, out var cells)) return false;
            foreach (var cell in cells)
            foreach (var entry in anchorCells[cell])
            {
                if (entry.owner != SelectedId || entry.anchor.anchor != "socket" || entry.anchor.pointId != "entrance" ||
                    !entry.socket || !entry.socket.GetComponent<IslandAnchorSocket>().isActiveAndEnabled) continue;
                reference = entry.anchor;
                position = entry.socket.position;
                return true;
            }
            return false;
        }

        void DrawConnectionPoints()
        {
            if (Event.current.type != EventType.Repaint || !editing || placing || !sceneCamera || Editors.IsEditing) return;
            PassageFeature.DrawPassageLandings();
            if (SelectedEntrance(out _, out var position)) DrawConnectionPoint(position);
        }

        internal void DrawConnectionPoint(Vector3 position) =>
            CurveScreenHandles.Draw(sceneCamera, position, new Color(.2f,1f,.8f), IslandPointer.HitRadius(12f)*.67f, true);

        bool PickConnectionPoint()
        {
            var mouse = IslandPointer.current;
            if (!sceneCamera || mouse == null || !mouse.leftButton.wasPressedThisFrame ||
                (IslandPointer.OverUI)) return false;
            var pointer = mouse.position.ReadValue();
            if (!SelectedEntrance(out var socket, out var position) ||
                CurveScreenHandles.Distance(sceneCamera, position, pointer) > IslandPointer.HitRadius(12f))
                return PassageFeature.PickPassageLanding(pointer);

            OpenConnectionChoices(BoardwalkBuildingHandler.CanStartAtSocket, choice =>
            {
                if (!SelectedEntrance(out var current, out _) || current.targetId != socket.targetId ||
                    current.pointId != socket.pointId) return;
                var handler = (BoardwalkBuildingHandler)HandlerFor(choice.id);
                var id = handler.CreateFromSocket((BoardwalkDefinition)choice, current.Copy());
                ToolsFeature.CloseInventoryPanels();
                ToolsFeature.RememberPlacedItem(choice.id);
                SelectNode(id);
                handler.BeginPlacedItemEdit(choice);
            });
            return true;
        }

        internal void OpenConnectionChoices(Func<BuildingDefinition,bool> filter, Action<BuildingDefinition> choose)
        {
            ToolsFeature.CloseInventoryPanels();
            inventoryPanel.SetActive(true);
            ShowInventoryChoices(filter, choice => Run(() => choose(choice)));
        }

        public bool TryFindAnchor(Vector3 position,string excludeId,out PathAnchorReference reference,out Vector3 snapped)
        {
            reference=null; snapped=position;
            if (!AutoAlignmentEnabled) return false;
            const float reach=1.25f;
            var source=excludeId==null ? null : Session.Document.Find(excludeId) as BoardwalkNode;
            bool allowEntrance=source==null || Anchors.SupportsEntrance(source);
            var min=AnchorCell(position-Vector3.one*reach);
            var max=AnchorCell(position+Vector3.one*reach);
            float best=reach*reach;
            for(int x=min.x;x<=max.x;x++)
            for(int z=min.y;z<=max.y;z++)
            {
                if (!anchorCells.TryGetValue(new Vector2Int(x,z),out var entries)) continue;
                foreach(var entry in entries)
                {
                    if(entry.owner==excludeId || (excludeId != null && Session.Document.Find(entry.owner) is BoardwalkNode { curve: OffsetBezierPath fit } && fit.edgeHostId==excludeId)) continue;
                    var point=entry.point;
                    if(entry.anchor.anchor=="socket")
                    {
                        if(!allowEntrance && entry.anchor.pointId=="entrance")continue;
                        if(!entry.socket || !entry.socket.GetComponent<IslandAnchorSocket>().isActiveAndEnabled) continue;
                        point=entry.socket.position;
                    }
                    var delta=point-position; float distance=delta.x*delta.x+delta.z*delta.z;
                    if(Mathf.Abs(delta.y)>2.5f || distance>=best) continue;
                    best=distance; snapped=point;
                    reference=new PathAnchorReference {targetId=entry.owner,anchor=entry.anchor.anchor,pointId=entry.anchor.pointId};
                    if(reference.anchor=="socket" && source!=null)
                        snapped-=Vector3.up*(Anchors.SurfaceHeight(source)*source.transform.scale);
                }
            }
            return reference!=null;
        }
        public void PreviewDocument(BuildingDocument document)
        {
            var resolver=CreateAnchorResolver(document);
            foreach(var node in document.nodes)if(node is BoardwalkNode && objects.TryGetValue(node.id,out var root))HandlerFor(node)?.SyncView(node,root,document,resolver);
        }
        public void PreviewBoardwalks(BuildingDocument document, IEnumerable<BoardwalkNode> paths)
        {
            var resolver = CreateAnchorResolver(document);
            var handler = GetComponent<BoardwalkBuildingHandler>();
            foreach (var oldPath in paths)
                if (document.Find(oldPath.id) is BoardwalkNode path && objects.TryGetValue(path.id, out var root))
                    handler.SyncView(path,root,document,resolver);
        }

        public PathAnchorResolver CreateAnchorResolver(BuildingDocument document)=>new PathAnchorResolver(document,FindSocket,FindDefinition);
        public void RestorePreview(){if(Session!=null)PreviewDocument(Session.Document);}
        internal int curveInputFrame = -1;
        internal void ConsumeCurveInput() => curveInputFrame = Time.frameCount;
        internal void RefreshFloorOpening(string id)
        {
            if (!content || string.IsNullOrEmpty(id) || !objects.TryGetValue(id,out var item)) return;
            var cutter=item.GetComponentInChildren<RuntimeNegativeSpace>(true);
            if(!cutter || !cutter.floorOpening || !cutter.cutSupportingDeck)return;
            item.GetComponent<NodeView>()?.FixedProfiles?.Refresh();
            negativeSpaces.RegisterPlaced(new[] {item},content);
        }
        void Update()
        {
            var keyboard = Keyboard.current;
            if (RotationFeature.UpdateHeldTurn(keyboard)) return;
            if (curveInputFrame == Time.frameCount) return;
            if (draggedCatalogRail)
            {
                if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) CancelCatalogRailDrag();
                return;
            }
            if (!editing || Session == null) return;
            if(VinesFeature.UpdateVineTool())return;
            if (!placing && !dragging && !transformHandlesDragging &&
                GalleryFeature.HandleGalleryKeys(keyboard, HasFocusedInput())) return;
            if (ToolsFeature.HandleVisibleCategoryShortcut(Keyboard.current)) return;
            if(Editors.IsEditing)return;
            if(IslandPointer.Mobile && IslandPointer.touch.canceled && ItemShapesFeature.CancelItemShapeDrag())return;
            if(Keyboard.current?.escapeKey.wasPressedThisFrame==true && (ItemShapesFeature.CancelItemShapeDrag() || ToolsFeature.CancelBuildOperation())) return;
            if (IsHistoryShortcut(keyboard) && (ItemShapesFeature.CancelItemShapeDrag() ||
                ((dragging || transformHandlesDragging) && ToolsFeature.CancelBuildOperation()))) return;
            if (Handles.Drag()) return;
            if (!dragging && !transformHandlesDragging && !ItemShapesFeature.Dragging && keyboard != null &&
                !(EventSystem.current && EventSystem.current.currentSelectedGameObject &&
                  EventSystem.current.currentSelectedGameObject.GetComponent<InputField>() is InputField field && field.isFocused))
            {
                if (HandleHistoryShortcut(keyboard) || ToolsFeature.HandleCatalogShortcut(keyboard)) return;
                if (!placing && !inventoryPanel.activeSelf && !replacePanel.activeSelf && !hierarchyPanel.activeSelf &&
                    ToolsFeature.HandleObjectShortcut(keyboard)) return;
                if (!keyboard.ctrlKey.isPressed && !keyboard.altKey.isPressed &&
                    !keyboard.leftCommandKey.isPressed && !keyboard.rightCommandKey.isPressed)
                {
                    if (keyboard.rKey.wasPressedThisFrame && TrySnapRotation()) return;
                    if ((placing ? keyboard.tKey.isPressed : keyboard.tKey.wasPressedThisFrame) && RotationFeature.CanTurnInScene())
                    {
                        if (placing) RotationFeature.RotateBy(BuildRotationController.TurnSpeed * Time.unscaledDeltaTime);
                        else
                        {
                            RotationFeature.BeginHeldTurn();
                            RotationFeature.PreviewHeldTurn(Time.unscaledDeltaTime);
                        }
                        return;
                    }
                }
                int direction = (keyboard.periodKey.wasPressedThisFrame ? 1 : 0) -
                    (keyboard.commaKey.wasPressedThisFrame ? 1 : 0);
                if (!placing && direction != 0 && RotationFeature.CanTurnInScene()) { RotationFeature.RotateBy(direction * 45f); return; }
            }
            var mouse=IslandPointer.current;if(mouse==null)return;
            if (placing && placementDrag != PlacementDrag.None)
            {
                if (!mouse.leftButton.isPressed)
                    ReleasePlacementDrag(mouse.position.ReadValue());
                return;
            }
            if(transformHandlesDragging)
            {
                if(mouse.leftButton.isPressed || mouse.leftButton.wasReleasedThisFrame)
                {
                    var previousPose = SelectedObject.localToWorldMatrix;
                    if(transformHandles.Drag(mouse.position.ReadValue(),keyboard?.shiftKey.isPressed==true,
                        pos=>AlignOnGround(pos,transformHandlesId,true)))
                    {
                        transformHandlesChanged=true;
                        // House children inherit the handle pose until the document is committed.
                    }
                    if (previousPose != SelectedObject.localToWorldMatrix) RefreshFloorOpening(transformHandlesId);
                    ToolsFeature.RefreshTransformPreviewFields();
                }
                if(mouse.leftButton.wasReleasedThisFrame)FinishTransformHandles();
                return;
            }
            if(dragging){if(mouse.leftButton.isPressed)PreviewDrag(mouse.position.ReadValue());if(mouse.leftButton.wasReleasedThisFrame)FinishDrag();return;}
            // The scene Update can precede the EventSystem's first hover update over a card.
            if (mouse.leftButton.wasPressedThisFrame && PointerInsideHandbook(mouse.position.ReadValue())) return;
            if(!placing && (ItemShapesFeature.EditHeights() || PickConnectionPoint() || ItemShapesFeature.UpdateItemShape()))return;
            if(!mouse.leftButton.wasPressedThisFrame||(IslandPointer.OverUI))return;
            var events = EventSystem.current;
            if (events && events.currentSelectedGameObject &&
                events.currentSelectedGameObject.TryGetComponent<InputField>(out var focusedInput) && focusedInput.isFocused)
                events.SetSelectedGameObject(null);
            if (!placing && (BeginObjectCenter(mouse.position.ReadValue()) || Handles.Begin(mouse.position.ReadValue()))) return;
            if(!placing&&transformHandles&&SelectedObject&&transformHandles.Begin(mouse.position.ReadValue())){transformHandlesDragging=true;transformHandlesChanged=false;transformHandlesId=SelectedId;transformHandlesSnapshot=Session.Document.Copy();return;}
            if (placing)
            {
                var pointer = mouse.position.ReadValue();
                if (HoldingRailing && HandbookOpen && PathAt(pointer) is string railId &&
                    Session.Document.Find(railId) is BoardwalkNode { IsRailing:true })
                {
                    SelectNode(railId);
                    return;
                }
                if (HoldingRailing && railingMode == RailingPlacement.AlongEdges)
                {
                    if (!PointerInWorld(pointer)) return;
                    placementDrag = PlacementDrag.RailingStroke;
                    if (!mouse.leftButton.isPressed) ReleasePlacementDrag(pointer);
                }
                else PlaceFromPointer(catalog.FindDefinition(placingId), pointer, placementParent, repeatPlacement && repeatPlacement.isOn);
                return;
            }
            var ray=sceneCamera.ScreenPointToRay(mouse.position.ReadValue());
            bool hasHit=TryPlacementHit(ray,out var hit,ignoreWater:true);
            var plant=ViewsFeature.PickBorderPlant(ray,hasHit?hit.distance:2000f);
            var view=plant?plant:hasHit?hit.collider.GetComponentInParent<NodeView>():null;
            if (HandbookOpen && view && Session.Document.Find(view.Id) is BoardwalkNode { IsRailing:true })
            {
                SelectNode(view.Id);
                return;
            }
            if(!plant && hasHit && Session.Document.Find(SelectedId) is HouseNode house &&
                (hit.collider.GetComponentInParent<HouseVisualPart>() is {kind:HouseVisualPartKind.Wall} ||
                 hit.collider.GetComponentInParent<HouseRoomConnectivity>()?.IsGeneratedWall(hit.collider.gameObject)==true) &&
                Session.Document.Find(Layout.ParentForSurface(hit.collider.transform,hit)) is HouseFloorNode floor && floor.parentId==house.id)
            {
                SelectNode(floor.id);
                return;
            }
            var sceneSelection=view?SelectableNodeId(view.Id):null;
            if (ToolsFeature.TryStepOutOfHouseSelection(sceneSelection)) return;
            ToolsFeature.CloseInventoryPanels();
            SelectedId=areaIndoors && sceneSelection==activeAreaId ? null : sceneSelection;Refresh();if(SelectedId!=null&&!AnchorsOnly(Session.Document.Find(SelectedId))&&!Editors.IsEditing)BeginDrag(SelectedId,mouse.position.ReadValue());
        }
        void ReleasePlacementDrag(Vector2 pointer)
        {
            var origin = placementDrag;
            placementDrag = PlacementDrag.None;
            if (PointerInWorld(pointer))
                PlaceFromPointer(catalog.FindDefinition(placingId), pointer, placementParent,
                    repeatPlacement && repeatPlacement.isOn);
            else if (origin == PlacementDrag.CatalogCard)
            {
                placing = false;
                HandbookFeature.ResumeBookAfterCancel();
            }
            Refresh();
        }

        internal void FinishPointerPlacement(string parent, Vector3 position, float yaw, bool repeat)
        {
            placementParent = parent;
            Run(() => ToolsFeature.ContinuePlacement(position, yaw, repeat));
        }

        void PlaceFromPointer(BuildingDefinition definition, Vector2 pointer, string parent, bool repeat)
        {
            if (PlacementPreviewFeature.TryPlacementEdge(definition, pointer, out var host, out var selectedEdge, out var range))
            {
                Run(() => RailingPlacementFeature.PlaceRailingOnEdge(definition, host, selectedEdge, range, parent));
                return;
            }
            if (HoldingRailing && railingMode == RailingPlacement.AlongEdges)
            {
                status.text = GameText.Get("IslandBuildingEditor.PlaceFromPointer");
                return;
            }
            if (definition?.PlacementTool is { } tool)
            {
                tool.Place(this,pointer,repeat);
                return;
            }
            if (!TryPlacementPose(definition, pointer, ref parent, out var point, out var angle, out var reason, out _, out var dimensions))
            {
                if (!string.IsNullOrEmpty(reason)) status.text = reason;
                return;
            }
            if(definition is ShoalDefinition fish && Shoals.Restriction(fish) is string limit)
            {
                status.text=limit;
                return;
            }
            placingId = definition.id;
            placementParent = parent;
            Run(() =>
            {
                ToolsFeature.ContinuePlacement(point, angle, repeat,dimensions);
                if (!repeat && !(HandbookOpen && definition is BoardwalkDefinition { curveKind: BezierPathKind.Offset })) ToolsFeature.CloseInventoryPanels();
            });
        }

        internal void PlaceDeckRailings(BuildingDocument doc, BoardwalkNode deck, BoardwalkDefinition railing)
        {
            var resolver = CreateAnchorResolver(doc);
            var hostType=FindDefinition(deck.definitionId);
            hostType.edgeProvider.AddRailings(doc,deck,hostType,railing,deck.parentId,resolver);
        }

        static float FacingPlayer(Transform actor, Vector3 target)
        {
            if (!actor) return 0f;
            var direction = Vector3.ProjectOnPlane(actor.position - target, Vector3.up);
            if (direction.sqrMagnitude < .0001f) direction = -actor.forward;
            return Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
        }

        internal HouseFloorNode FloorForSupport(HouseNode house,BuildingNode support) =>
            HousePlacement.FloorForSupport(Session.Document,house,support);
        internal bool TryPlacementPose(BuildingDefinition definition, Vector2 pointer, ref string parent,
            out Vector3 point, out float angle, out string reason, out bool hasSurface) =>
            TryPlacementPose(definition,pointer,ref parent,out point,out angle,out reason,out hasSurface,out _);

        internal bool TryPlacementPose(BuildingDefinition definition,Vector2 pointer,ref string parent,
            out Vector3 point,out float angle,out string reason,out bool hasSurface,out Vector3 dimensions) =>
            TryPlacementPose(definition,sceneCamera.ScreenPointToRay(pointer),ref parent,out point,out angle,out reason,out hasSurface,null,out dimensions);

        internal bool TryPlacementPose(BuildingDefinition definition, Ray ray, ref string parent,
            out Vector3 point, out float angle, out string reason, out bool hasSurface, Transform actor) =>
            TryPlacementPose(definition,ray,ref parent,out point,out angle,out reason,out hasSurface,actor,out _);

        internal bool TryPlacementPose(BuildingDefinition definition,Ray ray,ref string parent,
            out Vector3 point,out float angle,out string reason,out bool hasSurface,Transform actor,out Vector3 dimensions)
        {
            dimensions=!actor && placing && definition.id==placingId && placementCopy!=null ? placementCopy.Size :
                definition is BuildingItemDefinition furniture ? furniture.PlacementDimensions : Vector3.one;
            bool hasHit = TryPlacementHit(ray, out var hit, actor,ignoreWater:definition.SubmergedPlacement || !actor && editing && areaIndoors);
            bool useSurfaceParent = actor || string.IsNullOrEmpty(parent);
            if(Session.Document.Find(parent) is HouseNode selectedHouse)
            {
                var support=Layout.ParentForSurface(hasHit ? hit.collider.transform : null,hit);
                var floor=FloorForSupport(selectedHouse,Session.Document.Find(support));
                parent=floor?.id ?? Session.Document.Children(selectedHouse.id).OfType<HouseFloorNode>().FirstOrDefault(f=>f.index==HouseFloorNode.OutdoorIndex)?.id;
            }
            else if (useSurfaceParent) parent = Layout.ParentForSurface(hasHit ? hit.collider.transform : null, hit);
            hasSurface = hasHit;
            angle = 0;
            point = default;
            reason = null;
            if(!actor && placing && definition.id==placingId && WorkshopForms.IsCourt(workshopForm))
            {
                if(hasHit && hit.collider.GetComponentInParent<NodeView>() is NodeView deck &&
                    Session.Document.Find(deck.Id) is ItemNode platform && platform.Has<PlatformPart>() && hit.normal.y>.7f)
                {
                    parent=platform.id;point=hit.point;angle=platform.transform.yaw;dimensions=Vector3.one;
                    return true;
                }
                reason="请放在海上平台上";hasSurface=false;
                return false;
            }
            if(definition is GardenDefinition seed && Gardens.Stock!=null && !TransientLayout)
            {
                parent="";
                point=hit.point;
                hasSurface=hasHit && hit.collider && !hit.collider.GetComponentInParent<NodeView>() && Gardens.Stock.Suitable(seed.stock,ref point);
                if(!hasSurface)reason=seed.SiteHint;
                return hasSurface;
            }
            if(definition is ShoalDefinition)
            {
                parent="";
                hasSurface=ShoalPlacement.Pose(ray,hit,content.gameObject,out point);
                if(!hasSurface)reason=ShoalPlacement.NeedSea;
                return hasSurface;
            }
            if(Layout.Curtains.Aim(ray,hit,definition,parent,out var mount))
            {
                parent=mount.parent;point=mount.position;angle=mount.yaw;dimensions=mount.size;hasSurface=true;
                return true;
            }
            if ((actor || !editing || !areaIndoors) && definition.AllowsWaterPlacement && WalkWater.TryPlacementPoint(ray, 2000, out var water, out var distance, out var waterSurface)
                && (!hasHit || distance < hit.distance))
            {
                hasSurface = true;
                point = water;
                if(useSurfaceParent)parent=Layout.ParentForSurface(waterSurface,default);
                angle = InitialYaw(parent,actor,point);
            }
            else
            {
                if (!hasHit) { reason = GameText.Get("IslandBuildingEditor.TryPlacementPose"); return false; }
                point = hit.point;
                if (definition.HasTag("wall-mounted"))
                    parent = HouseWallPlacement.FloorAtWall(Session.Document, hit) ?? parent;
                if (definition is CurtainFixtureDefinition cloth && cloth.Includes<CurtainPart>() &&
                    Session.Document.Find(parent) is not HouseFloorNode { index: >= 0 })
                {
                    reason="请对准窗户、墙面或亭柱之间";
                    hasSurface=false;
                    return false;
                }
                angle = InitialYaw(parent,actor,point);
                foreach (var handler in InteractionHandlers(Session.Document.Find(parent),definition))
                    if (!handler.TryResolvePlacement(definition, parent, hit, ref point, ref angle, ref dimensions, out reason))
                    {
                        return false;
                    }
            }
            if (definition is ArrivalDockDefinition dock)
            {
                if (WalkWater.TryPlacementPoint(ray, 2000, out var seaPoint, out var seaDistance, out var surface)
                    && !surface && (!hasHit || seaDistance <= hit.distance + .01f))
                {
                    point = seaPoint;
                    parent = "";
                    return dock.CheckSite(content.GetComponentInParent<ArrivalIslandWorld>(), point, angle, out reason);
                }
                reason = GameText.Get("IslandBuildingEditor.TryPlacementPose.2");
                return false;
            }
            point.y=Layout.PlacementHeight(definition,parent,point);
            point -= Quaternion.Euler(0,angle,0) * Vector3.Scale(dimensions,definition.PlacementOriginOffset);
            if(!actor && definition is BoardwalkDefinition or BezierStairDefinition)
                point=PathEndpoint(point);
            if(!actor && definition is BuildingItemDefinition item && !definition.HasTag("wall-mounted") &&
                !Layout.IsWallFixture(definition,parent) && OnGrid(parent,ref point,item,dimensions,catalogHeading))
                angle=frame.transform.yaw + catalogHeading;
            return true;
        }

        RaycastHit[] placementHits = new RaycastHit[32];
        internal bool TryPlacementHit(Ray ray, out RaycastHit hit, Transform exclude = null, bool ignoreWater = false)
        {
            int count;
            while ((count = Physics.RaycastNonAlloc(ray, placementHits, 2000, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore)) == placementHits.Length)
                Array.Resize(ref placementHits, placementHits.Length * 2);
            hit = default;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var candidate = placementHits[i];
                if (candidate.distance >= nearest) continue;
                var collider=candidate.collider;
                if (areaIndoors && editing && !exclude && collider.TryGetComponent<AreaCeiling>(out _) &&
                    collider.GetComponentInParent<NodeView>() is NodeView ceiling && Session.Document.IsInside(ceiling.Id,activeAreaId)) continue;
                if (exclude && collider.transform.IsChildOf(exclude)) continue;
                if (ignoreWater && (collider.GetComponentInParent<WalkWater>() ||
                    collider.GetComponentInParent<IIslandSeaSurface>() != null)) continue;
                var house=collider.GetComponentInParent<HouseRoomConnectivity>();
                if(house&&house.IsGeneratedWall(collider.gameObject))
                {
                    var renderer=collider.GetComponent<Renderer>();
                    if(!renderer||!renderer.enabled||!renderer.gameObject.activeInHierarchy)continue;
                    if(Vector3.Dot(ray.direction,candidate.normal)>=0f)continue;
                }
                hit = candidate;
                nearest = candidate.distance;
            }
            return hit.collider != null;
        }
        internal bool transformHandlesDragging,transformHandlesChanged;string transformHandlesId;BuildingDocument transformHandlesSnapshot;
        internal bool IsWallMounted(BuildingNode node)=>node is ItemNode item&&catalog.Find(item.itemId)&&catalog.Find(item.itemId).HasTag("wall-mounted");
        bool ConstrainManipulation(BuildingNode node,Transform target){foreach(var handler in InteractionHandlers(node))if(!handler.ConstrainManipulation(node,target))return false;return true;}
        void FinishTransformHandles()
        {
            var result=transformHandles.Result;bool rotated=transformHandles.IsRotating;
            transformHandles.End();transformHandlesDragging=false;
            var id=transformHandlesId;transformHandlesId=null;
            if(lastDragPreview!=null)ReleaseDragGeometry();
            if(!transformHandlesChanged){transformHandlesSnapshot=null;ViewsFeature.Sync();return;}
            var root=SelectedObject;var position=root.position;var angle=root.eulerAngles.y;
            var factor=rotated ? Session.Document.World(id).Scale :
                Session.Document.Find(id) is HouseNode ? root.lossyScale.x : root.localScale.x;
            try
            {
                Session.Execute(GameText.Get("IslandBuildingEditor.FinishTransformHandles"),doc=>{
                    var node=doc.Require(id);
                    if(node is ItemNode fixture && SelectionTransformHandles.ModeFor(node, IsWallMounted(node)) != HandleScaleMode.Uniform)
                    {
                        void Resize()
                        {
                            fixture.dimensions=Vector3.Scale(fixture.dimensions,result.scaleFactor);
                            ApplyPose(doc,node,new WorldPose(position,angle,fixture.transform.scale));
                        }
                        fixture.EditShape(doc, Resize);
                    }
                    else if(node is GroupNode)doc.TransformGroup(id,position,angle,factor);
                    else ApplyPose(doc,node,new WorldPose(position,angle,factor));
                });
            }
            catch(Exception error){Session.Load(transformHandlesSnapshot);status.text=error.Message;}
            transformHandlesSnapshot=null;Refresh();
        }
        internal CurveScreenHandles.HeightDrag objectHeight;
        internal bool raisingObject;
        bool TryGetHouseCenter(out Vector3 point)
        {
            point=default;
            if(!editing || placing || Session?.Document.Find(SelectedId) is not HouseNode ||
                !SelectedObject || Editors.IsEditing)return false;
            point=SelectedObject.position;
            return true;
        }
        bool BeginObjectCenter(Vector2 pointer)
        {
            bool house=TryGetHouseCenter(out var point);
            if(!house)
            {
                var slide = editing && !placing && sceneCamera && SelectedObject ? VerticalSlide(SelectedId) : null;
                if (slide == null && !groupHandle) return false;
                point = slide?.HandlePosition ?? groupHandle.transform.position + Vector3.up * .2f;
            }
            bool raise=objectHeight.Begin(sceneCamera,point,pointer);
            if(!raise && (!house || CurveScreenHandles.Distance(sceneCamera,point,pointer)>13f))return false;
            BeginDrag(SelectedId,pointer,raise);
            return dragging;
        }
        internal void BeginDrag(string id,Vector2 pointer,bool raise=false){raisingObject=raise;if(!objects.TryGetValue(id,out var root))return;dragId=id;dragStart=Session.Document.Find(id) is GroupNode?Session.Document.Center(id):root.transform.position;StartDragPlane(pointer);}
        internal bool UsesAnchors(BuildingNode node) => DefinitionForNode(node)?.PlacementTool is ISuspensionView;
        internal bool AnchorsOnly(BuildingNode node) => DefinitionForNode(node)?.PlacementTool is ISuspensionView and not IVerticalSlide;

        IVerticalSlide VerticalSlide(string id) =>
            DefinitionForNode(Session.Document.Find(id))?.PlacementTool is IVerticalSlide && objects.TryGetValue(id, out var root)
                ? root.GetComponentInChildren<IVerticalSlide>()
                : null;

        IVerticalSlide activeSlide;
        void StartDragPlane(Vector2 pointer)
        {
            var node = Session.Document.Find(dragId);
            activeSlide = VerticalSlide(dragId);
            dragPlane = activeSlide != null
                ? new Plane(sceneCamera.transform.forward, activeSlide.HandlePosition)
                : new Plane(Vector3.up, dragStart);
            if (IsWallMounted(node))
            {
                bool found = false;
                foreach (var handler in InteractionHandlers(node))
                    if (handler.TryGetDragPlane(node, objects[dragId].transform, out dragPlane))
                    {
                        found = true;
                        break;
                    }
                if (!found)
                {
                    dragId = null;
                    status.text = GameText.Get("IslandBuildingEditor.StartDragPlane");
                    return;
                }
            }
            var ray = sceneCamera.ScreenPointToRay(pointer);
            if (!dragPlane.Raycast(ray, out float d) && !raisingObject)
            {
                dragId = null;
                return;
            }
            dragPointerStart = pointer;
            AlignmentFeature.ResetDrag();
            dragPreviewStarted = dragMoved = false;
            dragHit = ray.GetPoint(d);
            dragPreview = dragStart;
            dragging = true;
        }
        Vector2 dragPointerStart;
        bool dragPreviewStarted;
        void PreviewDrag(Vector2 pointer)
        {
            if (!dragPreviewStarted)
            {
                float threshold = EventSystem.current ? Mathf.Max(1, EventSystem.current.pixelDragThreshold) : 5f;
                if ((pointer - dragPointerStart).sqrMagnitude < threshold * threshold) return;
            }
            var ray = sceneCamera.ScreenPointToRay(pointer);
            if (!dragPlane.Raycast(ray, out float d) && !raisingObject) return;
            if (!dragPreviewStarted)
            {
                if (Session.Document.Require(dragId) is HouseNode or GroupNode)
                {
                    objects[dragId].GetComponentsInChildren(true,movingHouses);
                    foreach (var house in movingHouses) house.RigidMovePreview=true;
                    dragRootStart = objects[dragId].transform.position;
                }
                dragPreviewStarted = true;
            }
            var delta = ray.GetPoint(d) - dragHit;
            Vector3 position;
            if (activeSlide != null)
            {
                position = dragStart;
                float height = raisingObject ? objectHeight.Position(dragStart, pointer).y
                    : dragStart.y + Vector3.Dot(delta, sceneCamera.transform.up);
                position.y = Mathf.Min(height, activeSlide.MaximumHeight);
            }
            else position = raisingObject?objectHeight.Position(dragStart,pointer):AlignOnGround(dragStart + delta, dragId, true);
            if ((position - dragPreview).sqrMagnitude < .00000001f) return;
            var node = Session.Document.Require(dragId);
            if (node is GroupNode)
            {

                if (node is GroupNode && groupHandle) groupHandle.transform.position = position;
            }
            else
            {
                var root = objects[dragId].transform;
                var previous = root.position;
                root.position = position;
                if(node is ItemNode curtain && curtain.Has<CurtainPart>())
                {
                    TryPlacementHit(ray,out var hit,root,ignoreWater:true);
                    if(Layout.Curtains.Aim(ray,hit,FindDefinition(curtain.itemId),curtain.parentId,out var fit)
                        && fit.parent==curtain.parentId)
                        position=fit.position;
                    else if(!ConstrainManipulation(node,root)){root.position=previous;return;}
                    else position=root.position;
                }
                else
                {
                    if(!ConstrainManipulation(node,root)){root.position=previous;return;}
                    position=root.position;
                }
            }

            dragPreview = position;
            dragMoved = (position - dragStart).sqrMagnitude > .0001f;
            if (movingHouses.Count > 0)
            {
                if (node is GroupNode)
                    objects[dragId].transform.position = dragRootStart + (position - dragStart);
                ToolsFeature.RefreshTransformPreviewFields();
                return;
            }
            var candidate=Session.Document.Copy();
            MoveSelection(candidate,dragId,position);
            CurveEdgesFeature.ResolveBuildingConnections(candidate);
            ShowSocketMove(candidate,false,dragPathViews,lastDragPreview);
            lastDragPreview=candidate;
            ToolsFeature.RefreshTransformPreviewFields();
        }

        Vector3 dragRootStart;
        readonly List<HouseRoomConnectivity> movingHouses = new();
        internal BuildingDocument lastDragPreview;
        internal readonly HashSet<BoardwalkViewCurrent> dragPathViews = new();
        internal void ReleaseDragGeometry()
        {
            foreach (var house in movingHouses)
                if (house) house.RigidMovePreview=false;
            if (movingHouses.Count > 0 && dragId != null && objects.TryGetValue(dragId,out var root))
                root.transform.position=dragRootStart;
            movingHouses.Clear();
            foreach (var path in dragPathViews)
                if (path) path.EndMovePreview();
            dragPathViews.Clear();
            lastDragPreview=null;
        }

        void MoveSelection(BuildingDocument document,string id,Vector3 position)
        {
            var node=document.Require(id);
            if (node is GroupNode) document.TransformGroup(id,position,0,1);
            else
            {
                var pose=document.World(id);
                ApplyPose(document,node,new WorldPose(position,pose.Yaw,pose.Scale));
            }
        }
        void FinishDrag(){ReleaseDragGeometry();var id=dragId;var position=dragPreview;bool moved=dragMoved;dragging=false;dragId=null;if(!moved){if(dragPreviewStarted)ViewsFeature.Sync();return;}try{Session.Execute(GameText.Get("IslandBuildingEditor.FinishDrag"),doc=>MoveSelection(doc,id,position));status.text=GameText.Get("IslandBuildingEditor.FinishDrag.2");}catch(Exception e){ViewsFeature.Sync();status.text=e.Message;}}
        internal void CancelDrag(){if(!dragging)return;ReleaseDragGeometry();dragging=false;dragId=null;if(dragPreviewStarted&&Session!=null&&content)ViewsFeature.Sync();}
        public void CommitProperty(InputField field, string text)
        {
            var node = Session?.Document.Find(SelectedId);
            if (node == null || !editing) return;
            string id = node.id;
            if (field == nameField) return;
            var spatial = node as SpatialNode;
            if (spatial == null && !(node is GroupNode)) return;
            var position = spatial != null ? spatial.transform.position : Session.Document.Center(id);
            float angle = spatial?.transform.yaw ?? (node is AreaNode area ? area.heading : 0f);
            float factor = spatial?.transform.scale ?? 1f;
            float original = field == x ? position.x : field == y ? position.y : field == z ? position.z :
                field == yaw ? angle : factor;
            if (text == original.ToString("0.##", CultureInfo.InvariantCulture)) return;
            if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ||
                !float.IsFinite(value) || (field == scale && value <= 0))
            {
                field.SetTextWithoutNotify(original.ToString("0.##", CultureInfo.InvariantCulture));
                status.text = field == scale ? GameText.Get("IslandBuildingEditor.CommitProperty") : GameText.Get("IslandBuildingEditor.CommitProperty.2");
                return;
            }
            if (value == original) return;
            if (field == x) position.x = value;
            else if (field == y) position.y = value;
            else if (field == z) position.z = value;
            else if (field == yaw) angle = value;
            else if (field == scale) factor = value;
            else return;
            try
            {
                Session.Execute(GameText.Get("IslandBuildingEditor.CommitProperty.3"), doc =>
                {
                    if (node is GroupNode) doc.TransformGroup(id, position, node is AreaNode zone ? angle - zone.heading : angle, factor);
                    else ApplyPose(doc, doc.Require(id), new WorldPose(position, angle, factor));
                });
            }
            catch (Exception error)
            {
                field.SetTextWithoutNotify(original.ToString("0.##", CultureInfo.InvariantCulture));
                status.text = error.Message;
            }
        }
        internal bool CanDuplicate(BuildingNode node)
        {
            if(node==null || Permit?.Invoke(NodeDefinitionId(node))==false)return false;
            return node.GetType()!=typeof(GroupNode) || Session.Document.Children(node.id).All(CanDuplicate);
        }
        internal void Duplicate()
        {
            if(!CanDuplicate(Session.Document.Find(SelectedId)))return;
            SelectedId=Session.Duplicate(SelectedId);
            status.text=GameText.Get("IslandBuildingEditor.Duplicate");
        }
        internal void Delete()
        {
            if (SelectedId == null) return;
            var document = Session.Document;
            string fallback = null;
            for (var parent = document.Find(document.Find(SelectedId)?.parentId); parent != null; parent = document.Find(parent.parentId))
                if (parent.GetType() != typeof(GroupNode) && IsContainer(parent)) { fallback = parent.id; break; }
            var boardwalk = GetComponent<BoardwalkBuildingHandler>()?.boardwalkEditor;
            var endpoint = boardwalk && Session.Document.Find(SelectedId) is HouseNode
                ? boardwalk.LinkedEndpoint(SelectedId) : default;
            Layout.Remove(SelectedId);
            SelectedId = Session.Document.Find(fallback) != null ? fallback : null;
            if (endpoint.path != null) boardwalk.SelectEndpoint(endpoint.path, endpoint.point);
            else Refresh();
            status.text = endpoint.path != null ? GameText.Get("IslandBuildingEditor.Delete") : GameText.Get("IslandBuildingEditor.Delete.2");
        }
        void Group(){if(SelectedId!=null)SelectedId=Session.Group(SelectedId);}
        internal void Ungroup(){if(SelectedId!=null){Session.Ungroup(SelectedId);SelectedId=null;}}
        public string ReplaceNode(string nodeId,string definitionId)
        {
            var old=Session.Document.Require(nodeId);
            var source=FindDefinition(NodeDefinitionId(old));var target=FindDefinition(definitionId);
            if(!ReplacementsFor(source).Contains(target))throw new InvalidOperationException(GameText.Get("IslandBuildingEditor.ReplaceNode.message"));
            if(old is BoardwalkNode {IsRailing:true} && target is BoardwalkDefinition)
            {
                Session.Execute(GameText.Get("IslandBuildingEditor.ReplaceNode"),doc=>{var rail=(BoardwalkNode)doc.Require(nodeId);rail.definitionId=target.id;});
                return nodeId;
            }
            var parent=old.parentId;var pose=Session.Document.World(nodeId);string createdId=null;
            var removals=HandlerFor(old)?.ReplacementRemovals(old,target).Distinct().ToArray()??Array.Empty<string>();
            Session.Transaction("Replace item",()=>
            {
                foreach(var id in removals)Layout.Remove(id);
                Layout.Remove(nodeId);
                if(target is BuildingItemDefinition item)
                {
                    createdId=Session.Add(item.CreateNode(),parent,pose.Position);
                    Session.SetPose(createdId,pose);
                    if(old is ItemNode oldItem)Session.Execute("Preserve item settings",d=>
                    {
                        var replacement = (ItemNode)d.Require(createdId);
                        replacement.dimensions = oldItem.dimensions;
                        if (item.PlacementTool?.RequiredSupports > 0 && oldItem.Get<SuspensionPart>()?.ends != null)
                            replacement.Ensure<SuspensionPart>().ends = (SuspensionAnchor[])oldItem.Get<SuspensionPart>()?.ends.Clone();
                    });
                }
                else createdId=HandlerFor(target.id).CreateReplacement(Session,old,target,pose);
            });
            return createdId;
        }
        internal void Replace(string definitionId)
        {
            var previous=SelectedId;
            SelectedId=ReplaceNode(previous,definitionId);
            if(SelectedId!=previous)replacementPairs.Add((previous,SelectedId));
            ToolsFeature.CloseInventoryPanels();
            status.text=GameText.Get("IslandBuildingEditor.Replace");
        }
        public void BeginHierarchyDrag(string id){if(Session?.Document.Find(id)!=null)status.text=GameText.Get("IslandBuildingEditor.BeginHierarchyDrag");}
        public void EndHierarchyDrag(){}
        public void MoveHierarchyNode(string id,string parent)=>Run(()=>{var source=Session.Document.Require(id);var target=Session.Document.Find(parent);var policy=HandlerFor(target);if(policy!=null&&!policy.AcceptsChild(target,source))throw new InvalidOperationException(GameText.Get("IslandBuildingEditor.MoveHierarchyNode.message"));if((source.parentId??"")== (parent??""))return;Session.Execute(GameText.Get("IslandBuildingEditor.MoveHierarchyNode.message2"),doc=>doc.Reparent(id,parent));SelectedId=id;status.text=GameText.Get("IslandBuildingEditor.MoveHierarchyNode.message3");});
        readonly Stack<IslandHierarchyRow> spareHierarchyRows = new();
        private readonly Dictionary<string, IslandHierarchyRow> hierarchyRows = new Dictionary<string, IslandHierarchyRow>();
        BuildingSession hierarchySession;
        int hierarchyRevision = -1;
        string hierarchySelection;

        private void RefreshHierarchy()
        {
            if (!hierarchyPanel.activeSelf || Session == null)
            {
                return;
            }
            if (hierarchySession != Session)
            {
                expandedHierarchy.Clear();
                revealHierarchySelection = true;
            }
            bool reveal = revealHierarchySelection || hierarchySelection != SelectedId;
            if (!reveal && !hierarchyDirty && hierarchyRevision == Session.Revision)
            {
                return;
            }
            BuildingDocument doc = Session.Document;
            if (reveal)
            {
                for (BuildingNode buildingNode = doc.Find(doc.Find(SelectedId)?.parentId); buildingNode != null; buildingNode = doc.Find(buildingNode.parentId))
                {
                    expandedHierarchy.Add(buildingNode.id);
                }
                if (revealHierarchySelection && SelectedId != null)
                {
                    expandedHierarchy.Add(SelectedId);
                }
            }
            HashSet<string> visible = new HashSet<string>();
            int index = 0;
            Row("", GameText.Get("IslandBuildingEditor.RefreshHierarchy"), islandMark, 0, branch: false);
            Children("", 1);
            string[] array = hierarchyRows.Keys.Where((string key) => !visible.Contains(key)).ToArray();
            foreach (string key2 in array)
            {
                IslandHierarchyRow islandHierarchyRow = hierarchyRows[key2];
                islandHierarchyRow.gameObject.SetActive(false);
                if (spareHierarchyRows.Count < 64) spareHierarchyRows.Push(islandHierarchyRow);
                else Destroy(islandHierarchyRow.gameObject);
                hierarchyRows.Remove(key2);
            }
            hierarchySession = Session;
            hierarchyRevision = Session.Revision;
            hierarchySelection = SelectedId;
            hierarchyDirty = (revealHierarchySelection = false);
            if (reveal && SelectedId != null && hierarchyRows.TryGetValue(SelectedId, out var value))
            {
                RevealHierarchyRow(value);
            }
            void Children(string parent, int depth)
            {
                BuildingNode[] array2 = doc.Children(parent).Where(Listed).OrderByDescending(IsContainer)
                    .ToArray();
                var dictionary = (from n in array2
                    where !IsContainer(n) && !doc.Children(n.id).Any()
                    group n by (n.Type, n.AssetId) into g
                    where g.Count() >= 3
                    select g).ToDictionary(g => g.Key, g => g.ToArray());
                BuildingNode[] array3 = array2;
                foreach (BuildingNode buildingNode2 in array3)
                {
                    if (dictionary.TryGetValue((buildingNode2.Type, buildingNode2.AssetId), out var value2) && !IsContainer(buildingNode2) && !doc.Children(buildingNode2.id).Any())
                    {
                        if (value2[0] == buildingNode2)
                        {
                            string text = "collection/" + parent + "/" + buildingNode2.Type + "/" + buildingNode2.AssetId;
                            if (reveal && value2.Any((BuildingNode n) => n.id == SelectedId))
                            {
                                expandedHierarchy.Add(text);
                            }
                            Sprite icon2 = HierarchyIcon(buildingNode2);
                            Row(text, $"{DisplayName(buildingNode2)}   ×{value2.Length}", icon2, depth, branch: true, collection: true);
                            if (expandedHierarchy.Contains(text))
                            {
                                for (int k = 0; k < value2.Length; k++)
                                {
                                    Row(value2[k].id, $"{DisplayName(buildingNode2)} · {k + 1}", icon2, depth + 1, branch: false);
                                }
                            }
                        }
                    }
                    else
                    {
                        bool flag = (IsContainer(buildingNode2) || AreaNode.Selection(doc, buildingNode2) != buildingNode2) && doc.Children(buildingNode2.id).Any(Listed);
                        Row(buildingNode2.id, DisplayName(buildingNode2), HierarchyIcon(buildingNode2), depth, flag);
                        if (flag && expandedHierarchy.Contains(buildingNode2.id))
                        {
                            Children(buildingNode2.id, depth + 1);
                        }
                    }
                }
            }
            bool Listed(BuildingNode node)
            {
                return AreaNode.Selection(doc, node) != node || SelectableNodeId(node.id) == node.id;
            }
            void Row(string id, string title, Sprite icon, int depth, bool branch, bool collection = false)
            {
                if (!hierarchyRows.TryGetValue(id, out var value3))
                {
                    value3 = spareHierarchyRows.Count > 0 ? spareHierarchyRows.Pop() :
                        Instantiate(rowTemplate, hierarchyContent).GetComponent<IslandHierarchyRow>();
                    if (collection)
                    {
                        value3.BindCollection(this, id);
                    }
                    else
                    {
                        value3.Bind(this, id);
                    }
                    hierarchyRows.Add(id, value3);
                    value3.gameObject.SetActive(true);
                }
                visible.Add(id);
                if (value3.transform.GetSiblingIndex() != ++index)
                {
                    value3.transform.SetSiblingIndex(index);
                }
                value3.Show(title, icon, depth, branch, expandedHierarchy.Contains(id), id == SelectedId);
            }
        }

        HandbookItemGrid inventoryGrid;
        public void BuildInventoryMenu()=>ShowInventoryChoices(_=>true,definition=>BeginPlacement(definition.id), allowSceneDrop:true);
        public void ShowInventoryChoices(Func<BuildingDefinition,bool> filter,Action<BuildingDefinition> choose, IEnumerable<BuildingDefinition> source=null, bool allowSceneDrop=false)
        {
            catalogAllowsDrop = allowSceneDrop;
            inventoryFilter = filter;
            inventoryChoose = choose;
            inventorySource = source ?? catalog.Creatable;
            if (inventorySearch) inventorySearch.SetTextWithoutNotify(string.Empty);
            PopulateInventory();
        }

        internal void PopulateInventory()
        {
            if (inventorySource == null) return;
            string query = inventorySearch ? inventorySearch.text.Trim() : string.Empty;
            var choices = inventorySource.Where(definition => Available(definition) && (!catalogAllowsDrop || definition.CanPlaceFromHandbook) && inventoryFilter(definition) &&
                (definition.displayName.IndexOf(query,StringComparison.OrdinalIgnoreCase) >= 0 ||
                 definition.id.IndexOf(query,StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
            inventoryGrid ??= new HandbookItemGrid(inventoryScroll,CatalogCard);
            inventoryGrid.SetItems(choices,BindCatalogCard,catalogAllowsDrop ? HandbookFeature.Bookmark : null);
        }

        void BindCatalogCard(ItemChoiceCard card, BuildingDefinition definition)
        {
            card.name = "Create " + definition.id;
            if (card.TryGetComponent<CatalogCardDrag>(out var drag))
            {
                if (catalogAllowsDrop) drag.Bind(definition,this,inventoryScroll);
                else drag.enabled = false;
            }
            card.Bind(definition,() => inventoryChoose(definition), !FreeConstruction);
        }

        void HighlightBookItem(string id) => inventoryGrid?.Highlight(id);
        void ShowInventoryCategory(string tag)
        {
            if (HandbookFeature.Scope!=null) { HandbookFeature.OpenPage(tag); return; }
            indexOpen = false;
            if (!CanOpenInventory(Session?.Document.Find(SelectedId))) return;
            if (inventoryPanel.activeSelf && scopedInventoryId != null && scopedInventoryId == SelectedId)
            {
                if (recentCatalog)
                {
                    var scope = Session.Document.Find(scopedInventoryId);
                    ToolsFeature.CloseInventoryPanels();
                    ToolsFeature.OpenScopedInventory(scope,tag);
                    return;
                }
                inventoryCategory = tag;
                PopulateInventory();
                categorySidebar.Present(scopedCategories, inventoryCategory);
                Refresh();
                return;
            }
            placing = false;
            inventoryCategory = tag;
            recentCatalog = false;
            ShowInventoryChoices(definition => definition.HasTag(tag), definition => BeginPlacement(definition.id), allowSceneDrop:true);
            inventoryPanel.SetActive(true);
            Refresh();
        }

        internal void Refresh()
        {
            if (!HandbookOpen && scopedInventoryId != null && scopedInventoryId != SelectedId) ToolsFeature.CloseInventoryPanels();
            if(!CanOpenInventory(Session?.Document.Find(SelectedId))){inventoryPanel.SetActive(false);replacePanel.SetActive(false);}
            if(!panel||!editing)return;var node=Session?.Document.Find(SelectedId);AreaContextFeature.PresentAreaContext(node);ordinaryProperties.Present(this);Editors.Present(node,Session?.Document);if(propertiesPanel!=ordinaryProperties.gameObject)ordinaryProperties.gameObject.SetActive(false);propertiesPanel.SetActive(!placing&&node!=null&&!(node is AreaLayerNode)&&(HandlerFor(node)?.ShowProperties(node)??true)&&!Editors.IsEditing);bool scopedCatalogOpen = inventoryPanel.activeSelf && scopedInventoryId != null;categoriesPanel.SetActive(!placing && inventoryPanel.activeSelf && (node==null || scopedCatalogOpen));categorySidebar.Present(scopedCatalogOpen ? scopedCategories : null, inventoryCategory);bool docked = propertiesPanel == ordinaryProperties.gameObject && ordinaryProperties.HasActionDock;
            selectionActions.SetActive(!docked&&!placing&&node!=null&&!scopedCatalogOpen&&!Editors.IsEditing);
            if(node==null) replacePanel.SetActive(false);bool canAdd=CanAddChildren(node);replaceToggle.gameObject.SetActive(CanOpenInventory(node));replaceToggle.interactable=node is ItemNode||canAdd;replaceToggle.GetComponentInChildren<Text>().text=canAdd?GameText.Get("IslandBuildingEditor.Refresh"):GameText.Get("ui.replace");selection.text=node==null?GameText.Get("ui.noSelection"):DisplayName(node);Editors.PresentActions(node);
            if(selectionIcon){var definition=SelectedItemDefinition;selectionIcon.sprite=definition?definition.icon:HandlerFor(node)?.Icon;selectionIcon.enabled=selectionIcon.sprite;}
            ToolsFeature.RefreshToolControls(node);
            HandbookFeature.PresentHandbook();
            if (docked && node != null) ordinaryProperties.ShowActions(replaceToggle.gameObject.activeSelf && replaceToggle.interactable,
                canAdd, placeSame && placeSame.gameObject.activeSelf, DefinitionForNode(node), node is GroupNode);
            RefreshHierarchy();duplicate.interactable=CanDuplicate(node);delete.interactable=group.interactable=node!=null;ungroup.interactable=node?.GetType()==typeof(GroupNode);
            if(node==null){ClearGroupHandle();if(transformHandles)transformHandles.Refresh(sceneCamera,null);return;}
            var item=node as SpatialNode;var position=item!=null?item.transform.position:Session.Document.Center(node.id);
            if (node is GroupNode && Session.Document.ItemsIn(node.id).Any()) ShowGroupHandle(node.id,position);
            else ClearGroupHandle();
            if (transformHandles)
            {
                bool wall = IsWallMounted(node);
                var mode = SelectionTransformHandles.ModeFor(node, wall);
                bool show = !VinesFeature.Active && !placing && !ordinaryProperties.OutlineEditorOpen && node is SpatialNode &&
                    !UsesAnchors(node) && (HandlerFor(node)?.ShowTransformHandles(node) ?? true) && !Editors.IsEditing;
                var handles = show && SelectedObject ? SelectedObject.GetComponent<NodeView>()?.FixedProfiles : null;
                var surface = handles ? handles.HandleSurface : null;
                if(show && node is ItemNode plant && plant.Has<ClimbingVinePart>() && SelectedObject)
                    surface=SelectedObject.GetComponentInChildren<ClimbingVine>()?.GetComponent<MeshRenderer>();
                transformHandles.Refresh(sceneCamera,show ? SelectedObject : null,mode,
                    rendererFilter: surface ? r => r == surface : null,
                    constraint: wall ? target => ConstrainManipulation(node,target) : null,
                    enableRotation: !wall,revealOnApproach: !wall && !surface,rotationOnly: node is HouseNode);
            }
            nameField.SetTextWithoutNotify(DisplayName(node));x.SetTextWithoutNotify(position.x.ToString("0.##",CultureInfo.InvariantCulture));y.SetTextWithoutNotify(position.y.ToString("0.##",CultureInfo.InvariantCulture));z.SetTextWithoutNotify(position.z.ToString("0.##",CultureInfo.InvariantCulture));yaw.SetTextWithoutNotify((item!=null?item.transform.yaw:node is AreaNode area?area.heading:0).ToString("0.##",CultureInfo.InvariantCulture));scale.SetTextWithoutNotify((item!=null?item.transform.scale:1).ToString("0.##",CultureInfo.InvariantCulture));scale.interactable=HandlerFor(node)?.AllowScale(node)??true;
        }
        void ShowGroupHandle(string id,Vector3 center)
        {
            if(groupHandle&&groupHandle.GetComponent<NodeView>().Id!=id)ClearGroupHandle();
            if(!groupHandle)
            {
                groupHandle=new GameObject("Group center handle");groupHandle.transform.SetParent(content,false);groupHandle.AddComponent<NodeView>().Bind(id,"");
                var collider=groupHandle.AddComponent<BoxCollider>();collider.center=new Vector3(0,.18f,0);collider.size=new Vector3(2.2f,.5f,2.2f);
                var line=groupHandle.AddComponent<LineRenderer>();line.useWorldSpace=false;line.loop=true;line.positionCount=48;line.startWidth=line.endWidth=.13f;
                handleMaterial=new Material(Shader.Find("Sprites/Default"));line.sharedMaterial=handleMaterial;line.startColor=line.endColor=new Color(1,.8f,.2f);
                for(int i=0;i<line.positionCount;i++){float a=i*Mathf.PI*2/line.positionCount;line.SetPosition(i,new Vector3(Mathf.Cos(a)*1.1f,.2f,Mathf.Sin(a)*1.1f));}
            }
            groupHandle.transform.position=center;
        }
        void ClearGroupHandle(){if(groupHandle){groupHandle.SetActive(false);Destroy(groupHandle);groupHandle=null;}if(handleMaterial){Destroy(handleMaterial);handleMaterial=null;}}
        private readonly HashSet<string> expandedHierarchy = new HashSet<string>();

        private bool hierarchyDirty;

        private bool revealHierarchySelection;

        private ScrollRect hierarchyScroll;

        private Sprite islandMark;

        private Sprite groupMark;

        private Sprite itemMark;

        private void BindHierarchy()
        {
            hierarchyScroll = hierarchyPanel.GetComponentInChildren<ScrollRect>(true);
            islandMark = BuildActionIcon.SpriteFor(BuildActionIcon.Action.Pin);
            groupMark = BuildActionIcon.SpriteFor(BuildActionIcon.Action.Layers);
            itemMark = BuildActionIcon.SpriteFor(BuildActionIcon.Action.House);
            hierarchyToggle.onClick.AddListener(delegate
            {
                bool active = !hierarchyPanel.activeSelf;
                ToolsFeature.CloseInventoryPanels();
                hierarchyPanel.SetActive(active);
                revealHierarchySelection = active;
                Refresh();
            });
        }

        internal void SelectHierarchyRow(string id)
        {
            SelectedId = id;
            Refresh();
        }

        internal void ToggleHierarchyBranch(string id)
        {
            if (!expandedHierarchy.Remove(id))
            {
                expandedHierarchy.Add(id);
            }
            hierarchyDirty = true;
            RefreshHierarchy();
        }

        private Sprite HierarchyIcon(BuildingNode node)
        {
            BuildingDefinition buildingDefinition = ToolsFeature.RepeatDefinition(node);
            if ((bool)buildingDefinition && (bool)buildingDefinition.icon)
            {
                return buildingDefinition.icon;
            }
            if (node is HouseFloorNode { index: -1 } || node is AreaLayerNode { kind: AreaLayerKind.Exterior })
            {
                return islandMark;
            }
            if (node is HouseFloorNode || node is GroupNode)
            {
                return groupMark;
            }
            SpecialBuildingHandler specialBuildingHandler = HandlerFor(node);
            return ((bool)specialBuildingHandler && (bool)specialBuildingHandler.Icon) ? specialBuildingHandler.Icon : itemMark;
        }

        private void RevealHierarchyRow(IslandHierarchyRow row)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(hierarchyScroll.content);
            Rect rect = hierarchyScroll.viewport.rect;
            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(hierarchyScroll.viewport, row.transform);
            float num = ((bounds.max.y > rect.yMax) ? (rect.yMax - bounds.max.y) : ((bounds.min.y < rect.yMin) ? (rect.yMin - bounds.min.y) : 0f));
            float num2 = hierarchyScroll.content.rect.height - rect.height;
            if (!(num2 <= 0f) && num != 0f)
            {
                hierarchyScroll.StopMovement();
                hierarchyScroll.verticalNormalizedPosition = Mathf.Clamp01(hierarchyScroll.verticalNormalizedPosition - num / num2);
            }
        }
        [SerializeField] internal Toggle autoAlignment;
        internal bool HasAlignmentMatch => AlignmentFeature.HasAlignmentMatch;
        public bool AutoAlignmentEnabled => !FreeHand && autoAlignment && autoAlignment.isOn;

        public Vector3 AlignOnGround(Vector3 position, string movingId, bool useFootprint,
            IEnumerable<Vector3> otherPoints = null, Vector3 direction = default)
        {
            AlignmentFeature.ClearGuides();
            if(useFootprint && houseGrid && !FreeHand && Session?.Document.Find(movingId) is HouseNode)return GridPosition(position);
            if(useFootprint && frame!=null && Session?.Document.Find(movingId) is ItemNode item && !IsWallMounted(item) &&
                OnGrid(item.parentId,ref position,catalog.Find(item.itemId),item.dimensions*item.transform.scale,
                    item.transform.yaw-frame.transform.yaw)) return position;
            if (!AutoAlignmentEnabled || !sceneCamera || Session == null) return position;

            var document = Session.Document;
            var moving = document.Find(movingId);
            if (IsWallMounted(moving)) return position;
            return AlignmentFeature.Align(sceneCamera, document, objects, position, movingId, useFootprint,
                otherPoints, direction, dragging && movingId == dragId);
        }

        void OnGUI()
        {
            if (editing && !FreeHand) BuildLatticeController.DrawLattice(sceneCamera, frame, floorBlocks, FindDefinition, Pitch);
            VinesFeature.DrawVineBrush();
            DrawConnectionPoints();
            ItemShapesFeature.DrawHeights();
            ItemShapesFeature.DrawItemShape();
            Handles.Draw();
            if(Event.current.type==EventType.Repaint && sceneCamera && TryGetHouseCenter(out var houseCenter))
            {
                CurveScreenHandles.Draw(sceneCamera,houseCenter,new Color(1f,.75f,.2f),10f);
                objectHeight.Draw(sceneCamera,houseCenter,dragging && raisingObject);
            }
            if(editing && !placing && sceneCamera && groupHandle && Event.current.type==EventType.Repaint)
                objectHeight.Draw(sceneCamera,groupHandle.transform.position+Vector3.up*.2f,dragging && raisingObject);
            if (editing && AutoAlignmentEnabled && sceneCamera) AlignmentFeature.Draw(sceneCamera);
        }

        internal string activeAreaId;
        internal bool areaIndoors;
        internal GameObject areaBar;
        internal void FollowBoardwalkEndpoints(BuildingDocument doc,BoardwalkNode path,int edited,
            Vector3 socketDelta,bool movingSocket)
        {
            int last=path.points.Count-1;
            var resolver=CreateAnchorResolver(doc);
            var knots=resolver.LocalPoints(path);
            if(movingSocket)
                knots[edited]+=Quaternion.Euler(0,-path.transform.yaw,0)*socketDelta/path.transform.scale;

            var original=(BoardwalkNode)Session.Document.Require(path.id);
            List<Vector3> oldKnots=null;
            string driven=null;
            void Follow(int end)
            {
                var link=path.points[end].target;
                if(link?.anchor!="socket" || original.points[end].target is not {anchor:"socket"} prior ||
                    prior.targetId!=link.targetId || prior.pointId!=link.pointId)return;
                var target=doc.Require(link.targetId);
                for(var node=target;node!=null;node=doc.Find(node.parentId))
                    if(node is HouseNode or AreaNode){target=node;break;}
                if(target.id==driven)return;

                bool dragged=movingSocket && end==edited;
                var approach=PathAnchorResolver.EndpointApproach(path,knots,end);
                if(!dragged)
                {
                    oldKnots??=Anchors.LocalPoints(original);
                    var previous=PathAnchorResolver.EndpointApproach(original,oldKnots,end);
                    if(previous.normalized==approach.normalized)return;
                }
                var forward=resolver.SocketForward(link);
                float yaw=0;
                if(!path.IsRailing && (!dragged || socketDelta.x!=0 || socketDelta.z!=0) &&
                    approach.sqrMagnitude>1e-10f && forward.sqrMagnitude>1e-10f && !doc.IsInside(path.id,target.id))
                    yaw=Vector3.SignedAngle(forward,approach,Vector3.up);
                var delta=dragged ? socketDelta : Vector3.zero;
                if(delta==Vector3.zero && Mathf.Abs(yaw)<.0001f)return;
                // A rigid house can follow only one entrance at a time. Give the dragged end priority.
                driven=target.id;
                var pivot=resolver.SocketPoint(link);
                var turn=Quaternion.Euler(0,yaw,0);
                Vector3 Move(Vector3 p)=>pivot+delta+turn*(p-pivot);
                if(target is AreaNode)doc.TransformGroup(target.id,Move(doc.Center(target.id)),yaw,1);
                else
                {
                    var pose=doc.World(target.id);
                    ApplyPose(doc,target,new(Move(pose.Position),pose.Yaw+yaw,pose.Scale));
                }
            }
            Follow(edited==last ? last : 0);
            Follow(edited==last ? 0 : last);
        }

        internal void ShowSocketMove(BuildingDocument preview,bool restore,HashSet<BoardwalkViewCurrent> dragViews=null,BuildingDocument previousPreview=null,string editedPath=null)
        {
            var moved=new HashSet<string>();
            foreach(var item in preview.nodes.OfType<SpatialNode>())
                if((previousPreview ?? Session.Document).Find(item.id) is SpatialNode original &&
                    (original.transform.position!=item.transform.position || original.transform.yaw!=item.transform.yaw || original.transform.scale!=item.transform.scale ||
                    item is ItemNode current && original is ItemNode prior && (current.dimensions != prior.dimensions || current.Get<CurtainPart>()?.windowId != null && current.id == dragId)))
                    moved.Add(item.id);
            foreach(var id in moved.OrderBy(id=>Depth(preview,preview.Require(id))))
                if(objects.TryGetValue(id,out var root))
                {
                    var layout=restore ? Session.Document : preview;
                    var node=(SpatialNode)layout.Require(id);
                    var pose=node.transform;
                    root.transform.SetPositionAndRotation(pose.position,Quaternion.Euler(0,pose.yaw,0));
                    float parentScale=root.transform.parent ? root.transform.parent.lossyScale.x : 1f;
                    root.transform.localScale=(node is ItemNode item ? item.dimensions : Vector3.one)*(pose.scale/Mathf.Max(.001f,parentScale));
                }
            var doc=restore?Session.Document:preview;
            var resolver=CreateAnchorResolver(doc);
            var paths=doc.nodes.OfType<BoardwalkNode>().ToArray();
            var connected=paths.Where(p=>!p.IsRailing && (moved.Contains(p.id) ||
                p.points.Any(k=>k.target!=null && moved.Contains(k.target.targetId)))).Select(p=>p.id).ToHashSet();
            if(editedPath!=null)connected.Add(editedPath);
            BuildCurveEdgesController.ExpandConnectedDecks(paths,connected);
            moved.UnionWith(connected);
            var following=EdgeRefit.PathsFollowing(paths,moved);
            var affected=paths.Where(p=>following.Contains(p.id) || moved.Contains(p.id));
            if (dragViews==null) PreviewBoardwalks(doc,affected);
            else foreach (var path in affected)
            {
                if (!objects.TryGetValue(path.id,out var root)) continue;
                var view=root.GetComponentInChildren<BoardwalkViewCurrent>(true);
                if (!view) continue;
                dragViews.Add(view);
                view.PreviewMove(path,doc,resolver);
            }
            foreach(var stair in doc.nodes.OfType<BezierStairNode>())
                if((moved.Contains(stair.id) || moved.Contains(stair.startAnchor?.hostId) || moved.Contains(stair.endAnchor?.hostId)) &&
                    objects.TryGetValue(stair.id,out var root))HandlerFor(stair)?.SyncView(stair,root,doc,resolver);
        }

        internal void PreviewSocketMove(BuildingDocument preview,string editedPath)
        {
            CurveEdgesFeature.ResolveBuildingConnections(preview);
            ShowSocketMove(preview,false,editedPath:editedPath);
        }

        // A moving branch also changes the width and position of the opening on its parent deck.

        // The same catalog, pose solver, preview, undo and save as manual placement.
        internal void ShowPlan(string key)
    {
        if(key=="lesson-supper")BeginSupper();
        else if(key=="sunken-court")BeginPlacement(SunkenTerrace.DeckId,WorkshopForm.Court);
        else BeginPlacement(key);
    }

    [SerializeField] WorkshopCatalog workshopCatalog;
        internal WorkshopCatalog GalleryCatalog => workshopCatalog ? workshopCatalog :
            workshopCatalog = Resources.Load<WorkshopCatalog>("PearlTide/WorkshopCatalog");
        static void UseSprite(RawImage image,Sprite icon)
        {
            var rect=icon.rect;
            var tex=icon.texture;
            image.texture=tex;
            image.uvRect=new Rect(rect.x/tex.width,rect.y/tex.height,rect.width/tex.width,rect.height/tex.height);
        }
        internal bool HandbookOpen => HandbookFeature.Scope != null && inventoryPanel.activeSelf;

        internal Button handbook, sections, recentPage, options, returnFromDetail;
        internal bool optionsOpen, indexOpen;
        internal bool PointerInsideHandbook(Vector2 pointer)
        {
            if (!inventoryPanel.activeInHierarchy) return false;
            var canvas = inventoryPanel.GetComponentInParent<Canvas>().rootCanvas;
            return RectTransformUtility.RectangleContainsScreenPoint((RectTransform)inventoryPanel.transform,
                pointer,canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera);
        }
        internal readonly List<HandbookShortcut> footerCategories = new();
        internal List<HandbookShortcut> visibleCategories;

        internal readonly Dictionary<int,HashSet<string>> shortcutSections = new();
        internal int indexedCatalogVersion = -1;

        internal int PresentCategories(BuildingNode node, HouseFloorNode floor, List<HandbookShortcut> buttons,
            Transform parent, System.Action<string> open)
        {
            var available = HandbookFeature.AvailableShortcutSections(floor);
            var tags = HandbookFeature.ShortcutTags(node,floor);
            string fallback = node == null ? "architecture" : floor != null && floor.index >= 0 ? "interior" : "terrace";
            var categories = categorySidebar.Shortcuts(tags,available).ToList();
            if (categories.Count == 0 && areaIndoors) categories.AddRange(categorySidebar.Shortcuts(new[] { "interior" },available));
            if (categories.Count == 0) categories.AddRange(categorySidebar.Shortcuts(new[] { fallback },available));
            if (categories.Count == 0 && categorySidebar.FirstAvailable(available,"buildings-and-platforms") is string first)
                categories.Add(first);
            for (int i = 0; i < categories.Count; i++)
            {
                if (i == buttons.Count) buttons.Add(categorySidebar.AddShortcut(parent,i,open));
                var tag = categories[i];
                buttons[i].Show(tag,categorySidebar.Caption(tag),categorySidebar.Icon(tag));
            }
            for (int i = categories.Count; i < buttons.Count; i++) buttons[i].gameObject.SetActive(false);
            visibleCategories = buttons;
            return categories.Count;
        }

        internal void OpenCategoryShortcut(string tag, BuildingNode structure = null)
        {
            if (!HandbookOpen && structure != null && GetComponent<HouseBuildingHandler>()?.UI is HouseEditorUI house && house.BuildingMode)
            {
                HandbookFeature.StartBook(StructureBookFloor(structure)?.id);
                HandbookFeature.ReturnToStructure(structure.id);
                house.EndBuildingMode();
            }
            HandbookFeature.OpenPage(tag);
        }

        internal HouseFloorNode StructureBookFloor(BuildingNode structure) =>
            HousePlacement.StructureBookFloor(Session.Document,structure);

        internal bool HandleHandbookEscape() =>
            UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true && ToolsFeature.CancelBuildOperation();

        internal static Button PaperButton(Button template, Transform parent, string caption, UnityEngine.Events.UnityAction action)
        {
            var button = Instantiate(template, parent, false);
            button.name = caption;
            button.onClick = new Button.ButtonClickedEvent();
            if (action != null) button.onClick.AddListener(action);
            button.interactable = true;
            button.gameObject.SetActive(true);
            Caption(button, caption);
            return button;
        }

        internal static void Caption(Button button, string value)
        {
            var label = button.GetComponentInChildren<Text>(true);
            label.text = value;
            var rect = label.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(4,1);
            rect.offsetMax = new Vector2(-4,-1);
            label.alignment = TextAnchor.MiddleCenter;
        }

        internal static void TopLeft(Component item, float x, float y, float width, float height)
        {
            var rect = (RectTransform)item.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        internal BuildingRightPanelStack rightPanels;

        internal void RegisterRightPanel(GameObject view, BuildingPanelRow row, int order = 0)
        {
            if (!rightPanels)
                rightPanels = panel.GetComponent<BuildingRightPanelStack>() ?? panel.AddComponent<BuildingRightPanelStack>();
            rightPanels.Register((RectTransform)view.transform,row,order);
        }

        internal void RefreshPathShortcuts(CurvePathTool path)
        {
            if (handbook && path.IsEditing && !placing) HandbookFeature.PresentHandbook();
        }
        internal Image unsavedMark;
        internal OutlineEditTool ItemOutlineTool => ItemShapesFeature.Outline;
        internal void RefreshOutlineEditMode()
        {
            ItemShapesFeature.ResetItemShape();
            ClearSelectionHandles();
            Refresh();
        }
        [Header("Placement feedback")]
        [SerializeField, Range(0, 1.5f)] internal float landingStrength = 1f;
        internal readonly List<Landing> landings = new();
        internal readonly HashSet<string> queuedLandings = new();

        internal sealed class Landing
        {
            public string id;
            public float age, duration;
            public Vector3 foot;
            public bool house;
            public readonly List<Piece> parts = new();
        }

        internal sealed class Piece
        {
            public MeshRenderer source;
            public MeshFilter filter;
            public Material[] materials;
            public MaterialPropertyBlock props;
            public float delay, lift;
        }

        internal static void Restore(Landing shot)
        {
            foreach(var part in shot.parts) if(part.source) part.source.forceRenderingOff=false;
        }
        readonly List<HouseBlockNode> frames = new();
        internal readonly List<HouseBlockNode> floorBlocks = new();
        internal HouseBlockNode frame;
        internal string reference, roomScope;
        internal int roomLevel;
        HouseBuildingHandler houseTool;
        internal const float Pitch=.5f;
        bool houseGrid;
        // Path endpoints use world XZ, independently of the last indoor floor.
        internal bool PathGrid { get; private set; } = true;
        internal bool SnapPathEnds => PathGrid && !FreeHand;
        bool PathContext => placing
            ? FindDefinition(placingId) is BoardwalkDefinition or BezierStairDefinition
            : Session?.Document.Find(SelectedId) is BoardwalkNode or BezierStairNode;

        internal Vector3 PathEndpoint(Vector3 p)
        {
            if(!SnapPathEnds)return p;
            return GridPosition(p);
        }
        static Vector3 GridPosition(Vector3 p)
        {
            p.x=Mathf.Round(p.x/Pitch)*Pitch;
            p.z=Mathf.Round(p.z/Pitch)*Pitch;
            return p;
        }

        internal static bool FreeHand => Keyboard.current?.altKey.isPressed==true;
        internal static Vector3 LocalPoint(HouseBlockNode b,Vector3 p) =>
            Quaternion.Euler(0,-b.transform.yaw,0)*(p-b.transform.position);
        static bool Equivalent(HouseBlockNode a,HouseBlockNode b)
        {
            var delta=LocalPoint(a,b.transform.position);
            return Mathf.Abs(Mathf.DeltaAngle(4*a.transform.yaw,4*b.transform.yaw))<.1f &&
                Mathf.Abs(delta.x-Mathf.Round(delta.x/Pitch)*Pitch)<.001f &&
                Mathf.Abs(delta.z-Mathf.Round(delta.z/Pitch)*Pitch)<.001f;
        }
        // Remember the chosen frame by stable ID across undo, movement and world rebuilds.
        internal string LatticeName
        {
            get
            {
                frame=null;
                if(GalleryFeature.IsReplacing)return null;
                if(!editing||Session==null||HandbookOpen||optionsOpen)return null;
                if(!houseTool)houseTool=GetComponent<HouseBuildingHandler>();
                if(houseTool && houseTool.UI is HouseEditorUI { HouseFinishesOpen:true })return null;
                if(!placing && Session.Document.Find(SelectedId) is HouseNode && !Editors.IsEditing && QuickMode)
                {
                    return houseGrid?"网格 0.5 m  ›":"网格关  ›";
                }
                if(PathContext)return PathGrid?"端点网格 0.5 m  ›":"端点网格关  ›";
                var nav=houseTool?houseTool.houseNavigation:null;
                if(!nav||nav.HouseId==null||nav.Level<0||houseTool.IsEditing)return null;
                frames.Clear();floorBlocks.Clear();
                if(roomScope!=nav.HouseId||roomLevel!=nav.Level)
                {
                    roomScope=nav.HouseId;roomLevel=nav.Level;reference=null;
                }
                var anchor=Session.Document.Find(SelectedId) as SpatialNode;
                float best=float.PositiveInfinity;
                int index=-1;
                foreach(var node in Session.Document.Children(roomScope))
                {
                    if(node is not HouseBlockNode block||block.floorIndex!=roomLevel)continue;
                    floorBlocks.Add(block);
                    bool duplicate=false;
                    foreach(var prev in frames)if(Equivalent(block,prev)){duplicate=true;break;}
                    if(duplicate)continue;
                    float dist=anchor==null?0:(anchor.transform.position-block.transform.position).sqrMagnitude;
                    if(block.id==reference||reference==null&&dist<best){index=frames.Count;best=dist;}
                    frames.Add(block);
                }
                if(frames.Count==0)return null;
                if(index<0&&reference!="")index=0;
                if(index<0)return "网格关   ›";
                frame=frames[index];reference=frame.id;
                return "网格 "+(frames.Count>1?((char)('A'+index)).ToString()+"   ":"")+"0.5 m   ›";
            }
        }
        internal void CycleLattice()
        {
            if(LatticeName==null)return;
            if(!placing && Session.Document.Find(SelectedId) is HouseNode){houseGrid=!houseGrid;return;}
            if(PathContext)
            {
                PathGrid=!PathGrid;
                if(PathGrid && !placing && HandlerFor(Session.Document.Find(SelectedId)) is CurvePathBuildingHandler path && !path.IsEditing)
                    path.ResumePointEditing();
                return;
            }
            int next=frames.IndexOf(frame)+1;
            reference=next<frames.Count?frames[next].id:"";
            _=LatticeName;
        }

        // An odd number of cells straddles a cell centre, an even number a grid line.
        // Small clearances (e.g. between dining chairs) belong inside the footprint.
        internal static Vector2 GridOffset(Vector2 size,float yaw)
        {
            int quarter=Mathf.RoundToInt(yaw/90f);
            if(Mathf.Abs(Mathf.DeltaAngle(yaw,quarter*90f))>.01f)return Vector2.zero;
            static float Offset(float span) =>
                (Mathf.CeilToInt(span/Pitch-.001f)&1)==0 ? 0 : Pitch*.5f;
            var offset=new Vector2(Offset(size.x),Offset(size.y));
            return (quarter&1)==0 ? offset : new Vector2(offset.y,offset.x);
        }

        bool OnGrid(string parent,ref Vector3 point,BuildingItemDefinition definition,Vector3 dimensions,float relativeYaw)
        {
            if(!UsesRoomGrid(parent))return false;
            var q=LocalPoint(frame,point);
            var offset=definition ? GridOffset(definition.Footprint(dimensions),relativeYaw) : Vector2.zero;
            q.x=Mathf.Round((q.x-offset.x)/Pitch)*Pitch+offset.x;
            q.z=Mathf.Round((q.z-offset.y)/Pitch)*Pitch+offset.y;
            point=frame.transform.position+Quaternion.Euler(0,frame.transform.yaw,0)*q;
            return true;
        }
        internal void DrawPathGrid(Vector3 center)
        {
            if(!SnapPathEnds || !sceneCamera || Event.current.type!=EventType.Repaint)return;
            var matrix=GUI.matrix;
            var color=GUI.color;
            center=PathEndpoint(center);
            for(int axis=0;axis<2;axis++)
            {
                var step=(axis==0?Vector3.right:Vector3.forward)*Pitch;
                var span=(axis==0?Vector3.forward:Vector3.right)*(Pitch*4);
                for(int i=-4;i<=4;i++)
                {
                    var p=center+step*i;
                    var a=sceneCamera.WorldToScreenPoint(p-span);
                    var b=sceneCamera.WorldToScreenPoint(p+span);
                    if(a.z<=0 || b.z<=0)continue;
                    var start=new Vector2(a.x,Screen.height-a.y);
                    var delta=new Vector2(b.x-a.x,a.y-b.y);
                    GUI.color=new Color(1,.96f,.84f,i==0?.52f:.22f);
                    GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg,start);
                    GUI.DrawTexture(new Rect(start.x,start.y,delta.magnitude,1),Texture2D.whiteTexture);
                    GUI.matrix=matrix;
                }
            }
            GUI.color=color;
        }

        internal string objectPageId;
        // Replacement creates a new node. Follow the same object across undo/redo
        // without persisting any editor navigation in the building document.
        internal readonly System.Collections.Generic.List<(string before,string after)> replacementPairs=new();
        internal bool IsReplacementSelection()
        {
            for(int i=replacementPairs.Count-1;i>=0;i--)
                if(replacementPairs[i].after==SelectedId)return true;
            return false;
        }
        internal bool objectDetails;
        internal int objectRevision;

        internal float DockScreenEdge=>ObjectDockVisible
            ?portUI.toolDock.TransformPoint(portUI.toolDock.rect.max).x:0;
        internal readonly Action[] operations=new Action[8];
        internal bool ObjectDockVisible=>portUI && portUI.toolDock && portUI.toolDock.gameObject.activeSelf;

        string lastMessage;
        float messageUntil;

        BuildDetailStrip detailStrip;
        internal IShorePlan ShorePlan;
        BuildOpeningLesson openingLesson;
        void LateUpdate()
        {
            if(editing && Session!=null && portUI && portUI.bench.activeInHierarchy && !placing && !HandbookOpen)
                (detailStrip??=new BuildDetailStrip(this)).Refresh();
            else detailStrip?.Hide();
            var boardwalk = editing ? GetComponent<BoardwalkBuildingHandler>() : null;
            PlacementPreviewFeature.RefreshSelectedOffsetGuide(boardwalk);
            if (editing && status)
            {
                if (lastMessage != status.text) { lastMessage = status.text; messageUntil = Time.unscaledTime + 5; }
                else if (!string.IsNullOrEmpty(lastMessage) && Time.unscaledTime >= messageUntil)
                { status.text = ""; lastMessage = ""; }
            }
            LandingFeature.TickLandings();
            PlacementPreviewFeature.UpdatePlacementPreview();
            if(editing && Session!=null && portUI && portUI.bench.activeInHierarchy && !HandbookOpen &&
                ShorePlan?.GuidingOpening==true)
                (openingLesson??=new BuildOpeningLesson(this)).Refresh();
            else openingLesson?.Hide();
            if (!editing || !sceneCamera || (dragging && dragPreviewStarted)) return;
            if (ActiveCurve is CurvePathBuildingHandler path && !path.Tool.HighlightWholePath) return;
            if (UsesAnchors(Session?.Document.Find(SelectedId))) return;
            var selection = SelectedObject;
            var house = GetComponent<HouseBuildingHandler>();
            var houseEditor = house ? house.UI as HouseEditorUI : null;
            if (houseEditor && houseEditor.ScopeOpen) return;
            bool highlightStructure = houseEditor && houseEditor.BuildingMode;
            if (!highlightStructure && !selection) return;

            if (!OutlineFeature.EnsureSelectionOutline()) return;
            if (highlightStructure)
            {
                foreach (var structure in houseEditor.HighlightedStructures())
                    OutlineFeature.DrawHighlightedStructure(structure, sceneCamera);
            }
            else OutlineFeature.DrawSelection(selection, sceneCamera);
        }

        void IWalkConstruction.HighlightDemolition(string id)
        {
            if (TryGetNodeObject(id,out var target) && OutlineFeature.EnsureSelectionOutline())
                OutlineFeature.DrawSelection(target.transform, sceneCamera);
        }
        internal struct PreviewPart
        {
            public Mesh mesh;
            public MeshFilter filter;
            public Matrix4x4 localMatrix;
            public bool fitPost, fitFromFoot;
            public Material[] materials;
            public MaterialPropertyBlock[] paint;
        }
        internal readonly List<PreviewPart> previewParts = new List<PreviewPart>();

        internal LineRenderer railingEdge;
        Material railingEdgeMaterial;
        internal Material CurveGuideMaterial => railingEdgeMaterial ? railingEdgeMaterial :
            railingEdgeMaterial=new Material(Shader.Find("Sprites/Default"));

        void OnDisable() { ItemShapesFeature.CancelItemShapeDrag(); LandingFeature.ClearLandings(); RotationFeature.EndHeldTurn(false); PlacementPreviewFeature.ClearSelectedOffsetGuide(); CancelCatalogRailDrag(); }

        internal bool TryPickCurveEdge(Vector2 pointer, string hitDeck, float nearestSquared,
            out BuildingNode host, out SnapCurveEdge edge, out Vector2 range, out float parameter, Camera camera = null, bool attachment = false)
        {
            host = null;
            edge = null;
            range = default;
            parameter = 0;
            foreach (var node in Session.Document.nodes)
            {
                if (hitDeck != null && node.id != hitDeck) continue;
                if (!objects.TryGetValue(node.id, out var root) || !root.activeInHierarchy) continue;
                var definition = root.GetComponent<NodeView>().Definition;
                if (!definition || !definition.edgeProvider) continue;
                var provider = definition.edgeProvider;
                var edges = attachment ? provider.AttachmentEdges(Session.Document,node,definition,Anchors)
                    : provider.RailingEdges(Session.Document,node,definition,Anchors);
                foreach (var candidate in edges)
                {
                    var viewCamera = camera ? camera : sceneCamera;
                    Vector2 section;
                    float hitT;
                    bool found = attachment
                        ? candidate.TryPickAttachment(viewCamera, pointer, ref nearestSquared, out section, out hitT)
                        : candidate.TryPick(viewCamera, pointer, ref nearestSquared, out section, out hitT);
                    if (!found) continue;
                    host = node;
                    edge = candidate;
                    range = section;
                    parameter = hitT;
                }
            }
            return edge != null;
        }

        internal void HighlightRailingEdge(SnapCurveEdge edge, Vector2 range)
        {
            PlacementPreviewFeature.PrepareRailingGuide();
            railingEdge.loop = false;
            railingEdge.startWidth = railingEdge.endWidth = .09f;
            int count = edge.SampleCount(range);
            railingEdge.positionCount = count + 1;
            for (int i = 0; i <= count; i++)
                railingEdge.SetPosition(i, edge.WorldPoint(Mathf.Lerp(range.x, range.y, i/(float)count)) + Vector3.up*.025f);
        }

        internal bool PointerInWorld(Vector2 pointer) => sceneCamera.pixelRect.Contains(pointer) &&
            !(IslandPointer.OverUI);

        internal bool TrySnapRotation()
        {
            if (!RotationFeature.CanTurnInScene()) return false;
            var doc = Session.Document;
            string parent = placementParent;
            float yaw;
            if (placing)
            {
                if (string.IsNullOrEmpty(parent) && sceneCamera && IslandPointer.current != null)
                    TryPlacementPose(FindDefinition(placingId), IslandPointer.current.position.ReadValue(), ref parent,
                        out _, out _, out _, out _);
                yaw = CatalogYaw(parent);
            }
            else
            {
                var node = doc.Require(SelectedId);
                parent = node.parentId;
                yaw = node is AreaNode area ? area.heading :
                    node is SpatialNode spatial ? spatial.transform.yaw : doc.ItemsIn(node.id).First().transform.yaw;
            }
            float reference = doc.PlacementHeading(parent) ?? 0f;
            var furniture=placing ? FindDefinition(placingId) as BuildingItemDefinition : SelectedItemDefinition;
            bool gridTurn=furniture && furniture.Footprint(Vector3.one)!=Vector2.zero && UsesRoomGrid(parent);
            if(gridTurn)
            {
                reference=frame.transform.yaw;
                if(placing)yaw=reference+catalogHeading;
            }
            float offset = Mathf.Repeat(yaw - reference, 360f);
            float nearest = Mathf.Floor(offset / 90f + .5f) * 90f;
            float correction = Mathf.DeltaAngle(offset, nearest);
            if (Mathf.Abs(correction) < .0001f) correction += 90f;
            RotationFeature.RotateBy(correction,gridTurn);
            return true;
        }

        internal bool TryEditPathCorner(Vector2 press,Vector2 release) =>
            editing && !placing && Session?.Document.Find(SelectedId) is BuildingNode node &&
            HandlerFor(node) is CurvePathBuildingHandler handler && handler.IsEditing &&
            handler.Tool.ContextCorner(press,release);
        [SerializeField] internal Button selectTool, buildingTool, boardwalkTool, furnitureTool, landscapeTool;
        [SerializeField] internal Button recentTool, placeSame;
        [SerializeField] internal InputField inventorySearch;
        Func<BuildingDefinition, bool> inventoryFilter;
        Action<BuildingDefinition> inventoryChoose;
        IEnumerable<BuildingDefinition> inventorySource;
        internal BuildCategorySidebar categorySidebar;
        internal string scopedInventoryId;
        internal string inventoryCategory;
        internal HashSet<string> scopedCategories;
        internal readonly List<string> recentItems = new List<string>();
        internal bool replacingFromCatalog;
        internal int savedState;
        internal int pendingReloadRevision = -1;
        internal BuildToolBarView toolBar;
        internal bool recentCatalog, catalogAllowsDrop;
        enum PlacementDrag { None, CatalogCard, RailingStroke }
        PlacementDrag placementDrag;
        [SerializeField] internal Toggle repeatPlacement;
        [SerializeField] internal GameObject budgetTitle;
        [SerializeField] internal RectTransform islandClock;
        [SerializeField] internal Sprite windowIcon, outdoorFurnitureIcon;
        [SerializeField] internal Color optionOn = new Color32(243,195,105,255), optionOff = new Color32(44,69,68,255);
        internal readonly Dictionary<string,bool> repeatByItem = new();
        internal bool IndoorTools => areaIndoors || ToolsFeature.ToolFloor() is HouseFloorNode f && f.index>=0;
        internal Text saveLabel;
        internal string saveCaption;
        internal bool HasUnsavedChanges => Session != null && Session.StateId != savedState;
        internal void ReportDetailReturn(string destination)
        {
            detailed=false;
            status.text=GameText.Get("IslandBuildingEditor.Tools.ReportDetailReturn")+destination+"。"+(HasUnsavedChanges ? GameText.Get("IslandBuildingEditor.Tools.ReportDetailReturn.2") : "");
        }

        internal enum BuildInteraction { Select, Place, Object, Path, Structure }

        internal CurvePathBuildingHandler ActiveCurve =>
            HandlerFor(Session?.Document.Find(SelectedId)) is CurvePathBuildingHandler path && path.IsEditing ? path : null;

        internal BuildInteraction Interaction
        {
            get
            {
                if (ActiveCurve) return BuildInteraction.Path;
                if (GetComponent<HouseBuildingHandler>()?.IsEditing == true) return BuildInteraction.Structure;
                if (Editors.IsEditing) return BuildInteraction.Path;
                if (placing) return BuildInteraction.Place;
                return SelectedId == null ? BuildInteraction.Select : BuildInteraction.Object;
            }
        }

        internal static bool HasFocusedInput()
        {
            var events=EventSystem.current;
            var selected=events ? events.currentSelectedGameObject : null;
            return selected && selected.TryGetComponent<InputField>(out var field) && field.isFocused;
        }

        internal void ReturnToHouseFloor(string floorId)
        {
            CancelDrag();
            ClearSelectionHandles();
            placing = false;
            ToolsFeature.CloseInventoryPanels();
            SelectNode(floorId);
        }

        internal void PlaceSelectedAgain()
        {
            var selected = Session?.Document.Find(SelectedId);
            var definition = ToolsFeature.RepeatDefinition(selected);
            if (!Available(definition) || !definition.canCreateDirectly) return;
            var template = new BuildingLayoutCommands.PlacementCopy(Session.Document,selected,Anchors);
            BeginPlacement(definition.id,template);
            if (placing && selected is GroupNode && Session.Document.IsInside(placementParent,selected.id))
                placementParent = selected.parentId ?? "";
        }

        internal bool HandleHistoryShortcut(Keyboard keyboard, bool editingControls = false)
        {
            if (keyboard.ctrlKey.isPressed || keyboard.leftCommandKey.isPressed || keyboard.rightCommandKey.isPressed)
            {
                bool z = keyboard.zKey.wasPressedThisFrame;
                if (keyboard.yKey.wasPressedThisFrame || (z && keyboard.shiftKey.isPressed))
                {
                    if (Session.CanRedo) Run(Session.Redo);
                }
                else if (z && !editingControls && !placing && SelectedId != null &&
                    (!Session.CanUndo || selectionState==Session.StateId && !IsReplacementSelection()) &&
                    !ordinaryProperties.OutlineEditorOpen &&
                    GetComponent<HouseBuildingHandler>()?.UI is not HouseEditorUI { ScopeOpen: true })
                {
                    SelectedId = null;
                    Refresh();
                }
                else if (z)
                {
                    if (Session.CanUndo) Run(Session.Undo);
                }
                else return false;
                return true;
            }
            return false;
        }

        internal bool IsHistoryShortcut(Keyboard keyboard) =>
            keyboard != null && (keyboard.ctrlKey.isPressed || keyboard.leftCommandKey.isPressed ||
                keyboard.rightCommandKey.isPressed) &&
            (keyboard.zKey.wasPressedThisFrame || keyboard.yKey.wasPressedThisFrame);
        internal string houseSynchronizationScope => Session?.NodeUpdateScope;
        internal int userCommitFrame = -1;
        internal int FixtureCutRevision => userCommitFrame == Time.frameCount ? Session.Revision : -1;
        internal void WithHouseSynchronization(string houseId,Action action)
        {
            var doc=Session.Document;
            bool linkedOutside=doc.nodes.OfType<BoardwalkNode>().Any(path=>!doc.IsInside(path.id,houseId) &&
                path.points.Any(k=>k.target?.anchor=="socket" && doc.IsInside(k.target.targetId,houseId)));
            Session.WithUpdateScope(linkedOutside ? null : houseId, action);
        }

        // Selection only. Plants never become physics surfaces or block placement.
        internal readonly List<(NodeView node,Renderer visual)> borderPlants=new();

        internal static int Depth(BuildingDocument doc,BuildingNode node){int depth=0;for(var p=doc.Find(node.parentId);p!=null;p=doc.Find(p.parentId))depth++;return depth;}

        internal void SyncPlatformChain(BuildingDocument document,string id)
        {
            foreach (var platform in document.PlatformChain(id)) ViewsFeature.SyncPlatformCut(document,platform.id);
        }
        // Only a completed click from the orbit camera can dismiss the tool.
        internal bool TryDismissVineBrush()
        {
            if(!editing || !VinesFeature.Active)return false;
            VinesFeature.EndVineTool();
            return true;
        }
        IEnumerable<BuildingDefinition> IWalkConstruction.BackpackCatalog => catalog.Creatable
            .Where(d => d.CanPlaceFromHandbook && Available(d));

        string IWalkConstruction.Place(Ray aim, Transform actor, BuildingDefinition definition, ref Transform first, ref Vector3 local)
        {
            if (editing || Session == null || !actor || !Available(definition) || !definition.canCreateDirectly)
                return GameText.Get("IslandBuildingEditor.WalkPlacement.Place");

            if (HandlerFor(definition.id) is IWalkPointPlacementTool custom)
                return custom.PickWalkPoint(definition, aim, actor, ref first, ref local);

            var eye = aim.origin;
            string parent = "";
            float yaw = 0;
            Vector3 point;
            Vector3 dimensions=Vector3.one;
            SuspensionAnchor[] ends = null;
            const float reach = 12f;
            if (definition.PlacementTool is { RequiredSupports: > 0 } tool)
            {
                if (!Mounts.Pick(aim, null, out var support, out var anchor) || Vector3.Distance(eye,anchor)>reach)
                    return GameText.Get("IslandBuildingEditor.WalkPlacement.Place.2");
                if (tool.RequiredSupports == 2)
                {
                    if (!first) { first = support; local = support.InverseTransformPoint(anchor); return GameText.Get("IslandBuildingEditor.WalkPlacement.Place.3"); }
                    var a = first.TransformPoint(local);
                    if (Vector3.Distance(a,anchor)<.25f) return GameText.Get("IslandBuildingEditor.WalkPlacement.Place.4");
                    point = (a+anchor)*.5f;
                    ends = new[]{Mounts.DescribeEnd(first,a,point),Mounts.DescribeEnd(support,anchor,point)};
                }
                else
                {
                    if (!TrySingleDrop(tool,anchor,out var drop)) return tool is RattanPendant ? tool.Hint : GameText.Get("IslandBuildingEditor.WalkPlacement.Place.5");
                    point = anchor - Vector3.up*drop;
                    yaw = FacingPlayer(actor, point);
                    var end = Mounts.DescribeEnd(support,anchor,point);
                    end.fallback = content.InverseTransformPoint(anchor);
                    ends = new[]{end};
                }
                parent = Layout.ParentForMount(support, tool.RequiredSupports == 2 ? first : null);
            }
            else
            {
                if (!TryPlacementPose(definition,aim,ref parent,out point,out yaw,out var reason,out _,actor,out dimensions))
                    return reason ?? GameText.Get("IslandBuildingEditor.WalkPlacement.Place.6");
                if (Vector3.Distance(eye,point)>reach) return GameText.Get("IslandBuildingEditor.WalkPlacement.Place.7");
            }

            if (definition is BuildingItemDefinition item && !Session.Document.PlacementHeading(parent).HasValue)
                yaw += item.walkPlacementYawOffset;
            string result = WalkPlacementFeature.CommitWalkEdit(Session, savedState, () => Layout.PlaceWalkIn(definition,parent,point,yaw,ends,dimensions), placingNewNodes: true, appendPlacement: true);
            if (result != null) return result;
            first = null;
            return GameText.Get("IslandBuildingEditor.WalkPlacement.Place.8");
        }

        internal string FinishWalkPlacement(BuildingDefinition definition, string parent, Vector3 point, float yaw = 0f) =>
            WalkPlacementFeature.CommitWalkEdit(Session, savedState, () => Layout.PlaceWalkIn(definition, parent, point, yaw, null),
                placingNewNodes: true, appendPlacement: true);

        string IWalkConstruction.DemolitionTarget(Ray ray, Transform actor, out string name)
        {
            name = null;
            if (!actor || editing || Session == null) return null;

            bool solid=TryPlacementHit(ray,out var hit,actor) && hit.distance<=12f;
            var view=ViewsFeature.PickBorderPlant(ray,solid?hit.distance:12f);
            if(!view && solid) view=hit.collider.GetComponentInParent<NodeView>();
            if (!view || !content || !view.transform.IsChildOf(content)) return null;
            var id = SelectableNodeId(view.Id);
            if (Session.Document.Find(id) is not SpatialNode target) return null;
            name = DisplayName(target);
            return id;
        }

        string IWalkConstruction.Demolish(string id)
        {
            if (editing || Session?.Document.Find(id) is not SpatialNode node) return GameText.Get("IslandBuildingEditor.WalkPlacement.Demolish");
            var doc = Session.Document;
            // Structural removals can detach path endpoints or change an owning building.
            bool isolated = node is ItemNode && string.IsNullOrEmpty(node.parentId) && doc.IsIndependentLeaf(id);
            string error = WalkPlacementFeature.CommitWalkEdit(Session, savedState, () => Layout.Remove(id), isolated, deferSave: true, removedItem: isolated ? node as ItemNode : null);
            return error ?? GameText.Get("IslandBuildingEditor.WalkPlacement.Demolish.2") + DisplayName(node);
        }

        internal PortView portUI;
        internal readonly Action[] quickActions=new Action[8];
        internal int shownActions, signature;
        internal bool detailed, wasSimple, dinnerPlacing;
        internal string localHint;
        internal float hintUntil;
        internal Func<Vector3> ShoreOrigin;
        internal Func<Vector3,Vector3> ShoreLimit;
        internal Func<Vector3?> ShoreHelm;
        Action resumeWalk;
        internal bool QuickMode => portUI && !detailed;
        internal RectTransform HouseHeader=>portUI && portUI.houseBack ? (RectTransform)portUI.houseBack.transform.parent : null;
        internal void BindWorkshop(PortView view,Action stroll)
        {
            portUI=view;
            GalleryFeature.BindGallery(view, GalleryCatalog);
            ObjectToolsFeature.BindObjectTools(view);
            if(view.houseTurn)
            {
                view.PositionHouseCommands();
                if(view.vineRadius)view.vineRadius.onValueChanged.AddListener(VinesFeature.SetVineRadius);
                if(view.vineStrength)view.vineStrength.onValueChanged.AddListener(VinesFeature.SetVineStrength);
                if(view.galleryClose)view.galleryClose.onClick.AddListener(()=>view.commit.onClick.Invoke());
                view.houseBack.onClick.AddListener(()=>WorkshopFeature.Dispatch(()=>{
                    if(placing){WorkshopFeature.BackOne();return;}
                    if(objectPageId!=null){ObjectToolsFeature.ObjectStep(-1);return;}
                    if(WorkshopFeature.CloseHouseFinishes())return;
                    if(Session.Document.Find(SelectedId) is HouseNode && !Editors.IsEditing)
                    {
                        detailed=false;
                        ToolsFeature.ReturnToSelection();
                        return;
                    }
                    WorkshopFeature.BackOne();
                    if(Session?.Document.Find(SelectedId) is HouseNode && !Editors.IsEditing)WorkshopFeature.FrameWork();
                }));
                view.houseTurn.onClick.AddListener(()=>WorkshopFeature.Dispatch(()=>RotationFeature.RotateBy(15)));
                view.houseRemove.onClick.AddListener(()=>WorkshopFeature.Dispatch(()=>{
                    if(ActiveCurve is CurvePathBuildingHandler curve)curve.PausePointEditing();
                    Delete();
                }));
                view.houseUndo.onClick.AddListener(()=>view.undo.onClick.Invoke());
                view.houseRedo.onClick.AddListener(()=>view.redo.onClick.Invoke());
                view.homeTab.onClick.AddListener(()=>WorkshopFeature.Dispatch(()=>WorkshopFeature.HouseStep(0)));
                view.remodelTab.onClick.AddListener(()=>WorkshopFeature.Dispatch(()=>WorkshopFeature.HouseStep(1)));
                view.enterTab.onClick.AddListener(()=>WorkshopFeature.Dispatch(()=>WorkshopFeature.HouseStep(2)));
                view.wallsTab.onClick.AddListener(()=>WorkshopFeature.Dispatch(()=>{
                    if(Session.Document.Find(SelectedId) is ItemNode plant && plant.Has<ClimbingVinePart>())
                    {VinesFeature.ToggleVineTool(plant,false);return;}
                    var handler=GetComponent<HouseBuildingHandler>();
                    if(Session.Document.Find(SelectedId) is HouseNode)
                        (handler.UI as HouseEditorUI)?.ToggleHouseFinishes();
                    else if(Session.Document.Find(SelectedId) is HouseFloorNode)
                        handler.houseNavigation.toggleObstructingWalls.onClick.Invoke();
                }));
            }
            resumeWalk=stroll;
            for(int i=0;i<view.actions.Length;i++)
            {
                int slot=i;
                view.actions[slot].onClick.AddListener(()=>WorkshopFeature.Dispatch(quickActions[slot]));
            }
            view.undo.onClick.AddListener(()=>WorkshopFeature.Dispatch(()=>{if(Session.CanUndo) Session.Undo();}));
            view.redo.onClick.AddListener(()=>WorkshopFeature.Dispatch(()=>{if(Session.CanRedo) Session.Redo();}));
            view.commit.onClick.AddListener(()=>WorkshopFeature.Dispatch(()=>{
                if(placing)ToolsFeature.CancelBuildOperation();
                FinishEditing();
                if(!editing)resumeWalk();
            }));
            view.quitTask.onClick.AddListener(()=>WorkshopFeature.Dispatch(WorkshopFeature.BackOne));
            view.cabinet.onClick.AddListener(()=>WorkshopFeature.Dispatch(()=>{
                if(view.full.activeSelf || detailed)HandbookFeature.SetBuildOptions(!optionsOpen);
                else WorkshopFeature.Expanded();
            }));
            view.advancedBack.onClick.AddListener(()=>WorkshopFeature.Dispatch(WorkshopFeature.BackOne));
        }
        internal void WorkshopFrame(bool visible)
        {
            if(!portUI)return;
            if(!editing || !visible || Session==null)
            {
                if(Session==null)replacementPairs.Clear();
                portUI.bench.SetActive(false);portUI.full.SetActive(false);
                ObjectToolsFeature.LeaveObjectPage();
                if(!editing){if(rightPanels)rightPanels.HeaderInset=0;WorkshopFeature.RevealOriginal();signature=-1;detailed=false;dinnerPlacing=false;}
                return;
            }
            if(!placing)dinnerPlacing=false;
            bool browsing=inventoryPanel.activeSelf || hierarchyPanel.activeSelf || replacePanel.activeSelf;
            if(ObjectToolsFeature.ShowObjectPage(browsing))return;
            ObjectToolsFeature.LeaveObjectPage();
            if(placing && !browsing && !optionsOpen && !Editors.IsEditing && portUI.toolDock)
            {
                ObjectToolsFeature.ShowPlacementPage();
                return;
            }
            bool fine=detailed || browsing || Editors.IsEditing || ordinaryProperties.OutlineEditorOpen || optionsOpen;
            portUI.bench.SetActive(true);
            bool houseScreen=WorkshopFeature.ShowHouseStrip(fine,browsing,out bool finishing);
            portUI.full.SetActive(fine && !houseScreen);
            if(rightPanels)rightPanels.HeaderInset=60f;
            portUI.undo.interactable=!placing && Session.CanUndo;
            portUI.redo.interactable=!placing && Session.CanRedo;
            portUI.cabinet.GetComponentInChildren<Text>(true).text=fine?(optionsOpen?"收起选项":"工具选项"):"精细工具";
            if(fine)
            {
                WorkshopFeature.RevealOriginal();
                portUI.gallery.SetActive(false);
                portUI.detail.SetActive(false);
                portUI.shelf.SetActive(false);
                portUI.cost.transform.parent.gameObject.SetActive(false);
                close.transform.parent.gameObject.SetActive(optionsOpen);
                constructionBudget.transform.parent.gameObject.SetActive(false);
                portUI.fullTip.text=constructionBudget.text.Replace("\n","  ");
                signature=-1;
                return;
            }
            WorkshopFeature.HideOriginal();
            var ui=portUI;
            ui.cost.text=constructionBudget.text;

            int next=HashCode.Combine(SelectedId,placingId,placing,Session.Revision,Time.unscaledTime<hintUntil,dinnerPlacing,activeAreaId,finishing);
            if(signature==next)return;
            signature=next;
            shownActions=0;
            var node=Session.Document.Find(SelectedId);
            bool browse=!placing && (node==null || node is AreaLayerNode);
            bool inside=houseScreen && node is HouseFloorNode;
            ui.gallery.SetActive(browse || (inside && !finishing));
            if(browse)
            {
                islandClock.anchorMin=islandClock.anchorMax=islandClock.pivot=Vector2.up;
                islandClock.anchoredPosition=new Vector2(24,-20);
            }
            islandClock.gameObject.SetActive(browse);
            ui.cost.transform.parent.gameObject.SetActive(browse && !ui.galleryClose);
            ui.detail.SetActive(!browse && !houseScreen);
            ui.shelf.SetActive(!browse && !houseScreen);
            if(browse)
            {
                GalleryFeature.ShowGallery();
                ui.HideActions(0);
                return;
            }
            if(placing)
            {
                WorkshopFeature.Title(dinnerPlacing?3:1,dinnerPlacing?"海风晚餐   ·   一桌两椅":FindDefinition(placingId)?.displayName);
                WorkshopFeature.Add(28,"左转 15°",()=>RotationFeature.RotateBy(-15));WorkshopFeature.Add(29,"右转 15°",()=>RotationFeature.RotateBy(15));
            }
            else if(node is BoardwalkNode pier) WorkshopFeature.PierMenu(pier);
            else if(node is HouseNode && houseScreen)
            {

                ui.HideActions(0);
                return;
            }
            else if(node is HouseFloorNode floor)
            {
                if(inside){if(!finishing)GalleryFeature.ShowGallery(floor);ui.HideActions(0);return;}
                WorkshopFeature.Title(0,"室内   ·   "+DisplayName(floor));
                var wings=Session.Document.Children(floor.parentId).OfType<HouseBlockNode>().Where(b=>b.floorIndex==floor.index).OrderByDescending(x=>x.coreOnly).ToArray();
                if(wings.Length>1)
                {
                    WorkshopFeature.Add(28,"侧屋左转",()=>WorkshopFeature.TurnWing(wings[1],-10));
                    WorkshopFeature.Add(29,"侧屋右转",()=>WorkshopFeature.TurnWing(wings[1],10));
                }
                WorkshopFeature.Add(7,"摆家具",()=>HandbookFeature.OpenScopedBook(floor));
                WorkshopFeature.Add(30,"找床",()=>WorkshopFeature.SelectBed(floor));
                WorkshopFeature.Add(24,"墙与屋顶",()=>WorkshopFeature.Structure(floor.parentId));

            }
            else if(node is BezierStairNode flight)
            {
                WorkshopFeature.Title(node is SlideNode?6:4,DisplayName(node)+$"   ·   宽 {flight.width:0.#} 米");
                if(node is not SlideNode){WorkshopFeature.Add(16,"加宽",()=>WorkshopFeature.Width(.25f));WorkshopFeature.Add(17,"收窄",()=>WorkshopFeature.Width(-.25f));}
                WorkshopFeature.BendActions();
                WorkshopFeature.Points();
            }
            else if(node is ItemNode part) WorkshopFeature.ItemMenu(part);
            else
            {
                WorkshopFeature.Title(node is YachtNode?10:3,WorkshopFeature.IsSupper(node)?"海风晚餐   ·   一桌两椅":DisplayName(node));
                if(node is YachtNode)WorkshopFeature.Add(12,"编辑航线",()=>WorkshopFeature.Expanded(GetComponent<YachtRouteEditor>().Begin));
                else {WorkshopFeature.Add(29,"转向 15°",()=>RotationFeature.RotateBy(15));if(CanDuplicate(node))WorkshopFeature.Add(23,"复制",Duplicate);}
                if(node.GetType()==typeof(GroupNode))WorkshopFeature.Add(7,"拆开组合",Ungroup);
                WorkshopFeature.Removal();
            }
            if(Time.unscaledTime<hintUntil)ui.summary.text=localHint;
            ui.HideActions(shownActions);
            ui.quitTask.GetComponentInChildren<Text>().text=placing?"取消":"返回";
            var chosen=placing ? FindDefinition(placingId) : SelectedItemDefinition;
            if(chosen && chosen.icon)UseSprite(ui.subject,chosen.icon);
            if(!placing && node is ItemNode && shownActions<8)
            {
                WorkshopFeature.Add(26,"定位",WorkshopFeature.FrameWork);
                ui.HideActions(shownActions);
            }
        }

        internal static void Tab(Button button,string label,bool active)
        {
            var caption=button.GetComponentInChildren<Text>(true);
            caption.text=label;
            button.image.color=active?new Color32(255,205,105,255):new Color32(7,58,67,0);
            caption.color=active?new Color32(15,66,67,255):new Color32(255,249,227,255);
        }
        internal void BeginSupper()
        {
            if(!editing || Permit?.Invoke("lesson-supper")==false)return;
            PlacementPreviewFeature.ClearPlacementPreview();
            BeginPlacement("restaurant-table");
            dinnerPlacing=placing && placingId=="restaurant-table";
        }
        internal const float DinnerSeatOffset=2*Pitch;
        internal string updatedWorldItem;
        public void SaveItem(string instanceId, IslandItemPlacement item, IslandSaveAttachment attachment = null)
        {
            if (editing || Session == null || Session.StateId != savedState)
                throw new InvalidOperationException("Finish the current layout edit first.");
            if (string.IsNullOrWhiteSpace(instanceId) || !item.definition || catalog.Find(item.definition.id) != item.definition)
                throw new ArgumentException("A stable instance ID and a registered item definition are required.");
            updatedWorldItem = instanceId;
            bool moved = false;
            try
            {
                string error = WalkPlacementFeature.CommitWalkEdit(Session, savedState, () => Session.Execute(GameText.Get("IIslandItemWriter.SaveItem"), doc => {
                    var existing = doc.Find(instanceId);
                    var node = existing as PearlTide.Model.Buildings.ItemNode;
                    if (existing != null && (node == null || node.itemId != item.definition.id))
                        throw new InvalidOperationException("The ID belongs to a different item.");
                    moved = node != null && (node.transform.position != item.position ||
                        !Mathf.Approximately(Mathf.DeltaAngle(node.transform.yaw, item.yaw), 0f));
                    if (node == null)
                    {
                        node = new PearlTide.Model.Buildings.ItemNode { id = instanceId, parentId = "",
                            itemId = item.definition.id };
                        doc.nodes.Add(item.definition.Initialize(node));
                    }
                    doc.SetWorld(instanceId, new PearlTide.Model.WorldPose(item.position, item.yaw, node.transform.scale));
                }), true, attachment);
                if (error != null) throw new InvalidOperationException(error);
                if (moved && TryGetNodeObject(instanceId, out var root))
                    foreach (var interaction in root.GetComponentsInChildren<IIslandInteraction>(true))
                        interaction.ResetInteraction(InteractionReset.LayoutRestored);
                ResidentAttractionMap.ForIsland(content.parent).Refresh();
            }
            finally { updatedWorldItem = null; }
        }
        internal SuspensionAnchor[] pendingHammockEnds;
        internal Transform firstSupport;
        Vector3 firstLocal;
        internal WalkHammock hammockPreview;
        internal GameObject suspensionPreview;

        AnchorTools anchorTools;
        internal AnchorTools Handles => anchorTools ??= new AnchorTools(HammockFeature, HangingChairFeature);

        bool SingleMountPose(Vector2 pointer, out Transform support, out Vector3 anchor, out float drop)
        {
            drop = 2.3f;
            return PickSupport(pointer, out support, out anchor) && TrySingleDrop(HeldItemDefinition.PlacementTool,anchor,out drop);
        }

        internal bool PickSupport(Vector2 pointer, out Transform support, out Vector3 point, Transform exclude = null) =>
            Mounts.Pick(sceneCamera.ScreenPointToRay(pointer), exclude, out support, out point);

        internal void ClearSuspension()
        {
            if (suspensionPreview)
            {
                suspensionPreview.SetActive(false);
                Destroy(suspensionPreview);
                suspensionPreview = null;
            }
            chairPreview = null;
            hammockPreview = null;
            firstSupport = null;
            pendingHammockEnds = null;
        }

        T PreviewSuspension<T>() where T : Component
        {
            var definition = (BuildingItemDefinition)HeldItemDefinition;
            suspensionPreview = Instantiate(definition.prefab);
            foreach (var collider in suspensionPreview.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            return suspensionPreview.GetComponentInChildren<T>(true);
        }

        internal void PickHammockEnd(Vector2 pointer, bool repeat)
        {
            if (!PickSupport(pointer, out var support, out var point)) return;
            if (!firstSupport)
            {
                firstSupport = support;
                firstLocal = support.InverseTransformPoint(point);
                status.text=string.Empty;
                return;
            }
            var first = firstSupport.TransformPoint(firstLocal);
            if (Vector3.Distance(first, point) < .25f)
            {
                status.text = GameText.Get("IslandBuildingEditor.Hammock.PickHammockEnd.2");
                return;
            }
            var center = (first + point) * .5f;
            pendingHammockEnds = new[] { Mounts.DescribeEnd(firstSupport, first, center), Mounts.DescribeEnd(support, point, center) };
            placementParent = Layout.ParentForMount(support, firstSupport);
            try { Run(() => ToolsFeature.ContinuePlacement(center, 0, repeat)); }
            finally { ClearSuspension(); }
            if (placing) status.text=string.Empty;
        }

        internal void DrawHammockPlacement(Vector2 pointer)
        {
            if (!PointerInWorld(pointer) || !PickSupport(pointer, out _, out var point))
            {
                if (suspensionPreview) suspensionPreview.SetActive(false);
                return;
            }
            if (!hammockPreview)
                hammockPreview = PreviewSuspension<WalkHammock>();
            suspensionPreview.SetActive(true);
            var first = firstSupport ? firstSupport.TransformPoint(firstLocal) : point - Vector3.right * .09f;
            hammockPreview.Preview(first, firstSupport ? point : point + Vector3.right * .09f);
        }
        internal HangingChair chairPreview;


        internal static bool TrySingleDrop(IBuildingPlacementTool tool,Vector3 anchor, out float drop)
        {
            if(tool is RattanPendant)
            {
                drop=RattanPendant.Drop;
                return !Physics.Raycast(anchor-Vector3.up*.03f,Vector3.down,drop+.21f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            }
            drop = 2.3f;
            // Probe just clear of the support surface so short branches also see the ground.
            var origin = anchor - Vector3.up * .03f;
            if (Physics.Raycast(origin, Vector3.down, out var floor, 100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                float clearance = anchor.y - floor.point.y;
                if (clearance < HangingChair.MinimumDrop + .25f) return false;
                drop = Mathf.Max(HangingChair.MinimumDrop, clearance - .52f);
            }
            return true;
        }

        internal void PlaceSingleMount(Vector2 pointer, bool repeat)
        {
            if (!SingleMountPose(pointer, out var support, out var anchor, out float drop))
            {
                status.text = HeldItemDefinition.PlacementTool is RattanPendant lamp ? lamp.Hint : GameText.Get("IslandBuildingEditor.HangingChair.PlaceChair");
                return;
            }
            var seat = anchor - Vector3.up * drop;
            var end = Mounts.DescribeEnd(support, anchor, seat);
            end.fallback = content.InverseTransformPoint(anchor);
            pendingHammockEnds = new[] { end };
            placementParent = Layout.ParentForMount(support);
            try { Run(() => ToolsFeature.ContinuePlacement(seat, 0, repeat)); }
            finally { ClearSuspension(); }
        }

        internal void PreviewChair(Vector2 pointer)
        {
            if (!PointerInWorld(pointer) || !SingleMountPose(pointer, out _, out var anchor, out float drop))
            {
                if (suspensionPreview) suspensionPreview.SetActive(false);
                return;
            }
            if (!chairPreview)
                chairPreview = PreviewSuspension<HangingChair>();
            suspensionPreview.SetActive(true);
            chairPreview.Draw(anchor, drop);
        }
        internal enum RailingPlacement { Single, AlongEdges, Free }
        internal RailingPlacement railingMode;
        internal BoardwalkDefinition draggedCatalogRail;
        internal PointerEventData railPointer;
        internal Image draggedRailIcon;

        internal bool BeginCatalogRailDrag(BoardwalkDefinition style, PointerEventData pointer)
        {
            if (!editing || (placing && !HoldingRailing) || !inventoryPanel.activeInHierarchy || draggedCatalogRail ||
                !Available(style) || !catalogAllowsDrop || (Editors.IsEditing && !HandbookOpen)) return false;
            inventoryScroll.StopMovement();
            draggedCatalogRail = style;
            railPointer = pointer;
            var canvas = inventoryPanel.GetComponentInParent<Canvas>().rootCanvas;
            draggedRailIcon = new GameObject("Dragged railing",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            draggedRailIcon.rectTransform.SetParent(canvas.transform,false);
            draggedRailIcon.rectTransform.sizeDelta = new Vector2(40,40);
            draggedRailIcon.sprite = style.icon;
            draggedRailIcon.preserveAspect = true;
            draggedRailIcon.raycastTarget = false;
            return true;
        }

        internal void EndCatalogRailDrag(PointerEventData pointer)
        {
            if (railPointer != pointer) return;
            try
            {
                if (!editing || !inventoryPanel.activeInHierarchy || !RailingPlacementFeature.CatalogRailOverWorld(pointer)) return;
                if (PlacementPreviewFeature.TryPlacementEdge(draggedCatalogRail,pointer.position,out var host,out var edge,out var range))
                    Run(() => RailingPlacementFeature.PlaceRailingOnEdge(draggedCatalogRail,host,edge,range,null));
                else status.text = GameText.Get("IslandBuildingEditor.RailingPlacement.EndCatalogRailDrag");
            }
            finally { CancelCatalogRailDrag(); }
        }

        internal void CancelCatalogRailDrag()
        {
            if (draggedRailIcon)
            {
                draggedRailIcon.gameObject.SetActive(false);
                Destroy(draggedRailIcon.gameObject);
            }
            if (draggedCatalogRail && railingEdge) railingEdge.enabled = false;
            draggedRailIcon = null;
            draggedCatalogRail = null;
            railPointer = null;
        }
        internal bool HoldingRailing => placing && catalog.FindDefinition(placingId) is BoardwalkDefinition { curveKind: BezierPathKind.Offset };

        internal static bool TryOpenRailingRange(BuildingDocument doc,string hostId,string edgeKey,float t,ref Vector2 range)
        {
            foreach (var node in doc.nodes)
            {
                if (node is not BoardwalkNode { curve: OffsetBezierPath { fittedToEdge: true } fit } ||
                    fit.edgeHostId != hostId || fit.edgeKey != edgeKey) continue;
                if (t < fit.edgeFrom) range.y = Mathf.Min(range.y,fit.edgeFrom);
                else if (t > fit.edgeTo) range.x = Mathf.Max(range.x,fit.edgeTo);
                else return false;
            }
            return range.y - range.x > .0001f;
        }

        internal static bool IsPassageCurve(BuildingDefinition d)=>d is BezierStairDefinition && d is not WaterSlideDefinition {withLanding:true} ||
            d is BoardwalkDefinition {curveKind:BezierPathKind.Ribbon,heightMode:PathHeightMode.RaisedDeck,steppingSlabs:false} deck &&
            !deck.placementRailing && !deck.placementDeck;


        internal void PreviewPendant(Vector2 pointer)
        {
            if(!PointerInWorld(pointer) || !SingleMountPose(pointer,out _,out var anchor,out var drop))
            {
                if(suspensionPreview)suspensionPreview.SetActive(false);
                return;
            }
            if(!suspensionPreview)
            {
                var lamp=PreviewSuspension<RattanPendant>();
                lamp.GetComponent<Light>().enabled=false;
            }
            suspensionPreview.transform.position=anchor-Vector3.up*drop;
            suspensionPreview.SetActive(true);
        }
    }
}
