using System.Collections.Generic;
using PearlTide.Model.Buildings;
using UnityEngine.InputSystem;
using UnityEngine;
using UnityEngine.UI;

namespace PearlTide.Presentation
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
        Button more, shape, deleteOutlineNode, curtainState;
        bool expandedActions, shaping;
        OutlinePresetPalette presets;
        bool ShowPresets=>OutlineEditorOpen && !expandedActions && !finishesOpen &&
            owner.Session?.Document.Find(owner.SelectedId)?.HasPart<FurniturePathPart>()==false;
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
            if(ShowPresets)width=Mathf.Max(width,OutlinePresetPalette.Width+32);
            var rect = (RectTransform)transform;
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            IslandBuildingEditor.TopLeft(more, width - 55, 55, 42, 34);
            if (expandedActions) IslandBuildingEditor.TopLeft(delete, 290, 103, 94, 34);
            else IslandBuildingEditor.TopLeft(delete, width - 105, 55, 42, 34);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                (expandedActions ? 151 : 99) + (ShowPresets?OutlinePresetPalette.Height+8:0) + FinishPanelHeight() + (details.gameObject.activeSelf ? details.rect.height : 0));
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
            if(ShowPresets)presets.Show(owner.ItemOutlineTool,owner.Session.StateId);
            else presets.Hide();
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
                presets=new OutlinePresetPalette(transform,detailsToggle,16,98,i=>owner.ItemOutlineTool?.Preset(i));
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
            summary.text = definition ? owner.FreeConstruction ? "创造模式" : GameText.Format("BuildingPropertiesUI.ShowActions", definition.constructionPrice) : group ? GameText.Get("BuildingPropertiesUI.ShowActions.2") : "";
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
        Button finishEntry, resetPaint, finishTemplate;
        RectTransform finishPage;
        HouseColorPicker finishWheel;
        ItemFinishView finishView;
        readonly List<Button> finishTabs=new(), finishCards=new();
        readonly List<Image> finishSamples = new();
        bool finishesOpen;
        int finishSlotIndex, finishHeight;

        void BindFinishPanel()
        {
            finishEntry=IslandBuildingEditor.PaperButton(detailsToggle,transform,GameText.Get("ui.finish"),()=>
            {
                finishesOpen=!finishesOpen;
                SetDetails(false);
                PresentActions();
            });
            var brush=BuildActionIcon.Stamp(finishEntry.transform,"Brush",Vector2.one*.5f,Vector2.zero,28);
            brush.sprite=Resources.Load<Sprite>("PearlTide/HouseFinishSamples/brush");
            finishEntry.gameObject.AddComponent<IconButtonCaption>().Bind(brush,finishEntry.GetComponentInChildren<Text>(true));
            finishPage=new GameObject("物品材质",typeof(RectTransform)).GetComponent<RectTransform>();
            finishPage.SetParent(transform,false);
            finishTemplate=IslandBuildingEditor.PaperButton(detailsToggle,finishPage,GameText.Get("HouseEditorUI.Materials.PresentSample"),null);
            finishTemplate.gameObject.SetActive(false);
            finishWheel=new GameObject("色盘",typeof(RectTransform),typeof(CanvasRenderer),typeof(HouseColorPicker)).GetComponent<HouseColorPicker>();
            finishWheel.transform.SetParent(finishPage,false);
            resetPaint=IslandBuildingEditor.PaperButton(finishTemplate,finishPage,GameText.Get("BuildingPropertiesUI.Finishes.BindFinishPanel"),()=>ChangeFinish(null,true));
            finishPage.gameObject.SetActive(false);
        }

        int FinishPanelHeight()=>finishesOpen && finishView ? finishHeight : 0;

        void PresentFinishEntry(int xPosition)
        {
            var selectedObject=owner.SelectedObject;
            finishView=selectedObject && owner.Session.Document.Find(owner.SelectedId) is ItemNode
                ? selectedObject.GetComponentInChildren<ItemFinishView>(true) : null;
            if(finishView && finishView.GetComponentInParent<NodeView>()?.transform!=selectedObject)finishView=null;
            if(!finishView)finishesOpen=false;
            finishEntry.gameObject.SetActive(finishView);
            IslandBuildingEditor.TopLeft(finishEntry,xPosition,55,42,34);
            finishPage.gameObject.SetActive(finishesOpen);
            if(!finishesOpen || owner.Session.Document.Find(owner.SelectedId) is not ItemNode item)return;
            var slots=finishView.Slots;
            finishSlotIndex=Mathf.Clamp(finishSlotIndex,0,slots.Length-1);
            for(int i=0;i<slots.Length;i++)
            {
                int index=i;
                var tab=GetFinishButton(finishTabs,i);
                StyleFinishButton(tab,slots[i].label,i==finishSlotIndex);
                float step=350f/slots.Length;
                IslandBuildingEditor.TopLeft(tab,i*step,0,Mathf.Min(90,step-4),28);
                tab.onClick.AddListener(()=>{finishSlotIndex=index;PresentActions();});
            }
            for(int i=slots.Length;i<finishTabs.Count;i++)finishTabs[i].gameObject.SetActive(false);
            string slot=slots[finishSlotIndex].id;
            item.surfaceMaterials.TryGetValue(slot,out var selected);
            var options=finishView.Options;
            for(int i=0;i<=options.Length;i++)
            {
                var option=i==0 ? null : options[i-1];
                var card=GetFinishButton(finishCards,i);
                StyleFinishButton(card,option?.displayName ?? GameText.Get("BuildingPropertiesUI.Finishes.PresentFinishEntry"),option?.id==selected);
                if (i == finishSamples.Count)
                    finishSamples.Add(BuildActionIcon.Stamp(card.transform,GameText.Get("HouseEditorUI.Materials.PresentSample"),new Vector2(0,.5f),new Vector2(13,0),17));
                var image = finishSamples[i];
                image.sprite=Resources.Load<Sprite>("PearlTide/HouseFinishSamples/"+(option?.id ?? "pigment"));
                image.color=image.sprite ? Color.white : option?.DefaultColor ?? Color.white;
                card.GetComponentInChildren<Text>(true).rectTransform.offsetMin=new Vector2(24,0);
                IslandBuildingEditor.TopLeft(card,(i%3)*116,35+(i/3)*32,110,28);
                card.onClick.AddListener(()=>ChangeFinish(option?.id,false));
            }
            for(int i=options.Length+1;i<finishCards.Count;i++)finishCards[i].gameObject.SetActive(false);
            float top=38+((options.Length+3)/3)*32;
            IslandBuildingEditor.TopLeft(finishWheel,0,top,338,124);
            IslandBuildingEditor.TopLeft(resetPaint,242,top+88,96,27);
            string id=item.id;
            var view=finishView;
            finishWheel.Present(id+"/"+slot+"/"+selected,view.Swatch(item,slot),color=>
            {
                if(!view || owner.Session?.Document.Find(id) is not ItemNode live)return;
                if(!color.HasValue){view.ApplyItem(live);return;}
                var preview=(ItemNode)live.Copy();
                preview.surfaceColors[slot]=ColorUtility.ToHtmlStringRGB(color.Value);
                view.ApplyItem(preview);
            },color=>
            {
                if(owner.SelectedId==id && color.HasValue)ChangeFinish(ColorUtility.ToHtmlStringRGB(color.Value),true);
            });
            finishHeight=(int)top+130;
            IslandBuildingEditor.TopLeft(finishPage,14,expandedActions ? 149 : 97,350,finishHeight);
        }
        Button GetFinishButton(List<Button> buttons,int i)
        {
            if(i==buttons.Count)buttons.Add(IslandBuildingEditor.PaperButton(finishTemplate,finishPage,"",null));
            var button=buttons[i];
            button.onClick.RemoveAllListeners();
            button.gameObject.SetActive(true);
            return button;
        }
        static void StyleFinishButton(Button button,string caption,bool selected)
        {
            IslandBuildingEditor.Caption(button,caption);
            button.image.color=selected ? new Color32(43,90,84,255) : new Color32(240,231,210,255);
            var label=button.GetComponentInChildren<Text>(true);
            label.color=selected ? Color.white : new Color32(45,56,51,255);
            label.fontSize=15;
        }
        void ChangeFinish(string value,bool paint)
        {
            if(!finishView || owner.Session.Document.Find(owner.SelectedId) is not ItemNode item)return;
            string slot=finishView.Slots[finishSlotIndex].id;
            if((paint ? item.surfaceColors : item.surfaceMaterials).GetValueOrDefault(slot)==value &&
                (paint || !item.surfaceColors.ContainsKey(slot)))return;
            owner.Session.Execute(paint ? GameText.Get("BuildingPropertiesUI.Finishes.ChangeFinish") : GameText.Get("BuildingPropertiesUI.Finishes.ChangeFinish.2"),doc=>
            {
                var node=(ItemNode)doc.Require(item.id);
                var map=paint ? node.surfaceColors : node.surfaceMaterials;
                if(value==null)map.Remove(slot);else map[slot]=value;
                if(!paint)node.surfaceColors.Remove(slot);
            });
            PresentActions();
        }
    }
}
