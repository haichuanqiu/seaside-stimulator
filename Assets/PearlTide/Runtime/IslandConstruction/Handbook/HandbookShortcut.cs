using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    public sealed class HandbookShortcut : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        ISelectHandler, IDeselectHandler
    {
        internal const int Size = 103;
        [SerializeField] Button button;
        [SerializeField] Text number;
        [SerializeField] Image glyph;
        [SerializeField] Text tooltip;
        internal Button Button => button;
        internal string Category { get; private set; }
        bool hovered, focused;

        internal void Bind(int index, Action<string> open)
        {
            number.text = index < 10 ? ((index + 1) % 10).ToString() : "";
            button.onClick.AddListener(() => open(Category));
        }

        internal void Show(string category, string caption, Sprite icon)
        {
            Category = category;
            name = caption;
            tooltip.text = caption;
            var text=number.rectTransform;
            text.anchorMin=Vector2.zero;text.anchorMax=Vector2.one;
            text.offsetMin=new Vector2(27,0);
            text.offsetMax=new Vector2(-3,0);
            number.alignment=TextAnchor.MiddleCenter;
            number.fontSize=16;number.resizeTextForBestFit=true;
            number.resizeTextMinSize=12;number.resizeTextMaxSize=16;
            number.text=caption;
            var iconRect=glyph.rectTransform;
            iconRect.anchorMin=iconRect.anchorMax=new Vector2(0,.5f);
            iconRect.pivot=Vector2.one*.5f;
            iconRect.sizeDelta=Vector2.one*24;
            iconRect.anchoredPosition=new Vector2(15,0);
            ((RectTransform)transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,Size);
            var sizing=GetComponent<LayoutElement>();
            if(sizing)sizing.preferredWidth=Size;
            glyph.sprite = icon;
            gameObject.SetActive(true);
        }

        public void OnPointerEnter(PointerEventData e) { hovered = true; ShowTip(); }
        public void OnPointerExit(PointerEventData e) { hovered = false; ShowTip(); }
        public void OnSelect(BaseEventData e) { focused = e is not PointerEventData; ShowTip(); }
        public void OnDeselect(BaseEventData e) { focused = false; ShowTip(); }
        void OnDisable() { focused = hovered = false; ShowTip(); }
        void ShowTip() { if (tooltip) tooltip.transform.parent.gameObject.SetActive(hovered || focused); }
    }
}
