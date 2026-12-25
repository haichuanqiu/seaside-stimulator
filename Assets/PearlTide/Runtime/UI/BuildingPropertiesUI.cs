using PearlTide.Model.Buildings;
using UnityEngine.InputSystem;
using UnityEngine;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    public sealed partial class BuildingPropertiesUI : MonoBehaviour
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
        Button more, shape, deleteOutlineNode, curtainState;
        bool expandedActions, shaping;
        internal bool CanReshape => hasOutline;
        internal bool HasPigment => finishView;
        internal void OpenObjectDetails()
        {
            if(!HasActionDock || !details || !more)return;
            expandedActions=true;
            finishesOpen=false;
            SetDetails(true);
            PresentActions();
        }
        internal void ShapeNow(){if(!shaping)shape.onClick.Invoke();}
        internal void PaintNow(){if(!finishesOpen)finishEntry.onClick.Invoke();}
        internal void ToggleShade()=>curtainState.onClick.Invoke();
        public bool OutlineEditorOpen => hasOutline && shaping;
        IslandBuildingEditor owner;
        CanvasGroup tagVisibility;

        void PresentActions()
        {
            if (!more) return;
            foreach (var action in new[] { duplicate, catalogAction, hierarchyAction, detailsToggle })
                action.gameObject.SetActive(expandedActions);
            delete.gameObject.SetActive(true);
            shape.gameObject.SetActive(hasOutline);
            deleteOutlineNode.gameObject.SetActive(hasOutline && shaping);
            var window = owner.Session?.Document.Find(owner.SelectedId) as ItemNode;
            bool hasCurtains = window?.Has<CurtainPart>() == true;
            curtainState.gameObject.SetActive(hasCurtains);
            if (hasCurtains) IslandBuildingEditor.Caption(curtainState, window.RequirePart<CurtainPart>().open ? GameText.Get("BuildingPropertiesUI.PresentActions") : GameText.Get("BuildingPropertiesUI.PresentActions.2"));
            IslandBuildingEditor.Caption(shape, window?.Has<FurniturePathPart>()==true ? GameText.Get(shaping?"Furniture.done":"Furniture.path") : shaping ? GameText.Get("HouseEditorUI.BuildBuildingMode.8") : GameText.Get("HouseEditorUI.BuildBuildingMode.9"));
            IslandBuildingEditor.Caption(more, expandedActions ? GameText.Get("IslandBuildingEditor.Handbook.SetBuildOptions") : GameText.Get("BuildingPropertiesUI.PresentActions.3"));
            int brushX = hasCurtains ? 168 : hasOutline ? (shaping ? 160 : 112) : 64;
            PresentFinishEntry(brushX);
            var width = expandedActions ? 400f : finishesOpen ? 378f : finishView ? brushX+162f : shaping ? 268f : hasCurtains ? 274f : 220f;
            var rect = (RectTransform)transform;
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            IslandBuildingEditor.TopLeft(more, width - 55, 55, 42, 34);
            if (expandedActions) IslandBuildingEditor.TopLeft(delete, 290, 103, 94, 34);
            else IslandBuildingEditor.TopLeft(delete, width - 105, 55, 42, 34);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                (expandedActions ? 151 : 99) + FinishPanelHeight() + (details.gameObject.activeSelf ? details.rect.height : 0));
        }

        internal bool CloseLayer(IslandBuildingEditor editor)
        {
            if (!gameObject.activeInHierarchy) return false;
            if (finishesOpen) finishesOpen=false;
            else if (shaping) { shaping = false; editor.RefreshOutlineEditMode(); }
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
            bool hide = owner.HasActivePreview || IslandPointer.current?.rightButton.isPressed == true;
            tagVisibility.alpha = Mathf.MoveTowards(tagVisibility.alpha,hide ? 0 : 1,Time.unscaledDeltaTime * 12);
            tagVisibility.blocksRaycasts = !hide;
        }

        public void Bind(IslandBuildingEditor editor)
        {
            owner = editor;
            editor.RegisterRightPanel(gameObject, BuildingPanelRow.Inspector);
            duplicate.onClick.AddListener(editor.DuplicateSelection);
            delete.onClick.AddListener(editor.DeleteSelection);
            if (nameField) nameField.interactable = false;
            InputField[] array = { x, y, z, yaw, scale };
            foreach (InputField field in array)
            {
                FieldCommit.Bind(field, () => (editor.propertiesPanel == gameObject) ? editor.SelectedId : null, delegate(string text)
                {
                    editor.CommitProperty(field, text);
                });
            }
            if (HasActionDock)
            {
                BindFinishPanel();
                more = IslandBuildingEditor.PaperButton(detailsToggle, transform, GameText.Get("BuildingPropertiesUI.PresentActions.3"), delegate
                {
                    expandedActions = !expandedActions;
                    if (!expandedActions)
                    {
                        SetDetails(expanded: false);
                    }
                    PresentActions();
                });
                shape = IslandBuildingEditor.PaperButton(detailsToggle, transform, GameText.Get("BuildingPropertiesUI.Bind"), delegate
                {
                    shaping = !shaping;
                    editor.RefreshOutlineEditMode();
                    PresentActions();
                });
                IslandBuildingEditor.TopLeft(more, 288f, 55f, 96f, 33f);
                deleteOutlineNode = IslandBuildingEditor.PaperButton(detailsToggle, transform, GameText.Get("HouseEditorUI.Bind.7"), delegate
                {
                    editor.ItemOutlineTool?.DeleteSelected();
                });
                IslandBuildingEditor.TopLeft(deleteOutlineNode, 112f, 55f, 42f, 34f);
                curtainState = IslandBuildingEditor.PaperButton(detailsToggle, transform, GameText.Get("BuildingPropertiesUI.PresentActions.2"), () =>
                {
                    var id = editor.SelectedId;
                    if (editor.Session.Document.Find(id)?.HasPart<CurtainPart>() != true) return;
                    editor.Session.Execute(GameText.Get("BuildingPropertiesUI.Bind.2"), document =>
                    {
                        var window = (ItemNode)document.Require(id);
                        window.RequirePart<CurtainPart>().open = !window.RequirePart<CurtainPart>().open;
                    });
                    PresentActions();
                });
                IslandBuildingEditor.TopLeft(curtainState, 64f, 55f, 98f, 34f);
                IslandBuildingEditor.TopLeft(shape, 64f, 55f, 42f, 34f);
                IslandBuildingEditor.TopLeft(repeatAction, 14f, 55f, 42f, 34f);
                IslandBuildingEditor.TopLeft(detailsToggle, 288f, 12f, 96f, 33f);
                IslandBuildingEditor.TopLeft(catalogAction, 14f, 103f, 86f, 34f);
                IslandBuildingEditor.TopLeft(duplicate, 108f, 103f, 82f, 34f);
                IslandBuildingEditor.TopLeft(hierarchyAction, 198f, 103f, 84f, 34f);
                IslandBuildingEditor.TopLeft(delete, 290f, 103f, 94f, 34f);
                details.anchoredPosition = new Vector2(0f, -149f);
                catalogAction.onClick.AddListener(editor.replaceToggle.onClick.Invoke);
                hierarchyAction.onClick.AddListener(editor.hierarchyToggle.onClick.Invoke);
                repeatAction.onClick.AddListener(editor.PlaceSelectedAgain);
            }
            BuildActionIcon.Bind(duplicate, BuildActionIcon.Action.Copy);
            BuildActionIcon.Bind(delete, BuildActionIcon.Action.Trash);
            BuildActionIcon.Bind(more, BuildActionIcon.Action.Tools);
            BuildActionIcon.Bind(shape, BuildActionIcon.Action.Edit);
            BuildActionIcon.Bind(deleteOutlineNode, BuildActionIcon.Action.Trash);
            BuildActionIcon.Bind(detailsToggle, BuildActionIcon.Action.Options);
            BuildActionIcon.Bind(repeatAction, BuildActionIcon.Action.Insert);
            BuildActionIcon.Bind(catalogAction, BuildActionIcon.Action.Replace);
            BuildActionIcon.Bind(hierarchyAction, BuildActionIcon.Action.Layers);
            if ((bool)detailsToggle)
            {
                detailsToggle.onClick.AddListener(delegate
                {
                    finishesOpen=false;
                    SetDetails(!details.gameObject.activeSelf);
                    PresentActions();
                });
            }
        }

        public void ShowActions(bool catalog, bool add, bool repeat, BuildingDefinition definition, bool group)
        {
            if (!HasActionDock) return;
            catalogAction.interactable = catalog;
            catalogAction.GetComponentInChildren<Text>().text = add ? GameText.Get("IslandBuildingEditor.Refresh") : GameText.Get("ui.replace");
            repeatAction.gameObject.SetActive(repeat);
            PresentActions();
            summary.text = definition ? GameText.Format("BuildingPropertiesUI.ShowActions", definition.constructionPrice) : group ? GameText.Get("BuildingPropertiesUI.ShowActions.2") : "";
        }

        void SetDetails(bool expanded)
        {
            details.gameObject.SetActive(expanded);
            ((RectTransform)transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                collapsedHeight + (expanded ? details.rect.height : 0));
            IslandBuildingEditor.Caption(detailsToggle, expanded ? GameText.Get("HouseEditorUI.BuildBuildingMode.2") : GameText.Get("HouseEditorUI.BuildBuildingMode.3"));
        }

        public void Present(IslandBuildingEditor editor)
        {
            bool pool = editor.Session?.Document.Find(editor.SelectedId)?.HasPart<OutlinePart>() == true;
            if (details && (showingId != editor.SelectedId || hasOutline != pool))
            {
                expandedActions = shaping = finishesOpen = false;
                finishSlotIndex=0;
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
