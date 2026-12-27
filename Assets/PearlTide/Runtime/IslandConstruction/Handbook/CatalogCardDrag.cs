using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    public sealed class CatalogCardDrag : MonoBehaviour, IInitializePotentialDragHandler,
        IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        BuildingDefinition item;
        GalleryEntry? galleryEntry, heldEntry;
        internal void BindGallery(GalleryEntry entry,IslandBuildingEditor owner,ScrollRect list)
        {
            Bind(entry.Item,owner,list);
            galleryEntry=entry;
            rail=null;
        }
        BoardwalkDefinition rail;
        IslandBuildingEditor editor;
        ScrollRect scroll;
        bool scrolling, tracking, carryingRail;
        Vector2 scrollStart;
        internal bool IsTracking => tracking;

        public void Bind(BuildingDefinition definition, IslandBuildingEditor owner, ScrollRect list)
        {
            galleryEntry=null;
            item = definition;
            rail = definition is BoardwalkDefinition { curveKind: BezierPathKind.Offset } style ? style : null;
            editor = owner;
            scroll = list;
            enabled = true;
        }

        public void OnInitializePotentialDrag(PointerEventData e) => scroll.OnInitializePotentialDrag(e);

        public void OnBeginDrag(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            tracking = true;
            heldEntry = galleryEntry;
            scrollStart = scroll.content.anchoredPosition;
            e.eligibleForClick = false;
            var delta = e.position - e.pressPosition;
            bool vertical=Mathf.Abs(delta.y)>Mathf.Abs(delta.x);
            scrolling=InsideList(e) && (vertical
                ? scroll.vertical && scroll.content.rect.height>scroll.viewport.rect.height
                : scroll.horizontal && scroll.content.rect.width>scroll.viewport.rect.width);
            if (scrolling) scroll.OnBeginDrag(e);
            else StartPickup(e);
        }

        bool InsideList(PointerEventData e) =>
            RectTransformUtility.RectangleContainsScreenPoint(scroll.viewport, e.position, e.pressEventCamera);

        public void OnDrag(PointerEventData e)
        {
            if (!tracking) return;
            var delta = e.position - e.pressPosition;
            bool horizontalSwipe = heldEntry.HasValue && Mathf.Abs(delta.x) > Mathf.Abs(delta.y);
            if (scrolling && (horizontalSwipe || InsideList(e))) { scroll.OnDrag(e); return; }
            if (scrolling)
            {
                EndScroll(e,true);
            }
            StartPickup(e);
        }

        void StartPickup(PointerEventData e)
        {
            if (carryingRail) return;
            if (rail) carryingRail = editor.BeginCatalogRailDrag(rail,e);
            else LeaveCard(e);
        }

        void EndScroll(PointerEventData e,bool leavingList)
        {
            scroll.OnEndDrag(e);
            scrolling = false;
            if (!leavingList) return;
            scroll.StopMovement();
            if (rail) scroll.content.anchoredPosition = scrollStart;
        }

        void LeaveCard(PointerEventData e)
        {
            if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)transform, e.position, e.pressEventCamera)) return;
            tracking = false;
            if(heldEntry is {} entry)editor.PickUpGalleryItem(entry);
            else editor.PickUpCatalogItem(item);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (!tracking) return;
            if (rail)
            {
                bool leftList = !InsideList(e);
                if (scrolling) EndScroll(e,leftList);
                // The release may be the first event outside the viewport after a scroll.
                if (!carryingRail && leftList) carryingRail = editor.BeginCatalogRailDrag(rail,e);
                if (carryingRail) editor.EndCatalogRailDrag(e);
            }
            else if (scrolling) EndScroll(e,false);
            else LeaveCard(e);
            tracking = scrolling = carryingRail = false;
        }

        void OnDisable()
        {
            if (carryingRail && editor) editor.CancelCatalogRailDrag();
            tracking = scrolling = carryingRail = false;
        }
    }
}
