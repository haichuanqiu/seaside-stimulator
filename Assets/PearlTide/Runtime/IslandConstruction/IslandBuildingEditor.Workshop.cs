using System;
using System.Linq;
using System.Collections.Generic;
using PearlTide.Model;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace PearlTide.Presentation
{
    // The workshop lives on the editor side. Only player commands enter here.
    public sealed partial class IslandBuildingEditor
    {
        PortView portUI;
        readonly Action[] quickActions=new Action[8];
        int shownActions, signature;
        bool detailed, wasSimple, dinnerPlacing;
        string localHint;
        float hintUntil;
        internal Func<Vector3> ShoreOrigin;
        Action resumeWalk;
        internal bool QuickMode => portUI && !detailed;
        internal RectTransform HouseHeader=>portUI && portUI.houseBack ? (RectTransform)portUI.houseBack.transform.parent : null;
        internal void BindWorkshop(PortView view,Action stroll)
        {
            portUI=view;
            BindGallery(view);
            BindObjectTools(view);
            if(view.houseTurn)
            {
                view.PositionHouseCommands();
                if(view.vineRadius)view.vineRadius.onValueChanged.AddListener(SetVineRadius);
                if(view.vineStrength)view.vineStrength.onValueChanged.AddListener(SetVineStrength);
                if(view.galleryClose)view.galleryClose.onClick.AddListener(()=>view.commit.onClick.Invoke());
                view.houseBack.onClick.AddListener(()=>Dispatch(()=>{
                    if(placing){BackOne();return;}
                    if(objectPageId!=null){ObjectStep(-1);return;}
                    if(CloseHouseFinishes())return;
                    if(Session.Document.Find(SelectedId) is HouseNode && !Editors.IsEditing)
                    {
                        detailed=false;
                        ReturnToSelection();
                        return;
                    }
                    BackOne();
                    if(Session?.Document.Find(SelectedId) is HouseNode && !Editors.IsEditing)FrameWork();
                }));
                view.houseTurn.onClick.AddListener(()=>Dispatch(()=>RotateBy(15)));
                view.houseRemove.onClick.AddListener(()=>Dispatch(()=>{
                    if(ActiveCurve is CurvePathBuildingHandler curve)curve.PausePointEditing();
                    Delete();
                }));
                view.houseUndo.onClick.AddListener(()=>view.undo.onClick.Invoke());
                view.houseRedo.onClick.AddListener(()=>view.redo.onClick.Invoke());
                view.homeTab.onClick.AddListener(()=>Dispatch(()=>HouseStep(0)));
                view.remodelTab.onClick.AddListener(()=>Dispatch(()=>HouseStep(1)));
                view.enterTab.onClick.AddListener(()=>Dispatch(()=>HouseStep(2)));
                view.wallsTab.onClick.AddListener(()=>Dispatch(()=>{
                    if(Session.Document.Find(SelectedId) is ItemNode plant && plant.Has<ClimbingVinePart>())
                    {ToggleVineTool(plant,false);return;}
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
                view.actions[slot].onClick.AddListener(()=>Dispatch(quickActions[slot]));
            }
            view.undo.onClick.AddListener(()=>Dispatch(()=>{if(Session.CanUndo) Session.Undo();}));
            view.redo.onClick.AddListener(()=>Dispatch(()=>{if(Session.CanRedo) Session.Redo();}));
            view.commit.onClick.AddListener(()=>Dispatch(()=>{
                if(placing)CancelBuildOperation();
                FinishEditing();
                if(!editing)resumeWalk();
            }));
            view.quitTask.onClick.AddListener(()=>Dispatch(BackOne));
            view.cabinet.onClick.AddListener(()=>Dispatch(()=>{
                if(view.full.activeSelf || detailed)SetBuildOptions(!optionsOpen);
                else Expanded();
            }));
            view.advancedBack.onClick.AddListener(()=>Dispatch(BackOne));
        }
        void Dispatch(Action a)
        {
            if(!editing || Session==null || a==null)return;
            try
            {
                hintUntil=0;
                a();
                signature=-1;
                if(editing)Refresh();
            }
            catch(Exception ex)
            {
                Tell(ex.Message);
                Debug.LogWarning("改造操作未能完成 "+ex.Message,this);
            }
        }

        void Tell(string s){localHint=s;hintUntil=Time.unscaledTime+4f;signature=-1;}
        void Expanded(Action open=null)
        {
            detailed=true;
            RevealOriginal();
            Refresh();
            open?.Invoke();
        }
        void BackOne()
        {
            if(placing){CancelBuildOperation();dinnerPlacing=false;return;}
            if(inventoryPanel.activeSelf || replacePanel.activeSelf || hierarchyPanel.activeSelf)
            {
                CancelBuildOperation();
                return;
            }
            if(optionsOpen){SetBuildOptions(false);return;}
            if(GetComponent<HouseBuildingHandler>()?.UI is HouseEditorUI house && house.BuildingMode)
            {
                house.StepBack();
                return;
            }
            if(GetComponent<YachtRouteEditor>() is YachtRouteEditor route && route.IsEditing)
            {
                route.End();
                detailed=false;return;
            }
            if(Editors.IsEditing && returnFromDetail && returnFromDetail.gameObject.activeSelf)
                returnFromDetail.onClick.Invoke();
            if(detailed || Editors.IsEditing || ordinaryProperties.OutlineEditorOpen)
            {
                if(ordinaryProperties.CloseLayer(this))return;
                detailed=false;return;
            }
            if(SelectedId!=null || activeAreaId!=null){CancelBuildOperation();return;}
            FinishEditing();
        }
        void HideOriginal()
        {
            wasSimple=true;
            close.transform.parent.gameObject.SetActive(false);
            constructionBudget.transform.parent.gameObject.SetActive(false);
            toolBar.gameObject.SetActive(false);
            propertiesPanel.SetActive(false);
            selectionActions.SetActive(false);
        }
        void RevealOriginal()
        {
            if(!wasSimple)return;
            wasSimple=false;
            close.transform.parent.gameObject.SetActive(true);
            constructionBudget.transform.parent.gameObject.SetActive(true);
            toolBar.gameObject.SetActive(true);
            if(editing)Refresh();
        }
        internal void WorkshopFrame(bool visible)
        {
            if(!portUI)return;
            if(!editing || !visible || Session==null)
            {
                if(Session==null)replacementPairs.Clear();
                portUI.bench.SetActive(false);portUI.full.SetActive(false);
                LeaveObjectPage();
                if(!editing){if(rightPanels)rightPanels.HeaderInset=0;RevealOriginal();signature=-1;detailed=false;dinnerPlacing=false;}
                return;
            }
            if(!placing)dinnerPlacing=false;
            bool browsing=inventoryPanel.activeSelf || hierarchyPanel.activeSelf || replacePanel.activeSelf;
            if(ShowObjectPage(browsing))return;
            LeaveObjectPage();
            if(placing && !browsing && !optionsOpen && !Editors.IsEditing && portUI.toolDock)
            {
                ShowPlacementPage();
                return;
            }
            bool fine=detailed || browsing || Editors.IsEditing || ordinaryProperties.OutlineEditorOpen || optionsOpen;
            portUI.bench.SetActive(true);
            bool houseScreen=ShowHouseStrip(fine,browsing);
            portUI.full.SetActive(fine && !houseScreen);
            if(rightPanels)rightPanels.HeaderInset=60f;
            portUI.undo.interactable=!placing && Session.CanUndo;
            portUI.redo.interactable=!placing && Session.CanRedo;
            portUI.cabinet.GetComponentInChildren<Text>(true).text=fine?(optionsOpen?"收起选项":"工具选项"):"精细工具";
            if(fine)
            {
                RevealOriginal();
                portUI.gallery.SetActive(false);
                portUI.detail.SetActive(false);
                portUI.shelf.SetActive(false);
                portUI.cost.transform.parent.gameObject.SetActive(false);
                close.transform.parent.gameObject.SetActive(optionsOpen);
                constructionBudget.transform.parent.gameObject.SetActive(false);
                var path=ActiveCurve;
                portUI.fullTip.text=GetComponent<YachtRouteEditor>() is YachtRouteEditor route && route.IsEditing?
                    "拖动航点改航线  ·  起点随码头移动":placing?"点地面放下  ·  T 转向  ·  Esc 取消":
                    browsing?(replacingFromCatalog?"挑新款保留原位  ·  可撤销试换":"点选或从手册拖出  ·  Esc 退一层"):
                    path!=null && PathGrid && path.Tool.PlacingEndpoint?"移动鼠标拉长路面  ·  点击确定终点  ·  Alt 自由放置":
                    path!=null && PathGrid?"拖动圆点  ·  点路中加点  ·  Alt 暂停端点吸附":
                    path!=null? (Session.Document.Find(SelectedId) is BoardwalkNode?
                    "拖动圆点改弯  ·  选末端接房或延伸":"拖动控制点改线形  ·  端点调起落"):
                    ordinaryProperties.OutlineEditorOpen?"拖动轮廓点塑形  ·  选中点可删除":
                    Interaction==BuildInteraction.Structure?"同层房间重叠会连通  ·  选体块调整屋顶":"右侧调整细节  ·  下方选分类";
                portUI.fullTip.text=constructionBudget.text.Replace("\n","  ")+"   ·   "+portUI.fullTip.text;
                signature=-1;
                return;
            }
            HideOriginal();
            var ui=portUI;
            ui.cost.text=constructionBudget.text;
            

            int next=HashCode.Combine(SelectedId,placingId,placing,Session.Revision,Time.unscaledTime<hintUntil,dinnerPlacing,activeAreaId);
            if(signature==next)return;
            signature=next;
            shownActions=0;
            var node=Session.Document.Find(SelectedId);
            bool browse=!placing && (node==null || node is AreaLayerNode);
            bool inside=houseScreen && node is HouseFloorNode;
            ui.gallery.SetActive(browse || inside);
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
                ShowGallery();
                ui.HideActions(0);
                return;
            }
            if(placing)
            {
                Title(dinnerPlacing?3:1,dinnerPlacing?"海风晚餐   ·   一桌两椅":("放置   ·   "+FindDefinition(placingId)?.displayName),
                  placingId==ArrivalDockDefinition.ItemId?"选深水区，给船留出航道  ·  左键放置  ·  保存后漫游":
                  dinnerPlacing?"选一片平坦的空地  ·  给两侧留出走动空间":"移动鼠标选位置  ·  点击放下  ·  Esc 取消");
                Add(28,"左转 15°",()=>RotateBy(-15));Add(29,"右转 15°",()=>RotateBy(15));
            }
            else if(node is BoardwalkNode pier) PierMenu(pier);
            else if(node is HouseNode && houseScreen)
            {

                ui.HideActions(0);
                return;
            }
            else if(node is HouseFloorNode floor)
            {
                if(inside){ShowGallery(floor);ui.HideActions(0);return;}
                Title(0,"室内   ·   "+DisplayName(floor),"点家具可换款  ·  左上切换网格  ·  Alt 自由摆放");
                var wings=Session.Document.Children(floor.parentId).OfType<HouseBlockNode>().Where(b=>b.floorIndex==floor.index).OrderByDescending(x=>x.coreOnly).ToArray();
                if(wings.Length>1)
                {
                    Add(28,"侧屋左转",()=>TurnWing(wings[1],-10));
                    Add(29,"侧屋右转",()=>TurnWing(wings[1],10));
                }
                Add(7,"摆家具",()=>OpenScopedBook(floor));
                Add(30,"找床",()=>SelectBed(floor));
                Add(24,"墙与屋顶",()=>Structure(floor.parentId));
                
            }
            else if(node is BezierStairNode flight)
            {
                Title(node is SlideNode?6:4,DisplayName(node)+$"   ·   宽 {flight.width:0.#} 米","保留两端改弯度  ·  进控制点调高度和转折");
                if(node is not SlideNode){Add(16,"加宽",()=>Width(.25f));Add(17,"收窄",()=>Width(-.25f));}
                BendActions();
                Points();
            }
            else if(node is ItemNode part) ItemMenu(part);
            else
            {
                Title(node is YachtNode?10:3,IsSupper(node)?"海风晚餐   ·   一桌两椅":DisplayName(node),"拖动调整位置  ·  细节和分组在精细工具里");
                if(node is YachtNode)Add(12,"编辑航线",()=>Expanded(GetComponent<YachtRouteEditor>().Begin));
                else {Add(29,"转向 15°",()=>RotateBy(15));Add(23,"复制",Duplicate);}
                if(node.GetType()==typeof(GroupNode))Add(7,"拆开组合",Ungroup);
                Removal();
            }
            if(Time.unscaledTime<hintUntil)ui.summary.text=localHint;
            ui.HideActions(shownActions);
            ui.quitTask.GetComponentInChildren<Text>().text=placing?"取消":"返回";
            var chosen=placing ? FindDefinition(placingId) : SelectedItemDefinition;
            if(chosen && chosen.icon)UseSprite(ui.subject,chosen.icon);
            if(!placing && node is ItemNode && shownActions<8)
            {
                Add(26,"定位",FrameWork);
                ui.HideActions(shownActions);
            }
        }
        void Title(int id,string name,string sub)
        {
            portUI.subject.texture=portUI.subjects;PortView.Paint(portUI.subject,id);portUI.focus.text=name;portUI.summary.text=sub;
        }
        void Add(int icon,string label,Action run,bool enabled=true)
        {
            int i=shownActions++;
            quickActions[i]=run;
            portUI.Callout(i,icon,label,enabled);
            ActionArt(portUI.drawings[i],icon);
            portUI.actions[i].image.color=new Color32(255,246,220,255);
        }
        void Removal()=>Add(22,"移除",Delete);
        void Seek<T>(string fallback) where T:BuildingNode
        {
            var n=Session.Document.nodes.OfType<T>().FirstOrDefault(x=>x is not BoardwalkNode {IsRailing:true});
            if(n==null){BeginPlacement(fallback);return;}
            SelectNode(n.id);
            FrameWork();
        }
        void FrameWork()
        {
            if(!SelectedObject || !sceneCamera.TryGetComponent<IslandOrbitCamera>(out var orbit))return;
            if(Session.Document.Find(SelectedId)?.GetType()==typeof(GroupNode))
            {
                orbit.FrameFloor(new Bounds(Session.Document.Center(SelectedId),Vector3.one*5),true);return;
            }
            var bounds=new Bounds(SelectedObject.position,Vector3.one*4f);
            foreach(var r in SelectedObject.GetComponentsInChildren<Renderer>())if(r.enabled && r is MeshRenderer)bounds.Encapsulate(r.bounds);
            if(bounds.size.magnitude<200)orbit.FrameFloor(bounds,true);
        }
        void SelectBed(HouseFloorNode f)
        {
            var bed=Session.Document.ItemsIn(f.id).OfType<ItemNode>().FirstOrDefault(i=>i.itemId.StartsWith("bed",StringComparison.Ordinal));
            if(bed==null)BeginPlacement("bed");else SelectNode(bed.id);
        }
        bool CloseHouseFinishes()
        {
            if(GetComponent<HouseBuildingHandler>()?.UI is not HouseEditorUI { HouseFinishesOpen:true } room)return false;
            room.CloseScope();
            return true;
        }

        void HouseStep(int mode)
        {
            if(placing)return;
            if(objectPageId!=null){ObjectStep(mode);return;}
            var node=Session.Document.Find(SelectedId);
            var floor=node as HouseFloorNode;
            var house=node as HouseNode ?? Session.Document.Find(floor?.parentId) as HouseNode;
            if(house==null)return;
            if(CloseHouseFinishes() && mode==0)return;
            if(GetComponent<HouseBuildingHandler>().UI is HouseEditorUI room && room.BuildingMode)
            {
                if(mode==2){room.ToggleCurvePage();return;}
                if(mode==1 && room.EditingCurve){room.ShowCurveDetails();return;}
                if(mode==1){room.TogglePlatformDetails();return;}
                room.ReturnToWholeHouse();
            }
            if(mode==0){SelectNode(house.id);FrameWork();}
            else if(mode==1){Structure(house.id);FrameWork();}
            else if(floor!=null)GetComponent<HouseBuildingHandler>().houseNavigation.NextFloor();
            else
            {
                var first=Session.Document.Children(house.id).OfType<HouseFloorNode>()
                    .OrderBy(x=>x.index<0?int.MaxValue:x.index).FirstOrDefault();
                if(first!=null)SelectNode(first.id);
            }
            // Reframe after the cutaway changes, including an empty upper floor.
            if(mode==2 && Session.Document.Find(SelectedId) is HouseFloorNode level && level.index>=0 &&
                sceneCamera.TryGetComponent<IslandOrbitCamera>(out var orbit))
            {
                bool found=TryFloorBounds(level,out var bounds);
                foreach(var block in Session.Document.Children(level.parentId).OfType<HouseBlockNode>())
                {
                    if(block.floorIndex!=level.index || FindDefinition(block.definitionId) is not HouseBlockDefinition def)continue;
                    var half=.5f*block.transform.scale*Vector3.Scale(block.dimensions,new Vector3(def.width,def.wallHeight,def.depth));
                    var center=block.transform.position;
                    center.y=block.GroundY+half.y;
                    if(!found){bounds=new Bounds(center,Vector3.zero);found=true;}
                    var rot=Quaternion.Euler(0,block.transform.yaw,0);
                    for(int i=0;i<8;i++)
                        bounds.Encapsulate(center+rot*new Vector3((i&1)==0?-half.x:half.x,(i&2)==0?-half.y:half.y,(i&4)==0?-half.z:half.z));
                }
                if(found){bounds.Expand(bounds.size*.22f);orbit.FrameFloor(bounds,true);}
            }
        }

        bool ShowHouseStrip(bool fine,bool browsing)
        {
            var ui=portUI;
            if(!ui.houseTurn)return false;
            var node=Session.Document.Find(SelectedId);
            var floor=node as HouseFloorNode;
            var house=node as HouseNode ?? (floor!=null?Session.Document.Find(floor.parentId) as HouseNode:null);
            var handler=house!=null?GetComponent<HouseBuildingHandler>():null;
            var room=handler?handler.UI as HouseEditorUI:null;
            bool structure=room && room.BuildingMode;
            bool show=house!=null && !placing && !browsing && (!fine || structure);
            bool catalogue=ui.galleryClose && !placing && !fine && (node==null || node is AreaLayerNode);
            ui.houseStrip.SetActive(show || catalogue);
            ui.undo.transform.parent.gameObject.SetActive(!show && !catalogue);
            if(!show && !catalogue)return false;
            ui.houseBack.transform.parent.gameObject.SetActive(show);
            if(ui.galleryClose)ui.galleryClose.gameObject.SetActive(catalogue);
            bool whole=show && !structure && floor==null;
            bool finishing=whole && room && room.HouseFinishesOpen;
            ui.houseTurn.gameObject.SetActive(whole && !finishing);
            ui.houseRemove.gameObject.SetActive(whole && !finishing);

            ui.houseUndo.interactable=Session.CanUndo;
            ui.houseRedo.interactable=Session.CanRedo;
            if(!show)return false;
            if(handler.houseNavigation.bar)handler.houseNavigation.bar.SetActive(false);
            if(room)room.ShowFloorActions(false);
            // The house and floor share the surface action, but only floors have a wall toggle.
            ui.wallsTab.gameObject.SetActive(whole && room || floor!=null && floor.index>=0);
            var surface=(RectTransform)ui.wallsTab.transform;
            surface.anchorMin=surface.anchorMax=new Vector2(whole?0:1,.5f);
            surface.anchoredPosition=new Vector2(whole?518:-162,0);
            if(whole)Tab(ui.wallsTab,"整屋材质",finishing);
            else if(floor!=null)
            {
                ui.wallsTab.image.color=ui.houseBack.image.color;
                ui.wallsTab.GetComponentInChildren<Text>(true).color=new Color32(255,249,227,255);
                IslandBuildingEditor.Caption(ui.wallsTab,"切换墙面");
            }
            bool platform=structure && room.PlatformSelected;
            bool shaping=structure && room.EditingCurve;
            Tab(ui.homeTab,platform?"平台":DisplayName(house),whole && !finishing);
            ui.remodelTab.gameObject.SetActive(floor==null);
            ui.enterTab.gameObject.SetActive(!structure || room.CanEditCurve);
            ((RectTransform)ui.enterTab.transform).anchoredPosition=new Vector2(floor==null?384:269,0);
            Tab(ui.remodelTab,platform?"修改":"修房",structure && !shaping);
            Tab(ui.enterTab,structure?(platform?"平台曲线":"体块曲线"):floor!=null?DisplayName(floor)+"  ›":"进入",shaping || floor!=null);
            return true;

        }

        static void Tab(Button button,string label,bool active)
        {
            var caption=button.GetComponentInChildren<Text>(true);
            caption.text=label;
            button.image.color=active?new Color32(255,205,105,255):new Color32(7,58,67,0);
            caption.color=active?new Color32(15,66,67,255):new Color32(255,249,227,255);
        }

        void Structure(string id)
        {
            SelectNode(id);
            Expanded(()=>(GetComponent<HouseBuildingHandler>().UI as HouseEditorUI)?.ResumeStructure(id));
        }
        void TurnWing(HouseBlockNode b,float deg)
        {
            var level=Session.Document.Children(b.parentId).OfType<HouseFloorNode>().FirstOrDefault(f=>f.index==b.floorIndex);
            HouseStructureOperations.ApplyTransform(this,b.id,b.transform.position,b.dimensions,b.transform.yaw+deg);
            if(level!=null && SelectedId!=level.id) SelectNode(level.id);
            Tell($"侧屋已转至 {Mathf.Repeat(b.transform.yaw+deg,360):0}°  ·  同层交界已重算，撤销可恢复");
        }

        bool IsSupper(BuildingNode node)=>node!=null&&node.GetType()==typeof(GroupNode)&&Session.Document.Children(node.id).OfType<ItemNode>().Any(q=>q.itemId=="restaurant-table");
        void ItemMenu(ItemNode item)
        {
            var pool=item.Has<PoolPart>();
            var shape=ordinaryProperties.CanReshape;
            var replace=ReplacementsFor(SelectedItemDefinition).Any(q=>q.id!=item.itemId);
            Title(pool?5:7,DisplayName(item),shape?"选轮廓拖动节点  ·  也可直接拖动整个物件":replace?
               "拖动改位置  ·  换款保留原位和朝向  ·  不合适可撤销":"拖动改位置  ·  Alt 暂时自由  ·  可选择精细工具");
            if(pool) Add(5,"改成浅塘",SculptPond);
            if(item.Has<FurniturePathPart>())Add(19,"加一道弧",BowSeat);
            if(shape) Add(21,item.Has<FurniturePathPart>()?"调整弧线":"修改轮廓",()=>Expanded(ordinaryProperties.ShapeNow));
            if(!IsWallMounted(item)&& !UsesAnchors(item)) Add(29,"转向 15°",()=>RotateBy(15));
            if(replace)Add(31,"原位换款",ShowReplacementCatalog);
            if(ordinaryProperties.HasPigment)Add(27,"颜色材质",()=>Expanded(ordinaryProperties.PaintNow));
            if(item.Has<CurtainPart>())Add(0,"开关窗帘",ordinaryProperties.ToggleShade);
            Add(23,"复制",Duplicate);
            
            Removal();
        }
        void SculptPond()
        {
            var current=Session.Document.Find(SelectedId) as ItemNode;
            if(current==null)return;
            // Change the existing basin in a single history entry. The pool owns the attached ladder corrections.
            Session.Execute("浅塘轮廓",doc=>{
                var basin=(ItemNode)doc.Require(SelectedId);
                var water=basin.RequirePart<PoolPart>();
                water.EditShape(doc,basin,()=>{
                    var shape=PlatformOutline.Rectangle();
                    for(int j=0;j<4;j++)
                    {
                        var side=shape.sides[j];
                        var q=side[0];
                        float angle=j*Mathf.PI/2;
                        q.point=new Vector2(-Mathf.Cos(angle)*.54f,-Mathf.Sin(angle)*.36f);
                        q.outgoing=new Vector2(Mathf.Sin(angle)*.30f,-Mathf.Cos(angle)*.20f);
                        q.incoming=-q.outgoing;
                        side[0]=q;
                    }
                    water.shape=shape;
                });
            });
            Tell("保留了原来的泳池与水位  ·  拖轮廓点可继续调整岸线");
        }
        void BowSeat()
        {
            Session.Execute("弧形家具",doc=>{
                var shape=((ItemNode)doc.Require(SelectedId)).RequirePart<FurniturePathPart>().shape;
                var side=shape.sides[0];int i=Mathf.Max(0,(side.Count-2)/2);
                var a=side[i];var b=side[i+1];
                var offset=Vector2.Perpendicular(b.point-a.point)*.12f;
                a.outgoing+=offset;b.incoming+=offset;a.straightToNext=false;
                side[i]=a;side[i+1]=b;
            });
        }
        void PierMenu(BoardwalkNode pier)
        {
            bool rail=pier.IsRailing;
            Title(4,DisplayName(pier)+(rail?$"   ·   偏移 {pier.lateralOffset:0.##} 米":$"   ·   宽 {pier.width:0.##} 米"),
                $"{pier.points.Count} 个节点  ·  左右弯保留端点  ·  接房或延伸请选端点");
            Add(16,rail?"外移":"加宽 0.5m",()=>Width(rail?.1f:.5f),rail||pier.width<5);
            Add(17,rail?"内移":"收窄 0.5m",()=>Width(rail?-.1f:-.5f),rail||pier.width>.8f);
            if(!rail)
            {
                BendActions();
                Add(20,"端点连接",()=>Expanded(()=>{
                    int end=pier.points[^1].target==null?pier.points.Count-1:0;
                    var handler=GetComponent<BoardwalkBuildingHandler>();
                    handler.ResumePointEditing();
                    handler.boardwalkEditor.SelectEndpoint(pier.id,pier.points[end].id);
                    if(pier.points[end].target==null)handler.boardwalkEditor.ToggleHouseMenu();
                }));
            }
            Points();
            Removal();
        }
        void Points()=>Add(21,"控制点",()=>Expanded(()=> (HandlerFor(Session.Document.Find(SelectedId)) as CurvePathBuildingHandler)?.ResumePointEditing()));
        void BendActions()
        {
            Add(18,"向左弯",()=>Arc(-1));
            Add(19,"向右弯",()=>Arc(1));
        }
        void Width(float delta)
        {
            Session.Execute("改变宽度",doc=>{
                var node=doc.Require(SelectedId);
                if(node is BoardwalkNode w)
                    w.PathAdjustment=Mathf.Clamp(w.PathAdjustment+delta,w.IsRailing?-5:.8f,5);
                else if(node is BezierStairNode s)s.width=Mathf.Clamp(s.width+delta,.25f,20);
            });
        }
        void Arc(float sign)
        {
            var n=Session.Document.Require(SelectedId);
            var resolved=n is BezierStairNode stair?Anchors.StairControls(stair):null;
            var knots=n is BoardwalkNode path?Anchors.LocalPoints(path).ToArray():resolved.Where((_,i)=>i%3==0).ToArray();
            int span=Enumerable.Range(0,knots.Length-1).OrderByDescending(k=>(knots[k+1]-knots[k]).sqrMagnitude).First();
            var chord=knots[span+1]-knots[span];
            var lateral=Vector3.Cross(Vector3.up,chord).normalized*(sign*Mathf.Clamp(chord.magnitude*.16f,.4f,3f));
            Session.Execute("调整弯度",doc=>{
                var node=doc.Require(SelectedId);
                // Inner handles are regenerated from knots. Move the bend itself
                // when the selected span has no freely editable handles.
                if(node is BezierStairNode flight && (knots.Length>2 || flight.startAnchor!=null && flight.endAnchor!=null))
                {
                    var curve=flight.path;
                    curve.SetControlPoints(resolved);
                    if(knots.Length==2)curve.SplitSpan(0,.5f);
                    int bend=span==0?1:span;
                    curve.Points[bend].position+=lateral;
                    curve.SetControlPoints(CreateAnchorResolver(doc).StairControls(flight));
                    return;
                }
                var points=node is BoardwalkNode pier?pier.points:((BezierStairNode)node).path.Points;
                var a=points[span];var b=points[span+1];
                a.outgoing=(a.outgoing??(knots[span+1]-knots[Math.Max(span-1,0)])/6f)+lateral;
                b.incoming=(b.incoming??(knots[span]-knots[Math.Min(span+2,knots.Length-1)])/6f)+lateral;
            });
        }
        internal void BeginSupper()
        {
            if(!editing)return;
            ClearPlacementPreview();
            BeginPlacement("restaurant-table");
            dinnerPlacing=placing && placingId=="restaurant-table";
        }
        const float DinnerSeatOffset=2*Pitch;
        void DrawDinnerSeats(Transform parent)
        {
            if(!dinnerPlacing||placingId!="restaurant-table")return;
            var tableSize=catalog.Find(placingId).PlacementDimensions;
            var seat=catalog.Find("restaurant-chair");
            var seatSize=seat.PlacementDimensions;
            foreach(var side in new[]{-1,1})
            {
                // The preview matrix already scales the entire group by the table dimensions.
                var chair=Instantiate(seat.prefab,parent,false);
                chair.transform.localScale=new Vector3(seatSize.x/tableSize.x,1,seatSize.z/tableSize.z);
                chair.transform.localPosition=Vector3.forward*(side*DinnerSeatOffset/tableSize.z);
                chair.transform.localRotation=Quaternion.Euler(0,side>0?180:0,0);
            }
        }
        string SupperGroup(Vector3 pos,float yaw)
        {
            string id=Guid.NewGuid().ToString("N");
            Session.Execute("海风晚餐",doc=>{
                doc.nodes.Add(new GroupNode{id=id,parentId=placementParent??""});
                for(int side=-1;side<=1;side++)
                {
                    string asset=side==0?"restaurant-table":"restaurant-chair";
                    var def=catalog.Find(asset);
                    if(!Available(def))throw new InvalidOperationException("缺少餐桌或座椅");
                    var item=def.Initialize(new ItemNode{id=Guid.NewGuid().ToString("N"),itemId=asset,parentId=id,
                        dimensions=def.PlacementDimensions,
                        transform=new NodeTransform{position=pos+Quaternion.Euler(0,yaw,0)*Vector3.forward*(side*DinnerSeatOffset),
                        yaw=Mathf.Repeat(yaw+(side>0?180:0),360)}});
                    doc.nodes.Add(item);
                }
            });
            dinnerPlacing=false;
            Tell("可整组移动  ·  保存后走近餐椅入座，等候同桌的客人");
            return id;
        }
    }
}
