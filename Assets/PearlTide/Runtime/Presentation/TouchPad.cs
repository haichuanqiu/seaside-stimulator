using UnityEngine;
using UnityEngine.EventSystems;

namespace PearlTide.Presentation
{
    // Pointer ownership allows walking, looking and holding an action simultaneously.
    internal sealed class TouchPad : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler
    {
        internal RectTransform knob;
        internal Vector2 axis;
        internal bool pressed;
        internal bool Held => owner.HasValue;
        int? owner;
        bool queued;
        CovePaper paper;
        Color idle;

        void Awake()
        {
            paper=GetComponent<CovePaper>();
            idle=paper.color;
        }
        internal void Sample()
        {
            pressed=queued;
            queued=false;
        }
        public void OnPointerDown(PointerEventData e)
        {
            if (Held || e.button!=PointerEventData.InputButton.Left) return;
            owner=e.pointerId;
            queued=true;
            if (knob) OnDrag(e);
            else paper.color=new Color(1,.79f,.35f,.98f);
        }
        public void OnDrag(PointerEventData e)
        {
            if (!knob || owner!=e.pointerId) return;
            var rect=(RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,e.position,e.pressEventCamera,out var p)) return;
            float radius=rect.rect.width*.34f;
            axis=Vector2.ClampMagnitude(p/radius,1);
            knob.anchoredPosition=axis*radius;
            if (axis.sqrMagnitude<.015f) axis=Vector2.zero;
        }
        public void OnPointerUp(PointerEventData e)
        {
            if (owner==e.pointerId) Release();
        }
        void OnDisable()
        {
            pressed=queued=false;
            Release();
        }
        void Release()
        {
            owner=null;
            axis=Vector2.zero;
            if (knob) knob.anchoredPosition=Vector2.zero;
            if (paper) paper.color=idle;
        }
    }
}
