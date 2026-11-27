using System.Collections.Generic;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    // Marks the natural island surface, including meshes that extend far offshore under water.
    internal sealed class ResidentGround : MonoBehaviour
    {
        internal const int Area = 4;
        internal const int Mask = 1 << Area;

        internal Bounds? DryBounds(float sea, List<Vector3> scratch)
        {
            var ground = GetComponent<Collider>();
            if (!ground || !ground.enabled || ground.bounds.max.y < sea) return null;
            if (!(ground is MeshCollider collider) || !collider.sharedMesh || !collider.sharedMesh.isReadable)
                return ground.bounds;

            collider.sharedMesh.GetVertices(scratch);
            var matrix = transform.localToWorldMatrix;
            Bounds? bounds = null;
            foreach (var vertex in scratch)
            {
                Vector3 p = matrix.MultiplyPoint3x4(vertex);
                if (p.y < sea - .25f) continue;
                var b = bounds ?? new Bounds(p, Vector3.zero);
                b.Encapsulate(p);
                bounds = b;
            }
            return bounds;
        }
    }
}
