using System;
using UnityEngine.EventSystems;

namespace CoralBayNext.Presentation
{
    public sealed class BagGridDrag : UIBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        internal Action<PointerEventData> begin, move, end;
        public void OnBeginDrag(PointerEventData e) { e.eligibleForClick=false; begin?.Invoke(e); }
        public void OnDrag(PointerEventData e) => move?.Invoke(e);
        public void OnEndDrag(PointerEventData e) => end?.Invoke(e);
    }
}
