using System;
using CoralBayNext.Model.Buildings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace CoralBayNext.Presentation
{
    internal sealed class OutlineEditTool
    {
        readonly IslandBuildingEditor owner;
        readonly string outlineHost;
        readonly Transform frame;
        readonly Action<ItemNode,PlatformOutline> preview,commit;
        PlatformOutline workingOutline;
        internal bool Dragging=>workingOutline!=null;
        int dragSide,dragIndex,hoverSide=-1,hoverSpan;
        int selectedSide=-1,selectedIndex,selectionState;
        internal bool HasSelection=>selectedSide>=0;
        float hoverT;
        int rightSide=-1,rightSpan,rightState;
        Vector2 rightStart;
        readonly float clickThreshold;
        internal const string Hint="左键加曲线点，右键加直线点。拖动节点调整轮廓。";

        internal bool DeleteSelected()
        {
            if(!HasSelection) return false;
            if(Dragging)return true;
            if(owner.Session.Document.Find(outlineHost) is not ItemNode item || selectionState!=owner.Session.StateId)
            {selectedSide=-1;return true;}
            var shape=item.platformOutline?.Copy() ?? PlatformOutline.Rectangle();
            var scale=frame.lossyScale;
            if(!shape.TryRemove(selectedSide,selectedIndex,new Vector2(Mathf.Abs(scale.x),Mathf.Abs(scale.z))))
            {
                owner.status.text="轮廓至少需要四个节点，且删除后边缘不能相交。";
                return true;
            }
            commit(item,shape);
            selectedIndex=Mathf.Min(selectedIndex,shape.sides[selectedSide].Count-1);
            selectionState=owner.Session.StateId;
            hoverSide=-1;
            return true;
        }

        internal bool CanDeleteSelection => HasSelection && !Dragging && selectionState == owner.Session.StateId;
        Vector2 dragOffset;
        bool hoverKnot,changedOutline;
        internal OutlineEditTool(IslandBuildingEditor editor,string id,Transform frame,Action<ItemNode,PlatformOutline> preview,Action<ItemNode,PlatformOutline> commit)
        {owner=editor;outlineHost=id;this.frame=frame;this.preview=preview;this.commit=commit;
            var orbit=owner.sceneCamera.GetComponent<IslandOrbitCamera>();
            clickThreshold=orbit ? orbit.RightDragThreshold : 4f;
        }
        internal void Cancel()
        {
            if(workingOutline!=null && frame && owner.Session?.Document.Find(outlineHost) is ItemNode item) preview(item,item.platformOutline);
            workingOutline=null;
        }
        Vector3 OutlineWorld(Vector2 point) => frame.TransformPoint(new Vector3(point.x,.5f,point.y));
        bool OutlinePointer(Vector2 screen,out Vector2 point)
        {
            var ray=owner.sceneCamera.ScreenPointToRay(screen);
            var plane=new Plane(frame.up,OutlineWorld(Vector2.zero));
            point=default;
            if(!plane.Raycast(ray,out float distance)) return false;
            var local=frame.InverseTransformPoint(ray.GetPoint(distance));
            point=new Vector2(local.x,local.z);
            return true;
        }

        void PickOutline(PlatformOutline shape,Vector2 pointer)
        {
            hoverSide=-1; hoverKnot=false;
            float best=12f;
            for(int s=0;s<4;s++)
                for(int i=0;i<shape.sides[s].Count;i++)
                {
                    float d=CurveScreenHandles.Distance(owner.sceneCamera,OutlineWorld(shape.At(s,i).point),pointer);
                    if(d>=best) continue;
                    best=d;hoverSide=s;hoverSpan=i;hoverKnot=true;
                }
            if(hoverKnot) return;
            float nearest=14*14;
            var camera=owner.sceneCamera;
            for(int s=0;s<4;s++)
                for(int span=0;span<shape.sides[s].Count;span++)
                {
                    var previous=camera.WorldToScreenPoint(OutlineWorld(shape.At(s,span).point));
                    for(int i=1;i<=PlatformOutline.Samples;i++)
                    {
                        var next=camera.WorldToScreenPoint(OutlineWorld(shape.Evaluate(s,span,i/(float)PlatformOutline.Samples)));
                        if(CurveScreenProjection.TryNearest(previous,next,pointer,camera.orthographic,ref nearest,out float fraction))
                        {
                            hoverSide=s;hoverSpan=span;hoverT=(i-1+fraction)/PlatformOutline.Samples;
                        }
                        previous=next;
                    }
                }
        }

        bool StraightClick(ItemNode item,PlatformOutline shape,Vector2 pointer,bool pressed,bool released)
        {
            if(pressed)
            {
                rightSide=hoverKnot ? -1 : hoverSide;
                rightSpan=hoverSpan;
                rightStart=pointer;
                rightState=owner.Session.StateId;
            }
            if((pointer-rightStart).sqrMagnitude>clickThreshold*clickThreshold)rightSide=-1;
            if(!released || rightSide<0)return false;
            int side=rightSide;
            rightSide=-1;
            if(hoverKnot || side!=hoverSide || rightSpan!=hoverSpan || rightState!=owner.Session.StateId)return false;
            if(shape.sides[side].Count>=23){owner.status.text="这条边的节点已满。";return true;}
            var result=shape.Copy();
            int index=result.Split(side,hoverSpan,hoverT,true);
            if(!result.Valid()){owner.status.text="直线会使轮廓相交。";return true;}
            commit(item,result);
            selectedSide=side;selectedIndex=index;selectionState=owner.Session.StateId;
            return true;
        }

        internal bool UpdateOutline(bool modal=true)
        {
            if(owner.Session.Document.Find(outlineHost) is not ItemNode item || !frame) { Cancel();return false; }
            var keyboard=Keyboard.current;
            if(workingOutline==null && keyboard!=null && keyboard.ctrlKey.isPressed &&
                (keyboard.zKey.wasPressedThisFrame || keyboard.yKey.wasPressedThisFrame)) return false;
            if(CurveScreenHandles.DeletePressed && HasSelection)return DeleteSelected();
            var mouse=Mouse.current;
            if(mouse==null) return modal;
            var pointer=mouse.position.ReadValue();
            if(workingOutline==null)
            {
                if(EventSystem.current && EventSystem.current.IsPointerOverGameObject()) {rightSide=hoverSide=-1;return modal;}
                var shape=item.platformOutline ?? PlatformOutline.Rectangle();
                PickOutline(shape,pointer);
                if(StraightClick(item,shape,pointer,mouse.rightButton.wasPressedThisFrame,mouse.rightButton.wasReleasedThisFrame))return true;
                if(mouse.rightButton.isPressed)return modal;
                if(mouse.leftButton.wasPressedThisFrame && hoverSide<0)selectedSide=-1;
                if(!mouse.leftButton.wasPressedThisFrame || hoverSide<0 || !OutlinePointer(pointer,out var local)) return modal;
                if(!hoverKnot && shape.sides[hoverSide].Count>=23) {owner.status.text="这条边的节点已满。";return true;}
                workingOutline=shape.Copy();
                dragSide=hoverSide;
                dragIndex=hoverKnot ? hoverSpan : workingOutline.Split(dragSide,hoverSpan,hoverT);
                selectedSide=dragSide;selectedIndex=dragIndex;selectionState=owner.Session.StateId;
                dragOffset=workingOutline.At(dragSide,dragIndex).point-local;
                changedOutline=!hoverKnot;
            }
            if(OutlinePointer(pointer,out var cursor))
            {
                var knot=workingOutline.At(dragSide,dragIndex);
                var previous=knot;
                knot.point=cursor+dragOffset;
                if((knot.point-previous.point).sqrMagnitude>1e-12f)
                {
                    var candidate=workingOutline.Copy();
                    var scale=frame.lossyScale;
                    candidate.Move(dragSide,dragIndex,knot.point,new Vector2(Mathf.Abs(scale.x),Mathf.Abs(scale.z)));
                    if(candidate.Valid())
                    {
                        workingOutline=candidate;
                        preview(item,workingOutline);
                        changedOutline=true;
                    }

                }
            }
            if(mouse.leftButton.wasReleasedThisFrame)
            {
                var result=workingOutline;
                workingOutline=null;
                if(changedOutline && result.Valid())
                    commit(item,result);
                else preview(item,item.platformOutline);
                selectionState=owner.Session.StateId;
            }
            return true;
        }

        internal bool DrawOutline()
        {
            if(outlineHost==null || !frame ||
                owner.Session.Document.Find(outlineHost) is not ItemNode item) return false;
            var shape=workingOutline ?? item.platformOutline ?? PlatformOutline.Rectangle();
            var camera=owner.sceneCamera;
            var originalMatrix=GUI.matrix; var originalColor=GUI.color;
            Color edge = new Color(1f,.94f,.76f);
            Color accent = new Color(1f,.71f,.22f);
            var highlight=hoverSide>=0 && hoverSpan<shape.sides[hoverSide].Count
                ? shape.SnapSpans(hoverSide,hoverSpan) : default;
            for(int s=0;s<4;s++)
                for(int span=0;span<shape.sides[s].Count;span++)
                {
                    var previous=camera.WorldToScreenPoint(OutlineWorld(shape.At(s,span).point));
                    for(int i=1;i<=PlatformOutline.Samples;i++)
                    {
                        var next=camera.WorldToScreenPoint(OutlineWorld(shape.Evaluate(s,span,i/(float)PlatformOutline.Samples)));
                        if(previous.z>0 && next.z>0)
                        {
                            var start=new Vector2(previous.x,Screen.height-previous.y);
                            var delta=new Vector2(next.x-previous.x,previous.y-next.y);
                            GUI.color=hoverSide==s && span>=highlight.x && span<highlight.y ? accent : edge;
                            GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg,start);
                            GUI.DrawTexture(new Rect(start.x,start.y-1,delta.magnitude,2),Texture2D.whiteTexture);
                            GUI.matrix=originalMatrix;
                        }
                        previous=next;
                    }
                }
            GUI.color=originalColor;
            for(int s=0;s<4;s++)
                for(int i=0;i<shape.sides[s].Count;i++)
                    CurveScreenHandles.Draw(camera,OutlineWorld(shape.At(s,i).point),s==selectedSide && i==selectedIndex && selectionState==owner.Session.StateId ? accent : edge,6);
            if(workingOutline==null && !hoverKnot && hoverSide>=0 && hoverSpan<shape.sides[hoverSide].Count)
                CurveScreenHandles.Draw(camera,OutlineWorld(shape.Evaluate(hoverSide,hoverSpan,hoverT)),accent,9,true);
            return true;
        }
    }
}
