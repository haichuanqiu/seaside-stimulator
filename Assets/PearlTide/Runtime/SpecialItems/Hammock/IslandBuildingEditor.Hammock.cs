using System.Collections.Generic;
using UnityEngine.InputSystem;
using PearlTide.Model.Buildings;
using UnityEngine;

namespace PearlTide.Presentation
{
    public sealed partial class IslandBuildingEditor
    {
        SuspensionAnchor[] pendingHammockEnds;
        Transform firstSupport;
        Vector3 firstLocal;
        WalkHammock hammockPreview;
        GameObject suspensionPreview;

        T CreateSuspensionPreview<T>() where T : Component
        {
            var definition = (BuildingItemDefinition)HeldItemDefinition;
            suspensionPreview = Instantiate(definition.prefab);
            foreach (var collider in suspensionPreview.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;
            return suspensionPreview.GetComponentInChildren<T>(true);
        }


        WalkHammock movingBed;
        string movingBedId;
        int movingEnd;
        Vector2 startBedPointer;

        bool IsHammock(BuildingNode node) => DefinitionForNode(node)?.PlacementTool is WalkHammock;

        WalkHammock SelectedHammock()
        {
            if (!editing || placing || !sceneCamera || !IsHammock(Session?.Document.Find(SelectedId))) return null;
            return SelectedObject ? SelectedObject.GetComponentInChildren<WalkHammock>() : null;
        }

        void DrawHammockHandles()
        {
            if (Event.current.type != EventType.Repaint) return;
            var bed = SelectedHammock();
            if (!bed) return;
            for (int i = 0; i < 2; i++)
            {
                bool active = movingBed == bed && movingEnd == i;
                CurveScreenHandles.Draw(sceneCamera, bed.EndPoint(i),
                    active ? new Color(1f,.75f,.2f) : new Color(.3f,1f,.8f), active ? 11f : 9f);
            }
        }

        bool BeginHammockHandle(Vector2 pointer)
        {
            var bed = SelectedHammock();
            if (!bed) return false;
            float left = CurveScreenHandles.Distance(sceneCamera, bed.EndPoint(0), pointer);
            float right = CurveScreenHandles.Distance(sceneCamera, bed.EndPoint(1), pointer);
            if (Mathf.Min(left, right) > 16f) return false;
            movingBed = bed;
            movingBedId = SelectedId;
            movingEnd = left <= right ? 0 : 1;
            startBedPointer = pointer;
            bed.EditingEnd = true;
            return true;
        }

        void CancelHammockAnchor()
        {
            if (movingBed)
            {
                movingBed.EditingEnd = false;
                movingBed.Preview(movingBed.ResolvePoint(0), movingBed.ResolvePoint(1));
            }
            movingBed = null;
            movingBedId = null;
        }

        void UpdateHammockAnchor()
        {
            var mouse = IslandPointer.current;
            if (movingBedId != SelectedId || mouse == null || placing)
            {
                CancelHammockAnchor();
                return;
            }
            var pointer = mouse.position.ReadValue();
            var other = movingBed.ResolvePoint(1-movingEnd);
            Transform support = null;
            Vector3 point = default;
            bool valid = (pointer-startBedPointer).sqrMagnitude >= 16f && PointerInWorld(pointer) &&
                PickSurface(pointer, out support, out point, SelectedObject) && Vector3.Distance(other,point) >= .25f;
            if (valid) movingBed.Preview(movingEnd == 0 ? point : other, movingEnd == 1 ? point : other);
            if (mouse.leftButton.isPressed) return;
            var id = movingBedId;
            int index = movingEnd;
            CancelHammockAnchor();
            if (!valid) return;
            var center = (point+other)*.5f;
            var replacement = Mounts.DescribeEnd(support,point,center);
            Run(() => Session.Execute(GameText.Get("IslandBuildingEditor.Hammock.UpdateHammockAnchor"), doc =>
            {
                var node = (ItemNode)doc.Require(id);
                node.transform.position = center;
                node.RequirePart<SuspensionPart>().ends[index] = replacement;
                node.RequirePart<SuspensionPart>().ends[1-index].worldPoint = other;
                node.RequirePart<SuspensionPart>().ends[1-index].fallback = other-center;
            }));
        }

        bool PickSurface(Vector2 pointer, out Transform support, out Vector3 point, Transform exclude = null) =>
            PickSurface(sceneCamera.ScreenPointToRay(pointer),out support,out point,exclude);

        bool PickSurface(Ray ray, out Transform support, out Vector3 point, Transform exclude = null) =>
            Mounts.Pick(ray, exclude, out support, out point);

        internal void PickHammockEnd(Vector2 pointer, bool repeat)
        {
            if (!PickSurface(pointer, out var support, out var point)) return;
            if (!firstSupport)
            {
                firstSupport = support;
                firstLocal = support.InverseTransformPoint(point);
                status.text = GameText.Get("IslandBuildingEditor.Hammock.PickHammockEnd");
                return;
            }
            var first = firstSupport.TransformPoint(firstLocal);
            if (Vector3.Distance(first, point) < .25f)
            {
                status.text = GameText.Get("IslandBuildingEditor.Hammock.PickHammockEnd.2");
                return;
            }
            var center = (first + point) * .5f;
            pendingHammockEnds = new[] { Mounts.DescribeEnd(firstSupport, first, center), Mounts.DescribeEnd(support, point, center) };
            placementParent = Layout.ParentForMount(support, firstSupport);
            try { Run(() => ContinuePlacement(center, 0, repeat)); }
            finally { ClearHammockTool(); }
            if (placing) status.text = GameText.Get("IslandBuildingEditor.Hammock.PickHammockEnd.3");
        }

        internal void DrawHammockPlacement(Vector2 pointer)
        {
            if (!PointerInWorld(pointer) || !PickSurface(pointer, out _, out var point))
            {
                if (suspensionPreview) suspensionPreview.SetActive(false);
                return;
            }
            if (!hammockPreview)
                hammockPreview = CreateSuspensionPreview<WalkHammock>();
            suspensionPreview.SetActive(true);
            var first = firstSupport ? firstSupport.TransformPoint(firstLocal) : point - Vector3.right * .09f;
            hammockPreview.Preview(first, firstSupport ? point : point + Vector3.right * .09f);
        }

        void ClearHammockTool()
        {
            if (suspensionPreview)
            {
                suspensionPreview.SetActive(false);
                Destroy(suspensionPreview);
                suspensionPreview = null;
            }
            chairPreview = null;
            hammockPreview = null;
            firstSupport = null;
            pendingHammockEnds = null;
        }
    }
}
