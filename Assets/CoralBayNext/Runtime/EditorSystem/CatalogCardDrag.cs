using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class CatalogCardDrag : MonoBehaviour, IInitializePotentialDragHandler,
        IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        BuildingDefinition item;
        Action<BuildingDefinition> pickUp;
        ScrollRect scroll;
        bool scrolling, tracking;

        public void Bind(BuildingDefinition definition, Action<BuildingDefinition> onPickup, ScrollRect list)
        {
            item = definition;
            pickUp = onPickup;
            scroll = list;
            enabled = true;
        }

        public void OnInitializePotentialDrag(PointerEventData e) => scroll.OnInitializePotentialDrag(e);

        public void OnBeginDrag(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            tracking = true;
            e.eligibleForClick = false;
            var delta = e.position - e.pressPosition;
            scrolling = scroll.vertical && scroll.content.rect.height > scroll.viewport.rect.height &&
                Mathf.Abs(delta.y) > Mathf.Abs(delta.x) && InsideList(e);
            if (scrolling) scroll.OnBeginDrag(e);
            else LeaveCard(e);
        }

        bool InsideList(PointerEventData e) =>
            RectTransformUtility.RectangleContainsScreenPoint(scroll.viewport, e.position, e.pressEventCamera);

        public void OnDrag(PointerEventData e)
        {
            if (!tracking) return;
            if (scrolling && InsideList(e)) { scroll.OnDrag(e); return; }
            if (scrolling) { scroll.OnEndDrag(e); scroll.StopMovement(); scrolling = false; }
            LeaveCard(e);
        }

        void LeaveCard(PointerEventData e)
        {
            if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)transform, e.position, e.pressEventCamera)) return;
            tracking = false;
            pickUp(item);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (!tracking) return;
            if (scrolling) scroll.OnEndDrag(e);
            else LeaveCard(e);
            tracking = scrolling = false;
        }

        void OnDisable() => tracking = scrolling = false;
    }
}
