using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using CoralBayNext.Model;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using System.Linq;
using CoralBayNext.Model.Buildings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed partial class IslandBuildingEditor
    {
        enum RailingPlacement { Single, AlongEdges, Free }
        RailingPlacement railingMode;
        BoardwalkDefinition draggedCatalogRail;
        PointerEventData railPointer;
        Image draggedRailIcon;

        internal bool BeginCatalogRailDrag(BoardwalkDefinition style, PointerEventData pointer)
        {
            if (!editing || (placing && !HoldingRailing) || !inventoryPanel.activeInHierarchy || draggedCatalogRail ||
                !Available(style) || !catalogAllowsDrop || (Editors.IsEditing && !HandbookOpen)) return false;
            inventoryScroll.StopMovement();
            draggedCatalogRail = style;
            railPointer = pointer;
            var canvas = inventoryPanel.GetComponentInParent<Canvas>().rootCanvas;
            draggedRailIcon = new GameObject("Dragged railing",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            draggedRailIcon.rectTransform.SetParent(canvas.transform,false);
            draggedRailIcon.rectTransform.sizeDelta = new Vector2(40,40);
            draggedRailIcon.sprite = style.icon;
            draggedRailIcon.preserveAspect = true;
            draggedRailIcon.raycastTarget = false;
            return true;
        }

        bool CatalogRailOverWorld(PointerEventData pointer) => sceneCamera && sceneCamera.pixelRect.Contains(pointer.position) &&
            pointer.pointerCurrentRaycast.module is not GraphicRaycaster && !PointerInsideHandbook(pointer.position);

        void PreviewCatalogRailDrag()
        {
            var pointer = railPointer;
            var canvas = (RectTransform)draggedRailIcon.transform.parent;
            if (RectTransformUtility.ScreenPointToWorldPointInRectangle(canvas,pointer.position,pointer.pressEventCamera,out var world))
                draggedRailIcon.rectTransform.position = world;
            bool snapped = false;
            if (CatalogRailOverWorld(pointer) && TryPlacementEdge(draggedCatalogRail,pointer.position,out _,out var edge,out var range))
            {
                HighlightRailingEdge(edge,range);
                snapped = true;
            }
            draggedRailIcon.enabled = !snapped;
        }

        internal void EndCatalogRailDrag(PointerEventData pointer)
        {
            if (railPointer != pointer) return;
            try
            {
                if (!editing || !inventoryPanel.activeInHierarchy || !CatalogRailOverWorld(pointer)) return;
                if (TryPlacementEdge(draggedCatalogRail,pointer.position,out var host,out var edge,out var range))
                    Run(() => PlaceRailingOnEdge(draggedCatalogRail,host,edge,range,null));
                else status.text = GameText.Get("IslandBuildingEditor.RailingPlacement.EndCatalogRailDrag");
            }
            finally { CancelCatalogRailDrag(); }
        }

        internal void CancelCatalogRailDrag()
        {
            if (draggedRailIcon)
            {
                draggedRailIcon.gameObject.SetActive(false);
                Destroy(draggedRailIcon.gameObject);
            }
            if (draggedCatalogRail && railingEdge) railingEdge.enabled = false;
            draggedRailIcon = null;
            draggedCatalogRail = null;
            railPointer = null;
        }
        bool HoldingRailing => placing && catalog.FindDefinition(placingId) is BoardwalkDefinition { curveKind: BezierPathKind.Offset };
        void ToggleRailingMode(RailingPlacement mode)
        {
            railingMode = railingMode == mode ? RailingPlacement.Single : mode;
            status.text = "";
            Refresh();
        }

        string RailingHint => railingMode switch
        {
            RailingPlacement.AlongEdges => GameText.Format("IslandBuildingEditor.RailingPlacement.RailingHint", HeldItemDefinition.displayName),
            RailingPlacement.Free => GameText.Get("IslandBuildingEditor.RailingPlacement.RailingHint.2"),
            _ => GameText.Get("IslandBuildingEditor.RailingPlacement.RailingHint.3")
        };

        static bool TryOpenRailingRange(BuildingDocument doc,string hostId,string edgeKey,float t,ref Vector2 range)
        {
            foreach (var node in doc.nodes)
            {
                if (node is not BoardwalkNode { curve: OffsetBezierPath { fittedToEdge: true } fit } ||
                    fit.edgeHostId != hostId || fit.edgeKey != edgeKey) continue;
                if (t < fit.edgeFrom) range.y = Mathf.Min(range.y,fit.edgeFrom);
                else if (t > fit.edgeTo) range.x = Mathf.Max(range.x,fit.edgeTo);
                else return false;
            }
            return range.y - range.x > .0001f;
        }

        private void PlaceRailingOnEdge(BuildingDefinition style, BuildingNode host, SnapCurveEdge edge, Vector2 range, string parent)
        {
            if (!Available(style))
            {
                return;
            }
            bool flag = draggedCatalogRail == style;
            bool continuous = !flag && railingMode == RailingPlacement.AlongEdges;
            BoardwalkNode existing = Session.Document.nodes.OfType<BoardwalkNode>().FirstOrDefault((BoardwalkNode rail) => rail.curve is OffsetBezierPath { fittedToEdge: not false } offsetBezierPath && offsetBezierPath.edgeHostId == host.id && offsetBezierPath.edgeKey == edge.Key && Mathf.Approximately(offsetBezierPath.edgeFrom, range.x) && Mathf.Approximately(offsetBezierPath.edgeTo, range.y));
            if (existing != null && continuous)
            {
                return;
            }
            string placedId = existing?.id;
            bool flag2 = existing != null && existing.definitionId == style.id;
            if (!flag2)
            {
                Session.Execute((existing == null) ? GameText.Get("IslandBuildingEditor.RailingPlacement.PlaceRailingOnEdge") : GameText.Get("IslandBuildingEditor.ReplaceNode"), delegate(BuildingDocument doc)
                {
                    if (existing != null)
                    {
                        BoardwalkNode boardwalkNode = (BoardwalkNode)doc.Require(existing.id);
                        boardwalkNode.definitionId = style.id;
                    }
                    else
                    {
                        BuildingNode buildingNode = doc.Require(host.id);
                        BuildingDefinition buildingDefinition = DefinitionForNode(buildingNode);
                        PathAnchorResolver resolver = CreateAnchorResolver(doc);
                        SnapCurveEdge snapCurveEdge = buildingDefinition.edgeProvider.Edges(doc, buildingNode, buildingDefinition, resolver).First((SnapCurveEdge e) => e.Key == edge.Key);
                        if(Session.Document.Find(parent) is HouseNode house)
                            parent=FloorForSupport(house,buildingNode)?.id ?? Session.Document.Children(house.id).OfType<HouseFloorNode>().FirstOrDefault(f=>f.index==HouseFloorNode.OutdoorIndex)?.id;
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
            RememberPlacedItem(style.id);
            if (continuous || (existing != null && (flag || HandbookOpen)))
            {
                if (flag2)
                {
                    status.text = GameText.Get("IslandBuildingEditor.RailingPlacement.PlaceRailingOnEdge.2");
                }
                return;
            }
            placing = false;
            if (!HandbookOpen)
            {
                CloseInventoryPanels();
            }
            SelectNode(placedId);
            if (existing == null && SelectedId == placedId)
            {
                ActiveCurve?.Tool.SelectLastEndpoint();
            }
        }
    }
}
