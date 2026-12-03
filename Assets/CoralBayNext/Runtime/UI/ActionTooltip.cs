using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class ActionTooltip : MonoBehaviour
    {
        private RectTransform canvasRect;

        private RectTransform bubble;

        private Text label;

        private Text source;

        private IconButtonCaption owner;

        private readonly Vector3[] corners = new Vector3[4];

        internal static ActionTooltip For(Canvas canvas)
        {
            ActionTooltip componentInChildren = canvas.GetComponentInChildren<ActionTooltip>(true);
            if ((bool)componentInChildren)
            {
                return componentInChildren;
            }
            GameObject gameObject = new GameObject("Action hint", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            ActionTooltip actionTooltip = gameObject.AddComponent<ActionTooltip>();
            actionTooltip.canvasRect = (RectTransform)canvas.transform;
            actionTooltip.bubble = (RectTransform)gameObject.transform;
            actionTooltip.bubble.SetParent(canvas.transform, false);
            RectTransform rectTransform = actionTooltip.bubble;
            Vector2 anchorMin = (actionTooltip.bubble.anchorMax = actionTooltip.canvasRect.pivot);
            rectTransform.anchorMin = anchorMin;
            actionTooltip.bubble.pivot = new Vector2(0.5f, 1f);
            Image component = gameObject.GetComponent<Image>();
            component.color = new Color32(28, 56, 54, 248);
            component.raycastTarget = false;
            actionTooltip.label = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text)).GetComponent<Text>();
            RectTransform rectTransform2 = actionTooltip.label.rectTransform;
            rectTransform2.SetParent(gameObject.transform, false);
            rectTransform2.anchorMin = Vector2.zero;
            rectTransform2.anchorMax = Vector2.one;
            rectTransform2.offsetMin = new Vector2(8f, 3f);
            rectTransform2.offsetMax = new Vector2(-8f, -3f);
            actionTooltip.label.color = new Color32(255, 243, 215, 255);
            actionTooltip.label.fontSize = 16;
            actionTooltip.label.alignment = TextAnchor.MiddleCenter;
            actionTooltip.label.raycastTarget = false;
            return actionTooltip;
        }

        internal void Show(IconButtonCaption button, Text caption)
        {
            owner = button;
            source = caption;
            label.font = caption.font;
            bubble.SetAsLastSibling();
            gameObject.SetActive(true);
            LateUpdate();
        }

        internal void Dismiss(IconButtonCaption button)
        {
            if (!(owner != button))
            {
                owner = null;
                gameObject.SetActive(false);
            }
        }

        private void LateUpdate()
        {
            if (!owner || !source)
            {
                gameObject.SetActive(false);
                return;
            }
            label.text = source.text;
            Rect rect = canvasRect.rect;
            float num = Mathf.Min(rect.width - 12f, label.preferredWidth + 20f);
            bubble.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, num);
            float num2 = Mathf.Max(30f, label.preferredHeight + 8f);
            bubble.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, num2);
            ((RectTransform)owner.transform).GetWorldCorners(corners);
            Vector3 vector = canvasRect.InverseTransformPoint(corners[0]);
            Vector3 vector2 = canvasRect.InverseTransformPoint(corners[2]);
            float x = Mathf.Clamp((vector.x + vector2.x) * 0.5f, rect.xMin + num * 0.5f + 5f, rect.xMax - num * 0.5f - 5f);
            float num3 = vector.y - 5f;
            if (num3 - num2 < rect.yMin + 4f)
            {
                num3 = vector2.y + num2 + 5f;
            }
            bubble.anchoredPosition = new Vector2(x, Mathf.Min(num3, rect.yMax - 4f));
        }
    }
}
