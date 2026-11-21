using System;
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

        public void Bind(Action<string> select)
        {
            foreach (var category in categories)
                category.button.onClick.AddListener(() => select(category.tag));
        }
    }
}
