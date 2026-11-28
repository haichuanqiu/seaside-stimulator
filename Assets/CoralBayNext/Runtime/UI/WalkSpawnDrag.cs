using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class WalkSpawnDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        internal System.Action<Vector2> Drop;
        RectTransform ghost;
        Canvas canvas;

        public void OnBeginDrag(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            e.eligibleForClick = false;
            canvas = GetComponentInParent<Canvas>().rootCanvas;
            var source = GetComponentInChildren<Image>();
            var image = new GameObject("Walk placement", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            ghost = image.rectTransform;
            ghost.SetParent(canvas.transform, false);
            image.sprite = source.sprite;
            image.raycastTarget = false;
            image.preserveAspect = true;
            image.color = new Color(1,1,1,.8f);
            ghost.sizeDelta = new Vector2(36,36);
            OnDrag(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (ghost && RectTransformUtility.ScreenPointToWorldPointInRectangle((RectTransform)canvas.transform,
                e.position, e.pressEventCamera, out var position)) ghost.position = position;
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (!ghost) return;
            OnDisable();
            if (!(e.pointerCurrentRaycast.module is GraphicRaycaster)) Drop?.Invoke(e.position);
        }

        void OnDisable()
        {
            if (ghost) Destroy(ghost.gameObject);
            ghost = null;
        }
    }
}
