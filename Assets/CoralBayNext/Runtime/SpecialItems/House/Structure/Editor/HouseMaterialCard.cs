using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class HouseMaterialCard : MonoBehaviour
    {
        public Image face;
        public Image sample;
        public IconButtonCaption hint;
        public Text label;

        public void SetSample(Sprite sprite, Vector2 size)
        {
            sample.sprite = sprite;
            sample.rectTransform.sizeDelta = size;
            hint.Bind(sample, label);
        }
    }
}
