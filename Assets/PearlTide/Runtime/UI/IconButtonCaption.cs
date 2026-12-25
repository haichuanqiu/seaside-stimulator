using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PearlTide.Presentation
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
            if(caption is Text buttonText && transform.parent && (transform.parent.name=="HouseEditPanel" || transform.parent.name=="House Building Tools"||transform.parent.name=="Island detail"||transform.parent.name=="Ordinary item and group properties") && transform is RectTransform rect && rect.rect.width>=90 && rect.rect.height>=31 && !string.IsNullOrWhiteSpace(buttonText.text))
            {
                flag=false;
                var r=buttonText.rectTransform;
                r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;
                r.offsetMin=new Vector2(4,0);r.offsetMax=new Vector2(-4,0);
                buttonText.alignment=TextAnchor.MiddleCenter;
                buttonText.resizeTextForBestFit=true;buttonText.resizeTextMinSize=12;buttonText.resizeTextMaxSize=18;
            }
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
