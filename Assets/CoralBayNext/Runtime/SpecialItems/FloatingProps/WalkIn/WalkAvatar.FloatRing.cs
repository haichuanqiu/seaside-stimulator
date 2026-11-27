using UnityEngine;

namespace CoralBayNext.Presentation
{
    internal sealed partial class WalkAvatar
    {
        internal void PoseFloatRing(Quaternion facing)
        {
            float sweep = Mathf.Sin(Time.time * 2.4f);
            AimArm(leftArm, leftElbow, facing * new Vector3(-.8f,-.42f,.15f));
            AimArm(rightArm, rightElbow, facing * new Vector3(.8f,-.42f,.15f));
            AimArm(leftElbow, leftHand, facing * new Vector3(-.35f,-.18f,.65f + .24f*sweep));
            AimArm(rightElbow, rightHand, facing * new Vector3(.35f,-.18f,.65f - .24f*sweep));
            AimArm(leftThigh,leftShin,facing * new Vector3(-.1f,-1,.23f*sweep));
            AimArm(rightThigh,rightShin,facing * new Vector3(.1f,-1,-.23f*sweep));
        }
    }
}
