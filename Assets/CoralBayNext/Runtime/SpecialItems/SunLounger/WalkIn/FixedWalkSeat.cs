using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class FixedWalkSeat : WalkSeat, IWalkFacilityAim
    {
        public string seatNameKey = "seat.lounger";
        private string seatName => GameText.Get(seatNameKey);
        [SerializeField] Vector3 localSeat = new Vector3(0, .49f, .14f);
        [SerializeField] Vector2 surfaceSize = new Vector2(.9f, 2.3f);
        [SerializeField] float backAngle = 30f;
        BoxCollider aimArea;
        public override string SeatName => seatName;
        public override Vector3 UsePosition => transform.TransformPoint(localSeat);
        public override Vector3 Direction => -transform.forward;
        public override WalkMotion Motion => WalkMotion.Lie;
        // The shared lying pose raises the torso 13 degrees above horizontal.
        public override Quaternion RiderRotation => base.RiderRotation * Quaternion.Euler(backAngle - 13f, 0, 0);
        public override Vector3 RiderHips => UsePosition + transform.up * .13f;
        public override float Reach => Mathf.Max(base.Reach,
            transform.TransformVector(Vector3.right * surfaceSize.x * .5f).magnitude + .55f);
        internal override int ApproachPairs => 2;
        public override Vector3 Approach(int side)
        {
            var axis = Mathf.Abs(side) == 1 ? Vector3.right : Vector3.forward;
            float halfSize = Mathf.Abs(side) == 1 ? surfaceSize.x * .5f : surfaceSize.y * .5f;
            return transform.TransformPoint(axis * (Mathf.Sign(side) * halfSize))
                + transform.TransformDirection(axis) * (Mathf.Sign(side) * .24f);
        }

        protected override bool RouteToApproach(IslandResident actor, Vector3 point) =>
            IslandResidents.Sample(point, .65f, out var feet) &&
            Mathf.Abs(feet.y - UsePosition.y) < .75f && Vector3.Distance(feet, UsePosition) <= Reach &&
            actor.Route(feet, .25f);

        void Awake()
        {
            aimArea = gameObject.AddComponent<BoxCollider>();
            aimArea.isTrigger = true;
            aimArea.center = Vector3.up * localSeat.y;
            aimArea.size = new Vector3(surfaceSize.x, .12f, surfaceSize.y);
        }
        bool IWalkFacilityAim.RaycastUseArea(Ray ray, float limit, out RaycastHit hit) =>
            aimArea.Raycast(ray, out hit, limit);
    }
}
