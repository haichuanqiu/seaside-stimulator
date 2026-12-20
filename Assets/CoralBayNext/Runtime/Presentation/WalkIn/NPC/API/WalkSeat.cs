using UnityEngine;

namespace CoralBayNext.Presentation
{
    public abstract class WalkSeat : ExclusiveWalkFacility
    {
        internal override Quaternion UseRotation => RiderRotation;
        internal override Vector3? HipAnchor => RiderHips;
        public Vector3 Seat => UsePosition;
        public virtual Quaternion RiderRotation => Quaternion.LookRotation(Direction, transform.up);
        public virtual Vector3 RiderHips => Seat + RiderRotation * Vector3.up * .16f;
        public abstract string SeatName { get; }
        public override WalkMotion Motion => WalkMotion.Sit;
        public override string UseName => SeatName;
        public override string UseAction => Motion == WalkMotion.Lie || Motion == WalkMotion.Recline ? GameText.Get("WalkSeat.UseAction") : GameText.Get("WalkSeat.UseAction.2");
    }
}
