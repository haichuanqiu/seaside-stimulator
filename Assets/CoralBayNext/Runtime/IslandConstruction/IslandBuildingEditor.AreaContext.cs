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

        void PresentAreaContext(BuildingNode selected)
        {
            var doc=Session.Document;
            AreaLayerNode layer=null;
            AreaNode area=null;
            for (var n=selected;n!=null;n=doc.Find(n.parentId))
            {
                if (n is AreaLayerNode l) layer=l;
                if (n is AreaNode a) { area=a; break; }
            }
            if (selected == null) area=doc.Find(activeAreaId) as AreaNode;
            if (area == null) { ClearAreaContext(); return; }
            if (selected != null) areaIndoors=layer?.kind == AreaLayerKind.Interior;
            activeAreaId=area.id;
            if (!areaBar) BindAreaBar();
            areaBar.SetActive(true);
            areaName.text=area.name;
            areaSpace.text=areaIndoors ? "室内" : "室外";
        }

        void BindAreaBar()
        {
            var source=(HouseEditorUI)GetComponent<HouseBuildingHandler>().houseDefinition.editorUIPrefab;
            areaBar=Instantiate(source.floorBar,panel.transform,false);
            areaBar.name="Area context";
            RegisterRightPanel(areaBar,BuildingPanelRow.Navigation);
            var originals=source.floorBar.GetComponentsInChildren<Button>(true);
            var buttons=areaBar.GetComponentsInChildren<Button>(true);
            Button Copy(Button original)=>buttons[Array.IndexOf(originals,original)];
            var whole=Copy(source.selectHouse);
            var space=Copy(source.nextFloor);
            var furnish=Copy(source.toggleObstructingWalls);
            areaName=whole.GetComponentInChildren<Text>(true);
            areaSpace=space.GetComponentInChildren<Text>(true);
            Caption(furnish,"布置此处");
            whole.onClick.AddListener(()=>
            {
                CloseInventoryPanels(); placing=false;
                SelectNode(activeAreaId);
            });
            space.onClick.AddListener(()=>
            {
                CancelDrag(); ClearSelectionHandles(); CloseInventoryPanels(); placing=false;
                areaIndoors=!areaIndoors;
                SelectedId=null;
                Refresh();
            });
            furnish.onClick.AddListener(()=>OpenPage(areaIndoors ? "indoor-furniture" : "outdoor-furniture"));
        }
    }
}
