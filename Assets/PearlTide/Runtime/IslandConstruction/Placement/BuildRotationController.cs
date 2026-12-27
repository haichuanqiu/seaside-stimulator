using System.Linq;
using PearlTide.Model;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PearlTide.Presentation
{
    internal sealed class BuildRotationController
    {
        readonly IslandBuildingEditor _owner;
        internal BuildRotationController(IslandBuildingEditor _owner) => this._owner = _owner;

        internal const float TurnSpeed = 90f;
        string heldTurnId;
        internal bool Active => heldTurnId != null;

        internal bool UpdateHeldTurn(Keyboard keyboard)
        {
            if (!Active) return false;
            bool cancel = !_owner.editing || _owner.placing || _owner.SelectedId != heldTurnId ||
                          _owner.Editors.IsEditing || keyboard == null || keyboard.escapeKey.wasPressedThisFrame;
            if (cancel || !keyboard.tKey.isPressed) EndHeldTurn(!cancel);
            else PreviewHeldTurn(Time.unscaledDeltaTime);
            return true;
        }

        float heldDegrees;
        Transform heldLeaf;
        Quaternion leafStartRotation;

        internal bool CanTurnInScene()
        {
            if (!_owner.editing || _owner.Session == null || _owner.Editors.IsEditing || _owner.curveInputFrame == Time.frameCount ||
                _owner.HasActivePreview || _owner.Handles.Active || _owner.ItemShapesFeature.Dragging ||
                _owner.ordinaryProperties.OutlineEditorOpen || _owner.draggedCatalogRail) return false;
            if (_owner.placing)
            {
                var definition = _owner.FindDefinition(_owner.placingId);
                return definition && (definition.PlacementTool == null || definition is BezierStairDefinition) && !definition.HasTag("wall-mounted") &&
                    !_owner.HoldingRailing;
            }
            var node = _owner.Session.Document.Find(_owner.SelectedId);
            if (node is GroupNode) return _owner.Session.Document.ItemsIn(node.id).Any();
            return node is SpatialNode && !_owner.IsWallMounted(node) && !_owner.AnchorsOnly(node);
        }

        internal void RotateBy(float degrees,bool gridTurn=false)
        {
            if (Mathf.Abs(degrees) < .0001f) return;
            if (_owner.placing) _owner.catalogHeading = Mathf.Repeat(_owner.catalogHeading + degrees, 360f);
            else
            {
                string id = _owner.SelectedId;
                _owner.Run(() => _owner.Session.Execute("Rotate item", doc => Turn(doc,id,degrees,gridTurn)));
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
                    var size=_owner.catalog.Find(item.itemId).Footprint(item.dimensions*pose.Scale);
                    var yaw=pose.Yaw-_owner.frame.transform.yaw;
                    var before=IslandBuildingEditor.GridOffset(size,yaw);
                    var shift=IslandBuildingEditor.GridOffset(size,yaw+degrees)-before;
                    var q=IslandBuildingEditor.LocalPoint(_owner.frame,position);
                    static bool Aligned(float v)=>Mathf.Abs(v-IslandBuildingEditor.Pitch*Mathf.Round(v/IslandBuildingEditor.Pitch))<.001f;
                    if(shift!=Vector2.zero && Aligned(q.x-before.x) && Aligned(q.z-before.y))
                        position+=Quaternion.Euler(0,_owner.frame.transform.yaw,0)*new Vector3(shift.x,0,shift.y);
                }
                _owner.ApplyPose(doc,node,new WorldPose(position,pose.Yaw + degrees,pose.Scale));
            }
        }

        internal void BeginHeldTurn()
        {
            heldTurnId = _owner.SelectedId;
            heldDegrees = 0f;
            var doc = _owner.Session.Document;
            if (doc.Find(_owner.SelectedId) is ItemNode item && !item.Has<PassageLandingLink>() && doc.IsIndependentLeaf(_owner.SelectedId))
            {
                heldLeaf = _owner.SelectedObject;
                if (heldLeaf) leafStartRotation = heldLeaf.rotation;
            }
        }

        internal void PreviewHeldTurn(float deltaTime)
        {
            heldDegrees = Mathf.Repeat(heldDegrees + TurnSpeed * deltaTime,360f);
            if (heldLeaf)
            {
                heldLeaf.rotation = Quaternion.AngleAxis(heldDegrees,Vector3.up) * leafStartRotation;
                _owner.RefreshFloorOpening(heldTurnId);
            }
            else
            {
                var preview = _owner.Session.Document.Copy();
                Turn(preview,heldTurnId,heldDegrees);
                _owner.CurveEdgesFeature.ResolveBuildingConnections(preview);
                _owner.ShowSocketMove(preview,false,_owner.dragPathViews,_owner.lastDragPreview);
                _owner.lastDragPreview = preview;
            }
            _owner.ToolsFeature.RefreshTransformPreviewFields();
        }

        internal void EndHeldTurn(bool commit)
        {
            if (heldTurnId == null) return;
            string id = heldTurnId;
            heldTurnId = null;
            if (heldLeaf)
            {
                heldLeaf.rotation = leafStartRotation;
                heldLeaf = null;
                _owner.RefreshFloorOpening(id);
            }
            if (_owner.lastDragPreview != null)
            {
                if (_owner.Session != null) _owner.ShowSocketMove(_owner.Session.Document,false,_owner.dragPathViews,_owner.lastDragPreview);
                _owner.ReleaseDragGeometry();
            }
            if (commit && id == _owner.SelectedId) RotateBy(Mathf.DeltaAngle(0f,heldDegrees));
        }
    }
}
