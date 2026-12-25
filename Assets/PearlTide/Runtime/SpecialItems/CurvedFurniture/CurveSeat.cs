using UnityEngine;

namespace PearlTide.Presentation
{
    public sealed class CurveSeat : WalkSeat
    {
        public int number;
        public override string SeatName=>"沙发 "+number;
        public override Vector3 UsePosition=>transform.position;
        public override Vector3 RiderHips=>Seat+transform.up*.125f;
    }
}
