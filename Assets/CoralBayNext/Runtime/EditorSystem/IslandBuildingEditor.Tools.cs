using System;
using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Model.Buildings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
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
        BuildToolBarView toolBar;
        bool recentCatalog, catalogAllowsDrop;
        bool dragPlacement;
        [SerializeField] Toggle repeatPlacement;
        [SerializeField] Sprite windowIcon, outdoorFurnitureIcon;
        [SerializeField] Color optionOn = new Color32(243,195,105,255), optionOff = new Color32(44,69,68,255);
        readonly Dictionary<string,bool> repeatByItem = new();
        Sprite buildingsIcon, furnitureIcon;
        static Image ToolIcon(Button button) => button.transform.Find("Icon").GetComponent<Image>();
        void PaintOption(Toggle toggle, string label)
        {
            toggle.targetGraphic.color = toggle.isOn ? optionOn : optionOff;
            var text = toggle.GetComponentInChildren<Text>(true);
            text.color = toggle.isOn ? new Color32(48,49,35,255) : Color.white;
            text.text = label + (toggle.isOn ? " · 开" : " · 关");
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
        bool IndoorTools => ToolFloor() is HouseFloorNode f && f.index>=0;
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
            if (selectTool) toolBar = selectTool.GetComponentInParent<BuildToolBarView>(true);
            buildingsIcon=ToolIcon(buildingTool).sprite;
            furnitureIcon=ToolIcon(furnitureTool).sprite;
            autoAlignment.onValueChanged.AddListener(_=>PaintOption(autoAlignment,"自动对齐"));
            PaintOption(autoAlignment,"自动对齐");
            if (repeatPlacement) repeatPlacement.onValueChanged.AddListener(on=>{
                if(placing) repeatByItem[placingId]=on;
                PaintOption(repeatPlacement,"连续摆放");
            });
            saveLabel = save.GetComponentInChildren<Text>();
            if (saveLabel) saveCaption = saveLabel.text;
            if (selectTool) selectTool.onClick.AddListener(() => ReturnToSelection());
            if (buildingTool) buildingTool.onClick.AddListener(() => OpenToolCatalog(IndoorTools?"doors-windows-and-stairs":"buildings-and-platforms"));
            if (boardwalkTool) boardwalkTool.onClick.AddListener(() => OpenToolCatalog("docks-and-paths"));
            if (furnitureTool) furnitureTool.onClick.AddListener(() => OpenToolCatalog(IndoorTools?"indoor-furniture":"outdoor-furniture"));
            if (landscapeTool) landscapeTool.onClick.AddListener(() => OpenToolCatalog("lighting-and-plants"));
            if (recentTool) recentTool.onClick.AddListener(() =>
            {
                if(ToolFloor() is HouseFloorNode floor){ReturnToHouseFloor(floor.id);OpenScopedInventory(floor, recent:true);return;}
                ReturnToSelection(false);
                ShowInventoryChoices(_ => true, definition => BeginPlacement(definition.id),
                    recentItems.Select(catalog.FindDefinition).Where(definition => definition), allowSceneDrop:true);
                recentCatalog = true;
                inventoryPanel.SetActive(true);
                Refresh();
            });
            if (placeSame) placeSame.onClick.AddListener(PlaceSelectedAgain);
            if (inventorySearch) inventorySearch.onValueChanged.AddListener(_ => PopulateInventory());
        }

        bool HandleCatalogShortcut(Keyboard keyboard)
        {
            if (keyboard.ctrlKey.isPressed || keyboard.altKey.isPressed || keyboard.leftCommandKey.isPressed || keyboard.rightCommandKey.isPressed) return false;
            var button = keyboard.digit1Key.wasPressedThisFrame ? buildingTool :
                keyboard.digit2Key.wasPressedThisFrame ? boardwalkTool :
                keyboard.digit3Key.wasPressedThisFrame ? furnitureTool :
                keyboard.digit4Key.wasPressedThisFrame ? landscapeTool : null;
            if (!button || !button.isActiveAndEnabled || !button.IsInteractable()) return false;
            button.onClick.Invoke();
            return true;
        }
        void OpenToolCatalog(string tag)
        {
            if(ToolFloor() is HouseFloorNode floor){ReturnToHouseFloor(floor.id);OpenScopedInventory(floor,tag);return;}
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
            inventoryCategory = null;
            recentCatalog = false;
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
            var definitions = catalog.Creatable.Where(definition => Available(definition) && !(definition is HouseBlockDefinition) &&
                (floor == null || (!(definition is HouseDefinition) &&
                    (floor.index >= 0 || !(definition.HasTag("floor-space") || definition.HasTag("bezier-stairs")))))).ToArray();
            scopedCategories = new HashSet<string>(definitions.SelectMany(definition => definition.tags));
            inventoryCategory = requested ?? categorySidebar.FirstAvailable(scopedCategories,
                floor != null && floor.index < 0 ? "outdoor-furniture" : "indoor-furniture");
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
            if (movingBed) { CancelHammockAnchor(); return true; }
            if (movingChairAnchor) { CancelChairAnchor(); return true; }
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

        internal void PlaceSelectedAgain()
        {
            var selected = Session?.Document.Find(SelectedId);
            var definition = DefinitionForNode(selected);
            if (!Available(definition) || !definition.canCreateDirectly) return;
            BeginPlacement(definition.id);
            if (placing) Refresh();
        }

        void ContinuePlacement(Vector3 position, float angle, bool repeat)
        {
            string id = placingId;
            PlaceAt(position, angle);
            recentItems.Remove(id);
            recentItems.Insert(0, id);
            if (recentItems.Count > 8) recentItems.RemoveAt(8);
            placing = repeat && (catalog.Find(id) || catalog.FindDefinition(id) is HouseDefinition);
            if (catalog.FindDefinition(id) && HandlerFor(id) is BoardwalkBuildingHandler) return;
            status.text = placing ? "已放置。点击继续放置同款，Esc 结束。" : "已放置，请保存布局。";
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
            scale.SetTextWithoutNotify(Number(IsWallMounted(node) || node is ItemNode { itemId: "private-pool" } ? node.transform.scale : factor));

            string Number(float value) => value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        }

        bool HandleHistoryShortcut(Keyboard keyboard)
        {
            if (keyboard.ctrlKey.isPressed || keyboard.leftCommandKey.isPressed || keyboard.rightCommandKey.isPressed)
            {
                bool z = keyboard.zKey.wasPressedThisFrame;
                if ((keyboard.yKey.wasPressedThisFrame || (z && keyboard.shiftKey.isPressed)) && redo.IsInteractable())
                    redo.onClick.Invoke();
                else if (z && !keyboard.shiftKey.isPressed && undo.IsInteractable())
                    undo.onClick.Invoke();
                else return false;
                return true;
            }
            return false;
        }

        bool HandleObjectShortcut(Keyboard keyboard)
        {
            if (keyboard.ctrlKey.isPressed || keyboard.leftCommandKey.isPressed || keyboard.rightCommandKey.isPressed) return false;
            if (keyboard.eKey.wasPressedThisFrame && placeSame && placeSame.gameObject.activeSelf && placeSame.IsInteractable() && propertiesPanel.activeInHierarchy)
                placeSame.onClick.Invoke();
            else if (keyboard.deleteKey.wasPressedThisFrame && shapeItemId==SelectedId && poolEdit?.HasSelection==true)
                poolEdit.DeleteSelected();
            else if (keyboard.deleteKey.wasPressedThisFrame && delete.isActiveAndEnabled && delete.IsInteractable())
                delete.onClick.Invoke();
            else return false;
            return true;
        }

        void PresentToolBar(BuildingNode selected)
        {
            if (!toolBar) return;
            if (inventoryPanel.activeSelf)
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
                toolBar.Present(tool, catalogAllowsDrop ? "拖出预览，松手放置   ·   点击可连续放置   ·   Esc 收起" : "点击选择物品   ·   Esc 收起");
            }
            else if (placing)
                toolBar.Present(null, dragPlacement
                    ? $"{HeldItemDefinition?.displayName}   ·   松开放置   ·   Esc 取消"
                    : $"{HeldItemDefinition?.displayName}   ·   左键放置   ·   Esc 收起工具");
            else if (Handlers.Any(handler => handler.IsEditing))
                toolBar.Present(null, "使用当前设施的编辑面板调整形状");
            else if (selected is SpatialNode && !IsWallMounted(selected))
                toolBar.Present(selectTool, selected is ItemNode && DefinitionForNode(selected)?.canCreateDirectly == true
                    ? "拖动移动   ·   , / . 旋转   ·   E 放置同款   ·   Esc 取消选择"
                    : "拖动移动   ·   , / . 旋转   ·   Esc 取消选择");
            else if (selected != null)
                toolBar.Present(selectTool, "使用属性面板调整选中项   ·   Esc 取消选择");
            else
                toolBar.Present(selectTool, "点击物品以编辑   ·   右键拖动环视   ·   滚轮缩放");
        }

        void RefreshToolControls(BuildingNode selected)
        {
            bool indoor=IndoorTools;
            ToolIcon(buildingTool).sprite=indoor&&windowIcon?windowIcon:buildingsIcon;
            ToolIcon(furnitureTool).sprite=!indoor&&outdoorFurnitureIcon?outdoorFurnitureIcon:furnitureIcon;
            buildingTool.GetComponent<BuildToolCaption>().SetCaption(indoor?"1 · 门窗与楼梯":"1 · 建筑与平台");
            furnitureTool.GetComponent<BuildToolCaption>().SetCaption(indoor?"3 · 室内家具":"3 · 户外家具");
            boardwalkTool.GetComponent<BuildToolCaption>().SetCaption("2 · 码头与道路");
            landscapeTool.GetComponent<BuildToolCaption>().SetCaption("4 · 灯光与绿植");
            boardwalkTool.gameObject.SetActive(!indoor);
            if (repeatPlacement) repeatPlacement.gameObject.SetActive(placing && (catalog.Find(placingId) || catalog.FindDefinition(placingId) is HouseDefinition));
            PresentToolBar(selected);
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
