using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class HangingChair : SuspendedSeat, IBuildingPlacementTool, ISuspensionView, IVerticalSlide
    {
        Vector3 IVerticalSlide.HandlePosition => Seat;

        void ISuspensionView.BindSupports(BuildingMounts mounts, SuspensionAnchor[] ends)
        {
            if (ends.Length == 1) Bind(mounts.WalkPoint(ends[0],mounts.BuildSpace,false));
        }

        string IBuildingPlacementTool.Hint => GameText.Get("HangingChair.Hint");
        int IBuildingPlacementTool.RequiredSupports => 1;
        void IBuildingPlacementTool.Preview(IslandBuildingEditor editor,Vector2 pointer) => editor.PreviewChair(pointer);
        void IBuildingPlacementTool.Place(IslandBuildingEditor editor,Vector2 pointer,bool repeat) => editor.PlaceSingleMount(pointer,repeat);
        public Transform basket, rope;
        public const float Crown = 1.4f;
        public const float MinimumDrop = Crown + .12f;
        [SerializeField, HideInInspector] WalkMountPoint attachment;
        [SerializeField] Transform suspensionAnchor;
        [SerializeField, HideInInspector] bool bound;
        public override bool Configured => bound;

        protected override void Start()
        {
            if (bound) RefreshShape();
            else if (suspensionAnchor)
                Bind(new WalkMountPoint { support = suspensionAnchor, fixedPoint = suspensionAnchor.position,
                    fallback = suspensionAnchor.position });
            base.Start();
        }
        internal bool MovingAnchor { get; set; }
        internal Vector3 Anchor { get; private set; }
        public float MaximumHeight => attachment.Original.y - MinimumDrop;
        public override string SeatName => GameText.Get("HangingChair.SeatName");
        public override Quaternion RiderRotation => basket.rotation;
        public override Vector3 RiderHips => basket.TransformPoint(new Vector3(0, .29f, .20f));
        protected override Vector2 ProjectPush(Vector3 movement) => new Vector2(movement.x, movement.z);

        public void Bind(WalkMountPoint point)
        {
            attachment = point;
            bound = true;
            RefreshShape();
        }

        void LateUpdate() { if (bound && !MovingAnchor) UpdateSuspension(); }

        protected override void RefreshShape()
        {
            var original = attachment.Original;
            var anchor = attachment.Position;
            Draw(anchor, Mathf.Max(MinimumDrop, original.y - transform.position.y));
        }

        public void Draw(Vector3 anchor, float drop)
        {
            Anchor = anchor;
            var axis = new Vector3(-tilt.y, 0, tilt.x);
            var rotation = axis.sqrMagnitude > 0f ? Quaternion.AngleAxis(tilt.magnitude * Mathf.Rad2Deg, axis) : Quaternion.identity;
            var direction = rotation * Vector3.down;
            pivot =  anchor + direction * drop;
            basket.SetPositionAndRotation(Seat, rotation * transform.rotation);
            var crown = Seat - direction * Crown;
            rope.SetPositionAndRotation((anchor+crown)*.5f, Quaternion.FromToRotation(Vector3.up, -direction));
            var scale = transform.lossyScale;
            rope.localScale = new Vector3(.025f / scale.x, (drop-Crown)*.5f / scale.y, .025f / scale.z);
        }
    }
}
