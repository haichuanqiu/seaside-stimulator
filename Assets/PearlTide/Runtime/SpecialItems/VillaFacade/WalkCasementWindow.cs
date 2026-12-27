using UnityEngine;

namespace PearlTide.Presentation
{
    public sealed class WalkCasementWindow : WalkWindowOpening, IMovingParts
    {
        [SerializeField] Transform leftHinge, rightHinge;
        [SerializeField] Bounds aperture;
        [SerializeField] float openAngle = 108f;
        protected override Bounds OpeningBounds => aperture;

        bool IMovingParts.MovesPart(Transform part) =>
            !leftHinge || !rightHinge || part.IsChildOf(leftHinge) || part.IsChildOf(rightHinge);

        protected override void ApplyTravel(float fraction)
        {
            float yaw = openAngle * fraction;
            leftHinge.localRotation = Quaternion.Euler(0, -yaw, 0);
            rightHinge.localRotation = Quaternion.Euler(0, yaw, 0);
        }
    }
}
