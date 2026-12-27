using System;
using System.Collections.Generic;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace PearlTide.Presentation
{
    internal sealed class OutlineEditTool
    {
        readonly IslandBuildingEditor owner;
        readonly string outlineHost;
        readonly Transform frame;
        readonly bool vertical;
        readonly Func<PlatformOutline,bool> fitsHost;
        readonly Action<List<Vector2>> slideDirections;
        readonly List<Vector2> tangents=new();
        PlatformOutline DefaultShape()=>vertical?PlatformOutline.Triangle():PlatformOutline.Rectangle();
        readonly Action<ItemNode,PlatformOutline> preview,commit;
        PlatformOutline workingOutline;
        internal bool Dragging=>workingOutline!=null || resizing;
        internal float EditHeight=.5f;
        internal Action<float,bool> ResizeWidth;
        bool resizing;
        float previewWidth, widthOffset;
        Vector2 widthOrigin,widthNormal;

        void WidthFrame(PlatformOutline path)
        {
            widthOrigin=path.Evaluate(0,0,.5f);
            widthNormal=Vector2.Perpendicular(path.Evaluate(0,0,.51f)-path.Evaluate(0,0,.49f)).normalized;
        }

        bool EditWidth(ItemNode item,IslandPointer mouse,Vector2 pointer)
        {
            var part=item.RequirePart<FurniturePathPart>();
            if(!resizing)
            {
                if(!mouse.leftButton.wasPressedThisFrame || workingOutline!=null ||
                    (IslandPointer.OverUI))return false;
                WidthFrame(part.shape);
                if(CurveScreenHandles.Distance(owner.sceneCamera,OutlineWorld(widthOrigin-widthNormal*part.width*.5f),pointer)>IslandPointer.HitRadius(11f) ||
                    !OutlinePointer(pointer,out var start))return false;
                widthOffset=part.width+2*Vector2.Dot(start-widthOrigin,widthNormal);
                resizing=true;
                previewWidth=part.width;
                selectedSide=hoverSide=-1;
            }
            if(OutlinePointer(pointer,out var p))
            {
                float width=Mathf.Clamp(widthOffset-2*Vector2.Dot(p-widthOrigin,widthNormal),FurniturePathPart.MinWidth,FurniturePathPart.MaxWidth);
                if(!Mathf.Approximately(width,previewWidth))ResizeWidth(previewWidth=width,false);
            }
            owner.status.text=GameText.Format("Furniture.width",previewWidth*frame.lossyScale.x);
            if(mouse.leftButton.wasReleasedThisFrame)
            {
                resizing=false;
                if(!Mathf.Approximately(part.width,previewWidth))ResizeWidth(previewWidth,true);
                owner.status.text=string.Empty;
            }
            return true;
        }
        int dragSide,dragIndex,hoverSide=-1,hoverSpan;
        int selectedSide=-1,selectedIndex,selectionState;
        internal bool HasSelection=>selectedSide>=0;
        float hoverT;
        int rightSide=-1,rightSpan,rightState;
        bool rightKnot;
        Vector2 rightStart;
        readonly float clickThreshold;

        internal bool DeleteSelected()
        {
            if(!HasSelection) return false;
            if(Dragging)return true;
            if(owner.Session.Document.Find(outlineHost) is not ItemNode item || selectionState!=owner.Session.StateId)
            {selectedSide=-1;return true;}
            var shape=item.Get<OutlinePart>()?.shape?.Copy() ?? DefaultShape();
            if(shape.IsOpen && shape.KnotCount<=2)return true;
            if(shape.KnotCount<=shape.MinimumKnots){owner.status.text=GameText.Get("OutlineEditTool.DeleteSelected");return true;}
            var scale=frame.lossyScale;
            if(!shape.TryRemove(selectedSide,selectedIndex,new Vector2(Mathf.Abs(scale.x),Mathf.Abs(vertical?scale.y:scale.z))))
            {
                owner.status.text=GameText.Get("OutlineEditTool.DeleteSelected.2");
                return true;
            }
            if(fitsHost!=null && !fitsHost(shape)){owner.status.text=GameText.Get("OutlineEditTool.DeleteSelected.3");return true;}
            commit(item,shape);
            selectedSide=shape.OccupiedSide(selectedSide);
            selectedIndex=Mathf.Min(selectedIndex,shape.sides[selectedSide].Count-1);
            selectionState=owner.Session.StateId;
            hoverSide=-1;
            return true;
        }

        internal bool CanDeleteSelection => HasSelection && !Dragging && selectionState == owner.Session.StateId &&
            owner.Session.Document.Find(outlineHost) is ItemNode item && (item.Get<OutlinePart>()?.shape?.KnotCount ?? (vertical?3:4))>(ResizeWidth!=null?2:3);
        Vector2 dragOffset;
        Vector2? lastDragCursor;
        bool hoverKnot,changedOutline;
        internal OutlineEditTool(IslandBuildingEditor editor,string id,Transform frame,Action<ItemNode,PlatformOutline> preview,Action<ItemNode,PlatformOutline> commit,bool vertical=false,Func<PlatformOutline,bool> fitsHost=null,Action<List<Vector2>> slideDirections=null)
        {owner=editor;outlineHost=id;this.frame=frame;this.vertical=vertical;this.preview=preview;this.commit=commit;
            this.fitsHost=fitsHost;this.slideDirections=slideDirections;
            var orbit=owner.sceneCamera.GetComponent<IslandOrbitCamera>();
            clickThreshold=orbit ? orbit.RightDragThreshold : 4f;
        }
        internal Vector2 FrameSize
        {
            get
            {
                var scale=frame.lossyScale;
                return new Vector2(Mathf.Abs(scale.x),Mathf.Abs(vertical?scale.y:scale.z));
            }
        }
        internal bool Hits(Vector2 pointer)
        {
            if(!frame || CurrentShape is not PlatformOutline shape)return false;
            PickOutline(shape,pointer);
            if(hoverSide>=0)return true;
            if(ResizeWidth==null)return false;
            WidthFrame(shape);
            var item=(ItemNode)owner.Session.Document.Require(outlineHost);
            var grip=widthOrigin-widthNormal*item.RequirePart<FurniturePathPart>().width*.5f;
            return CurveScreenHandles.Distance(owner.sceneCamera,OutlineWorld(grip),pointer)<=IslandPointer.HitRadius(11f);
        }
        internal bool OpenCurve=>ResizeWidth!=null;
        internal PlatformOutline CurrentShape=>owner.Session.Document.Find(outlineHost) is ItemNode item
            ? item.Get<OutlinePart>()?.shape??DefaultShape():null;

        internal void Preset(int form)
        {
            if(Dragging || owner.Session.Document.Find(outlineHost) is not ItemNode item)return;
            var old=item.Get<OutlinePart>()?.shape ?? DefaultShape();
            var shape=CurveTemplates.Create(old,form,FrameSize);
            if(PlatformOutline.SameShape(old,shape))return;
            if(!shape.Valid() || (fitsHost!=null && !fitsHost(shape))){owner.status.text="这个形状超出了可用范围";return;}
            selectedSide=hoverSide=-1;
            commit(item,shape);
            Cancel();
        }

        internal void Cancel()
        {
            if(Dragging && frame && owner.Session?.Document.Find(outlineHost) is ItemNode item) preview(item,item.Get<OutlinePart>()?.shape);
            resizing=false;
            workingOutline=null;
        }
        Vector3 OutlineWorld(Vector2 point) => frame.TransformPoint(vertical?(Vector3)point:new Vector3(point.x,EditHeight,point.y));
        bool OutlinePointer(Vector2 screen,out Vector2 point)
        {
            var ray=owner.sceneCamera.ScreenPointToRay(screen);
            var plane=new Plane(vertical?frame.forward:frame.up,OutlineWorld(Vector2.zero));
            point=default;
            if(!plane.Raycast(ray,out float distance)) return false;
            var local=frame.InverseTransformPoint(ray.GetPoint(distance));
            point=new Vector2(local.x,vertical?local.y:local.z);
            return true;
        }

        void PickOutline(PlatformOutline shape,Vector2 pointer)
        {
            hoverSide=-1; hoverKnot=false;
            float best=IslandPointer.HitRadius(12f);
            for(int s=0;s<shape.sides.Length;s++)
                for(int i=0;i<shape.sides[s].Count;i++)
                {
                    float d=CurveScreenHandles.Distance(owner.sceneCamera,OutlineWorld(shape.At(s,i).point),pointer);
                    if(d>=best) continue;
                    best=d;hoverSide=s;hoverSpan=i;hoverKnot=true;
                }
            if(hoverKnot) return;
            float reach=IslandPointer.HitRadius(14f);
            float nearest=reach*reach;
            var camera=owner.sceneCamera;
            for(int s=0;s<shape.sides.Length;s++)
                for(int span=0;span<shape.SpanCount(s);span++)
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
                rightSide=hoverSide;
                rightKnot=hoverKnot;
                rightSpan=hoverSpan;
                rightStart=pointer;
                rightState=owner.Session.StateId;
            }
            if((pointer-rightStart).sqrMagnitude>clickThreshold*clickThreshold)rightSide=-1;
            if(!released || rightSide<0)return false;
            int side=rightSide;
            rightSide=-1;
            if((!hoverKnot && (hoverT<=.00001f || hoverT>=.99999f)) || hoverKnot!=rightKnot || side!=hoverSide || rightSpan!=hoverSpan || rightState!=owner.Session.StateId)return false;
            if(!hoverKnot && shape.sides[side].Count>=23){owner.status.text=GameText.Get("OutlineEditTool.StraightClick");return true;}
            var result=shape.Copy();
            int index=hoverSpan;
            if(hoverKnot)result.ToggleCorner(side,index,FrameSize);
            else index=result.Split(side,hoverSpan,hoverT,true,FrameSize);
            if(!result.Valid()){owner.status.text=GameText.Get("OutlineEditTool.StraightClick.2");return true;}
            if(fitsHost!=null && !fitsHost(result))return true;
            commit(item,result);
            selectedSide=side;selectedIndex=index;selectionState=owner.Session.StateId;
            return true;
        }

        internal bool UpdateOutline(bool modal=true)
        {
            if(owner.Session.Document.Find(outlineHost) is not ItemNode item || !frame) { Cancel();return false; }
            var keyboard=Keyboard.current;
            if(!Dragging && keyboard!=null && keyboard.ctrlKey.isPressed &&
                (keyboard.zKey.wasPressedThisFrame || keyboard.yKey.wasPressedThisFrame)) return false;
            if(CurveScreenHandles.DeletePressed && HasSelection)return DeleteSelected();
            var mouse=IslandPointer.current;
            if(mouse==null) return modal;
            if(IslandPointer.Mobile && Dragging && (mouse.canceled || (workingOutline!=null && selectionState!=owner.Session.StateId)))
            {
                Cancel();
                selectedSide=-1;
                return true;
            }
            var pointer=mouse.position.ReadValue();
            if(ResizeWidth!=null && EditWidth(item,mouse,pointer))return true;
            if(workingOutline==null)
            {
                if(IslandPointer.OverUI) {rightSide=hoverSide=-1;return modal;}
                var shape=item.Get<OutlinePart>()?.shape ?? DefaultShape();
                PickOutline(shape,pointer);
                if(item.Has<PoolPart>() && !hoverKnot && hoverSide>=0 && keyboard?.shiftKey.isPressed==true && mouse.leftButton.wasPressedThisFrame)
                {
                    var updated=shape.Copy();
                    var range=shape.SnapSpans(hoverSide,hoverSpan);
                    bool overflow=!shape.At(hoverSide,hoverSpan).overflow;
                    for(int i=range.x;i<range.y;i++)
                    {
                        var knot=updated.At(hoverSide,i);
                        knot.overflow=overflow;
                        updated.sides[hoverSide][i]=knot;
                    }
                    commit(item,updated);
                    owner.status.text=overflow?GameText.Get("OutlineEditTool.UpdateOutline"):GameText.Get("OutlineEditTool.UpdateOutline.2");
                    return true;
                }
                if(StraightClick(item,shape,pointer,mouse.rightButton.wasPressedThisFrame,mouse.rightButton.wasReleasedThisFrame))return true;
                if(mouse.rightButton.isPressed)return modal;
                if(mouse.leftButton.wasPressedThisFrame && hoverSide<0)selectedSide=-1;
                if(!mouse.leftButton.wasPressedThisFrame || hoverSide<0 || !OutlinePointer(pointer,out var local)) return modal;
                if(!hoverKnot && (hoverT<=.00001f || hoverT>=.99999f))return true;
                if(!hoverKnot && shape.sides[hoverSide].Count>=23) {owner.status.text=GameText.Get("OutlineEditTool.StraightClick");return true;}
                lastDragCursor=null;
                workingOutline=shape.Copy();
                dragSide=hoverSide;
                dragIndex=hoverKnot ? hoverSpan : workingOutline.Split(dragSide,hoverSpan,hoverT,false,FrameSize);
                selectedSide=dragSide;selectedIndex=dragIndex;selectionState=owner.Session.StateId;
                dragOffset=workingOutline.At(dragSide,dragIndex).point-local;
                changedOutline=!hoverKnot;
            }
            if(mouse.HoldingCorner(out bool complete))
            {
                if(!complete)return true;
                var straight=workingOutline;
                workingOutline=null;
                straight.ToggleCorner(dragSide,dragIndex,FrameSize);
                if(!straight.Valid() || (fitsHost!=null && !fitsHost(straight)))
                {
                    selectedSide=-1;
                    owner.status.text=GameText.Get("OutlineEditTool.StraightClick.2");
                    return true;
                }
                if(changedOutline || !PlatformOutline.SameShape(straight,item.Get<OutlinePart>()?.shape ?? DefaultShape()))
                    commit(item,straight);
                selectionState=owner.Session.StateId;
                return true;
            }
            if(OutlinePointer(pointer,out var cursor) && (!lastDragCursor.HasValue || !cursor.Equals(lastDragCursor.Value)))
            {
                lastDragCursor=cursor;
                var knot=workingOutline.At(dragSide,dragIndex);
                var previous=knot;
                knot.point=cursor+dragOffset;
                if(workingOutline.IsOpen && knot.corner && dragIndex>0 && dragIndex<workingOutline.KnotCount-1)
                {
                    var a=workingOutline.At(0,dragIndex-1).point;
                    var b=workingOutline.At(0,dragIndex+1).point;
                    // Every point on the circle with diameter AB forms a right angle at the knot.
                    var center=(a+b)*.5f;
                    var square=center+(knot.point-center).normalized*(Vector2.Distance(a,b)*.5f);
                    if(Vector2.Distance(knot.point,square)<.075f)knot.point=square;
                }
                if((knot.point-previous.point).sqrMagnitude>1e-12f)
                {
                    var size=FrameSize;
                    PlatformOutline MoveTo(Vector2 point)
                    {
                        var shape=workingOutline.Copy();
                        shape.Move(dragSide,dragIndex,point,size);
                        return shape;
                    }
                    bool Fits(PlatformOutline shape)=>shape.Valid() && (fitsHost==null || fitsHost(shape));
                    var candidate=MoveTo(knot.point);
                    if(!Fits(candidate))
                    {
                        candidate=null;
                        if(fitsHost!=null)
                        {
                            tangents.Clear();
                            tangents.Add(Vector2.right);
                            tangents.Add(Vector2.up);
                            slideDirections?.Invoke(tangents);
                            candidate=SlideToBoundary(previous.point,knot.point,size,tangents,MoveTo,Fits,out var accepted);
                            dragOffset=accepted-cursor;
                        }
                    }
                    if(candidate!=null)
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
                if(changedOutline && result.Valid() && (fitsHost==null || fitsHost(result)))
                    commit(item,result);
                else preview(item,item.Get<OutlinePart>()?.shape);
                selectionState=owner.Session.StateId;
            }
            return true;
        }

        // Advance to contact first, then spend the remaining drag along the closest feasible edge.
        internal static PlatformOutline SlideToBoundary(Vector2 start,Vector2 goal,Vector2 scale,List<Vector2> directions,
            Func<Vector2,PlatformOutline> move,Func<PlatformOutline,bool> fits,out Vector2 accepted)
        {
            PlatformOutline Furthest(Vector2 from,Vector2 to,out Vector2 point)
            {
                float lo=0,hi=1;
                PlatformOutline result=null;
                for(int i=0;i<12;i++)
                {
                    float t=(lo+hi)*.5f;
                    var trial=move(Vector2.Lerp(from,to,t));
                    if(fits(trial)){lo=t;result=trial;}else hi=t;
                }
                point=Vector2.Lerp(from,to,lo);
                return result;
            }
            var best=Furthest(start,goal,out var contact);
            accepted=contact;
            var remaining=Vector2.Scale(goal-contact,scale);
            float bestError=remaining.sqrMagnitude;
            for(int i=0;i<directions.Count;i++)
            {
                var axis=Vector2.Scale(directions[i],scale).normalized;
                var along=axis*Vector2.Dot(remaining,axis);
                if((remaining-along).sqrMagnitude>=bestError-1e-12f || along.sqrMagnitude<1e-12f)continue;
                var point=contact+new Vector2(along.x/scale.x,along.y/scale.y);
                // The straight sweep has already tested this direction up to first contact.
                if((remaining-along).sqrMagnitude<1e-12f)continue;
                var trial=move(point);
                if(!fits(trial))trial=Furthest(contact,point,out point);
                float error=Vector2.Scale(goal-point,scale).sqrMagnitude;
                if(trial!=null && error<bestError){best=trial;accepted=point;bestError=error;}
            }
            return best;
        }

        internal bool DrawOutline()
        {
            if(outlineHost==null || !frame ||
                owner.Session.Document.Find(outlineHost) is not ItemNode item) return false;
            var shape=workingOutline ?? item.Get<OutlinePart>()?.shape ?? DefaultShape();
            var camera=owner.sceneCamera;
            if(ResizeWidth!=null)
            {
                if(!resizing)WidthFrame(shape);
                float width=resizing?previewWidth:item.RequirePart<FurniturePathPart>().width;
                CurveScreenHandles.Draw(camera,OutlineWorld(widthOrigin-widthNormal*width*.5f),new Color(.25f,.75f,1f),8);
            }
            var originalMatrix=GUI.matrix; var originalColor=GUI.color;
            Color edge = new Color(1f,.94f,.76f);
            Color accent = new Color(1f,.71f,.22f);
            var highlight=hoverSide>=0 && hoverSpan<shape.sides[hoverSide].Count
                ? shape.SnapSpans(hoverSide,hoverSpan) : default;
            for(int s=0;s<shape.sides.Length;s++)
                for(int span=0;span<shape.SpanCount(s);span++)
                {
                    var previous=camera.WorldToScreenPoint(OutlineWorld(shape.At(s,span).point));
                    for(int i=1;i<=PlatformOutline.Samples;i++)
                    {
                        var next=camera.WorldToScreenPoint(OutlineWorld(shape.Evaluate(s,span,i/(float)PlatformOutline.Samples)));
                        if(previous.z>0 && next.z>0)
                        {
                            var start=new Vector2(previous.x,Screen.height-previous.y);
                            var delta=new Vector2(next.x-previous.x,previous.y-next.y);
                            GUI.color=hoverSide==s && span>=highlight.x && span<highlight.y ? accent : shape.At(s,span).overflow ? Color.cyan : edge;
                            GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg,start);
                            GUI.DrawTexture(new Rect(start.x,start.y-1,delta.magnitude,2),Texture2D.whiteTexture);
                            GUI.matrix=originalMatrix;
                        }
                        previous=next;
                    }
                }
            GUI.color=originalColor;
            for(int s=0;s<shape.sides.Length;s++)
                for(int i=0;i<shape.sides[s].Count;i++)
                    CurveScreenHandles.Draw(camera,OutlineWorld(shape.At(s,i).point),s==selectedSide && i==selectedIndex && selectionState==owner.Session.StateId ? accent : edge,6);
            if(workingOutline==null && !hoverKnot && hoverSide>=0 && hoverSpan<shape.sides[hoverSide].Count)
                CurveScreenHandles.Draw(camera,OutlineWorld(shape.Evaluate(hoverSide,hoverSpan,hoverT)),accent,9,true);
            return true;
        }
    }
}
