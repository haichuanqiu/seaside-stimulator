using UnityEngine;

namespace CoralBayNext.Presentation
{
    // Distances from the wrist, in world metres. A default grip is the right wrist itself.
    public readonly struct ItemGrip
    {
        public readonly float beyondWrist, lift;
        public readonly bool left;

        public ItemGrip(float beyondWrist, float lift, bool left = false)
        {
            this.beyondWrist = beyondWrist;
            this.lift = lift;
            this.left = left;
        }
    }

    public interface IItemHands
    {
        Vector3 GripPoint(ItemGrip grip = default);
        // Apply after the base pose is evaluated. Returns the wrist's actual (reach-limited) world position.
        Vector3 ReachFor(Vector3 worldPoint, Vector3 elbowDirection, float weight, bool left = false);
    }
}
