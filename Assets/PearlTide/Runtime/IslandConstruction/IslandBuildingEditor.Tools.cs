using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using PearlTide.Model;
using UnityEngine.Events;
using UnityEngine.Rendering;
using System;
using System.Collections.Generic;
using System.Linq;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    public sealed partial class IslandBuildingEditor
    {
        [SerializeField] Button selectTool, buildingTool, boardwalkTool, furnitureTool, landscapeTool;
        [SerializeField] Button recentTool, placeSame;
        [SerializeField] InputField inventorySearch;
        Func<BuildingDefinition, bool> inventoryFilter;
        Action<BuildingDefinition> inventoryChoose;
        IEnumerable<BuildingDefinition> inventorySource;
        BuildCategorySidebar categorySidebar;
        string scopedInventoryId;
        string inventoryCategory;
        HashSet<string> scopedCategories;
        readonly List<string> recentItems = new List<string>();
        bool replacingFromCatalog;
        int savedState;
        int pendingReloadRevision = -1;
        float reloadConfirmationUntil;
        BuildToolBarView toolBar;
        bool recentCatalog, catalogAllowsDrop;
        enum PlacementDrag { None, CatalogCard, RailingStroke }
        PlacementDrag placementDrag;
        [SerializeField] Toggle repeatPlacement;
        [SerializeField] GameObject budgetTitle;
        [SerializeField] RectTransform islandClock;
        [SerializeField] Sprite windowIcon, outdoorFurnitureIcon;
        [SerializeField] Color optionOn = new Color32(243,195,105,255), optionOff = new Color32(44,69,68,255);
        readonly Dictionary<string,bool> repeatByItem = new();
        Sprite buildingsIcon, furnitureIcon;
        void PaintOption(Toggle toggle, string label)
        {
            toggle.targetGraphic.color = toggle.isOn ? optionOn : optionOff;
            var text = toggle.GetComponentInChildren<Text>(true);
            text.color = toggle.isOn ? new Color32(48,49,35,255) : Color.white;
            text.text = label + (toggle.isOn ? GameText.Get("IslandBuildingEditor.Tools.PaintOption") : GameText.Get("IslandBuildingEditor.Tools.PaintOption.2"));
        }
        HouseFloorNode ToolFloor()
        {
            var doc = Session?.Document;
            for (var n=doc?.Find(SelectedId); n!=null; n=doc.Find(n.parentId))
            {
                if (n is HouseFloorNode floor) return floor;
                if (n is HouseNode) return doc.Children(n.id).OfType<HouseFloorNode>()
                    .OrderBy(f=>f.index<0?int.MaxValue:f.index).FirstOrDefault();
            }
            return null;
        }
        bool IndoorTools => areaIndoors || ToolFloor() is HouseFloorNode f && f.index>=0;
        Text saveLabel;
        string saveCaption;
        bool HasUnsavedChanges => Session != null && Session.StateId != savedState;
        internal void ReportDetailReturn(string destination)
        {
            detailed=false;
            status.text=GameText.Get("IslandBuildingEditor.Tools.ReportDetailReturn")+destination+"。"+(HasUnsavedChanges ? GameText.Get("IslandBuildingEditor.Tools.ReportDetailReturn.2") : "");
        }

        void RequestReload()
        {
            if (HasUnsavedChanges &&
                (pendingReloadRevision != Session.Revision || Time.unscaledTime > reloadConfirmationUntil))
            {
                pendingReloadRevision = Session.Revision;
                reloadConfirmationUntil = Time.unscaledTime + 5f;
                status.text = GameText.Get("IslandBuildingEditor.Tools.RequestReload");
                return;
            }
            pendingReloadRevision = -1;
            Reload();
        }

        enum BuildInteraction { Select, Place, Object, Path, Structure }

        CurvePathBuildingHandler ActiveCurve =>
            HandlerFor(Session?.Document.Find(SelectedId)) is CurvePathBuildingHandler path && path.IsEditing ? path : null;

        BuildInteraction Interaction
        {
            get
            {
                if (ActiveCurve) return BuildInteraction.Path;
                if (GetComponent<HouseBuildingHandler>()?.IsEditing == true) return BuildInteraction.Structure;
                if (Editors.IsEditing) return BuildInteraction.Path;
                if (placing) return BuildInteraction.Place;
                return SelectedId == null ? BuildInteraction.Select : BuildInteraction.Object;
            }
        }

        void BindBuildTools()
        {
            if (selectTool) toolBar = selectTool.GetComponentInParent<BuildToolBarView>(true);
            buildingsIcon=toolBar.BuildingIcon.sprite;
            furnitureIcon=toolBar.FurnitureIcon.sprite;
            autoAlignment.onValueChanged.AddListener(_=>PaintOption(autoAlignment,GameText.Get("ui.align")));
            PaintOption(autoAlignment,GameText.Get("ui.align"));
            if (repeatPlacement) repeatPlacement.onValueChanged.AddListener(on=>{
                if(placing) repeatByItem[placingId]=on;
                PaintOption(repeatPlacement,GameText.Get("IslandBuildingEditor.BeginPlacement"));
            });
            saveLabel = save.GetComponentInChildren<Text>();
            if (saveLabel) saveCaption = saveLabel.text;
            if (selectTool) selectTool.onClick.AddListener(() => ReturnToSelection());
            if (buildingTool) buildingTool.onClick.AddListener(() => OpenToolCatalog(IndoorTools?"doors-windows-and-stairs":"buildings-and-platforms"));
            if (boardwalkTool) boardwalkTool.onClick.AddListener(() => OpenToolCatalog("docks-and-paths"));
            if (furnitureTool) furnitureTool.onClick.AddListener(() => OpenToolCatalog(IndoorTools?"indoor-furniture":"outdoor-furniture"));
            if (landscapeTool) landscapeTool.onClick.AddListener(() => OpenToolCatalog("lighting-and-plants"));
            if (recentTool) recentTool.onClick.AddListener(() => OpenPage(recent:true));
            if (placeSame) placeSame.onClick.AddListener(PlaceSelectedAgain);
            if (inventorySearch) inventorySearch.onValueChanged.AddListener(_ => { PopulateInventory(); if (inventoryPanel.activeSelf) Refresh(); });
        }

        bool HandleVisibleCategoryShortcut(Keyboard keyboard)
        {
            if (keyboard == null || keyboard.ctrlKey.isPressed || keyboard.altKey.isPressed ||
                keyboard.shiftKey.isPressed || keyboard.leftCommandKey.isPressed || keyboard.rightCommandKey.isPressed) return false;
            if (visibleCategories == null) return false;
            Button button = null;
            for (int i = 0; i < visibleCategories.Count && i < 10; i++)
            {
                var key = i == 9 ? Key.Digit0 : Key.Digit1 + i;
                if (!keyboard[key].wasPressedThisFrame) continue;
                button = visibleCategories[i].Button;
                break;
            }
            if (!button || !button.gameObject.activeInHierarchy || !button.IsInteractable() ||
                IslandPointer.current?.leftButton.isPressed == true || HasActivePreview ||
                HasFocusedInput()) return false;
            button.onClick.Invoke();
            return true;
        }

        static bool HasFocusedInput()
        {
            var events=EventSystem.current;
            var selected=events ? events.currentSelectedGameObject : null;
            return selected && selected.TryGetComponent<InputField>(out var field) && field.isFocused;
        }

        bool HandleCatalogShortcut(Keyboard keyboard)
        {
            if (visibleCategories?.Any(b => b && b.gameObject.activeInHierarchy) == true) return false;
            if (keyboard.ctrlKey.isPressed || keyboard.altKey.isPressed || keyboard.leftCommandKey.isPressed || keyboard.rightCommandKey.isPressed) return false;
            var button = keyboard.digit1Key.wasPressedThisFrame ? buildingTool :
                keyboard.digit2Key.wasPressedThisFrame ? boardwalkTool :
                keyboard.digit3Key.wasPressedThisFrame ? furnitureTool :
                keyboard.digit4Key.wasPressedThisFrame ? landscapeTool : null;
            if (!button || (button == boardwalkTool && IndoorTools) || !button.IsInteractable()) return false;
            button.onClick.Invoke();
            return true;
        }
        void OpenToolCatalog(string tag)
        {
            OpenPage(tag);
        }

        void ReturnToSelection(bool preservePausedPath = true)
        {
            if (Interaction == BuildInteraction.Structure) return;
            CancelDrag();
            ClearSelectionHandles();
            placing = false;
            CloseInventoryPanels();
            if (Interaction == BuildInteraction.Path)
            {
                if (preservePausedPath && ActiveCurve is CurvePathBuildingHandler walk)
                {
                    walk.PausePointEditing();
                    return;
                }
                foreach (var handler in InteractionHandlers(Session.Document.Find(SelectedId)))
                    if (handler.IsEditing) handler.CloseEditor();
            }
            SelectedId = null;
            Refresh();
        }

        void CloseInventoryPanels()
        {
            RememberBook();
            bookScope=null;
            indexOpen = false;
            inventoryCategory = null;
            recentCatalog = false;
            replacingFromCatalog = false;
            scopedInventoryId = null;
            inventoryPanel.SetActive(false);
            replacePanel.SetActive(false);
            hierarchyPanel.SetActive(false);
        }

        // A platform hit resolves to the house, even while its floor is being edited.
        // Use the displayed floor for attachments whose direct parent is a support.
        bool TryStepOutOfHouseSelection(string hitId)
        {
            if (SelectedId == null) return false;
            var navigation = GetComponent<HouseBuildingHandler>()?.houseNavigation;
            if (!navigation || navigation.HouseId == null || SelectedId == navigation.HouseId ||
                (hitId != null && hitId != navigation.HouseId)) return false;

            var floorId = navigation.ActiveFloorId;
            ReturnToHouseFloor(floorId != null && SelectedId != floorId ? floorId : navigation.HouseId);
            return true;
        }

        internal void ReturnToHouseFloor(string floorId)
        {
            CancelDrag();
            ClearSelectionHandles();
            placing = false;
            CloseInventoryPanels();
            SelectNode(floorId);
        }

        IEnumerable<BuildingDefinition> BookDefinitions(HouseFloorNode floor) =>
            catalog.Creatable.Where(d => Available(d) && d.CanPlaceFromHandbook &&
                (floor == null || (d is not HouseDefinition &&
                    (floor.index >= 0 || !d.HasTag("floor-space")))));

        void OpenScopedInventory(BuildingNode target,string requested=null,bool recent=false)
        {
            if (inventoryPanel.activeSelf && scopedInventoryId == target.id)
            {
                CloseInventoryPanels();
                Refresh();
                return;
            }

            CloseInventoryPanels();
            var floor = target as HouseFloorNode;
            var definitions = BookDefinitions(floor).ToArray();
            scopedCategories = new HashSet<string>(definitions.SelectMany(definition => definition.tags));
            inventoryCategory = requested != null && scopedCategories.Contains(requested) ? requested : categorySidebar.FirstAvailable(scopedCategories,
                target is AreaLayerNode { kind:AreaLayerKind.Exterior } || floor != null && floor.index < 0 ? "outdoor-furniture" : "indoor-furniture");
            ShowInventoryChoices(definition => inventoryCategory == null || definition.HasTag(inventoryCategory),
                definition => BeginPlacement(definition.id), definitions, allowSceneDrop:true);
            if(recent)
            {
                var allowed=definitions.ToHashSet();
                ShowInventoryChoices(_=>true,d=>BeginPlacement(d.id),recentItems.Select(catalog.FindDefinition).Where(allowed.Contains),allowSceneDrop:true);
                recentCatalog=true;
            }
            scopedInventoryId = target.id;
            inventoryPanel.SetActive(true);
            Refresh();
        }

        bool CancelBuildOperation()
        {
            if(vineToolId!=null){EndVineTool();return true;}
            if (movingBed) { CancelHammockAnchor(); return true; }
            if (movingChairAnchor) { CancelChairAnchor(); return true; }
            if (pendingReloadRevision >= 0 && Time.unscaledTime <= reloadConfirmationUntil)
            {
                pendingReloadRevision = -1;
                status.text = GameText.Get("IslandBuildingEditor.Tools.CancelBuildOperation");
                return true;
            }
            var focused = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            if (focused && focused.GetComponent<InputField>() is InputField field && field.isFocused)
            {
                EventSystem.current.SetSelectedGameObject(null);
                return true;
            }
            if (transformHandlesDragging) { ClearSelectionHandles(); Refresh(); return true; }
            if (dragging) { CancelDrag(); return true; }
            if (placing)
            {
                placing = false;
                if (HandbookOpen) { Refresh(); return true; }
                if (ResumeBookAfterCancel()) return true;
                Refresh();
                return true;
            }
            if (inventoryPanel.activeSelf || replacePanel.activeSelf || hierarchyPanel.activeSelf)
            {
                if (inventoryPanel.activeSelf && bookScope!=null) { BackPage(); return true; }
                CloseInventoryPanels();
                Refresh();
                return true;
            }
            if (objectPageId!=null && objectDetails){ObjectStep(-1);return true;}
            if (CloseHouseFinishes()) return true;
            if (ordinaryProperties.CloseLayer(this)) return true;
            if (optionsOpen) { SetBuildOptions(false); return true; }
            if (SelectedId == null)
            {
                if (activeAreaId == null) return false;
                ClearAreaContext(); Refresh(); return true;
            }
            if (TryStepOutOfHouseSelection(null)) return true;
            SelectedId = null;
            Refresh();
            return true;
        }

        void ShowReplacementCatalog()
        {
            if(ObjectDockVisible && SelectedId==objectPageId && BeginSwap())return;
            if (replacingFromCatalog && inventoryPanel.activeSelf) { CloseInventoryPanels(); return; }
            ShowInventoryChoices(_ => true, definition => Run(() => Replace(definition.id)),
                ReplacementsFor(SelectedItemDefinition));
            replacingFromCatalog = true;
            inventoryPanel.SetActive(true);
        }

        internal void PlaceSelectedAgain()
        {
            var selected = Session?.Document.Find(SelectedId);
            var definition = RepeatDefinition(selected);
            if (!Available(definition) || !definition.canCreateDirectly) return;
            var template = new BuildingLayoutCommands.PlacementCopy(Session.Document,selected,Anchors);
            BeginPlacement(definition.id,template);
            if (placing && selected is GroupNode && Session.Document.IsInside(placementParent,selected.id))
                placementParent = selected.parentId ?? "";
        }

        BuildingDefinition RepeatDefinition(BuildingNode selected) => selected is GroupNode group
            ? catalog.FindDefinition(group.presetId) : DefinitionForNode(selected);

        private void ContinuePlacement(Vector3 position, float angle, bool repeat,Vector3? dimensions=null)
        {
            string id = placingId;
            status.text = string.Empty;
            bool flag = PlaceSelectedAt(position, angle,dimensions);
            RememberPlacedItem(id);
            placing = repeat && ((bool)catalog.Find(id) || catalog.FindDefinition(id) is HouseDefinition);
            if(placing && placementHouseScope!=null)placementParent=placementHouseScope;
            if (placing && !flag)
            {
                PresentToolBar(Session.Document.Find(SelectedId));
            }
        }

        void RememberPlacedItem(string id)
        {
            recentItems.Remove(id);
            recentItems.Insert(0, id);
            if (recentItems.Count > 8) recentItems.RemoveAt(8);
            if (recentPage && HandbookOpen) recentPage.interactable = true;
        }

        void RefreshTransformPreviewFields()
        {
            var selection = SelectedObject;
            if (!selection || !x.gameObject.activeInHierarchy ||
                !(Session.Document.Find(SelectedId) is SpatialNode node)) return;
            var position = selection.position;
            x.SetTextWithoutNotify(Number(position.x));
            y.SetTextWithoutNotify(Number(position.y));
            z.SetTextWithoutNotify(Number(position.z));
            yaw.SetTextWithoutNotify(Number(selection.eulerAngles.y));
            float factor = node is ItemNode item
                ? selection.lossyScale.x / Mathf.Max(.001f, item.dimensions.x)
                : selection.lossyScale.x;
            scale.SetTextWithoutNotify(Number(SelectionTransformHandles.ModeFor(node, IsWallMounted(node)) != HandleScaleMode.Uniform ? node.transform.scale : factor));

            string Number(float value) => value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        }

        internal bool HandleHistoryShortcut(Keyboard keyboard, bool editingControls = false)
        {
            if (keyboard.ctrlKey.isPressed || keyboard.leftCommandKey.isPressed || keyboard.rightCommandKey.isPressed)
            {
                bool z = keyboard.zKey.wasPressedThisFrame;
                if (keyboard.yKey.wasPressedThisFrame || (z && keyboard.shiftKey.isPressed))
                {
                    if (Session.CanRedo) Run(Session.Redo);
                }
                else if (z && !editingControls && !placing && SelectedId != null &&
                    (!Session.CanUndo || selectionState==Session.StateId && !IsReplacementSelection()) &&
                    !ordinaryProperties.OutlineEditorOpen &&
                    GetComponent<HouseBuildingHandler>()?.UI is not HouseEditorUI { ScopeOpen: true })
                {
                    SelectedId = null;
                    Refresh();
                }
                else if (z)
                {
                    if (Session.CanUndo) Run(Session.Undo);
                }
                else return false;
                return true;
            }
            return false;
        }

        internal bool IsHistoryShortcut(Keyboard keyboard) =>
            keyboard != null && (keyboard.ctrlKey.isPressed || keyboard.leftCommandKey.isPressed ||
                keyboard.rightCommandKey.isPressed) &&
            (keyboard.zKey.wasPressedThisFrame || keyboard.yKey.wasPressedThisFrame);

        bool HandleObjectShortcut(Keyboard keyboard)
        {
            if (keyboard.ctrlKey.isPressed || keyboard.leftCommandKey.isPressed || keyboard.rightCommandKey.isPressed) return false;
            if (keyboard.eKey.wasPressedThisFrame && placeSame && placeSame.gameObject.activeSelf && placeSame.IsInteractable() && propertiesPanel.activeInHierarchy)
                placeSame.onClick.Invoke();
            else if (keyboard.deleteKey.wasPressedThisFrame && ordinaryProperties.OutlineEditorOpen)
                itemOutlineTool?.DeleteSelected();
            else if (keyboard.deleteKey.wasPressedThisFrame && delete && delete.IsInteractable() && propertiesPanel.activeInHierarchy)
                delete.onClick.Invoke();
            else return false;
            return true;
        }

        void PresentToolBar(BuildingNode selected)
        {
            if (!toolBar) return;
            if (HoldingRailing)
                toolBar.Present(null, RailingHint);
            else if (inventoryPanel.activeSelf)
            {
                var tool = recentCatalog ? recentTool : inventoryCategory switch
                {
                    "buildings-and-platforms" => buildingTool,
                    "docks-and-paths" => boardwalkTool,
                    "doors-windows-and-stairs" => buildingTool,
                      "outdoor-furniture" => furnitureTool,
                      "indoor-furniture" => furnitureTool,
                    "lighting-and-plants" => landscapeTool,
                    _ => null
                };
                toolBar.Present(tool, catalogAllowsDrop ? GameText.Get("IslandBuildingEditor.Tools.PresentToolBar") : string.Empty);
            }
            else if (placing)
                toolBar.Present(null, placementDrag == PlacementDrag.CatalogCard
                    ? GameText.Format("IslandBuildingEditor.Tools.PresentToolBar.2", HeldItemDefinition?.displayName)
                    : GameText.Format("IslandBuildingEditor.Tools.PresentToolBar.3", HeldItemDefinition?.displayName));
            else if (ordinaryProperties.OutlineEditorOpen)
                toolBar.Present(null, selected?.HasPart<PoolPart>() == true ? GameText.Get("IslandBuildingEditor.Tools.PresentToolBar.4") : GameText.Get("IslandBuildingEditor.Tools.PresentToolBar.5"));
            else if (Editors.IsEditing)
                toolBar.Present(null, string.Empty);
            else if (selected is SpatialNode && !IsWallMounted(selected) && !AnchorsOnly(selected))
                toolBar.Present(selectTool, selected is ItemNode && DefinitionForNode(selected)?.canCreateDirectly == true
                    ? GameText.Get("IslandBuildingEditor.Tools.PresentToolBar.6")
                    : GameText.Get("IslandBuildingEditor.Tools.PresentToolBar.7"), optional: true);
            else if (selected != null)
                toolBar.Present(selectTool, GameText.Get("IslandBuildingEditor.Tools.PresentToolBar.8"), optional: true);
            else
                toolBar.Present(selectTool, GameText.Get("IslandBuildingEditor.Tools.PresentToolBar.9"), optional: true);
        }

        private void RefreshToolControls(BuildingNode selected)
        {
            bool indoorTools = IndoorTools;
            toolBar.BuildingIcon.sprite = ((indoorTools && (bool)windowIcon) ? windowIcon : buildingsIcon);
            toolBar.FurnitureIcon.sprite = ((!indoorTools && (bool)outdoorFurnitureIcon) ? outdoorFurnitureIcon : furnitureIcon);
            buildingTool.GetComponent<BuildToolCaption>().SetCaption(indoorTools ? GameText.Get("IslandBuildingEditor.Tools.RefreshToolControls") : GameText.Get("IslandBuildingEditor.Tools.RefreshToolControls.2"));
            furnitureTool.GetComponent<BuildToolCaption>().SetCaption(indoorTools ? GameText.Get("IslandBuildingEditor.Tools.RefreshToolControls.3") : GameText.Get("IslandBuildingEditor.Tools.RefreshToolControls.4"));
            boardwalkTool.GetComponent<BuildToolCaption>().SetCaption(GameText.Get("IslandBuildingEditor.Tools.RefreshToolControls.5"));
            landscapeTool.GetComponent<BuildToolCaption>().SetCaption(GameText.Get("IslandBuildingEditor.Tools.RefreshToolControls.6"));
            boardwalkTool.gameObject.SetActive(!indoorTools);
            if ((bool)repeatPlacement)
            {
                repeatPlacement.gameObject.SetActive(placing && ((bool)catalog.Find(placingId) || catalog.FindDefinition(placingId) is HouseDefinition));
            }
            PresentToolBar(selected);
            if ((bool)unsavedMark)
            {
                unsavedMark.enabled = HasUnsavedChanges;
            }
            undo.interactable = Session?.CanUndo ?? false;
            redo.interactable = Session?.CanRedo ?? false;
            group.gameObject.SetActive(!placing && (selected is SpatialNode || selected is GroupNode));
            ungroup.gameObject.SetActive(!placing && selected?.GetType() == typeof(GroupNode));
            if ((bool)recentTool)
            {
                recentTool.interactable = recentItems.Count > 0;
            }
            if ((bool)placeSame)
            {
                BuildingDefinition buildingDefinition = RepeatDefinition(selected);
                placeSame.gameObject.SetActive(!placing && (selected is ItemNode || selected is GroupNode) && (bool)buildingDefinition && buildingDefinition.canCreateDirectly);
            }
        }
    }
}


