using System.Linq;
using PearlTide.Model;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PearlTide.Presentation
{
    public sealed partial class IslandBuildingEditor
    {
        const float TurnSpeed = 90f;
        string heldTurnId;
        float heldDegrees;
        Transform heldLeaf;
        Quaternion leafStartRotation;

        bool CanTurnInScene()
        {
            if (!editing || Session == null || Editors.IsEditing || curveInputFrame == Time.frameCount ||
                HasActivePreview || movingBed || movingChairAnchor || waterDrag || airDrag || ladderHandle != 0 ||
                ordinaryProperties.OutlineEditorOpen || draggedCatalogRail) return false;
            if (placing)
            {
                var definition = FindDefinition(placingId);
                return definition && (definition.PlacementTool == null || definition is BezierStairDefinition) && !definition.HasTag("wall-mounted") &&
                    !HoldingRailing;
            }
            var node = Session.Document.Find(SelectedId);
            if (node is GroupNode) return Session.Document.ItemsIn(node.id).Any();
            return node is SpatialNode && !IsWallMounted(node) && !AnchorsOnly(node);
        }

        internal bool TrySnapRotation()
        {
            if (!CanTurnInScene()) return false;
            var doc = Session.Document;
            string parent = placementParent;
            float yaw;
            if (placing)
            {
                if (string.IsNullOrEmpty(parent) && sceneCamera && IslandPointer.current != null)
                    TryPlacementPose(FindDefinition(placingId), IslandPointer.current.position.ReadValue(), ref parent,
                        out _, out _, out _, out _);
                yaw = CatalogYaw(parent);
            }
            else
            {
                var node = doc.Require(SelectedId);
                parent = node.parentId;
                yaw = node is AreaNode area ? area.heading :
                    node is SpatialNode spatial ? spatial.transform.yaw : doc.ItemsIn(node.id).First().transform.yaw;
            }
            float reference = doc.PlacementHeading(parent) ?? 0f;
            var furniture=placing ? FindDefinition(placingId) as BuildingItemDefinition : SelectedItemDefinition;
            bool gridTurn=furniture && furniture.Footprint(Vector3.one)!=Vector2.zero && UsesRoomGrid(parent);
            if(gridTurn)
            {
                reference=frame.transform.yaw;
                if(placing)yaw=reference+catalogHeading;
            }
            float offset = Mathf.Repeat(yaw - reference, 360f);
            float nearest = Mathf.Floor(offset / 90f + .5f) * 90f;
            float correction = Mathf.DeltaAngle(offset, nearest);
            if (Mathf.Abs(correction) < .0001f) correction += 90f;
            RotateBy(correction,gridTurn);
            return true;
        }

        internal bool TryInsertStairCorner(Vector2 press,Vector2 release) =>
            editing && !placing && Session?.Document.Find(SelectedId) is BezierStairNode stair &&
            HandlerFor(stair) is BezierStairHandler handler && handler.Tool is BezierStairPathTool tool &&
            tool.TryInsertRightAngle(press,release);

        void RotateBy(float degrees,bool gridTurn=false)
        {
            if (Mathf.Abs(degrees) < .0001f) return;
            if (placing) catalogHeading = Mathf.Repeat(catalogHeading + degrees, 360f);
            else
            {
                string id = SelectedId;
                Run(() => Session.Execute("Rotate item", doc => Turn(doc,id,degrees,gridTurn)));
            }
        }

        void Turn(BuildingDocument doc, string id, float degrees,bool gridTurn=false)
        {
            var node = doc.Require(id);
            var pose = doc.World(id);
            if (node is GroupNode) doc.TransformGroup(id,pose.Position,degrees,1f);
            else
            {
                var position=pose.Position;
                // Swap the half-cell offsets on a quarter turn, without accumulating drift.
                if(gridTurn && node is ItemNode item)
                {
                    var size=catalog.Find(item.itemId).Footprint(item.dimensions*pose.Scale);
                    var yaw=pose.Yaw-frame.transform.yaw;
                    var before=GridOffset(size,yaw);
                    var shift=GridOffset(size,yaw+degrees)-before;
                    var q=LocalPoint(frame,position);
                    static bool Aligned(float v)=>Mathf.Abs(v-Pitch*Mathf.Round(v/Pitch))<.001f;
                    if(shift!=Vector2.zero && Aligned(q.x-before.x) && Aligned(q.z-before.y))
                        position+=Quaternion.Euler(0,frame.transform.yaw,0)*new Vector3(shift.x,0,shift.y);
                }
                ApplyPose(doc,node,new WorldPose(position,pose.Yaw + degrees,pose.Scale));
            }
        }

        void BeginHeldTurn()
        {
            heldTurnId = SelectedId;
            heldDegrees = 0f;
            var doc = Session.Document;
            if (doc.Find(SelectedId) is ItemNode item && !item.Has<PassageLandingLink>() && doc.IsIndependentLeaf(SelectedId))
            {
                heldLeaf = SelectedObject;
                if (heldLeaf) leafStartRotation = heldLeaf.rotation;
            }
        }

        void PreviewHeldTurn(float deltaTime)
        {
            heldDegrees = Mathf.Repeat(heldDegrees + TurnSpeed * deltaTime,360f);
            if (heldLeaf)
            {
                heldLeaf.rotation = Quaternion.AngleAxis(heldDegrees,Vector3.up) * leafStartRotation;
                RefreshNetOpening(heldTurnId);
            }
            else
            {
                var preview = Session.Document.Copy();
                Turn(preview,heldTurnId,heldDegrees);
                ResolveBuildingConnections(preview);
                ShowSocketMove(preview,false,dragPathViews,lastDragPreview);
                lastDragPreview = preview;
            }
            RefreshTransformPreviewFields();
        }

        void EndHeldTurn(bool commit)
        {
            if (heldTurnId == null) return;
            string id = heldTurnId;
            heldTurnId = null;
            if (heldLeaf)
            {
                heldLeaf.rotation = leafStartRotation;
                heldLeaf = null;
                RefreshNetOpening(id);
            }
            if (lastDragPreview != null)
            {
                if (Session != null) ShowSocketMove(Session.Document,false,dragPathViews,lastDragPreview);
                ReleaseDragGeometry();
            }
            if (commit && id == SelectedId) RotateBy(Mathf.DeltaAngle(0f,heldDegrees));
        }
    }
}
