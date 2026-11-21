using System;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class BoardwalkWidthSlider : Slider
    {
        public event Action BeginAdjustment;
        public event Action EndAdjustment;

        public override void OnPointerDown(PointerEventData eventData)
        {
            if (IsInteractable() && eventData.button == PointerEventData.InputButton.Left)
                BeginAdjustment?.Invoke();
            base.OnPointerDown(eventData);
        }

        public override void OnPointerUp(PointerEventData eventData)
        {
            base.OnPointerUp(eventData);
            if (eventData.button == PointerEventData.InputButton.Left)
                EndAdjustment?.Invoke();
        }
    }
}
