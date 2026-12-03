using System;
using UnityEngine;
using UnityEngine.UI;
namespace CoralBayNext.Presentation
{
    public sealed class ItemChoiceCard : MonoBehaviour
    {
        public Button button;
        public Image icon;
        public Text label;
        [SerializeField] Text price;
        [SerializeField] Image selectionFrame;
        [SerializeField] Sprite fallbackIcon;
        [SerializeField] Color fallbackInk = new Color32(52, 93, 87, 255);
        public BuildingDefinition Definition { get; private set; }
        ColorBlock defaultColors;
        bool bound;
        public void Highlight(bool selected)
        {
            if (selectionFrame) selectionFrame.enabled = selected;
            var colors = defaultColors;
            if (selected && !selectionFrame) colors.normalColor = new Color32(233,206,150,255);
            button.colors = colors;
        }

        public void Bind(BuildingDefinition definition,Action choose,bool showPrice = true)
        {
            Definition = definition;
            if (!bound) { defaultColors = button.colors; bound = true; }
            string cost = definition.constructionPrice.ToString("N0");
            label.text = price || !showPrice ? definition.displayName : definition.displayName + "  ·  " + cost;
            if (price)
            {
                price.gameObject.SetActive(showPrice);
                price.text = cost;
            }
            icon.sprite = definition.icon ? definition.icon : fallbackIcon;
            if (fallbackIcon) icon.color = definition.icon ? Color.white : fallbackInk;
            icon.enabled = icon.sprite;
            button.onClick.RemoveAllListeners();
            if (choose != null) button.onClick.AddListener(()=>choose());
        }
    }
}
