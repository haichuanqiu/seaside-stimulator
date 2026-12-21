using CoralBayNext.Model.Buildings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace CoralBayNext.Presentation
{
    public sealed partial class IslandBuildingEditor
    {
        string shapeItemId;
        internal OutlineEditTool ItemOutlineTool => itemOutlineTool;
        OutlineEditTool itemOutlineTool;
        WalkLadder ladderEdit;
        int ladderHandle;
        Vector3 ladderA,ladderB,grabPosition,grabWorld;
        Plane ladderPlane;
        int selectedLadderHandle;
        CurveScreenHandles.HeightDrag ladderHeight;

        CurveScreenHandles.HeightDrag waterHandle;
        CurvedPool waterDrag;
        float initialWaterLevel;
        Vector3 initialWaterPoint;

        CurvedPool SelectedPool() => editing && !placing && SelectedObject &&
            Session.Document.Find(SelectedId)?.HasPart<PoolPart>() == true
            ? SelectedObject.GetComponentInChildren<CurvedPool>() : null;

        bool CancelWaterLevel()
        {
            if(!waterDrag)return false;
            waterDrag.SetWaterLevel(initialWaterLevel);
            waterDrag=null;
            return true;
        }

        bool EditWaterLevel()
        {
            var pool=SelectedPool();
            if(waterDrag && waterDrag!=pool)CancelWaterLevel();
            if(!pool || itemOutlineTool?.Dragging==true)return false;
            var mouse=Mouse.current;
            var pointer=mouse.position.ReadValue();
            if(!waterDrag)
            {
                if(!mouse.leftButton.wasPressedThisFrame || EventSystem.current && EventSystem.current.IsPointerOverGameObject())return false;
                var point=pool.WaterHandle;
                if(!waterHandle.Begin(sceneCamera,point,pointer,CurveScreenHandles.Distance(sceneCamera,point,pointer)<=10))return false;
                waterDrag=pool;initialWaterPoint=point;initialWaterLevel=pool.WaterLevel;
            }
            pool.SetWaterLevel(pool.transform.InverseTransformPoint(waterHandle.Position(initialWaterPoint,pointer)).y);
            if(mouse.leftButton.wasReleasedThisFrame)
            {
                var level=pool.WaterLevel;
                var id=SelectedId;
                waterDrag=null;
                if(!Mathf.Approximately(level,initialWaterLevel))
                    Session.Execute(GameText.Get("IslandBuildingEditor.ItemShapes.EditWaterLevel"),doc=>((ItemNode)doc.Require(id)).RequirePart<PoolPart>().waterLevel=level);
            }
            return true;
        }

        void DrawWaterLevel()
        {
            if(Event.current.type!=EventType.Repaint || !sceneCamera)return;
            var pool=SelectedPool();
            if(!pool)return;
            waterHandle.DrawGrip(sceneCamera,pool.WaterHandle,waterDrag);
        }

        void ResetItemShape()
        {
            CancelItemShapeDrag();
            itemOutlineTool=null;ladderEdit=null;shapeItemId=null;selectedLadderHandle=0;
        }
        bool CancelItemShapeDrag()
        {
            if(CancelWaterLevel() || CancelPlatformAir())return true;
            if(itemOutlineTool?.Dragging==true){itemOutlineTool.Cancel();return true;}
            if(ladderHandle==0)return false;
            ladderHandle=0;
            if(ladderEdit && Session?.Document.Find(shapeItemId) is ItemNode item)ladderEdit.Apply(item.RequirePart<LadderPart>().start,item.RequirePart<LadderPart>().landing);
            return true;
        }
        internal void RefreshOutlineEditMode()
        {
            ResetItemShape();
            ClearSelectionHandles();
            Refresh();
        }

        bool UpdateItemShape()
        {
            if(shapeItemId!=SelectedId)
            {
                ResetItemShape();
                shapeItemId=SelectedId;
                if(Session.Document.Find(SelectedId) is ItemNode item && SelectedObject)
                {
                    if(item.Has<FurniturePathPart>() && ordinaryProperties.OutlineEditorOpen &&
                        SelectedObject.GetComponentInChildren<CurvedFurniture>() is CurvedFurniture furniture)
                    {
                        status.text=GameText.Get("Furniture.edit");
                        void Commit(PlatformOutline path,float width) =>
                            Session.Execute(GameText.Get("Furniture.change"),doc=>{
                                var part=((ItemNode)doc.Require(item.id)).RequirePart<FurniturePathPart>();
                                part.shape=path.Copy();
                                part.width=width;
                            });
                        itemOutlineTool=new OutlineEditTool(this,item.id,furniture.transform,
                            (node,path)=>furniture.Build(path,node.RequirePart<FurniturePathPart>().width),
                            (node,path)=>Commit(path,node.RequirePart<FurniturePathPart>().width))
                        {
                            EditHeight=furniture.EditHeight,
                            ResizeWidth=(width,commit)=>{
                                var path=((ItemNode)Session.Document.Require(item.id)).RequirePart<FurniturePathPart>().shape;
                                if(commit)Commit(path,width);else furniture.Build(path,width);
                            }
                        };
                    }
                    if(item.Has<WindowOutlinePart>() && ordinaryProperties.OutlineEditorOpen)
                    {
                        var window=SelectedObject.GetComponentInChildren<BezierWindow>();
                        if(window)
                        {
                            var cutter=window.GetComponent<RuntimeNegativeSpace>();
                            var wall=cutter.Target;
                            if(!wall && HouseWallPlacement.TryFindWall(this,item,SelectedObject.transform,out var part))
                                wall=part.GetComponent<RuntimeCutSurface>();
                            bool Fits(PlatformOutline shape)
                            {
                                var host=cutter.Target ? cutter.Target : wall;
                                return host && host.FitsWindowOutline(window.transform,shape.WindowPoints());
                            }
                            itemOutlineTool=new OutlineEditTool(this,item.id,window.transform,
                            (n,shape)=>window.Apply(shape,true),
                            (n,shape)=>Session.Execute(GameText.Get("IslandBuildingEditor.ItemShapes.UpdateItemShape"),doc=>((ItemNode)doc.Require(n.id)).RequirePart<OutlinePart>().shape =shape),true,Fits,directions=>(cutter.Target ? cutter.Target : wall)?.WindowSlideDirections(window.transform,directions));
                        }
                        status.text=OutlineEditTool.Hint;
                    }
                    if(item.Has<PoolPart>() && ordinaryProperties.OutlineEditorOpen)
                    {
                        status.text=OutlineEditTool.Hint+GameText.Get("IslandBuildingEditor.ItemShapes.UpdateItemShape.2");
                        var pool=SelectedObject.GetComponentInChildren<CurvedPool>();
                        if(pool)itemOutlineTool=new OutlineEditTool(this,item.id,pool.Frame,
                            (n,shape)=>{pool.Apply(shape);RefreshNegativeSpaces();},
                            (n,shape)=>Session.Execute(GameText.Get("IslandBuildingEditor.ItemShapes.UpdateItemShape.3"),doc=>{
                                var basin=(ItemNode)doc.Require(n.id);
                                basin.EditShape(doc,()=>basin.RequirePart<OutlinePart>().shape =shape);
                            }));
                    }
                    if(item.Has<PlatformPart>() && ordinaryProperties.OutlineEditorOpen)
                    {
                        status.text=OutlineEditTool.Hint;
                        var deck=SelectedObject.GetComponentInChildren<RuntimeCutSurface>();
                        if(deck) itemOutlineTool=new OutlineEditTool(this,item.id,deck.transform,
                            (n,shape)=>
                            {
                                deck.SetOutline(shape);
                                SyncPlatformChain(Session.Document,n.id);
                                if (n.Get<DryVolumePart>() is { } dry) deck.GetComponent<PlatformAir>().Apply(shape,dry.height);
                            },
                            (n,shape)=>Session.Execute(GameText.Get("IslandBuildingEditor.ItemShapes.UpdateItemShape.4"),doc=>
                            {
                                ((ItemNode)doc.Require(n.id)).RequirePart<OutlinePart>().shape =shape;
                            }));
                    }
                    if(item.Has<LadderPart>())
                    {
                        ladderEdit=SelectedObject.GetComponentInChildren<WalkLadder>();
                        status.text=GameText.Get("IslandBuildingEditor.ItemShapes.UpdateItemShape.5");
                    }
                }
            }
            if(itemOutlineTool!=null)return itemOutlineTool.UpdateOutline(false);
            if(!ladderEdit || Session.Document.Find(shapeItemId) is not ItemNode ladder)return false;
            var mouse=Mouse.current;var pointer=mouse.position.ReadValue();
            if(ladderHandle==0)
            {
                if(!mouse.leftButton.wasPressedThisFrame || (EventSystem.current && EventSystem.current.IsPointerOverGameObject()))return false;
                float da=CurveScreenHandles.Distance(sceneCamera,ladderEdit.StartPoint,pointer);
                float db=CurveScreenHandles.Distance(sceneCamera,ladderEdit.Landing,pointer);
                bool arrow=selectedLadderHandle!=0 && ladderHeight.Begin(sceneCamera,
                    selectedLadderHandle==1?ladderEdit.StartPoint:ladderEdit.Landing,pointer);
                if(!arrow && Mathf.Min(da,db)>14)return false;
                ladderHandle=arrow?selectedLadderHandle:(da<db?1:2);
                selectedLadderHandle=ladderHandle;
                ladderA=ladder.RequirePart<LadderPart>().start;ladderB=ladder.RequirePart<LadderPart>().landing;
                grabWorld=ladderHandle==1?ladderEdit.StartPoint:ladderEdit.Landing;
                ladderHeight.Begin(sceneCamera,grabWorld,pointer,arrow || Keyboard.current?.shiftKey.isPressed==true);
                ladderPlane=new Plane(Vector3.up,grabWorld);
                var ray=sceneCamera.ScreenPointToRay(pointer);
                if(!ladderPlane.Raycast(ray,out float distance) && !ladderHeight.Active){ladderHandle=0;return true;}
                grabPosition=ray.GetPoint(distance);
            }
            var dragRay=sceneCamera.ScreenPointToRay(pointer);
            if(ladderPlane.Raycast(dragRay,out float hit) || ladderHeight.Active)
            {
                var delta=dragRay.GetPoint(hit)-grabPosition;
                var local=ladderEdit.transform.InverseTransformPoint(ladderHeight.Active?ladderHeight.Position(grabWorld,pointer):grabWorld+delta);
                if(local.sqrMagnitude<10000)
                {
                    if(ladderHandle==1){local.y=Mathf.Min(local.y,ladderB.y-.25f);ladderA=local;}
                    else {local.y=Mathf.Max(local.y,ladderA.y+.25f);ladderB=local;}
                    ladderEdit.Apply(ladderA,ladderB);
                }
            }
            if(mouse.leftButton.wasReleasedThisFrame)
            {
                ladderHandle=0;
                if(ladderA!=ladder.RequirePart<LadderPart>().start || ladderB!=ladder.RequirePart<LadderPart>().landing)
                    Session.Execute(GameText.Get("IslandBuildingEditor.ItemShapes.UpdateItemShape.6"),doc=>{var n=(ItemNode)doc.Require(ladder.id);n.RequirePart<LadderPart>().start=ladderA;n.RequirePart<LadderPart>().landing=ladderB;});
            }
            return true;
        }
        void DrawItemShape()
        {
            if(!editing || placing || !sceneCamera || !SelectedObject || shapeItemId!=SelectedId || Event.current.type!=EventType.Repaint)return;
            itemOutlineTool?.DrawOutline();
            if(!ladderEdit)return;
            CurveScreenHandles.Draw(sceneCamera,ladderEdit.StartPoint,selectedLadderHandle==1?Color.yellow:Color.cyan,8);
            CurveScreenHandles.Draw(sceneCamera,ladderEdit.Landing,selectedLadderHandle==2?Color.yellow:Color.cyan,8);
            if(selectedLadderHandle!=0)ladderHeight.Draw(sceneCamera,
                selectedLadderHandle==1?ladderEdit.StartPoint:ladderEdit.Landing,ladderHandle!=0 && ladderHeight.Active);
        }
    }
}
