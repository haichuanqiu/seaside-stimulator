using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class InspirationTile : MonoBehaviour
    {
        [SerializeField] Image illustration;
        [SerializeField] GameObject completedBadge;
        [SerializeField] Sprite defaultIllustration;
        public void Show(InspirationDefinition entry, bool completed)
        {
            illustration.sprite = entry.icon ? entry.icon : defaultIllustration;
            completedBadge.SetActive(completed);
        }
        public void Tint(Color color) => illustration.color = color;
    }
}
