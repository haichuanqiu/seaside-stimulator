using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class BuildToolBarView : MonoBehaviour
    {
        [SerializeField] Text hint;
        [SerializeField] Image buildingIcon, furnitureIcon;
        internal Image BuildingIcon => buildingIcon;
        internal Image FurnitureIcon => furnitureIcon;
        [SerializeField] Color activeColor = new Color32(27, 114, 108, 255);
        Button active;
        Color original;
        string instructions;
        BuildToolCaption hovered;



        public void Hover(BuildToolCaption caption)
        {
            hovered = caption;
            RefreshHint();
        }

        public void Leave(BuildToolCaption caption)
        {
            if (hovered == caption) Hover(null);
        }

        private void RefreshHint()
        {
            bool flag = optional && (bool)help && !hovered;
            string text = (hovered ? hovered.Caption : ((flag && !expanded) ? string.Empty : instructions));
            RectTransform rectTransform = (RectTransform)hint.transform.parent;
            rectTransform.gameObject.SetActive(flag || !string.IsNullOrEmpty(text));
            if ((bool)help)
            {
                help.gameObject.SetActive(flag);
                if (fullWidth > 0f)
                {
                    rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, (flag && !expanded) ? 30f : fullWidth);
                }
            }
            hint.text = text;
        }
        [SerializeField]
        private Button help;

        private bool optional;

        private bool expanded;

        private float fullWidth;

        private void Awake()
        {
            fullWidth = ((RectTransform)hint.transform.parent).rect.width;
            if ((bool)help)
            {
                help.onClick.AddListener(delegate
                {
                    expanded = !expanded;
                    RefreshHint();
                });
            }
        }

        public void Present(Button tool, string line, bool optional = false)
        {
            if (active != tool)
            {
                if ((bool)active)
                {
                    active.targetGraphic.color = original;
                }
                active = tool;
                if ((bool)active)
                {
                    original = active.targetGraphic.color;
                    active.targetGraphic.color = activeColor;
                }
            }
            instructions = line;
            this.optional = optional;
            RefreshHint();
        }
    }
}
