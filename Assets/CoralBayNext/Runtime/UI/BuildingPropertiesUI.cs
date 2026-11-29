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
        Button more, shape, resize;
        bool resizing;
        public bool ResizeHandles => !HasActionDock || resizing;
        bool expandedActions, shaping;
        public bool PoolDetailsOpen => showingPool && shaping;
        IslandBuildingEditor owner;
        CanvasGroup tagVisibility;
        Canvas canvas;

        void PresentActions()
        {
            if (!more) return;
            foreach (var action in new[]{ duplicate, delete, catalogAction, hierarchyAction, detailsToggle })
                action.gameObject.SetActive(expandedActions);
            shape.gameObject.SetActive(showingPool);
            resize.gameObject.SetActive(!showingPool && (expandedActions || resizing));
            IslandBuildingEditor.Caption(resize,resizing ? "完成缩放" : "调整大小");
            IslandBuildingEditor.Caption(shape, shaping ? "完成池形" : "改池形");
            IslandBuildingEditor.Caption(more, expandedActions ? "收起" : "更多");
            var rect = (RectTransform)transform;
            float width = expandedActions ? 400 : showingPool || resizing ? 304 : 256;
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width);
            IslandBuildingEditor.TopLeft(more,width-86,55,72,33);
            if (expandedActions) rect.anchoredPosition = new Vector2(-28,-148);
            ((RectTransform)transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                (expandedActions ? 151 : 99) + (details.gameObject.activeSelf ? details.rect.height : 0));
        }

        internal bool CloseLayer(IslandBuildingEditor editor)
        {
            if (!gameObject.activeInHierarchy) return false;
            if (shaping) { shaping = false; editor.RefreshPoolEditMode(); }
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
            bool hide = owner.HasActivePreview || UnityEngine.InputSystem.Mouse.current?.rightButton.isPressed == true;
            tagVisibility.alpha = Mathf.MoveTowards(tagVisibility.alpha,hide ? 0 : 1,Time.unscaledDeltaTime * 12);
            tagVisibility.blocksRaycasts = !hide;
            if (expandedActions || !owner.SelectedObject || !owner.sceneCamera) return;
            var rect = (RectTransform)transform;
            var parent = (RectTransform)rect.parent;
            var screen = owner.sceneCamera.WorldToScreenPoint(owner.SelectedObject.position);
            if (screen.z <= 0 || !owner.sceneCamera.pixelRect.Contains(screen))
            { rect.anchoredPosition = new Vector2(-28,-148); return; }
            if (!canvas) canvas = GetComponentInParent<Canvas>();
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen,
                canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, out var local);
            var area = parent.rect;
            rect.anchoredPosition = new Vector2(
                Mathf.Clamp(local.x + rect.rect.width * .5f, area.xMin + rect.rect.width + 12, area.xMax - 12) - area.xMax,
                Mathf.Clamp(local.y - 44, area.yMin + rect.rect.height + 110, area.yMax - 140) - area.yMax);
        }

        public void Bind(IslandBuildingEditor editor)
        {
            owner = editor;
            tagVisibility = GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>();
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
                    editor.RefreshPoolEditMode();
                    PresentActions();
                });
                resize = IslandBuildingEditor.PaperButton(detailsToggle,transform,"调整大小",() =>
                { resizing = !resizing; expandedActions = false; SetDetails(false); editor.RefreshSelection(); });
                IslandBuildingEditor.TopLeft(resize,110,55,110,33);
                IslandBuildingEditor.TopLeft(more,288,55,96,33);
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
            bool pool = editor.Session?.Document.Find(editor.SelectedId) is CoralBayNext.Model.Buildings.ItemNode { itemId: "private-pool" };
            if (details && (showingId != editor.SelectedId || showingPool != pool))
            {
                expandedActions = shaping = resizing = false;
                showingPool = pool;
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
