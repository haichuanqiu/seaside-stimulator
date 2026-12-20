using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class FloatSeat : WalkSeat, IWalkFacilityAim
    {
        WalkFloatingProp prop;
        BoxCollider hitArea;
        float phase, duration;
        bool Ring => prop.seating == WalkFloatingProp.Seating.Ring;
        public override bool Configured => prop && prop.Floating;
        internal override void ApplyPose(WalkAvatar avatar, Quaternion facing, WalkMotion motion)
        {
            if (motion == WalkMotion.FloatRing) avatar.PoseFloatRing(facing);
        }
        public override string SeatName => Ring ? GameText.Get("FloatSeat.SeatName") : GameText.Get("FloatSeat.SeatName.2");
        public override string UseAction => Ring ? GameText.Get("FloatSeat.UseAction") : GameText.Get("WalkSeat.UseAction");
        public override string Controls => GameText.Get("FloatSeat.Controls");
        public override WalkMotion Motion => Ring ? WalkMotion.FloatRing : WalkMotion.Lie;
        public override Quaternion RiderRotation => Quaternion.LookRotation(Direction, transform.up);
        public override Vector3 Direction => Ring ? transform.forward : -transform.forward;
        public override Vector3 UsePosition => transform.position;
        public override Vector3 RiderHips => transform.TransformPoint(Ring ? Vector3.down * .24f : new Vector3(0,.32f,-.06f));
        public override float VisitDuration => duration;
        public override Vector3 Approach(int side) => transform.TransformPoint(new Vector3(
            Ring ? side * .85f : Mathf.Sign(transform.localPosition.x) * .82f, 0, 0));
        public override Vector3? ResidentExit => Approach(1) - Vector3.up * WalkWater.SurfaceFloatDepth;

        internal void Initialize(WalkFloatingProp owner)
        {
            prop = owner;
            hitArea = gameObject.AddComponent<BoxCollider>();
            hitArea.isTrigger = true;
            hitArea.center = Vector3.up * .1f;
            hitArea.size = Ring ? new Vector3(1.1f,.42f,1.1f) : new Vector3(.75f,.42f,2.45f);
        }

        public override Vector3? PlayerExit => ResidentExit;
        bool IWalkFacilityAim.RaycastUseArea(Ray ray, float limit, out RaycastHit hit) => hitArea.Raycast(ray, out hit, limit);
        public override float AttractionForAge(ResidentAge age) => prop ? attraction * prop.AttractionForAge(age) : base.AttractionForAge(age);
        protected override void OnBegin()
        {
            phase = Random.Range(0f, Mathf.PI * 2);
            duration = Ring ? Random.Range(10f,18f) : Random.Range(16f,28f);
        }
        public override Vector3 ResidentInput(float elapsed)
        {
            if (!Ring) return Vector3.zero;
            float angle = phase + elapsed * .38f;
            return new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle)) * Mathf.Clamp01(Mathf.Sin(elapsed * .8f) + .4f);
        }
        protected override bool Advance(Vector3 input, float dt)
        {
            if (!Configured) return true;
            if (dt > 0) prop.Paddle(input);
            return false;
        }
        protected override bool RouteToApproach(IslandResident actor, Vector3 point)
        {
            return IslandResidents.Sample(point, 2f, out var feet) && Vector3.Distance(feet, UsePosition) < Reach &&
                actor.Route(feet, .3f);
        }
    }
}
