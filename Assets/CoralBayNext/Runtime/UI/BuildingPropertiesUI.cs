using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class BuildingPropertiesUI : MonoBehaviour
    {
        public InputField x,y,z,yaw,scale,nameField;
        public Text selection;
        public Image selectionIcon;
        public Button duplicate,delete;
        [SerializeField] Button detailsToggle;
        [SerializeField] RectTransform details;
        [SerializeField] Button catalogAction, hierarchyAction, repeatAction;
        [SerializeField] Text summary;
        public bool HasActionDock => catalogAction;
        [SerializeField] float collapsedHeight = 106;
        string showingId;
        bool showingPool;
        public bool PoolDetailsOpen => showingPool && details && details.gameObject.activeSelf;

        public void Bind(IslandBuildingEditor editor)
        {
            duplicate.onClick.AddListener(editor.DuplicateSelection);
            delete.onClick.AddListener(editor.DeleteSelection);
            foreach (var field in new[]{nameField,x,y,z,yaw,scale})
                FieldCommit.Bind(field, () => editor.propertiesPanel == gameObject ? editor.SelectedId : null,
                    text => editor.CommitProperty(field,text));
            if (HasActionDock)
            {
                catalogAction.onClick.AddListener(editor.replaceToggle.onClick.Invoke);
                hierarchyAction.onClick.AddListener(editor.hierarchyToggle.onClick.Invoke);
                repeatAction.onClick.AddListener(editor.PlaceSelectedAgain);
            }
            if (detailsToggle) detailsToggle.onClick.AddListener(() =>
            {
                SetDetails(!details.gameObject.activeSelf);
                if (showingPool) editor.RefreshPoolEditMode();
            });
        }

        public void ShowActions(bool catalog, bool add, bool repeat, BuildingDefinition definition, bool group)
        {
            if (!HasActionDock) return;
            catalogAction.interactable = catalog;
            catalogAction.GetComponentInChildren<Text>().text = add ? "添加" : "替换";
            repeatAction.interactable = repeat;
            summary.text = definition ? $"建造价  {definition.constructionPrice:N0}" : group ? "物品组" : "";
        }

        void SetDetails(bool expanded)
        {
            details.gameObject.SetActive(expanded);
            ((RectTransform)transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                collapsedHeight + (expanded ? details.rect.height : 0));
            detailsToggle.GetComponentInChildren<Text>().text = showingPool ? (expanded ? "完成详细编辑" : "详细编辑") : (expanded ? "收起参数" : "精确编辑");
        }

        public void Present(IslandBuildingEditor editor)
        {
            bool pool = editor.Session?.Document.Find(editor.SelectedId) is CoralBayNext.Model.Buildings.ItemNode { itemId: "private-pool" };
            if (details && (showingId != editor.SelectedId || showingPool != pool))
            {
                showingPool = pool;
                SetDetails(false);
            }
            showingId = editor.SelectedId;
            editor.propertiesPanel=gameObject;
            editor.x=x;editor.y=y;editor.z=z;editor.yaw=yaw;editor.scale=scale;
            editor.nameField=nameField;editor.selection=selection;editor.selectionIcon=selectionIcon;
            editor.duplicate=duplicate;editor.delete=delete;
        }
    }
}
