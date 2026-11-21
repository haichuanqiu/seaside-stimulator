using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class BuildCategorySidebar : MonoBehaviour
    {
        [Serializable]
        public sealed class Category
        {
            public string tag;
            public Button button;
        }

        [SerializeField] Category[] categories;
        readonly Dictionary<Button, ColorBlock> defaultColors = new Dictionary<Button, ColorBlock>();

        public void Bind(Action<string> select)
        {
            foreach (var category in categories)
            {
                defaultColors.Add(category.button, category.button.colors);
                category.button.onClick.AddListener(() => select(category.tag));
            }
        }

        public string FirstAvailable(ISet<string> available, string preferred)
        {
            return available.Contains(preferred) ? preferred :
                categories.FirstOrDefault(category => available.Contains(category.tag))?.tag;
        }

        public void Present(ISet<string> available, string selected)
        {
            foreach (var category in categories)
            {
                var button = category.button;
                button.gameObject.SetActive(available == null || available.Contains(category.tag));
                var colors = defaultColors[button];
                if (category.tag == selected)
                {
                    colors.normalColor = colors.highlightedColor;
                    colors.selectedColor = colors.highlightedColor;
                }
                button.colors = colors;
            }
        }
    }
}
