using UnityEngine;
using UnityEngine.EventSystems;
namespace CoralBayNext.Presentation
{
    public sealed class IslandMapInput : MonoBehaviour,IDragHandler,IScrollHandler
    {
        public IslandMapPanel map;
        public void OnDrag(PointerEventData eventData){if(map)map.Pan(eventData.delta);}
        public void OnScroll(PointerEventData eventData){if(map)map.Zoom(eventData.scrollDelta.y);}
    }
}
