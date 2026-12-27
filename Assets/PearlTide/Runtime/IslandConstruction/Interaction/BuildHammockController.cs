using System.Collections.Generic;
using UnityEngine.InputSystem;
using PearlTide.Model.Buildings;
using UnityEngine;

namespace PearlTide.Presentation
{
    internal sealed class BuildHammockController : IAnchorTool
    {
        WalkHammock movingBed;
        public bool Active => movingBed;
        readonly IslandBuildingEditor _owner;
        internal BuildHammockController(IslandBuildingEditor _owner) => this._owner = _owner;

        string movingBedId;
        int movingEnd;
        Vector2 startBedPointer;

        bool IsHammock(BuildingNode node) => _owner.DefinitionForNode(node)?.PlacementTool is WalkHammock;

        WalkHammock SelectedHammock()
        {
            if (!_owner.editing || _owner.placing || !_owner.sceneCamera || !IsHammock(_owner.Session?.Document.Find(_owner.SelectedId))) return null;
            return _owner.SelectedObject ? _owner.SelectedObject.GetComponentInChildren<WalkHammock>() : null;
        }

        public void Draw()
        {
            if (Event.current.type != EventType.Repaint) return;
            var bed = SelectedHammock();
            if (!bed) return;
            for (int i = 0; i < 2; i++)
            {
                bool active = movingBed == bed && movingEnd == i;
                CurveScreenHandles.Draw(_owner.sceneCamera, bed.EndPoint(i),
                    active ? new Color(1f,.75f,.2f) : new Color(.3f,1f,.8f), active ? 11f : 9f);
            }
        }

        public bool Begin(Vector2 pointer)
        {
            var bed = SelectedHammock();
            if (!bed) return false;
            float left = CurveScreenHandles.Distance(_owner.sceneCamera, bed.EndPoint(0), pointer);
            float right = CurveScreenHandles.Distance(_owner.sceneCamera, bed.EndPoint(1), pointer);
            if (Mathf.Min(left, right) > 16f) return false;
            movingBed = bed;
            movingBedId = _owner.SelectedId;
            movingEnd = left <= right ? 0 : 1;
            startBedPointer = pointer;
            bed.EditingEnd = true;
            return true;
        }

        public void Cancel()
        {
            if (movingBed)
            {
                movingBed.EditingEnd = false;
                movingBed.Preview(movingBed.ResolvePoint(0), movingBed.ResolvePoint(1));
            }
            movingBed = null;
            movingBedId = null;
        }

        public void Drag()
        {
            var mouse = IslandPointer.current;
            if (movingBedId != _owner.SelectedId || mouse == null || _owner.placing)
            {
                Cancel();
                return;
            }
            var pointer = mouse.position.ReadValue();
            var other = movingBed.ResolvePoint(1-movingEnd);
            Transform support = null;
            Vector3 point = default;
            bool valid = (pointer-startBedPointer).sqrMagnitude >= 16f && _owner.PointerInWorld(pointer) &&
                _owner.PickSupport(pointer, out support, out point, _owner.SelectedObject) && Vector3.Distance(other,point) >= .25f;
            if (valid) movingBed.Preview(movingEnd == 0 ? point : other, movingEnd == 1 ? point : other);
            if (mouse.leftButton.isPressed) return;
            var id = movingBedId;
            int index = movingEnd;
            Cancel();
            if (!valid) return;
            var center = (point+other)*.5f;
            var replacement = _owner.Mounts.DescribeEnd(support,point,center);
            _owner.Run(() => _owner.Session.Execute(GameText.Get("IslandBuildingEditor.Hammock.UpdateHammockAnchor"), doc =>
            {
                var node = (ItemNode)doc.Require(id);
                node.transform.position = center;
                node.RequirePart<SuspensionPart>().ends[index] = replacement;
                node.RequirePart<SuspensionPart>().ends[1-index].worldPoint = other;
                node.RequirePart<SuspensionPart>().ends[1-index].fallback = other-center;
            }));
        }

    }
}
