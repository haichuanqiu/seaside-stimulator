using UnityEngine;
using UnityEngine.Pool;

namespace PearlTide.Presentation
{
    // A capability, independent of whether the driver is currently active or at rest.
    public interface IMovingSurface { }

    // One assembly can contain both moving panels and fixed frames.
    public interface IMovingParts
    {
        bool MovesPart(Transform part);
    }

    // For authored moving props without a motion-aware driver. Mark the moving subtree only.
    [DisallowMultipleComponent, AddComponentMenu("Pearl Tide/Moving Surface")]
    public sealed class MovingSurface : MonoBehaviour, IMovingSurface
    {
        public static bool CanMove(Collider surface)
        {
            if (surface.attachedRigidbody || surface.attachedArticulationBody ||
                surface.GetComponentInParent<IMovingSurface>(true) != null ||
                surface.GetComponentInParent<CharacterController>(true) ||
                surface.GetComponentInParent<Animator>(true) ||
                surface.GetComponentInParent<Animation>(true)) return true;

            // A sliding door and its curtains can have separate drivers on the same object.
            using (ListPool<IMovingParts>.Get(out var drivers))
            {
                surface.GetComponentsInParent(true, drivers);
                foreach (var driver in drivers)
                    if (driver.MovesPart(surface.transform)) return true;
            }
            return false;
        }
    }
}
