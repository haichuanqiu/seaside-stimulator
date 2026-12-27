using UnityEngine;

namespace PearlTide.Presentation
{
    public abstract class WalkSeat : ExclusiveWalkFacility
    {
        // The shore player shares reservations with walk mode and residents.
        public static void NearbySeats(Component rider, Vector3 feet, System.Collections.Generic.List<WalkSeat> results)
        {
            results.Clear();
            foreach(var item in Items)
                if(item is WalkSeat seat && seat && seat.CanSit(rider,feet))results.Add(seat);
        }
        internal bool Reserved => User;
        public bool CanSit(Component rider, Vector3 feet) =>
            this is not FloatSeat && UseWhenAimed && AvailableTo(rider) &&
            (UsePosition-feet).sqrMagnitude<=Reach*Reach;
        public bool TrySit(Component rider,Vector3 feet)=>CanSit(rider,feet) && Begin(rider,feet);
        public bool ContinueSitting(Component rider,Vector3 push,float dt)=>
            isActiveAndEnabled && Configured && UsedBy(rider) && !Step(rider,push,dt);
        public void StandUp(Component rider)=>Release(rider);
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
