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
    internal sealed class BuildWorkshopController : IWorkshopGallery
    {
        readonly IslandBuildingEditor _owner;
        internal BuildWorkshopController(IslandBuildingEditor _owner) => this._owner = _owner;

        readonly Dictionary<string, Texture2D> glyphs = new();
        internal void ActionArt(RawImage image,int index)
        {
            string id=index switch{
                28=>"Undo",29=>"Redo",22=>"Trash",23=>"Copy",31=>"Replace",26 or 30=>"Pin",
                24=>"Layers",25=>"House",7=>"Furnish",0=>"Back",12=>"Edit",_=>null
            };
            image.color=Color.white;
            if(id==null)return;
            if(!glyphs.TryGetValue(id,out var texture))
                glyphs[id]=texture=Resources.Load<Texture2D>("PearlTide/BuildActions/"+id);
            if(texture){image.texture=texture;image.uvRect=new Rect(0,0,1,1);image.color=new Color(.08f,.32f,.32f);}
        }

        public IEnumerable<GalleryEntry> Items(WorkshopCatalog.Category category, HouseFloorNode floor)
        {
            if (floor==null && category.includeDinnerPlan && _owner.Permit?.Invoke("lesson-supper") != false)
                yield return new GalleryEntry(_owner.FindDefinition("restaurant-table"), true);
            foreach (var id in category.islandItems)
            {
                var item = _owner.catalog.FindDefinition(id);
                if (item && item.icon && _owner.ToolsFeature.CanOffer(item,floor) &&
                    (floor!=null || !item.HasTag("floor-space")))
                {
                    yield return new GalleryEntry(item);
                }
            }
        }

        public void BindDrag(Button tile,ScrollRect scroll,GalleryEntry entry,bool replacing)
        {
            var drag=tile.GetComponent<CatalogCardDrag>();
            if(!drag && !replacing)drag=tile.gameObject.AddComponent<CatalogCardDrag>();
            if(!drag)return;
            if(replacing){drag.enabled=false;return;}
            drag.BindGallery(entry,_owner,scroll);
        }

        public void Select(GalleryEntry entry, bool replace)
        {
            var definition = entry.Item;
            if (entry.IsDinnerPlan) { _owner.BeginSupper(); return; }
            if (!_owner.Available(definition)) return;
            if (replace)
            {
                if (_owner.objectPageId != _owner.SelectedId) return;
                _owner.ObjectToolsFeature.EndSwap();
                if (_owner.SelectedItemDefinition?.id != definition.id) _owner.Replace(definition.id);
                return;
            }
            _owner.BeginPlacement(definition.id,entry.Form);
        }

        public void Dispatch(Action a)
        {
            if(!_owner.editing || _owner.Session==null || a==null)return;
            try
            {
                _owner.hintUntil=0;
                a();
                _owner.signature=-1;
                if(_owner.editing)_owner.Refresh();
            }
            catch(Exception ex)
            {
                Tell(ex.Message);
                Debug.LogWarning("改造操作未能完成 "+ex.Message,_owner);
            }
        }

        void Tell(string s){_owner.localHint=s;_owner.hintUntil=Time.unscaledTime+4f;_owner.signature=-1;}
        internal void Expanded(Action open=null)
        {
            _owner.detailed=true;
            RevealOriginal();
            _owner.Refresh();
            open?.Invoke();
        }
        internal void BackOne()
        {
            if(_owner.placing){_owner.ToolsFeature.CancelBuildOperation();_owner.dinnerPlacing=false;return;}
            if(_owner.inventoryPanel.activeSelf || _owner.replacePanel.activeSelf || _owner.hierarchyPanel.activeSelf)
            {
                _owner.ToolsFeature.CancelBuildOperation();
                return;
            }
            if(_owner.optionsOpen){_owner.HandbookFeature.SetBuildOptions(false);return;}
            if(_owner.GetComponent<HouseBuildingHandler>()?.UI is HouseEditorUI house && house.BuildingMode)
            {
                house.StepBack();
                return;
            }
            if(_owner.GetComponent<YachtRouteEditor>() is YachtRouteEditor route && route.IsEditing)
            {
                route.End();
                _owner.detailed=false;return;
            }
            if(_owner.Editors.IsEditing && _owner.returnFromDetail && _owner.returnFromDetail.gameObject.activeSelf)
                _owner.returnFromDetail.onClick.Invoke();
            if(_owner.detailed || _owner.Editors.IsEditing || _owner.ordinaryProperties.OutlineEditorOpen)
            {
                if(_owner.ordinaryProperties.CloseLayer(_owner))return;
                _owner.detailed=false;return;
            }
            if(_owner.SelectedId!=null || _owner.activeAreaId!=null){_owner.ToolsFeature.CancelBuildOperation();return;}
            _owner.FinishEditing();
        }
        internal void HideOriginal()
        {
            _owner.wasSimple=true;
            _owner.close.transform.parent.gameObject.SetActive(false);
            _owner.constructionBudget.transform.parent.gameObject.SetActive(false);
            _owner.toolBar.gameObject.SetActive(false);
            _owner.propertiesPanel.SetActive(false);
            _owner.selectionActions.SetActive(false);
        }
        internal void RevealOriginal()
        {
            if(!_owner.wasSimple)return;
            _owner.wasSimple=false;
            _owner.close.transform.parent.gameObject.SetActive(true);
            _owner.constructionBudget.transform.parent.gameObject.SetActive(true);
            _owner.toolBar.gameObject.SetActive(true);
            if(_owner.editing)_owner.Refresh();
        }
        internal void Title(int id,string name,string sub="")
        {
            _owner.portUI.subject.texture=_owner.portUI.subjects;PortView.Paint(_owner.portUI.subject,id);_owner.portUI.focus.text=name;_owner.portUI.summary.text=sub;
        }
        internal void Add(int icon,string label,Action run,bool enabled=true)
        {
            int i=_owner.shownActions++;
            _owner.quickActions[i]=run;
            _owner.portUI.Callout(i,icon,label,enabled);
            ActionArt(_owner.portUI.drawings[i],icon);
            _owner.portUI.actions[i].image.color=new Color32(255,246,220,255);
        }
        internal void Removal()=>Add(22,"移除",_owner.Delete);
        void Seek<T>(string fallback) where T:BuildingNode
        {
            var n=_owner.Session.Document.nodes.OfType<T>().FirstOrDefault(x=>x is not BoardwalkNode {IsRailing:true});
            if(n==null){_owner.BeginPlacement(fallback);return;}
            _owner.SelectNode(n.id);
            FrameWork();
        }
        internal void FrameWork()
        {
            if(!_owner.SelectedObject || !_owner.sceneCamera.TryGetComponent<IslandOrbitCamera>(out var orbit))return;
            if(_owner.Session.Document.Find(_owner.SelectedId)?.GetType()==typeof(GroupNode))
            {
                orbit.FrameFloor(new Bounds(_owner.Session.Document.Center(_owner.SelectedId),Vector3.one*5),true);return;
            }
            var bounds=new Bounds(_owner.SelectedObject.position,Vector3.one*4f);
            foreach(var r in _owner.SelectedObject.GetComponentsInChildren<Renderer>())if(r.enabled && r is MeshRenderer)bounds.Encapsulate(r.bounds);
            if(bounds.size.magnitude<200)orbit.FrameFloor(bounds,true);
        }
        internal void SelectBed(HouseFloorNode f)
        {
            var bed=_owner.Session.Document.ItemsIn(f.id).OfType<ItemNode>().FirstOrDefault(i=>i.itemId.StartsWith("bed",StringComparison.Ordinal));
            if(bed==null)_owner.BeginPlacement("bed");else _owner.SelectNode(bed.id);
        }
        internal bool CloseHouseFinishes()
        {
            if(_owner.GetComponent<HouseBuildingHandler>()?.UI is not HouseEditorUI { HouseFinishesOpen:true } room)return false;
            room.CloseScope();
            return true;
        }

        internal void HouseStep(int mode)
        {
            if(_owner.placing)return;
            if(_owner.objectPageId!=null){_owner.ObjectToolsFeature.ObjectStep(mode);return;}
            var node=_owner.Session.Document.Find(_owner.SelectedId);
            var floor=node as HouseFloorNode;
            var house=node as HouseNode ?? _owner.Session.Document.Find(floor?.parentId) as HouseNode;
            if(house==null)return;
            // On a storey the second and third tabs are the floor selector and finishes.
            if(floor is {index:>=0} && _owner.GetComponent<HouseBuildingHandler>().UI is HouseEditorUI {BuildingMode:false} interior)
            {
                if(mode==2){interior.ToggleHouseFinishes();return;}
                if(mode==1)mode=2;
            }
            if(CloseHouseFinishes() && mode==0 && floor==null)return;
            if(_owner.GetComponent<HouseBuildingHandler>().UI is HouseEditorUI room && room.BuildingMode)
            {
                if(mode==2){room.ToggleCurvePage();return;}
                if(mode==1 && room.EditingCurve){room.ShowCurveDetails();return;}
                if(mode==1)return;
                room.ReturnToWholeHouse();
            }
            if(mode==0){_owner.SelectNode(house.id);FrameWork();}
            else if(mode==1){Structure(house.id);FrameWork();}
            else if(floor!=null)_owner.GetComponent<HouseBuildingHandler>().houseNavigation.NextFloor();
            else
            {
                var first=_owner.Session.Document.Children(house.id).OfType<HouseFloorNode>()
                    .OrderBy(x=>x.index<0?int.MaxValue:x.index).FirstOrDefault();
                if(first!=null)_owner.SelectNode(first.id);
            }
            // Reframe after the cutaway changes, including an empty upper floor.
            if(mode==2 && _owner.Session.Document.Find(_owner.SelectedId) is HouseFloorNode level && level.index>=0 &&
                _owner.sceneCamera.TryGetComponent<IslandOrbitCamera>(out var orbit))
            {
                bool found=_owner.TryFloorBounds(level,out var bounds);
                foreach(var block in _owner.Session.Document.Children(level.parentId).OfType<HouseBlockNode>())
                {
                    if(block.floorIndex!=level.index || _owner.FindDefinition(block.definitionId) is not HouseBlockDefinition def)continue;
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

        internal bool ShowHouseStrip(bool fine,bool browsing,out bool finishing)
        {
            finishing=false;
            var ui=_owner.portUI;
            if(!ui.houseTurn)return false;
            var node=_owner.Session.Document.Find(_owner.SelectedId);
            var floor=node as HouseFloorNode;
            var house=node as HouseNode ?? (floor!=null?_owner.Session.Document.Find(floor.parentId) as HouseNode:null);
            var handler=house!=null?_owner.GetComponent<HouseBuildingHandler>():null;
            var room=handler?handler.UI as HouseEditorUI:null;
            bool structure=room && room.BuildingMode;
            bool show=house!=null && !_owner.placing && !browsing && (!fine || structure);
            bool catalogue=ui.galleryClose && !_owner.placing && !fine && (node==null || node is AreaLayerNode);
            ui.houseStrip.SetActive(show || catalogue);
            ui.undo.transform.parent.gameObject.SetActive(!show && !catalogue);
            if(!show && !catalogue)return false;
            ui.houseBack.transform.parent.gameObject.SetActive(show);
            if(ui.galleryClose)ui.galleryClose.gameObject.SetActive(catalogue);
            bool whole=show && !structure && floor==null;
            finishing=show && room && room.HouseFinishesOpen;
            ui.houseTurn.gameObject.SetActive(whole && !finishing);
            ui.houseRemove.gameObject.SetActive(whole && !finishing);

            ui.houseUndo.interactable=_owner.Session.CanUndo;
            ui.houseRedo.interactable=_owner.Session.CanRedo;
            if(!show)return false;
            if(handler.houseNavigation.bar)handler.houseNavigation.bar.SetActive(false);
            if(room)room.ShowFloorActions(false);
            // The house and floor share the surface action, but only floors have a wall toggle.
            ui.wallsTab.gameObject.SetActive(whole && room || floor!=null && floor.index>=0);
            var surface=(RectTransform)ui.wallsTab.transform;
            surface.anchorMin=surface.anchorMax=new Vector2(whole?0:1,.5f);
            surface.anchoredPosition=new Vector2(whole?518:-162,0);
            if(whole)IslandBuildingEditor.Tab(ui.wallsTab,"整屋材质",finishing);
            else if(floor!=null)
            {
                ui.wallsTab.image.color=ui.houseBack.image.color;
                ui.wallsTab.GetComponentInChildren<Text>(true).color=new Color32(255,249,227,255);
                IslandBuildingEditor.Caption(ui.wallsTab,"切换墙面");
            }
            bool platform=structure && room.PlatformSelected;
            bool shaping=structure && room.EditingCurve;
            IslandBuildingEditor.Tab(ui.homeTab,_owner.DisplayName(house),whole && !finishing);
            if(!structure && floor is {index:>=0} && room)
            {
                ui.remodelTab.gameObject.SetActive(true);
                ui.enterTab.gameObject.SetActive(true);
                ((RectTransform)ui.enterTab.transform).anchoredPosition=new Vector2(384,0);
                IslandBuildingEditor.Tab(ui.remodelTab,_owner.DisplayName(floor)+"  ›",!finishing);
                IslandBuildingEditor.Tab(ui.enterTab,"本层材质",finishing);
                return true;
            }
            ui.remodelTab.gameObject.SetActive(floor==null);
            ui.enterTab.gameObject.SetActive(!structure || room.CanEditCurve);
            ((RectTransform)ui.enterTab.transform).anchoredPosition=new Vector2(floor==null?384:269,0);
            IslandBuildingEditor.Tab(ui.remodelTab,"修房",structure && !shaping);
            IslandBuildingEditor.Tab(ui.enterTab,structure?(platform?"平台曲线":"体块曲线"):floor!=null?_owner.DisplayName(floor)+"  ›":"进入",shaping || floor!=null);
            return true;

        }

        internal void Structure(string id)
        {
            _owner.SelectNode(id);
            Expanded(()=>(_owner.GetComponent<HouseBuildingHandler>().UI as HouseEditorUI)?.ResumeStructure(id));
        }
        internal void TurnWing(HouseBlockNode b,float deg)
        {
            var level=_owner.Session.Document.Children(b.parentId).OfType<HouseFloorNode>().FirstOrDefault(f=>f.index==b.floorIndex);
            HouseStructureOperations.ApplyTransform(_owner,b.id,b.transform.position,b.dimensions,b.transform.yaw+deg);
            if(level!=null && _owner.SelectedId!=level.id) _owner.SelectNode(level.id);
            Tell($"侧屋已转至 {Mathf.Repeat(b.transform.yaw+deg,360):0}°  ·  同层交界已重算，撤销可恢复");
        }

        internal bool IsSupper(BuildingNode node)=>node!=null&&node.GetType()==typeof(GroupNode)&&_owner.Session.Document.Children(node.id).OfType<ItemNode>().Any(q=>q.itemId=="restaurant-table");
        internal void ItemMenu(ItemNode item)
        {
            var pool=item.Has<PoolPart>();
            var shape=_owner.ordinaryProperties.CanReshape;
            var replace=_owner.ReplacementsFor(_owner.SelectedItemDefinition).Any(q=>q.id!=item.itemId);
            Title(pool?5:7,_owner.DisplayName(item));
            if(pool) Add(5,"改成浅塘",SculptPond);
            if(item.Has<FurniturePathPart>())Add(19,"加一道弧",BowSeat);
            if(shape) Add(21,item.Has<FurniturePathPart>()?"调整弧线":"修改轮廓",()=>Expanded(_owner.ordinaryProperties.ShapeNow));
            if(!_owner.IsWallMounted(item)&& !_owner.UsesAnchors(item)) Add(29,"转向 15°",()=>_owner.RotationFeature.RotateBy(15));
            if(replace)Add(31,"原位换款",_owner.ToolsFeature.ShowReplacementCatalog);
            if(_owner.ordinaryProperties.HasPigment)Add(27,"颜色材质",()=>Expanded(_owner.ordinaryProperties.PaintNow));
            if(item.Has<CurtainPart>())Add(0,"开关窗帘",_owner.ordinaryProperties.ToggleShade);
            if(_owner.CanDuplicate(item))Add(23,"复制",_owner.Duplicate);

            Removal();
        }
        internal void SculptPond()
        {
            var current=_owner.Session.Document.Find(_owner.SelectedId) as ItemNode;
            if(current==null)return;
            // Change the existing basin in a single history entry. The pool owns the attached ladder corrections.
            _owner.Session.Execute("浅塘轮廓",doc=>{
                var basin=(ItemNode)doc.Require(_owner.SelectedId);
                var water=basin.RequirePart<PoolPart>();
                water.EditShape(doc,basin,()=>{
                    var pool=_owner.SelectedObject.GetComponentInChildren<CurvedPool>();
                    var scale=pool && pool.Frame ? pool.Frame.lossyScale : Vector3.one;
                    var shape=PlatformOutline.Rectangle();
                    foreach(var side in shape.sides)
                    {
                        var knot=side[0];
                        knot.point*=new Vector2(1.08f,.72f);
                        side[0]=knot;
                    }
                    water.shape=CurveTemplates.Create(shape,0,new Vector2(scale.x,scale.z));
                });
            });
            Tell("保留了原来的泳池与水位  ·  拖轮廓点可继续调整岸线");
        }
        internal void BowSeat()
        {
            _owner.Session.Execute("弧形家具",doc=>{
                var shape=((ItemNode)doc.Require(_owner.SelectedId)).RequirePart<FurniturePathPart>().shape;
                var side=shape.sides[0];
                int i=side.Count/2;
                var seat=_owner.SelectedObject.GetComponentInChildren<CurvedFurniture>();
                var scale=seat ? seat.transform.lossyScale : Vector3.one;
                var size=new Vector2(scale.x,scale.z);
                if(side.Count%2==0 || side[i].corner)
                {
                    if(side.Count>=23)throw new InvalidOperationException(GameText.Get("OutlineEditTool.StraightClick"));
                    i=shape.Split(0,i-1,.5f,false,size);
                }
                var bow=Vector2.Perpendicular(side[i+1].point-side[i-1].point)*.09f;
                shape.Move(0,i,side[i].point+bow,size);
                if(!shape.Valid())throw new InvalidOperationException("弧度超出了可用范围");
            });
        }
        internal void PierMenu(BoardwalkNode pier)
        {
            bool rail=pier.IsRailing;
            Title(4,_owner.DisplayName(pier)+(rail?$"   ·   偏移 {pier.lateralOffset:0.##} 米":$"   ·   宽 {pier.width:0.##} 米"),
                $"{pier.points.Count} 个节点");
            Add(16,rail?"外移":"加宽 0.5m",()=>Width(rail?.1f:.5f),rail||pier.width<5);
            Add(17,rail?"内移":"收窄 0.5m",()=>Width(rail?-.1f:-.5f),rail||pier.width>.8f);
            if(!rail)
            {
                BendActions();
            }
            Points();
            Removal();
        }
        internal void Points()=>Add(21,"控制点",()=>Expanded(()=> (_owner.HandlerFor(_owner.Session.Document.Find(_owner.SelectedId)) as CurvePathBuildingHandler)?.ResumePointEditing()));
        internal void BendActions()
        {
            Add(18,"向左弯",()=>Arc(-1));
            Add(19,"向右弯",()=>Arc(1));
        }
        internal void Width(float delta)
        {
            _owner.Session.Execute("改变宽度",doc=>{
                var node=doc.Require(_owner.SelectedId);
                if(node is BoardwalkNode w)
                    w.PathAdjustment=Mathf.Clamp(w.PathAdjustment+delta,w.IsRailing?-5:.8f,5);
                else if(node is BezierStairNode s)s.width=Mathf.Clamp(s.width+delta,.25f,20);
            });
        }
        internal void Arc(float sign)
        {
            var n=_owner.Session.Document.Require(_owner.SelectedId);
            var resolved=n is BezierStairNode stair?_owner.Anchors.StairControls(stair):null;
            var knots=n is BoardwalkNode path?_owner.Anchors.LocalPoints(path).ToArray():resolved.Where((_,i)=>i%3==0).ToArray();
            int span=Enumerable.Range(0,knots.Length-1).OrderByDescending(k=>(knots[k+1]-knots[k]).sqrMagnitude).First();
            var chord=knots[span+1]-knots[span];
            var lateral=Vector3.Cross(Vector3.up,chord).normalized*(sign*Mathf.Clamp(chord.magnitude*.16f,.4f,3f));
            _owner.Session.Execute("调整弯度",doc=>{
                var node=doc.Require(_owner.SelectedId);
                if(node is BoardwalkNode pier)
                {
                    var point=BoardwalkPointData.Free((knots[span]+knots[span+1])*.5f+lateral);
                    BoardwalkPathEditor.InsertPoint(doc,pier.id,span,.5f,point);
                    BoardwalkPathEditor.RefitDeckRails(_owner,doc,pier.id);
                    return;
                }
                var flight=(BezierStairNode)node;
                var curve=flight.path;
                curve.SetControlPoints(resolved);
                int bend=span==0?1:span;
                if(knots.Length==2 || curve.Points[bend].rightAngleTurn!=0)
                {
                    curve.SplitSpan(span,.5f);
                    bend=span+1;
                }
                curve.Points[bend].position+=lateral;
                curve.SetControlPoints(_owner.CreateAnchorResolver(doc).StairControls(flight));
            });
        }
        internal void DrawDinnerSeats(Transform parent)
        {
            if(!_owner.dinnerPlacing||_owner.placingId!="restaurant-table")return;
            var tableSize=_owner.catalog.Find(_owner.placingId).PlacementDimensions;
            var seat=_owner.catalog.Find("restaurant-chair");
            var seatSize=seat.PlacementDimensions;
            var candle=IslandBuildingEditor.Instantiate(_owner.catalog.Find("resort-candle").prefab,parent,false).transform;
            candle.localPosition=Vector3.up*.81f;
            candle.localScale=new Vector3(1/tableSize.x,1,1/tableSize.z);
            foreach(var side in new[]{-1,1})
            {
                // The preview matrix already scales the entire group by the table dimensions.
                var chair=IslandBuildingEditor.Instantiate(seat.prefab,parent,false);
                chair.transform.localScale=new Vector3(seatSize.x/tableSize.x,1,seatSize.z/tableSize.z);
                chair.transform.localPosition=Vector3.forward*(side*IslandBuildingEditor.DinnerSeatOffset/tableSize.z);
                chair.transform.localRotation=Quaternion.Euler(0,side>0?180:0,0);
            }
        }
        internal string SupperGroup(Vector3 pos,float yaw,string parent=null)
        {
            string id=Guid.NewGuid().ToString("N");
            _owner.Session.Execute("海风晚餐",doc=>{
                doc.nodes.Add(new GroupNode{id=id,parentId=parent??_owner.placementParent??""});
                for(int side=-1;side<=2;side++)
                {
                    string asset=side==2?"resort-candle":side==0?"restaurant-table":"restaurant-chair";
                    var def=_owner.catalog.Find(asset);
                    if(!_owner.Available(def))throw new InvalidOperationException("缺少餐桌或座椅");
                    var item=def.Initialize(new ItemNode{id=Guid.NewGuid().ToString("N"),itemId=asset,parentId=id,
                        dimensions=def.PlacementDimensions,
                        transform=new NodeTransform{position=pos+(side==2?Vector3.up*.81f:Quaternion.Euler(0,yaw,0)*Vector3.forward*(side*IslandBuildingEditor.DinnerSeatOffset)),
                        yaw=Mathf.Repeat(yaw+(side>0?180:0),360)}});
                    doc.nodes.Add(item);
                }
            });
            _owner.dinnerPlacing=false;
            Tell(_owner.ShoreOrigin==null?"可整组移动  ·  保存后走近餐椅入座，等候同桌的客人":"双人餐桌组合");
            return id;
        }
    }
}
