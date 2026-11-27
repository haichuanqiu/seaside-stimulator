using UnityEngine;

namespace CoralBayNext.Presentation
{
    internal sealed partial class WalkAvatar : IItemHands
    {
        float rightGrip, leftGrip;

        void PoseGrip(bool left, float weight, float radius, Quaternion facing)
        {
            if (weight < .002f) return;
            var arm = left ? leftArm : rightArm;
            var elbow = left ? leftElbow : rightElbow;
            var hand = left ? leftHand : rightHand;
            float side = left ? -1f : 1f;
            float length = Vector3.Distance(arm.position, elbow.position) + Vector3.Distance(elbow.position, hand.position);
            var reach = facing * new Vector3(side * radius * .35f, -length * .57f, length * .50f);
            ReachFor(arm.position + reach, facing * new Vector3(side, -.5f, -.45f), weight, left);
        }

        public Vector3 GripPoint(ItemGrip grip = default)
        {
            var wrist = grip.left ? leftHand : rightHand;
            var elbow = grip.left ? leftElbow : rightElbow;
            return wrist.position + (wrist.position - elbow.position).normalized * grip.beyondWrist + model.up * grip.lift;
        }

        public Vector3 ReachFor(Vector3 worldPoint, Vector3 elbowDirection, float weight, bool left = false)
        {
            var arm = left ? leftArm : rightArm;
            var elbow = left ? leftElbow : rightElbow;
            var wrist = left ? leftHand : rightHand;
            ReachHand(arm, elbow, wrist, worldPoint - arm.position, elbowDirection, weight);
            return wrist.position;
        }

        void BendToReach(Quaternion facing, float thighAngle, float kneeAngle, float spineAngle,
            float ankleHeight, float plantWeight = 1f)
        {
            var axis = facing * Vector3.right;
            var thigh = Quaternion.AngleAxis(thighAngle, axis);
            var knee = Quaternion.AngleAxis(kneeAngle, axis);
            leftThigh.rotation = thigh * leftThigh.rotation;
            rightThigh.rotation = thigh * rightThigh.rotation;
            leftShin.rotation = knee * leftShin.rotation;
            rightShin.rotation = knee * rightShin.rotation;
            var spine = Bone(HumanBodyBones.Spine);
            spine.rotation = Quaternion.AngleAxis(spineAngle, axis) * spine.rotation;
            model.position += Vector3.up * (ankleHeight - Mathf.Min(leftFoot.position.y, rightFoot.position.y)) * plantWeight;
        }
    }
}
