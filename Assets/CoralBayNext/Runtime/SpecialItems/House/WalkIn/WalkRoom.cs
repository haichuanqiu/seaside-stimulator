using UnityEngine;

namespace CoralBayNext.Presentation
{
    // Local enclosed volume. Terraces and open decks do not advertise an interior.
    public sealed class WalkRoom : MonoBehaviour
    {
        public Bounds interior = new Bounds(new Vector3(0, 2, 0), new Vector3(6, 4, 6));

        internal HouseBlockView block;
        internal bool Contains(Vector3 local)
        {
            if(block && block.Definition && block.Definition.IsFrame)return interior.Contains(local) && block.FitsFrame(local);
            if(!block || block.Footprint==null)return interior.Contains(local);
            return block.AirFootprint.Contains(new Vector3(local.x/block.width,
                (local.y-block.wallBase)/block.wallHeight,local.z/block.depth));
        }

        internal bool TryEntrance(WalkDoor door, out Vector3 outside, out Vector3 inside)
        {
            var p = transform.InverseTransformPoint(door.transform.position) - interior.center;
            var half = interior.extents;
            outside = inside = default;
            if (p.y < -half.y - .4f || p.y > half.y) return false;
            if(block && block.Footprint!=null)
            {
                var doorPoint=door.transform.position;
                var points=block.Footprint;
                float nearest=float.PositiveInfinity;
                for(int i=0;i<points.Length;i++)
                {
                    Vector3 Foot(Vector2 v) => transform.TransformPoint(new Vector3(v.x*block.width,interior.min.y,v.y*block.depth));
                    var a=Foot(points[i]);var b=Foot(points[(i+1)%points.Length]);
                    var edgeVector=b-a;
                    var flatPoint=new Vector3(doorPoint.x,a.y,doorPoint.z);
                    var contact=a+edgeVector*Mathf.Clamp01(Vector3.Dot(flatPoint-a,edgeVector)/edgeVector.sqrMagnitude);
                    float distance=(contact-flatPoint).sqrMagnitude;
                    if(distance>=nearest || distance>.36f)continue;
                    nearest=distance;
                    var normal=Vector3.Cross(Vector3.up,edgeVector).normalized;
                    outside=contact+normal*.95f;
                    inside=contact-normal*.65f;
                }
                return nearest<float.PositiveInfinity;
            }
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
