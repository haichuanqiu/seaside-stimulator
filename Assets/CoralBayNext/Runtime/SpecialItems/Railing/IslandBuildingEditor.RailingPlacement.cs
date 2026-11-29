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
                else status.text = "拖到栈道或露台边缘，亮起后松开。";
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
            RailingPlacement.AlongEdges => $"{HeldItemDefinition.displayName} · 点击空边，或拖到空边松开 · Esc 收起",
            RailingPlacement.Free => "点击起点，再点击终点 · Esc 取消",
            _ => "点亮起的边铺一段，点地面自由画线"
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

        void PlaceRailingOnEdge(BuildingDefinition style, BuildingNode host, SnapCurveEdge edge, Vector2 range, string parent)
        {
            if (!Available(style)) return;
            bool fromBook = draggedCatalogRail == style;
            bool continuous = !fromBook && railingMode == RailingPlacement.AlongEdges;
            var existing = Session.Document.nodes.OfType<BoardwalkNode>().FirstOrDefault(rail =>
                rail.curve is OffsetBezierPath { fittedToEdge:true } fit && fit.edgeHostId == host.id &&
                fit.edgeKey == edge.Key && Mathf.Approximately(fit.edgeFrom,range.x) && Mathf.Approximately(fit.edgeTo,range.y));
            if (existing != null && continuous) return;
            string placedId = existing?.id;
            if (existing == null || existing.definitionId != style.id)
            {
                Session.Execute(existing == null ? "沿边放置栏杆" : "更换栏杆", doc =>
                {
                    if (existing != null)
                    {
                        var rail = (BoardwalkNode)doc.Require(existing.id);
                        rail.definitionId = style.id;
                        rail.name = style.displayName;
                        return;
                    }
                    var target = doc.Require(host.id);
                    var hostType = DefinitionForNode(target);
                    var resolver = CreateAnchorResolver(doc);
                    var currentEdge = hostType.edgeProvider.Edges(doc,target,hostType,resolver).First(e => e.Key == edge.Key);
                    var attachParent = target is HouseBlockNode or ItemNode { HasEditableOutline:true } ? target.id :
                        continuous || string.IsNullOrEmpty(parent) ? target.parentId : parent;
                    var path = currentEdge.Fit(style,target.id,attachParent,range);
                    doc.nodes.Add(path);
                    hostType.edgeProvider.AfterPlacement(doc,resolver);
                    placedId = path.id;
                });
            }
            RememberPlacedItem(style.id);
            if (continuous || fromBook || HandbookOpen)
            {
                status.text = existing == null ? "已铺一段 · 可撤销" : existing.definitionId == style.id ?
                    "这段已有同款栏杆。" : "已更换栏杆 · 可撤销";
                return;
            }
            placing = false;
            CloseInventoryPanels();
            SelectNode(placedId);
        }
    }
}
