using UnityEngine;

namespace PearlResort
{
    [DisallowMultipleComponent]
    public sealed class SwimAnimator : MonoBehaviour
    {
        IslandPlay owner;
        Transform actor;
        Animator playerRig;
        float swimPhase;

        internal void Initialize(IslandPlay session, Transform character, Animator rig)
        {
            owner = session;
            actor = character;
            playerRig = rig;
        }

        // Called explicitly before IslandPlay blends the final pose.
        internal void Present()
        {
            if (!owner || !owner.Ready || !owner.InWater) { swimPhase = 0; return; }
            SwimPose();
        }

        // Adapted from WalkAvatar.SwimStroke, applied after the humanoid clip.
        void SwimPose()
        {
            Transform Bone(HumanBodyBones id)=>playerRig.GetBoneTransform(id);
            actor.position+=owner.SwimmerPosition-Bone(HumanBodyBones.Hips).position;
            var heading=actor.rotation*Quaternion.Euler(-76,0,0);
            if(!owner.BlockMovement)swimPhase+=Time.deltaTime*3.2f;
            Side(-1,swimPhase);Side(1,swimPhase+Mathf.PI);
            var neck=Bone(HumanBodyBones.Neck);
            if(neck)neck.rotation=Quaternion.AngleAxis(-35,heading*Vector3.right)*neck.rotation;
            void Side(int side,float phase)
            {
                bool l=side<0;
                var arm=Bone(l?HumanBodyBones.LeftUpperArm:HumanBodyBones.RightUpperArm);
                var elbow=Bone(l?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm);
                var hand=Bone(l?HumanBodyBones.LeftHand:HumanBodyBones.RightHand);
                var thigh=Bone(l?HumanBodyBones.LeftUpperLeg:HumanBodyBones.RightUpperLeg);
                var shin=Bone(l?HumanBodyBones.LeftLowerLeg:HumanBodyBones.RightLowerLeg);
                var foot=Bone(l?HumanBodyBones.LeftFoot:HumanBodyBones.RightFoot);
                float lift=-Mathf.Sin(phase),kick=Mathf.Sin(phase*3);
                Aim(arm,elbow,new Vector3(side*(.4f+.45f*Mathf.Max(0,lift)),lift*.8f,Mathf.Cos(phase)));
                Aim(elbow,hand,new Vector3(side*.2f,Mathf.Min(.1f,lift-.35f),Mathf.Cos(phase-.6f)));
                Aim(thigh,shin,new Vector3(side*.1f,.19f*kick,-1));
                Aim(shin,foot,new Vector3(side*.08f,.20f+.27f*kick,-1));
            }
            void Aim(Transform upper,Transform lower,Vector3 axis)=>
                upper.rotation=Quaternion.FromToRotation(lower.position-upper.position,heading*axis)*upper.rotation;
        }
    }
}
