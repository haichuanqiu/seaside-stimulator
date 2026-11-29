using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class HouseMaterialPalette : MonoBehaviour
    {
        public Button materialEntry, materialBack, materialCardTemplate;
        public InputField materialSearch;
        public ScrollRect materialScroll;
        public Text materialHeading, noMaterials;
        public RectTransform materialPage;
    }
}
