using UnityEngine;
using UnityEngine.EventSystems;
namespace CoralBayNext.Presentation
{
    public sealed class IslandTooltip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        [SerializeField] GameObject label;
        public void OnPointerEnter(PointerEventData e) => label.SetActive(true);
        public void OnPointerExit(PointerEventData e) => label.SetActive(false);
        public void OnPointerClick(PointerEventData e) => label.SetActive(false);
        void OnDisable() { if(label) label.SetActive(false); }
    }
}
