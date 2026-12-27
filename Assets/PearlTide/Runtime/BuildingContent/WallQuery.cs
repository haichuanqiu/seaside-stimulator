using System;
using UnityEngine;

namespace PearlTide.Presentation
{
    internal static class WallQuery
    {
        // Runtime cuts can be unbound for one frame or absent on a baked wall.
        internal static HouseBlockView BlockFor(RuntimeNegativeSpace aperture)
        {
            if (!aperture || !aperture.volume) return null;
            if (aperture.Target && aperture.Target.GetComponentInParent<HouseBlockView>() is HouseBlockView hit)
                return hit;
            var house = aperture.GetComponentInParent<HouseRoomConnectivity>();
            var fixture = aperture.GetComponentInParent<NodeView>();
            if (!house || !fixture) return null;
            bool Wall(HouseVisualPart p) => p && p.kind == HouseVisualPartKind.Wall && p.GetComponent<BoxCollider>();
            if (!TryFind(house.transform, fixture.transform, Wall, out var part)) return null;
            var box = part.GetComponent<BoxCollider>();
            if (!box.bounds.Intersects(aperture.volume.bounds)) return null;
            return part.GetComponentInParent<HouseBlockView>();
        }

        internal static bool TryFind(Transform house, Transform root, Func<HouseVisualPart,bool> valid,
            out HouseVisualPart wall)
        {
            wall = null;
            foreach(var cutter in root.GetComponentsInChildren<RuntimeNegativeSpace>(true))
            {
                var part=cutter.Target?cutter.Target.GetComponent<HouseVisualPart>():null;
                if(valid(part)){wall=part;return true;}
            }
            float best=float.PositiveInfinity;
            foreach(var part in house.GetComponentsInChildren<HouseVisualPart>(true))
            {
                if(!valid(part))continue;
                var normal=part.transform.TransformDirection(part.outwardNormal).normalized;
                if(Mathf.Abs(Vector3.Dot(normal,root.forward))<.98f)continue;
                var box=part.GetComponent<BoxCollider>();var p=part.transform.InverseTransformPoint(root.position);
                var low=box.center-box.size*.5f;var high=box.center+box.size*.5f;
                var closest=new Vector3(Mathf.Clamp(p.x,low.x,high.x),Mathf.Clamp(p.y,low.y,high.y),Mathf.Clamp(p.z,low.z,high.z));
                float distance=(part.transform.TransformPoint(closest)-root.position).sqrMagnitude;
                if(distance<best){best=distance;wall=part;}
            }
            return wall;
        }

    }
}
