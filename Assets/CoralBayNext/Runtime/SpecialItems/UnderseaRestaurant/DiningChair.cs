using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class DiningChair : WalkSeat
    {
        public override string SeatName => GameText.Get("item.restaurant-chair");
        public override Vector3 UsePosition => transform.TransformPoint(Vector3.up * .47f);
    }
}
