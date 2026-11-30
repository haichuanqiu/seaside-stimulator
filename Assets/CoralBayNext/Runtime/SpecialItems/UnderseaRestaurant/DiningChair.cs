using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class DiningChair : WalkSeat
    {
        public override string SeatName => "餐椅";
        public override Vector3 UsePosition => transform.TransformPoint(Vector3.up * .47f);
    }
}
