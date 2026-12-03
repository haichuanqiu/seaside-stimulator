using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class IconButtonCaption : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler, IPointerClickHandler
    {
        public Graphic icon;

        public Graphic caption;

        private bool hovered;

        private bool keyboardFocus;

        private ActionTooltip tooltip;

        internal void Bind(Image image, Text text)
        {
            icon = image;
            caption = text;
            Refresh();
        }

        private void OnEnable()
        {
            Refresh();
        }

        private void OnDisable()
        {
            hovered = (keyboardFocus = false);
            if ((bool)tooltip)
            {
                tooltip.Dismiss(this);
            }
        }

        public void OnPointerEnter(PointerEventData e)
        {
            hovered = true;
            Refresh();
        }

        public void OnPointerExit(PointerEventData e)
        {
            hovered = false;
            Refresh();
        }

        public void OnSelect(BaseEventData e)
        {
            keyboardFocus = !(e is PointerEventData) && !hovered;
            Refresh();
        }

        public void OnDeselect(BaseEventData e)
        {
            keyboardFocus = false;
            Refresh();
        }

        public void OnPointerClick(PointerEventData e)
        {
            hovered = (keyboardFocus = false);
            Refresh();
        }

        private void Refresh()
        {
            if (!caption)
            {
                return;
            }
            bool flag = (bool)icon && (!(icon is Image image) || (bool)image.sprite);
            caption.enabled = !flag;
            if ((bool)icon)
            {
                icon.enabled = flag;
            }
            if (flag && (hovered || keyboardFocus) && base.isActiveAndEnabled && caption is Text text)
            {
                if (!tooltip)
                {
                    tooltip = ActionTooltip.For(GetComponentInParent<Canvas>().rootCanvas);
                }
                tooltip.Show(this, text);
            }
            else if ((bool)tooltip)
            {
                tooltip.Dismiss(this);
            }
        }
    }
}
