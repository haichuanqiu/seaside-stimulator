using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    // The same basic transform controls can be authored in ordinary or special UI prefabs.
    public sealed class BuildingPropertiesUI : MonoBehaviour
    {
        public InputField x,y,z,yaw,scale,nameField;
        public Text selection;
        public Image selectionIcon;
        public Button apply,duplicate,delete;

        public void Bind(IslandBuildingEditor editor)
        {
            apply.onClick.AddListener(editor.ApplySelection);
            duplicate.onClick.AddListener(editor.DuplicateSelection);
            delete.onClick.AddListener(editor.DeleteSelection);
        }

        public void Present(IslandBuildingEditor editor)
        {
            editor.propertiesPanel=gameObject;
            editor.x=x;editor.y=y;editor.z=z;editor.yaw=yaw;editor.scale=scale;
            editor.nameField=nameField;editor.selection=selection;editor.selectionIcon=selectionIcon;
            editor.apply=apply;editor.duplicate=duplicate;editor.delete=delete;
        }
    }
}
