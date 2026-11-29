using UnityEngine;
using UnityEngine.EventSystems;

namespace CoralBayNext.Presentation
{
    public sealed class BuildToolCaption : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] string caption;
        public string Caption => caption;
        public void SetCaption(string value) => caption=value;
        BuildToolBarView bar;
        void Awake() => bar = GetComponentInParent<BuildToolBarView>();
        public void OnPointerEnter(PointerEventData eventData) => bar.Hover(this);
        public void OnPointerExit(PointerEventData eventData) => bar.Leave(this);
        void OnDisable() { if (bar) bar.Leave(this); }
    }
}
