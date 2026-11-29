using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using CoralBayNext.Model;
using CoralBayNext.Model.Buildings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
namespace CoralBayNext.Presentation
{
    public sealed partial class IslandBuildingEditor:MonoBehaviour
    {
        public BuildingItemCatalog catalog;
        public GlobalEconomyManager globalEconomy;
        public ItemChoiceCard itemChoicePrefab;
        [SerializeField] ItemChoiceCard catalogCardPrefab;
        public IEnumerable<BuildingDefinition> Presets => DefinitionCatalogs.SelectMany(c=>c.items).Where(d=>d).Distinct();
        IEnumerable<BuildingItemCatalog> DefinitionCatalogs=>new[]{catalog}.Concat(Handlers.Select(h=>h.DefinitionCatalog)).Where(c=>c).Distinct();
        public BuildingDefinition FindDefinition(string id)=>DefinitionCatalogs.Select(c=>c.FindDefinition(id)).FirstOrDefault(d=>d);
        public Predicate<BuildingDefinition> CatalogFilter { get; set; }
        public bool Available(BuildingDefinition definition) => definition && (CatalogFilter?.Invoke(definition) ?? true);
        public IEnumerable<BuildingDefinition> ReplacementsFor(BuildingDefinition source)=>
            DefinitionCatalogs.FirstOrDefault(c=>c.items.Contains(source))?.ReplacementDefinitions(source).Where(Available)??Enumerable.Empty<BuildingDefinition>();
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
        public BuildingSession Session{get;private set;}
        public bool IsPlacing => placing;
        public Button FurnitureTool => furnitureTool;
        public Button DoorsTool => buildingTool;
        public Button PathsTool => boardwalkTool;
        public string CurrentIslandId => currentIslandId;
        public bool IsEditing=>editing;
        public bool HasActivePreview=>dragging||transformHandlesDragging;
        public BuildingDefinition HeldItemDefinition=>!editing?null:placing?catalog.FindDefinition(placingId):SelectedItemDefinition;
        public BuildingStore Store{get;private set;}
        public event Action<string,BuildingDocument> LayoutSaved;
        public event Action LayoutRestored;
        public BuildingDocument SavedLayout => savedDocument;
        BuildingDocument savedDocument;
        string currentIslandId;
        int budgetSessionRevision=-1,budgetFinancialRevision=-1;
        bool committingConstruction;
        public string SelectedId{get;private set;}
        public BuildingItemDefinition SelectedItemDefinition => Session?.Document.Find(SelectedId) is ItemNode item ? catalog.Find(item.itemId) : null;
        public Transform SelectedObject=>SelectedId!=null&&objects.TryGetValue(SelectedId,out var value)?value.transform:null;
        public bool TryGetOrbitPivot(out Vector3 pivot)
        {
            pivot = default;
            if (!editing || placing || SelectedId == null) return false;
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
        SpecialBuildingHandler[] handlers;
        SpecialBuildingHandler[] Handlers => handlers==null||handlers.Length==0?(handlers=GetComponents<SpecialBuildingHandler>()):handlers;
        SpecialBuildingHandler HandlerFor(BuildingNode node)=>node==null?null:Handlers.FirstOrDefault(h=>h.Supports(node)||h.IsContainer(node));
        SpecialBuildingHandler HandlerFor(string definitionId)=>Handlers.FirstOrDefault(h=>h.SupportsDefinition(definitionId));
        void ApplyPose(BuildingDocument document,BuildingNode node,WorldPose pose){var handler=HandlerFor(node);if(handler==null||!handler.ApplyPose(document,node,pose))document.SetWorld(node.id,pose);}
        string NodeDefinitionId(BuildingNode node)=>node is ItemNode item?item.itemId:HandlerFor(node)?.NodeDefinitionId(node)??"";
        bool CanAddChildren(BuildingNode node)=>node is GroupNode||(HandlerFor(node)?.CanAddChildren(node)??false);
        bool IsContainer(BuildingNode node)=>node is GroupNode||(HandlerFor(node)?.IsContainer(node)??false);
        bool CanOpenInventory(BuildingNode node)=>HandlerFor(node)?.CanOpenInventory(node)??true;
        public void RefreshSelection()=>Refresh();
        string SelectableNodeId(string id)
        {
            var node=Session?.Document.Find(id);
            if(node==null)return null;
            foreach(var handler in Handlers)
            {
                var redirected=handler.RedirectSelection(node,Session.Document);
                if(redirected!=node.id)return redirected;
            }
            return node.id;
        }
        public void SelectNode(string id){var target=SelectableNodeId(id);if(target==null)return;SelectedId=target;Refresh();}
        readonly Dictionary<string,GameObject> objects=new Dictionary<string,GameObject>();
        readonly HashSet<string> hiddenForConstruction=new HashSet<string>();
        Transform content;bool placing,editing,saveBlocked,dragging,dragMoved;Plane dragPlane;Vector3 dragStart,dragHit,dragPreview;string dragId;
        GameObject groupHandle;Material handleMaterial;
        string placingId="bed",placementParent="";
        void Start()
        {
            if(globalEconomy&&globalEconomy.Economy!=null)globalEconomy.Economy.Changed+=OnEconomyChanged;
            close.onClick.AddListener(()=>Run(FinishEditing));
            categorySidebar = categoriesPanel.GetComponent<BuildCategorySidebar>(); categorySidebar.Bind(ShowInventoryCategory);
            BindBuildTools();
            replaceToggle.onClick.AddListener(()=>{if(Handlers.Any(h=>h.HandleSelectionAction()))return;var selected=Session?.Document.Find(SelectedId);hierarchyPanel.SetActive(false);if(CanAddChildren(selected)){OpenScopedInventory(selected);}else if(selected is ItemNode){ShowReplacementCatalog();}});
            hierarchyToggle.onClick.AddListener(() =>
            {
                bool open = !hierarchyPanel.activeSelf;
                CloseInventoryPanels();
                hierarchyPanel.SetActive(open);
                Refresh();
            });
            replacementOptionTemplate.gameObject.SetActive(false);
            inventoryOptionTemplate.gameObject.SetActive(false);BuildInventoryMenu();foreach(var handler in Handlers)handler.Bind();
            save.onClick.AddListener(()=>Run(Save));reload.onClick.AddListener(()=>Run(RequestReload));ordinaryProperties.Bind(this);
            group.onClick.AddListener(()=>Run(Group));ungroup.onClick.AddListener(()=>Run(Ungroup));undo.onClick.AddListener(()=>Run(()=>Session.Undo()));redo.onClick.AddListener(()=>Run(()=>Session.Redo()));
        }
        public async Awaitable LoadIslandAsync(ArrivalIslandDefinition definition,Transform root,BuildingDocument loadedDocument)
        {
            handlers=GetComponents<SpecialBuildingHandler>();
            var ids=new HashSet<string>();foreach(var handler in Handlers)if(string.IsNullOrWhiteSpace(handler.DefinitionId)||catalog.Contains(handler.DefinitionId)||!ids.Add(handler.DefinitionId))throw new InvalidOperationException("特殊物品定义缺失或 ID 重复。");
            if(string.IsNullOrEmpty(definition.islandId)||definition.islandId.Any(c=>!char.IsLetterOrDigit(c)&&c!='-'&&c!='_'))throw new InvalidOperationException("岛屿 ID 无效。");
            var allDefinitions=DefinitionCatalogs.ToArray();foreach(var list in allDefinitions)list.Validate();
            var definitionIds=new HashSet<string>();foreach(var entry in allDefinitions.SelectMany(list=>list.items))if(!definitionIds.Add(entry.id))throw new InvalidOperationException("Duplicate ID across item catalogs: "+entry.id);
            foreach(var definitionEntry in allDefinitions.SelectMany(list=>list.items).Where(d=>d&&!(d is BuildingItemDefinition)))
            {
                int count=Handlers.Count(handler=>handler.SupportsDefinition(definitionEntry.id));
                if(count!=1)throw new InvalidOperationException("特殊物品必须恰好由一个处理器支持："+definitionEntry.id+"（当前 " +count+" 个）。");
            }
            foreach(var handler in Handlers)handler.ValidateConfiguration();CloseIsland();Store=Layouts.Open(definition);
            if(loadedDocument==null)throw new InvalidOperationException("岛屿布局未加载。");saveBlocked=false;
            currentIslandId=definition.islandId;ResetSavedLayout(loadedDocument);var holder=new GameObject("Placed Buildings");holder.transform.SetParent(root,false);content=holder.transform;Session=new BuildingSession(loadedDocument,DefinitionExists);
            Mounts = new BuildingMounts(content,IslandController.Instance?.world.EnvironmentTransform,objects);
            Layout = new BuildingLayoutCommands(Session, Handlers, Available, CreateAnchorResolver, content);
            savedState=Session.StateId;pendingReloadRevision=-1;
            await SynchronizeViewsAsync(true);
            if (RestoreRailingJunctions()) await SynchronizeViewsAsync(false);
            ResidentAttractionMap.ForIsland(root).Refresh();
            foreach(var handler in Handlers)handler.PreparePanel();
            Session.Changed+=Sync;
        }
        internal BuildingLayoutCommands Layout { get; private set; }
        internal BuildingMounts Mounts { get; private set; }

        bool DefinitionExists(string id)=>FindDefinition(id)&&(catalog.Contains(id)||HandlerFor(id)!=null);
        public void PlaceAt(Vector3 position,float placementYaw=0f)
        {
            var definition=catalog.FindDefinition(placingId);
            if (!BuildingLayoutCommands.SuspendedItem(placingId))
                position.y = Mathf.Max(.3f, position.y);
            SelectedId = Layout.Place(definition, placementParent ?? "", position, placementYaw, pendingHammockEnds);
            placing=false;
            Refresh();
            if (editing && HandlerFor(definition.id) is BoardwalkBuildingHandler boardwalk)
                boardwalk.boardwalkEditor.BeginEndpointPlacement((definition as BoardwalkDefinition)?.placementRailing);
        }
        public void BeginPlacement(string id)
        {
            if (!PrepareCatalogPlacement(id, out placementParent)) return;
            if (repeatPlacement)
            {
                repeatPlacement.SetIsOnWithoutNotify(repeatByItem.TryGetValue(id,out var continuous) && continuous);
                PaintOption(repeatPlacement,"连续摆放");
            }
            ClearHammockTool();
            dragPlacement=false;placingId=id;placing=true;CloseInventoryPanels();status.text=string.IsNullOrEmpty(placementParent)?"点击表面放置物品；Esc 取消。":"点击表面，放置到选中层级；Esc 取消。";
            if (id == "hanging-chair") status.text = "点击树干、木棍等可挂载表面，挂上秋千。";
            if (id == "hammock") status.text = "点击树干、木棍等可挂载表面，选择第一个挂点。";
            Refresh();
        }
        bool PrepareCatalogPlacement(string id, out string parent)
        {
            var selected = Session.Document.Find(SelectedId);
            parent = CanAddChildren(selected) ? selected.id : "";
            var definition = catalog.FindDefinition(id);
            if (!Available(definition) || definition is HouseBlockDefinition || !catalog.Creatable.Contains(definition))
            {
                status.text = "此物品不能直接放置。";
                return false;
            }
            foreach (var handler in Handlers)
                if (!handler.PreparePlacement(id, selected, ref parent)) return false;
            return true;
        }

        void PickUpCatalogItem(BuildingDefinition definition)
        {
            if (!editing || !inventoryPanel.activeInHierarchy || Handlers.Any(h => h.IsEditing)) return;
            BeginPlacement(definition.id);
            dragPlacement = placing;
            if (dragPlacement)
            {
                if (!BuildingLayoutCommands.SuspendedItem(definition.id)) status.text = "";
                PresentToolBar(Session.Document.Find(SelectedId));
            }
        }

        public void CloseIsland(){ResetItemShape();GetComponent<BoardwalkBuildingHandler>()?.boardwalkEditor?.ClearHouseEndpoints();negativeSpaces.Clear();foreach(var handler in Handlers)handler.ReleaseUI();ordinaryProperties.Present(this);CancelDrag();ClearSelectionHandles();ClearGroupHandle();placing=false;editing=false;if(navigation&&navigation.isActiveAndEnabled)navigation.Show(IslandUINavigation.Section.Browse);if(Session!=null)Session.Changed-=Sync;Mounts=null;Layout=null;Session=null;Store=null;savedDocument=null;walkSaveMirror=null;currentIslandId=null;Anchors=null;SelectedId=null;content=null;objects.Clear();anchorCells.Clear();anchorOwnership.Clear();hiddenForConstruction.Clear();}
        void ClearSelectionHandles(){CancelHammockAnchor();CancelChairAnchor();if(transformHandles){transformHandles.Cancel();transformHandles.Refresh(null,null);}transformHandlesDragging=false;transformHandlesId=null;transformHandlesSnapshot=null;transformHandlesChanged=false;}
        public void OpenInventory()
        {
            if (!editing) return;
            BuildInventoryMenu();
            inventoryCategory = null;
            recentCatalog = false;
            inventoryPanel.SetActive(true);
            Refresh();
        }
        void FinishEditing(){foreach(var handler in Handlers)handler.CloseEditor();CancelDrag();ClearSelectionHandles();Save();SetEditing(false);NotifyLayoutRestored();}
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
        void SetEditing(bool value){if(Session==null)return;foreach(var handler in Handlers)handler.CloseEditor();CancelDrag();editing=value;budgetSessionRevision=-1;placing=false;if(!value){ClearSelectionHandles();ClearGroupHandle();SelectedId=null;}inventoryPanel.SetActive(false);propertiesPanel.SetActive(false);replacePanel.SetActive(false);hierarchyPanel.SetActive(false);navigation.Show(value?IslandUINavigation.Section.Build:IslandUINavigation.Section.Browse);ApplyConstructionVisibility();Refresh();UpdateConstructionBudget();}
        void Run(Action action){try{if(Session==null)throw new InvalidOperationException("请先进入岛屿。");action();Refresh();}catch(Exception e){Debug.LogException(e,this);status.text=e.Message;}}
        BuildingDocument walkSaveMirror;
        void ResetSavedLayout(BuildingDocument source)
        {
            savedDocument = source.Copy();
            savedDocument.IndexCommitted();
            walkSaveMirror = source.Copy();
        }
        public void Save() => Save(null);
        void Save(IslandSaveAttachment attachment, bool viewsSynchronized = false, bool background = false, ItemNode singleItem = null){if(saveBlocked)throw new InvalidOperationException("原存档读取失败，禁止覆盖。");if(!globalEconomy||globalEconomy.Economy==null||savedDocument==null)throw new InvalidOperationException("经济系统未就绪，无法保存建筑。");if(!viewsSynchronized)RefreshNegativeSpaces();var snapshot = singleItem == null ? Session.Document.Copy() : Session.Document;
            bool insert = singleItem != null && snapshot.Find(singleItem.id) != null;
            if (singleItem == null) Mounts.RecordHammockPoints(snapshot,walkPlacementIds,savedDocument);
            else if (insert && singleItem.itemId == "hammock")
            {
                var mount = new BuildingDocument();
                singleItem = (ItemNode)singleItem.Copy();
                mount.nodes.Add(singleItem);
                Mounts.RecordHammockPoints(mount);
            }
            committingConstruction=true;try{
                globalEconomy.Economy.CommitLayout(currentIslandId,savedDocument,snapshot,Store,DateTime.UtcNow,attachment,
                    background: background,singleItem:singleItem,insert:insert,mirror:walkSaveMirror);
                if (singleItem == null) ResetSavedLayout(snapshot);
                else savedDocument.ApplySavedItem((ItemNode)singleItem.Copy(),insert);
                Session.ClearHistory();savedState=Session.StateId;pendingReloadRevision=-1;}finally{committingConstruction=false;}if(editing)RefreshToolControls(Session.Document.Find(SelectedId));LayoutSaved?.Invoke(currentIslandId,savedDocument);
            if (walkPlacementIds == null) ApplyConstructionVisibility();
            else FinalizeWalkPlacement();
            budgetSessionRevision=-1;UpdateConstructionBudget();int pending=globalEconomy.Economy.PendingBuildings.Count(x=>x.islandId==currentIslandId);status.text=pending>0?"已保存，本岛有 "+pending+" 项建筑等待建造。":"已保存当前岛屿布局。";}
        public BuildingDefinition DefinitionForNode(BuildingNode node)=>node is ItemNode||node is SpatialNode?FindDefinition(NodeDefinitionId(node)):null;
        IslandLayoutRepository layouts;
        internal IslandLayoutRepository Layouts => layouts ??= new IslandLayoutRepository(DefinitionExists, () => globalEconomy?.Economy?.PendingLayoutWrites ?? System.Threading.Tasks.Task.CompletedTask);

        public System.Threading.Tasks.Task<BuildingDocument> ReadSavedLayoutAsync(ArrivalIslandDefinition island) =>
            Layouts.ReadAsync(island,destroyCancellationToken);

        public BuildingDocument ReadSavedLayout(ArrivalIslandDefinition island) => Layouts.Read(island);
        public double FacilityIncomePerMinute(BuildingDocument document,Func<string,bool> isPending=null)
        {
            double total=0;
            foreach(var node in document.nodes)
            {
                if(node is ItemNode||node is GroupNode)continue;
                bool available=true;for(var parent=node;parent!=null;parent=document.Find(parent.parentId))if(isPending!=null&&isPending(parent.id)){available=false;break;}if(!available)continue;
                var definition=FindDefinition(NodeDefinitionId(node));if(!definition)continue;
                total+=Math.Max(0,definition.IncomePerMinute);
            }
            return total;
        }
        bool RestoreRailingJunctions()
        {
            // Resolve any house sockets after the loaded island views exist.
            var layout = Session.Document.Copy();
            if (!BoardwalkRailingCut.ConnectCornerPosts(layout,CreateAnchorResolver(layout))) return false;
            Session.Load(layout);
            ResetSavedLayout(layout);
            savedState = Session.StateId;
            return true;
        }
        public void Reload(){globalEconomy?.Economy?.FlushLayoutWrites();if(!File.Exists(Store.Path))throw new InvalidOperationException("尚无保存的布局。");negativeSpaces.Clear();var document=Store.Load();ResetSavedLayout(document);Session.Load(document);RestoreRailingJunctions();NotifyLayoutRestored();savedState=Session.StateId;SelectedId=null;status.text="已恢复布局。";}
        void OnDestroy(){if (railingEdgeMaterial) Destroy(railingEdgeMaterial);ClearHammockTool();ClearPlacementPreview();if(selectionOutline)Destroy(selectionOutline);if(structureHighlight)Destroy(structureHighlight);if(roofGeometryHighlight)Destroy(roofGeometryHighlight);if(globalEconomy&&globalEconomy.Economy!=null)globalEconomy.Economy.Changed-=OnEconomyChanged;}
        int lastVisibilityRevision = -1;
        void OnEconomyChanged(){var revision=globalEconomy.Economy.FinancialRevision;if(revision==lastVisibilityRevision)return;lastVisibilityRevision=revision;if(walkPlacementIds != null && committingConstruction)return;ApplyConstructionVisibility();UpdateConstructionBudget();}
        ConstructionBudgetPreview lastBudget;
        bool budgetValid;
        void UpdateConstructionBudget()
        {
            if(!constructionBudget||!editing||Session==null||savedDocument==null||committingConstruction)return;
            var economy=globalEconomy?globalEconomy.Economy:null;
            if(economy==null){constructionBudget.text="资金信息不可用";constructionBudget.color=new Color(1,.42f,.38f);return;}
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
                string change=preview.EditCost>=0?"− "+preview.EditCost.ToString("N0"):"+ "+(-preview.EditCost).ToString("N0");
                constructionBudget.text="余额  "+preview.Balance.ToString("N0")+"     "+change+"     预计剩余  "+preview.ProjectedBalance.ToString("N0");
                constructionBudget.color=preview.AllConstructed?new Color32(242,230,194,255):new Color32(255,155,126,255);
                budgetSessionRevision=Session.Revision;budgetFinancialRevision=economy.FinancialRevision;
            }
            catch(Exception error){budgetValid=false;constructionBudget.text="无法计算建造费用";constructionBudget.color=new Color(1,.42f,.38f);Debug.LogError("建造费用预览失败："+error.Message);budgetSessionRevision=Session.Revision;budgetFinancialRevision=economy.FinancialRevision;}
        }
        void FinalizeWalkPlacement()
        {
            var economy = globalEconomy.Economy;
            // A previously queued item can finish in this transaction too.
            foreach (var id in hiddenForConstruction.ToArray())
                if (!economy.IsPending(currentIslandId, id) && objects.TryGetValue(id, out var completed))
                {
                    hiddenForConstruction.Remove(id);
                    completed.SetActive(true);
                    walkPlacementIds.Add(id);
                }
            foreach (var id in walkPlacementIds)
                if (economy.IsPending(currentIslandId, id))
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
            bool visibilityChanged = false;
            foreach(var node in Session.Document.nodes)if(objects.TryGetValue(node.id,out var root)&&root)
            {
                bool hide=!editing&&economy!=null&&economy.IsPending(currentIslandId,node.id);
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

        void Sync() => SynchronizeViewsAsync(false).GetAwaiter().GetResult();

        async Awaitable SynchronizeViewsAsync(bool initialLoad)
        {
            const double frameBudget = 0.003;
            double deadline = Time.realtimeSinceStartupAsDouble + frameBudget;
            var pendingHouses = initialLoad ? new List<HouseRoomConnectivity>() : null;
            if(!content||Session==null)return;var doc=Session.Document;Anchors=CreateAnchorResolver(doc);
            // Walk placement only appends a node or a prefab assembly. Existing views may
            // currently hold a rider, an open door or a moving rigidbody.
            var changedItem = initialLoad ? null : Session.ChangedItem;
            var editorItem = changedItem == null ? null : doc.Find(changedItem.id) as ItemNode;
            if (changedItem != null && editorItem == null && objects.Remove(changedItem.id,out var removed))
            {
                ForgetAnchors(changedItem.id);
                bool hasCuts = AffectsCuts(removed);
                var cutHouse=hasCuts ? removed.GetComponentInParent<HouseView>(true) : null;
                removed.SetActive(false);
                removed.transform.SetParent(null,true);
                Destroy(removed);
                hiddenForConstruction.Remove(changedItem.id);
                if (SelectedId == changedItem.id) SelectedId = null;
                if (changedItem.IsSeaPlatform) SyncPlatformChain(doc,changedItem.parentId);
                if (cutHouse) RefreshHouseOpenings(cutHouse);
                else if (hasCuts) RefreshNegativeSpaces();
                Refresh(); UpdateConstructionBudget();
                return;
            }
            var assembly = initialLoad ? null : Session.ChangedAssembly;
            var added = syncNewNodesOnly || editorItem != null || assembly != null ? new HashSet<string>() : null;
            if (added != null && updatedWorldItem != null) added.Add(updatedWorldItem);
            if (added == null)
                foreach(var o in objects.Values)if(o)o.transform.SetParent(content,true);
            bool cutsChanged = added == null;
            static bool AffectsCuts(GameObject obj) => obj.GetComponentInChildren<RuntimeNegativeSpace>(true) ||
                obj.GetComponentInChildren<RuntimeCutSurface>(true);
            if (assembly != null)
            {
                foreach (var node in assembly)
                {
                    if (doc.Find(node.id)!=null || !objects.Remove(node.id,out var obj)) continue;
                    ForgetAnchors(node.id);
                    hiddenForConstruction.Remove(node.id);
                    cutsChanged |= AffectsCuts(obj);
                    obj.SetActive(false);
                    Destroy(obj);
                }
            }
            else if (walkPlacementIds == null && editorItem == null)
            {
                var byId = doc.nodes.ToDictionary(node => node.id);
                foreach(var id in objects.Keys.ToArray())
                {
                    byId.TryGetValue(id, out var n);string itemId=NodeDefinitionId(n);
                    if(n==null||objects[id].GetComponent<NodeView>().AssetId!=itemId){var o=objects[id];if(o){cutsChanged = cutsChanged || AffectsCuts(o);o.SetActive(false);Destroy(o);}objects.Remove(id);ForgetAnchors(id);}
                }
            }

            var candidates = assembly != null ? assembly.Select(n=>doc.Find(n.id)).Where(n=>n!=null) :
                editorItem != null ? new BuildingNode[] { editorItem }.AsEnumerable() :
                walkPlacementIds != null && Session.PendingAppendId is string inserted ? new[] { doc.Require(inserted) }.AsEnumerable() :
                added == null ? doc.nodes.AsEnumerable() :
                doc.nodes.Where(node => !objects.ContainsKey(node.id) || added.Contains(node.id));
            var ordered=candidates.OrderBy(node=>Depth(doc,node)).ToArray();
            var islandWorld = content.GetComponentInParent<ArrivalIslandWorld>();
            void PositionNode(BuildingNode node)
            {
                var parent=doc.Find(node.parentId);
                var holder=parent==null?content:HandlerFor(parent)?.ChildParent(parent,objects[parent.id])??objects[parent.id].transform;
                // Platform poses are stored in world space. A scaled deck must not shear a rotated child.
                if (parent is ItemNode { HasEditableOutline:true })
                    holder = objects[parent.id].transform.parent;
                var t=objects[node.id].transform;
                t.SetParent(holder,false);
                if(node is SpatialNode item)
                {
                    t.SetPositionAndRotation(item.transform.position,Quaternion.Euler(0,item.transform.yaw,0));
                    t.localScale=(item is ItemNode ordinary?ordinary.dimensions:Vector3.one)*(item.transform.scale/Mathf.Max(.001f,holder.lossyScale.x));
                }
                else { t.localPosition=Vector3.zero;t.localRotation=Quaternion.identity;t.localScale=Vector3.one; }
                t.name=node.name;
            }
            foreach(var node in ordered)if(!objects.ContainsKey(node.id))
            {
                var root=new GameObject(node.name);root.transform.SetParent(content,false);var definitionId=NodeDefinitionId(node);
                var definition = FindDefinition(definitionId);
                root.AddComponent<NodeView>().Bind(node.id,definitionId,definition);
                // Register before prefab setup so a failed walk placement can remove the partial view.
                objects.Add(node.id,root);
                if (node is ItemNode item)
                {
                    var instance = Instantiate(catalog.Find(item.itemId).prefab, root.transform, false);
                    if(item.itemId=="private-pool") instance.AddComponent<CurvedPool>();
                    if (GroundedPosts.IsSupported(item.itemId))
                        root.AddComponent<GroundedPosts>().Configure(instance, item.itemId);
                    var cutters = instance.GetComponentsInChildren<RuntimeNegativeSpace>(true).Where(c => c.volume).ToArray();
                    for (int i = 0; i < Mathf.Min(cutters.Length, item.openings.Length); i++)
                    {
                        cutters[i].volume.center = item.openings[i].center;
                        cutters[i].volume.size = item.openings[i].size;
                    }
                }
                else HandlerFor(node)?.CreateView(node,root);
                BindResidentLandmark(root, definition, node);
                if (islandWorld) islandWorld.InitializeEnvironmentConsumers(root);
                added?.Add(node.id);
                walkPlacementIds?.Add(node.id);
                if(initialLoad)PositionNode(node);
                if(initialLoad && node is HouseBlockNode)
                {
                    HandlerFor(node).SyncView(node,root,doc,Anchors);
                    var block=root.GetComponentInChildren<HouseBlockView>(true);
                    block.GetComponentInParent<HouseRoomConnectivity>().ShowLoadingBlock(block);
                }
                if (initialLoad && node is HouseNode)
                {
                    var house = root.GetComponentInChildren<HouseRoomConnectivity>(true);
                    house.enabled = false;
                    pendingHouses.Add(house);
                }
                if (initialLoad && Time.realtimeSinceStartupAsDouble >= deadline)
                {
                    await Awaitable.NextFrameAsync(destroyCancellationToken);
                    deadline = Time.realtimeSinceStartupAsDouble + frameBudget;
                }
            }
            if(!initialLoad)foreach(var node in ordered)
                if(added == null || added.Contains(node.id)) PositionNode(node);
            SyncPlatformCuts(doc);
            foreach (var node in (added == null ? doc.nodes.AsEnumerable() : ordered))
            {
                if(node is ItemNode ordinary && objects.TryGetValue(node.id,out var ordinaryRoot))
                {
                    if(ordinary.itemId=="private-pool") ordinaryRoot.GetComponentInChildren<CurvedPool>(true).Apply(ordinary.platformOutline);
                    if(ordinary.itemId=="ladder") ordinaryRoot.GetComponentInChildren<WalkLadder>(true).Apply(ordinary.ladderStart,ordinary.ladderLanding);
                }
                if(initialLoad && node is HouseBlockNode)continue;
                HandlerFor(node)?.SyncView(node,objects[node.id],doc,Anchors);
                if (objects[node.id].TryGetComponent<GroundedPosts>(out var posts)) posts.Invalidate();
                if (node is ItemNode item && item.hammockEnds is { } ends)
                {
                    var root = objects[node.id];
                    if (ends.Length == 1 && root.GetComponentInChildren<HangingChair>(true) is { } chair)
                        chair.Bind(Mounts.WalkPoint(ends[0], Mounts.BuildSpace, false));
                    if (ends.Length == 2 && root.GetComponentInChildren<WalkHammock>(true) is { } hammock)
                        hammock.Bind(Mounts.WalkPoint(ends[0], hammock.transform.parent, true),
                            Mounts.WalkPoint(ends[1], hammock.transform.parent, true));
                }
                if (initialLoad && Time.realtimeSinceStartupAsDouble >= deadline)
                {
                    await Awaitable.NextFrameAsync(destroyCancellationToken);
                    deadline = Time.realtimeSinceStartupAsDouble + frameBudget;
                }
            }
            if (editorItem != null)
            {
                Physics.SyncTransforms();
                IndexAnchors(editorItem);
                negativeSpaces.RegisterPlaced(new[] { objects[editorItem.id] }, content);
                Refresh(); UpdateConstructionBudget();
                return; // PlaceAt refreshes the inspector and hierarchy after selecting the new item.
            }
            if (walkPlacementIds != null) return; // Visibility and cutters are finalized once, after the placement is committed.
            if(doc.Find(SelectedId)==null)SelectedId=null;
            bool visibilityChanged = ApplyConstructionVisibility(false);
            Physics.SyncTransforms();
            if (cutsChanged || visibilityChanged || added.Any(id => objects.TryGetValue(id, out var obj) && AffectsCuts(obj)))
                negativeSpaces.Synchronize(objects.Values,content);
            if (initialLoad)
            {
                foreach (var house in pendingHouses)
                {
                    if (Time.realtimeSinceStartupAsDouble >= deadline)
                    {
                        await Awaitable.NextFrameAsync(destroyCancellationToken);
                        deadline = Time.realtimeSinceStartupAsDouble + frameBudget;
                    }
                    if(house.gameObject.activeInHierarchy) await house.BuildInitialViewAsync();
                    house.enabled=true;
                }
            }
            if (added == null) { anchorCells.Clear(); anchorOwnership.Clear(); }
            foreach (var node in ordered) IndexAnchors(node);
            Refresh();UpdateConstructionBudget();
        }
        static void BindResidentLandmark(GameObject root, BuildingDefinition definition, BuildingNode node)
        {
            string role = node is HouseNode || (definition && definition.HasTag(WalkLandmark.Residence))
                ? WalkLandmark.Residence : definition && definition.HasTag(WalkLandmark.Destination)
                ? WalkLandmark.Destination : null;
            if (role == null) return;
            // Preserve the approach point supplied by the prefab. Child save nodes are attached later.
            var marker = root.GetComponentsInChildren<WalkLandmark>(true).FirstOrDefault(m => m.HasTag(role));
            if (!marker)
            {
                marker = root.AddComponent<WalkLandmark>();
                marker.landmarkTag = role;
            }
            if (role == WalkLandmark.Residence)
            {
                marker.householdId = node.id;
                // A prefab may put its entrance marker below the root that receives saved furniture.
                if (marker.gameObject != root && !root.TryGetComponent<ResidentTimeScope>(out _))
                    root.AddComponent<ResidentTimeScope>().schedule = ResidentTimeScope.Schedule.Residence;
            }
        }
        static int Depth(BuildingDocument doc,BuildingNode node){int depth=0;for(var p=doc.Find(node.parentId);p!=null;p=doc.Find(p.parentId))depth++;return depth;}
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
        internal void SyncPlatformCuts(BuildingDocument document)
        {
            foreach (var platform in document.nodes.OfType<ItemNode>())
                if (platform.IsSeaPlatform && objects.TryGetValue(platform.id,out var root))
                    root.GetComponentInChildren<RuntimeCutSurface>(true).SetOutline(platform.platformOutline);
            foreach (var platform in document.nodes.OfType<ItemNode>())
                if (platform.IsSeaPlatform) SyncPlatformCut(document,platform.id);
        }

        internal void SyncPlatformChain(BuildingDocument document,string id)
        {
            foreach (var platform in document.PlatformChain(id)) SyncPlatformCut(document,platform.id);
        }

        void SyncPlatformCut(BuildingDocument document,string id)
        {
            if (document.Find(id) is not ItemNode { IsSeaPlatform:true } || !objects.TryGetValue(id,out var root)) return;
            var deck = root.GetComponentInChildren<RuntimeCutSurface>(true);
            var descendants=document.PlatformDescendants(id).Where(n=>objects.ContainsKey(n.id))
                .Select(n=>objects[n.id].GetComponentInChildren<RuntimeCutSurface>(true)).ToArray();
            deck.SetChildPlatforms(descendants);
            if(root.TryGetComponent<GroundedPosts>(out var posts)) posts.SetPlatformDecks(descendants);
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
        void Update()
        {
            if(!editing||Session==null)return;if(Handlers.Any(h=>h.IsEditing))return;if(Keyboard.current?.escapeKey.wasPressedThisFrame==true && (CancelItemShapeDrag() || CancelBuildOperation())) return;
            if (movingBed) { UpdateHammockAnchor(); return; }
            if (movingChairAnchor) { UpdateChairAnchor(); return; }
            var keyboard = Keyboard.current;
            if (!dragging && !transformHandlesDragging && ladderHandle==0 && poolEdit?.Dragging!=true && keyboard != null &&
                !(EventSystem.current && EventSystem.current.currentSelectedGameObject &&
                  EventSystem.current.currentSelectedGameObject.GetComponent<InputField>() is InputField field && field.isFocused))
            {
                if (HandleHistoryShortcut(keyboard) || HandleCatalogShortcut(keyboard)) return;
                if (!placing && !inventoryPanel.activeSelf && !replacePanel.activeSelf && !hierarchyPanel.activeSelf &&
                    HandleObjectShortcut(keyboard)) return;
                int direction = (keyboard.periodKey.wasPressedThisFrame ? 1 : 0) -
                    (keyboard.commaKey.wasPressedThisFrame ? 1 : 0);
                if (!placing && direction != 0 && Session.Document.Find(SelectedId) is SpatialNode selected && !IsWallMounted(selected))
                {
                    Run(() => Session.Execute("Rotate item", doc =>
                    {
                        var pose = doc.World(selected.id);
                        ApplyPose(doc, doc.Require(selected.id), new WorldPose(pose.Position, pose.Yaw + direction * 45f, pose.Scale));
                    }));
                    return;
                }
            }
            var mouse=Mouse.current;if(mouse==null)return;
            if (placing && dragPlacement)
            {
                if (!mouse.leftButton.isPressed)
                {
                    dragPlacement = false;
                    var pointer = mouse.position.ReadValue();
                    if (PointerInWorld(pointer)) PlaceFromPointer(catalog.FindDefinition(placingId), pointer, placementParent, repeatPlacement && repeatPlacement.isOn);
                    else placing = false;
                    Refresh();
                }
                return;
            }
            if(transformHandlesDragging){if(mouse.leftButton.isPressed){transformHandlesChanged|=transformHandles.Drag(mouse.position.ReadValue(), keyboard?.shiftKey.isPressed == true, pos => AlignOnGround(pos, transformHandlesId, true));RefreshTransformPreviewFields();}if(mouse.leftButton.wasReleasedThisFrame)FinishTransformHandles();return;}
            if(dragging){if(mouse.leftButton.isPressed)PreviewDrag(mouse.position.ReadValue());if(mouse.leftButton.wasReleasedThisFrame)FinishDrag();return;}
            if(!placing && UpdateItemShape())return;
            if(!mouse.leftButton.wasPressedThisFrame||(EventSystem.current&&EventSystem.current.IsPointerOverGameObject()))return;
            var events = EventSystem.current;
            if (events && events.currentSelectedGameObject &&
                events.currentSelectedGameObject.TryGetComponent<InputField>(out var focusedInput) && focusedInput.isFocused)
                events.SetSelectedGameObject(null);
            if (!placing && (BeginObjectCenter(mouse.position.ReadValue()) || BeginHammockHandle(mouse.position.ReadValue()) || BeginChairHandle(mouse.position.ReadValue()))) return;
            if(!placing&&transformHandles&&SelectedObject&&transformHandles.Begin(mouse.position.ReadValue())){transformHandlesDragging=true;transformHandlesChanged=false;transformHandlesId=SelectedId;transformHandlesSnapshot=Session.Document.Copy();return;}
            if (placing)
            {
                PlaceFromPointer(catalog.FindDefinition(placingId), mouse.position.ReadValue(), placementParent, repeatPlacement && repeatPlacement.isOn);
                return;
            }
            var ray=sceneCamera.ScreenPointToRay(mouse.position.ReadValue());
            bool hasHit=TryPlacementHit(ray,out var hit);
            CloseInventoryPanels();
            var view=hasHit?hit.collider.GetComponentInParent<NodeView>():null;SelectedId=view?SelectableNodeId(view.Id):null;Refresh();if(SelectedId!=null&&!IsHammock(Session.Document.Find(SelectedId))&&!Handlers.Any(h=>h.IsEditing))BeginDrag(SelectedId,mouse.position.ReadValue());
        }
        void PlaceFromPointer(BuildingDefinition definition, Vector2 pointer, string parent, bool repeat)
        {
            if (TryPlacementEdge(definition, pointer, out var host, out var selectedEdge, out var range))
            {
                Run(() =>
                {
                    if (!Available(definition)) return;
                    string placedId = null;
                    Session.Execute("沿栈道边缘放置栏杆", doc =>
                    {
                        var target = doc.Require(host.id);
                        var provider = DefinitionForNode(target).edgeProvider;
                        var resolver = CreateAnchorResolver(doc);
                        var edge = provider.Edges(doc, target, resolver).First(e => e.Key == selectedEdge.Key);
                        var attachParent = target is ItemNode { HasEditableOutline:true } ? target.id :
                            string.IsNullOrEmpty(parent) ? target.parentId : parent;
                        var path = edge.Fit(definition,target.id,attachParent,range);
                        doc.nodes.Add(path);
                        provider.AfterPlacement(doc,resolver);
                        placedId = path.id;
                    });
                    placing = false;
                    CloseInventoryPanels();
                    SelectNode(placedId);
                });
                return;
            }
            if (definition && definition.id == "hanging-chair")
            {
                PlaceChair(pointer, repeat);
                return;
            }
            if (definition && definition.id == "hammock")
            {
                PickHammockEnd(pointer, repeat);
                return;
            }
            if (!TryPlacementPose(definition, pointer, ref parent, out var point, out var angle, out var reason, out _))
            {
                if (!string.IsNullOrEmpty(reason)) status.text = reason;
                return;
            }
            placingId = definition.id;
            placementParent = parent;
            Run(() =>
            {
                ContinuePlacement(point, angle, repeat);
                if (!repeat) CloseInventoryPanels();
            });
        }

        internal void PlaceDeckRailings(BuildingDocument doc, BoardwalkNode deck, BoardwalkDefinition railing)
        {
            var resolver = CreateAnchorResolver(doc);
            var provider = FindDefinition(deck.definitionId).edgeProvider;
            foreach (var edge in provider.Edges(doc,deck,resolver))
                foreach (var range in edge.Ranges)
                    doc.nodes.Add(edge.Fit(railing,deck.id,deck.parentId,range));
            provider.AfterPlacement(doc,resolver);
        }

        static float FacingPlayer(Transform actor, Vector3 target)
        {
            if (!actor) return 0f;
            var direction = Vector3.ProjectOnPlane(actor.position - target, Vector3.up);
            if (direction.sqrMagnitude < .0001f) direction = -actor.forward;
            return Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
        }

        bool TryPlacementPose(BuildingDefinition definition, Vector2 pointer, ref string parent,
            out Vector3 point, out float angle, out string reason, out bool hasSurface) =>
            TryPlacementPose(definition,sceneCamera.ScreenPointToRay(pointer),ref parent,out point,out angle,out reason,out hasSurface,null);

        bool TryPlacementPose(BuildingDefinition definition, Ray ray, ref string parent,
            out Vector3 point, out float angle, out string reason, out bool hasSurface, Transform actor)
        {
            bool hasHit = TryPlacementHit(ray, out var hit, actor);
            bool useSurfaceParent = actor || string.IsNullOrEmpty(parent);
            if (useSurfaceParent) parent = Layout.ParentForSurface(hasHit ? hit.collider.transform : null, hit);
            hasSurface = hasHit;
            angle = 0;
            point = default;
            reason = null;
            bool deckOnWater = definition is BoardwalkDefinition { curveKind: BezierPathKind.Ribbon, heightMode: PathHeightMode.FixedHeight };
            if ((deckOnWater || definition.HasTag("water-surface") || GroundedPosts.IsSupported(definition.id)) && WalkWater.TryPlacementPoint(ray, 2000, out var water, out var distance, out var waterSurface)
                && (!hasHit || distance < hit.distance))
            {
                hasSurface = true;
                point = water;
                angle = FacingPlayer(actor, point);
                if (useSurfaceParent) parent = Layout.ParentForSurface(waterSurface, default);
            }
            else
            {
                if (!hasHit) { reason = "请选择可放置的地面、平台或水面。"; return false; }
                point = hit.point;
                angle = FacingPlayer(actor, point);
                if (string.IsNullOrEmpty(parent) && definition.HasTag("wall-mounted"))
                    parent = HouseWallPlacement.FloorAtWall(Session.Document, hit) ?? parent;
                foreach (var handler in Handlers)
                    if (!handler.TryResolvePlacement(definition, parent, hit, ref point, ref angle, out reason))
                    {
                        return false;
                    }
            }
            point.y = Mathf.Max(0, point.y);
            if (definition is WaterSlideDefinition slide)
                point -= Quaternion.Euler(0,angle,0) * slide.basePrefab.NewSlideStairFoot();
            return true;
        }

        RaycastHit[] placementHits = new RaycastHit[32];
        bool TryPlacementHit(Ray ray, out RaycastHit hit, Transform exclude = null)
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
                if (exclude && collider.transform.IsChildOf(exclude)) continue;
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
        bool ConstrainManipulation(BuildingNode node,Transform target){foreach(var handler in Handlers)if(!handler.ConstrainManipulation(node,target))return false;return true;}
        void FinishTransformHandles(){var result=transformHandles.Result;bool rotated=transformHandles.IsRotating;transformHandles.End();transformHandlesDragging=false;var id=transformHandlesId;transformHandlesId=null;if(!transformHandlesChanged){Sync();return;}var root=SelectedObject;var position=root.position;var angle=root.eulerAngles.y;var factor=rotated?Session.Document.World(id).Scale:root.localScale.x;try{Session.Execute("调整物品",doc=>{var node=doc.Require(id);if(node is ItemNode fixture && (IsWallMounted(node)||fixture.itemId=="private-pool")){fixture.dimensions=Vector3.Scale(fixture.dimensions,result.scaleFactor);ApplyPose(doc,node,new WorldPose(position,angle,fixture.transform.scale));if(fixture.itemId=="private-pool")RefitEdgeAttachments(doc,new HashSet<string>{id});}else if(node is GroupNode)doc.TransformGroup(id,position,angle,factor);else ApplyPose(doc,node,new WorldPose(position,angle,factor));});}catch(Exception error){Session.Load(transformHandlesSnapshot);status.text=error.Message;}transformHandlesSnapshot=null;Refresh();}
        CurveScreenHandles.HeightDrag objectHeight;
        bool raisingObject;
        bool TryGetHouseCenter(out Vector3 point)
        {
            point=default;
            if(!editing || placing || Session?.Document.Find(SelectedId) is not HouseNode ||
                !SelectedObject || Handlers.Any(handler=>handler.IsEditing))return false;
            point=SelectedObject.position;
            return true;
        }
        bool BeginObjectCenter(Vector2 pointer)
        {
            bool house=TryGetHouseCenter(out var point);
            if(!house)
            {
                var chair=SelectedChair();
                if(!chair && !groupHandle)return false;
                point=chair?chair.Seat:groupHandle.transform.position+Vector3.up*.2f;
            }
            bool raise=objectHeight.Begin(sceneCamera,point,pointer);
            if(!raise && (!house || CurveScreenHandles.Distance(sceneCamera,point,pointer)>13f))return false;
            BeginDrag(SelectedId,pointer,raise);
            return dragging;
        }
        void BeginDrag(string id,Vector2 pointer,bool raise=false){raisingObject=raise;if(!objects.TryGetValue(id,out var root))return;dragId=id;dragStart=Session.Document.Find(id) is GroupNode?Session.Document.Center(id):root.transform.position;StartDragPlane(pointer);}
        void StartDragPlane(Vector2 pointer){var node=Session.Document.Find(dragId);dragPlane = node is ItemNode chair && chair.itemId == "hanging-chair"
                ? new Plane(sceneCamera.transform.forward, objects[dragId].GetComponentInChildren<HangingChair>().Seat)
                : new Plane(Vector3.up,dragStart);if(IsWallMounted(node)){bool found=false;foreach(var handler in Handlers)if(handler.TryGetDragPlane(node,objects[dragId].transform,out dragPlane)){found=true;break;}if(!found){dragId=null;status.text="请先将门窗放到墙面上。";return;}}var ray=sceneCamera.ScreenPointToRay(pointer);if(!dragPlane.Raycast(ray,out float d) && !raisingObject){dragId=null;return;}dragPointerStart=pointer;snapDragReady=false;dragPreviewStarted=false;dragHit=ray.GetPoint(d);dragPreview=dragStart;dragMoved=false;dragging=true;}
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
                PrepareObjectDrag();
                dragPreviewStarted = true;
            }
            var delta = ray.GetPoint(d) - dragHit;
            Vector3 position;
            if (Session.Document.Find(dragId) is ItemNode chair && chair.itemId == "hanging-chair")
            {
                position = dragStart;
                var hanging = objects[dragId].GetComponentInChildren<HangingChair>();
                position.y = Mathf.Min(raisingObject?objectHeight.Position(dragStart,pointer).y:dragStart.y + Vector3.Dot(delta, sceneCamera.transform.up), hanging.MaximumHeight);
            }
            else position = raisingObject?objectHeight.Position(dragStart,pointer):AlignOnGround(dragStart + delta, dragId, true);
            if ((position - dragPreview).sqrMagnitude < .00000001f) return;
            var node = Session.Document.Require(dragId);
            if (node is GroupNode)
            {
                foreach (var member in draggedMembers)
                    member.root.position = member.start + position - dragStart;
                if (groupHandle) groupHandle.transform.position = position;
            }
            else
            {
                var root = objects[dragId].transform;
                var previous = root.position;
                root.position = position;
                if (!ConstrainManipulation(node, root)) { root.position = previous; return; }
                position = root.position;
            }
            dragPreview = position;
            dragMoved = (position - dragStart).sqrMagnitude > .0001f;
            if (dragPathDocument != null)
            {
                foreach (var moved in movedPaths)
                    moved.node.transform.position = moved.start + position - dragStart;
                foreach (var path in affectedPaths)
                    dragPathViews[path.id].PreviewMove(path, dragPathResolver);
            }
            RefreshTransformPreviewFields();
        }

        readonly List<(Transform root, Vector3 start)> draggedMembers = new();
        readonly List<(BoardwalkNode node, Vector3 start)> movedPaths = new();
        readonly List<BoardwalkNode> affectedPaths = new();
        BuildingDocument dragPathDocument;
        PathAnchorResolver dragPathResolver;
        readonly List<HouseRoomConnectivity> movingHouses = new();
        readonly Dictionary<string, BoardwalkViewCurrent> dragPathViews = new();
        void ReleaseDragGeometry()
        {
            foreach (var house in movingHouses)
                if (house) house.RigidMovePreview = false;
            movingHouses.Clear();
            foreach (var path in dragPathViews.Values)
                if (path) path.EndMovePreview();
            dragPathViews.Clear();
        }

        void PrepareObjectDrag()
        {
            var doc = Session.Document;
            draggedMembers.Clear();
            affectedPaths.Clear();
            movedPaths.Clear();
            dragPathDocument = null;
            dragPathResolver = null;
            var moving = doc.Require(dragId);
            if (moving is HouseNode || moving is GroupNode)
            {
                objects[dragId].GetComponentsInChildren(true, movingHouses);
                foreach (var house in movingHouses) house.RigidMovePreview = true;
            }
            if (moving is GroupNode)
                foreach (var member in doc.ItemsIn(dragId).OrderBy(n => Depth(doc,n)))
                    draggedMembers.Add((objects[member.id].transform, objects[member.id].transform.position));

            var paths = doc.nodes.OfType<BoardwalkNode>().ToArray();
            if (paths.Length == 0) return;
            var moved = new HashSet<string>(doc.nodes.Where(n => n.id == dragId || doc.IsInside(n.id,dragId)).Select(n => n.id));
            var dependencies = new HashSet<string>(moved);
            var rebuild = new HashSet<string>();
            bool added;
            do
            {
                added = false;
                foreach (var path in paths)
                    if (path.points.Any(p => p.target != null && (moved.Contains(path.id) || dependencies.Contains(p.target.targetId))))
                    {
                        rebuild.Add(path.id);
                        added |= dependencies.Add(path.id);
                    }
            } while (added);
            if (rebuild.Count == 0) return;
            dragPathDocument = doc.Copy();
            // Socket transforms move with the house. Resolve their identities once per gesture.
            var sockets = new Dictionary<(string, string), Transform>();
            dragPathResolver = new PathAnchorResolver(dragPathDocument, (id, socket) =>
            {
                if (!sockets.TryGetValue((id, socket), out var match))
                    sockets[(id, socket)] = match = FindSocket(id, socket);
                return match;
            }, FindDefinition);
            foreach (var path in dragPathDocument.nodes.OfType<BoardwalkNode>())
            {
                if (moved.Contains(path.id)) movedPaths.Add((path,path.transform.position));
                if (rebuild.Contains(path.id)) affectedPaths.Add(path);
            }
            foreach (var path in affectedPaths)
                dragPathViews.Add(path.id, objects[path.id].GetComponentInChildren<BoardwalkViewCurrent>(true));
        }
        void FinishDrag(){ReleaseDragGeometry();var id=dragId;var position=dragPreview;bool moved=dragMoved;dragging=false;dragId=null;if(!moved){if(dragPreviewStarted)Sync();return;}try{Session.Execute("移动物品",doc=>{if(doc.Find(id) is GroupNode)doc.TransformGroup(id,position,0,1);else{var pose=doc.World(id);ApplyPose(doc,doc.Find(id),new WorldPose(position,pose.Yaw,pose.Scale));}});status.text="已移动，请保存布局。";}catch(Exception e){Sync();status.text=e.Message;}}
        void CancelDrag(){if(!dragging)return;ReleaseDragGeometry();dragging=false;dragId=null;if(dragPreviewStarted&&Session!=null&&content)Sync();}
        public void CommitProperty(InputField field, string text)
        {
            var node = Session?.Document.Find(SelectedId);
            if (node == null || !editing) return;
            string id = node.id;
            if (field == nameField)
            {
                string name = text.Trim();
                if (name == node.name) return;
                if (name.Length == 0) { nameField.SetTextWithoutNotify(node.name); return; }
                Run(() => Session.Execute("重命名", doc => doc.Require(id).name = name));
                return;
            }
            var spatial = node as SpatialNode;
            if (spatial == null && !(node is GroupNode)) return;
            var position = spatial != null ? spatial.transform.position : Session.Document.Center(id);
            float angle = spatial?.transform.yaw ?? 0f;
            float factor = spatial?.transform.scale ?? 1f;
            float original = field == x ? position.x : field == y ? position.y : field == z ? position.z :
                field == yaw ? angle : factor;
            if (text == original.ToString("0.##", CultureInfo.InvariantCulture)) return;
            if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ||
                !float.IsFinite(value) || (field == scale && value <= 0))
            {
                field.SetTextWithoutNotify(original.ToString("0.##", CultureInfo.InvariantCulture));
                status.text = field == scale ? "缩放需要大于零。" : "请输入有效数字。";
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
                Session.Execute("编辑变换", doc =>
                {
                    if (node is GroupNode) doc.TransformGroup(id, position, angle, factor);
                    else ApplyPose(doc, doc.Require(id), new WorldPose(position, angle, factor));
                });
            }
            catch (Exception error)
            {
                field.SetTextWithoutNotify(original.ToString("0.##", CultureInfo.InvariantCulture));
                status.text = error.Message;
            }
        }
        void Duplicate(){if(SelectedId!=null){SelectedId=Session.Duplicate(SelectedId);status.text="已复制，请保存布局。";}}
        void Delete()
        {
            if (SelectedId == null) return;
            var boardwalk = GetComponent<BoardwalkBuildingHandler>()?.boardwalkEditor;
            var endpoint = boardwalk && Session.Document.Find(SelectedId) is HouseNode
                ? boardwalk.LinkedEndpoint(SelectedId) : default;
            Layout.Remove(SelectedId);
            SelectedId = null;
            if (endpoint.path != null) boardwalk.SelectEndpoint(endpoint.path, endpoint.point);
            status.text = endpoint.path != null ? "已删除水屋，可从原端点继续建造。" : "已删除，请保存布局。";
        }
        void Group(){if(SelectedId!=null)SelectedId=Session.Group(SelectedId);}
        void Ungroup(){if(SelectedId!=null){Session.Ungroup(SelectedId);SelectedId=null;}}
        public string ReplaceNode(string nodeId,string definitionId)
        {
            var old=Session.Document.Require(nodeId);
            var source=FindDefinition(NodeDefinitionId(old));var target=FindDefinition(definitionId);
            if(!ReplacementsFor(source).Contains(target))throw new InvalidOperationException("只能替换为同类型、可新建的物品。");
            var parent=old.parentId;var pose=Session.Document.World(nodeId);string createdId=null;
            var removals=HandlerFor(old)?.ReplacementRemovals(old,target).Distinct().ToArray()??Array.Empty<string>();
            Session.Transaction("Replace item",()=>
            {
                foreach(var id in removals)Layout.Remove(id);
                Layout.Remove(nodeId);
                if(target is BuildingItemDefinition item){createdId=Session.Add(item.id,item.displayName,parent,pose.Position);Layout.RecordOpenings(createdId,item);}
                else createdId=HandlerFor(target.id).Create(Session,target.id,parent,pose.Position);
                Session.SetPose(createdId,pose);
                if(old is ItemNode oldItem&&target is BuildingItemDefinition)Session.Execute("Preserve item dimensions",d=>((ItemNode)d.Find(createdId)).dimensions=oldItem.dimensions);
                HandlerFor(old)?.PreserveReplacementState(Session,old,target,createdId);
            });
            return createdId;
        }
        void Replace(string definitionId)
        {
            SelectedId=ReplaceNode(SelectedId,definitionId);CloseInventoryPanels();status.text="已替换，请保存布局。";
        }
        public void BeginHierarchyDrag(string id){if(Session?.Document.Find(id)!=null)status.text="拖到普通层级或根目录。";}
        public void EndHierarchyDrag(){}
        public void MoveHierarchyNode(string id,string parent)=>Run(()=>{var source=Session.Document.Require(id);var target=Session.Document.Find(parent);var policy=HandlerFor(target);if(policy!=null&&!policy.AcceptsChild(target,source))throw new InvalidOperationException("此层级不允许添加该类型的子节点。");if((source.parentId??"")== (parent??""))return;Session.Execute("调整归属",doc=>doc.Reparent(id,parent));SelectedId=id;status.text="已调整归属，请保存布局。";});
        readonly Dictionary<string,Button> hierarchyRows = new();
        BuildingSession hierarchySession;
        int hierarchyRevision = -1;
        string hierarchySelection;
        bool hierarchySpecial;
        void RefreshHierarchy()
        {
            if (!hierarchyPanel.activeSelf || Session == null) return;
            bool special = Handlers.Any(h => h.IsEditing);
            bool same = hierarchySession == Session && !special && !hierarchySpecial;
            if (!(same && hierarchyRevision == Session.Revision))
            {
                var item = Session.ChangedItem;
                if (same && hierarchyRevision + 1 == Session.Revision && item != null && string.IsNullOrEmpty(item.parentId))
                {
                    if (Session.Document.Find(item.id) == null)
                    {
                        if (hierarchyRows.Remove(item.id, out var oldRow))
                        {
                            oldRow.gameObject.SetActive(false);
                            Destroy(oldRow.gameObject);
                        }
                    }
                    else
                    {
                        AddRow(item.id,item.name,1,true);
                        var nodes = Session.Document.nodes;
                        if (nodes[nodes.Count - 1].id != item.id)
                        {
                            var siblings = Session.Document.Children("").ToList();
                            for (int i=siblings.FindIndex(n=>n.id==item.id)+1;i<siblings.Count;i++)
                                if (hierarchyRows.TryGetValue(siblings[i].id,out var next))
                                {
                                    hierarchyRows[item.id].transform.SetSiblingIndex(next.transform.GetSiblingIndex());
                                    break;
                                }
                        }
                    }
                }
                else
                {
                    hierarchyRows.Clear();
                    foreach(Transform child in hierarchyContent)if(child!=rowTemplate.transform){child.gameObject.SetActive(false);Destroy(child.gameObject);}AddRow("","⌂ 根目录",0,false);AddChildren("",1);
                }
                hierarchySession=Session; hierarchyRevision=Session.Revision; hierarchySpecial=special;
            }
            if (hierarchySelection != SelectedId)
            {
                PaintHierarchySelection(hierarchySelection,false);
                PaintHierarchySelection(SelectedId,true);
                hierarchySelection=SelectedId;
            }
        }
        void PaintHierarchySelection(string id,bool selected)
        {
            if (id==null || !hierarchyRows.TryGetValue(id,out var row)) return;
            var colors=row.colors;
            colors.normalColor=selected?new Color(1,.86f,.61f):Color.white;
            row.colors=colors;
            row.GetComponentInChildren<Text>().color=selected?new Color(.05f,.23f,.25f):Color.white;
        }
        void AddChildren(string parent,int depth){foreach(var node in Session.Document.Children(parent)){if(SelectableNodeId(node.id)!=node.id)continue;AddRow(node.id,(IsContainer(node)?"▸ ":"• ")+node.name,depth,true);if(IsContainer(node))AddChildren(node.id,depth+1);}}
        void AddRow(string id,string label,int depth,bool selectable)
        {
            var row=Instantiate(rowTemplate,hierarchyContent);row.gameObject.SetActive(true);var text=row.GetComponentInChildren<Text>();text.text=label;
            bool selected=selectable&&id==SelectedId;var colors=row.colors;colors.normalColor=selected?new Color(1,.86f,.61f):Color.white;colors.selectedColor=colors.normalColor;row.colors=colors;text.color=selected?new Color(.05f,.23f,.25f):Color.white;
            hierarchyRows[id]=row;row.GetComponent<IslandHierarchyRow>().Bind(this,id,depth);if(selectable)row.onClick.AddListener(()=>{SelectedId=id;Refresh();});
        }
        readonly List<GameObject> inventoryOptions=new List<GameObject>();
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
            foreach(var option in inventoryOptions){option.SetActive(false);Destroy(option);}inventoryOptions.Clear();
            foreach(var definition in inventorySource.Where(definition => Available(definition) && !(definition is HouseBlockDefinition) && inventoryFilter(definition) &&
                (definition.displayName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 || definition.id.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)))
            {
                var card=Instantiate(catalogCardPrefab ? catalogCardPrefab : itemChoicePrefab,inventoryOptionTemplate.transform.parent);
                card.name="Create "+definition.id;
                if (catalogAllowsDrop)
                    card.GetComponent<CatalogCardDrag>().Bind(definition, PickUpCatalogItem, inventoryScroll);
                var selected=definition;card.Bind(definition,()=>inventoryChoose(selected));card.gameObject.SetActive(true);
                inventoryOptions.Add(card.gameObject);
            }
            if(inventoryScroll)inventoryScroll.verticalNormalizedPosition=1;
        }

        void ShowInventoryCategory(string tag)
        {
            if (!CanOpenInventory(Session?.Document.Find(SelectedId))) return;
            if (inventoryPanel.activeSelf && scopedInventoryId != null && scopedInventoryId == SelectedId)
            {
                inventoryCategory = tag;
                PopulateInventory();
                categorySidebar.Present(scopedCategories, inventoryCategory);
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
            if (scopedInventoryId != null && scopedInventoryId != SelectedId) CloseInventoryPanels();
            if(!CanOpenInventory(Session?.Document.Find(SelectedId))){inventoryPanel.SetActive(false);replacePanel.SetActive(false);}
            if(!panel||!editing)return;var node=Session?.Document.Find(SelectedId);ordinaryProperties.Present(this);foreach(var handler in Handlers){BuildingNode context=null;for(var ancestor=node;ancestor!=null;ancestor=Session.Document.Find(ancestor.parentId))if(handler.Supports(ancestor)){context=ancestor;break;}handler.UpdateUI(node,context);handler.RefreshContext(node,context);handler.RefreshSelection(node);}if(propertiesPanel!=ordinaryProperties.gameObject)ordinaryProperties.gameObject.SetActive(false);propertiesPanel.SetActive(!placing&&node!=null&&(HandlerFor(node)?.ShowProperties(node)??true)&&!Handlers.Any(h=>h.IsEditing));bool scopedCatalogOpen = inventoryPanel.activeSelf && scopedInventoryId != null;categoriesPanel.SetActive(!placing && inventoryPanel.activeSelf && (node==null || scopedCatalogOpen));categorySidebar.Present(scopedCatalogOpen ? scopedCategories : null, inventoryCategory);bool docked = propertiesPanel == ordinaryProperties.gameObject && ordinaryProperties.HasActionDock;
            selectionActions.SetActive(!docked&&!placing&&node!=null&&!scopedCatalogOpen&&!Handlers.Any(h=>h.IsEditing));
            if(node==null){replacePanel.SetActive(false);hierarchyPanel.SetActive(false);}bool canAdd=CanAddChildren(node);replaceToggle.gameObject.SetActive(CanOpenInventory(node));replaceToggle.interactable=node is ItemNode||canAdd;replaceToggle.GetComponentInChildren<Text>().text=canAdd?"添加":"替换";selection.text=node==null?"未选择物品":node.name;foreach(var handler in Handlers){for(var ancestor=Session.Document.Find(node?.parentId);ancestor!=null;ancestor=Session.Document.Find(ancestor.parentId))if(handler.Supports(ancestor)){handler.RefreshChildSelection(node,ancestor);break;}handler.RefreshActions(node);}
            if(selectionIcon){var definition=SelectedItemDefinition;selectionIcon.sprite=definition?definition.icon:HandlerFor(node)?.Icon;selectionIcon.enabled=selectionIcon.sprite;}
            RefreshToolControls(node);
            if (docked && node != null) ordinaryProperties.ShowActions(replaceToggle.gameObject.activeSelf && replaceToggle.interactable,
                canAdd, placeSame && placeSame.gameObject.activeSelf, DefinitionForNode(node), node is GroupNode);
            RefreshHierarchy();foreach(var button in new[]{duplicate,delete,group})button.interactable=node!=null;ungroup.interactable=node is GroupNode;
            if(node==null){ClearGroupHandle();if(transformHandles)transformHandles.Refresh(sceneCamera,null);return;}
            var item=node as SpatialNode;var position=item!=null?item.transform.position:Session.Document.Center(node.id);
            if(node is GroupNode&&Session.Document.ItemsIn(node.id).Any())ShowGroupHandle(node.id,position);else ClearGroupHandle();if(transformHandles){bool wall=IsWallMounted(node);bool pool=node is ItemNode { itemId: "private-pool" };transformHandles.Refresh(sceneCamera,!placing&&!(pool&&ordinaryProperties.PoolDetailsOpen)&&node is SpatialNode&&!IsChair(node)&&!IsHammock(node)&&(HandlerFor(node)?.ShowTransformHandles(node)??true)&&!Handlers.Any(h=>h.IsEditing)?SelectedObject:null,wall?HandleScaleMode.Wall:pool?HandleScaleMode.Footprint:HandleScaleMode.Uniform,false,null,wall?(Func<Transform,bool>)(target=>ConstrainManipulation(node,target)):null,enableRotation:!wall);}
            nameField.SetTextWithoutNotify(node.name);x.SetTextWithoutNotify(position.x.ToString("0.##",CultureInfo.InvariantCulture));y.SetTextWithoutNotify(position.y.ToString("0.##",CultureInfo.InvariantCulture));z.SetTextWithoutNotify(position.z.ToString("0.##",CultureInfo.InvariantCulture));yaw.SetTextWithoutNotify((item!=null?item.transform.yaw:0).ToString("0.##",CultureInfo.InvariantCulture));scale.SetTextWithoutNotify((item!=null?item.transform.scale:1).ToString("0.##",CultureInfo.InvariantCulture));scale.interactable=HandlerFor(node)?.AllowScale(node)??true;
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
    }
}
