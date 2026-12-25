using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace PearlTide.Presentation
{
    [DefaultExecutionOrder(-500)]
    internal sealed class IslandTouchInput : MonoBehaviour
    {
        IslandGameSession session;
        static IslandTouchInput active;
        TouchOverlay overlay;
        readonly HashSet<Finger> world = new();
        readonly List<RaycastResult> hits = new();
        PointerEventData probe;
        EventSystem events;
        readonly IslandPointer pointer=IslandPointer.touch;
        bool orbitCandidate, orbiting;
        bool pending, held, ignoreUntilUp, mouseWorld, interrupt;
        int lastCount;
        Vector2 previous, center;
        float separation;

        internal void Bind(IslandGameSession owner)
        {
            session=owner;
            if (session.TouchEnabled) Activate();
        }
        void Activate()
        {
            active=this;
            EnhancedTouchSupport.Enable();
            IslandPointer.mobile=true;
            overlay ??= new TouchOverlay(transform);
            ResetGesture();
            pointer.pixel=new Vector2(Screen.width,Screen.height)*.5f;
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
            if (IslandWalkPlayer.Active) IslandWalkPlayer.Active.RefreshCursor();
        }
        void Deactivate()
        {
            if (active!=this) return;
            ResetGesture();
            overlay.Hide();
            EnhancedTouchSupport.Disable();
            active=null;
            IslandPointer.mobile=false;
            if (IslandWalkPlayer.Active) IslandWalkPlayer.Active.RefreshCursor();
        }
        void OnDisable() => Deactivate();
        void OnApplicationFocus(bool focused)
        {
            if (!focused && active==this)
            {
                interrupt=true;
                overlay.Hide();
            }
        }
        void ResetGesture()
        {
            world.Clear();
            orbitCandidate=orbiting=pending=held=ignoreUntilUp=mouseWorld=interrupt=false;
            lastCount=0;
            pointer.primary=default;
            pointer.movement=pointer.orbit=pointer.pan=Vector2.zero;
            pointer.canceled=false;
            pointer.pinch=0;
            pointer.blocked=true;
        }

        bool HitUI(Vector2 pixel)
        {
            if (!EventSystem.current) return false;
            if (events!=EventSystem.current)
            {
                events=EventSystem.current;
                probe=new PointerEventData(events);
            }
            probe.Reset();
            probe.position=pixel;
            events.RaycastAll(probe,hits);
            foreach (var hit in hits)
                if (hit.module is UnityEngine.UI.GraphicRaycaster || hit.module is UnityEngine.UIElements.PanelRaycaster)
                    return true;
            return false;
        }

        void Update()
        {
            bool enabledForScene=session && session.TouchEnabled;
            if (active==this && (interrupt || (!enabledForScene && held)))
            {
                // Deliver a final canceled frame to all tools before changing devices.
                bool release=held;
                ResetGesture();
                pointer.primary=new(false,false,release);
                pointer.canceled=true;
                overlay.Hide();
                return;
            }
            if (!enabledForScene) { Deactivate(); return; }
            if (active!=this) Activate();
            overlay.BeginFrame();
            if(session.TouchBuilding)overlay.BuildStick();
            pointer.primary=default;
            pointer.canceled=false;
            pointer.movement=pointer.orbit=pointer.pan=Vector2.zero;
            pointer.pinch=0;

            int count=0;
            Vector2 first=default, second=default, sum=default, end=previous;
            bool ended=false;
            var touches=Touch.activeTouches;
            foreach (var t in touches)
            {
                var pos=t.screenPosition;
                if (t.phase==Phase.Began)
                {
                    world.Remove(t.finger);
                    if (!HitUI(pos)) world.Add(t.finger);
                }
                if (!world.Contains(t.finger)) continue;
                if (t.phase==Phase.Ended || t.phase==Phase.Canceled)
                {
                    world.Remove(t.finger);
                    end=pos;
                    ended=true;
                    if (t.phase==Phase.Canceled) pointer.canceled=true;
                    continue;
                }
                if (count==0) first=pos;
                if (count==1) second=pos;
                count++;
                sum+=pos;
            }

            // Editor simulation. A real touch always wins over a mirrored mouse.
            var mouse=Mouse.current;
            if (touches.Count==0 && mouse!=null)
            {
                var pos=mouse.position.ReadValue();
                if (mouse.leftButton.wasPressedThisFrame) mouseWorld=!HitUI(pos);
                if (mouseWorld)
                {
                    if (mouse.leftButton.isPressed || mouse.leftButton.wasPressedThisFrame) { first=sum=pos;count=1; }
                    else { mouseWorld=false;ended=true;end=pos; }
                }
                if (!mouseWorld && (mouse.rightButton.isPressed || mouse.middleButton.isPressed || mouse.scroll.ReadValue().y!=0) && !HitUI(pos))
                {
                    if (mouse.rightButton.isPressed) pointer.orbit=mouse.delta.ReadValue();
                    if (mouse.middleButton.isPressed) pointer.pan=mouse.delta.ReadValue();
                    pointer.pinch=mouse.scroll.ReadValue().y*.001f;
                }
            }
            else mouseWorld=false;

            // Once two fingers are on the world, lifting one must never place an object.
            if (count>=2 || ignoreUntilUp || pointer.canceled || (ended && count>0))
            {
                if (held) pointer.primary=new(false,false,true);
                pointer.canceled=pointer.blocked=true;
                orbitCandidate=orbiting=pending=held=false;
                ignoreUntilUp=count!=0;
                if (count>=2)
                {
                    Vector2 mid=sum/count;
                    float span=Vector2.Distance(first,second);
                    if (lastCount==count && !ended)
                    {
                        if (count==2)
                        {
                            pointer.orbit=mid-center;
                            pointer.pinch=Mathf.Log(Mathf.Max(span,8)/Mathf.Max(separation,8));
                        }
                        else pointer.pan=mid-center;
                    }
                    center=mid;
                    separation=span;
                }
            }
            else Single(count==1, count==1 ? first : end);
            lastCount=count;
        }

        void Single(bool down, Vector2 pos)
        {
            if (down && lastCount==0)
            {
                orbitCandidate=session.OrbitOnDrag(pos);
                pending=true;
                pointer.began=Time.unscaledTime;
                pointer.moved=false;
                pointer.origin=previous=pos;
            }
            pointer.blocked=(!down && !held && !pending) || HitUI(pos);
            if (orbiting)
            {
                pointer.blocked=true;
                if(down) pointer.orbit=pos-previous;
                previous=pos;
                orbiting=down;
                return;
            }
            if (!pending && !held) return;
            float slop=Mathf.Clamp(Screen.height*.012f,8,28);
            pointer.moved |= (pos-pointer.origin).sqrMagnitude>slop*slop;
            if (pending && orbitCandidate && pointer.moved)
            {
                pending=orbitCandidate=false;
                orbiting=down;
                pointer.blocked=true;
                pointer.orbit=pos-pointer.origin;
                previous=pos;
                return;
            }
            if(pending && orbitCandidate && down)return;
            pointer.movement=pos-previous;
            previous=pos;
            pointer.pixel=pointer.moved ? pos : pointer.origin;
            if (pending)
            {
                // Briefly arbitrate a second finger. Even a very short tap gets
                // distinct down/up frames so existing drag tools can terminate.
                if (down && !pointer.moved && Time.unscaledTime-pointer.began<.085f) return;
                pending=false;
                if (pointer.blocked) return;
                pointer.pixel=pointer.origin;
                pointer.primary=new(true,true,false);
                held=true;
            }
            else if (held)
            {
                pointer.primary=new(false,down,!down);
                held=down;
            }
        }

        internal static void Progress(Vector2 point,float fraction) => active?.overlay.Progress(point,fraction);
        void LateUpdate() { if (active==this) overlay.Present(); }
        internal static TouchOverlay Hud => active ? active.overlay : null;
    }
}
