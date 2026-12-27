using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using PearlTide.Model;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using System.Linq;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    internal sealed class BuildRailingPlacementController
    {
        readonly IslandBuildingEditor _owner;
        internal BuildRailingPlacementController(IslandBuildingEditor _owner) => this._owner = _owner;

        internal bool CatalogRailOverWorld(PointerEventData pointer) => _owner.sceneCamera && _owner.sceneCamera.pixelRect.Contains(pointer.position) &&
            pointer.pointerCurrentRaycast.module is not GraphicRaycaster && !_owner.PointerInsideHandbook(pointer.position);

        internal void PreviewCatalogRailDrag()
        {
            var pointer = _owner.railPointer;
            var canvas = (RectTransform)_owner.draggedRailIcon.transform.parent;
            if (RectTransformUtility.ScreenPointToWorldPointInRectangle(canvas,pointer.position,pointer.pressEventCamera,out var world))
                _owner.draggedRailIcon.rectTransform.position = world;
            bool snapped = false;
            if (CatalogRailOverWorld(pointer) && _owner.PlacementPreviewFeature.TryPlacementEdge(_owner.draggedCatalogRail,pointer.position,out _,out var edge,out var range))
            {
                _owner.HighlightRailingEdge(edge,range);
                snapped = true;
            }
            _owner.draggedRailIcon.enabled = !snapped;
        }
        internal void ToggleRailingMode(IslandBuildingEditor.RailingPlacement mode)
        {
            _owner.railingMode = _owner.railingMode == mode ? IslandBuildingEditor.RailingPlacement.Single : mode;
            _owner.status.text = "";
            _owner.Refresh();
        }

        internal void PlaceRailingOnEdge(BuildingDefinition style, BuildingNode host, SnapCurveEdge edge, Vector2 range, string parent)
        {
            if (!_owner.Available(style))
            {
                return;
            }
            bool flag = _owner.draggedCatalogRail == style;
            bool continuous = !flag && _owner.railingMode == IslandBuildingEditor.RailingPlacement.AlongEdges;
            BoardwalkNode existing = _owner.Session.Document.nodes.OfType<BoardwalkNode>().FirstOrDefault((BoardwalkNode rail) => rail.curve is OffsetBezierPath { fittedToEdge: not false } offsetBezierPath && offsetBezierPath.edgeHostId == host.id && offsetBezierPath.edgeKey == edge.Key && Mathf.Approximately(offsetBezierPath.edgeFrom, range.x) && Mathf.Approximately(offsetBezierPath.edgeTo, range.y));
            if (existing != null && continuous)
            {
                return;
            }
            string placedId = existing?.id;
            bool flag2 = existing != null && existing.definitionId == style.id;
            if (!flag2)
            {
                _owner.Session.Execute((existing == null) ? GameText.Get("IslandBuildingEditor.RailingPlacement.PlaceRailingOnEdge") : GameText.Get("IslandBuildingEditor.ReplaceNode"), delegate(BuildingDocument doc)
                {
                    if (existing != null)
                    {
                        BoardwalkNode boardwalkNode = (BoardwalkNode)doc.Require(existing.id);
                        boardwalkNode.definitionId = style.id;
                    }
                    else
                    {
                        BuildingNode buildingNode = doc.Require(host.id);
                        BuildingDefinition buildingDefinition = _owner.DefinitionForNode(buildingNode);
                        PathAnchorResolver resolver = _owner.CreateAnchorResolver(doc);
                        SnapCurveEdge snapCurveEdge = buildingDefinition.edgeProvider.Edges(doc, buildingNode, buildingDefinition, resolver).First((SnapCurveEdge e) => e.Key == edge.Key);
                        if(_owner.Session.Document.Find(parent) is HouseNode house)
                            parent=_owner.FloorForSupport(house,buildingNode)?.id ?? _owner.Session.Document.Children(house.id).OfType<HouseFloorNode>().FirstOrDefault(f=>f.index==HouseFloorNode.OutdoorIndex)?.id;
                        var fallbackParent = continuous || string.IsNullOrEmpty(parent) ? buildingNode.parentId : parent;
                        var railing = snapCurveEdge.Fit(style, buildingNode.id, fallbackParent, range);
                        if (SpecialNodeCodecs.Find(buildingNode.Type)?.AcceptsChild(buildingNode, railing) == true)
                            railing.parentId = buildingNode.id;
                        doc.nodes.Add(railing);
                        buildingDefinition.edgeProvider.AfterPlacement(doc, resolver);
                        placedId = railing.id;
                    }
                });
            }
            _owner.ToolsFeature.RememberPlacedItem(style.id);
            if (continuous || (existing != null && (flag || _owner.HandbookOpen)))
            {
                if (flag2)
                {
                    _owner.status.text = GameText.Get("IslandBuildingEditor.RailingPlacement.PlaceRailingOnEdge.2");
                }
                return;
            }
            _owner.placing = false;
            if (!_owner.HandbookOpen)
            {
                _owner.ToolsFeature.CloseInventoryPanels();
            }
            _owner.SelectNode(placedId);
            if (existing == null && _owner.SelectedId == placedId)
            {
                _owner.ActiveCurve?.Tool.SelectLastEndpoint();
            }
        }
    }
}
