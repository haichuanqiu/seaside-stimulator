using System.Collections.Generic;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Coral Bay/Building/Mountable Surface")]
    public sealed class MountableSurface : MonoBehaviour
    {
        [Tooltip("Only these colliders may receive a hammock or hanging chair anchor.")]
        [SerializeField] Collider[] surfaces = System.Array.Empty<Collider>();
        static readonly HashSet<MountableSurface> active = new();

        internal static void RegisterGenerated(Collider surface)
        {
            var mount = surface.gameObject.AddComponent<MountableSurface>();
            mount.surfaces = new[] { surface };
        }

        void OnEnable() => active.Add(this);
        void OnDisable() => active.Remove(this);

        internal static bool Pick(Ray ray, Transform environment, Transform buildings, Transform exclude,
            out Transform support, out Vector3 point)
        {
            support = null;
            point = default;
            float nearest = 2000f;
            foreach (var mount in active)
            {
                if (!mount) continue;
                var root = mount.transform;
                if ((!environment || !root.IsChildOf(environment)) && (!buildings || !root.IsChildOf(buildings))) continue;
                if (exclude && root.IsChildOf(exclude)) continue;
                foreach (var surface in mount.surfaces)
                {
                    if (!surface || !surface.enabled || !surface.gameObject.activeInHierarchy ||
                        !surface.transform.IsChildOf(root) || !surface.Raycast(ray, out var hit, nearest)) continue;
                    support = surface.transform;
                    point = hit.point;
                    nearest = hit.distance;
                }
            }
            return support;
        }
    }
}
