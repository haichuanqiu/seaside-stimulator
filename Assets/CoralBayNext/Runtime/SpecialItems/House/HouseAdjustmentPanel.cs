using UnityEngine;
using UnityEngine.UI;
namespace CoralBayNext.Presentation
{
    // Override the hooks for a special item's extra editor controls.
    public class HouseAdjustmentPanel : MonoBehaviour
    {
        public InputField[] fields;
        public Text[] labels;
        public Button apply;
        public virtual void Bind(HouseEditorUI editor){apply.onClick.AddListener(editor.ApplySelectedAdjustment);}
        public virtual void Present(HouseEditorUI editor) { }
    }
}
