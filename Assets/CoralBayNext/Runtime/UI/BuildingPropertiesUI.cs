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
        bool hasOutline;
        Button more, shape, resize, deleteOutlineNode;
        bool resizing;
        public bool ResizeHandles => !HasActionDock || resizing;
        bool expandedActions, shaping;
        public bool OutlineEditorOpen => hasOutline && shaping;
        IslandBuildingEditor owner;
        CanvasGroup tagVisibility;

        void PresentActions()
        {
            if (!more) return;
            foreach (var action in new[]{ duplicate, delete, catalogAction, hierarchyAction, detailsToggle })
                action.gameObject.SetActive(expandedActions);
            shape.gameObject.SetActive(hasOutline);
            deleteOutlineNode.gameObject.SetActive(hasOutline && shaping);
            resize.gameObject.SetActive(!hasOutline && (expandedActions || resizing));
            IslandBuildingEditor.Caption(resize,resizing ? "完成缩放" : "调整大小");
            IslandBuildingEditor.Caption(shape, shaping ? "完成轮廓" : "改轮廓");
            IslandBuildingEditor.Caption(more, expandedActions ? "收起" : "更多");
            var rect = (RectTransform)transform;
            float width = expandedActions || shaping ? 400 : hasOutline || resizing ? 304 : 256;
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width);
            IslandBuildingEditor.TopLeft(more,width-86,55,72,33);
            ((RectTransform)transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                (expandedActions ? 151 : 99) + (details.gameObject.activeSelf ? details.rect.height : 0));
        }

        internal bool CloseLayer(IslandBuildingEditor editor)
        {
            if (!gameObject.activeInHierarchy) return false;
            if (shaping) { shaping = false; editor.RefreshOutlineEditMode(); }
            else if (resizing) { resizing=false; editor.RefreshSelection(); }
            else if (details && details.gameObject.activeSelf) SetDetails(false);
            else if (expandedActions) expandedActions = false;
            else return false;
            PresentActions();
            return true;
        }

        void LateUpdate()
        {
            if (!owner || !more) return;
            if (deleteOutlineNode && shaping) deleteOutlineNode.interactable = owner.ItemOutlineTool?.CanDeleteSelection == true;
            if (!tagVisibility && !TryGetComponent(out tagVisibility))
                tagVisibility = gameObject.AddComponent<CanvasGroup>();
            bool hide = owner.HasActivePreview || UnityEngine.InputSystem.Mouse.current?.rightButton.isPressed == true;
            tagVisibility.alpha = Mathf.MoveTowards(tagVisibility.alpha,hide ? 0 : 1,Time.unscaledDeltaTime * 12);
            tagVisibility.blocksRaycasts = !hide;
        }

        public void Bind(IslandBuildingEditor editor)
        {
            owner = editor;
            editor.RegisterRightPanel(gameObject,BuildingPanelRow.Inspector);
            duplicate.onClick.AddListener(editor.DuplicateSelection);
            delete.onClick.AddListener(editor.DeleteSelection);
            foreach (var field in new[]{nameField,x,y,z,yaw,scale})
                FieldCommit.Bind(field, () => editor.propertiesPanel == gameObject ? editor.SelectedId : null,
                    text => editor.CommitProperty(field,text));
            if (HasActionDock)
            {
                more = IslandBuildingEditor.PaperButton(detailsToggle,transform,"更多",() =>
                {
                    expandedActions = !expandedActions;
                    if (!expandedActions) SetDetails(false);
                    PresentActions();
                });
                shape = IslandBuildingEditor.PaperButton(detailsToggle,transform,"改池形",() =>
                {
                    shaping = !shaping;
                    editor.RefreshOutlineEditMode();
                    PresentActions();
                });
                resize = IslandBuildingEditor.PaperButton(detailsToggle,transform,"调整大小",() =>
                { resizing = !resizing; expandedActions = false; SetDetails(false); editor.RefreshSelection(); });
                IslandBuildingEditor.TopLeft(resize,110,55,110,33);
                IslandBuildingEditor.TopLeft(more,288,55,96,33);
                deleteOutlineNode = IslandBuildingEditor.PaperButton(detailsToggle,transform,"删除节点",() => editor.ItemOutlineTool?.DeleteSelected());
                IslandBuildingEditor.TopLeft(deleteOutlineNode,212,55,94,33);
                IslandBuildingEditor.TopLeft(shape,110,55,96,33);
                IslandBuildingEditor.TopLeft(repeatAction,14,55,90,33);
                IslandBuildingEditor.TopLeft(detailsToggle,288,12,96,33);
                IslandBuildingEditor.TopLeft(catalogAction,14,103,86,34);
                IslandBuildingEditor.TopLeft(duplicate,108,103,82,34);
                IslandBuildingEditor.TopLeft(hierarchyAction,198,103,84,34);
                IslandBuildingEditor.TopLeft(delete,290,103,94,34);
                details.anchoredPosition = new Vector2(0,-149);
                catalogAction.onClick.AddListener(editor.replaceToggle.onClick.Invoke);
                hierarchyAction.onClick.AddListener(editor.hierarchyToggle.onClick.Invoke);
                repeatAction.onClick.AddListener(editor.PlaceSelectedAgain);
            }
            if (detailsToggle) detailsToggle.onClick.AddListener(() =>
            {
                SetDetails(!details.gameObject.activeSelf);
                PresentActions();
            });
        }

        public void ShowActions(bool catalog, bool add, bool repeat, BuildingDefinition definition, bool group)
        {
            if (!HasActionDock) return;
            catalogAction.interactable = catalog;
            catalogAction.GetComponentInChildren<Text>().text = add ? "添加" : "替换";
            repeatAction.gameObject.SetActive(repeat);
            PresentActions();
            summary.text = definition ? $"建造价  {definition.constructionPrice:N0}" : group ? "物品组" : "";
        }

        void SetDetails(bool expanded)
        {
            details.gameObject.SetActive(expanded);
            ((RectTransform)transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                collapsedHeight + (expanded ? details.rect.height : 0));
            IslandBuildingEditor.Caption(detailsToggle, expanded ? "收起数值" : "精确调整");
        }

        public void Present(IslandBuildingEditor editor)
        {
            bool pool = editor.Session?.Document.Find(editor.SelectedId) is CoralBayNext.Model.Buildings.ItemNode { HasEditableOutline: true };
            if (details && (showingId != editor.SelectedId || hasOutline != pool))
            {
                expandedActions = shaping = resizing = false;
                hasOutline = pool;
                SetDetails(false);
            }
            showingId = editor.SelectedId;
            if (more) PresentActions();
            editor.propertiesPanel=gameObject;
            editor.x=x;editor.y=y;editor.z=z;editor.yaw=yaw;editor.scale=scale;
            editor.nameField=nameField;editor.selection=selection;editor.selectionIcon=selectionIcon;
            editor.duplicate=duplicate;editor.delete=delete;
        }
    }
}
