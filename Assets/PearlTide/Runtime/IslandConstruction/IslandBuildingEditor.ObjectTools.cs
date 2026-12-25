using System;
using System.Linq;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    public sealed partial class IslandBuildingEditor
    {
        string objectPageId;
        // Replacement creates a new node. Follow the same object across undo/redo
        // without persisting any editor navigation in the building document.
        readonly System.Collections.Generic.List<(string before,string after)> replacementPairs=new();
        internal bool IsReplacementSelection()
        {
            for(int i=replacementPairs.Count-1;i>=0;i--)
                if(replacementPairs[i].after==SelectedId)return true;
            return false;
        }

        void FollowReplacement()
        {
            if(!editing || SelectedId==null || Session.Document.Find(SelectedId)!=null)return;
            for(int i=replacementPairs.Count-1;i>=0;i--)
            {
                var pair=replacementPairs[i];
                string other=pair.after==SelectedId?pair.before:pair.before==SelectedId?pair.after:null;
                if(other==null || Session.Document.Find(other)==null)continue;
                SelectedId=other;
                return;
            }
        }
        bool objectDetails;
        int actionCount;
        int objectRevision;
        bool objectShape;
        bool objectRoute;
        bool swapping;
        bool BeginSwap()
        {
            var ui=portUI;
            var variants=ReplacementsFor(SelectedItemDefinition).Where(d=>d && d.icon && Available(d)).ToArray();
            if(!variants.Any(d=>d.id!=SelectedItemDefinition.id))return false;
            swapping=true;
            objectRevision=-1;
            offers.Clear();
            offers.AddRange(variants);
            slideTarget=null;
            ui.itemScroll.StopMovement();
            ui.gallery.SetActive(true);
            foreach(var button in ui.categories)button.gameObject.SetActive(false);
            bool overflow=variants.Length>VisibleTiles;
            ui.slideLeft.gameObject.SetActive(overflow);
            ui.slideRight.gameObject.SetActive(overflow);
            var tray=(RectTransform)ui.gallery.transform;
            float width=TileWidth*Mathf.Min(VisibleTiles,variants.Length);
            tray.sizeDelta=new Vector2(width+40,overflow?194:144);
            tray.anchoredPosition=new Vector2(0,overflow?82:64);
            var viewport=ui.itemScroll.viewport;
            viewport.sizeDelta=new Vector2(width,124);
            viewport.anchoredPosition=new Vector2(0,overflow?-27:0);
            ui.itemScroll.content.sizeDelta=new Vector2(variants.Length*TileWidth,124);
            ui.itemScroll.content.anchoredPosition=Vector2.zero;
            RefreshStrip(true);
            return true;
        }

        void EndSwap()
        {
            if(!swapping)return;
            var ui=portUI;
            ui.gallery.SetActive(false);
            ui.itemScroll.StopMovement();
            slideTarget=null;
            foreach(var button in ui.categories)button.gameObject.SetActive(true);
            ui.slideLeft.gameObject.SetActive(true);
            ui.slideRight.gameObject.SetActive(true);
            var tray=(RectTransform)ui.gallery.transform;
            tray.sizeDelta=new Vector2(1480,194);
            tray.anchoredPosition=new Vector2(0,82);
            ui.itemScroll.viewport.sizeDelta=new Vector2(1440,124);
            ui.itemScroll.viewport.anchoredPosition=new Vector2(0,-27);
            swapping=false;
            objectRevision=-1;
        }

        internal float DockScreenEdge=>ObjectDockVisible
            ?portUI.toolDock.TransformPoint(portUI.toolDock.rect.max).x:0;
        readonly Action[] operations=new Action[8];
        internal bool ObjectDockVisible=>portUI && portUI.toolDock && portUI.toolDock.gameObject.activeSelf;

        void BindObjectTools(PortView ui)
        {
            if(!ui.toolDock)return;
            for(int i=0;i<ui.toolActions.Length;i++)
            {
                int slot=i;
                ui.toolActions[i].onClick.AddListener(()=>Dispatch(operations[slot]));
            }
            ui.toolPlus.onClick.AddListener(()=>Dispatch(()=>{
                if(ActiveCurve is CurvePathBuildingHandler path)
                    path.Tool.Controls.ToggleInsertion();
                else if(HandlerFor(Session.Document.Find(SelectedId))?.UI is YachtEditorUI yacht)
                    yacht.insert.onClick.Invoke();
            }));
        }

        void LeaveObjectPage()
        {
            vineToolId=null;
            DisplayVineSize();
            EndSwap();
            if(!portUI.toolDock)return;
            if(objectPageId!=null){signature=-1;objectPageId=null;objectDetails=false;}
            portUI.toolDock.gameObject.SetActive(false);
            portUI.toolPlus.gameObject.SetActive(false);
        }

        void ObjectStep(int step)
        {
            if(swapping){EndSwap();if(step<0)return;}
            var node=Session.Document.Find(SelectedId);
            if(node==null || objectPageId!=node.id)return;
            if(node is ItemNode vine && vine.Has<ClimbingVinePart>())
            {
                if(step==2){ToggleVineTool(vine,true);return;}
                if(vineToolId!=null){EndVineTool();if(step<=0)return;}
            }
            var route=GetComponent<YachtRouteEditor>();
            if(step<=0)
            {
                if(route && route.IsEditing)route.End();
                if(ordinaryProperties.OutlineEditorOpen)ordinaryProperties.CloseLayer(this);
                if(objectDetails)
                {
                    objectDetails=detailed=false;
                    if(ActiveCurve is CurvePathBuildingHandler path && !path.Tool.PlacingEndpoint)
                        path.Tool.Controls.editPointsTool.onClick.Invoke();
                    return;
                }
                if(step<0)
                {
                    if(!TryStepOutOfHouseSelection(null))ReturnToSelection(false);
                }
                return;
            }
            objectDetails=true;
            objectRevision=-1;
            Refresh();
            if(node is BoardwalkNode or BezierStairNode)
            {
                if(HandlerFor(node) is CurvePathBuildingHandler curve && !curve.IsEditing)curve.ResumePointEditing();
                if(step==2 && ActiveCurve is CurvePathBuildingHandler path)path.Tool.Controls.addPointsTool.onClick.Invoke();
            }
            else if(step==2 && node is YachtNode){if(!route.IsEditing)route.Begin();}
            else if(step==2)ordinaryProperties.ShapeNow();
            else
            {
                if(route && route.IsEditing){route.End();objectRoute=false;Refresh();}
                if(ordinaryProperties.OutlineEditorOpen)ordinaryProperties.CloseLayer(this);
                if(propertiesPanel==ordinaryProperties.gameObject)ordinaryProperties.OpenObjectDetails();
            }
        }

        void FillObjectTools(BuildingNode node)
        {
            int count=0;
            void Row(string title,Action action)
            {
                var button=portUI.toolActions[count];
                operations[count++]=action;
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
                    Row(rail?"外移":"加宽",()=>Width(increment));
                    Row(rail?"内移":"收窄",()=>Width(-increment));
                }
                if(!rail)
                {
                    Row("向左弯",()=>Arc(-1));
                    Row("向右弯",()=>Arc(1));
                    if(pier!=null)Row("端点连接",()=>{
                        var current=(BoardwalkNode)Session.Document.Require(SelectedId);
                        int end=current.points[^1].target==null?current.points.Count-1:0;
                        var handler=GetComponent<BoardwalkBuildingHandler>();
                        handler.ResumePointEditing();
                        handler.boardwalkEditor.SelectEndpoint(current.id,current.points[end].id);
                        if(current.points[end].target==null)handler.boardwalkEditor.ToggleHouseMenu();
                    });
                }
            }
            else if(node is ItemNode item)
            {
                if(item.Has<PoolPart>())Row("改成浅塘",SculptPond);
                if(item.Has<FurniturePathPart>())Row("加一道弧",BowSeat);
                if(ReplacementsFor(SelectedItemDefinition).Any(q=>q.id!=item.itemId))Row("原位换款",ShowReplacementCatalog);
                Row("定位",FrameWork);
            }
            else if(node.GetType()==typeof(GroupNode))Row("拆开组合",Ungroup);
            for(int i=0;i<portUI.toolActions.Length;i++)
            {
                var b=portUI.toolActions[i];
                if(i>=count){b.gameObject.SetActive(false);continue;}
                ((RectTransform)b.transform).anchoredPosition=new Vector2(109+i%2*192,36+((count-1)/2-i/2)*50);
            }
            actionCount=count;
        }

        string previewLabelId;
        void ShowPlacementPage()
        {
            var ui=portUI;
            HideOriginal();
            islandClock.gameObject.SetActive(false);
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
            ui.houseTurn.gameObject.SetActive(!HoldingRailing);
            ui.houseUndo.interactable=ui.houseRedo.interactable=false;
            if(previewLabelId!=placingId || signature!=-2)
            {
                previewLabelId=placingId;
                signature=-2;
                Tab(ui.homeTab,dinnerPlacing?"海风晚餐":FindDefinition(placingId)?.displayName,true);
            }
            var navigation=GetComponent<HouseBuildingHandler>()?.houseNavigation;
            if(navigation && navigation.bar)navigation.bar.SetActive(false);
            if(areaBar)areaBar.SetActive(false);
        }

        bool ShowObjectPage(bool browsing)
        {
            var ui=portUI;
            var node=Session.Document.Find(SelectedId);
            if(!ui.toolDock || !rightPanels || placing || browsing || optionsOpen ||
               node==null || node is AreaLayerNode or HouseNode or HouseFloorNode ||
               GetComponent<HouseBuildingHandler>()?.UI is HouseEditorUI {BuildingMode:true})
                return false;

            var path=ActiveCurve?.Tool;
            var yacht=GetComponent<YachtRouteEditor>();
            bool route=yacht && yacht.IsEditing;
            bool shape=ordinaryProperties.OutlineEditorOpen;
            bool changed=objectPageId!=node.id;
            if(changed)
            {
                EndSwap();
                objectPageId=node.id;
                vineToolId=null;
                objectDetails=false;
                detailed=false;
                objectRevision=-1;
                signature=-1;
            }
            if(shape || route)objectDetails=true;
            if(objectRoute && !route && node is YachtNode)objectDetails=false;
            objectRoute=route;
            bool controls=objectDetails && !swapping;
            if(!controls)
            {
                var navigation=GetComponent<HouseBuildingHandler>()?.houseNavigation;
                if(navigation && navigation.bar)navigation.bar.SetActive(false);
                if(areaBar)areaBar.SetActive(false);
            }
            if(ui.toolDock.parent!=rightPanels.transform)
            {
                ui.toolDock.SetParent(rightPanels.transform,false);
                ui.toolDock.SetAsFirstSibling();
            }
            rightPanels.LeftDock=ui.toolDock;
            ui.toolDock.gameObject.SetActive(controls);
            if(controls && ui.toolDock.TryGetComponent<CovePaper>(out var paper))
                paper.color=node is YachtNode?new Color32(43,72,76,255):new Color32(243,235,214,255);
            ui.bench.SetActive(true);
            ui.houseStrip.SetActive(true);
            ui.houseBack.transform.parent.gameObject.SetActive(true);
            ui.galleryClose.gameObject.SetActive(false);
            ui.gallery.SetActive(swapping);
            ui.shelf.SetActive(false);
            ui.detail.SetActive(false);
            ui.cost.transform.parent.gameObject.SetActive(false);
            ui.full.SetActive(false);
            ui.undo.transform.parent.gameObject.SetActive(false);
            bool vine=node is ItemNode plant && plant.Has<ClimbingVinePart>();
            DisplayVineSize();
            ui.wallsTab.gameObject.SetActive(vine && !swapping);
            if(vine)
            {
                var scissors=(RectTransform)ui.wallsTab.transform;
                scissors.anchorMin=scissors.anchorMax=new Vector2(0,.5f);
                scissors.anchoredPosition=new Vector2(518,0);
                bool trimming=vineToolId!=null && !fertilizing;
                Tab(ui.wallsTab,trimming?"收起剪刀":"剪刀",trimming);
            }
            ui.houseUndo.interactable=Session.CanUndo;
            ui.houseRedo.interactable=Session.CanRedo;
            ui.houseTurn.gameObject.SetActive(vineToolId==null && !objectDetails && CanTurnInScene());
            ui.houseRemove.gameObject.SetActive(vineToolId==null && !objectDetails && (path==null || !path.PlacingEndpoint));
            ui.toolPlus.gameObject.SetActive(controls && (route || path!=null && !path.PlacingEndpoint));
            bool curve=node is BoardwalkNode or BezierStairNode;
            bool special=vine || node is YachtNode || node is ItemNode && ordinaryProperties.CanReshape;
            ui.remodelTab.gameObject.SetActive(true);
            ui.enterTab.gameObject.SetActive(special && !swapping);
            ((RectTransform)ui.enterTab.transform).anchoredPosition=new Vector2(384,0);
            if(changed || objectRevision!=Session.Revision || objectShape!=shape || controls!=lastDockState || lastRoute!=route)
            {
                Tab(ui.homeTab,DisplayName(node),!objectDetails && vineToolId==null);
                Tab(ui.remodelTab,swapping?"换款":curve?"控制点":"修改",swapping || controls && !shape && !route);
                if(vine)Tab(ui.enterTab,vineToolId!=null && fertilizing?"收起肥料":"施肥",vineToolId!=null && fertilizing);
                else if(special)Tab(ui.enterTab,node is YachtNode?"航线":node is ItemNode it && it.Has<FurniturePathPart>()?"弧线":"轮廓",shape||route);
                FillObjectTools(node);
                objectShape=shape;
                objectRevision=Session.Revision;
                lastDockState=controls;
                lastRoute=route;
            }
            rightPanels.DockFooter=actionCount==0?0:14+((actionCount+1)/2)*50;
            close.transform.parent.gameObject.SetActive(false);
            constructionBudget.transform.parent.gameObject.SetActive(false);
            toolBar.gameObject.SetActive(false);
            selectionActions.SetActive(false);
            islandClock.gameObject.SetActive(false);
            if(path!=null)
            {
                path.Controls.pathPanel.SetActive(controls);
                if(controls)path.Controls.OpenDockTools();
            }
            if(!controls || path!=null || route)propertiesPanel.SetActive(false);
            wasSimple=true;
            return true;
        }
        bool lastDockState,lastRoute;
    }
}
