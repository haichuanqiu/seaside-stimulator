using CoralBayNext.Model.Buildings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace CoralBayNext.Presentation
{
    public sealed partial class IslandBuildingEditor
    {
        string shapeItemId;
        OutlineEditTool poolEdit;
        WalkLadder ladderEdit;
        int ladderHandle;
        Vector3 ladderA,ladderB,grabPosition,grabWorld;
        Plane ladderPlane;
        int selectedLadderHandle;
        CurveScreenHandles.HeightDrag ladderHeight;

        void ResetItemShape()
        {
            CancelItemShapeDrag();
            poolEdit=null;ladderEdit=null;shapeItemId=null;selectedLadderHandle=0;
        }
        bool CancelItemShapeDrag()
        {
            if(poolEdit?.Dragging==true){poolEdit.Cancel();return true;}
            if(ladderHandle==0)return false;
            ladderHandle=0;
            if(ladderEdit && Session?.Document.Find(shapeItemId) is ItemNode item)ladderEdit.Apply(item.ladderStart,item.ladderLanding);
            return true;
        }
        internal void RefreshPoolEditMode()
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
                    if(item.itemId=="private-pool" && ordinaryProperties.PoolDetailsOpen)
                    {
                        status.text="拖动圆点调整池边，点击边缘的加号插入节点；选中节点后可按 Delete 删除。";
                        var pool=SelectedObject.GetComponentInChildren<CurvedPool>();
                        if(pool)poolEdit=new OutlineEditTool(this,item.id,pool.Frame,
                            (n,shape)=>{pool.Apply(shape);RefreshNegativeSpaces();},
                            (n,shape)=>Session.Execute("调整泳池轮廓",doc=>{
                                ((ItemNode)doc.Require(n.id)).platformOutline=shape;
                                RefitEdgeAttachments(doc,new System.Collections.Generic.HashSet<string>{n.id});
                            }));
                    }
                    if(item.itemId=="ladder")
                    {
                        ladderEdit=SelectedObject.GetComponentInChildren<WalkLadder>();
                        status.text="拖动起点或落点调整平面位置，选中端点后拖动上箭头可调高度。";
                    }
                }
            }
            if(poolEdit!=null)return poolEdit.UpdateOutline(false);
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
                ladderA=ladder.ladderStart;ladderB=ladder.ladderLanding;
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
                if(ladderA!=ladder.ladderStart || ladderB!=ladder.ladderLanding)
                    Session.Execute("调整梯子端点",doc=>{var n=(ItemNode)doc.Require(ladder.id);n.ladderStart=ladderA;n.ladderLanding=ladderB;});
            }
            return true;
        }
        void DrawItemShape()
        {
            if(!editing || placing || !sceneCamera || !SelectedObject || shapeItemId!=SelectedId || Event.current.type!=EventType.Repaint)return;
            poolEdit?.DrawOutline();
            if(!ladderEdit)return;
            void Mark(Vector3 p,string name,Color c)
            {
                CurveScreenHandles.Draw(sceneCamera,p,c,8);
                var v=sceneCamera.WorldToScreenPoint(p);
                if(v.z>0)GUI.Label(new Rect(v.x+12,Screen.height-v.y-11,100,24),name);
            }
            Mark(ladderEdit.StartPoint,"起点",selectedLadderHandle==1?Color.yellow:Color.cyan);
            Mark(ladderEdit.Landing,"落点",selectedLadderHandle==2?Color.yellow:Color.cyan);
            if(selectedLadderHandle!=0)ladderHeight.Draw(sceneCamera,
                selectedLadderHandle==1?ladderEdit.StartPoint:ladderEdit.Landing,ladderHandle!=0 && ladderHeight.Active);
        }
    }
}
