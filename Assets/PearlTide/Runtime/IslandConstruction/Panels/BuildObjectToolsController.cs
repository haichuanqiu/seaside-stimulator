using System;
using System.Linq;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    internal sealed class BuildObjectToolsController
    {
        readonly IslandBuildingEditor _owner;
        internal BuildObjectToolsController(IslandBuildingEditor _owner) => this._owner = _owner;

        internal void FollowReplacement()
        {
            if(!_owner.editing || _owner.SelectedId==null || _owner.Session.Document.Find(_owner.SelectedId)!=null)return;
            for(int i=_owner.replacementPairs.Count-1;i>=0;i--)
            {
                var pair=_owner.replacementPairs[i];
                string other=pair.after==_owner.SelectedId?pair.before:pair.before==_owner.SelectedId?pair.after:null;
                if(other==null || _owner.Session.Document.Find(other)==null)continue;
                _owner.SelectedId=other;
                return;
            }
        }
        int actionCount;
        ScrollRect endpointScroll;
        HandbookItemGrid endpointGrid;
        string point;
        int endpointRevision=-1;
        bool wasAdding;

        void ShowDestinations(BoardwalkPathEditor path)
        {
            if(!endpointScroll)
            {
                var template=Resources.Load<GameObject>("PearlTide/EndpointChoices");
                endpointScroll=UnityEngine.Object.Instantiate(template,_owner.portUI.toolDock,false).GetComponent<ScrollRect>();
                endpointGrid=new HandbookItemGrid(endpointScroll,_owner.CatalogCard);
            }
            endpointScroll.gameObject.SetActive(true);
            if(wasAdding && endpointRevision==_owner.Session.Revision && point==path.AddPoint)return;
            var handler=_owner.GetComponent<HouseBuildingHandler>();
            var options=_owner.catalog.Creatable.Where(_owner.Available).Where(handler.CanAttachToBoardwalk).ToArray();
            string selected=point=path.AddPoint;
            endpointRevision=_owner.Session.Revision;
            endpointGrid.SetItems(options,(card,definition)=>card.Bind(definition,()=>{
                if(path && path.AddPoint==selected && path.CanUsePathActions)
                    path.CreateEndpointBuilding(definition);
            }, !_owner.FreeConstruction),null);
        }
        bool objectShape;
        bool objectRoute;
        internal bool BeginSwap()
        {
            var variants=_owner.ReplacementsFor(_owner.SelectedItemDefinition).Where(d=>d && d.icon && _owner.Available(d)).ToArray();
            if(!variants.Any(d=>d.id!=_owner.SelectedItemDefinition.id))return false;
            _owner.GalleryFeature.ShowReplacements(variants);
            _owner.objectRevision=-1;
            return true;
        }

        internal void EndSwap()
        {
            if (!_owner.GalleryFeature.IsReplacing) return;
            _owner.GalleryFeature.CloseReplacements();
            _owner.objectRevision=-1;
        }

        internal void BindObjectTools(PortView ui)
        {
            if(!ui.toolDock)return;
            for(int i=0;i<ui.toolActions.Length;i++)
            {
                int slot=i;
                ui.toolActions[i].onClick.AddListener(()=>_owner.WorkshopFeature.Dispatch(_owner.operations[slot]));
            }
            ui.toolPlus.onClick.AddListener(()=>_owner.WorkshopFeature.Dispatch(()=>{
                if(_owner.ActiveCurve is CurvePathBuildingHandler path)
                    path.Tool.Controls.ToggleInsertion();
                else if(_owner.HandlerFor(_owner.Session.Document.Find(_owner.SelectedId))?.UI is YachtEditorUI yacht)
                    yacht.insert.onClick.Invoke();
            }));
        }

        internal void LeaveObjectPage()
        {
            _owner.VinesFeature.Clear();
            _owner.VinesFeature.DisplayVineSize();
            EndSwap();
            if(endpointScroll)endpointScroll.gameObject.SetActive(false);
            wasAdding=false;
            if(!_owner.portUI.toolDock)return;
            if(_owner.objectPageId!=null){_owner.signature=-1;_owner.objectPageId=null;_owner.objectDetails=false;}
            _owner.portUI.toolDock.gameObject.SetActive(false);
            _owner.portUI.toolPlus.gameObject.SetActive(false);
        }

        internal void ObjectStep(int step)
        {
            if(_owner.GalleryFeature.IsReplacing){EndSwap();if(step<0)return;}
            var node=_owner.Session.Document.Find(_owner.SelectedId);
            if(node==null || _owner.objectPageId!=node.id)return;
            if(node is ItemNode vine && vine.Has<ClimbingVinePart>())
            {
                if(step==2){_owner.VinesFeature.ToggleVineTool(vine,true);return;}
                if(_owner.VinesFeature.Active){_owner.VinesFeature.EndVineTool();if(step<=0)return;}
            }
            if(_owner.ActiveCurve?.Tool is BoardwalkPathEditor board && board.AddingBuilding)
            {
                if(step==1)return;
                board.CloseHouseMenu();
                _owner.objectRevision=-1;
                if(step<0)return;
            }
            var route=_owner.GetComponent<YachtRouteEditor>();
            if(step<=0)
            {
                if(route && route.IsEditing)route.End();
                if(_owner.ordinaryProperties.OutlineEditorOpen)_owner.ordinaryProperties.CloseLayer(_owner);
                if(_owner.objectDetails)
                {
                    _owner.objectDetails=_owner.detailed=false;
                    if(_owner.ActiveCurve is CurvePathBuildingHandler path && !path.Tool.PlacingEndpoint)
                        path.Tool.Controls.editPointsTool.onClick.Invoke();
                    return;
                }
                if(step<0)
                {
                    if(!_owner.ToolsFeature.TryStepOutOfHouseSelection(null))_owner.ToolsFeature.ReturnToSelection(false);
                }
                return;
            }
            _owner.objectDetails=true;
            _owner.objectRevision=-1;
            _owner.Refresh();
            if(node is BoardwalkNode or BezierStairNode)
            {
                if(_owner.HandlerFor(node) is CurvePathBuildingHandler curve && !curve.IsEditing)curve.ResumePointEditing();
                if(step==2 && _owner.ActiveCurve is CurvePathBuildingHandler path)path.Tool.Controls.addPointsTool.onClick.Invoke();
            }
            else if(step==2 && node is YachtNode){if(!route.IsEditing)route.Begin();}
            else if(step==2)_owner.ordinaryProperties.ShapeNow();
            else
            {
                if(route && route.IsEditing){route.End();objectRoute=false;_owner.Refresh();}
                if(_owner.ordinaryProperties.OutlineEditorOpen)_owner.ordinaryProperties.CloseLayer(_owner);
                if(_owner.propertiesPanel==_owner.ordinaryProperties.gameObject)_owner.ordinaryProperties.OpenObjectDetails();
            }
        }

        void FillObjectTools(BuildingNode node)
        {
            int count=0;
            void Row(string title,Action action)
            {
                var button=_owner.portUI.toolActions[count];
                _owner.operations[count++]=action;
                button.gameObject.SetActive(true);
                button.GetComponentInChildren<Text>(true).text=title;
            }
            if(node is BoardwalkNode or BezierStairNode)
            {
                var pier=node as BoardwalkNode;
                bool rail=pier!=null && pier.IsRailing;
                if(node is not SlideNode)
                {
                    float increment=rail?.1f:pier!=null?.5f:.25f;
                    Row(rail?"外移":"加宽",()=>_owner.WorkshopFeature.Width(increment));
                    Row(rail?"内移":"收窄",()=>_owner.WorkshopFeature.Width(-increment));
                }
                if(!rail)
                {
                    Row("向左弯",()=>_owner.WorkshopFeature.Arc(-1));
                    Row("向右弯",()=>_owner.WorkshopFeature.Arc(1));
                }
            }
            else if(node is ItemNode item)
            {
                if(item.Has<PoolPart>())Row("改成浅塘",_owner.WorkshopFeature.SculptPond);
                if(item.Has<FurniturePathPart>())Row("加一道弧",_owner.WorkshopFeature.BowSeat);
                if(_owner.ReplacementsFor(_owner.SelectedItemDefinition).Any(q=>q.id!=item.itemId))Row("原位换款",_owner.ToolsFeature.ShowReplacementCatalog);
                Row("定位",_owner.WorkshopFeature.FrameWork);
            }
            else if(node.GetType()==typeof(GroupNode))Row("拆开组合",_owner.Ungroup);
            for(int i=0;i<_owner.portUI.toolActions.Length;i++)
            {
                var b=_owner.portUI.toolActions[i];
                if(i>=count){b.gameObject.SetActive(false);continue;}
                ((RectTransform)b.transform).anchoredPosition=new Vector2(109+i%2*192,36+((count-1)/2-i/2)*50);
            }
            actionCount=count;
        }

        string previewLabelId;
        internal void ShowPlacementPage()
        {
            var ui=_owner.portUI;
            _owner.WorkshopFeature.HideOriginal();
            _owner.islandClock.gameObject.SetActive(false);
            ui.bench.SetActive(true);
            ui.houseStrip.SetActive(true);
            ui.houseBack.transform.parent.gameObject.SetActive(true);
            ui.undo.transform.parent.gameObject.SetActive(false);
            ui.galleryClose.gameObject.SetActive(false);
            ui.cost.transform.parent.gameObject.SetActive(false);
            ui.gallery.SetActive(false);
            ui.shelf.SetActive(false);
            ui.detail.SetActive(false);
            ui.full.SetActive(false);
            ui.enterTab.gameObject.SetActive(false);
            ui.remodelTab.gameObject.SetActive(false);
            ui.wallsTab.gameObject.SetActive(false);
            ui.houseRemove.gameObject.SetActive(false);
            ui.houseTurn.gameObject.SetActive(!_owner.HoldingRailing);
            ui.houseUndo.interactable=ui.houseRedo.interactable=false;
            if(previewLabelId!=_owner.placingId || _owner.signature!=-2)
            {
                previewLabelId=_owner.placingId;
                _owner.signature=-2;
                IslandBuildingEditor.Tab(ui.homeTab,_owner.dinnerPlacing?"海风晚餐":_owner.FindDefinition(_owner.placingId)?.displayName,true);
            }
            var navigation=_owner.GetComponent<HouseBuildingHandler>()?.houseNavigation;
            if(navigation && navigation.bar)navigation.bar.SetActive(false);
            if(_owner.areaBar)_owner.areaBar.SetActive(false);
        }

        internal bool ShowObjectPage(bool browsing)
        {
            var ui=_owner.portUI;
            var node=_owner.Session.Document.Find(_owner.SelectedId);
            if(!ui.toolDock || !_owner.rightPanels || _owner.placing || browsing || _owner.optionsOpen ||
               node==null || node is AreaLayerNode or HouseNode or HouseFloorNode ||
               _owner.GetComponent<HouseBuildingHandler>()?.UI is HouseEditorUI {BuildingMode:true})
                return false;

            var path=_owner.ActiveCurve?.Tool;
            var yacht=_owner.GetComponent<YachtRouteEditor>();
            bool route=yacht && yacht.IsEditing;
            bool shape=_owner.ordinaryProperties.OutlineEditorOpen;
            bool changed=_owner.objectPageId!=node.id;
            if(changed)
            {
                EndSwap();
                _owner.objectPageId=node.id;
                _owner.VinesFeature.Clear();
                _owner.objectDetails=false;
                _owner.detailed=false;
                _owner.objectRevision=-1;
                _owner.signature=-1;
            }
            if(shape || route)_owner.objectDetails=true;
            if(objectRoute && !route && node is YachtNode)_owner.objectDetails=false;
            objectRoute=route;
            var board=path as BoardwalkPathEditor;
            bool adding=board && board.AddingBuilding;
            if(adding)ShowDestinations(board);
            else if(endpointScroll)endpointScroll.gameObject.SetActive(false);
            bool controls=!adding && _owner.objectDetails && !_owner.GalleryFeature.IsReplacing;
            if(!controls)
            {
                var navigation=_owner.GetComponent<HouseBuildingHandler>()?.houseNavigation;
                if(navigation && navigation.bar)navigation.bar.SetActive(false);
                if(_owner.areaBar)_owner.areaBar.SetActive(false);
            }
            if(ui.toolDock.parent!=_owner.rightPanels.transform)
            {
                ui.toolDock.SetParent(_owner.rightPanels.transform,false);
                ui.toolDock.SetAsFirstSibling();
            }
            _owner.rightPanels.LeftDock=ui.toolDock;
            ui.toolDock.gameObject.SetActive(controls || adding);
            if((controls || adding) && ui.toolDock.TryGetComponent<CovePaper>(out var paper))
                paper.color=node is YachtNode?new Color32(43,72,76,255):new Color32(243,235,214,255);
            ui.bench.SetActive(true);
            ui.houseStrip.SetActive(true);
            ui.houseBack.transform.parent.gameObject.SetActive(true);
            ui.galleryClose.gameObject.SetActive(false);
            ui.gallery.SetActive(_owner.GalleryFeature.IsReplacing);
            ui.shelf.SetActive(false);
            ui.detail.SetActive(false);
            ui.cost.transform.parent.gameObject.SetActive(false);
            ui.full.SetActive(false);
            ui.undo.transform.parent.gameObject.SetActive(false);
            bool vine=node is ItemNode plant && plant.Has<ClimbingVinePart>();
            _owner.VinesFeature.DisplayVineSize();
            ui.wallsTab.gameObject.SetActive(vine && !_owner.GalleryFeature.IsReplacing);
            if(vine)
            {
                var scissors=(RectTransform)ui.wallsTab.transform;
                scissors.anchorMin=scissors.anchorMax=new Vector2(0,.5f);
                scissors.anchoredPosition=new Vector2(518,0);
                bool trimming=_owner.VinesFeature.Active && !_owner.VinesFeature.Feeding;
                IslandBuildingEditor.Tab(ui.wallsTab,trimming?"收起剪刀":"剪刀",trimming);
            }
            ui.houseUndo.interactable=_owner.Session.CanUndo;
            ui.houseRedo.interactable=_owner.Session.CanRedo;
            ui.houseTurn.gameObject.SetActive(!adding && !_owner.VinesFeature.Active && !_owner.objectDetails && _owner.RotationFeature.CanTurnInScene());
            ui.houseRemove.gameObject.SetActive(!adding && !_owner.VinesFeature.Active && !_owner.objectDetails && (path==null || !path.PlacingEndpoint));
            ui.toolPlus.gameObject.SetActive(controls && (route || path!=null && !path.PlacingEndpoint));
            bool curve=node is BoardwalkNode or BezierStairNode;
            bool special=vine || node is YachtNode || node is ItemNode && _owner.ordinaryProperties.CanReshape;
            ui.remodelTab.gameObject.SetActive(true);
            ui.enterTab.gameObject.SetActive(special && !_owner.GalleryFeature.IsReplacing);
            ((RectTransform)ui.enterTab.transform).anchoredPosition=new Vector2(384,0);
            if(changed || wasAdding!=adding || _owner.objectRevision!=_owner.Session.Revision || objectShape!=shape || controls!=lastDockState || lastRoute!=route)
            {
                IslandBuildingEditor.Tab(ui.homeTab,_owner.DisplayName(node),!adding && !_owner.objectDetails && !_owner.VinesFeature.Active);
                IslandBuildingEditor.Tab(ui.remodelTab,adding?"添加":_owner.GalleryFeature.IsReplacing?"换款":node is BoardwalkNode {IsRailing:false}?"修改":curve?"控制点":"修改",adding || _owner.GalleryFeature.IsReplacing || controls && !shape && !route);
                if(vine)IslandBuildingEditor.Tab(ui.enterTab,_owner.VinesFeature.Active && _owner.VinesFeature.Feeding?"收起肥料":"施肥",_owner.VinesFeature.Active && _owner.VinesFeature.Feeding);
                else if(special)IslandBuildingEditor.Tab(ui.enterTab,node is YachtNode?"航线":node is ItemNode it && it.Has<FurniturePathPart>()?"弧线":"轮廓",shape||route);
                if(adding)
                {
                    foreach(var button in ui.toolActions)button.gameObject.SetActive(false);
                    actionCount=0;
                }
                else FillObjectTools(node);
                wasAdding=adding;
                objectShape=shape;
                _owner.objectRevision=_owner.Session.Revision;
                lastDockState=controls;
                lastRoute=route;
            }
            _owner.rightPanels.DockFooter=actionCount==0?0:14+((actionCount+1)/2)*50;
            _owner.close.transform.parent.gameObject.SetActive(false);
            _owner.constructionBudget.transform.parent.gameObject.SetActive(false);
            _owner.toolBar.gameObject.SetActive(false);
            _owner.selectionActions.SetActive(false);
            _owner.islandClock.gameObject.SetActive(false);
            if(path!=null)
            {
                path.Controls.pathPanel.SetActive(controls);
                if(controls)path.Controls.OpenDockTools();
            }
            if(!controls || path!=null || route)_owner.propertiesPanel.SetActive(false);
            _owner.wasSimple=true;
            return true;
        }
        bool lastDockState,lastRoute;
    }
}
