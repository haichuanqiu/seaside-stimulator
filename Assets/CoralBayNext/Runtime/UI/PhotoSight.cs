using UnityEngine;

namespace CoralBayNext.Presentation
{
    internal static class PhotoSight
    {
        public static bool Participates(Collider surface) =>
            (!surface.isTrigger || surface.GetComponent<PhotoOccluder>()) &&
            !surface.GetComponentInParent<IslandWalkPlayer>();

        public static bool IsOpaque(Collider surface)
        {
            var source = surface.GetComponentInParent<ISurfaceTagSource>();
            return source == null || source.HasTag("opaque") || !source.HasTag("transparent");
        }

        public static bool Blocks(Collider surface) => Participates(surface) && IsOpaque(surface);
    }
}
