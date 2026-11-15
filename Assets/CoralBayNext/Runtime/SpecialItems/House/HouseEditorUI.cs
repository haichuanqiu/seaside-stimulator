using System;
using System.Linq;
using System.Globalization;
using CoralBayNext.Model.Buildings;
using CoralBayNext.Model;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
namespace CoralBayNext.Presentation
{
    public sealed class HouseEditorUI : SpecialEditorUIView
    {
        public GameObject floorBar;
        public Text houseLabel,currentFloorLabel;
        public Button selectHouse,nextFloor;
        public Button enterBuildingMode,exitBuildingMode,addStructure,adjustTab,replaceTab,selectStructure;
        public GameObject houseTools;
        public GameObject structurePanel;
        public Text structureTitle,structureRowTemplate;
        public Transform structureContent;
        public GameObject replacementPanel;
        public Transform replacementContent;
        public Text replacementTitle, replacementRowTemplate;
        public GameObject replaceSection;
        public HouseAdjustmentPanel generalAdjustment;
        HouseAdjustmentPanel customAdjustment,customAdjustmentPrefab;
        string customAdjustmentId;
        public GameObject additionPanel;
        public Transform additionContent;
        public Text additionTitle,additionRowTemplate;
        IslandBuildingEditor owner;
        HouseFloorNavigation navigation;
        string houseId, selectedStructureId;
        bool hierarchyWasVisible,defaultToolsWereVisible;
        bool refreshRequested,refreshing;
        string pendingDefinition;
        enum ActionTab { Edit, Replace, Add }
        ActionTab activeTab = ActionTab.Edit;
        InputField[] editFields;
        bool eaveMode,handleDragging,handleChanged,eaveDragging; int eaveSide; float eaveStart,eavePreview; Vector3 eaveHit,eaveAxis; Plane eavePlane; Transform handleTarget; Vector3 handleStartScale;
        public bool BuildingMode => houseId!=null;
        public override void Bind(IslandBuildingEditor owner,SpecialBuildingHandler handler)
        {
            this.owner=owner;navigation=((HouseBuildingHandler)handler).houseNavigation;
            navigation.bar=floorBar;navigation.houseLabel=houseLabel;navigation.currentFloorLabel=currentFloorLabel;
            navigation.selectHouse=selectHouse;navigation.nextFloor=nextFloor;navigation.BindUI();
            structurePanel.SetActive(false);structureRowTemplate.gameObject.SetActive(false);replacementPanel.SetActive(false);replacementRowTemplate.gameObject.SetActive(false);additionPanel.SetActive(false);additionRowTemplate.gameObject.SetActive(false);
            enterBuildingMode.onClick.AddListener(BeginBuildingMode);
            exitBuildingMode.onClick.AddListener(()=>{EndBuildingMode();owner.RefreshSelection();});
            adjustTab.onClick.AddListener(()=>{activeTab=ActionTab.Edit;RefreshBuildingMode();});replaceTab.onClick.AddListener(()=>{activeTab=ActionTab.Replace;RefreshBuildingMode();});
            generalAdjustment.Bind(this);
            houseTools.SetActive(false);selectStructure.onClick.AddListener(()=>{pendingDefinition=null;eaveMode=false;activeTab=ActionTab.Edit;RefreshBuildingMode();});
            addStructure.onClick.AddListener(()=>{activeTab=ActionTab.Add;RefreshBuildingMode();});
        }
        public override void SetSelected(bool selected)
        {
            if(BuildingMode&&(!selected||owner.SelectedId!=houseId))EndBuildingMode();
            base.SetSelected(selected&&!BuildingMode);enterBuildingMode.gameObject.SetActive(selected&&!BuildingMode);
        }
        void BeginBuildingMode()
        {
            if(!(owner.Session?.Document.Find(owner.SelectedId) is HouseNode house))return;
            houseId=house.id;selectedStructureId=null;var defaultTools=owner.group.transform.parent.gameObject;defaultToolsWereVisible=defaultTools.activeSelf;defaultTools.SetActive(false);houseTools.SetActive(true);hierarchyWasVisible=owner.hierarchyToggle.gameObject.activeSelf;owner.hierarchyToggle.gameObject.SetActive(false);navigation.ResetContext();
            owner.inventoryPanel.SetActive(false);owner.hierarchyPanel.SetActive(false);owner.replacePanel.SetActive(false);
            owner.RefreshSelection();
        }
        BuildingDefinition Definition(BuildingNode node)=>owner.FindDefinition(node is ItemNode item?item.itemId:node is HouseBlockNode block?block.definitionId:null);
        void Row(string label,Action action,bool selected=false, bool replacement=false, bool addition=false)
        {
            var row=Instantiate(addition?additionRowTemplate:replacement?replacementRowTemplate:structureRowTemplate,addition?additionContent:replacement?replacementContent:structureContent,false);row.text=label;row.gameObject.SetActive(true);
            var button=row.GetComponent<Button>();button.interactable=action!=null;if(action!=null)button.onClick.AddListener(()=>action());
            row.color=selected?new Color(.72f,1,.96f):Color.white;var background=row.transform.Find("Row Background");if(background){var image=background.GetComponent<Image>();image.color=selected?new Color(.10f,.70f,.66f,.32f):new Color(.05f,.35f,.39f,.20f);}
        }
        public void RefreshBuildingMode(){if(BuildingMode)refreshRequested=true;}
        void Choice(BuildingDefinition definition,Action action)
        {
            var parent=activeTab==ActionTab.Add?additionContent:replacementContent;
            var card=Instantiate(owner.itemChoicePrefab,parent,false);
            card.Bind(definition,action);card.gameObject.SetActive(true);
        }
        void BuildBuildingMode()
        {
            if(!BuildingMode||refreshing)return;
            refreshing=true;try{
            if(owner.SelectedId!=houseId||!(owner.Session?.Document.Find(houseId) is HouseNode house)){EndBuildingMode();return;}
            floorBar.SetActive(false);structurePanel.SetActive(true);
            owner.hierarchyPanel.SetActive(false);owner.replacePanel.SetActive(false);
            structureTitle.text="房屋结构";
            foreach(Transform child in structureContent)if(child!=structureRowTemplate.transform){child.gameObject.SetActive(false);Destroy(child.gameObject);}
            Row(house.name,()=>{selectedStructureId=null;RefreshBuildingMode();},selectedStructureId==null);
            var nodes=owner.Session.Document.Children(houseId).Where(n=>n is ItemNode||n is HouseBlockNode).ToArray();
            foreach(var node in nodes){var id=node.id;Row("    "+node.name,()=>{selectedStructureId=id;activeTab=ActionTab.Edit;eaveMode=false;RefreshBuildingMode();},selectedStructureId==id);}
            var selected=nodes.FirstOrDefault(n=>n.id==selectedStructureId);
            replacementPanel.SetActive(selected!=null&&activeTab!=ActionTab.Add);additionPanel.SetActive(activeTab==ActionTab.Add);
            foreach(Transform child in replacementContent)if(child!=replacementRowTemplate.transform){child.gameObject.SetActive(false);Destroy(child.gameObject);}
            foreach(Transform child in additionContent)if(child!=additionRowTemplate.transform){child.gameObject.SetActive(false);Destroy(child.gameObject);}
            addStructure.interactable=true;
            if(activeTab==ActionTab.Add)
            {
                ReleaseCustomAdjustment();
                additionTitle.text="新增房屋体块";

                foreach(var candidate in owner.houseBlockCatalog.Creatable.OfType<HouseBlockDefinition>())
                {
                    var id=candidate.id;Choice(candidate,()=>{pendingDefinition=id;owner.status.text="点击当前别墅的平台或露台放置，Esc 取消。";});
                }
                return;
            }
            if(selected==null){ReleaseCustomAdjustment();return;}
            replacementTitle.text="编辑："+selected.name;


            adjustTab.interactable=selected is SpatialNode;replaceTab.interactable=true;
            var adjustSelected=activeTab==ActionTab.Edit;var replaceSelected=activeTab==ActionTab.Replace;
            adjustTab.image.color=adjustSelected?new Color(.51f,.94f,.91f):new Color(.16f,.40f,.43f);
            replaceTab.image.color=replaceSelected?new Color(.51f,.94f,.91f):new Color(.16f,.40f,.43f);
            adjustTab.GetComponentInChildren<Text>().color=adjustSelected?new Color(.02f,.20f,.23f):Color.white;
            replaceTab.GetComponentInChildren<Text>().color=replaceSelected?new Color(.02f,.20f,.23f):Color.white;
            addStructure.interactable=true;
            var blockEdit=selected as HouseBlockNode;
            var selectedDefinition=Definition(selected);
            var adjustment=activeTab==ActionTab.Edit?ResolveAdjustment(selected,selectedDefinition):null;
            if(activeTab!=ActionTab.Edit)ReleaseCustomAdjustment();
            generalAdjustment.gameObject.SetActive(activeTab==ActionTab.Edit&&adjustment==generalAdjustment);
            replaceSection.SetActive(activeTab==ActionTab.Replace);
            if(activeTab==ActionTab.Edit&&blockEdit!=null)
            {
                var geometry=((HouseBlockDefinition)owner.FindDefinition(blockEdit.definitionId)).basePrefab;
                SetAdjustment(adjustment,new[]{"位置 X","位置 Y","位置 Z","旋转 Y（度）","宽度（米）","深度（米）","高度（米）"},
                    new[]{blockEdit.transform.position.x,blockEdit.transform.position.y,blockEdit.transform.position.z,blockEdit.transform.yaw,blockEdit.dimensions.x*geometry.width,blockEdit.dimensions.z*geometry.depth,blockEdit.dimensions.y*geometry.wallHeight});
                adjustment.Present(this);
            }
            else if(activeTab==ActionTab.Edit&&selected is ItemNode platform)
            {
                var t=platform.transform;
                SetAdjustment(adjustment,new[]{"位置 X","位置 Y","位置 Z","旋转 Y（度）","统一缩放","宽度倍率","深度倍率"},
                    new[]{t.position.x,t.position.y,t.position.z,t.yaw,t.scale,platform.dimensions.x,platform.dimensions.z});
            }            else if(activeTab==ActionTab.Replace)
            {

                foreach(var definition in owner.ReplacementsFor(Definition(selected)))
                {
                    var target=definition.id;Choice(definition,()=>
                    {
                        try{int floor=(selected as HouseBlockNode)?.floorIndex??0;selectedStructureId=owner.ReplaceNode(selected.id,target);owner.RefreshHouseFloorCuts(houseId,floor);owner.status.text="已替换房屋结构，请保存布局。";RefreshBuildingMode();}
                        catch(Exception e){owner.status.text=e.Message;Debug.LogException(e,this);}
                    });
                }
            }
            }finally{refreshing=false;}
        }
        HouseAdjustmentPanel ResolveAdjustment(BuildingNode selected,BuildingDefinition definition)
        {
            var prefab=definition?definition.houseAdjustmentPrefab:null;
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
        void ReleaseCustomAdjustment()
        {
            if(customAdjustment){customAdjustment.gameObject.SetActive(false);Destroy(customAdjustment.gameObject);}
            customAdjustment=null;customAdjustmentPrefab=null;customAdjustmentId=null;
        }        void SetAdjustment(HouseAdjustmentPanel panel,string[] names,float[] values)
        {
            editFields=panel.fields;
            for(int i=0;i<values.Length;i++){panel.labels[i].text=names[i];panel.fields[i].SetTextWithoutNotify(values[i].ToString("0.###",CultureInfo.InvariantCulture));}
        }
        public bool EditingEaves => eaveMode;
        public void ToggleEaveControlPoints(){eaveMode=!eaveMode;RefreshBuildingMode();}
        public void ApplySelectedAdjustment()
        {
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
                owner.Session.Transaction("调整海上平台",()=>{owner.Session.SetPose(id,new WorldPose(new Vector3(values[0],values[1],values[2]),values[3],values[4]));owner.Session.Execute("调整平台尺寸",doc=>{var item=(ItemNode)doc.Require(id);item.dimensions=new Vector3(values[5],item.dimensions.y,values[6]);});});
                owner.RefreshHouseFloorCuts(houseId,0);owner.status.text="已更新海上平台，请保存布局。";RefreshBuildingMode();
            }
            catch(Exception e){owner.status.text=e.Message;}
        }        void ApplyBlockEdit(string id)
        {
            try
            {
                var values=editFields.Select(f=>float.Parse(f.text,CultureInfo.InvariantCulture)).ToArray();
                var current=(HouseBlockNode)owner.Session.Document.Require(id);var geometry=((HouseBlockDefinition)owner.FindDefinition(current.definitionId)).basePrefab;
                var size=new Vector3(values[4]/geometry.width,values[6]/geometry.wallHeight,values[5]/geometry.depth);
                if(size.x<.1f||size.y<.1f||size.z<.1f||size.x>10||size.y>10||size.z>10)throw new InvalidOperationException("尺寸必须在默认尺寸的 0.1 到 10 倍之间。");
                HouseStructureOperations.ApplyTransform(owner,id,new Vector3(values[0],values[1],values[2]),size,values[3]);
                owner.RefreshHouseFloorCuts(houseId,((HouseBlockNode)owner.Session.Document.Find(id)).floorIndex);owner.status.text="已更新体块，请保存布局。";RefreshBuildingMode();
            }
            catch(Exception e){owner.status.text=e.Message;}
        }        public void EndBuildingMode(){if(BuildingMode&&owner){if(owner.hierarchyToggle)owner.hierarchyToggle.gameObject.SetActive(hierarchyWasVisible);if(owner.group)owner.group.transform.parent.gameObject.SetActive(defaultToolsWereVisible);}if(owner&&owner.transformHandles){owner.transformHandles.Cancel();owner.transformHandles.Refresh(null,null);}handleDragging=false;eaveDragging=false;eaveMode=false;refreshRequested=false;houseId=null;selectedStructureId=null;pendingDefinition=null;ReleaseCustomAdjustment();if(structurePanel)structurePanel.SetActive(false);if(replacementPanel)replacementPanel.SetActive(false);if(additionPanel)additionPanel.SetActive(false);if(houseTools)houseTools.SetActive(false);}
        void Update()
        {
            if(!BuildingMode)return;
            if(Keyboard.current?.escapeKey.wasPressedThisFrame==true)
            {
                if(pendingDefinition!=null){pendingDefinition=null;owner.status.text="已取消放置。";}
                else{EndBuildingMode();owner.RefreshSelection();}return;
            }
            var mouse=Mouse.current;if(mouse==null)return;
            if(pendingDefinition==null&&activeTab==ActionTab.Edit&&owner.Session.Document.Find(selectedStructureId) is SpatialNode selectedNode&&owner.TryGetNodeObject(selectedNode.id,out var selectedRoot))
            {
                var pointer=mouse.position.ReadValue();var handles=owner.transformHandles;var current=selectedNode as HouseBlockNode;var view=selectedRoot.GetComponentInChildren<HouseBlockView>();
                if(handleDragging)
                {
                    if(mouse.leftButton.isPressed)handleChanged|=handles.Drag(pointer);
                    if(mouse.leftButton.wasReleasedThisFrame){handles.End();handleDragging=false;var result=handles.Result;var position=result.position;var factor=result.scaleFactor;if(handleChanged)
                    {
                        try
                        {
                            if(current!=null){HouseStructureOperations.ApplyTransform(owner,current.id,position,Vector3.Scale(current.dimensions,factor),current.transform.yaw);owner.RefreshHouseFloorCuts(houseId,current.floorIndex);}
                            else if(selectedNode is ItemNode item){owner.Session.Transaction("拖动物品",()=>{owner.Session.SetPose(item.id,new WorldPose(position,item.transform.yaw,item.transform.scale));owner.Session.Execute("调整物品尺寸",doc=>{var node=(ItemNode)doc.Require(item.id);node.dimensions=Vector3.Scale(node.dimensions,factor);});});owner.RefreshHouseFloorCuts(houseId,0);}
                            RefreshBuildingMode();
                        }
                        catch(Exception error){owner.status.text=error.Message;owner.RestorePreview();}
                    }
                    else owner.RestorePreview();}return;
                }
                if(eaveDragging)
                {
                    var ray=owner.sceneCamera.ScreenPointToRay(pointer);
                    if(mouse.leftButton.isPressed&&eavePlane.Raycast(ray,out float distance)){eavePreview=Mathf.Clamp(eaveStart+Vector3.Dot(ray.GetPoint(distance)-eaveHit,eaveAxis)/Mathf.Max(.001f,view.transform.lossyScale.z),0,5);var preview=(HouseBlockNode)current.Copy();if(eaveSide>0)preview.frontEave=eavePreview;else preview.backEave=eavePreview;view.Sync(preview);}
                    if(mouse.leftButton.wasReleasedThisFrame){eaveDragging=false;string id=current.id;float value=eavePreview;int side=eaveSide;owner.Session.Execute("调整屋檐",doc=>{var n=(HouseBlockNode)doc.Require(id);if(side>0)n.frontEave=value;else n.backEave=value;});RefreshBuildingMode();}return;
                }
                if(!mouse.leftButton.wasPressedThisFrame||(UnityEngine.EventSystems.EventSystem.current&&UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()))return;
                if(eaveMode&&view)
                {
                    int best=0;float nearest=24;foreach(int direction in new[]{-1,1}){float dist=CurveScreenHandles.Distance(owner.sceneCamera,view.transform.TransformPoint(view.Handle(direction,current)),pointer);if(dist<nearest){nearest=dist;best=direction;}}
                    if(best!=0){eaveSide=best;eaveAxis=view.transform.forward*best;var normal=Vector3.Cross(eaveAxis,Vector3.Cross(owner.sceneCamera.transform.forward,eaveAxis));if(normal.sqrMagnitude<.001f)normal=view.transform.up;eavePlane=new Plane(normal.normalized,view.transform.TransformPoint(view.Handle(best,current)));var ray=owner.sceneCamera.ScreenPointToRay(pointer);if(eavePlane.Raycast(ray,out float hit)){eaveHit=ray.GetPoint(hit);eaveStart=eavePreview=best>0?current.frontEave:current.backEave;eaveDragging=true;}return;}
                }
                if(!eaveMode&&handles&&handles.Begin(pointer)){handleTarget=selectedRoot.transform;handleStartScale=handleTarget.localScale;handleDragging=true;handleChanged=false;}return;
            }
            if(pendingDefinition==null||!mouse.leftButton.wasPressedThisFrame)return;
            if(UnityEngine.EventSystems.EventSystem.current&&UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())return;
            var placementRay=owner.sceneCamera.ScreenPointToRay(mouse.position.ReadValue());
            var hits=Physics.RaycastAll(placementRay,2000,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore).OrderBy(hit=>hit.distance);
            foreach(var hit in hits)
            {
                var hitNode=hit.collider.GetComponentInParent<NodeView>();
                var surface=hitNode?owner.Session.Document.Find(hitNode.Id):null;
                if(surface==null||surface.parentId!=houseId)break;
                var block=surface as HouseBlockNode;
                bool isPlatform=surface is ItemNode item&&owner.catalog.Find(item.itemId) is BuildingItemDefinition itemDefinition&&itemDefinition.supportsRoomBlocks;
                if(block!=null&&(!(owner.FindDefinition(block.definitionId) is HouseBlockDefinition blockDefinition)||!blockDefinition.basePrefab.terrace))break;
                if(block==null&&!isPlatform)break;
                if(block!=null)
                {
                    var part=hit.collider.GetComponentInParent<HouseVisualPart>();
                    if(!part||part.kind!=HouseVisualPartKind.Roof||Vector3.Dot(hit.normal,Vector3.up)<.8f)break;
                }
                else if(Vector3.Dot(hit.normal,Vector3.up)<.8f)break;
                var definition=owner.FindDefinition(pendingDefinition) as HouseBlockDefinition;
                var house=(HouseNode)owner.Session.Document.Find(houseId);int floor=block==null?0:block.floorIndex+1;
                var rotation=Quaternion.Euler(0,house.transform.yaw,0);var view=definition.basePrefab;
                var position=hit.point-Vector3.up*view.wallBase*house.transform.scale;
                position.y=Mathf.Max(0f,position.y);
                string created=Guid.NewGuid().ToString("N"),id=houseId;
                try
                {
                    owner.Session.Execute("新建房屋体块",doc=>
                    {
                        doc.nodes.Add(new HouseBlockNode{id=created,parentId=id,name=definition.displayName,definitionId=definition.id,floorIndex=floor,frontEave=definition.defaultEave,backEave=definition.defaultEave,transform=new NodeTransform{position=position,yaw=rotation.eulerAngles.y,scale=house.transform.scale}});
                        if(!doc.Children(id).OfType<HouseFloorNode>().Any(f=>f.index==floor))doc.nodes.Add(new HouseFloorNode{id=Guid.NewGuid().ToString("N"),parentId=id,name=(floor+1)+"层",index=floor,elevation=(position.y-house.transform.position.y)/house.transform.scale});
                    });
                    owner.RefreshHouseFloorCuts(houseId,floor);pendingDefinition=null;selectedStructureId=created;owner.status.text="已新建房屋体块，请保存布局。";RefreshBuildingMode();
                }
                catch(Exception e){owner.status.text=e.Message;Debug.LogException(e,this);}
                return;
            }
            owner.status.text="请点击当前别墅的平台或露台上表面。";
        }
        void LateUpdate()
        {
            if(!owner||!BuildingMode)return;
            if(refreshRequested){refreshRequested=false;BuildBuildingMode();}
            if(!owner.transformHandles||!BuildingMode)return;
            if(!eaveMode&&pendingDefinition==null&&activeTab==ActionTab.Edit&&owner.Session.Document.Find(selectedStructureId) is SpatialNode selected&&owner.TryGetNodeObject(selectedStructureId,out var root))owner.transformHandles.Refresh(owner.sceneCamera,root.transform,selected is HouseBlockNode?HandleScaleMode.Volume:HandleScaleMode.Horizontal,selected is HouseBlockNode);
            else owner.transformHandles.Refresh(null,null);
        }
        void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint||!BuildingMode||!eaveMode||!(owner.Session.Document.Find(selectedStructureId) is HouseBlockNode node)||!owner.TryGetNodeObject(selectedStructureId,out var root))return;
            var view=root.GetComponentInChildren<HouseBlockView>();if(!view)return;var preview=(HouseBlockNode)node.Copy();if(eaveDragging){if(eaveSide>0)preview.frontEave=eavePreview;else preview.backEave=eavePreview;}
            foreach(int direction in new[]{-1,1})CurveScreenHandles.Draw(owner.sceneCamera,view.transform.TransformPoint(view.Handle(direction,preview)),new Color(.3f,1,.8f),12);
        }
        void OnDisable()=>EndBuildingMode();
    }
}

