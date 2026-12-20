using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using CoralBayNext.Model;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using System;
using System.Linq;
using CoralBayNext.Model.Buildings;
using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed partial class IslandBuildingEditor
    {
        string activeAreaId;
        bool areaIndoors;
        GameObject areaBar;
        Text areaName, areaSpace;

        AreaLayerNode ActiveAreaLayer() => activeAreaId == null ? null :
            Session?.Document.Children(activeAreaId).OfType<AreaLayerNode>()
                .FirstOrDefault(layer=>layer.kind == (areaIndoors ? AreaLayerKind.Interior : AreaLayerKind.Exterior));

        void ClearAreaContext()
        {
            activeAreaId=null;
            areaIndoors=false;
            if (areaBar) areaBar.SetActive(false);
        }

        private void PresentAreaContext(BuildingNode selected)
        {
            BuildingDocument document = Session.Document;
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
                areaNode = document.Find(activeAreaId) as AreaNode;
            }
            if (areaNode == null)
            {
                ClearAreaContext();
                return;
            }
            if (selected != null)
            {
                areaIndoors = areaLayerNode != null && areaLayerNode.kind == AreaLayerKind.Interior;
            }
            activeAreaId = areaNode.id;
            if (!areaBar)
            {
                BindAreaBar();
            }
            areaBar.SetActive(true);
            areaName.text = DisplayName(areaNode);
            areaSpace.text = (areaIndoors ? GameText.Get("IslandBuildingEditor.AreaContext.PresentAreaContext") : GameText.Get("ui.outside"));
            areaButton.SetSelected(selected == areaNode);
            layerButton.SetSelected(selected is AreaLayerNode areaLayerNode3 && areaLayerNode3.kind != AreaLayerKind.Structure);
        }

        private void BindAreaBar()
        {
            HouseEditorUI houseEditorUI = (HouseEditorUI)GetComponent<HouseBuildingHandler>().houseDefinition.editorUIPrefab;
            areaBar = UnityEngine.Object.Instantiate(houseEditorUI.floorBar, panel.transform, false);
            areaBar.name = "Area context";
            RegisterRightPanel(areaBar, BuildingPanelRow.Navigation);
            Button[] originals = houseEditorUI.floorBar.GetComponentsInChildren<Button>(true);
            Button[] buttons = areaBar.GetComponentsInChildren<Button>(true);
            Button button = Copy(houseEditorUI.selectHouse);
            Button button2 = Copy(houseEditorUI.nextFloor);
            Button button3 = Copy(houseEditorUI.toggleObstructingWalls);
            areaButton = new HierarchyNavigationButton(button);
            layerButton = new HierarchyNavigationButton(button2);
            areaName = button.GetComponentInChildren<Text>(true);
            areaSpace = button2.GetComponentInChildren<Text>(true);
            Caption(button3, GameText.Get("IslandBuildingEditor.AreaContext.BindAreaBar"));
            BuildActionIcon.Bind(button3, BuildActionIcon.Action.Furnish);
            button.onClick.AddListener(delegate
            {
                CloseInventoryPanels();
                placing = false;
                SelectNode(activeAreaId);
            });
            button2.onClick.AddListener(delegate
            {
                CancelDrag();
                ClearSelectionHandles();
                CloseInventoryPanels();
                placing = false;
                areaIndoors = !areaIndoors;
                AreaLayerNode areaLayerNode = ActiveAreaLayer();
                if (areaLayerNode != null)
                {
                    SelectNode(areaLayerNode.id);
                }
            });
            button3.onClick.AddListener(delegate
            {
                OpenPage(areaIndoors ? "indoor-furniture" : "outdoor-furniture");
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
