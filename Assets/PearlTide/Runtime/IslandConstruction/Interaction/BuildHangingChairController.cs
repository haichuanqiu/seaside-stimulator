using PearlTide.Model;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PearlTide.Presentation
{
    internal sealed class BuildHangingChairController : IAnchorTool
    {
        HangingChair movingChairAnchor;
        public bool Active => movingChairAnchor;
        readonly IslandBuildingEditor _owner;
        internal BuildHangingChairController(IslandBuildingEditor _owner) => this._owner = _owner;

        string movingChairId;
        Vector2 startChairPointer;
        float movingDrop;

        bool IsChair(BuildingNode node) => _owner.DefinitionForNode(node)?.PlacementTool is HangingChair;

        HangingChair SelectedChair()
        {
            if (!_owner.editing || _owner.placing || !_owner.sceneCamera || !IsChair(_owner.Session?.Document.Find(_owner.SelectedId))) return null;
            return _owner.SelectedObject ? _owner.SelectedObject.GetComponentInChildren<HangingChair>() : null;
        }

        public void Draw()
        {
            if (Event.current.type != EventType.Repaint) return;
            var chair = SelectedChair();
            if (!chair) return;
            CurveScreenHandles.Draw(_owner.sceneCamera, chair.Anchor, new Color(.3f, 1f, .8f), 9f);
            _owner.objectHeight.Draw(_owner.sceneCamera,chair.Seat,_owner.dragging && _owner.raisingObject);
            CurveScreenHandles.Draw(_owner.sceneCamera, chair.Seat, new Color(1f, .75f, .2f), 9f);
        }

        public bool Begin(Vector2 pointer)
        {
            var chair = SelectedChair();
            if (!chair) return false;
            float top = CurveScreenHandles.Distance(_owner.sceneCamera, chair.Anchor, pointer);
            float bottom = CurveScreenHandles.Distance(_owner.sceneCamera, chair.Seat, pointer);
            if (Mathf.Min(top, bottom) > 16f) return false;
            if (bottom < top)
            {
                _owner.BeginDrag(_owner.SelectedId, pointer);
                return true;
            }
            movingChairAnchor = chair;
            movingChairId = _owner.SelectedId;
            movingDrop = Vector3.Distance(chair.Anchor, chair.Seat);
            chair.MovingAnchor = true;
            startChairPointer = pointer;
            return true;
        }

        public void Cancel()
        {
            if (movingChairAnchor) movingChairAnchor.MovingAnchor = false;
            movingChairAnchor = null;
            movingChairId = null;
        }

        public void Drag()
        {
            var mouse = IslandPointer.current;
            if (movingChairId != _owner.SelectedId || mouse == null || _owner.placing)
            {
                Cancel();
                return;
            }
            var pointer = mouse.position.ReadValue();
            Transform support = null;
            Vector3 anchor = default;
            bool valid = (pointer-startChairPointer).sqrMagnitude >= 16f && _owner.PointerInWorld(pointer) &&
                _owner.PickSupport(pointer, out support, out anchor, _owner.SelectedObject);
            if (valid) movingChairAnchor.Draw(anchor, movingDrop);
            if (mouse.leftButton.isPressed) return;
            var id = movingChairId;
            Cancel();
            if (!valid) return;
            var seat = anchor - Vector3.up * movingDrop;
            var end = _owner.Mounts.DescribeEnd(support, anchor, seat);
            end.fallback = _owner.content.InverseTransformPoint(anchor);
            _owner.Run(() => _owner.Session.Execute(GameText.Get("IslandBuildingEditor.HangingChair.UpdateChairAnchor"), doc =>
            {
                var node = (ItemNode)doc.Require(id);
                var pose = doc.World(id);
                node.Ensure<SuspensionPart>().ends = new[] { end };
                _owner.ApplyPose(doc, node, new WorldPose(seat, pose.Yaw, pose.Scale));
            }));
        }
    }
}
