using UnityEngine.Events;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using PearlTide.Model.Buildings;
using PearlTide.Model;
using UnityEngine;
using PearlTide.Presentation.BuildingGeometry;
using UnityEngine.InputSystem;
using UnityEngine.UI;
namespace PearlTide.Presentation
{
    public sealed class HouseEditorUI : SpecialEditorUIView
    {
        RoomDockController _dockFeature;
        internal RoomDockController DockFeature => _dockFeature ??= new RoomDockController(this);
        RoomMaterialsController _materialsFeature;
        internal RoomMaterialsController MaterialsFeature => _materialsFeature ??= new RoomMaterialsController(this);
        RoomPlatformOutlineController _platformOutlineFeature;
        internal RoomPlatformOutlineController PlatformOutlineFeature => _platformOutlineFeature ??= new RoomPlatformOutlineController(this);
        RoomScopeFinishesController _scopeFinishesFeature;
        internal RoomScopeFinishesController ScopeFinishesFeature => _scopeFinishesFeature ??= new RoomScopeFinishesController(this);
        [Header("Selection colors")]
        [SerializeField] internal Color ink = new Color32(38,65,62,255), paper = new Color32(250,243,222,255);
        [SerializeField] internal Color selectedFill = new Color32(244,204,134,255), idleFill = new Color32(36,85,81,255);
        public GameObject floorBar;
        [SerializeField] internal GameObject floorActions;
        [SerializeField] internal Button houseHierarchy, floorHierarchy, furnishFloor;
        internal void ShowFloorActions(bool selected) => floorActions.SetActive(selected && !BuildingMode);
        public Text houseLabel,currentFloorLabel;
        public Button selectHouse,nextFloor;
        public Button toggleObstructingWalls;
        public Button enterBuildingMode,exitBuildingMode,addStructure,adjustTab,replaceTab,selectStructure;
        public Button stackFloor;
        [SerializeField] Button turnOrientation;
        Button ceilingShape;
        internal Button deleteOutlineNode, editPlatformOutline, deleteStructure, structureIndex, extendPlatform;

        RectTransform sceneMenu;
        Button sceneTurn, sceneBuild, sceneDelete;
        string menuTarget;
        IslandOrbitCamera orbitCamera;

        internal bool treeOpen, measurementsOpen;
        string measurementsId;
        // The fixture cache lives only for this edit session. Follow the same undo edges as
        // the geometry so a later resize still restores fixtures against their original wall.
        readonly Dictionary<(int before, int after), (string block, int degrees)> orientationEdits = new();
        readonly Dictionary<(int before, int after), (string from, string to)> selectionChanges = new();
        int previousFixtureState;
        void ObserveFixtureState()
        {
            int state = owner.Session.StateId;
            CloseSceneMenu();
            if (orientationEdits.TryGetValue((previousFixtureState, state), out var turn))
                fixtureCache.Reframe(turn.block, turn.degrees);
            if (selectionChanges.TryGetValue((previousFixtureState,state),out var selection) &&
                selectedStructureId == selection.from)
            {
                SelectNewStructure(selection.to);
                RefreshBuildingMode();
            }
            previousFixtureState = state;
        }
        void ToggleCeilingShape()
        {
            if(owner.Session.Document.Find(selectedStructureId) is not HouseBlockNode block ||
                owner.FindDefinition(block.definitionId) is not HouseBlockDefinition def || !def.SupportsCeilingShape)return;
            bool follow=!def.FollowsRoof(block);
            owner.Session.Execute(GameText.Get("HouseEditorUI.ToggleCeilingShape"),doc=>((HouseBlockNode)doc.Require(block.id)).followRoofCeiling=follow);
            RefreshBuildingMode();
        }

        void TurnOrientation()
        {
            if (!BuildingMode || activeTab != ActionTab.Edit ||
                owner.Session.Document.Find(selectedStructureId) is not HouseBlockNode block) return;
            var definition = owner.FindDefinition(block.definitionId) as HouseBlockDefinition;
            if (!definition) return;
            var size = block.dimensions;
            float x = definition.depth * size.z / definition.width;
            float z = definition.width * size.x / definition.depth;
            if (x < .1f || x > 10 || z < .1f || z > 10)
            {
                owner.status.text = GameText.Get("HouseEditorUI.TurnOrientation");
                return;
            }
            int before = owner.Session.StateId;
            owner.Session.Execute(GameText.Get("HouseEditorUI.TurnOrientation.2"), doc =>
            {
                var next = (HouseBlockNode)doc.Require(block.id);
                next.dimensions = new Vector3(x, size.y, z);
                    if(next.footprint!=null)next.footprint=next.footprint.Select(p=>new Vector2(-p.y,p.x)).ToArray();
                next.transform.yaw = Mathf.Repeat(block.transform.yaw + 90f, 360f);
            });
            int after = owner.Session.StateId;
            orientationEdits[(before, after)] = (block.id, 90);
            orientationEdits[(after, before)] = (block.id, -90);
            fixtureCache.Reframe(block.id, 90);
            houseHandler.RefreshFloorCuts(houseId, block.floorIndex);
            owner.status.text = GameText.Get("HouseEditorUI.TurnOrientation.3");
            RefreshBuildingMode();
        }
        [SerializeField] internal Toggle gridSnap;
        [SerializeField] Button highlightModeButton;
        [SerializeField, Min(.01f)] float gridStep = .5f;
        public GameObject houseTools;
        public GameObject structurePanel;
        public Text structureTitle,structureRowTemplate;
        public Transform structureContent;
        public GameObject replacementPanel;
        public Transform replacementContent;
        public Text replacementTitle, replacementRowTemplate;
        public GameObject replaceSection;
        public HouseAdjustmentPanel generalAdjustment, blockAdjustmentPrefab;
        HouseAdjustmentPanel customAdjustment,customAdjustmentPrefab;
        string customAdjustmentId;
        public GameObject additionPanel;
        public Transform additionContent;
        public Text additionTitle,additionRowTemplate;
        internal IslandBuildingEditor owner;
        internal HouseBuildingHandler houseHandler;
        HouseFloorNavigation navigation;
        internal string houseId, selectedStructureId;
        internal readonly HouseFixtureEditCache fixtureCache=new HouseFixtureEditCache();
        string cacheBlockId;
        bool hierarchyWasVisible,defaultToolsWereVisible;
        bool refreshRequested,refreshing;
        IEnumerator<int> entrySteps;
        bool structureViewActive;
        string pendingDefinition;
        HouseBlockNode lastFinishSource;
        void RememberFinishes()
        {
            if(owner && owner.Session?.Document.Find(selectedStructureId) is HouseBlockNode previous)
                lastFinishSource=(HouseBlockNode)previous.Copy();
        }
        internal enum ActionTab { Edit, Replace, Add, Materials }
        internal ActionTab activeTab = ActionTab.Edit;
        InputField[] editFields;
        bool eaveMode,handleDragging,handleChanged,eaveDragging; int eaveSide; float eaveStart,eavePreview,eaveUnit,axialPixelScale;
        Vector2 eaveScreenStart; Vector3 eaveHit,eaveAxis; Plane eavePlane; Transform handleTarget; Vector3 handleStartScale;
        public bool BuildingMode => houseId!=null;
        enum HighlightMode { Selected, Unselected, Off }
        HighlightMode highlightMode;

        IEnumerable<BuildingNode> EditableStructures() =>
            owner.Session.Document.Children(houseId).Where(node => node is HouseBlockNode || node is ItemNode)
                .SelectMany(PlatformFamily);

        IEnumerable<BuildingNode> PlatformFamily(BuildingNode node)
        {
            yield return node;
            if (node?.HasPart<PlatformPart>() != true) yield break;
            foreach (var child in owner.Session.Document.Children(node.id).OfType<ItemNode>().Where(p=>p.Has<PlatformPart>()))
                foreach (var entry in PlatformFamily(child)) yield return entry;
        }

        bool IsHousePlatform(BuildingNode node)
        {
            while (node?.HasPart<PlatformPart>() == true)
            {
                if (node.parentId == houseId) return true;
                node = owner.Session.Document.Find(node.parentId);
            }
            return false;
        }

        internal IEnumerable<Transform> HighlightedStructures()
        {
            if (!BuildingMode || entrySteps != null || activeTab == ActionTab.Materials || highlightMode == HighlightMode.Off) yield break;
            if (highlightMode == HighlightMode.Selected)
            {
                if (selectedStructureId != null && owner.TryGetNodeObject(selectedStructureId, out var selected))
                    yield return selected.transform;
                yield break;
            }
            foreach (var node in EditableStructures())
                if (node.id != selectedStructureId && owner.TryGetNodeObject(node.id, out var root))
                    yield return root.transform;
        }

        void CycleHighlight()
        {
            highlightMode = highlightMode switch
            {
                HighlightMode.Selected => HighlightMode.Unselected,
                HighlightMode.Unselected => HighlightMode.Off,
                _ => HighlightMode.Selected
            };
            highlightModeButton.GetComponentInChildren<Text>().text = highlightMode switch
            {
                HighlightMode.Selected => GameText.Get("ui.highlight"),
                HighlightMode.Unselected => GameText.Get("HouseEditorUI.CycleHighlight"),
                _ => GameText.Get("HouseEditorUI.CycleHighlight.2")
            };
        }
        internal bool IsEditingStructure(string id)=>houseId==id;
        public bool HasActivePreview=>handleDragging||eaveDragging||roomOutlineTool?.Dragging==true||outlineTool?.Dragging==true;
        public override void Bind(IslandBuildingEditor owner,SpecialBuildingHandler handler)
        {
            this.owner=owner;houseHandler=(HouseBuildingHandler)handler;navigation=houseHandler.houseNavigation;
            owner.RegisterRightPanel(floorBar,BuildingPanelRow.Navigation);
            owner.RegisterRightPanel(floorActions,BuildingPanelRow.Actions);
            // The tree, inspector and room catalogue share one left-hand surface.
            DockFeature.BindHouseDock();
            navigation.bar=floorBar;navigation.houseLabel=houseLabel;navigation.currentFloorLabel=currentFloorLabel;
            navigation.selectHouse=selectHouse;navigation.nextFloor=nextFloor;navigation.toggleObstructingWalls=toggleObstructingWalls;navigation.BindUI();
            structurePanel.SetActive(false);structureRowTemplate.gameObject.SetActive(false);replacementPanel.SetActive(false);replacementRowTemplate.gameObject.SetActive(false);additionPanel.SetActive(false);additionRowTemplate.gameObject.SetActive(false);
            enterBuildingMode.onClick.AddListener(BeginBuildingMode);
            houseHierarchy.onClick.AddListener(owner.hierarchyToggle.onClick.Invoke);
            floorHierarchy.onClick.AddListener(owner.hierarchyToggle.onClick.Invoke);
            furnishFloor.onClick.AddListener(owner.replaceToggle.onClick.Invoke);
            exitBuildingMode.onClick.AddListener(()=>{treeOpen=false;RefreshBuildingMode();});
            IslandBuildingEditor.Caption(exitBuildingMode,GameText.Get("HouseEditorUI.Bind"));
            adjustTab.onClick.AddListener(()=>{measurementsOpen=activeTab!=ActionTab.Edit || !measurementsOpen;activeTab=ActionTab.Edit;RefreshBuildingMode();});
            replaceTab.onClick.AddListener(()=>{activeTab=activeTab==ActionTab.Replace ? ActionTab.Edit : ActionTab.Replace;RefreshBuildingMode();});
            generalAdjustment.Bind(this);
            if (gridSnap)
            {
                gridSnap.onValueChanged.AddListener(_=>UpdateSnapLabel());
                UpdateSnapLabel();
            }
            // The index and inspector share the left dock.
            var indexRect=(RectTransform)structurePanel.transform;
            var inspectorRect=(RectTransform)replacementPanel.transform;
            indexRect.anchorMin=indexRect.anchorMax=indexRect.pivot=new Vector2(0,1);
            indexRect.anchoredPosition=new Vector2(18,-88);
            foreach(var label in structurePanel.GetComponentsInChildren<Text>(true))
                if(label.transform.parent==indexRect && label!=structureTitle)label.gameObject.SetActive(false);
            structureIndex=IslandBuildingEditor.PaperButton(selectStructure,inspectorRect,GameText.Get("HouseEditorUI.Bind.2"),() =>
            { treeOpen=true; RefreshBuildingMode(); });
            IslandBuildingEditor.TopLeft(structureIndex,20,5,224,27);
            structureIndex.image.color=new Color32(227,216,188,255);
            var indexLabel=structureIndex.GetComponentInChildren<Text>();
            indexLabel.color=ink;
            indexLabel.alignment=TextAnchor.MiddleLeft;
            IslandBuildingEditor.TopLeft(replacementTitle,20,33,230,29);
            replacementTitle.resizeTextForBestFit=true;
            replacementTitle.resizeTextMinSize=14;
            replacementTitle.resizeTextMaxSize=replacementTitle.fontSize;
            MaterialsFeature.BindMaterialPicker();
            ScopeFinishesFeature.BindScopeFinishes();
            highlightModeButton.transform.SetParent(structurePanel.transform,false);
            IslandBuildingEditor.TopLeft(highlightModeButton,212,60,156,34);
            extendPlatform = IslandBuildingEditor.PaperButton(adjustTab,replacementPanel.transform,GameText.Get("HouseEditorUI.Bind.3"),AddChildPlatform);
            IslandBuildingEditor.TopLeft(extendPlatform,198,118,172,36);
            if (highlightModeButton) highlightModeButton.onClick.AddListener(CycleHighlight);
            houseTools.SetActive(false);selectStructure.onClick.AddListener(()=>{pendingDefinition=null;eaveMode=treeOpen=false;activeTab=ActionTab.Edit;RefreshBuildingMode();});
            IslandBuildingEditor.Caption(addStructure,GameText.Get("HouseEditorUI.Bind.4"));
            addStructure.onClick.AddListener(()=>{if(PlatformSelected){AddChildPlatform();return;}pendingDefinition=DefaultBlock()?.id;eaveMode=treeOpen=false;activeTab=ActionTab.Add;owner.status.text=string.Empty;RefreshBuildingMode();});
            ceilingShape=IslandBuildingEditor.PaperButton(turnOrientation,turnOrientation.transform.parent,GameText.Get("HouseEditorUI.Bind.6"),ToggleCeilingShape);
            editPlatformOutline=Instantiate(turnOrientation,turnOrientation.transform.parent,false);
            deleteOutlineNode=IslandBuildingEditor.PaperButton(selectStructure,editPlatformOutline.transform.parent,GameText.Get("HouseEditorUI.Bind.7"),PlatformOutlineFeature.DeleteOutlineSelection);
            IslandBuildingEditor.TopLeft(deleteOutlineNode,202,65,145,36);
            StyleRemove(deleteOutlineNode);
            PlatformOutlineFeature.BindOutlinePresets();
            deleteOutlineNode.gameObject.SetActive(false);
            editPlatformOutline.name="Edit platform outline";
            editPlatformOutline.onClick.AddListener(PlatformOutlineFeature.ToggleOutline);
            editPlatformOutline.gameObject.SetActive(false);
            deleteStructure=IslandBuildingEditor.PaperButton(selectStructure,inspectorRect,GameText.Get("ui.deleteBlock"),DeleteSelectedBlock);
            IslandBuildingEditor.TopLeft(deleteStructure,253,20,117,34);
            StyleRemove(deleteStructure);
            BuildActionIcon.Bind(enterBuildingMode, BuildActionIcon.Action.Tools);
            BuildActionIcon.Bind(houseHierarchy, BuildActionIcon.Action.Layers);
            BuildActionIcon.Bind(floorHierarchy, BuildActionIcon.Action.Layers);
            BuildActionIcon.Bind(furnishFloor, BuildActionIcon.Action.House);
            // The contextual add control uses a single plus glyph.
            BuildActionIcon.Bind(selectStructure, BuildActionIcon.Action.Select);
            BuildActionIcon.Bind(adjustTab, BuildActionIcon.Action.Options);
            BuildActionIcon.Bind(replaceTab, BuildActionIcon.Action.Replace);
            BuildActionIcon.Bind(deleteStructure, BuildActionIcon.Action.Trash);
            BuildActionIcon.Bind(deleteOutlineNode, BuildActionIcon.Action.Trash);
            BuildActionIcon.Bind(extendPlatform, BuildActionIcon.Action.Insert);
            BuildActionIcon.Bind(editPlatformOutline, BuildActionIcon.Action.Edit);
            BuildActionIcon.Bind(stackFloor, BuildActionIcon.Action.Layers);
            BuildSceneMenu();
            turnOrientation.onClick.AddListener(TurnOrientation);
            if(stackFloor)
            {
                IslandBuildingEditor.Caption(stackFloor,GameText.Get("HouseEditorUI.Bind.8"));
                stackFloor.onClick.AddListener(AddUpperFloor);
                stackFloor.gameObject.SetActive(false);
            }
        }
        public override void SetSelected(bool selected)
        {
            if(BuildingMode&&(!selected||owner.SelectedId!=houseId))EndBuildingMode();
            base.SetSelected(selected&&!BuildingMode);enterBuildingMode.gameObject.SetActive(selected&&!BuildingMode);
        }
        internal void BeginBuildingMode()
        {
            if(BuildingMode || !(owner.Session?.Document.Find(owner.SelectedId) is HouseNode house))return;
            CloseScope();
            var document = owner.Session.Document;
            treeOpen = measurementsOpen = false;
            previousFixtureState = owner.Session.StateId;
            selectionChanges.Clear();
            orbitCamera=owner.sceneCamera.GetComponent<IslandOrbitCamera>();
            if(orbitCamera) orbitCamera.SceneContextClicked+=OpenSceneMenu;
            owner.Session.Changed += ObserveFixtureState;
            fixtureCache.Clear();
            activeTab = ActionTab.Edit;
            var core = document.Children(house.id).OfType<HouseBlockNode>().FirstOrDefault(block => block.coreOnly);
            houseId=house.id;selectedStructureId=core?.id;var defaultTools=owner.group.transform.parent.gameObject;defaultToolsWereVisible=defaultTools.activeSelf;defaultTools.SetActive(false);houseTools.SetActive(true);hierarchyWasVisible=owner.hierarchyToggle.gameObject.activeSelf;owner.hierarchyToggle.gameObject.SetActive(false);navigation.ResetContext();
            owner.inventoryPanel.SetActive(false);owner.hierarchyPanel.SetActive(false);owner.replacePanel.SetActive(false);
            owner.status.text=GameText.Get("HouseEditorUI.BeginBuildingMode");
            entrySteps=PrepareStructure();
            owner.RefreshSelection();
        }

        IEnumerator<int> PrepareStructure()
        {
            // Work from a committed snapshot; undo/reload may replace it between frames.
            BuildingDocument document;
            do
            {
                document=owner.Session.Document;
                fixtureCache.Clear();
                var fixtures=document.nodes.OfType<ItemNode>().Where(item=>document.IsInside(item.id,houseId))
                    .Select(item=>item.id).ToArray();
                double deadline=Time.realtimeSinceStartupAsDouble+.002;
                foreach(var block in document.Children(houseId).OfType<HouseBlockNode>())
                {
                    fixtureCache.Capture(owner,block,fixtures);
                    if(Time.realtimeSinceStartupAsDouble<deadline)continue;
                    yield return 0;
                    if(document!=owner.Session.Document)break;
                    deadline=Time.realtimeSinceStartupAsDouble+.002;
                }
            } while(document!=owner.Session.Document);
            if(owner.TryGetNodeObject(houseId,out var houseRoot))
            {
                var view=houseRoot.GetComponentInChildren<HouseView>(true);
                if(view){structureViewActive=true;view.SetStructureEditing(true);}
            }
            yield return 0;
            owner.status.text=string.Empty;
            RefreshBuildingMode();
        }
        internal void StepBack(bool typing=false)
        {
            if(outlineHost!=null){PlatformOutlineFeature.StopOutline();RefreshBuildingMode();return;}
            if(typing){UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);return;}
            if(treeOpen){treeOpen=false;RefreshBuildingMode();return;}
            if(PlatformSelected && wheelOpen){MaterialsFeature.PreviewColor(null);wheelOpen=false;RefreshBuildingMode();return;}
            if(activeTab==ActionTab.Materials){MaterialsFeature.BackFromMaterials();return;}
            if(handleDragging){owner.transformHandles.Cancel();if(owner.Session.Document.Find(selectedStructureId) is ItemNode platform && platform.Has<PlatformPart>() && owner.TryGetNodeObject(platform.id,out var platformRoot)) PreviewPlatformFamily(platform,platformRoot.transform);handleDragging=false;handleChanged=false;owner.RestorePreview();owner.status.text=GameText.Get("HouseEditorUI.Update");RefreshBuildingMode();}
            else if(eaveDragging){eaveDragging=false;if(owner.Session.Document.Find(selectedStructureId) is HouseBlockNode block&&owner.TryGetNodeObject(block.id,out var root)){var view=root.GetComponentInChildren<HouseBlockView>();if(view){var connectivity=view.GetComponentInParent<HouseRoomConnectivity>();if(connectivity)connectivity.SetInteractiveCone(block.id,false);view.Sync(block);}}owner.status.text=GameText.Get("HouseEditorUI.Update.2");}
            else if(pendingDefinition!=null){pendingDefinition=null;activeTab=ActionTab.Edit;owner.status.text=GameText.Get("HouseEditorUI.Update.3");RefreshBuildingMode();}
            else if(eaveMode){eaveMode=false;owner.status.text=string.Empty;RefreshBuildingMode();}
            else if(activeTab!=ActionTab.Edit){activeTab=ActionTab.Edit;owner.status.text=GameText.Get("HouseEditorUI.Update.4");RefreshBuildingMode();}
            else if (measurementsOpen) { measurementsOpen=false; RefreshBuildingMode(); }
            else ReturnToWholeHouse();
        }

        internal void ReturnToWholeHouse()
        {
            if (!BuildingMode) return;
            var completedHouse=houseId;EndBuildingMode();
            if(owner.Session?.Document.Find(completedHouse) is HouseNode)owner.SelectNode(completedHouse);else owner.RefreshSelection();
            owner.ReportDetailReturn(GameText.Get("HouseEditorUI.ReturnToWholeHouse"));
        }
        internal void ResumeStructure(string id)
        {
            BeginBuildingMode();
            if (BuildingMode && id != houseId) SelectNewStructure(id);
        }
        BuildingDefinition Definition(BuildingNode node)=>owner.FindDefinition(node is ItemNode item?item.itemId:node is HouseBlockNode block?block.definitionId:null);
        System.Collections.Generic.IEnumerable<HouseBlockDefinition> AvailableBlocks()=>owner.GetComponent<HouseBlockBuildingHandler>().catalog.Creatable.Where(owner.Available).OfType<HouseBlockDefinition>();
        readonly ReusableRows<Text> structureRows = new();
        readonly ReusableRows<ItemChoiceCard> additions = new();
        readonly ReusableRows<ItemChoiceCard> replacements = new();
        readonly Dictionary<HouseAdjustmentPanel, HouseAdjustmentPanel> adjustments = new();

        void Row(string label, Action action, bool selected = false)
        {
            var row = structureRows.Next(structureRowTemplate, structureContent);
            row.text = label;
            var button = row.GetComponent<Button>();
            button.onClick.RemoveAllListeners();
            button.interactable = action != null;
            if (action != null) button.onClick.AddListener(action.Invoke);
            row.color=ink;
            row.fontStyle = selected || action == null ? FontStyle.Bold : FontStyle.Normal;
            var background = row.GetComponentInChildren<Image>(true);
            if (background) background.enabled = selected;
        }
        public void RefreshBuildingMode(){if(BuildingMode)refreshRequested=true;}
        void Choice(BuildingDefinition definition,Action action,bool selected=false)
        {
            var card = activeTab == ActionTab.Add
                ? additions.Next(owner.itemChoicePrefab, additionContent)
                : replacements.Next(owner.itemChoicePrefab, replacementContent);
            card.Bind(definition, action, !owner.FreeConstruction);
            card.Highlight(false);
            if (selected)
            {
                var colors = card.button.colors;
                colors.normalColor = colors.selectedColor = new Color(.65f, 1f, .92f);
                card.button.colors = colors;
            }
        }
        void BuildBuildingMode()
        {
            if(!BuildingMode||refreshing)return;
            structureRows.Begin();
            additions.Begin();
            replacements.Begin();
            refreshing=true;try{
            if(owner.SelectedId!=houseId||!(owner.Session?.Document.Find(houseId) is HouseNode house)){EndBuildingMode();return;}
            if(selectedStructureId!=null && owner.Session.Document.Find(selectedStructureId)==null)selectedStructureId=null;
            bool indexVisible=activeTab!=ActionTab.Add && (treeOpen || selectedStructureId==null);
            bool outlining=outlineHost!=null;
            floorBar.SetActive(false);
            structurePanel.SetActive(indexVisible);
            if(measurementsId != selectedStructureId) { measurementsId = selectedStructureId; measurementsOpen = false; }
            structureIndex.GetComponentInChildren<Text>(true).text=owner.DisplayName(house)+GameText.Get("HouseEditorUI.BuildBuildingMode");
            highlightModeButton.gameObject.SetActive(!outlining);
            exitBuildingMode.gameObject.SetActive(indexVisible && selectedStructureId!=null);
            IslandBuildingEditor.Caption(adjustTab,measurementsOpen && activeTab==ActionTab.Edit ? GameText.Get("HouseEditorUI.BuildBuildingMode.2") : GameText.Get("HouseEditorUI.BuildBuildingMode.3"));
            IslandBuildingEditor.Caption(replaceTab,activeTab==ActionTab.Replace ? GameText.Get("HouseEditorUI.BuildBuildingMode.4") : GameText.Get("ui.replace"));
            owner.hierarchyPanel.SetActive(false);owner.replacePanel.SetActive(false);
            structureTitle.text=owner.DisplayName(house)+GameText.Get("HouseEditorUI.BuildBuildingMode.5");
            var nodes = EditableStructures().ToArray();
            if (indexVisible)
            {
                Row(GameText.Get("HouseEditorUI.BuildBuildingMode.6"),null);
                bool platformHeading=false;
                foreach(var node in nodes.OrderBy(n=>n is ItemNode ? 1 : 0).ThenBy(n=>n is HouseBlockNode b?b.floorIndex:int.MaxValue))
                {
                    if(node is ItemNode&&!platformHeading){Row(GameText.Get("item.sea-platform"),null);platformHeading=true;}
                    var id=node.id;
                    var label=node is HouseBlockNode item?GameText.Format("HouseEditorUI.BuildBuildingMode.7", item.floorIndex+1, owner.DisplayName(item)):owner.DisplayName(node);
                    int depth = 1;
                    for (var p = owner.Session.Document.Find(node.parentId); p?.HasPart<PlatformPart>() == true; p = owner.Session.Document.Find(p.parentId)) depth++;
                    Row(new string(' ',4*depth)+label,()=>SelectNewStructure(id),selectedStructureId==id);
                }
            }
            bool coreOnly = nodes.OfType<HouseBlockNode>().Any(block => block.coreOnly);
            houseTools.SetActive(true);
            gridSnap.gameObject.SetActive(false);
            addStructure.gameObject.SetActive(!outlining);
            structureIndex.interactable=!outlining;
            IslandBuildingEditor.Caption(addStructure,"+");
            selectStructure.gameObject.SetActive(false);
            selectStructure.interactable=activeTab!=ActionTab.Edit || treeOpen;
            addStructure.interactable=activeTab!=ActionTab.Add;
            var selected=nodes.FirstOrDefault(n=>n.id==selectedStructureId);
            adjustTab.gameObject.SetActive(!outlining);
            replaceTab.gameObject.SetActive(!outlining && (selected is HouseBlockNode||!coreOnly));
            var stackBlock=selected as HouseBlockNode;
            var stackDefinition=stackBlock!=null?owner.FindDefinition(stackBlock.definitionId) as HouseBlockDefinition:null;
            bool editingPlatform=activeTab==ActionTab.Edit && IsHousePlatform(selected);
            bool editingRoom=activeTab==ActionTab.Edit && stackBlock!=null && !stackDefinition.IsFrame;
            bool inlineOutline=!owner.HouseHeader && (editingPlatform || editingRoom);
            editPlatformOutline.gameObject.SetActive(outlining || inlineOutline);
            deleteOutlineNode.gameObject.SetActive((editingPlatform || editingRoom) && outlining);
            PlatformOutlineFeature.ShowOutlinePresets(outlining && (editingRoom || editingPlatform));
            deleteOutlineNode.interactable=CanDeleteOutline;
            bool full = measurementsOpen || activeTab == ActionTab.Replace;
            bool canRemove=!outlining && (stackBlock!=null || IsHousePlatform(selected));
            deleteStructure.gameObject.SetActive(canRemove);
            if(canRemove) IslandBuildingEditor.Caption(deleteStructure,RemoveCaption(selected));
            var panelRect = (RectTransform)replacementPanel.transform;
            int pickerHeight=MaterialsFeature.PresentMaterialPicker(stackDefinition,selected,!indexVisible && !outlining && activeTab!=ActionTab.Add);
            bool canStack = !outlining && activeTab==ActionTab.Edit && stackDefinition && stackDefinition.SupportsUpperFloor && UpperFloorBlock();
            const int actionTop=118;
            int outlineHeight=110+OutlinePresetPalette.Height+10;
            int extraRow=inlineOutline && editingRoom ? 42 : 0;
            if(inlineOutline && editingPlatform)pickerHeight+=44;
            panelRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,outlining ? outlineHeight : (activeTab==ActionTab.Materials || editingPlatform) ? pickerHeight : (full ? 558 : actionTop+52)+extraRow);
            dockPage = indexVisible ? structurePanel : activeTab==ActionTab.Add ? additionPanel : replacementPanel;

            DockFeature.LayoutHouseDock();
            IslandBuildingEditor.TopLeft(editPlatformOutline,20,outlining ? 65 : editingPlatform ? pickerHeight-48 : (full ? 508 : 118)+(editingRoom?42:0),172,36);
            extendPlatform.gameObject.SetActive(false);
            editPlatformOutline.GetComponentInChildren<Text>(true).text=outlining ? "完成曲线" : editingPlatform ? "平台曲线" : "体块曲线";
            turnOrientation.gameObject.SetActive(!outlining && activeTab==ActionTab.Edit && stackDefinition && !stackDefinition.flatRoof && !stackDefinition.LevelPavilion);
            IslandBuildingEditor.TopLeft(turnOrientation,20,full ? 508 : actionTop,172,36);
            if (stackDefinition)
                turnOrientation.GetComponentInChildren<Text>(true).text = stackDefinition.roofShape==BuildingPartKind.AdjustableRidgeRoof ? GameText.Get("ui.rotateRidge") : GameText.Get("HouseEditorUI.BuildBuildingMode.10");
            bool showCeiling=!outlining && activeTab==ActionTab.Edit && stackDefinition && stackDefinition.SupportsCeilingShape;
            ceilingShape.gameObject.SetActive(showCeiling);
            if(showCeiling)
            {
                IslandBuildingEditor.Caption(ceilingShape,stackDefinition.FollowsRoof(stackBlock)?GameText.Get("HouseEditorUI.BuildBuildingMode.11"):GameText.Get("HouseEditorUI.BuildBuildingMode.12"));
                IslandBuildingEditor.TopLeft(ceilingShape,198,full ? 508 : actionTop,172,36);
            }
            if(stackFloor)
            {
                stackFloor.gameObject.SetActive(canStack);
                if(canStack) IslandBuildingEditor.Caption(stackFloor,UpperCaption(stackBlock,stackDefinition));
                IslandBuildingEditor.TopLeft(stackFloor,198,full ? 508 : actionTop,172,36);
            }
            replacementPanel.SetActive(!indexVisible && selected!=null && activeTab!=ActionTab.Add);additionPanel.SetActive(activeTab==ActionTab.Add);
            if(indexVisible){ReleaseCustomAdjustment();return;}
            if(activeTab==ActionTab.Add)
            {
                ReleaseCustomAdjustment();
                additionTitle.text=owner.DisplayName(house)+GameText.Get("HouseEditorUI.BuildBuildingMode.13");

                foreach(var candidate in AvailableBlocks().OrderByDescending(x=>x.id==HouseBlockDefinition.PlainId))
                {
                    var id=candidate.id;Choice(candidate,()=>{pendingDefinition=id;owner.status.text=string.Empty;RefreshBuildingMode();},pendingDefinition==id);
                }
                return;
            }
            if(selected==null){ReleaseCustomAdjustment();return;}
            replacementTitle.text=(stackBlock!=null ? GameText.Format("HouseEditorUI.BuildBuildingMode.15", stackBlock.floorIndex+1) : "")+owner.DisplayName(selected)+(outlining ? GameText.Get("HouseEditorUI.BuildBuildingMode.16") : "");

            adjustTab.interactable=selected is SpatialNode;replaceTab.interactable=true;
            var adjustSelected=activeTab==ActionTab.Edit && measurementsOpen;var replaceSelected=activeTab==ActionTab.Replace;
            adjustTab.image.color=adjustSelected?selectedFill:idleFill;
            replaceTab.image.color=replaceSelected?selectedFill:idleFill;
            adjustTab.GetComponentInChildren<Text>().color=adjustSelected?ink:paper;
            replaceTab.GetComponentInChildren<Text>().color=replaceSelected?ink:paper;
            var blockEdit=selected as HouseBlockNode;
            var selectedDefinition=Definition(selected);
            var adjustment=activeTab==ActionTab.Edit?ResolveAdjustment(selected,selectedDefinition):null;
            if(activeTab!=ActionTab.Edit)ReleaseCustomAdjustment();
            if(adjustment==generalAdjustment)
                IslandBuildingEditor.TopLeft(generalAdjustment,16,120,358,editingPlatform?155:380);
            generalAdjustment.gameObject.SetActive(measurementsOpen && activeTab==ActionTab.Edit&&adjustment==generalAdjustment);
            if(customAdjustment)customAdjustment.gameObject.SetActive(measurementsOpen && activeTab==ActionTab.Edit);
            replaceSection.SetActive(activeTab==ActionTab.Replace);
            if(activeTab==ActionTab.Edit&&blockEdit!=null)
            {
                var geometry=((HouseBlockDefinition)owner.FindDefinition(blockEdit.definitionId));
                SetAdjustment(adjustment,
                    new[]{blockEdit.transform.position.x,blockEdit.transform.position.y,blockEdit.transform.position.z,blockEdit.transform.yaw,blockEdit.dimensions.x*geometry.width,blockEdit.dimensions.z*geometry.depth,blockEdit.dimensions.y*geometry.DefaultHeight});
            }
            else if(activeTab==ActionTab.Edit&&selected is ItemNode platform)
            {
                var pose=owner.Session.Document.World(platform.id);
                var size=PlatformSize(platform);
                SetAdjustment(adjustment,new[]{pose.Position.x,pose.Position.y,pose.Position.z,pose.Yaw,size.x,size.y});
                }
            else if(activeTab==ActionTab.Replace)
            {

                foreach(var definition in selected is HouseBlockNode?AvailableBlocks().Cast<BuildingDefinition>():owner.ReplacementsFor(Definition(selected)))
                {
                    var target=definition.id;Choice(definition,()=>
                    {
                        try{int floor=(selected as HouseBlockNode)?.floorIndex??0;cacheBlockId=null;selectedStructureId=owner.ReplaceNode(selected.id,target);fixtureCache.ReplaceBlock(selected.id,selectedStructureId);fixtureCache.RestoreFloor(owner,houseId,floor);eaveMode=false;activeTab=ActionTab.Edit;houseHandler.RefreshFloorCuts(houseId,floor);owner.status.text=GameText.Get("HouseEditorUI.BuildBuildingMode.18");RefreshBuildingMode();}
                        catch(Exception e){owner.status.text=e.Message;Debug.LogException(e,this);}
                    });
                }
            }
            }
            finally
            {
                refreshing = false;
                structureRows.Finish();
                additions.Finish();
                replacements.Finish();
            }
        }
        public void DeleteSelectedBlock()
        {
            if (!BuildingMode || treeOpen || activeTab==ActionTab.Add || outlineHost!=null || HasActivePreview) return;
            var selected = owner.Session.Document.Find(selectedStructureId);
            if (selected is not HouseBlockNode && !IsHousePlatform(selected)) return;
            try
            {
                int before=owner.Session.StateId;
                string caption=RemoveCaption(selected);
                owner.Layout.Remove(selected.id);
                if(selected is HouseBlockNode block)
                {
                    fixtureCache.RestoreFloor(owner,houseId,block.floorIndex);
                    houseHandler.RefreshFloorCuts(houseId,block.floorIndex);
                }
                SelectAfterEdit(before,null);
                owner.status.text=GameText.Get("HouseEditorUI.DeleteSelectedBlock")+caption;
            }
            catch(Exception error){owner.status.text=error.Message;Debug.LogException(error,this);}
        }
        HouseAdjustmentPanel ResolveAdjustment(BuildingNode selected,BuildingDefinition definition)
        {
            var prefab=selected is HouseBlockNode block&&block.coreOnly&&definition is HouseBlockDefinition style && style.roofShape!=BuildingPartKind.Balcony && style.roofShape!=BuildingPartKind.AdjustableRidgeRoof?null:definition?definition.adjustmentPanelPrefab as HouseAdjustmentPanel:null;
            if (!prefab && selected is HouseBlockNode) prefab = blockAdjustmentPrefab;
            if(!prefab){ReleaseCustomAdjustment();return generalAdjustment;}
            if(customAdjustment&&(customAdjustmentId!=selected.id||customAdjustmentPrefab!=prefab))ReleaseCustomAdjustment();
            if(!customAdjustment)
            {
                if (!adjustments.TryGetValue(prefab, out customAdjustment))
                {
                    customAdjustment = Instantiate(prefab, replacementPanel.transform, false);
                    customAdjustment.Bind(this);
                    adjustments.Add(prefab, customAdjustment);
                }
                customAdjustmentPrefab = prefab;
                customAdjustmentId = selected.id;
            }
            return customAdjustment;
        }
        HouseBlockDefinition UpperFloorBlock() => owner.FindDefinition(HouseBlockDefinition.PlainId) as HouseBlockDefinition;
        string UpperCaption(HouseBlockNode source,HouseBlockDefinition lower) =>
            HouseStructureOperations.ExistingUpperFloor(owner.Session.Document,source,lower,UpperFloorBlock())!=null ? GameText.Get("HouseEditorUI.UpperCaption") : GameText.Get("HouseEditorUI.Bind.8");

        HouseBlockDefinition DefaultBlock()
        {
            // A room addition is independent of the original villa's roof preset.
            var choices=AvailableBlocks().ToArray();
            return choices.FirstOrDefault(x=>x.id==HouseBlockDefinition.PlainId)
                ?? choices.FirstOrDefault(x=>x.flatRoof) ?? choices.FirstOrDefault();
        }

        void UpdateSnapLabel()
        {
            gridSnap.GetComponentInChildren<Text>(true).text=gridSnap.isOn ? GameText.Format("HouseEditorUI.UpdateSnapLabel", gridStep) : GameText.Get("HouseEditorUI.UpdateSnapLabel.2");
        }
        Vector3 SnapPosition(Vector3 position)
        {
            if (!gridSnap || !gridSnap.isOn || !(owner.Session.Document.Find(houseId) is HouseNode house))
                return position;
            var rotation = Quaternion.Euler(0, house.transform.yaw, 0);
            var local = Quaternion.Inverse(rotation) * (position - house.transform.position);
            float step = Mathf.Max(.01f, gridStep);
            local.x = Mathf.Round(local.x / step) * step;
            local.z = Mathf.Round(local.z / step) * step;
            return house.transform.position + rotation * local;
        }

        internal bool PlatformSelected => BuildingMode && IsHousePlatform(owner.Session.Document.Find(selectedStructureId));

        void AddChildPlatform()
        {
            if (owner.Session.Document.Find(selectedStructureId) is not ItemNode parent || !IsHousePlatform(parent)) return;
            if (!owner.TryGetNodeObject(parent.id,out var root)) return;
            var surface = root.GetComponentInChildren<RuntimeCutSurface>();
            var box = surface.GetComponent<BoxCollider>();
            var edge = surface.transform.TransformPoint(box.center + Vector3.right * (box.size.x * .45f));
            string id = Guid.NewGuid().ToString("N");
            int before=owner.Session.StateId;
            owner.Session.Execute(GameText.Get("HouseEditorUI.AddChildPlatform"), doc =>
            {
                var child = new ItemNode
                {
                    id = id, parentId = parent.id, itemId = parent.itemId,
                    transform = parent.transform.Copy(),
                    dimensions = new Vector3(Mathf.Max(.1f,parent.dimensions.x*.5f),parent.dimensions.y,Mathf.Max(.1f,parent.dimensions.z*.5f))
                };
                child.transform.position = new Vector3(edge.x,parent.transform.position.y-.5f,edge.z);
                doc.nodes.Add(owner.catalog.Find(parent.itemId).Initialize(child));
            });
            SelectAfterEdit(before,id);
        }

        void AddUpperFloor()
        {
            try
            {
                var source=owner.Session.Document.Find(selectedStructureId) as HouseBlockNode;
                var plain=UpperFloorBlock();
                if(source==null || !plain || owner.FindDefinition(source.definitionId) is not HouseBlockDefinition lower || !lower.SupportsUpperFloor)return;
                var upper=HouseStructureOperations.ExistingUpperFloor(owner.Session.Document,source,lower,plain);
                if(upper!=null){SelectNewStructure(upper.id);owner.status.text=GameText.Format("HouseEditorUI.AddUpperFloor", upper.floorIndex+1);return;}
                int before=owner.Session.StateId;
                string created=HouseStructureOperations.AddUpperFloor(owner,houseId,selectedStructureId,plain);
                houseHandler.RefreshFloorCuts(houseId,source.floorIndex);
                houseHandler.RefreshFloorCuts(houseId,source.floorIndex+1);
                SelectAfterEdit(before,created);
                owner.status.text=GameText.Format("HouseEditorUI.AddUpperFloor.2", source.floorIndex+2);RefreshBuildingMode();
            }
            catch(Exception error){owner.status.text=error.Message;Debug.LogException(error,this);}
        }
        void SelectAfterEdit(int before,string id)
        {
            int after=owner.Session.StateId;
            selectionChanges[(after,before)]=(id,selectedStructureId);
            selectionChanges[(before,after)]=(selectedStructureId,id);
            SelectNewStructure(id);
        }
        void SelectNewStructure(string id)
        {
            RememberFinishes();
            cacheBlockId=owner.Session.Document.Find(id) is HouseBlockNode ? id : null;
            bool keepPanel=owner.Session.Document.Find(selectedStructureId) is HouseBlockNode && cacheBlockId!=null;
            selectedStructureId=id;
            if(!keepPanel || activeTab==ActionTab.Add)activeTab=ActionTab.Edit;
            pendingDefinition=null;
            treeOpen=false;if(!keepPanel)eaveMode=false;
            RefreshBuildingMode();
        }
        void CaptureFixtures(HouseBlockNode block){if(block!=null)fixtureCache.Capture(owner,block,owner.Session.Document.nodes.OfType<ItemNode>().Select(item=>item.id).ToArray());}
        System.Collections.IEnumerator RestoreReplacementWhenReady(string editedHouse,string replacementId)
        {
            // The old block is destroyed at the end of the frame. Wait until it
            // cannot be mistaken for a neighboring room during overlap checks.
            yield return null;
            if(!BuildingMode||houseId!=editedHouse||selectedStructureId!=replacementId||activeTab!=ActionTab.Replace||owner.Session==null)yield break;
            fixtureCache.Restore(owner,replacementId,true);
            if(owner.Session.Document.Find(replacementId) is HouseBlockNode block)houseHandler.RefreshFloorCuts(editedHouse,block.floorIndex);
            RefreshBuildingMode();
        }
        public void CacheClippedFixtures(System.Collections.Generic.IEnumerable<string> ids){if(BuildingMode&&owner.Session.Document.Find(selectedStructureId) is HouseBlockNode block)fixtureCache.Capture(owner,block,ids);}
        void ReleaseCustomAdjustment()
        {
            if (customAdjustment) customAdjustment.gameObject.SetActive(false);
            customAdjustment=null;customAdjustmentPrefab=null;customAdjustmentId=null;
        }
        void SetAdjustment(HouseAdjustmentPanel panel,float[] values)
        {
            if(panel==generalAdjustment)
            {
                panel.labels[6].transform.parent.gameObject.SetActive(!PlatformSelected);
                panel.labels[4].text=GameText.Get("ui.widthMeters");
                panel.labels[5].text=GameText.Get("ui.structureLength");
                if(!PlatformSelected)panel.labels[6].text=GameText.Get("ui.structureHeight");
            }
            editFields=panel.fields;
            for(int i=0;i<values.Length;i++){panel.fields[i].SetTextWithoutNotify(values[i].ToString("0.###",CultureInfo.InvariantCulture));}
        }
        public bool EditingEaves => eaveMode;
        bool HasShapeHandles(HouseBlockNode node)=>node!=null && owner.FindDefinition(node.definitionId) is HouseBlockDefinition def && (!def.flatRoof || def.editableEaves);
        public void ToggleEaveControlPoints(){eaveMode=!eaveMode;owner.status.text=string.Empty;RefreshBuildingMode();}
        internal void CommitAdjustment(HouseAdjustmentPanel panel)
        {
            if (!BuildingMode || activeTab != ActionTab.Edit || panel.fields != editFields) return;
            var selected=owner.Session?.Document.Find(selectedStructureId);
            if(selected is HouseBlockNode)ApplyBlockEdit(selected.id);
            else if(selected is ItemNode)ApplyPlatformEdit(selected.id);
        }
        Vector2 PlatformSize(ItemNode platform)
        {
            if (!owner.TryGetNodeObject(platform.id,out var root) ||
                root.GetComponentInChildren<RuntimeCutSurface>() is not RuntimeCutSurface surface) return new Vector2(platform.dimensions.x,platform.dimensions.z);
            var deck = surface.transform;
            var points = (platform.Get<OutlinePart>()?.shape ?? PlatformOutline.Rectangle()).Sample();
            return new Vector2((points.Max(p=>p.x)-points.Min(p=>p.x))*Mathf.Abs(deck.lossyScale.x),
                (points.Max(p=>p.y)-points.Min(p=>p.y))*Mathf.Abs(deck.lossyScale.z));
        }
        void ApplyPlatformEdit(string id)
        {
            try
            {
                var values=editFields.Take(6).Select(f=>float.Parse(f.text,CultureInfo.InvariantCulture)).ToArray();
                if(values.Any(v=>float.IsNaN(v)||float.IsInfinity(v))||values[4]<=0||values[5]<=0)throw new InvalidOperationException(GameText.Get("HouseEditorUI.ApplyPlatformEdit.message"));
                var current=(ItemNode)owner.Session.Document.Require(id);
                var size=PlatformSize(current);
                var dimensions=new Vector3(current.dimensions.x*values[4]/Mathf.Max(.001f,size.x),current.dimensions.y,
                    current.dimensions.z*values[5]/Mathf.Max(.001f,size.y));
                if(dimensions.x<.1f||dimensions.x>10||dimensions.z<.1f||dimensions.z>10)throw new InvalidOperationException(GameText.Get("HouseEditorUI.ApplyPlatformEdit.message2"));
                owner.Session.Execute(GameText.Get("HouseEditorUI.ApplyPlatformEdit"),doc =>
                {
                    var item = (ItemNode)doc.Require(id);
                    doc.SetWorld(item.id,new WorldPose(new Vector3(values[0],values[1],values[2]),values[3],doc.World(item.id).Scale));
                    item.dimensions = dimensions;
                });
                houseHandler.RefreshFloorCuts(houseId,0);owner.status.text=GameText.Get("HouseEditorUI.ApplyPlatformEdit.2");RefreshBuildingMode();
            }
            catch(Exception e){owner.status.text=e.Message;}
        }        void ApplyBlockEdit(string id)
        {
            try
            {
                var values=editFields.Select(f=>float.Parse(f.text,CultureInfo.InvariantCulture)).ToArray();
                var current=(HouseBlockNode)owner.Session.Document.Require(id);var geometry=((HouseBlockDefinition)owner.FindDefinition(current.definitionId));
                var size=new Vector3(values[4]/geometry.width,values[6]/geometry.DefaultHeight,values[5]/geometry.depth);
                if(size.x<.1f||size.y<.1f||size.z<.1f||size.x>10||size.y>10||size.z>10)throw new InvalidOperationException(GameText.Get("HouseEditorUI.ApplyBlockEdit.message"));
                CaptureFixtures(current);
                owner.WithHouseSynchronization(houseId,()=>{
                    HouseStructureOperations.ApplyTransform(owner,id,new Vector3(values[0],values[1],values[2]),size,values[3],manageFixtures:false);
                    fixtureCache.RestoreFloor(owner,houseId,current.floorIndex,true);
                    houseHandler.RefreshFloorCuts(houseId,((HouseBlockNode)owner.Session.Document.Find(id)).floorIndex);
                });
                owner.status.text=GameText.Get("HouseEditorUI.ApplyBlockEdit");RefreshBuildingMode();
            }
            catch(Exception e){owner.status.text=e.Message;}
        }
        public void EndBuildingMode()
        {
            CloseScope();
            if(addStructure)addStructure.gameObject.SetActive(false);
            RememberFinishes();
            CloseSceneMenu();
            if(orbitCamera)orbitCamera.SceneContextClicked-=OpenSceneMenu;
            orbitCamera=null;
            PlatformOutlineFeature.StopOutline();if(BuildingMode && owner && owner.Session!=null)owner.Session.Changed-=ObserveFixtureState;orientationEdits.Clear();entrySteps?.Dispose();entrySteps=null;
            fixtureCache.Clear();cacheBlockId=null;if(BuildingMode&&owner){if(structureViewActive&&owner.TryGetNodeObject(houseId,out var houseRoot)){var view=houseRoot.GetComponentInChildren<HouseView>(true);if(view)view.SetStructureEditing(false);}if(owner.hierarchyToggle)owner.hierarchyToggle.gameObject.SetActive(hierarchyWasVisible);if(owner.group)owner.group.transform.parent.gameObject.SetActive(defaultToolsWereVisible);}if(owner&&owner.transformHandles){owner.transformHandles.Cancel();owner.transformHandles.Refresh(null,null);}handleDragging=false;eaveDragging=false;eaveMode=false;refreshRequested=false;structureViewActive=false;houseId=null;selectedStructureId=null;pendingDefinition=null;ReleaseCustomAdjustment();if(structurePanel)structurePanel.SetActive(false);if(replacementPanel)replacementPanel.SetActive(false);if(additionPanel)additionPanel.SetActive(false);if(houseTools)houseTools.SetActive(false);}
        void Update()
        {
            MaterialsFeature.UpdateWarmup();
            ScopeFinishesFeature.RefreshScopeEntry();
            if(dockPage && houseTools.activeInHierarchy)
            {
                var dock=(RectTransform)houseTools.transform;
                DockFeature.FitHouseHeader(dock);
                if(lastDockSize!=dock.rect.size)DockFeature.LayoutHouseDock();
            }
            if(!BuildingMode)return;
            var keyboard=Keyboard.current;
            if(menuTarget!=null)
            {
                if(keyboard?.escapeKey.wasPressedThisFrame==true){CloseSceneMenu();return;}
                var pointer=IslandPointer.current;
                if(menuTarget!=selectedStructureId || activeTab!=ActionTab.Edit || outlineHost!=null ||
                    (pointer!=null && (pointer.rightButton.wasPressedThisFrame || pointer.scroll.ReadValue()!=Vector2.zero ||
                     (pointer.leftButton.wasPressedThisFrame && !RectTransformUtility.RectangleContainsScreenPoint(sceneMenu,pointer.position.ReadValue(),MenuCamera())))))
                    CloseSceneMenu();
            }
            if(entrySteps!=null)
            {
                if(keyboard?.escapeKey.wasPressedThisFrame==true || owner.SelectedId!=houseId)
                    ReturnToWholeHouse();
                else if(!entrySteps.MoveNext()){entrySteps.Dispose();entrySteps=null;}
                return;
            }
            var focused=UnityEngine.EventSystems.EventSystem.current?UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject:null;
            bool typing=focused&&focused.GetComponent<InputField>()&&focused.GetComponent<InputField>().isFocused;
            bool historyShortcut=owner.IsHistoryShortcut(keyboard);
            if(keyboard?.escapeKey.wasPressedThisFrame==true || (historyShortcut && !typing && (handleDragging || eaveDragging)))
            {
                StepBack(typing);
                return;
            }
            if(typing)return;
            if (outlineHost!=null && (outlineHost!=selectedStructureId || activeTab!=ActionTab.Edit || pendingDefinition!=null)) PlatformOutlineFeature.StopOutline();
            if (outlineHost!=null)
            {
                if(historyShortcut && (roomOutlineTool?.Dragging==true || outlineTool?.Dragging==true))
                {
                    roomOutlineTool?.Cancel();
                    outlineTool?.Cancel();
                    return;
                }
                if(!historyShortcut && PlatformOutlineFeature.UpdateOutline())return;
            }
            if(historyShortcut && !handleDragging && !eaveDragging)
            {
                owner.HandleHistoryShortcut(keyboard,editingControls:true);
                RefreshBuildingMode();
                return;
            }
            if(keyboard!=null&&!handleDragging&&!eaveDragging)
            {
                bool control=keyboard.leftCtrlKey.isPressed||keyboard.rightCtrlKey.isPressed;
                if(pendingDefinition==null&&activeTab==ActionTab.Edit&&keyboard.deleteKey.wasPressedThisFrame){DeleteSelectedBlock();return;}
                int turn = (keyboard.periodKey.wasPressedThisFrame ? 1 : 0) -
                    (keyboard.commaKey.wasPressedThisFrame ? 1 : 0);
                if (!control && turn != 0 && !treeOpen && pendingDefinition == null && activeTab == ActionTab.Edit &&
                    owner.Session.Document.Find(selectedStructureId) is SpatialNode structure)
                {
                    CaptureFixtures(structure as HouseBlockNode);
                    CommitStructureTransform(structure, structure.transform.position, Vector3.one,
                        Mathf.Repeat(structure.transform.yaw + turn * 45f, 360f));
                    return;
                }
            }
            var mouse=IslandPointer.current;if(mouse==null)return;
            if(IslandPointer.Mobile && mouse.canceled && (handleDragging || eaveDragging)){StepBack();return;}
            if(pendingDefinition==null&&activeTab==ActionTab.Edit&&owner.Session.Document.Find(selectedStructureId) is SpatialNode selectedNode&&owner.TryGetNodeObject(selectedNode.id,out var selectedRoot))
            {
                var pointer=mouse.position.ReadValue();var handles=owner.transformHandles;var current=selectedNode as HouseBlockNode;var view=selectedRoot.GetComponentInChildren<HouseBlockView>();
                if (handleDragging)
                {
                    if ((mouse.leftButton.isPressed || mouse.leftButton.wasReleasedThisFrame) && handles.Drag(pointer, keyboard?.shiftKey.isPressed == true, pos => {
                        var grounded=owner.AlignOnGround(SnapPosition(pos),selectedStructureId,true);
                        handles.SnapMatched=owner.HasAlignmentMatch;
                        return current==null?grounded:HouseStructureOperations.SnapRoom(owner,houseId,current.floorIndex,current.id,
                            (HouseBlockDefinition)owner.FindDefinition(current.definitionId),current.footprint,grounded,current.dimensions,current.transform.scale,current.transform.yaw,reportMatch:matched=>handles.SnapMatched|=matched);
                    }, (pos,factor,dirs)=>current==null?Vector3.zero:HouseStructureOperations.SnapRoom(owner,houseId,current.floorIndex,current.id,
                        (HouseBlockDefinition)owner.FindDefinition(current.definitionId),current.footprint,pos,Vector3.Scale(current.dimensions,factor),current.transform.scale,current.transform.yaw,dirs,matched=>handles.SnapMatched=matched)-pos))
                    {
                        handleChanged = true;
                        if (handles.Result.thickness==0 && selectedNode is ItemNode platform && platform.Has<PlatformPart>()) PreviewPlatformFamily(platform,selectedRoot.transform);
                    }
                    if (mouse.leftButton.wasReleasedThisFrame)
                    {
                        var result = handles.Result;
                        float yaw = handles.IsRotating ? selectedRoot.transform.eulerAngles.y : selectedNode.transform.yaw;
                        handles.End();
                        handleDragging = false;
                        if (result.thickness>0 && selectedNode is ItemNode deck)
                    {
                        if(!Mathf.Approximately(deck.RequirePart<PlatformPart>().thickness,result.thickness))
                        {
                            owner.Session.Execute("平台厚度",doc=>((ItemNode)doc.Require(deck.id)).RequirePart<PlatformPart>().thickness=result.thickness);
                            houseHandler.RefreshFloorCuts(houseId,0);
                        }
                        RefreshBuildingMode();
                    }
                    else if (handleChanged) CommitStructureTransform(selectedNode, result.position, result.scaleFactor, yaw);
                        else owner.RestorePreview();
                    }
                    return;
                }
                if(eaveDragging)
                {
                    if(mouse.leftButton.isPressed || mouse.leftButton.wasReleasedThisFrame)PreviewRoofHandle(view,current,pointer);
                    if(mouse.leftButton.wasReleasedThisFrame)FinishRoofHandle(view,current);
                    return;
                }
                if(!mouse.leftButton.wasPressedThisFrame||(IslandPointer.OverUI))return;
                if(HasShapeHandles(current) && view && BeginRoofHandle(view,current,pointer))return;
                if(handles&&handles.Begin(pointer)){CaptureFixtures(current);handleTarget=selectedRoot.transform;handleStartScale=handleTarget.localScale;handleDragging=true;handleChanged=false;return;}
                SelectBlockAt(pointer);return;
            }
            if(pendingDefinition==null)
            {
                if(mouse.leftButton.wasPressedThisFrame&&!(IslandPointer.OverUI))SelectBlockAt(mouse.position.ReadValue());
                return;
            }
            if(pendingDefinition==null||!mouse.leftButton.wasPressedThisFrame)return;
            if(IslandPointer.OverUI)return;
            var placementRay=owner.sceneCamera.ScreenPointToRay(mouse.position.ReadValue());
            var hits=Physics.RaycastAll(placementRay,2000,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore).OrderBy(hit=>hit.distance);
            foreach(var hit in hits)
            {
                var hitNode=hit.collider.GetComponentInParent<NodeView>();
                var surface=hitNode?owner.Session.Document.Find(hitNode.Id):null;
                if(surface==null||(surface.parentId!=houseId && !IsHousePlatform(surface)))continue;
                var block=surface as HouseBlockNode;
                bool isPlatform=surface is ItemNode item&&owner.catalog.Find(item.itemId) is BuildingItemDefinition itemDefinition&&itemDefinition.supportsStructuralPlacement;
                if(block!=null&&(!(owner.FindDefinition(block.definitionId) is HouseBlockDefinition blockDefinition)||!blockDefinition.SupportsUpperFloor))continue;
                if(block==null&&!isPlatform)continue;
                if(block!=null)
                {
                    var part=hit.collider.GetComponentInParent<HouseVisualPart>();
                    if(!part||part.kind!=HouseVisualPartKind.Roof||Vector3.Dot(hit.normal,Vector3.up)<.8f)continue;
                }
                else if(Vector3.Dot(hit.normal,Vector3.up)<.8f)continue;
                var definition=owner.FindDefinition(pendingDefinition) as HouseBlockDefinition;
                var house=(HouseNode)owner.Session.Document.Find(houseId);int floor=block==null?0:block.floorIndex+1;
                var rotation=Quaternion.Euler(0,house.transform.yaw,0);var view=definition;
                var position=owner.AlignOnGround(SnapPosition(hit.point),surface.id,false)-Vector3.up*view.wallBase*house.transform.scale;
                position.y=Mathf.Max(0f,position.y);
                var existing=owner.Session.Document.Children(houseId).OfType<HouseBlockNode>().FirstOrDefault(candidate=>candidate.floorIndex==floor);
                if(existing!=null)position.y=existing.GroundY-view.wallBase*house.transform.scale;
                else if(block!=null)
                {
                    var lower=((HouseBlockDefinition)owner.FindDefinition(block.definitionId));
                    position.y=block.transform.position.y+((lower.wallBase+lower.wallHeight)*block.dimensions.y+lower.UpperSurfaceOffset)*block.transform.scale-view.wallBase*house.transform.scale;
                }
                position=HouseStructureOperations.SnapRoom(owner,houseId,floor,null,definition,null,position,Vector3.one,house.transform.scale,rotation.eulerAngles.y);
                string created=Guid.NewGuid().ToString("N"),id=houseId;
                int before=owner.Session.StateId;
                try
                {
                    owner.Session.Execute(GameText.Get("HouseEditorUI.Update.5"),doc=>
                    {
                        var added=new HouseBlockNode{id=created,parentId=id,definitionId=definition.id,roofMaterialId=definition.RoofMaterial(null)?.id,coreOnly=true,floorIndex=floor,dimensions=Vector3.one,frontEave=definition.defaultEave,backEave=definition.defaultEave,transform=new NodeTransform{position=position,yaw=rotation.eulerAngles.y,scale=house.transform.scale}};
                        var previous=doc.Find(selectedStructureId) as HouseBlockNode ?? lastFinishSource ?? existing ?? doc.Children(id).OfType<HouseBlockNode>().LastOrDefault();
                        HouseStructureOperations.InheritFinishes(owner,previous,definition,added);
                        definition.AddBlock(doc,added);
                        if(!doc.Children(id).OfType<HouseFloorNode>().Any(f=>f.index==floor))doc.nodes.Add(new HouseFloorNode{id=Guid.NewGuid().ToString("N"),parentId=id,index=floor,elevation=(doc.nodes.OfType<HouseBlockNode>().First(b=>b.id==created).GroundY-house.transform.position.y)/house.transform.scale});
                    });
                    fixtureCache.RestoreFloor(owner,houseId,floor);houseHandler.RefreshFloorCuts(houseId,floor);SelectAfterEdit(before,created);owner.status.text=string.Empty;RefreshBuildingMode();
                }
                catch(Exception e){owner.status.text=e.Message;Debug.LogException(e,this);}
                return;
            }
            owner.status.text=GameText.Get("HouseEditorUI.Update.7");
        }
        void PreviewPlatformFamily(ItemNode platform,Transform root)
        {
            var old = platform.transform;
            var delta = root.rotation*Quaternion.Inverse(Quaternion.Euler(0,old.yaw,0));
            foreach (var child in PlatformFamily(platform).OfType<ItemNode>())
            {
                if (child.id == platform.id || !owner.TryGetNodeObject(child.id,out var view)) continue;
                view.transform.SetPositionAndRotation(root.position + delta*(child.transform.position-old.position),
                    delta*Quaternion.Euler(0,child.transform.yaw,0));
            }
            owner.SyncPlatformChain(owner.Session.Document,platform.id);
        }

        void CommitStructureTransform(SpatialNode selected, Vector3 position, Vector3 factor, float yaw)
        {
            try
            {
                if (selected is HouseBlockNode block)
                {
                    // A scale gizmo can translate its pivot to keep the opposite face fixed.
                    if(!Mathf.Approximately(factor.y,1f))position.y=block.transform.position.y;
                    owner.WithHouseSynchronization(houseId,()=>{
                        HouseStructureOperations.ApplyTransform(owner, block.id, position,
                            Vector3.Scale(block.dimensions, factor), yaw, manageFixtures: false);
                        fixtureCache.RestoreFloor(owner, houseId, block.floorIndex, true);
                        houseHandler.RefreshFloorCuts(houseId, block.floorIndex);
                    });
                }
                else if (selected is ItemNode item)
                {
                    owner.Session.Execute("Transform structure", doc =>
                    {
                        doc.SetWorld(item.id,new WorldPose(position,yaw,item.transform.scale));
                        var platform=(ItemNode)doc.Require(item.id);
                        platform.dimensions = Vector3.Scale(item.dimensions, factor);
                    });
                    houseHandler.RefreshFloorCuts(houseId, 0);
                }
                RefreshBuildingMode();
            }
            catch (Exception error)
            {
                owner.status.text = error.Message;
                owner.RestorePreview();
            }
        }

        string RemoveCaption(BuildingNode node)
        {
            if(node is HouseBlockNode)return GameText.Get("ui.deleteBlock");
            return owner.Session.Document.Children(node.id).Any() ? GameText.Get("HouseEditorUI.RemoveCaption") : GameText.Get("HouseEditorUI.RemoveCaption.2");
        }

        static void StyleRemove(Button button)
        {
            button.image.color=new Color32(247,228,216,255);
            button.GetComponentInChildren<Text>(true).color=new Color32(119,49,39,255);
        }

        void BuildSceneMenu()
        {
            sceneMenu=(RectTransform)new GameObject("构件操作",typeof(RectTransform),typeof(Image)).transform;
            sceneMenu.SetParent(houseTools.transform.parent,false);
            sceneMenu.GetComponent<Image>().color=paper;
            sceneTurn=MenuAction(GameText.Get("HouseEditorUI.TurnOrientation.2"),TurnOrientation);
            sceneBuild=MenuAction(GameText.Get("HouseEditorUI.Bind.8"),()=>
            {
                if(IsHousePlatform(owner.Session.Document.Find(selectedStructureId))) PlatformOutlineFeature.ToggleOutline();
                else AddUpperFloor();
            });
            sceneDelete=MenuAction(GameText.Get("ui.deleteBlock"),DeleteSelectedBlock);
            StyleRemove(sceneDelete);
            CloseSceneMenu();
        }

        Button MenuAction(string caption,Action run)
        {
            return IslandBuildingEditor.PaperButton(adjustTab,sceneMenu,caption,()=>
            {
                bool current=menuTarget!=null && menuTarget==selectedStructureId;
                CloseSceneMenu();
                if(current)run();
            });
        }

        void CloseSceneMenu()
        {
            menuTarget=null;
            if(sceneMenu)sceneMenu.gameObject.SetActive(false);
        }

        void OpenSceneMenu(Vector2 pointer)
        {
            CloseSceneMenu();
            if(!BuildingMode || entrySteps!=null || activeTab!=ActionTab.Edit || outlineHost!=null || HasActivePreview)return;
            var node=PickStructure(pointer);
            if(node==null)return;
            SelectNewStructure(node.id);
            var block=node as HouseBlockNode;
            var lower=block!=null ? Definition(block) as HouseBlockDefinition : null;
            bool platform=IsHousePlatform(node);
            sceneTurn.gameObject.SetActive(block!=null);
            sceneBuild.gameObject.SetActive(platform || (lower && lower.SupportsUpperFloor && UpperFloorBlock()));
            int y=5;
            if(sceneTurn.gameObject.activeSelf)
            {
                IslandBuildingEditor.TopLeft(sceneTurn,5,y,142,34);
                y+=38;
            }
            if(sceneBuild.gameObject.activeSelf)
            {
                IslandBuildingEditor.Caption(sceneBuild,platform ? GameText.Get("HouseEditorUI.BuildBuildingMode.9") : UpperCaption(block,lower));
                IslandBuildingEditor.TopLeft(sceneBuild,5,y,142,34);
                y+=38;
            }
            IslandBuildingEditor.Caption(sceneDelete,RemoveCaption(node));
            IslandBuildingEditor.TopLeft(sceneDelete,5,y+4,142,34);
            var parent=(RectTransform)sceneMenu.parent;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent,pointer,MenuCamera(),out var point))return;
            int height=y+43;
            IslandBuildingEditor.TopLeft(sceneMenu,Mathf.Clamp(point.x-parent.rect.xMin,0,Mathf.Max(0,parent.rect.width-152)),
                Mathf.Clamp(parent.rect.yMax-point.y,0,Mathf.Max(0,parent.rect.height-height)),152,height);
            menuTarget=node.id;
            sceneMenu.SetAsLastSibling();
            sceneMenu.gameObject.SetActive(true);
        }

        Camera MenuCamera()
        {
            var canvas=sceneMenu.GetComponentInParent<Canvas>();
            return canvas.renderMode==RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        }

        BuildingNode PickStructure(Vector2 pointer)
        {
            var ray=owner.sceneCamera.ScreenPointToRay(pointer);
            BuildingNode node=null;
            foreach(var hit in Physics.RaycastAll(ray,2000,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore).OrderBy(h=>h.distance))
            {
                var view=hit.collider.GetComponentInParent<NodeView>();
                var candidate=view?owner.Session.Document.Find(view.Id):null;
                if(candidate==null)continue;
                if(candidate.id!=houseId && !owner.Session.Document.IsInside(candidate.id,houseId))return null;
                if(candidate is HouseBlockNode || candidate is ItemNode){node=candidate;break;}
            }
            if(node==null)return null;
            var block=node as HouseBlockNode;
            if(node is ItemNode item)
            {
                var definition=owner.catalog.Find(item.itemId);
                if((item.parentId==houseId || IsHousePlatform(item))&&definition&&definition.HasTag("structure")&&definition.supportsStructuralPlacement)
                {
                    return item;
                }
                if(!definition||!definition.HasTag("wall-mounted")||!owner.TryGetNodeObject(item.id,out var root))return null;
                HouseVisualPart wall=null;
                foreach(var source in root.GetComponentsInChildren<RuntimeNegativeSpace>(true))
                {
                    var candidate=source.Target?source.Target.GetComponent<HouseVisualPart>():null;
                    if(candidate&&candidate.kind==HouseVisualPartKind.Wall){wall=candidate;break;}
                }
                if(!wall)HouseWallPlacement.TryFindWall(owner,item,root.transform,out wall);
                var wallNode=wall?wall.GetComponentInParent<NodeView>():null;
                block=wallNode?owner.Session.Document.Find(wallNode.Id) as HouseBlockNode:null;
            }
            return block?.parentId==houseId ? block : null;
        }

        void SelectBlockAt(Vector2 pointer)
        {
            var node=PickStructure(pointer);
            if(node!=null && (node.id!=selectedStructureId || activeTab!=ActionTab.Edit || treeOpen))SelectNewStructure(node.id);
        }
        void LateUpdate()
        {
            if(!owner||!BuildingMode||entrySteps!=null)return;
            if(refreshRequested){refreshRequested=false;BuildBuildingMode();}
            if(!owner.transformHandles||!BuildingMode)return;
            if(outlineHost==null&&pendingDefinition==null&&activeTab==ActionTab.Edit&&owner.Session.Document.Find(selectedStructureId) is SpatialNode selected&&owner.TryGetNodeObject(selectedStructureId,out var root))
            {
                bool room = selected is HouseBlockNode;
                owner.transformHandles.Refresh(owner.sceneCamera, root.transform, selected.HasPart<PlatformPart>() ? HandleScaleMode.Deck : SelectionTransformHandles.ModeFor(selected),
                    useWallBounds: room, rendererFilter: room ? IsWallRenderer : (Func<Renderer,bool>)null,
                    enableRotation: true, revealOnApproach: true);
            }
            else owner.transformHandles.Refresh(null,null);
        }
        static bool IsWallRenderer(Renderer renderer){var part=renderer.GetComponent<HouseVisualPart>();return part&&(part.kind==HouseVisualPartKind.Wall||part.kind==HouseVisualPartKind.Support);}
        void SetRoofHandle(HouseBlockNode node,BuildingPartKind kind,int side,float value)
        {
            if(kind==BuildingPartKind.ConeRoof)
            {
                if(side>0)node.coneHeightMultiplier=value;
                else node.coneRadiusScale=value;
            }
            else if(side==HouseBlockView.LeftEdgeHandle)node.leftExtension=value;
            else if(side==HouseBlockView.RightEdgeHandle)node.rightExtension=value;
            else if(side==HouseBlockView.FrontEdgeHandle)node.frontExtension=value;
            else if(side==HouseBlockView.BackEdgeHandle)node.backExtension=value;
            else if(side==HouseBlockView.DropHandle)node.frameEaveOffset=value;
            else if(side==HouseBlockView.RiseHandle)node.ridgeRise=value;
            else if(side==HouseBlockView.OverhangHandle)node.ridgeOverhang=value;
            else if(side>0)node.frontEave=value;
            else node.backEave=value;
        }

        static readonly int[] flatPavilionHandles={HouseBlockView.LeftEdgeHandle,HouseBlockView.RightEdgeHandle,HouseBlockView.FrontEdgeHandle,HouseBlockView.BackEdgeHandle};
        static readonly int[] ridgeHandles={HouseBlockView.RiseHandle,HouseBlockView.LeftEdgeHandle,HouseBlockView.RightEdgeHandle,HouseBlockView.FrontEdgeHandle,HouseBlockView.BackEdgeHandle,-1,1};
        static readonly int[] endHandles={-1,1}, balconyHandles={-1,1,HouseBlockView.LeftEdgeHandle,HouseBlockView.RightEdgeHandle};
        static readonly int[] frameHandles={HouseBlockView.DropHandle,HouseBlockView.FrontEdgeHandle,HouseBlockView.BackEdgeHandle,-1,1};
        static int[] RoofHandles(HouseBlockView view)=>view.flatRoof || view.openPavilion && view.roofHeight==0 ? flatPavilionHandles : view.Definition.IsFrame ? frameHandles : view.RoofShape==BuildingPartKind.AdjustableRidgeRoof ? ridgeHandles :
            view.RoofShape==BuildingPartKind.Balcony ? balconyHandles : endHandles;
        static Vector3 HandleAxis(HouseBlockView view,int handle)
        {
            if(handle==HouseBlockView.LeftEdgeHandle)return Vector3.left;
            if(handle==HouseBlockView.RightEdgeHandle)return Vector3.right;
            if(handle==HouseBlockView.FrontEdgeHandle)return Vector3.forward;
            if(handle==HouseBlockView.BackEdgeHandle)return Vector3.back;
            if(handle==HouseBlockView.DropHandle)return view.DropAxis;
            if(handle==HouseBlockView.RiseHandle)return Vector3.up*view.roofHeight;
            if(handle==HouseBlockView.OverhangHandle)return Vector3.right;
            if(view.RoofShape==BuildingPartKind.ConeRoof)return handle>0 ? Vector3.up*view.roofHeight : view.BaseEaveOffset();
            return Vector3.forward*handle;
        }
        static bool IsDraggableEdge(HouseBlockView view,int side)=>view.RoofShape==BuildingPartKind.Balcony || side==HouseBlockView.LeftEdgeHandle || side==HouseBlockView.RightEdgeHandle || side==HouseBlockView.FrontEdgeHandle || side==HouseBlockView.BackEdgeHandle;
        static bool IsGableEdge(HouseBlockView view,int side) =>
            view.roofHeight>0 && (side==HouseBlockView.FrontEdgeHandle || side==HouseBlockView.BackEdgeHandle) &&
            (view.RoofShape==BuildingPartKind.AdjustableRidgeRoof || view.Definition.IsFrame);

        static void EdgeSegment(HouseBlockView view,HouseBlockNode node,int side,int segment,out Vector3 a,out Vector3 b)
        {
            if(!IsGableEdge(view,side)){view.HandleEdge(side,node,out a,out b);return;}
            view.HandleEdge(side,node,out var left,out var right);
            a=segment==0?left:right;
            if(view.openPavilion)a.x=Mathf.Clamp(a.x,-view.width*.5f,view.width*.5f);
            b=view.Handle(side==HouseBlockView.FrontEdgeHandle?1:-1,node);
        }

        internal bool CapturesDrag(Vector2 pixel)
        {
            if(HasActivePreview)return true;
            if(outlineHost!=null)return roomOutlineTool?.Hits(pixel)==true || outlineTool?.Hits(pixel)==true;
            if(activeTab!=ActionTab.Edit || pendingDefinition!=null || selectedStructureId==null)return false;
            if(owner.transformHandles && owner.transformHandles.HitHandle(pixel))return true;
            if(owner.Session.Document.Find(selectedStructureId) is not HouseBlockNode block ||
                !HasShapeHandles(block) || !owner.TryGetNodeObject(selectedStructureId,out var root))return false;
            var view=root.GetComponentInChildren<HouseBlockView>();
            return view && PickRoofHandle(view,block,pixel)!=0;
        }

        int PickRoofHandle(HouseBlockView view,HouseBlockNode node,Vector2 pointer)
        {
            var camera=owner.sceneCamera;
            var handles=owner.transformHandles;
            float transformPoint=handles ? handles.NearestPointDistance(pointer) : float.PositiveInfinity;
            float pointDistance=IslandPointer.HitRadius(12f), lineDistance=IslandPointer.HitRadius(24f);
            int pointHandle=0,lineHandle=0;
            void ConsiderPoint(Vector3 local,int side)
            {
                float distance=CurveScreenHandles.Distance(camera,view.transform.TransformPoint(local),pointer);
                if(distance<pointDistance){pointDistance=distance;pointHandle=side;}
            }
            foreach(int side in RoofHandles(view))
            {
                var local=view.Handle(side,node);
                if(IsDraggableEdge(view,side))
                {
                    for(int segment=0;segment<(IsGableEdge(view,side)?2:1);segment++)
                    {
                        EdgeSegment(view,node,side,segment,out var a,out var b);
                        ConsiderPoint((a+b)*.5f,side);
                        var start=camera.WorldToScreenPoint(view.transform.TransformPoint(a));
                        var end=camera.WorldToScreenPoint(view.transform.TransformPoint(b));
                        if(start.z<=0 || end.z<=0)continue;
                        Vector2 edge=(Vector2)(end-start);
                        float t=Mathf.Clamp01(Vector2.Dot(pointer-(Vector2)start,edge)/Mathf.Max(.001f,edge.sqrMagnitude));
                        float distance=Vector2.Distance(pointer,(Vector2)start+t*edge);
                        if(distance<lineDistance){lineDistance=distance;lineHandle=side;}
                    }
                }
                else if(side>=HouseBlockView.RiseHandle)
                {
                    float distance=CurveScreenHandles.ArrowDistance(camera,view.transform.TransformPoint(local),
                        view.transform.TransformVector(HandleAxis(view,side)),pointer);
                    if(distance<12f && distance<lineDistance){lineDistance=distance;lineHandle=side;}
                }
                else ConsiderPoint(local,side);
            }
            if(transformPoint<=12f && transformPoint<=pointDistance)return 0;
            return pointHandle!=0 ? pointHandle : lineHandle;
        }

        bool BeginRoofHandle(HouseBlockView view,HouseBlockNode node,Vector2 pointer)
        {
            int best=PickRoofHandle(view,node,pointer);
            if(best==0)return false;
            bool cone=view.RoofShape==BuildingPartKind.ConeRoof;
            var unit=HandleAxis(view,best);
            var vector=view.transform.TransformVector(unit);
            eaveAxis=vector.normalized;
            eaveUnit=Mathf.Max(.001f,vector.magnitude);
            if(view.flatRoof || (view.RoofShape==BuildingPartKind.AdjustableRidgeRoof && !view.Definition.IsFrame) ||
                (view.Definition.IsFrame && (best==-1 || best==1)) || (cone && best>0))
                eaveUnit=unit.magnitude*node.transform.scale;
            var anchor=view.transform.TransformPoint(view.Handle(best,node));
            var ray=owner.sceneCamera.ScreenPointToRay(pointer);
            var normal=Vector3.ProjectOnPlane(ray.direction,eaveAxis);
            axialPixelScale=0;
            if(normal.sqrMagnitude<.025f)
            {
                // An axis pointing into the camera has almost no projected length.
                var pixel=owner.sceneCamera.WorldToScreenPoint(anchor);
                axialPixelScale=Vector3.Distance(anchor,owner.sceneCamera.ScreenToWorldPoint(pixel+Vector3.up));
                eaveScreenStart=pointer;
            }
            else
            {
                eavePlane=new Plane(normal.normalized,anchor);
                if(!eavePlane.Raycast(ray,out float hit))return true;
                eaveHit=ray.GetPoint(hit);
            }
            eaveSide=best;
            eaveStart=eavePreview=best==HouseBlockView.FrontEdgeHandle?node.frontExtension:best==HouseBlockView.BackEdgeHandle?node.backExtension:best==HouseBlockView.LeftEdgeHandle ? node.leftExtension : best==HouseBlockView.RightEdgeHandle ? node.rightExtension : best==HouseBlockView.DropHandle ? node.frameEaveOffset : best==HouseBlockView.RiseHandle ? node.ridgeRise : best==HouseBlockView.OverhangHandle ? node.ridgeOverhang : cone ? (best>0 ? node.coneHeightMultiplier : node.coneRadiusScale) : best>0 ? node.frontEave : node.backEave;
            eaveSnapMatched=false;
            eaveDragging=true;
            if(cone)view.GetComponentInParent<HouseRoomConnectivity>()?.SetInteractiveCone(node.id,true);
            return true;
        }

        void PreviewRoofHandle(HouseBlockView view,HouseBlockNode current,Vector2 pointer)
        {
            bool cone=view.RoofShape==BuildingPartKind.ConeRoof;
            bool ridge=view.RoofShape==BuildingPartKind.AdjustableRidgeRoof;
            float travel;
            if(axialPixelScale>0)
            {
                var delta=pointer-eaveScreenStart;
                travel=(cone && eaveSide<0 || eaveSide==HouseBlockView.OverhangHandle ? delta.x : delta.y)*axialPixelScale;
            }
            else
            {
                var ray=owner.sceneCamera.ScreenPointToRay(pointer);
                if(!eavePlane.Raycast(ray,out float distance))return;
                travel=Vector3.Dot(ray.GetPoint(distance)-eaveHit,eaveAxis);
            }
            eaveSnapMatched=false;
            if(!cone && eaveSide<HouseBlockView.RiseHandle && owner.AutoAlignmentEnabled)
            {
                var start=view.transform.TransformPoint(view.Handle(eaveSide,current));
                var snapped=owner.AlignOnGround(start+travel*eaveAxis,current.id,false,direction:eaveAxis);
                travel=Vector3.Dot(snapped-start,eaveAxis);
                eaveSnapMatched=owner.HasAlignmentMatch;
            }
            float min=cone ? (eaveSide>0 ? .1f : HouseBlockNode.MinConeRadiusScale) : ridge ? -5f : 0f;
            float max=cone ? (eaveSide>0 ? 8f : HouseBlockNode.MaxConeRadiusScale) : 5f;
            if(eaveSide==HouseBlockView.LeftEdgeHandle || eaveSide==HouseBlockView.RightEdgeHandle)
            {
                min=ridge ? -view.sideEave : 0;
                max=5f+min;
            }
            if(eaveSide==HouseBlockView.RiseHandle){min=.1f;max=8f;}
            if(eaveSide==HouseBlockView.OverhangHandle){min=0f;max=5f;}
            if(eaveSide==HouseBlockView.DropHandle)
            {
                min=Mathf.Max(-10,-view.MaxRetract);
                max=10;
            }
            if(eaveSide==HouseBlockView.FrontEdgeHandle || eaveSide==HouseBlockView.BackEdgeHandle){min=view.flatRoof?0:-current.ridgeOverhang;max=5;if(view.Definition.IsFrame)travel*=current.dimensions.z;}
            bool ridgeEnd=(ridge || view.Definition.IsFrame) && (eaveSide==-1 || eaveSide==1);
            float requested=eaveStart+(ridgeEnd ? -travel : travel)/eaveUnit;
            float value=Mathf.Clamp(requested,min,max);
            eaveSnapMatched &= requested==value;
            if(value==eavePreview)return;
            eavePreview=value;
            var preview=(HouseBlockNode)current.Copy();
            SetRoofHandle(preview,view.RoofShape,eaveSide,value);
            view.Sync(preview);
        }

        bool eaveSnapMatched;

        void FinishRoofHandle(HouseBlockView view,HouseBlockNode current)
        {
            eaveDragging=false;
            view.GetComponentInParent<HouseRoomConnectivity>()?.SetInteractiveCone(current.id,false);
            if(eavePreview!=eaveStart)
                owner.Session.Execute(GameText.Get("HouseEditorUI.FinishRoofHandle"),doc=>SetRoofHandle((HouseBlockNode)doc.Require(current.id),view.RoofShape,eaveSide,eavePreview));
            RefreshBuildingMode();
        }

        void OnGUI()
        {
            if(Event.current.type==EventType.Repaint && PlatformOutlineFeature.DrawOutline()) return;
            if(Event.current.type!=EventType.Repaint||!BuildingMode||activeTab!=ActionTab.Edit||pendingDefinition!=null||!(owner.Session.Document.Find(selectedStructureId) is HouseBlockNode node)||!HasShapeHandles(node)||!owner.TryGetNodeObject(selectedStructureId,out var root))return;
            var view=root.GetComponentInChildren<HouseBlockView>();if(!view)return;
            var preview=eaveDragging ? view.MaterialState : node;
            bool cone=view.RoofShape==BuildingPartKind.ConeRoof;
            foreach(int side in RoofHandles(view))
            {
                bool active=eaveDragging && side==eaveSide;
                var world=view.transform.TransformPoint(view.Handle(side,preview));
                var color=active ? (eaveSnapMatched ? SelectionTransformHandles.SnapColor : Color.white) : cone && side<0 ? new Color(1f,.71f,.22f) : new Color(.59f,.72f,1f);
                if(IsDraggableEdge(view,side))
                {
                    for(int segment=0;segment<(IsGableEdge(view,side)?2:1);segment++)
                    {
                        EdgeSegment(view,preview,side,segment,out var a,out var b);
                        var p=owner.sceneCamera.WorldToScreenPoint(view.transform.TransformPoint(a));
                        var q=owner.sceneCamera.WorldToScreenPoint(view.transform.TransformPoint(b));
                        if(p.z<=0 || q.z<=0)continue;
                        Vector2 start=new(p.x,Screen.height-p.y),end=new(q.x,Screen.height-q.y);
                        var matrix=GUI.matrix;var tint=GUI.color;
                        GUI.color=new Color(color.r,color.g,color.b,active?.8f:.55f);GUIUtility.RotateAroundPivot(Mathf.Atan2(end.y-start.y,end.x-start.x)*Mathf.Rad2Deg,start);
                        GUI.DrawTexture(new Rect(start.x,start.y-5,Vector2.Distance(start,end),10),Texture2D.whiteTexture);
                        GUI.matrix=matrix;GUI.color=tint;
                        CurveScreenHandles.Draw(owner.sceneCamera,view.transform.TransformPoint((a+b)*.5f),color,active?9f:6f);
                    }
                }
                else if(side>=HouseBlockView.RiseHandle)
                    CurveScreenHandles.DrawArrow(owner.sceneCamera,world,view.transform.TransformVector(HandleAxis(view,side)),
                        active ? Color.white : side==HouseBlockView.RiseHandle ? new Color(.48f,.95f,.7f) : new Color(1f,.73f,.27f));
                else if(view.RoofShape==BuildingPartKind.AdjustableRidgeRoof)
                    CurveScreenHandles.Draw(owner.sceneCamera,world,active ? Color.white : new Color(1f,.73f,.27f),active?10f:8f);
                else if(cone)CurveScreenHandles.Draw(owner.sceneCamera,world,color,active ? 10f : 7f);
                else CurveScreenHandles.DrawOnApproach(owner.sceneCamera,world,color,12f,active);
            }
        }
        void OnDisable(){ScopeFinishesFeature.EndCeilingView();EndBuildingMode();}
        internal GameObject dockPage;

        internal Vector2 lastDockSize;

        internal HouseMaterialPalette palette;
        internal readonly List<Button> materialCards=new(), surfaceTabs=new(), paints=new();
        internal readonly Dictionary<string,Sprite> sampleSprites=new();
        internal HouseMaterialSlot[] slots=Array.Empty<HouseMaterialSlot>();
        internal string slotId, materialBlock;
        internal bool wheelOpen;
        internal static readonly Color Rim=new Color32(190,180,153,255), PaperFace=new Color32(246,237,215,255),
            SeaInk=new Color32(43,90,84,255), SelectedFace=new Color32(219,232,214,255);
        internal static readonly (string key,Color32 color)[] Pigments={
            ("HouseEditorUI.Materials.HouseEditorUI",new Color32(239,225,195,255)), ("HouseEditorUI.Materials.HouseEditorUI.2",new Color32(215,177,112,255)),
            ("HouseEditorUI.Materials.HouseEditorUI.3",new Color32(195,112,85,255)), ("HouseEditorUI.Materials.HouseEditorUI.4",new Color32(123,145,111,255)),
            ("HouseEditorUI.Materials.HouseEditorUI.5",new Color32(90,153,151,255)), ("HouseEditorUI.Materials.HouseEditorUI.6",new Color32(86,116,145,255)),
            ("HouseEditorUI.Materials.HouseEditorUI.7",new Color32(80,79,76,255))
        };
        internal static string ChoiceName(RoofMaterialOption option)=>string.IsNullOrWhiteSpace(option.displayName) ? option.id : option.displayName;
        internal static string SlotName(HouseMaterialSlot slot)=>string.IsNullOrWhiteSpace(slot.displayName) ? slot.id : slot.displayName;
        internal string outlineHost;
        internal OutlineEditTool outlineTool;
        internal HouseOutlineTool roomOutlineTool;
        internal bool CanDeleteOutline => roomOutlineTool?.CanDelete ?? (outlineTool?.CanDeleteSelection==true);

        internal bool EditingCurve=>outlineHost!=null;
        internal bool CanEditCurve
        {
            get
            {
                if(!BuildingMode || entrySteps!=null || treeOpen || activeTab==ActionTab.Add || selectedStructureId==null)return false;
                var node=owner.Session.Document.Find(selectedStructureId);
                if(node is HouseBlockNode block)return Definition(block) is HouseBlockDefinition { IsFrame:false };
                return IsHousePlatform(node) && node.HasPart<OutlinePart>();
            }
        }

        internal void ShowCurveDetails()
        {
            StepBack();
        }

        internal void ToggleCurvePage()
        {
            if(!CanEditCurve || HasActivePreview)return;
            CloseSceneMenu();
            MaterialsFeature.PreviewColor(null);
            eaveMode=false;
            activeTab=ActionTab.Edit;
            PlatformOutlineFeature.ToggleOutline();
        }
        internal Button houseBrush,floorBrush;
        internal RectTransform scopeCard;
        internal Transform pickerHome;
        internal RectTransform houseDetails;
        internal float closedCardHeight;
        internal string scopeId;
        internal HouseBlockNode scopeDraft;
        internal bool ScopeOpen=>scopeDraft!=null;
        internal bool HouseFinishesOpen=>ScopeOpen && scopeCard==houseTools.transform;

        internal void CloseScope()
        {
            ScopeFinishesFeature.EndCeilingView();
            if(!ScopeOpen)return;
            scopeDraft=null;scopeId=null;
            palette.materialPage.gameObject.SetActive(false);
            palette.materialPage.SetParent(pickerHome,false);
            if(scopeCard==houseTools.transform)
            {
                palette.materialPage.localScale=Vector3.one;
                dockPage=null;
                houseTools.SetActive(false);
            }
            else
            {
                float detailsHeight=scopeCard==houseBrush.transform.parent && houseDetails && houseDetails.gameObject.activeSelf ? houseDetails.rect.height : 0;
                scopeCard.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,closedCardHeight+detailsHeight);
            }
            scopeCard=null;wheelOpen=false;materialBlock=null;
            houseBrush.image.color=floorBrush.image.color=idleFill;
        }

        internal void ToggleHouseFinishes()
        {
            if(BuildingMode || owner.Session.Document.Find(owner.SelectedId) is not (HouseNode or HouseFloorNode {index:>=0}))return;
            if(HouseFinishesOpen){CloseScope();return;}
            CloseScope();
            houseTools.SetActive(true);
            dockPage=palette.materialPage.gameObject;
            ScopeFinishesFeature.OpenScope((RectTransform)houseTools.transform);
        }
    }
}
