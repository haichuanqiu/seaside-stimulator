using UnityEngine;

namespace PearlTide.Presentation
{
    public sealed class CurveSeat : WalkSeat, IWalkFacilityAim
    {
        // Each cushion shares the sofa mesh collider. Give walk mode its own
        // per-seat aiming target without adding physics bodies to the furniture.
        bool IWalkFacilityAim.RaycastUseArea(Ray ray, float limit, out RaycastHit hit)
        {
            var inverse=Quaternion.Inverse(transform.rotation);
            var local=new Ray(inverse*(ray.origin-UsePosition), inverse*ray.direction);
            var cushion=new Bounds(Vector3.up*.12f,new Vector3(.72f,.38f,.74f));
            hit=default;
            if(!cushion.IntersectRay(local,out float distance) || distance>limit)return false;
            hit.distance=distance;
            hit.point=ray.GetPoint(distance);
            return true;
        }

        public int number;
        public override string SeatName=>"沙发 "+number;
        public override Vector3 UsePosition=>transform.position;
        public override Vector3 RiderHips=>Seat+transform.up*.125f;
    }
}
