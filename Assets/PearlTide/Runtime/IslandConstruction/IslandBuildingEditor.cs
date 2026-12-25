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
    public sealed partial class IslandBuildingEditor:MonoBehaviour
    {
        public BuildingItemCatalog catalog;
        [SerializeField] IslandBuildingStateManager islandState;
        BuildingWorldData standaloneData;
        public BuildingWorldData WorldData => islandState ? islandState.WorldData :
            standaloneData ??= new BuildingWorldData(new[] {catalog}.Concat(Handlers.Select(h => h.DefinitionCatalog)), () => globalEconomy?.Economy?.PendingLayoutWrites ?? System.Threading.Tasks.Task.CompletedTask);
        public GlobalEconomyManager globalEconomy;
        public ItemChoiceCard itemChoicePrefab;
        [SerializeField] ItemChoiceCard catalogCardPrefab;
        public IEnumerable<BuildingDefinition> Presets => DefinitionCatalogs.SelectMany(c=>c.items).Where(d=>d).Distinct();
        IEnumerable<BuildingItemCatalog> DefinitionCatalogs => WorldData.Catalogs;
        public BuildingDefinition FindDefinition(string id)=>WorldData.Find(id);
        public string DisplayName(BuildingNode node) => WorldData.DisplayName(node);
        
        internal System.Func<string,bool> Permit;
        
        public bool Available(BuildingDefinition definition) => definition && definition.IsAvailable && (Permit?.Invoke(definition.id) ?? true);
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
            if(placing || Editors.IsEditing || HasActivePreview || !sceneCamera)return false;
            if(transformHandles && transformHandles.HitHandle(pixel))return false;
            var ray=sceneCamera.ScreenPointToRay(pixel);
            bool hit=TryPlacementHit(ray,out var surface,ignoreWater:true);
            return !(hit && surface.collider.GetComponentInParent<NodeView>()) &&
                   !PickBorderPlant(ray,hit?surface.distance:2000f);
        }
        public bool HasActivePreview=>dragging||transformHandlesDragging||heldTurnId!=null;
        public BuildingDefinition HeldItemDefinition=>!editing?null:placing?catalog.FindDefinition(placingId):SelectedItemDefinition;
        public BuildingStore Store{get;private set;}
        public event Action<string,BuildingDocument> LayoutSaved;
        public event Action LayoutRestored;
        internal BuildingDocument SavedLayout => savedDocument;
        BuildingDocument savedDocument;
        string currentIslandId;
        int budgetSessionRevision=-1,budgetFinancialRevision=-1;
        bool committingConstruction;
        string selectedId;
        int selectionState;
        public string SelectedId
        {
            get => selectedId;
            private set
            {
                if(selectedId==value)return;
                selectedId=value;
                selectionState=Session?.StateId ?? -1;
            }
        }
        public BuildingItemDefinition SelectedItemDefinition => Session?.Document.Find(SelectedId) is ItemNode item ? catalog.Find(item.itemId) : null;
        public Transform SelectedObject=>SelectedId!=null&&objects.TryGetValue(SelectedId,out var value)?value.transform:null;
        public bool TryGetOrbitPivot(out Vector3 pivot)
        {
            pivot = default;
            if (!editing || placing || SelectedId == null) return false;
            if (Session?.Document.Find(SelectedId) is HouseFloorNode floor && TryFloorBounds(floor,out var floorBounds))
            {
                pivot = floorBounds.center;
                return true;
            }
            if (Session?.Document.Find(SelectedId) is BoardwalkNode &&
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
            pivot = TryFootprint(selected.gameObject, out var bounds) ? bounds.center : selected.position;
            return true;
        }
        public PathAnchorResolver Anchors{get;private set;}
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
                found = TryFootprint(floorRoot,out bounds);
            return found;
        }
        [NonSerialized] SpecialBuildingHandler[] handlers;
        SpecialBuildingHandler[] Handlers => handlers ??= GetComponents<SpecialBuildingHandler>();
        BuildingEditorFactory<SpecialBuildingHandler> editorFactory;
        BuildingEditorFactory<SpecialBuildingHandler> Editors => editorFactory ??= CreateEditorFactory();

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
        SpecialBuildingHandler HandlerFor(BuildingNode node) => Editors.For(node?.Type);
        internal SpecialBuildingHandler HandlerFor(string definitionId) => Editors.For(FindDefinition(definitionId)?.NodeKind);
        // Scene policies cover cross-item interactions. Only consult prefab handlers for
        // the actual target and its ancestry, regardless of how many factories were visited.
        IEnumerable<SpecialBuildingHandler> InteractionHandlers(BuildingNode context, BuildingDefinition target = null)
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

        void ApplyPose(BuildingDocument document,BuildingNode node,WorldPose pose){
            var handler=HandlerFor(node);if(handler==null||!handler.ApplyPose(document,node,pose))document.SetWorld(node.id,pose);}
        string NodeDefinitionId(BuildingNode node)=>node?.AssetId ?? "";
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
                returnSelection = target;
                returnStructure = null;
                returnPath = default;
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
                    if (resumeAfterCancel && placementBookScope != null && placementBookScope != target)
                    {
                        if (bookmarks.TryGetValue(placementBookScope,out var page)) bookmarks[target] = page;
                        placementBookScope = returnSelection = target;
                    }
                }
                else if (HandbookOpen && bookScope != target)
                {
                    var page = CurrentPage();
                    RememberBook();
                    StartBook(target);
                    ReadPage(page);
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
        readonly Dictionary<string,GameObject> objects=new Dictionary<string,GameObject>();
        readonly HashSet<string> hiddenForConstruction=new HashSet<string>();
        Transform content;bool placing,editing,saveBlocked,dragging,dragMoved;Plane dragPlane;Vector3 dragStart,dragHit,dragPreview;string dragId;
        GameObject groupHandle;Material handleMaterial;
        float catalogHeading;
        float? repeatedHeading;
        BuildingLayoutCommands.PlacementCopy placementCopy;
        string placingId,placementParent="",placementHouseScope;
        internal string PlacementParent => placementParent;
        void Start()
        {
            if(globalEconomy&&globalEconomy.Economy!=null)globalEconomy.Economy.Changed+=OnEconomyChanged;
            close.onClick.AddListener(()=>Run(FinishEditing));
            categorySidebar = categoriesPanel.GetComponent<BuildCategorySidebar>(); categorySidebar.Bind(ShowInventoryCategory);
            BindBuildTools();
            BindHandbook();
            replaceToggle.onClick.AddListener(()=>{var selected=Session?.Document.Find(SelectedId);if(InteractionHandlers(selected).Any(h=>h.HandleSelectionAction()))return;hierarchyPanel.SetActive(false);if(CanAddChildren(selected)){OpenScopedBook(selected);}else if(selected is ItemNode){ShowReplacementCatalog();}});
            BindHierarchy();
            replacementOptionTemplate.gameObject.SetActive(false);
            inventoryOptionTemplate.gameObject.SetActive(false);BuildInventoryMenu();foreach(var handler in Handlers)handler.Bind();
            save.onClick.AddListener(()=>Run(Save));reload.onClick.AddListener(()=>Run(RequestReload));ordinaryProperties.Bind(this);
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
            CurtainPlacement.RestoreCurtainFits(loadedDocument,FindDefinition);
            currentIslandId=definition.islandId;ResetSavedLayout(loadedDocument);var holder=new GameObject("Placed Buildings");holder.transform.SetParent(root,false);content=holder.transform;Session=new BuildingSession(loadedDocument,DefinitionExists);
            Session.PreparingCommit+=PrepareBuildingConnections;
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
            savedState=Session.StateId;pendingReloadRevision=-1;
            await SynchronizeViewsAsync(true, progress);
            if (RestoreRailingJunctions()) await SynchronizeViewsAsync(false);
            ResidentAttractionMap.ForIsland(root).Refresh();
            userCommitFrame = -1;
            Session.Changed+=Sync;
        }
        internal BuildingLayoutCommands Layout { get; private set; }
        internal BuildingMounts Mounts { get; private set; }

        bool DefinitionExists(string id) => WorldData.DefinitionExists(id);
        public void PlaceAt(Vector3 position) => PlaceSelectedAt(position, CatalogYaw(placementParent));
        public void PlaceAt(Vector3 position,float placementYaw) => PlaceSelectedAt(position,placementYaw);

        internal float CatalogYaw(string parent) => (repeatedHeading ?? Session.Document.PlacementHeading(parent) ?? 0f) + catalogHeading;
        float InitialYaw(string parent, Transform actor, Vector3 point) => actor
            ? Session.Document.PlacementHeading(parent) ?? FacingPlayer(actor,point)
            : CatalogYaw(parent);

        bool PlaceSelectedAt(Vector3 position,float placementYaw,Vector3? dimensions=null)
        {
            var definition=catalog.FindDefinition(placingId);
            if (definition is ArrivalDockDefinition) position.y = WalkWater.MeanSeaLevel;
            else if (definition?.PlacementTool == null && definition?.SubmergedPlacement != true && !Layout.IsWallFixture(definition,placementParent))
                position.y = Layout.PlacementHeight(position,.3f);
            SelectedId = dinnerPlacing && placingId=="restaurant-table" ? SupperGroup(position,placementYaw) : Layout.Place(definition, placementParent ?? "", position, placementYaw, pendingHammockEnds, dimensions, placementCopy);
            if(editing && landingStrength>0) queuedLandings.Add(SelectedId);
            placing=false;
            if (HandbookOpen && Session.Document.Find(SelectedId) is BoardwalkNode { IsRailing:true })
                SelectNode(SelectedId);
            else Refresh();
            if(QuickMode && !HandbookOpen && (Session.Document.Find(SelectedId) is BezierStairNode or BoardwalkNode || Session.Document.Find(SelectedId) is ItemNode basin && basin.Has<PoolPart>() || IsSupper(Session.Document.Find(SelectedId))))FrameWork();
            return editing && (HandlerFor(definition.id)?.BeginPlacedItemEdit(definition) ?? false);
        }
        public void BeginPlacement(string id) => BeginPlacement(id,null);

        void BeginPlacement(string id,BuildingLayoutCommands.PlacementCopy template)
        {
            dinnerPlacing=false;
            bool handbookOpen = HandbookOpen;
            if (PrepareCatalogPlacement(id, out placementParent))
            {
                placementHouseScope=(Session.Document.Find(placementParent) as HouseNode)?.id;
                if (handbookOpen)
                {
                    SelectedId = Session.Document.Find(bookScope)?.id;
                }
                if (!HoldingRailing)
                {
                    railingMode = RailingPlacement.Single;
                }
                resumeAfterCancel = bookScope != null && inventoryPanel.activeSelf;
                placementBookScope = bookScope;
                if (resumeAfterCancel)
                {
                    bookmarkedItem = id;
                }
                if ((bool)repeatPlacement)
                {
                    repeatPlacement.SetIsOnWithoutNotify(repeatByItem.TryGetValue(id, out var value) && value);
                    PaintOption(repeatPlacement, GameText.Get("IslandBuildingEditor.BeginPlacement"));
                }
                ClearHammockTool();
                catalogHeading = 0f;
                placementCopy = template;
                repeatedHeading = template?.Heading;
                placementDrag = PlacementDrag.None;
                placingId = id;
                placing = true;
                if (handbookOpen && HoldingRailing)
                {
                    HighlightBookItem(id);
                }
                else
                {
                    CloseInventoryPanels();
                }
                status.text = FindDefinition(id)?.PlacementTool?.Hint ?? string.Empty;
                Refresh();
            }
        }
        bool PrepareCatalogPlacement(string id, out string parent)
        {
            var selected = Session.Document.Find(HandbookOpen ? bookScope : SelectedId);
            parent = selected is HouseFloorNode ? selected.id : ActiveAreaLayer()?.id ?? (CanAddChildren(selected) ? selected.id : "");
            var definition = catalog.FindDefinition(id);
            if (!Available(definition) || !definition.CanPlaceFromHandbook)
            {
                status.text = GameText.Get("IslandBuildingEditor.PrepareCatalogPlacement");
                return false;
            }
            foreach (var handler in InteractionHandlers(selected,definition))
                if (!handler.PreparePlacement(id, selected, ref parent)) return false;
            return true;
        }

        internal void PickUpCatalogItem(BuildingDefinition definition)
        {
            if (editing && inventoryPanel.activeInHierarchy && (!Editors.IsEditing || HandbookOpen))
            {
                BeginPlacement(definition.id);
                if (placing)
                {
                    placementDrag = PlacementDrag.CatalogCard;
                    PresentToolBar(Session.Document.Find(SelectedId));
                }
            }
        }

        public void CloseIsland(){ClearLandings();ClearAreaContext();ClearSelectedOffsetGuide();ResetBookNavigation();ResetItemShape();GetComponent<BoardwalkBuildingHandler>()?.boardwalkEditor?.ClearHouseEndpoints();negativeSpaces.Clear();Editors.Release();ordinaryProperties.Present(this);CancelDrag();ClearSelectionHandles();ClearGroupHandle();placing=false;editing=false;if(navigation&&navigation.isActiveAndEnabled)navigation.Show(IslandUINavigation.Section.Browse);if(Session!=null)Session.Changed-=Sync;Mounts=null;Layout=null;Session=null;Store=null;savedDocument=null;currentIslandId=null;Anchors=null;SelectedId=null;content=null;objects.Clear();borderPlants.Clear();anchorCells.Clear();anchorOwnership.Clear();hiddenForConstruction.Clear();}
        void ClearSelectionHandles()
        {
            EndHeldTurn(false);
            CancelHammockAnchor();CancelChairAnchor();
            if(transformHandles){transformHandles.Cancel();transformHandles.Refresh(null,null);}
            if (transformHandlesDragging) RefreshNetOpening(transformHandlesId);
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
            if (!inventoryPanel.activeSelf) ToggleHandbook();
        }
        void FinishEditing()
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
        void SetEditing(bool value){if(Session==null)return;if (value) { foreach (var handler in InteractionHandlers(Session.Document.Find(SelectedId))) handler.CloseEditor(); } else Editors.Release();CancelDrag();editing=value;budgetSessionRevision=-1;placing=false;if(!value){reference=null;roomScope=null;frame=null;ClearAreaContext();ClearSelectionHandles();ClearGroupHandle();SelectedId=null;}if(!propertiesPanel && ordinaryProperties)ordinaryProperties.Present(this);inventoryPanel.SetActive(false);propertiesPanel.SetActive(false);replacePanel.SetActive(false);hierarchyPanel.SetActive(false);navigation.Show(value?IslandUINavigation.Section.Build:IslandUINavigation.Section.Browse);ApplyConstructionVisibility();if(value && options)SetBuildOptions(false);else {Refresh();UpdateConstructionBudget();}}
        void Run(Action action){try{if(Session==null)throw new InvalidOperationException(GameText.Get("IslandBuildingEditor.Run.message"));action();Refresh();}catch(Exception e){Debug.LogException(e,this);status.text=e.Message;}}
        // Callers hand off a detached document. Session owns a different copy.
        void ResetSavedLayout(BuildingDocument source)
        {
            source.IndexCommitted();
            savedDocument = source;
        }

        public void Save() => Save(null);

        void Save(IslandSaveAttachment attachment, bool viewsSynchronized = false,
            bool background = false, ItemNode singleItem = null)
        {
            if (saveBlocked) throw new InvalidOperationException(GameText.Get("IslandBuildingEditor.Save.message"));
            if (!globalEconomy || globalEconomy.Economy == null || savedDocument == null)
                throw new InvalidOperationException(GameText.Get("IslandBuildingEditor.Save.message2"));
            if (!viewsSynchronized) RefreshNegativeSpaces();
            
            var snapshot = singleItem == null ? Session.Document.Copy() : Session.Document;
            bool insert = singleItem != null && snapshot.Find(singleItem.id) != null;
            if (singleItem == null) Mounts.RecordHammockPoints(snapshot, walkPlacementIds, savedDocument);
            else if (insert) singleItem = Mounts.CaptureSupports(singleItem);

            committingConstruction = true;
            try
            {
                globalEconomy.Economy.CommitLayout(currentIslandId, savedDocument, snapshot, Store,
                    DateTime.UtcNow, attachment, background, singleItem, insert);
                if (singleItem == null) ResetSavedLayout(snapshot);
                else savedDocument.ApplySavedItem((ItemNode)singleItem.Copy(), insert);
                Session.ClearHistory();
                savedState = Session.StateId;
                pendingReloadRevision = -1;
            }
            finally { committingConstruction = false; }

            if (editing) RefreshToolControls(Session.Document.Find(SelectedId));
            WorldData.NotifySaved(currentIslandId, savedDocument, globalEconomy.Economy);
            LayoutSaved?.Invoke(currentIslandId, savedDocument);
            
            if (walkPlacementIds == null) ApplyConstructionVisibility();
            else FinalizeWalkPlacement();
            budgetSessionRevision = -1;
            UpdateConstructionBudget();
            int pending = globalEconomy.Economy.PendingCount(currentIslandId);
            status.text = pending > 0 ? GameText.Get("IslandBuildingEditor.Save") + pending + GameText.Get("IslandBuildingEditor.Save.2") : GameText.Get("IslandBuildingEditor.Save.3");
        }

        public BuildingDefinition DefinitionForNode(BuildingNode node) => WorldData.DefinitionForNode(node);
        public double FacilityIncomePerMinute(BuildingDocument document,Func<string,bool> isPending=null) =>
            WorldData.FacilityIncomePerMinute(document,isPending);

        bool RestoreRailingJunctions()
        {
            // Resolve any house sockets after the loaded island views exist.
            var layout = Session.Document.Copy();
            var resolver=CreateAnchorResolver(layout);
            if (!BoardwalkRailingCut.ConnectCornerPosts(layout,resolver)) return false;
            Session.Load(layout);
            ResetSavedLayout(layout);
            savedState = Session.StateId;
            return true;
        }
        public void Reload(){globalEconomy?.Economy?.FlushLayoutWrites();if(!File.Exists(Store.Path))throw new InvalidOperationException(GameText.Get("IslandBuildingEditor.Reload.message"));negativeSpaces.Clear();var document=Store.Load();CurtainPlacement.RestoreCurtainFits(document,FindDefinition);ResetSavedLayout(document);Session.Load(document);RestoreRailingJunctions();NotifyLayoutRestored();savedState=Session.StateId;SelectedId=null;status.text=GameText.Get("IslandBuildingEditor.Reload.message2");}
        void OnDestroy(){if (railingEdgeMaterial) Destroy(railingEdgeMaterial);ClearHammockTool();ClearPlacementPreview();if(selectionOutline)Destroy(selectionOutline);if(globalEconomy&&globalEconomy.Economy!=null)globalEconomy.Economy.Changed-=OnEconomyChanged;}
        int lastVisibilityRevision = -1;
        void OnEconomyChanged(){var revision=globalEconomy.Economy.FinancialRevision;if(revision==lastVisibilityRevision)return;lastVisibilityRevision=revision;if(walkPlacementIds != null && committingConstruction)return;ApplyConstructionVisibility();UpdateConstructionBudget();}
        ConstructionBudgetPreview lastBudget;
        bool budgetValid;
        void UpdateConstructionBudget()
        {
            if(!constructionBudget||!editing||Session==null||savedDocument==null||committingConstruction)return;
            var economy=globalEconomy?globalEconomy.Economy:null;
            if(economy==null){constructionBudget.text=GameText.Get("IslandBuildingEditor.UpdateConstructionBudget");constructionBudget.color=new Color(1,.42f,.38f);return;}
            if(budgetSessionRevision==Session.Revision&&budgetFinancialRevision==economy.FinancialRevision)return;
            try
            {
                ConstructionBudgetPreview preview;
                var leaf=Session.ChangedItem;
                if (!budgetValid || budgetSessionRevision!=Session.Revision-1 || budgetFinancialRevision!=economy.FinancialRevision ||
                    leaf==null || !economy.TryPreviewLeaf(currentIslandId,leaf,savedDocument.Find(leaf.id)!=null,
                        Session.Document.Find(leaf.id)!=null,lastBudget,out preview))
                    preview=economy.PreviewLayout(currentIslandId,savedDocument,Session.Document);
                lastBudget=preview; budgetValid=true;
                Caption(close, preview.EditCost > 0 ? GameText.Format("IslandBuildingEditor.UpdateConstructionBudget.2", preview.EditCost) : GameText.Get("IslandBuildingEditor.UpdateConstructionBudget.3"));
                constructionBudget.text = optionsOpen
                    ? GameText.Format("IslandBuildingEditor.UpdateConstructionBudget.4", preview.Balance, preview.ProjectedBalance)
                    : GameText.Format("IslandBuildingEditor.UpdateConstructionBudget.5", (preview.EditCost < 0 ? GameText.Get("IslandBuildingEditor.UpdateConstructionBudget.6") : GameText.Get("ui.build")), System.Math.Abs(preview.EditCost));
                constructionBudget.color=preview.AllConstructed?new Color32(242,230,194,255):new Color32(255,155,126,255);
                budgetSessionRevision=Session.Revision;budgetFinancialRevision=economy.FinancialRevision;
            }
            catch(Exception error){budgetValid=false;constructionBudget.text=GameText.Get("IslandBuildingEditor.UpdateConstructionBudget.message");constructionBudget.color=new Color(1,.42f,.38f);Debug.LogError("建造费用预览失败："+error.Message);budgetSessionRevision=Session.Revision;budgetFinancialRevision=economy.FinancialRevision;}
        }
        void FinalizeWalkPlacement()
        {
            var economy = globalEconomy.Economy;
            var built = economy.Completed(currentIslandId,Session.Document);
            // A previously queued item can finish in this transaction too.
            foreach (var id in hiddenForConstruction.ToArray())
                if (built.Includes(id) && objects.TryGetValue(id, out var completed))
                {
                    hiddenForConstruction.Remove(id);
                    completed.SetActive(true);
                    walkPlacementIds.Add(id);
                }
            foreach (var id in walkPlacementIds)
                if (!built.Includes(id))
                {
                    objects[id].SetActive(false);
                    hiddenForConstruction.Add(id);
                }
            foreach (var id in walkPlacementIds) IndexAnchors(Session.Document.Require(id));
            negativeSpaces.RegisterPlaced(walkPlacementIds.Select(id => objects[id]), content);
        }

        bool ApplyConstructionVisibility(bool refreshOpenings = true)
        {
            if(Session==null)return false;var economy=globalEconomy?globalEconomy.Economy:null;
            var built = economy != null && !editing ? economy.Completed(currentIslandId,Session.Document) : default;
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
        readonly RuntimeNegativeSpaceSystem negativeSpaces=new RuntimeNegativeSpaceSystem();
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
        readonly Dictionary<Vector2Int,List<(string owner, PathAnchorReference anchor, Vector3 point, Transform socket)>> anchorCells = new();
        readonly Dictionary<string,HashSet<Vector2Int>> anchorOwnership = new();
        static Vector2Int AnchorCell(Vector3 point) =>
            new Vector2Int(Mathf.FloorToInt(point.x / 4f),Mathf.FloorToInt(point.z / 4f));
        void ForgetAnchors(string id)
        {
            if (!anchorOwnership.Remove(id,out var cells)) return;
            foreach (var cell in cells)
            {
                anchorCells[cell].RemoveAll(entry => entry.owner == id);
                if (anchorCells[cell].Count == 0) anchorCells.Remove(cell);
            }
        }
        void IndexAnchors(BuildingNode node)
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
        bool SelectedEntrance(out PathAnchorReference reference, out Vector3 position)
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
            DrawPassageLandings();
            if (SelectedEntrance(out _, out var position)) DrawConnectionPoint(position);
        }

        void DrawConnectionPoint(Vector3 position) =>
            CurveScreenHandles.Draw(sceneCamera, position, new Color(.2f,1f,.8f), 8, true);

        bool PickConnectionPoint()
        {
            var mouse = IslandPointer.current;
            if (!sceneCamera || mouse == null || !mouse.leftButton.wasPressedThisFrame ||
                (IslandPointer.OverUI)) return false;
            var pointer = mouse.position.ReadValue();
            if (!SelectedEntrance(out var socket, out var position) ||
                CurveScreenHandles.Distance(sceneCamera, position, pointer) > 12f)
                return PickPassageLanding(pointer);

            OpenConnectionChoices(BoardwalkBuildingHandler.CanStartAtSocket, choice =>
            {
                if (!SelectedEntrance(out var current, out _) || current.targetId != socket.targetId ||
                    current.pointId != socket.pointId) return;
                var handler = (BoardwalkBuildingHandler)HandlerFor(choice.id);
                var id = handler.CreateFromSocket((BoardwalkDefinition)choice, current.Copy());
                CloseInventoryPanels();
                RememberPlacedItem(choice.id);
                SelectNode(id);
                handler.BeginPlacedItemEdit(choice);
            });
            return true;
        }

        void OpenConnectionChoices(Func<BuildingDefinition,bool> filter, Action<BuildingDefinition> choose)
        {
            CloseInventoryPanels();
            inventoryPanel.SetActive(true);
            ShowInventoryChoices(filter, choice => Run(() => choose(choice)));
        }

        public bool TryFindAnchor(Vector3 position,string excludeId,out PathAnchorReference reference,out Vector3 snapped)
        {
            reference=null; snapped=position;
            if (!AutoAlignmentEnabled) return false;
            const float reach=1.25f;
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
                        if(!entry.socket || !entry.socket.GetComponent<IslandAnchorSocket>().isActiveAndEnabled) continue;
                        point=entry.socket.position;
                    }
                    var delta=point-position; float distance=delta.x*delta.x+delta.z*delta.z;
                    if(Mathf.Abs(delta.y)>2.5f || distance>=best) continue;
                    best=distance; snapped=point;
                    reference=new PathAnchorReference {targetId=entry.owner,anchor=entry.anchor.anchor,pointId=entry.anchor.pointId};
                    if(reference.anchor=="socket" && Session.Document.Find(excludeId) is BoardwalkNode path)
                        snapped-=Vector3.up*(BoardwalkViewCurrent.DeckHeight*path.transform.scale);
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
        int curveInputFrame = -1;
        internal void ConsumeCurveInput() => curveInputFrame = Time.frameCount;
        void RefreshNetOpening(string id)
        {
            if (Session?.Document.Find(id)?.HasPart<FootprintPart>() == true &&
                content && objects.TryGetValue(id,out var net))
            {
                net.GetComponent<NodeView>()?.FixedProfiles?.Refresh();
                negativeSpaces.RegisterPlaced(new[] {net},content);
            }
        }
        void Update()
        {
            var keyboard = Keyboard.current;
            if (heldTurnId != null)
            {
                bool sameSelection = editing && !placing && SelectedId == heldTurnId && !Editors.IsEditing;
                bool cancel = !sameSelection || keyboard == null || keyboard.escapeKey.wasPressedThisFrame;
                if (cancel || !keyboard.tKey.isPressed) EndHeldTurn(!cancel);
                else PreviewHeldTurn(Time.unscaledDeltaTime);
                return;
            }
            if (curveInputFrame == Time.frameCount) return;
            if (draggedCatalogRail)
            {
                if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) CancelCatalogRailDrag();
                return;
            }
            if (!editing || Session == null) return;
            if(UpdateVineTool())return;
            if (HandleGalleryKeys(keyboard) || HandleVisibleCategoryShortcut(Keyboard.current)) return;
            if(Editors.IsEditing)return;if(Keyboard.current?.escapeKey.wasPressedThisFrame==true && (CancelItemShapeDrag() || CancelBuildOperation())) return;
            if (IsHistoryShortcut(keyboard) && (CancelItemShapeDrag() ||
                ((dragging || transformHandlesDragging) && CancelBuildOperation()))) return;
            if (movingBed) { UpdateHammockAnchor(); return; }
            if (movingChairAnchor) { UpdateChairAnchor(); return; }
            if (!dragging && !transformHandlesDragging && ladderHandle==0 && itemOutlineTool?.Dragging!=true && keyboard != null &&
                !(EventSystem.current && EventSystem.current.currentSelectedGameObject &&
                  EventSystem.current.currentSelectedGameObject.GetComponent<InputField>() is InputField field && field.isFocused))
            {
                if (HandleHistoryShortcut(keyboard) || HandleCatalogShortcut(keyboard)) return;
                if (!placing && !inventoryPanel.activeSelf && !replacePanel.activeSelf && !hierarchyPanel.activeSelf &&
                    HandleObjectShortcut(keyboard)) return;
                if (!keyboard.ctrlKey.isPressed && !keyboard.altKey.isPressed &&
                    !keyboard.leftCommandKey.isPressed && !keyboard.rightCommandKey.isPressed)
                {
                    if (keyboard.rKey.wasPressedThisFrame && TrySnapRotation()) return;
                    if ((placing ? keyboard.tKey.isPressed : keyboard.tKey.wasPressedThisFrame) && CanTurnInScene())
                    {
                        if (placing) RotateBy(TurnSpeed * Time.unscaledDeltaTime);
                        else
                        {
                            BeginHeldTurn();
                            PreviewHeldTurn(Time.unscaledDeltaTime);
                        }
                        return;
                    }
                }
                int direction = (keyboard.periodKey.wasPressedThisFrame ? 1 : 0) -
                    (keyboard.commaKey.wasPressedThisFrame ? 1 : 0);
                if (!placing && direction != 0 && CanTurnInScene()) { RotateBy(direction * 45f); return; }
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
                    if (previousPose != SelectedObject.localToWorldMatrix) RefreshNetOpening(transformHandlesId);
                    RefreshTransformPreviewFields();
                }
                if(mouse.leftButton.wasReleasedThisFrame)FinishTransformHandles();
                return;
            }
            if(dragging){if(mouse.leftButton.isPressed)PreviewDrag(mouse.position.ReadValue());if(mouse.leftButton.wasReleasedThisFrame)FinishDrag();return;}
            // The scene Update can precede the EventSystem's first hover update over a card.
            if (mouse.leftButton.wasPressedThisFrame && PointerInsideHandbook(mouse.position.ReadValue())) return;
            if(!placing && (EditWaterLevel() || EditPlatformAir() || PickConnectionPoint() || UpdateItemShape()))return;
            if(!mouse.leftButton.wasPressedThisFrame||(IslandPointer.OverUI))return;
            var events = EventSystem.current;
            if (events && events.currentSelectedGameObject &&
                events.currentSelectedGameObject.TryGetComponent<InputField>(out var focusedInput) && focusedInput.isFocused)
                events.SetSelectedGameObject(null);
            if (!placing && (BeginObjectCenter(mouse.position.ReadValue()) || BeginHammockHandle(mouse.position.ReadValue()) || BeginChairHandle(mouse.position.ReadValue()))) return;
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
            var plant=PickBorderPlant(ray,hasHit?hit.distance:2000f);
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
            if (TryStepOutOfHouseSelection(sceneSelection)) return;
            CloseInventoryPanels();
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
                ResumeBookAfterCancel();
            }
            Refresh();
        }

        internal void FinishPointerPlacement(string parent, Vector3 position, float yaw, bool repeat)
        {
            placementParent = parent;
            Run(() => ContinuePlacement(position, yaw, repeat));
        }

        void PlaceFromPointer(BuildingDefinition definition, Vector2 pointer, string parent, bool repeat)
        {
            if (TryPlacementEdge(definition, pointer, out var host, out var selectedEdge, out var range))
            {
                Run(() => PlaceRailingOnEdge(definition, host, selectedEdge, range, parent));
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
            placingId = definition.id;
            placementParent = parent;
            Run(() =>
            {
                ContinuePlacement(point, angle, repeat,dimensions);
                if (!repeat && !(HandbookOpen && definition is BoardwalkDefinition { curveKind: BezierPathKind.Offset })) CloseInventoryPanels();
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
                if(definition.HasTag("curtain") && hit.collider.GetComponentInParent<NodeView>() is NodeView windowView &&
                    Session.Document.Find(windowView.Id) is ItemNode window &&
                    CurtainPlacement.TryCurtainFit(definition,FindDefinition(window.itemId),window,out var fittedPosition,out var fittedSize))
                {
                    parent=window.parentId;
                    point=fittedPosition;
                    angle=window.transform.yaw;
                    dimensions=fittedSize;
                    return true;
                }
                if (definition.HasTag("wall-mounted"))
                    parent = HouseWallPlacement.FloorAtWall(Session.Document, hit) ?? parent;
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
            if(!definition.SubmergedPlacement && !Layout.IsWallFixture(definition,parent)) point.y = Layout.PlacementHeight(point,0f);
            point -= Quaternion.Euler(0,angle,0) * Vector3.Scale(dimensions,definition.PlacementOriginOffset);
            if(!actor && definition is BoardwalkDefinition or BezierStairDefinition)
                point=PathEndpoint(point);
            if(!actor && definition is BuildingItemDefinition item && !definition.HasTag("wall-mounted") &&
                !Layout.IsWallFixture(definition,parent) && OnGrid(parent,ref point,item,dimensions,catalogHeading))
                angle=frame.transform.yaw + catalogHeading;
            return true;
        }

        RaycastHit[] placementHits = new RaycastHit[32];
        bool TryPlacementHit(Ray ray, out RaycastHit hit, Transform exclude = null, bool ignoreWater = false)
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
        bool transformHandlesDragging,transformHandlesChanged;string transformHandlesId;BuildingDocument transformHandlesSnapshot;
        bool IsWallMounted(BuildingNode node)=>node is ItemNode item&&catalog.Find(item.itemId)&&catalog.Find(item.itemId).HasTag("wall-mounted");
        bool ConstrainManipulation(BuildingNode node,Transform target){foreach(var handler in InteractionHandlers(node))if(!handler.ConstrainManipulation(node,target))return false;return true;}
        void FinishTransformHandles()
        {
            var result=transformHandles.Result;bool rotated=transformHandles.IsRotating;
            transformHandles.End();transformHandlesDragging=false;
            var id=transformHandlesId;transformHandlesId=null;
            if(lastDragPreview!=null)ReleaseDragGeometry();
            if(!transformHandlesChanged){transformHandlesSnapshot=null;Sync();return;}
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
        CurveScreenHandles.HeightDrag objectHeight;
        bool raisingObject;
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
        void BeginDrag(string id,Vector2 pointer,bool raise=false){raisingObject=raise;if(!objects.TryGetValue(id,out var root))return;dragId=id;dragStart=Session.Document.Find(id) is GroupNode?Session.Document.Center(id):root.transform.position;StartDragPlane(pointer);}
        bool UsesAnchors(BuildingNode node) => DefinitionForNode(node)?.PlacementTool is ISuspensionView;
        bool AnchorsOnly(BuildingNode node) => DefinitionForNode(node)?.PlacementTool is ISuspensionView and not IVerticalSlide;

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
            snapDragReady = dragPreviewStarted = dragMoved = false;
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
                if (!ConstrainManipulation(node, root)) { root.position = previous; return; }
                position = root.position;
                if (node is ItemNode curtain && curtain.Has<CurtainPart>() &&
                    TryPlacementHit(ray, out var hit, root, ignoreWater:true) &&
                    hit.collider.GetComponentInParent<NodeView>() is NodeView view &&
                    Session.Document.Find(view.Id) is ItemNode window && window.parentId == curtain.parentId &&
                    window.id != curtain.Get<CurtainPart>()?.windowId && CurtainPlacement.TryCurtainFit(FindDefinition(curtain.itemId),
                        FindDefinition(window.itemId),window,out var fittedPosition,out _))
                    position = fittedPosition;
            }

            dragPreview = position;
            dragMoved = (position - dragStart).sqrMagnitude > .0001f;
            if (movingHouses.Count > 0)
            {
                if (node is GroupNode)
                    objects[dragId].transform.position = dragRootStart + (position - dragStart);
                RefreshTransformPreviewFields();
                return;
            }
            var candidate=Session.Document.Copy();
            MoveSelection(candidate,dragId,position);
            ResolveBuildingConnections(candidate);
            ShowSocketMove(candidate,false,dragPathViews,lastDragPreview);
            lastDragPreview=candidate;
            RefreshTransformPreviewFields();
        }

        Vector3 dragRootStart;
        readonly List<HouseRoomConnectivity> movingHouses = new();
        BuildingDocument lastDragPreview;
        readonly HashSet<BoardwalkViewCurrent> dragPathViews = new();
        void ReleaseDragGeometry()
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
        void FinishDrag(){ReleaseDragGeometry();var id=dragId;var position=dragPreview;bool moved=dragMoved;dragging=false;dragId=null;if(!moved){if(dragPreviewStarted)Sync();return;}try{Session.Execute(GameText.Get("IslandBuildingEditor.FinishDrag"),doc=>MoveSelection(doc,id,position));status.text=GameText.Get("IslandBuildingEditor.FinishDrag.2");}catch(Exception e){Sync();status.text=e.Message;}}
        void CancelDrag(){if(!dragging)return;ReleaseDragGeometry();dragging=false;dragId=null;if(dragPreviewStarted&&Session!=null&&content)Sync();}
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
        void Duplicate(){if(SelectedId!=null){SelectedId=Session.Duplicate(SelectedId);status.text=GameText.Get("IslandBuildingEditor.Duplicate");}}
        void Delete()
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
        void Ungroup(){if(SelectedId!=null){Session.Ungroup(SelectedId);SelectedId=null;}}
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
        void Replace(string definitionId)
        {
            var previous=SelectedId;
            SelectedId=ReplaceNode(previous,definitionId);
            if(SelectedId!=previous)replacementPairs.Add((previous,SelectedId));
            CloseInventoryPanels();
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

        void PopulateInventory()
        {
            if (inventorySource == null) return;
            string query = inventorySearch ? inventorySearch.text.Trim() : string.Empty;
            var choices = inventorySource.Where(definition => Available(definition) && (!catalogAllowsDrop || definition.CanPlaceFromHandbook) && inventoryFilter(definition) &&
                (definition.displayName.IndexOf(query,StringComparison.OrdinalIgnoreCase) >= 0 ||
                 definition.id.IndexOf(query,StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
            inventoryGrid ??= new HandbookItemGrid(inventoryScroll,catalogCardPrefab ? catalogCardPrefab : itemChoicePrefab);
            inventoryGrid.SetItems(choices,BindCatalogCard,catalogAllowsDrop ? bookmarkedItem : null);
        }

        void BindCatalogCard(ItemChoiceCard card, BuildingDefinition definition)
        {
            card.name = "Create " + definition.id;
            if (card.TryGetComponent<CatalogCardDrag>(out var drag))
            {
                if (catalogAllowsDrop) drag.Bind(definition,this,inventoryScroll);
                else drag.enabled = false;
            }
            card.Bind(definition,() => inventoryChoose(definition));
        }

        void HighlightBookItem(string id) => inventoryGrid?.Highlight(id);
        void ShowInventoryCategory(string tag)
        {
            if (bookScope!=null) { OpenPage(tag); return; }
            indexOpen = false;
            if (!CanOpenInventory(Session?.Document.Find(SelectedId))) return;
            if (inventoryPanel.activeSelf && scopedInventoryId != null && scopedInventoryId == SelectedId)
            {
                if (recentCatalog)
                {
                    var scope = Session.Document.Find(scopedInventoryId);
                    CloseInventoryPanels();
                    OpenScopedInventory(scope,tag);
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

        void Refresh()
        {
            if (!HandbookOpen && scopedInventoryId != null && scopedInventoryId != SelectedId) CloseInventoryPanels();
            if(!CanOpenInventory(Session?.Document.Find(SelectedId))){inventoryPanel.SetActive(false);replacePanel.SetActive(false);}
            if(!panel||!editing)return;var node=Session?.Document.Find(SelectedId);PresentAreaContext(node);ordinaryProperties.Present(this);Editors.Present(node,Session?.Document);if(propertiesPanel!=ordinaryProperties.gameObject)ordinaryProperties.gameObject.SetActive(false);propertiesPanel.SetActive(!placing&&node!=null&&!(node is AreaLayerNode)&&(HandlerFor(node)?.ShowProperties(node)??true)&&!Editors.IsEditing);bool scopedCatalogOpen = inventoryPanel.activeSelf && scopedInventoryId != null;categoriesPanel.SetActive(!placing && inventoryPanel.activeSelf && (node==null || scopedCatalogOpen));categorySidebar.Present(scopedCatalogOpen ? scopedCategories : null, inventoryCategory);bool docked = propertiesPanel == ordinaryProperties.gameObject && ordinaryProperties.HasActionDock;
            selectionActions.SetActive(!docked&&!placing&&node!=null&&!scopedCatalogOpen&&!Editors.IsEditing);
            if(node==null) replacePanel.SetActive(false);bool canAdd=CanAddChildren(node);replaceToggle.gameObject.SetActive(CanOpenInventory(node));replaceToggle.interactable=node is ItemNode||canAdd;replaceToggle.GetComponentInChildren<Text>().text=canAdd?GameText.Get("IslandBuildingEditor.Refresh"):GameText.Get("ui.replace");selection.text=node==null?GameText.Get("ui.noSelection"):DisplayName(node);Editors.PresentActions(node);
            if(selectionIcon){var definition=SelectedItemDefinition;selectionIcon.sprite=definition?definition.icon:HandlerFor(node)?.Icon;selectionIcon.enabled=selectionIcon.sprite;}
            RefreshToolControls(node);
            PresentHandbook();
            if (docked && node != null) ordinaryProperties.ShowActions(replaceToggle.gameObject.activeSelf && replaceToggle.interactable,
                canAdd, placeSame && placeSame.gameObject.activeSelf, DefinitionForNode(node), node is GroupNode);
            RefreshHierarchy();foreach(var button in new[]{duplicate,delete,group})button.interactable=node!=null;ungroup.interactable=node?.GetType()==typeof(GroupNode);
            if(node==null){ClearGroupHandle();if(transformHandles)transformHandles.Refresh(sceneCamera,null);return;}
            var item=node as SpatialNode;var position=item!=null?item.transform.position:Session.Document.Center(node.id);
            if (node is GroupNode && Session.Document.ItemsIn(node.id).Any()) ShowGroupHandle(node.id,position);
            else ClearGroupHandle();
            if (transformHandles)
            {
                bool wall = IsWallMounted(node);
                var mode = SelectionTransformHandles.ModeFor(node, wall);
                bool show = vineToolId==null && !placing && !ordinaryProperties.OutlineEditorOpen && node is SpatialNode &&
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
                CloseInventoryPanels();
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
            BuildingDefinition buildingDefinition = RepeatDefinition(node);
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
    }
}
