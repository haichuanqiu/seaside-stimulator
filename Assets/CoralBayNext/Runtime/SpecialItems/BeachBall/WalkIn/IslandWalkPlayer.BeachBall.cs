using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed partial class IslandWalkPlayer
    {
        internal bool TryBallCenter(WalkBeachBall ball, out Vector3 center)
        {
            center = default;
            if (!ThirdPerson || avatar == null || !backpack || cameraDistance <= .48f || FacilityUsesHands) return false;
            bool left = backpack.LeftBall == ball;
            if (!left && backpack.RightBall != ball) return false;
            center = avatar.GripPoint(ball.Grip(left));
            return true;
        }
        internal void PlayBallThrow(Vector3 direction, bool left = false)
        {
            actionDirection = Vector3.ProjectOnPlane(direction, Vector3.up);
            if (left && ThirdPerson) avatar?.BeginLob(true);
            else PlayAction(WalkMotion.Throw);
        }
    }
}
