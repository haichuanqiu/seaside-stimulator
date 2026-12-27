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
    internal sealed class BuildToolsController
    {
        readonly IslandBuildingEditor _owner;
        internal BuildToolsController(IslandBuildingEditor _owner) => this._owner = _owner;

        float reloadConfirmationUntil;
        Sprite buildingsIcon, furnitureIcon;
        internal void PaintOption(Toggle toggle, string label)
        {
            toggle.targetGraphic.color = toggle.isOn ? _owner.optionOn : _owner.optionOff;
            var text = toggle.GetComponentInChildren<Text>(true);
            text.color = toggle.isOn ? new Color32(48,49,35,255) : Color.white;
            text.text = label + (toggle.isOn ? GameText.Get("IslandBuildingEditor.Tools.PaintOption") : GameText.Get("IslandBuildingEditor.Tools.PaintOption.2"));
        }
        internal HouseFloorNode ToolFloor()
        {
            var doc = _owner.Session?.Document;
            for (var n=doc?.Find(_owner.SelectedId); n!=null; n=doc.Find(n.parentId))
            {
                if (n is HouseFloorNode floor) return floor;
                if (n is HouseNode) return doc.Children(n.id).OfType<HouseFloorNode>()
                    .OrderBy(f=>f.index<0?int.MaxValue:f.index).FirstOrDefault();
            }
            return null;
        }

        internal void RequestReload()
        {
            if (_owner.HasUnsavedChanges &&
                (_owner.pendingReloadRevision != _owner.Session.Revision || Time.unscaledTime > reloadConfirmationUntil))
            {
                _owner.pendingReloadRevision = _owner.Session.Revision;
                reloadConfirmationUntil = Time.unscaledTime + 5f;
                _owner.status.text = GameText.Get("IslandBuildingEditor.Tools.RequestReload");
                return;
            }
            _owner.pendingReloadRevision = -1;
            _owner.Reload();
        }

        internal void BindBuildTools()
        {
            if (_owner.selectTool) _owner.toolBar = _owner.selectTool.GetComponentInParent<BuildToolBarView>(true);
            buildingsIcon=_owner.toolBar.BuildingIcon.sprite;
            furnitureIcon=_owner.toolBar.FurnitureIcon.sprite;
            _owner.autoAlignment.onValueChanged.AddListener(_=>PaintOption(_owner.autoAlignment,GameText.Get("ui.align")));
            PaintOption(_owner.autoAlignment,GameText.Get("ui.align"));
            if (_owner.repeatPlacement) _owner.repeatPlacement.onValueChanged.AddListener(on=>{
                if(_owner.placing) _owner.repeatByItem[_owner.placingId]=on;
                PaintOption(_owner.repeatPlacement,GameText.Get("IslandBuildingEditor.BeginPlacement"));
            });
            _owner.saveLabel = _owner.save.GetComponentInChildren<Text>();
            if (_owner.saveLabel) _owner.saveCaption = _owner.saveLabel.text;
            if (_owner.selectTool) _owner.selectTool.onClick.AddListener(() => ReturnToSelection());
            if (_owner.buildingTool) _owner.buildingTool.onClick.AddListener(() => OpenToolCatalog(_owner.IndoorTools?"doors-windows-and-stairs":"buildings-and-platforms"));
            if (_owner.boardwalkTool) _owner.boardwalkTool.onClick.AddListener(() => OpenToolCatalog("docks-and-paths"));
            if (_owner.furnitureTool) _owner.furnitureTool.onClick.AddListener(() => OpenToolCatalog(_owner.IndoorTools?"indoor-furniture":"outdoor-furniture"));
            if (_owner.landscapeTool) _owner.landscapeTool.onClick.AddListener(() => OpenToolCatalog("lighting-and-plants"));
            if (_owner.recentTool) _owner.recentTool.onClick.AddListener(() => _owner.HandbookFeature.OpenPage(recent:true));
            if (_owner.placeSame) _owner.placeSame.onClick.AddListener(_owner.PlaceSelectedAgain);
            if (_owner.inventorySearch) _owner.inventorySearch.onValueChanged.AddListener(_ => { _owner.PopulateInventory(); if (_owner.inventoryPanel.activeSelf) _owner.Refresh(); });
        }

        internal bool HandleVisibleCategoryShortcut(Keyboard keyboard)
        {
            if (keyboard == null || keyboard.ctrlKey.isPressed || keyboard.altKey.isPressed ||
                keyboard.shiftKey.isPressed || keyboard.leftCommandKey.isPressed || keyboard.rightCommandKey.isPressed) return false;
            if (_owner.visibleCategories == null) return false;
            Button button = null;
            for (int i = 0; i < _owner.visibleCategories.Count && i < 10; i++)
            {
                var key = i == 9 ? Key.Digit0 : Key.Digit1 + i;
                if (!keyboard[key].wasPressedThisFrame) continue;
                button = _owner.visibleCategories[i].Button;
                break;
            }
            if (!button || !button.gameObject.activeInHierarchy || !button.IsInteractable() ||
                IslandPointer.current?.leftButton.isPressed == true || _owner.HasActivePreview ||
                IslandBuildingEditor.HasFocusedInput()) return false;
            button.onClick.Invoke();
            return true;
        }

        internal bool HandleCatalogShortcut(Keyboard keyboard)
        {
            if (_owner.visibleCategories?.Any(b => b && b.gameObject.activeInHierarchy) == true) return false;
            if (keyboard.ctrlKey.isPressed || keyboard.altKey.isPressed || keyboard.leftCommandKey.isPressed || keyboard.rightCommandKey.isPressed) return false;
            var button = keyboard.digit1Key.wasPressedThisFrame ? _owner.buildingTool :
                keyboard.digit2Key.wasPressedThisFrame ? _owner.boardwalkTool :
                keyboard.digit3Key.wasPressedThisFrame ? _owner.furnitureTool :
                keyboard.digit4Key.wasPressedThisFrame ? _owner.landscapeTool : null;
            if (!button || (button == _owner.boardwalkTool && _owner.IndoorTools) || !button.IsInteractable()) return false;
            button.onClick.Invoke();
            return true;
        }
        void OpenToolCatalog(string tag)
        {
            _owner.HandbookFeature.OpenPage(tag);
        }

        internal void ReturnToSelection(bool preservePausedPath = true)
        {
            if (_owner.Interaction == IslandBuildingEditor.BuildInteraction.Structure) return;
            _owner.CancelDrag();
            _owner.ClearSelectionHandles();
            _owner.placing = false;
            CloseInventoryPanels();
            if (_owner.Interaction == IslandBuildingEditor.BuildInteraction.Path)
            {
                if (preservePausedPath && _owner.ActiveCurve is CurvePathBuildingHandler walk)
                {
                    walk.PausePointEditing();
                    return;
                }
                foreach (var handler in _owner.InteractionHandlers(_owner.Session.Document.Find(_owner.SelectedId)))
                    if (handler.IsEditing) handler.CloseEditor();
            }
            _owner.SelectedId = null;
            _owner.Refresh();
        }

        internal void CloseInventoryPanels()
        {
            _owner.HandbookFeature.RememberBook();
            _owner.HandbookFeature.ClearScope();
            _owner.indexOpen = false;
            _owner.inventoryCategory = null;
            _owner.recentCatalog = false;
            _owner.replacingFromCatalog = false;
            _owner.scopedInventoryId = null;
            _owner.inventoryPanel.SetActive(false);
            _owner.replacePanel.SetActive(false);
            _owner.hierarchyPanel.SetActive(false);
        }

        // A platform hit resolves to the house, even while its floor is being edited.
        // Use the displayed floor for attachments whose direct parent is a support.
        internal bool TryStepOutOfHouseSelection(string hitId)
        {
            if (_owner.SelectedId == null) return false;
            var navigation = _owner.GetComponent<HouseBuildingHandler>()?.houseNavigation;
            if (!navigation || navigation.HouseId == null || _owner.SelectedId == navigation.HouseId ||
                (hitId != null && hitId != navigation.HouseId)) return false;

            var floorId = navigation.ActiveFloorId;
            _owner.ReturnToHouseFloor(floorId != null && _owner.SelectedId != floorId ? floorId : navigation.HouseId);
            return true;
        }

        internal IEnumerable<BuildingDefinition> BookDefinitions(HouseFloorNode floor) =>
            _owner.catalog.Creatable.Where(d=>CanOffer(d,floor));

        internal bool CanOffer(BuildingDefinition d,HouseFloorNode floor) =>
            _owner.Available(d) && d.CanPlaceFromHandbook &&
                (floor == null || (d is not HouseDefinition && d is not ShoalDefinition &&
                    (floor.index >= 0 || !d.HasTag("floor-space"))));

        internal void OpenScopedInventory(BuildingNode target,string requested=null,bool recent=false)
        {
            if (_owner.inventoryPanel.activeSelf && _owner.scopedInventoryId == target.id)
            {
                CloseInventoryPanels();
                _owner.Refresh();
                return;
            }

            CloseInventoryPanels();
            var floor = target as HouseFloorNode;
            var definitions = BookDefinitions(floor).ToArray();
            _owner.scopedCategories = new HashSet<string>(definitions.SelectMany(definition => definition.tags));
            _owner.inventoryCategory = requested != null && _owner.scopedCategories.Contains(requested) ? requested : _owner.categorySidebar.FirstAvailable(_owner.scopedCategories,
                target is AreaLayerNode { kind:AreaLayerKind.Exterior } || floor != null && floor.index < 0 ? "outdoor-furniture" : "indoor-furniture");
            _owner.ShowInventoryChoices(definition => _owner.inventoryCategory == null || definition.HasTag(_owner.inventoryCategory),
                definition => _owner.BeginPlacement(definition.id), definitions, allowSceneDrop:true);
            if(recent)
            {
                var allowed=definitions.ToHashSet();
                _owner.ShowInventoryChoices(_=>true,d=>_owner.BeginPlacement(d.id),_owner.recentItems.Select(_owner.catalog.FindDefinition).Where(allowed.Contains),allowSceneDrop:true);
                _owner.recentCatalog=true;
            }
            _owner.scopedInventoryId = target.id;
            _owner.inventoryPanel.SetActive(true);
            _owner.Refresh();
        }

        internal bool CancelBuildOperation()
        {
            if(_owner.VinesFeature.Active){_owner.VinesFeature.EndVineTool();return true;}
            if (_owner.Handles.Cancel()) return true;
            if (_owner.pendingReloadRevision >= 0 && Time.unscaledTime <= reloadConfirmationUntil)
            {
                _owner.pendingReloadRevision = -1;
                _owner.status.text = GameText.Get("IslandBuildingEditor.Tools.CancelBuildOperation");
                return true;
            }
            var focused = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            if (focused && focused.GetComponent<InputField>() is InputField field && field.isFocused)
            {
                EventSystem.current.SetSelectedGameObject(null);
                return true;
            }
            if (_owner.transformHandlesDragging) { _owner.ClearSelectionHandles(); _owner.Refresh(); return true; }
            if (_owner.dragging) { _owner.CancelDrag(); return true; }
            if (_owner.placing)
            {
                _owner.placing = false;
                if (_owner.HandbookOpen) { _owner.Refresh(); return true; }
                if (_owner.HandbookFeature.ResumeBookAfterCancel()) return true;
                _owner.Refresh();
                return true;
            }
            if (_owner.inventoryPanel.activeSelf || _owner.replacePanel.activeSelf || _owner.hierarchyPanel.activeSelf)
            {
                if (_owner.inventoryPanel.activeSelf && _owner.HandbookOpen) { _owner.HandbookFeature.BackPage(); return true; }
                CloseInventoryPanels();
                _owner.Refresh();
                return true;
            }
            if (_owner.objectPageId!=null && _owner.objectDetails){_owner.ObjectToolsFeature.ObjectStep(-1);return true;}
            if (_owner.WorkshopFeature.CloseHouseFinishes()) return true;
            if (_owner.ordinaryProperties.CloseLayer(_owner)) return true;
            if (_owner.optionsOpen) { _owner.HandbookFeature.SetBuildOptions(false); return true; }
            if (_owner.SelectedId == null)
            {
                if (_owner.activeAreaId == null) return false;
                _owner.AreaContextFeature.ClearAreaContext(); _owner.Refresh(); return true;
            }
            if (TryStepOutOfHouseSelection(null)) return true;
            _owner.SelectedId = null;
            _owner.Refresh();
            return true;
        }

        internal void ShowReplacementCatalog()
        {
            if(_owner.ObjectDockVisible && _owner.SelectedId==_owner.objectPageId && _owner.ObjectToolsFeature.BeginSwap())return;
            if (_owner.replacingFromCatalog && _owner.inventoryPanel.activeSelf) { CloseInventoryPanels(); return; }
            _owner.ShowInventoryChoices(_ => true, definition => _owner.Run(() => _owner.Replace(definition.id)),
                _owner.ReplacementsFor(_owner.SelectedItemDefinition));
            _owner.replacingFromCatalog = true;
            _owner.inventoryPanel.SetActive(true);
        }

        internal BuildingDefinition RepeatDefinition(BuildingNode selected) => selected is GroupNode group
            ? _owner.catalog.FindDefinition(group.presetId) : _owner.DefinitionForNode(selected);

        internal void ContinuePlacement(Vector3 position, float angle, bool repeat,Vector3? dimensions=null)
        {
            string id = _owner.placingId;
            _owner.status.text = string.Empty;
            bool flag = _owner.PlaceSelectedAt(position, angle,dimensions);
            RememberPlacedItem(id);
            _owner.placing = repeat && ((bool)_owner.catalog.Find(id) || _owner.catalog.FindDefinition(id) is HouseDefinition);
            if(_owner.placing && _owner.placementHouseScope!=null)_owner.placementParent=_owner.placementHouseScope;
            if (_owner.placing && !flag)
            {
                PresentToolBar(_owner.Session.Document.Find(_owner.SelectedId));
            }
        }

        internal void RememberPlacedItem(string id)
        {
            _owner.recentItems.Remove(id);
            _owner.recentItems.Insert(0, id);
            if (_owner.recentItems.Count > 8) _owner.recentItems.RemoveAt(8);
            if (_owner.recentPage && _owner.HandbookOpen) _owner.recentPage.interactable = true;
        }

        internal void RefreshTransformPreviewFields()
        {
            var selection = _owner.SelectedObject;
            if (!selection || !_owner.x.gameObject.activeInHierarchy ||
                !(_owner.Session.Document.Find(_owner.SelectedId) is SpatialNode node)) return;
            var position = selection.position;
            _owner.x.SetTextWithoutNotify(Number(position.x));
            _owner.y.SetTextWithoutNotify(Number(position.y));
            _owner.z.SetTextWithoutNotify(Number(position.z));
            _owner.yaw.SetTextWithoutNotify(Number(selection.eulerAngles.y));
            float factor = node is ItemNode item
                ? selection.lossyScale.x / Mathf.Max(.001f, item.dimensions.x)
                : selection.lossyScale.x;
            _owner.scale.SetTextWithoutNotify(Number(SelectionTransformHandles.ModeFor(node, _owner.IsWallMounted(node)) != HandleScaleMode.Uniform ? node.transform.scale : factor));

            string Number(float value) => value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        }

        internal bool HandleObjectShortcut(Keyboard keyboard)
        {
            if (keyboard.ctrlKey.isPressed || keyboard.leftCommandKey.isPressed || keyboard.rightCommandKey.isPressed) return false;
            if (keyboard.eKey.wasPressedThisFrame && _owner.placeSame && _owner.placeSame.gameObject.activeSelf && _owner.placeSame.IsInteractable() && _owner.propertiesPanel.activeInHierarchy)
                _owner.placeSame.onClick.Invoke();
            else if (keyboard.deleteKey.wasPressedThisFrame && _owner.ordinaryProperties.OutlineEditorOpen)
                _owner.ItemOutlineTool?.DeleteSelected();
            else if (keyboard.deleteKey.wasPressedThisFrame && _owner.delete && _owner.delete.IsInteractable() && _owner.propertiesPanel.activeInHierarchy)
                _owner.delete.onClick.Invoke();
            else return false;
            return true;
        }

        internal void PresentToolBar(BuildingNode selected)
        {
            if (!_owner.toolBar) return;
            if (_owner.HoldingRailing)
                _owner.toolBar.Present(null, _owner.HeldItemDefinition?.displayName);
            else if (_owner.inventoryPanel.activeSelf)
            {
                var tool = _owner.recentCatalog ? _owner.recentTool : _owner.inventoryCategory switch
                {
                    "buildings-and-platforms" => _owner.buildingTool,
                    "docks-and-paths" => _owner.boardwalkTool,
                    "doors-windows-and-stairs" => _owner.buildingTool,
                      "outdoor-furniture" => _owner.furnitureTool,
                      "indoor-furniture" => _owner.furnitureTool,
                    "lighting-and-plants" => _owner.landscapeTool,
                    _ => null
                };
                _owner.toolBar.Present(tool, string.Empty);
            }
            else if (_owner.placing)
                _owner.toolBar.Present(null, _owner.HeldItemDefinition?.displayName);
            else if (_owner.ordinaryProperties.OutlineEditorOpen || _owner.Editors.IsEditing)
                _owner.toolBar.Present(null, string.Empty);
            else
                _owner.toolBar.Present(_owner.selectTool, string.Empty);
        }

        internal void RefreshToolControls(BuildingNode selected)
        {
            bool indoorTools = _owner.IndoorTools;
            _owner.toolBar.BuildingIcon.sprite = ((indoorTools && (bool)_owner.windowIcon) ? _owner.windowIcon : buildingsIcon);
            _owner.toolBar.FurnitureIcon.sprite = ((!indoorTools && (bool)_owner.outdoorFurnitureIcon) ? _owner.outdoorFurnitureIcon : furnitureIcon);
            _owner.buildingTool.GetComponent<BuildToolCaption>().SetCaption(indoorTools ? GameText.Get("IslandBuildingEditor.Tools.RefreshToolControls") : GameText.Get("IslandBuildingEditor.Tools.RefreshToolControls.2"));
            _owner.furnitureTool.GetComponent<BuildToolCaption>().SetCaption(indoorTools ? GameText.Get("IslandBuildingEditor.Tools.RefreshToolControls.3") : GameText.Get("IslandBuildingEditor.Tools.RefreshToolControls.4"));
            _owner.boardwalkTool.GetComponent<BuildToolCaption>().SetCaption(GameText.Get("IslandBuildingEditor.Tools.RefreshToolControls.5"));
            _owner.landscapeTool.GetComponent<BuildToolCaption>().SetCaption(GameText.Get("IslandBuildingEditor.Tools.RefreshToolControls.6"));
            _owner.boardwalkTool.gameObject.SetActive(!indoorTools);
            if ((bool)_owner.repeatPlacement)
            {
                _owner.repeatPlacement.gameObject.SetActive(_owner.placing && ((bool)_owner.catalog.Find(_owner.placingId) || _owner.catalog.FindDefinition(_owner.placingId) is HouseDefinition));
            }
            PresentToolBar(selected);
            if ((bool)_owner.unsavedMark)
            {
                _owner.unsavedMark.enabled = _owner.HasUnsavedChanges;
            }
            _owner.undo.interactable = _owner.Session?.CanUndo ?? false;
            _owner.redo.interactable = _owner.Session?.CanRedo ?? false;
            _owner.group.gameObject.SetActive(!_owner.placing && (selected is SpatialNode || selected is GroupNode));
            _owner.ungroup.gameObject.SetActive(!_owner.placing && selected?.GetType() == typeof(GroupNode));
            if ((bool)_owner.recentTool)
            {
                _owner.recentTool.interactable = _owner.recentItems.Count > 0;
            }
            if ((bool)_owner.placeSame)
            {
                BuildingDefinition buildingDefinition = RepeatDefinition(selected);
                _owner.placeSame.gameObject.SetActive(!_owner.placing && (selected is ItemNode || selected is GroupNode) && (bool)buildingDefinition && buildingDefinition.canCreateDirectly);
            }
        }
    }
}
