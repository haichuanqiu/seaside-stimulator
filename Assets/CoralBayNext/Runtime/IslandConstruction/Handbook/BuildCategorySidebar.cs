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
            public Image icon;
        }

        [Serializable]
        public sealed class ShortcutRule
        {
            public string tag;
            public string[] openCategories;
        }

        [SerializeField] HandbookShortcut shortcutPrefab;
        internal HandbookShortcut AddShortcut(Transform parent, int index, Action<string> open)
        {
            var shortcut = Instantiate(shortcutPrefab,parent,false);
            shortcut.Bind(index,open);
            return shortcut;
        }

        [SerializeField] Category[] categories;
        [SerializeField] ShortcutRule[] shortcutRules;
        readonly Dictionary<string,Sprite> icons = new();
        readonly Dictionary<Button, ColorBlock> defaultColors = new Dictionary<Button, ColorBlock>();

        public void Bind(Action<string> select)
        {
            foreach (var category in categories)
            {
                icons[category.tag] = category.icon.sprite;
                defaultColors.Add(category.button, category.button.colors);
                category.button.onClick.AddListener(() => select(category.tag));
            }
        }

        public string FirstAvailable(ISet<string> available, string preferred)
        {
            return available.Contains(preferred) ? preferred :
                categories.FirstOrDefault(category => available.Contains(category.tag))?.tag;
        }

        public IEnumerable<string> Shortcuts(IEnumerable<string> tags, ISet<string> available)
        {
            var rules = shortcutRules ?? Array.Empty<ShortcutRule>();
            return tags.Distinct().SelectMany(tag => rules.Where(rule => rule.tag == tag)
                .SelectMany(rule => rule.openCategories ?? Array.Empty<string>()))
                .Where(category => available.Contains(category) && icons.ContainsKey(category)).Distinct();
        }

        public Sprite Icon(string tag) => icons[tag];

        public string Caption(string tag)
        {
            var button = categories.FirstOrDefault(category => category.tag == tag)?.button;
            var label = button ? button.GetComponentInChildren<GameLabel>(true) : null;
            return GameText.Get(label ? label.Key : "IslandBuildingEditor.Handbook.BindHandbook.3");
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
