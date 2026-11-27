using UnityEngine;

namespace CoralBayNext.Presentation
{
    // Local enclosed volume. Terraces and open decks do not advertise an interior.
    public sealed class WalkRoom : MonoBehaviour
    {
        public Bounds interior = new Bounds(new Vector3(0, 2, 0), new Vector3(6, 4, 6));

        internal bool TryEntrance(WalkDoor door, out Vector3 outside, out Vector3 inside)
        {
            var p = transform.InverseTransformPoint(door.transform.position) - interior.center;
            var half = interior.extents;
            outside = inside = default;
            if (p.y < -half.y - .4f || p.y > half.y) return false;
            var edge = new Vector2(Mathf.Abs(p.x) - half.x, Mathf.Abs(p.z) - half.z);
            bool side = Mathf.Abs(edge.x) < Mathf.Abs(edge.y);
            if (Mathf.Abs(side ? edge.x : edge.y) > .6f || (side ? edge.y : edge.x) > .2f) return false;
            var outward = side ? Vector3.right * Mathf.Sign(p.x) : Vector3.forward * Mathf.Sign(p.z);
            p += interior.center;
            p.y = interior.min.y;
            outside = transform.TransformPoint(p + outward * .95f);
            inside = transform.TransformPoint(p - outward * .65f);
            return true;
        }
    }
}
