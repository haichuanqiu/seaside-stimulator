using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class BuildToolBarView : MonoBehaviour
    {
        [SerializeField] Text hint;
        [SerializeField] Color activeColor = new Color32(27, 114, 108, 255);
        Button active;
        Color original;
        string instructions;
        BuildToolCaption hovered;

        public void Present(Button tool, string line)
        {
            if (active != tool)
            {
                if (active) active.targetGraphic.color = original;
                active = tool;
                if (active)
                {
                    original = active.targetGraphic.color;
                    active.targetGraphic.color = activeColor;
                }
            }
            instructions = line;
            RefreshHint();
        }

        public void Hover(BuildToolCaption caption)
        {
            hovered = caption;
            RefreshHint();
        }

        public void Leave(BuildToolCaption caption)
        {
            if (hovered == caption) Hover(null);
        }

        void RefreshHint() => hint.text = hovered ? hovered.Caption : instructions;
    }
}
