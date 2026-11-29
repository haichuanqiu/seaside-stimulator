using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public class HouseAdjustmentPanel : MonoBehaviour
    {
        public InputField[] fields;
        public Text[] labels;
        public Button deleteBlock;
        public Button roofMaterialOption;

        public virtual void Bind(HouseEditorUI editor)
        {
            if(roofMaterialOption)roofMaterialOption.transform.parent.gameObject.SetActive(false);
            foreach (var field in fields)
            {
                bool changed = false;
                field.onValueChanged.AddListener(_ => changed = true);
                field.onEndEdit.AddListener(_ =>
                {
                    bool commit = changed && !field.wasCanceled && isActiveAndEnabled;
                    changed = false;
                    if (commit) editor.CommitAdjustment(this);
                });
            }
            if (deleteBlock) deleteBlock.gameObject.SetActive(false);
        }

    }
}
