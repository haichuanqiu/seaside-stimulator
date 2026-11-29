using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using CoralBayNext.Model.Buildings;
using CoralBayNext.Model;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
namespace CoralBayNext.Presentation
{
    public sealed partial class HouseEditorUI : SpecialEditorUIView
    {
        [Header("Selection colors")]
        [SerializeField] Color ink = new Color32(38,65,62,255), paper = new Color32(250,243,222,255);
        [SerializeField] Color selectedFill = new Color32(244,204,134,255), idleFill = new Color32(36,85,81,255);
        public GameObject floorBar;
        [SerializeField] GameObject floorActions;
        [SerializeField] Button houseHierarchy, floorHierarchy, furnishFloor;
        internal void ShowFloorActions(bool selected) => floorActions.SetActive(selected && !BuildingMode);
        public Text houseLabel,currentFloorLabel;
        public Button selectHouse,nextFloor;
        public Button toggleObstructingWalls;
        public Button enterBuildingMode,exitBuildingMode,addStructure,adjustTab,replaceTab,selectStructure;
        public Button stackFloor;
        [SerializeField] Button turnOrientation;
        Button editPlatformOutline, deletePlatform;
        // The fixture cache lives only for this edit session. Follow the same undo edges as
        // the geometry so a later resize still restores fixtures against their original wall.
        readonly Dictionary<(int before, int after), (string block, int degrees)> orientationEdits = new();
        int previousFixtureState;
        void ObserveFixtureState()
        {
            int state = owner.Session.StateId;
            if (orientationEdits.TryGetValue((previousFixtureState, state), out var turn))
                fixtureCache.Reframe(turn.block, turn.degrees);
            previousFixtureState = state;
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
                owner.status.text = "转向后尺寸超出体块范围。";
                return;
            }
            int before = owner.Session.StateId;
            owner.Session.Execute("转向 90°", doc =>
            {
                var next = (HouseBlockNode)doc.Require(block.id);
                next.dimensions = new Vector3(x, size.y, z);
                next.transform.yaw = Mathf.Repeat(block.transform.yaw + 90f, 360f);
            });
            int after = owner.Session.StateId;
            orientationEdits[(before, after)] = (block.id, 90);
            orientationEdits[(after, before)] = (block.id, -90);
            fixtureCache.Reframe(block.id, 90);
            houseHandler.RefreshFloorCuts(houseId, block.floorIndex);
            owner.status.text = "已转向 90°，占地保持原样。";
            RefreshBuildingMode();
        }
        [SerializeField] Toggle gridSnap;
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
        IslandBuildingEditor owner;
        HouseBuildingHandler houseHandler;
        HouseFloorNavigation navigation;
        string houseId, selectedStructureId;
        readonly HouseFixtureEditCache fixtureCache=new HouseFixtureEditCache();
        string cacheBlockId;
        bool hierarchyWasVisible,defaultToolsWereVisible;
        bool refreshRequested,refreshing;
        IEnumerator<int> entrySteps;
        bool structureViewActive;
        string pendingDefinition;
        enum ActionTab { Edit, Replace, Add }
        ActionTab activeTab = ActionTab.Edit;
        InputField[] editFields;
        bool eaveMode,handleDragging,handleChanged,eaveDragging; int eaveSide; float eaveStart,eavePreview; Vector3 eaveHit,eaveAxis; Plane eavePlane; Transform handleTarget; Vector3 handleStartScale;
        public bool BuildingMode => houseId!=null;
        enum HighlightMode { Selected, Unselected, Off }
        HighlightMode highlightMode;

        IEnumerable<BuildingNode> EditableStructures() =>
            owner.Session.Document.Children(houseId).Where(node => node is HouseBlockNode || node is ItemNode)
                .SelectMany(PlatformFamily);

        IEnumerable<BuildingNode> PlatformFamily(BuildingNode node)
        {
            yield return node;
            if (node is not ItemNode { IsSeaPlatform:true }) yield break;
            foreach (var child in owner.Session.Document.Children(node.id).OfType<ItemNode>().Where(p=>p.IsSeaPlatform))
                foreach (var entry in PlatformFamily(child)) yield return entry;
        }

        bool IsHousePlatform(BuildingNode node)
        {
            while (node is ItemNode { IsSeaPlatform:true })
            {
                if (node.parentId == houseId) return true;
                node = owner.Session.Document.Find(node.parentId);
            }
            return false;
        }

        internal IEnumerable<Transform> HighlightedStructures()
        {
            if (!BuildingMode || entrySteps != null || highlightMode == HighlightMode.Off) yield break;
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
                HighlightMode.Selected => "高亮：选中",
                HighlightMode.Unselected => "高亮：未选中",
                _ => "高亮：关闭"
            };
        }
        internal bool IsEditingStructure(string id)=>houseId==id;
        public bool HasActivePreview=>handleDragging||eaveDragging||outlineTool?.Dragging==true;
        public override void Bind(IslandBuildingEditor owner,SpecialBuildingHandler handler)
        {
            this.owner=owner;houseHandler=(HouseBuildingHandler)handler;navigation=houseHandler.houseNavigation;
            navigation.bar=floorBar;navigation.houseLabel=houseLabel;navigation.currentFloorLabel=currentFloorLabel;
            navigation.selectHouse=selectHouse;navigation.nextFloor=nextFloor;navigation.toggleObstructingWalls=toggleObstructingWalls;navigation.BindUI();
            structurePanel.SetActive(false);structureRowTemplate.gameObject.SetActive(false);replacementPanel.SetActive(false);replacementRowTemplate.gameObject.SetActive(false);additionPanel.SetActive(false);additionRowTemplate.gameObject.SetActive(false);
            enterBuildingMode.onClick.AddListener(BeginBuildingMode);
            houseHierarchy.onClick.AddListener(owner.hierarchyToggle.onClick.Invoke);
            floorHierarchy.onClick.AddListener(owner.hierarchyToggle.onClick.Invoke);
            furnishFloor.onClick.AddListener(owner.replaceToggle.onClick.Invoke);
            exitBuildingMode.onClick.AddListener(EndBuildingModeAndSelectFirstFloor);
            adjustTab.onClick.AddListener(()=>{activeTab=ActionTab.Edit;RefreshBuildingMode();});replaceTab.onClick.AddListener(()=>{activeTab=ActionTab.Replace;RefreshBuildingMode();});
            generalAdjustment.Bind(this);
            if (highlightModeButton) highlightModeButton.onClick.AddListener(CycleHighlight);
            houseTools.SetActive(false);selectStructure.onClick.AddListener(()=>{pendingDefinition=null;eaveMode=false;activeTab=ActionTab.Edit;RefreshBuildingMode();});
            addStructure.onClick.AddListener(()=>{pendingDefinition=DefaultBlock()?.id;eaveMode=false;activeTab=ActionTab.Add;owner.status.text="选择体块类型，然后点击平台或现有体块顶部放置。Esc 返回选择。";RefreshBuildingMode();});
            editPlatformOutline=Instantiate(turnOrientation,turnOrientation.transform.parent,false);
            editPlatformOutline.name="Edit platform outline";
            editPlatformOutline.onClick.AddListener(ToggleOutline);
            editPlatformOutline.gameObject.SetActive(false);
            deletePlatform=Instantiate(stackFloor,stackFloor.transform.parent,false);
            deletePlatform.name="Delete platform";
            deletePlatform.GetComponentInChildren<Text>(true).text="删除平台";
            deletePlatform.onClick.AddListener(DeleteSelectedBlock);
            deletePlatform.gameObject.SetActive(false);
            turnOrientation.onClick.AddListener(TurnOrientation);
            if(stackFloor){stackFloor.onClick.AddListener(AddUpperFloor);stackFloor.gameObject.SetActive(false);}
        }
        public override void SetSelected(bool selected)
        {
            if(BuildingMode&&(!selected||owner.SelectedId!=houseId))EndBuildingMode();
            base.SetSelected(selected&&!BuildingMode);enterBuildingMode.gameObject.SetActive(selected&&!BuildingMode);
        }
        void BeginBuildingMode()
        {
            if(BuildingMode || !(owner.Session?.Document.Find(owner.SelectedId) is HouseNode house))return;
            var document = owner.Session.Document;
            previousFixtureState = owner.Session.StateId;
            owner.Session.Changed += ObserveFixtureState;
            fixtureCache.Clear();
            activeTab = ActionTab.Edit;
            var core = document.Children(house.id).OfType<HouseBlockNode>().FirstOrDefault(block => block.coreOnly);
            houseId=house.id;selectedStructureId=core?.id;var defaultTools=owner.group.transform.parent.gameObject;defaultToolsWereVisible=defaultTools.activeSelf;defaultTools.SetActive(false);houseTools.SetActive(true);hierarchyWasVisible=owner.hierarchyToggle.gameObject.activeSelf;owner.hierarchyToggle.gameObject.SetActive(false);navigation.ResetContext();
            owner.inventoryPanel.SetActive(false);owner.hierarchyPanel.SetActive(false);owner.replacePanel.SetActive(false);
            owner.status.text="正在准备房屋结构…";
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
            owner.status.text="点击体块调整；新增选择类型后点击平台。Ctrl+Z 撤销，Delete 删除，Esc 返回。";
            RefreshBuildingMode();
        }
        void EndBuildingModeAndSelectFirstFloor()
        {
            var completedHouse=houseId;EndBuildingMode();
            if(owner.Session?.Document.Find(completedHouse) is HouseNode)owner.SelectNode(completedHouse);else owner.RefreshSelection();
        }
        BuildingDefinition Definition(BuildingNode node)=>owner.FindDefinition(node is ItemNode item?item.itemId:node is HouseBlockNode block?block.definitionId:null);
        System.Collections.Generic.IEnumerable<HouseBlockDefinition> AvailableBlocks()=>owner.GetComponent<HouseBlockBuildingHandler>().catalog.Creatable.Where(owner.Available).OfType<HouseBlockDefinition>();
        void Row(string label,Action action,bool selected=false, bool replacement=false, bool addition=false)
        {
            var row=Instantiate(addition?additionRowTemplate:replacement?replacementRowTemplate:structureRowTemplate,addition?additionContent:replacement?replacementContent:structureContent,false);row.text=label;row.gameObject.SetActive(true);
            var button=row.GetComponent<Button>();button.interactable=action!=null;if(action!=null)button.onClick.AddListener(()=>action());
            row.color=ink;
            row.fontStyle = selected || action == null ? FontStyle.Bold : FontStyle.Normal;
            var background = row.GetComponentInChildren<Image>(true);
            if (background) background.enabled = selected;
        }
        public void RefreshBuildingMode(){if(BuildingMode)refreshRequested=true;}
        void Choice(BuildingDefinition definition,Action action,bool selected=false)
        {
            var parent=activeTab==ActionTab.Add?additionContent:replacementContent;
            var card=Instantiate(owner.itemChoicePrefab,parent,false);
            card.Bind(definition,action);
            if (selected)
            {
                var colors = card.button.colors;
                colors.normalColor = colors.selectedColor = new Color(.65f, 1f, .92f);
                card.button.colors = colors;
            }
            card.gameObject.SetActive(true);
        }
        void BuildBuildingMode()
        {
            if(!BuildingMode||refreshing)return;
            refreshing=true;try{
            if(owner.SelectedId!=houseId||!(owner.Session?.Document.Find(houseId) is HouseNode house)){EndBuildingMode();return;}
            floorBar.SetActive(false);structurePanel.SetActive(true);
            owner.hierarchyPanel.SetActive(false);owner.replacePanel.SetActive(false);
            structureTitle.text="房屋结构 · 点击选择";
            foreach(Transform child in structureContent)if(child!=structureRowTemplate.transform){child.gameObject.SetActive(false);Destroy(child.gameObject);}
            Row(house.name,()=>{if(selectedStructureId!=null){cacheBlockId=null;}selectedStructureId=null;RefreshBuildingMode();},selectedStructureId==null);
            var nodes = EditableStructures().ToArray();
            Row("建筑体块",null);
            bool platformHeading=false;
            foreach(var node in nodes.OrderBy(n=>n is ItemNode ? 1 : 0).ThenBy(n=>n is HouseBlockNode b?b.floorIndex:int.MaxValue))
            {
                if(node is ItemNode&&!platformHeading){Row("海上平台",null);platformHeading=true;}
                var id=node.id;var isBlock=node is HouseBlockNode;
                var label=node is HouseBlockNode item?$"{item.floorIndex+1}层 · {node.name}":node.name;
                int depth = 1;
                for (var p = owner.Session.Document.Find(node.parentId); p is ItemNode { IsSeaPlatform:true }; p = owner.Session.Document.Find(p.parentId)) depth++;
                Row(new string(' ',4*depth)+label,()=>{if(selectedStructureId!=id){cacheBlockId=isBlock?id:null;}selectedStructureId=id;pendingDefinition=null;activeTab=ActionTab.Edit;eaveMode=false;RefreshBuildingMode();},selectedStructureId==id);
            }
            if (activeTab == ActionTab.Edit && IsHousePlatform(owner.Session.Document.Find(selectedStructureId)))
            {
                Row("＋ 新建子平台", AddChildPlatform);

            }
            bool coreOnly = nodes.OfType<HouseBlockNode>().Any(block => block.coreOnly);
            addStructure.gameObject.SetActive(true);
            var selected=nodes.FirstOrDefault(n=>n.id==selectedStructureId);
            replaceTab.gameObject.SetActive(selected is HouseBlockNode||!coreOnly);
            var stackBlock=selected as HouseBlockNode;
            var stackDefinition=stackBlock!=null?owner.FindDefinition(stackBlock.definitionId) as HouseBlockDefinition:null;
            bool editingPlatform=activeTab==ActionTab.Edit && IsHousePlatform(selected);
            editPlatformOutline.gameObject.SetActive(editingPlatform);
            deletePlatform.gameObject.SetActive(editingPlatform);
            editPlatformOutline.GetComponentInChildren<Text>(true).text=outlineHost!=null && outlineHost==selectedStructureId ? "完成轮廓编辑" : "编辑平台轮廓";
            turnOrientation.gameObject.SetActive(activeTab == ActionTab.Edit && stackDefinition);
            if (stackDefinition)
                turnOrientation.GetComponentInChildren<Text>(true).text = stackDefinition.id == "house-block-ridge" ? "屋脊转向 90°" : "体块转向 90°";
            if(stackFloor)stackFloor.gameObject.SetActive(activeTab==ActionTab.Edit&&stackDefinition&&stackDefinition.SupportsUpperFloor&&DefaultBlock());
            replacementPanel.SetActive(selected!=null&&activeTab!=ActionTab.Add);additionPanel.SetActive(activeTab==ActionTab.Add);
            foreach(Transform child in replacementContent)if(child!=replacementRowTemplate.transform){child.gameObject.SetActive(false);Destroy(child.gameObject);}
            foreach(Transform child in additionContent)if(child!=additionRowTemplate.transform){child.gameObject.SetActive(false);Destroy(child.gameObject);}
            addStructure.interactable=true;
            if(activeTab==ActionTab.Add)
            {
                ReleaseCustomAdjustment();
                additionTitle.text="新增房屋体块";

                foreach(var candidate in AvailableBlocks())
                {
                    var id=candidate.id;Choice(candidate,()=>{pendingDefinition=id;owner.status.text="点击当前别墅的平台或露台放置，Esc 取消。";RefreshBuildingMode();},pendingDefinition==id);
                }
                return;
            }
            if(selected==null){ReleaseCustomAdjustment();return;}
            replacementTitle.text="编辑："+selected.name;


            adjustTab.interactable=selected is SpatialNode;replaceTab.interactable=true;
            var adjustSelected=activeTab==ActionTab.Edit;var replaceSelected=activeTab==ActionTab.Replace;
            adjustTab.image.color=adjustSelected?selectedFill:idleFill;
            replaceTab.image.color=replaceSelected?selectedFill:idleFill;
            adjustTab.GetComponentInChildren<Text>().color=adjustSelected?ink:paper;
            replaceTab.GetComponentInChildren<Text>().color=replaceSelected?ink:paper;
            addStructure.interactable=true;
            var blockEdit=selected as HouseBlockNode;
            var selectedDefinition=Definition(selected);
            var adjustment=activeTab==ActionTab.Edit?ResolveAdjustment(selected,selectedDefinition):null;
            if(adjustment)
            {
                var blockDefinition=selectedDefinition as HouseBlockDefinition;
                var options=blockEdit!=null&&blockDefinition?blockDefinition.roofMaterials:null;
                var selectedMaterial=blockDefinition?blockDefinition.RoofMaterial(blockEdit?.roofMaterialId):null;
                adjustment.SetRoofMaterials(options,selectedMaterial?.id,id=>
                {
                    string blockId=blockEdit.id;
                    owner.Session.Execute("更换屋顶材质",doc=>((HouseBlockNode)doc.Require(blockId)).roofMaterialId=id);
                    owner.status.text="已更换屋顶材质，请保存布局。";RefreshBuildingMode();
                });
            }
            if(activeTab!=ActionTab.Edit)ReleaseCustomAdjustment();
            generalAdjustment.gameObject.SetActive(activeTab==ActionTab.Edit&&adjustment==generalAdjustment);
            replaceSection.SetActive(activeTab==ActionTab.Replace);
            if(activeTab==ActionTab.Edit&&blockEdit!=null)
            {
                var geometry=((HouseBlockDefinition)owner.FindDefinition(blockEdit.definitionId));
                SetAdjustment(adjustment,
                    new[]{blockEdit.transform.position.x,blockEdit.transform.position.y,blockEdit.transform.position.z,blockEdit.transform.yaw,blockEdit.dimensions.x*geometry.width,blockEdit.dimensions.z*geometry.depth,blockEdit.dimensions.y*geometry.wallHeight});
            }
            else if(activeTab==ActionTab.Edit&&selected is ItemNode platform)
            {
                var t=platform.transform;
                SetAdjustment(adjustment,
                    new[]{t.position.x,t.position.y,t.position.z,t.yaw,t.scale,platform.dimensions.x,platform.dimensions.z});
            }            else if(activeTab==ActionTab.Replace)
            {

                foreach(var definition in selected is HouseBlockNode?AvailableBlocks().Cast<BuildingDefinition>():owner.ReplacementsFor(Definition(selected)))
                {
                    var target=definition.id;Choice(definition,()=>
                    {
                        try{int floor=(selected as HouseBlockNode)?.floorIndex??0;cacheBlockId=null;selectedStructureId=owner.ReplaceNode(selected.id,target);fixtureCache.ReplaceBlock(selected.id,selectedStructureId);fixtureCache.RestoreFloor(owner,houseId,floor);eaveMode=false;activeTab=ActionTab.Edit;houseHandler.RefreshFloorCuts(houseId,floor);owner.status.text="已替换房屋结构，请保存布局。";RefreshBuildingMode();}
                        catch(Exception e){owner.status.text=e.Message;Debug.LogException(e,this);}
                    });
                }
            }
            }finally{refreshing=false;}
        }
        public void DeleteSelectedBlock()
        {
            if (!BuildingMode) return;
            var selected = owner.Session.Document.Find(selectedStructureId);
            if (IsHousePlatform(selected))
            {
                StopOutline();
                owner.Layout.Remove(selected.id);
                SelectNewStructure(IsHousePlatform(owner.Session.Document.Find(selected.parentId)) ? selected.parentId : null);
                return;
            }
            if (selected is not HouseBlockNode block) return;
            try
            {
                int floor=block.floorIndex;owner.Layout.Remove(block.id);
                cacheBlockId=null;selectedStructureId=null;eaveMode=false;pendingDefinition=null;activeTab=ActionTab.Edit;
                fixtureCache.RestoreFloor(owner,houseId,floor);houseHandler.RefreshFloorCuts(houseId,floor);owner.status.text="已删除体块，请保存布局。";RefreshBuildingMode();
            }
            catch(Exception error){owner.status.text=error.Message;Debug.LogException(error,this);}
        }
        HouseAdjustmentPanel ResolveAdjustment(BuildingNode selected,BuildingDefinition definition)
        {
            var prefab=selected is HouseBlockNode block&&block.coreOnly&&block.definitionId!="house-block-balcony"&&block.definitionId!="house-block-ridge"?null:definition?definition.adjustmentPanelPrefab as HouseAdjustmentPanel:null;
            if (!prefab && selected is HouseBlockNode) prefab = blockAdjustmentPrefab;
            if(!prefab){ReleaseCustomAdjustment();return generalAdjustment;}
            if(customAdjustment&&(customAdjustmentId!=selected.id||customAdjustmentPrefab!=prefab))ReleaseCustomAdjustment();
            if(!customAdjustment)
            {
                customAdjustment=Instantiate(prefab,replacementPanel.transform,false);
                customAdjustment.name=prefab.name+" (Runtime)";customAdjustment.gameObject.SetActive(true);
                customAdjustmentPrefab=prefab;customAdjustmentId=selected.id;customAdjustment.Bind(this);
            }
            return customAdjustment;
        }
        HouseBlockDefinition DefaultBlock()
        {
            var house = owner.Session.Document.Find(houseId) as HouseNode;
            var definition = house != null ? houseHandler.Find(house.definitionId) : null;
            return definition ? definition.defaultBlock : null;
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

        void RefitPlatformRails(BuildingDocument doc, ItemNode platform)
        {
            var hosts=new HashSet<string>(doc.PlatformDescendants(platform.id).Concat(doc.PlatformChain(platform.id)).Select(p=>p.id));
            owner.RefitEdgeAttachments(doc,hosts);
        }

        void AddChildPlatform()
        {
            if (owner.Session.Document.Find(selectedStructureId) is not ItemNode parent || !IsHousePlatform(parent)) return;
            if (!owner.TryGetNodeObject(parent.id,out var root)) return;
            var surface = root.GetComponentInChildren<RuntimeCutSurface>();
            var box = surface.GetComponent<BoxCollider>();
            var edge = surface.transform.TransformPoint(box.center + Vector3.right * (box.size.x * .45f));
            string id = Guid.NewGuid().ToString("N");
            owner.Session.Execute("新建子平台", doc =>
            {
                var child = new ItemNode
                {
                    id = id, parentId = parent.id, itemId = parent.itemId, name = "子平台",
                    transform = parent.transform.Copy(),
                    dimensions = new Vector3(Mathf.Max(.1f,parent.dimensions.x*.5f),parent.dimensions.y,Mathf.Max(.1f,parent.dimensions.z*.5f))
                };
                child.transform.position = new Vector3(edge.x,parent.transform.position.y-.5f,edge.z);
                doc.nodes.Add(child);
                RefitPlatformRails(doc,child);
            });
            SelectNewStructure(id);
        }

        void AddUpperFloor()
        {
            try
            {
                var source=owner.Session.Document.Find(selectedStructureId) as HouseBlockNode;
                var plain=DefaultBlock();
                string created=HouseStructureOperations.AddUpperFloor(owner,houseId,selectedStructureId,plain);
                houseHandler.RefreshFloorCuts(houseId,source.floorIndex);
                houseHandler.RefreshFloorCuts(houseId,source.floorIndex+1);
                SelectNewStructure(created);
                owner.status.text="已向上新增一层，请保存布局。";RefreshBuildingMode();
            }
            catch(Exception error){owner.status.text=error.Message;Debug.LogException(error,this);}
        }
        void SelectNewStructure(string id){if(owner.Session.Document.Find(id) is HouseBlockNode&&cacheBlockId!=id){cacheBlockId=id;}selectedStructureId=id;activeTab=ActionTab.Edit;pendingDefinition=null;eaveMode=false;RefreshBuildingMode();}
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
            if(customAdjustment){customAdjustment.gameObject.SetActive(false);Destroy(customAdjustment.gameObject);}
            customAdjustment=null;customAdjustmentPrefab=null;customAdjustmentId=null;
        }        void SetAdjustment(HouseAdjustmentPanel panel,float[] values)
        {
            editFields=panel.fields;
            for(int i=0;i<values.Length;i++){panel.fields[i].SetTextWithoutNotify(values[i].ToString("0.###",CultureInfo.InvariantCulture));}
        }
        public bool EditingEaves => eaveMode;
        static bool HasShapeHandles(HouseBlockNode node)=>node!=null&&(node.definitionId=="house-block-balcony"||node.definitionId=="house-block-ridge"||node.definitionId=="house-block-cone");
        public void ToggleEaveControlPoints(){eaveMode=!eaveMode;owner.status.text=eaveMode?"拖动控制点调整形状；Esc 返回体块调整。":"已返回体块调整。";RefreshBuildingMode();}
        internal void CommitAdjustment(HouseAdjustmentPanel panel)
        {
            if (!BuildingMode || activeTab != ActionTab.Edit || panel.fields != editFields) return;
            var selected=owner.Session?.Document.Find(selectedStructureId);
            if(selected is HouseBlockNode)ApplyBlockEdit(selected.id);
            else if(selected is ItemNode)ApplyPlatformEdit(selected.id);
        }        void ApplyPlatformEdit(string id)
        {
            try
            {
                var values=editFields.Select(f=>float.Parse(f.text,CultureInfo.InvariantCulture)).ToArray();
                if(values.Any(v=>float.IsNaN(v)||float.IsInfinity(v))||values[4]<.01f||values[4]>100)throw new InvalidOperationException("请输入有效坐标，缩放范围为 0.01 到 100。");
                if(values[5]<.1f||values[5]>10||values[6]<.1f||values[6]>10)throw new InvalidOperationException("宽度和深度倍率须在 0.1 到 10 之间。");
                owner.Session.Execute("调整海上平台",doc =>
                {
                    var item = (ItemNode)doc.Require(id);
                    doc.SetWorld(item.id,new WorldPose(new Vector3(values[0],values[1],values[2]),values[3],values[4]));
                    item.dimensions = new Vector3(values[5],item.dimensions.y,values[6]);
                    RefitPlatformRails(doc,item);
                });
                houseHandler.RefreshFloorCuts(houseId,0);owner.status.text="已更新海上平台，请保存布局。";RefreshBuildingMode();
            }
            catch(Exception e){owner.status.text=e.Message;}
        }        void ApplyBlockEdit(string id)
        {
            try
            {
                var values=editFields.Select(f=>float.Parse(f.text,CultureInfo.InvariantCulture)).ToArray();
                var current=(HouseBlockNode)owner.Session.Document.Require(id);var geometry=((HouseBlockDefinition)owner.FindDefinition(current.definitionId));
                var size=new Vector3(values[4]/geometry.width,values[6]/geometry.wallHeight,values[5]/geometry.depth);
                if(size.x<.1f||size.y<.1f||size.z<.1f||size.x>10||size.y>10||size.z>10)throw new InvalidOperationException("尺寸必须在默认尺寸的 0.1 到 10 倍之间。");
                CaptureFixtures(current);
                HouseStructureOperations.ApplyTransform(owner,id,new Vector3(values[0],values[1],values[2]),size,values[3],manageFixtures:false);
                fixtureCache.RestoreFloor(owner,houseId,current.floorIndex,true);
                houseHandler.RefreshFloorCuts(houseId,((HouseBlockNode)owner.Session.Document.Find(id)).floorIndex);owner.status.text="已更新体块，请保存布局。";RefreshBuildingMode();
            }
            catch(Exception e){owner.status.text=e.Message;}
        }        public void EndBuildingMode(){StopOutline();if(BuildingMode && owner && owner.Session!=null)owner.Session.Changed-=ObserveFixtureState;orientationEdits.Clear();entrySteps?.Dispose();entrySteps=null;fixtureCache.Clear();cacheBlockId=null;if(BuildingMode&&owner){if(structureViewActive&&owner.TryGetNodeObject(houseId,out var houseRoot)){var view=houseRoot.GetComponentInChildren<HouseView>(true);if(view)view.SetStructureEditing(false);}if(owner.hierarchyToggle)owner.hierarchyToggle.gameObject.SetActive(hierarchyWasVisible);if(owner.group)owner.group.transform.parent.gameObject.SetActive(defaultToolsWereVisible);}if(owner&&owner.transformHandles){owner.transformHandles.Cancel();owner.transformHandles.Refresh(null,null);}handleDragging=false;eaveDragging=false;eaveMode=false;refreshRequested=false;structureViewActive=false;houseId=null;selectedStructureId=null;pendingDefinition=null;ReleaseCustomAdjustment();if(structurePanel)structurePanel.SetActive(false);if(replacementPanel)replacementPanel.SetActive(false);if(additionPanel)additionPanel.SetActive(false);if(houseTools)houseTools.SetActive(false);}
        void Update()
        {
            if(!BuildingMode)return;
            var keyboard=Keyboard.current;
            if(entrySteps!=null)
            {
                if(keyboard?.escapeKey.wasPressedThisFrame==true || owner.SelectedId!=houseId)
                    EndBuildingModeAndSelectFirstFloor();
                else if(!entrySteps.MoveNext()){entrySteps.Dispose();entrySteps=null;}
                return;
            }
            var focused=UnityEngine.EventSystems.EventSystem.current?UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject:null;
            bool typing=focused&&focused.GetComponent<InputField>()&&focused.GetComponent<InputField>().isFocused;
            if(keyboard?.escapeKey.wasPressedThisFrame==true)
            {
                if(outlineHost!=null){StopOutline();RefreshBuildingMode();return;}
                if(typing){UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);return;}
                if(handleDragging){owner.transformHandles.Cancel();if(owner.Session.Document.Find(selectedStructureId) is ItemNode { IsSeaPlatform:true } platform && owner.TryGetNodeObject(platform.id,out var platformRoot)) PreviewPlatformFamily(platform,platformRoot.transform);handleDragging=false;handleChanged=false;owner.RestorePreview();owner.status.text="已取消调整。";RefreshBuildingMode();}
                else if(eaveDragging){eaveDragging=false;if(owner.Session.Document.Find(selectedStructureId) is HouseBlockNode block&&owner.TryGetNodeObject(block.id,out var root)){var view=root.GetComponentInChildren<HouseBlockView>();if(view){var connectivity=view.GetComponentInParent<HouseRoomConnectivity>();if(connectivity)connectivity.SetInteractiveCone(block.id,false);view.Sync(block);}}owner.status.text="已取消控制点调整。";}
                else if(pendingDefinition!=null){pendingDefinition=null;owner.status.text="已取消放置，选择其他体块或按 Esc 返回。";RefreshBuildingMode();}
                else if(eaveMode){eaveMode=false;owner.status.text="已返回体块调整。";RefreshBuildingMode();}
                else if(activeTab!=ActionTab.Edit){activeTab=ActionTab.Edit;owner.status.text="已返回选择。";RefreshBuildingMode();}
                else EndBuildingModeAndSelectFirstFloor();
                return;
            }
            if(typing)return;
            if (outlineHost!=null && (outlineHost!=selectedStructureId || activeTab!=ActionTab.Edit || pendingDefinition!=null)) StopOutline();
            if (outlineHost!=null && UpdateOutline()) return;
            if(keyboard!=null&&!handleDragging&&!eaveDragging)
            {
                bool control=keyboard.leftCtrlKey.isPressed||keyboard.rightCtrlKey.isPressed;
                if(control&&keyboard.zKey.wasPressedThisFrame){if(keyboard.leftShiftKey.isPressed||keyboard.rightShiftKey.isPressed)owner.Session.Redo();else owner.Session.Undo();RefreshBuildingMode();return;}
                if(control&&keyboard.yKey.wasPressedThisFrame){owner.Session.Redo();RefreshBuildingMode();return;}
                if(pendingDefinition==null&&activeTab==ActionTab.Edit&&keyboard.deleteKey.wasPressedThisFrame){DeleteSelectedBlock();return;}
                int turn = (keyboard.periodKey.wasPressedThisFrame ? 1 : 0) -
                    (keyboard.commaKey.wasPressedThisFrame ? 1 : 0);
                if (!control && turn != 0 && pendingDefinition == null && activeTab == ActionTab.Edit &&
                    owner.Session.Document.Find(selectedStructureId) is SpatialNode structure)
                {
                    CaptureFixtures(structure as HouseBlockNode);
                    CommitStructureTransform(structure, structure.transform.position, Vector3.one,
                        Mathf.Repeat(structure.transform.yaw + turn * 45f, 360f));
                    return;
                }
            }
            var mouse=Mouse.current;if(mouse==null)return;
            if(pendingDefinition==null&&activeTab==ActionTab.Edit&&owner.Session.Document.Find(selectedStructureId) is SpatialNode selectedNode&&owner.TryGetNodeObject(selectedNode.id,out var selectedRoot))
            {
                var pointer=mouse.position.ReadValue();var handles=owner.transformHandles;var current=selectedNode as HouseBlockNode;var view=selectedRoot.GetComponentInChildren<HouseBlockView>();
                if (handleDragging)
                {
                    if (mouse.leftButton.isPressed && handles.Drag(pointer, keyboard?.shiftKey.isPressed == true, pos => owner.AlignOnGround(SnapPosition(pos), selectedStructureId, true)))
                    {
                        handleChanged = true;
                        if (selectedNode is ItemNode { IsSeaPlatform:true } platform) PreviewPlatformFamily(platform,selectedRoot.transform);
                    }
                    if (mouse.leftButton.wasReleasedThisFrame)
                    {
                        var result = handles.Result;
                        float yaw = handles.IsRotating ? selectedRoot.transform.eulerAngles.y : selectedNode.transform.yaw;
                        handles.End();
                        handleDragging = false;
                        if (handleChanged) CommitStructureTransform(selectedNode, result.position, result.scaleFactor, yaw);
                        else owner.RestorePreview();
                    }
                    return;
                }
                if(eaveDragging)
                {
                    var ray=owner.sceneCamera.ScreenPointToRay(pointer);
                    if(mouse.leftButton.isPressed&&eavePlane.Raycast(ray,out float distance))
                    {
                        bool cone=current.definitionId=="house-block-cone";
                        float divisor=cone?Mathf.Max(.001f,Mathf.Abs(view.transform.lossyScale.y)*view.roofHeight):Mathf.Max(.001f,view.transform.lossyScale.z);
                        bool ridge=current.definitionId=="house-block-ridge";
                        float max=cone?8:ridge?Mathf.Min(5,view.depth+view.sideEave*2-(eaveSide>0?current.backEave:current.frontEave)):5;
                        float travel = Vector3.Dot(ray.GetPoint(distance) - eaveHit, eaveAxis);
                        if (!cone && owner.AutoAlignmentEnabled)
                        {
                            var start = view.transform.TransformPoint(view.Handle(eaveSide, current));
                            var point = start + travel * eaveAxis;
                            var snapped = owner.AlignOnGround(point, current.id, false, direction: eaveAxis);
                            travel = Vector3.Dot(snapped - start, eaveAxis);
                        }
                        eavePreview=Mathf.Clamp(eaveStart+(ridge?-1:1)*travel/divisor,cone?.1f:ridge?-5f:0,max);
                        var preview=(HouseBlockNode)current.Copy();if(cone)preview.coneHeightMultiplier=eavePreview;else if(eaveSide>0)preview.frontEave=eavePreview;else preview.backEave=eavePreview;view.Sync(preview);
                    }
                    if(mouse.leftButton.wasReleasedThisFrame){eaveDragging=false;string id=current.id;float value=eavePreview;int side=eaveSide;var connectivity=view.GetComponentInParent<HouseRoomConnectivity>();if(connectivity)connectivity.SetInteractiveCone(id,false);owner.Session.Execute("调整屋顶",doc=>{var n=(HouseBlockNode)doc.Require(id);if(n.definitionId=="house-block-cone")n.coneHeightMultiplier=value;else if(side>0)n.frontEave=value;else n.backEave=value;});RefreshBuildingMode();}return;
                }
                if(!mouse.leftButton.wasPressedThisFrame||(UnityEngine.EventSystems.EventSystem.current&&UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()))return;
                if(HasShapeHandles(current)&&view)
                {
                    int best=0;float nearest=24;foreach(int direction in current.definitionId=="house-block-balcony"||current.definitionId=="house-block-cone"?new[]{1}:new[]{-1,1}){float dist=CurveScreenHandles.Distance(owner.sceneCamera,view.transform.TransformPoint(view.Handle(direction,current)),pointer);if(dist<nearest){nearest=dist;best=direction;}}
                    if(best!=0){eaveSide=best;bool cone=current.definitionId=="house-block-cone";eaveAxis=cone?Vector3.up:view.transform.forward*best;var normal=Vector3.Cross(eaveAxis,Vector3.Cross(owner.sceneCamera.transform.forward,eaveAxis));if(normal.sqrMagnitude<.001f)normal=cone?view.transform.forward:view.transform.up;eavePlane=new Plane(normal.normalized,view.transform.TransformPoint(view.Handle(best,current)));var ray=owner.sceneCamera.ScreenPointToRay(pointer);if(eavePlane.Raycast(ray,out float hit)){eaveHit=ray.GetPoint(hit);eaveStart=eavePreview=cone?current.coneHeightMultiplier:best>0?current.frontEave:current.backEave;eaveDragging=true;if(cone){var connectivity=view.GetComponentInParent<HouseRoomConnectivity>();if(connectivity)connectivity.SetInteractiveCone(current.id,true);}}return;}
                }
                if(handles&&handles.Begin(pointer)){CaptureFixtures(current);handleTarget=selectedRoot.transform;handleStartScale=handleTarget.localScale;handleDragging=true;handleChanged=false;return;}
                SelectBlockAt(pointer);return;
            }
            if(pendingDefinition==null)
            {
                if(mouse.leftButton.wasPressedThisFrame&&!(UnityEngine.EventSystems.EventSystem.current&&UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()))SelectBlockAt(mouse.position.ReadValue());
                return;
            }
            if(pendingDefinition==null||!mouse.leftButton.wasPressedThisFrame)return;
            if(UnityEngine.EventSystems.EventSystem.current&&UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())return;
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
                if(existing!=null)position.y=existing.transform.position.y;
                else if(block!=null)
                {
                    var lower=((HouseBlockDefinition)owner.FindDefinition(block.definitionId));
                    position.y=block.transform.position.y+(lower.wallBase+lower.wallHeight)*block.dimensions.y*block.transform.scale-view.wallBase*house.transform.scale;
                }
                string created=Guid.NewGuid().ToString("N"),id=houseId;
                try
                {
                    owner.Session.Execute("新建房屋体块",doc=>
                    {
                        doc.nodes.Add(new HouseBlockNode{id=created,parentId=id,name=definition.displayName,definitionId=definition.id,roofMaterialId=definition.RoofMaterial(null)?.id,coreOnly=true,floorIndex=floor,dimensions=new Vector3(1,existing!=null?existing.dimensions.y*existing.transform.scale/house.transform.scale:1,1),frontEave=definition.defaultEave,backEave=definition.defaultEave,transform=new NodeTransform{position=position,yaw=rotation.eulerAngles.y,scale=house.transform.scale}});
                        if(!doc.Children(id).OfType<HouseFloorNode>().Any(f=>f.index==floor))doc.nodes.Add(new HouseFloorNode{id=Guid.NewGuid().ToString("N"),parentId=id,name=(floor+1)+"层",index=floor,elevation=(position.y-house.transform.position.y)/house.transform.scale});
                    });
                    fixtureCache.RestoreFloor(owner,houseId,floor);houseHandler.RefreshFloorCuts(houseId,floor);SelectNewStructure(created);owner.status.text="体块已选中：拖动控制点调整，或在右侧输入尺寸。Ctrl+Z 撤销。";RefreshBuildingMode();
                }
                catch(Exception e){owner.status.text=e.Message;Debug.LogException(e,this);}
                return;
            }
            owner.status.text="请点击当前别墅的平台或露台上表面。";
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
                    HouseStructureOperations.ApplyTransform(owner, block.id, position,
                        Vector3.Scale(block.dimensions, factor), yaw, manageFixtures: false);
                    fixtureCache.RestoreFloor(owner, houseId, block.floorIndex, true);
                    houseHandler.RefreshFloorCuts(houseId, block.floorIndex);
                }
                else if (selected is ItemNode item)
                {
                    owner.Session.Execute("Transform structure", doc =>
                    {
                        doc.SetWorld(item.id,new WorldPose(position,yaw,item.transform.scale));
                        var platform=(ItemNode)doc.Require(item.id);
                        platform.dimensions = Vector3.Scale(item.dimensions, factor);
                        RefitPlatformRails(doc,platform);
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

        void SelectBlockAt(Vector2 pointer)
        {
            var ray=owner.sceneCamera.ScreenPointToRay(pointer);
            BuildingNode node=null;
            foreach(var hit in Physics.RaycastAll(ray,2000,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore).OrderBy(h=>h.distance))
            {
                var view=hit.collider.GetComponentInParent<NodeView>();
                var candidate=view?owner.Session.Document.Find(view.Id):null;
                if(candidate is HouseBlockNode candidateBlock&&candidateBlock.parentId==houseId){node=candidate;break;}
                if(candidate is ItemNode candidateItem&&owner.Session.Document.IsInside(candidateItem.id,houseId)){node=candidate;break;}
            }
            if(node==null)return;
            var block=node as HouseBlockNode;
            if(node is ItemNode item)
            {
                var definition=owner.catalog.Find(item.itemId);
                if((item.parentId==houseId || IsHousePlatform(item))&&definition&&definition.HasTag("structure")&&definition.supportsStructuralPlacement)
                {
                    if(item.id==selectedStructureId)return;
                    cacheBlockId=null;selectedStructureId=item.id;
                    activeTab=ActionTab.Edit;eaveMode=false;RefreshBuildingMode();return;
                }
                if(!definition||!definition.HasTag("wall-mounted")||!owner.Session.Document.IsInside(item.id,houseId)||!owner.TryGetNodeObject(item.id,out var root))return;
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
            if(block==null||block.parentId!=houseId||block.id==selectedStructureId)return;
            cacheBlockId=block.id;selectedStructureId=block.id;
            activeTab=ActionTab.Edit;eaveMode=false;RefreshBuildingMode();
        }
        void LateUpdate()
        {
            if(!owner||!BuildingMode||entrySteps!=null)return;
            if(refreshRequested){refreshRequested=false;BuildBuildingMode();}
            if(!owner.transformHandles||!BuildingMode)return;
            if(outlineHost==null&&pendingDefinition==null&&activeTab==ActionTab.Edit&&owner.Session.Document.Find(selectedStructureId) is SpatialNode selected&&owner.TryGetNodeObject(selectedStructureId,out var root))owner.transformHandles.Refresh(owner.sceneCamera,root.transform,selected is HouseBlockNode?HandleScaleMode.Volume:HandleScaleMode.Horizontal,selected is HouseBlockNode,selected is HouseBlockNode?IsWallRenderer:(Func<Renderer,bool>)null, enableRotation:true, revealOnApproach:true);
            else owner.transformHandles.Refresh(null,null);
        }
        static bool IsWallRenderer(Renderer renderer){var part=renderer.GetComponent<HouseVisualPart>();return part&&(part.kind==HouseVisualPartKind.Wall||part.kind==HouseVisualPartKind.Support);}
        void OnGUI()
        {
            if(Event.current.type==EventType.Repaint && DrawOutline()) return;
            if(Event.current.type!=EventType.Repaint||!BuildingMode||activeTab!=ActionTab.Edit||pendingDefinition!=null||!(owner.Session.Document.Find(selectedStructureId) is HouseBlockNode node)||!HasShapeHandles(node)||!owner.TryGetNodeObject(selectedStructureId,out var root))return;
            var view=root.GetComponentInChildren<HouseBlockView>();if(!view)return;var preview=(HouseBlockNode)node.Copy();if(eaveDragging){if(node.definitionId=="house-block-cone")preview.coneHeightMultiplier=eavePreview;else if(eaveSide>0)preview.frontEave=eavePreview;else preview.backEave=eavePreview;}
            foreach(int direction in node.definitionId=="house-block-balcony"||node.definitionId=="house-block-cone"?new[]{1}:new[]{-1,1})
            {
                bool activeHandle = eaveDragging && direction == eaveSide;
                CurveScreenHandles.DrawOnApproach(owner.sceneCamera, view.transform.TransformPoint(view.Handle(direction, preview)),
                    activeHandle ? Color.white : new Color(.59f,.72f,1f), 12f, activeHandle);
            }
        }
        void OnDisable()=>EndBuildingMode();
    }
}



