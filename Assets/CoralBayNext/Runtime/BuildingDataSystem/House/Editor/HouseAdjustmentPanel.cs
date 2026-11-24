using System;
using System.Collections.Generic;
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

        readonly List<Button> materialRows = new List<Button>();

        public void SetRoofMaterials(RoofMaterialOption[] options, string selected, Action<string> change)
        {
            foreach (var row in materialRows)
            {
                row.gameObject.SetActive(false);
                Destroy(row.gameObject);
            }
            materialRows.Clear();
            if (!roofMaterialOption) return;

            var container = roofMaterialOption.transform.parent;
            container.gameObject.SetActive(options != null && options.Length > 0);
            if (options == null) return;
            foreach (var option in options)
            {
                if (option == null || string.IsNullOrEmpty(option.id)) continue;
                var row = Instantiate(roofMaterialOption, container, false);
                var id = option.id;
                row.name = id;
                row.GetComponentInChildren<Text>(true).text = option.displayName + (id == selected ? " ✓" : "");
                row.onClick.AddListener(() => change(id));
                row.gameObject.SetActive(true);
                materialRows.Add(row);
            }
        }

        public virtual void Bind(HouseEditorUI editor)
        {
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
            if (deleteBlock) deleteBlock.onClick.AddListener(editor.DeleteSelectedBlock);
        }

    }
}
