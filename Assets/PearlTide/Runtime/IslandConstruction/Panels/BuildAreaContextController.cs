using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using PearlTide.Model;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using System;
using System.Linq;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    internal sealed class BuildAreaContextController
    {
        readonly IslandBuildingEditor _owner;
        internal BuildAreaContextController(IslandBuildingEditor _owner) => this._owner = _owner;

        Text areaName, areaSpace;

        internal AreaLayerNode ActiveAreaLayer() => _owner.activeAreaId == null ? null :
            _owner.Session?.Document.Children(_owner.activeAreaId).OfType<AreaLayerNode>()
                .FirstOrDefault(layer=>layer.kind == (_owner.areaIndoors ? AreaLayerKind.Interior : AreaLayerKind.Exterior));

        internal void ClearAreaContext()
        {
            _owner.activeAreaId=null;
            _owner.areaIndoors=false;
            if (_owner.areaBar) _owner.areaBar.SetActive(false);
        }

        internal void PresentAreaContext(BuildingNode selected)
        {
            BuildingDocument document = _owner.Session.Document;
            AreaLayerNode areaLayerNode = null;
            AreaNode areaNode = null;
            for (BuildingNode buildingNode = selected; buildingNode != null; buildingNode = document.Find(buildingNode.parentId))
            {
                if (buildingNode is AreaLayerNode areaLayerNode2)
                {
                    areaLayerNode = areaLayerNode2;
                }
                if (buildingNode is AreaNode areaNode2)
                {
                    areaNode = areaNode2;
                    break;
                }
            }
            if (selected == null)
            {
                areaNode = document.Find(_owner.activeAreaId) as AreaNode;
            }
            if (areaNode == null)
            {
                ClearAreaContext();
                return;
            }
            if (selected != null)
            {
                _owner.areaIndoors = areaLayerNode != null && areaLayerNode.kind == AreaLayerKind.Interior;
            }
            _owner.activeAreaId = areaNode.id;
            if (!_owner.areaBar)
            {
                BindAreaBar();
            }
            _owner.areaBar.SetActive(true);
            areaName.text = _owner.DisplayName(areaNode);
            areaSpace.text = (_owner.areaIndoors ? GameText.Get("IslandBuildingEditor.AreaContext.PresentAreaContext") : GameText.Get("ui.outside"));
            areaButton.SetSelected(selected == areaNode);
            layerButton.SetSelected(selected is AreaLayerNode areaLayerNode3 && areaLayerNode3.kind != AreaLayerKind.Structure);
        }

        private void BindAreaBar()
        {
            HouseEditorUI houseEditorUI = (HouseEditorUI)_owner.GetComponent<HouseBuildingHandler>().houseDefinition.editorUIPrefab;
            _owner.areaBar = UnityEngine.Object.Instantiate(houseEditorUI.floorBar, _owner.panel.transform, false);
            _owner.areaBar.name = "Area context";
            _owner.RegisterRightPanel(_owner.areaBar, BuildingPanelRow.Navigation);
            Button[] originals = houseEditorUI.floorBar.GetComponentsInChildren<Button>(true);
            Button[] buttons = _owner.areaBar.GetComponentsInChildren<Button>(true);
            Button button = Copy(houseEditorUI.selectHouse);
            Button button2 = Copy(houseEditorUI.nextFloor);
            Button button3 = Copy(houseEditorUI.toggleObstructingWalls);
            areaButton = new HierarchyNavigationButton(button);
            layerButton = new HierarchyNavigationButton(button2);
            areaName = button.GetComponentInChildren<Text>(true);
            areaSpace = button2.GetComponentInChildren<Text>(true);
            IslandBuildingEditor.Caption(button3, GameText.Get("IslandBuildingEditor.AreaContext.BindAreaBar"));
            BuildActionIcon.Bind(button3, BuildActionIcon.Action.Furnish);
            button.onClick.AddListener(delegate
            {
                _owner.ToolsFeature.CloseInventoryPanels();
                _owner.placing = false;
                _owner.SelectNode(_owner.activeAreaId);
            });
            button2.onClick.AddListener(delegate
            {
                _owner.CancelDrag();
                _owner.ClearSelectionHandles();
                _owner.ToolsFeature.CloseInventoryPanels();
                _owner.placing = false;
                _owner.areaIndoors = !_owner.areaIndoors;
                AreaLayerNode areaLayerNode = ActiveAreaLayer();
                if (areaLayerNode != null)
                {
                    _owner.SelectNode(areaLayerNode.id);
                }
            });
            button3.onClick.AddListener(delegate
            {
                _owner.HandbookFeature.OpenPage(_owner.areaIndoors ? "indoor-furniture" : "outdoor-furniture");
            });
            Button Copy(Button original)
            {
                return buttons[Array.IndexOf(originals, original)];
            }
        }
        private HierarchyNavigationButton areaButton;

        private HierarchyNavigationButton layerButton;
    }
}
