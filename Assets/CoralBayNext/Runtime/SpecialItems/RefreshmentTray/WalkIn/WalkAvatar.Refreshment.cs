using UnityEngine;

namespace CoralBayNext.Presentation
{
    internal sealed partial class WalkAvatar
    {
        internal Vector3 RefreshmentMouth(Vector3 serving, Quaternion facing, float reach, float nod)
        {
            // A low tray calls for bent knees on dry land. At swimming depth it is already at chest height.
            float bend = reach * Mathf.Clamp01((model.position.y + 1.1f - serving.y) / .9f);
            var axis = facing * Vector3.right;
            float ankle = Mathf.Min(leftFoot.position.y, rightFoot.position.y);
            BendToReach(facing, -65f * bend, 112f * bend, 50f * bend, ankle);
            if (neck) neck.rotation = Quaternion.AngleAxis(nod - 10f * bend, axis) * neck.rotation;
            return Bone(HumanBodyBones.Head).position + facing * new Vector3(0, .055f, .105f);
        }

    }
}
