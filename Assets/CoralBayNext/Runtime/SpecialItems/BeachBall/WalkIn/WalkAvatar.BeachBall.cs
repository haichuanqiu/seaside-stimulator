using UnityEngine;

namespace CoralBayNext.Presentation
{
    internal sealed partial class WalkAvatar
    {
        bool leftLob;
        float lobTime = 1f;
        float lobReach = 1f, lobRate = 1f;

        internal void BeginLob(bool left = false)
        {
            leftLob = left;
            lobTime = 0;
            gesture = PoseLob;
            lobRate = lobReach = 1f;
            remaining = 0;
            pickupTime = PickupDuration;
        }

        internal void BeginSoloLob(float effort, float windup)
        {
            BeginLob();
            lobReach = Mathf.Lerp(.56f,1f,effort);
            lobRate = .45f / windup;
        }

        internal void PoseReceiving(Quaternion facing, WalkMotion motion)
        {
            if (motion == WalkMotion.Receive && remaining <= 0)
            {
                AimArm(leftArm, leftElbow, facing * new Vector3(-.23f, 0, 1));
                AimArm(rightArm, rightElbow, facing * new Vector3(.23f, 0, 1));
            }
        }

        void PoseLob(Quaternion facing)
        {
            float lift = Mathf.SmoothStep(0, 1, (lobTime - .15f) / .30f);
            float weight = lobReach * Mathf.Min(Mathf.Clamp01(lobTime / .12f), Mathf.Clamp01((.72f-lobTime)/.20f));
            float side = leftLob ? -1 : 1;
            var arm = leftLob ? leftArm : rightArm;
            var elbow = leftLob ? leftElbow : rightElbow;
            var upper = arm.rotation;
            AimArm(arm, elbow, facing * Vector3.Lerp(new Vector3(.22f*side,-.85f,-.4f), new Vector3(.2f*side,.45f,.9f), lift));
            arm.rotation = Quaternion.Slerp(upper, arm.rotation, weight);
            var lower = elbow.rotation;
            AimArm(elbow, leftLob ? leftHand : rightHand, facing * Vector3.Lerp(new Vector3(.12f*side,-.4f,.8f), new Vector3(.1f*side,.85f,.7f), lift));
            elbow.rotation = Quaternion.Slerp(lower, elbow.rotation, weight);
            lobTime += Time.deltaTime * lobRate;
            if (lobTime >= .72f) gesture = null;
        }
    }
}
