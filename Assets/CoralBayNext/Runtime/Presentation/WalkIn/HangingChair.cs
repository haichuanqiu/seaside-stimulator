using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class HangingChair : SuspendedSeat
    {
        public Transform basket, rope;
        public const float Crown = 1.4f;
        public const float MinimumDrop = Crown + .12f;
        Transform support, islandSpace;
        HammockEnd attachment;
        bool bound;
        internal bool MovingAnchor { get; set; }
        internal Vector3 Anchor { get; private set; }
        public float MaximumHeight => islandSpace.TransformPoint(attachment.fallback).y - MinimumDrop;
        public override string SeatName => "秋千";
        protected override Vector2 ProjectPush(Vector3 movement) => new Vector2(movement.x, movement.z);

        public void Bind(IslandBuildingEditor editor, ItemNode node) => Bind(editor.Mounts,node);

        internal void Bind(BuildingMounts mounts, ItemNode node)
        {
            if (node.hammockEnds == null || node.hammockEnds.Length != 1) return;
            attachment = node.hammockEnds[0];
            islandSpace = mounts.BuildSpace;
            support = mounts.ResolveEnd(attachment);
            bound = true;
            RefreshShape();
        }

        void LateUpdate() { if (bound && !MovingAnchor) UpdateSuspension(); }

        protected override void RefreshShape()
        {
            var original = islandSpace.TransformPoint(attachment.fallback);
            var anchor = support ? support.TransformPoint(attachment.localPoint) : original;
            Draw(anchor, Mathf.Max(MinimumDrop, original.y - transform.position.y));
        }

        public void Draw(Vector3 anchor, float drop)
        {
            Anchor = anchor;
            var axis = new Vector3(-tilt.y, 0, tilt.x);
            var rotation = axis.sqrMagnitude > 0f ? Quaternion.AngleAxis(tilt.magnitude * Mathf.Rad2Deg, axis) : Quaternion.identity;
            var direction = rotation * Vector3.down;
            Seat = anchor + direction * drop;
            basket.SetPositionAndRotation(Seat, rotation * transform.rotation);
            var crown = Seat - direction * Crown;
            rope.SetPositionAndRotation((anchor+crown)*.5f, Quaternion.FromToRotation(Vector3.up, -direction));
            var scale = transform.lossyScale;
            rope.localScale = new Vector3(.025f / scale.x, (drop-Crown)*.5f / scale.y, .025f / scale.z);
        }
    }
}
