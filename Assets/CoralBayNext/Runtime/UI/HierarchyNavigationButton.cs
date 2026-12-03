using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    internal sealed class HierarchyNavigationButton
    {
        private static readonly Color activePaper = new Color32(26, 91, 90, 255);

        private static readonly Color activeInk = new Color32(249, 235, 205, 255);

        private readonly Button button;

        private readonly ColorBlock idle;

        private readonly ColorBlock active;

        private readonly Graphic[] foreground;

        private readonly Color[] originalInk;

        internal HierarchyNavigationButton(Button button)
        {
            this.button = button;
            idle = button.colors;
            ColorBlock colorBlock = idle;
            colorBlock.normalColor = (colorBlock.selectedColor = activePaper);
            colorBlock.highlightedColor = Color.Lerp(activePaper, Color.white, 0.09f);
            colorBlock.pressedColor = Color.Lerp(activePaper, Color.black, 0.15f);
            active = colorBlock;
            foreground = (from graphic in button.GetComponentsInChildren<Graphic>(true)
                where graphic != button.targetGraphic
                select graphic).ToArray();
            originalInk = foreground.Select((Graphic graphic) => graphic.color).ToArray();
        }

        internal void SetSelected(bool selected)
        {
            button.colors = (selected ? active : idle);
            for (int i = 0; i < foreground.Length; i++)
            {
                foreground[i].color = (selected ? activeInk : originalInk[i]);
            }
        }
    }
}
