using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class WalkCasementWindow : WalkWindowOpening
    {
        [SerializeField] Transform leftHinge, rightHinge;
        [SerializeField] Bounds aperture;
        [SerializeField] float openAngle = 108f;
        protected override Bounds OpeningBounds => aperture;

        protected override void ApplyTravel(float fraction)
        {
            float yaw = openAngle * fraction;
            leftHinge.localRotation = Quaternion.Euler(0, -yaw, 0);
            rightHinge.localRotation = Quaternion.Euler(0, yaw, 0);
        }
    }
}
