using System;
using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Model.Buildings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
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
        Text saveLabel;
        string saveCaption;
        bool HasUnsavedChanges => Session != null && Session.StateId != savedState;

        void RequestReload()
        {
            if (HasUnsavedChanges &&
                (pendingReloadRevision != Session.Revision || Time.unscaledTime > reloadConfirmationUntil))
            {
                pendingReloadRevision = Session.Revision;
                reloadConfirmationUntil = Time.unscaledTime + 5f;
                status.text = "有未保存修改。再次点击重载将放弃修改，按 Esc 取消。";
                return;
            }
            pendingReloadRevision = -1;
            Reload();
        }

        enum BuildInteraction { Select, Place, Object, Path, Structure }

        BuildInteraction Interaction
        {
            get
            {
                if (GetComponent<HouseBuildingHandler>()?.IsEditing == true) return BuildInteraction.Structure;
                if (Handlers.Any(handler => handler.IsEditing)) return BuildInteraction.Path;
                if (placing) return BuildInteraction.Place;
                return SelectedId == null ? BuildInteraction.Select : BuildInteraction.Object;
            }
        }

        void BindBuildTools()
        {
            saveLabel = save.GetComponentInChildren<Text>();
            if (saveLabel) saveCaption = saveLabel.text;
            if (selectTool) selectTool.onClick.AddListener(() => ReturnToSelection());
            if (buildingTool) buildingTool.onClick.AddListener(() => OpenToolCatalog("buildings-and-platforms"));
            if (boardwalkTool) boardwalkTool.onClick.AddListener(() => OpenToolCatalog("docks-and-paths"));
            if (furnitureTool) furnitureTool.onClick.AddListener(() => OpenToolCatalog("indoor-furniture"));
            if (landscapeTool) landscapeTool.onClick.AddListener(() => OpenToolCatalog("lighting-and-plants"));
            if (recentTool) recentTool.onClick.AddListener(() =>
            {
                ReturnToSelection(false);
                ShowInventoryChoices(_ => true, definition => BeginPlacement(definition.id),
                    recentItems.Select(catalog.FindDefinition).Where(definition => definition));
                inventoryPanel.SetActive(true);
            });
            if (placeSame) placeSame.onClick.AddListener(PlaceSelectedAgain);
            if (inventorySearch) inventorySearch.onValueChanged.AddListener(_ => PopulateInventory());
        }

        void OpenToolCatalog(string tag)
        {
            ReturnToSelection(false);
            ShowInventoryCategory(tag);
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
                if (preservePausedPath && GetComponent<BoardwalkBuildingHandler>() is BoardwalkBuildingHandler walk && walk.IsEditing)
                {
                    walk.PausePointEditing();
                    return;
                }
                foreach (var handler in Handlers)
                    if (handler.IsEditing) handler.CloseEditor();
            }
            SelectedId = null;
            Refresh();
        }

        void CloseInventoryPanels()
        {
            replacingFromCatalog = false;
            scopedInventoryId = null;
            inventoryPanel.SetActive(false);
            replacePanel.SetActive(false);
            hierarchyPanel.SetActive(false);
        }

        internal void ReturnToHouseFloor(string floorId)
        {
            CancelDrag();
            ClearSelectionHandles();
            placing = false;
            CloseInventoryPanels();
            SelectNode(floorId);
        }

        void OpenScopedInventory(BuildingNode target)
        {
            if (inventoryPanel.activeSelf && scopedInventoryId == target.id)
            {
                CloseInventoryPanels();
                Refresh();
                return;
            }

            CloseInventoryPanels();
            var floor = target as HouseFloorNode;
            var definitions = catalog.Creatable.Where(definition => Available(definition) && !(definition is HouseBlockDefinition) &&
                (floor == null || (!(definition is HouseDefinition) &&
                    (floor.index >= 0 || !(definition.HasTag("floor-space") || definition.HasTag("bezier-stairs")))))).ToArray();
            scopedCategories = new HashSet<string>(definitions.SelectMany(definition => definition.tags));
            inventoryCategory = categorySidebar.FirstAvailable(scopedCategories,
                floor != null && floor.index < 0 ? "outdoor-furniture" : "indoor-furniture");
            ShowInventoryChoices(definition => inventoryCategory == null || definition.HasTag(inventoryCategory),
                definition => BeginPlacement(definition.id), definitions);
            scopedInventoryId = target.id;
            inventoryPanel.SetActive(true);
            Refresh();
        }

        bool CancelBuildOperation()
        {
            if (pendingReloadRevision >= 0 && Time.unscaledTime <= reloadConfirmationUntil)
            {
                pendingReloadRevision = -1;
                status.text = "已取消重载。";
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
                Refresh();
                return true;
            }
            if (inventoryPanel.activeSelf || replacePanel.activeSelf || hierarchyPanel.activeSelf)
            {
                CloseInventoryPanels();
                Refresh();
                return true;
            }
            if (SelectedId == null) return false;
            SelectedId = null;
            Refresh();
            return true;
        }

        void ShowReplacementCatalog()
        {
            if (replacingFromCatalog && inventoryPanel.activeSelf) { CloseInventoryPanels(); return; }
            ShowInventoryChoices(_ => true, definition => Run(() => Replace(definition.id)),
                catalog.ReplacementsFor(SelectedItemDefinition));
            replacingFromCatalog = true;
            inventoryPanel.SetActive(true);
        }

        void PlaceSelectedAgain()
        {
            var selected = Session?.Document.Find(SelectedId);
            var definition = DefinitionForNode(selected);
            if (!definition || !definition.canCreateDirectly) return;
            BeginPlacement(definition.id);
            if (placing) Refresh();
        }

        void ContinuePlacement(Vector3 position, float angle = 0f)
        {
            string id = placingId;
            PlaceAt(position, angle);
            recentItems.Remove(id);
            recentItems.Insert(0, id);
            if (recentItems.Count > 8) recentItems.RemoveAt(8);
            placing = catalog.Find(id);
            if (catalog.FindDefinition(id) && HandlerFor(id) is BoardwalkBuildingHandler) return;
            status.text = placing ? "已放置。点击继续放置同款，Esc 结束。" : "已放置，请保存布局。";
        }

        void RefreshTransformPreviewFields()
        {
            var selection = SelectedObject;
            if (!selection || !propertiesPanel.activeInHierarchy ||
                !(Session.Document.Find(SelectedId) is SpatialNode node)) return;
            var position = selection.position;
            x.SetTextWithoutNotify(Number(position.x));
            y.SetTextWithoutNotify(Number(position.y));
            z.SetTextWithoutNotify(Number(position.z));
            yaw.SetTextWithoutNotify(Number(selection.eulerAngles.y));
            float factor = node is ItemNode item
                ? selection.lossyScale.x / Mathf.Max(.001f, item.dimensions.x)
                : selection.lossyScale.x;
            scale.SetTextWithoutNotify(Number(IsWallMounted(node) ? node.transform.scale : factor));

            string Number(float value) => value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        }

        void RefreshToolControls(BuildingNode selected)
        {
            if (saveLabel) saveLabel.text = HasUnsavedChanges ? saveCaption + " *" : saveCaption;
            undo.interactable = Session?.CanUndo == true;
            redo.interactable = Session?.CanRedo == true;
            group.gameObject.SetActive(!placing && (selected is SpatialNode || selected is GroupNode));
            ungroup.gameObject.SetActive(!placing && selected is GroupNode);
            if (recentTool) recentTool.interactable = recentItems.Count > 0;
            if (placeSame)
            {
                var definition = DefinitionForNode(selected);
                placeSame.gameObject.SetActive(!placing && selected is ItemNode && definition && definition.canCreateDirectly);
            }
        }
    }
}
