using UnityEngine;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    internal static class BuildActionIcon
    {
        internal enum Action
        {
            Undo,
            Redo,
            Options,
            Back,
            Tools,
            Select,
            Insert,
            Edit,
            House,
            Done,
            Trash,
            Save,
            Restore,
            Book,
            Copy,
            Lock,
            Star,
            Layers,
            Size,
            Replace,
            Recent,
            Close,
            Coin,
            LinkOff,
            Pin,
            WallsFull,
            WallsCutaway,
            Furnish
        }

        internal static Sprite SpriteFor(Action action)
        {
            return Resources.Load<Sprite>("PearlTide/BuildActions/" + action);
        }

        internal static Image Stamp(Transform parent, string name, Vector2 anchor, Vector2 position, float size)
        {
            Image component = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
            RectTransform rectTransform = component.rectTransform;
            rectTransform.SetParent(parent, false);
            Vector2 anchorMin = (rectTransform.anchorMax = anchor);
            rectTransform.anchorMin = anchorMin;
            rectTransform.anchoredPosition = position;
            rectTransform.sizeDelta = Vector2.one * size;
            component.preserveAspect = true;
            component.raycastTarget = false;
            return component;
        }

        internal static void Bind(Button button, Action action)
        {
            if (!button)
            {
                return;
            }
            Sprite sprite = SpriteFor(action);
            Text componentInChildren = button.GetComponentInChildren<Text>(true);
            if (!sprite || !componentInChildren)
            {
                return;
            }
            IconButtonCaption iconButtonCaption = button.GetComponent<IconButtonCaption>() ?? button.gameObject.AddComponent<IconButtonCaption>();
            Image image = iconButtonCaption.icon as Image;
            if (!image)
            {
                foreach (Transform item in button.transform)
                {
                    if (item.TryGetComponent<Image>(out var component) && (bool)component.sprite)
                    {
                        image = component;
                        break;
                    }
                }
            }
            if (!image)
            {
                image = Stamp(button.transform, "Illustration", Vector2.one * 0.5f, Vector2.zero, 28f);
            }
            RectTransform rectTransform = image.rectTransform;
            Vector2 vector2 = (rectTransform.pivot = Vector2.one * 0.5f);
            Vector2 anchorMin = (rectTransform.anchorMax = vector2);
            rectTransform.anchorMin = anchorMin;
            rectTransform.sizeDelta = Vector2.one * 28f;
            rectTransform.anchoredPosition = Vector2.zero;
            image.raycastTarget = false;
            image.preserveAspect = true;
            image.sprite = sprite;
            image.color = Color.white;
            iconButtonCaption.Bind(image, componentInChildren);
        }
    }
}
