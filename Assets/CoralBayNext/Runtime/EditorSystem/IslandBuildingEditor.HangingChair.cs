using CoralBayNext.Model;
using CoralBayNext.Model.Buildings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CoralBayNext.Presentation
{
    public sealed partial class IslandBuildingEditor
    {
        HangingChair chairPreview;


        HangingChair movingChairAnchor;
        string movingChairId;
        Vector2 startChairPointer;
        float movingDrop;

        static bool IsChair(BuildingNode node) => node is ItemNode item && item.itemId == "hanging-chair";

        HangingChair SelectedChair()
        {
            if (!editing || placing || !sceneCamera || !IsChair(Session?.Document.Find(SelectedId))) return null;
            return SelectedObject ? SelectedObject.GetComponentInChildren<HangingChair>() : null;
        }

        void DrawChairHandles()
        {
            if (Event.current.type != EventType.Repaint) return;
            var chair = SelectedChair();
            if (!chair) return;
            CurveScreenHandles.Draw(sceneCamera, chair.Anchor, new Color(.3f, 1f, .8f), 9f);
            objectHeight.Draw(sceneCamera,chair.Seat,dragging && raisingObject);
            CurveScreenHandles.Draw(sceneCamera, chair.Seat, new Color(1f, .75f, .2f), 9f);
        }

        bool BeginChairHandle(Vector2 pointer)
        {
            var chair = SelectedChair();
            if (!chair) return false;
            float top = CurveScreenHandles.Distance(sceneCamera, chair.Anchor, pointer);
            float bottom = CurveScreenHandles.Distance(sceneCamera, chair.Seat, pointer);
            if (Mathf.Min(top, bottom) > 16f) return false;
            if (bottom < top)
            {
                BeginDrag(SelectedId, pointer);
                return true;
            }
            movingChairAnchor = chair;
            movingChairId = SelectedId;
            movingDrop = Vector3.Distance(chair.Anchor, chair.Seat);
            chair.MovingAnchor = true;
            startChairPointer = pointer;
            return true;
        }

        void CancelChairAnchor()
        {
            if (movingChairAnchor) movingChairAnchor.MovingAnchor = false;
            movingChairAnchor = null;
            movingChairId = null;
        }

        void UpdateChairAnchor()
        {
            var mouse = Mouse.current;
            if (movingChairId != SelectedId || mouse == null || placing)
            {
                CancelChairAnchor();
                return;
            }
            var pointer = mouse.position.ReadValue();
            Transform support = null;
            Vector3 anchor = default;
            bool valid = (pointer-startChairPointer).sqrMagnitude >= 16f && PointerInWorld(pointer) &&
                PickSurface(pointer, out support, out anchor, SelectedObject);
            if (valid) movingChairAnchor.Draw(anchor, movingDrop);
            if (mouse.leftButton.isPressed) return;
            var id = movingChairId;
            CancelChairAnchor();
            if (!valid) return;
            var seat = anchor - Vector3.up * movingDrop;
            var end = Mounts.DescribeEnd(support, anchor, seat);
            end.fallback = content.InverseTransformPoint(anchor);
            Run(() => Session.Execute("移动秋千挂点", doc =>
            {
                var node = (ItemNode)doc.Require(id);
                var pose = doc.World(id);
                node.hammockEnds = new[] { end };
                ApplyPose(doc, node, new WorldPose(seat, pose.Yaw, pose.Scale));
            }));
        }

        bool ChairPose(Vector2 pointer, out Transform support, out Vector3 anchor, out float drop)
        {
            drop = 2.3f;
            return PickSurface(pointer, out support, out anchor) && TryChairDrop(anchor,out drop);
        }

        static bool TryChairDrop(Vector3 anchor, out float drop)
        {
            drop = 2.3f;
            // Probe just clear of the support surface so short branches also see the ground.
            var origin = anchor - Vector3.up * .03f;
            if (Physics.Raycast(origin, Vector3.down, out var floor, 100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                float clearance = anchor.y - floor.point.y;
                if (clearance < HangingChair.MinimumDrop + .25f) return false;
                drop = Mathf.Max(HangingChair.MinimumDrop, clearance - .52f);
            }
            return true;
        }

        void PlaceChair(Vector2 pointer, bool repeat)
        {
            if (!ChairPose(pointer, out var support, out var anchor, out float drop))
            {
                status.text = "请选择下方留有空间的可挂载表面。";
                return;
            }
            var seat = anchor - Vector3.up * drop;
            var end = Mounts.DescribeEnd(support, anchor, seat);
            end.fallback = content.InverseTransformPoint(anchor);
            pendingHammockEnds = new[] { end };
            placementParent = Layout.ParentForMount(support);
            try { Run(() => ContinuePlacement(seat, 0, repeat)); }
            finally { ClearHammockTool(); }
        }

        void PreviewChair(Vector2 pointer)
        {
            if (!PointerInWorld(pointer) || !ChairPose(pointer, out _, out var anchor, out float drop))
            {
                if (chairPreview) chairPreview.gameObject.SetActive(false);
                return;
            }
            if (!chairPreview)
            {
                chairPreview = Instantiate(catalog.Find("hanging-chair").prefab).GetComponent<HangingChair>();
                foreach (var collider in chairPreview.GetComponentsInChildren<Collider>()) collider.enabled = false;
            }
            chairPreview.gameObject.SetActive(true);
            chairPreview.Draw(anchor, drop);
        }
    }
}
