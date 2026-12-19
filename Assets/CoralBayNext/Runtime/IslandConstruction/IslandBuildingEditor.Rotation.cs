using System.Linq;
using CoralBayNext.Model;
using CoralBayNext.Model.Buildings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CoralBayNext.Presentation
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
                if (string.IsNullOrEmpty(parent) && sceneCamera && Mouse.current != null)
                    TryPlacementPose(FindDefinition(placingId), Mouse.current.position.ReadValue(), ref parent,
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
            float offset = Mathf.Repeat(yaw - reference, 360f);
            float nearest = Mathf.Floor(offset / 90f + .5f) * 90f;
            float correction = Mathf.DeltaAngle(offset, nearest);
            if (Mathf.Abs(correction) < .0001f) correction += 90f;
            RotateBy(correction);
            return true;
        }

        internal bool TryInsertStairCorner(Vector2 press,Vector2 release) =>
            editing && !placing && Session?.Document.Find(SelectedId) is BezierStairNode stair &&
            HandlerFor(stair) is BezierStairHandler handler && handler.Tool is BezierStairPathTool tool &&
            tool.TryInsertRightAngle(press,release);

        void RotateBy(float degrees)
        {
            if (Mathf.Abs(degrees) < .0001f) return;
            if (placing) catalogHeading = Mathf.Repeat(catalogHeading + degrees, 360f);
            else
            {
                string id = SelectedId;
                Run(() => Session.Execute("Rotate item", doc => Turn(doc,id,degrees)));
            }
        }

        void Turn(BuildingDocument doc, string id, float degrees)
        {
            var node = doc.Require(id);
            var pose = doc.World(id);
            if (node is GroupNode) doc.TransformGroup(id,pose.Position,degrees,1f);
            else ApplyPose(doc,node,new WorldPose(pose.Position,pose.Yaw + degrees,pose.Scale));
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
